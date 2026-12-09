using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.VisualBasic.FileIO;

namespace OBE.Services.CurriculumImport;

// Stage 2: pure logic (no database, no file system). Parses the approved files from bytes and turns
// sources + read-only database facts into an import plan. The same rules as Stage 1, made binding.
public static class CurriculumImportPlanner
{
    private static readonly Regex InvisibleChars = new("[\u0000-\u001F\u007F ​-‏‪-‮⁠﻿]");
    private static readonly Regex DoubleSpace = new(@"\s{2,}");
    private static readonly Regex ArabicLetters = new("[؀-ۿ]");

    public static string Sha256Hex(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));

    // Reads the two approved files from their bytes (hashed and parsed from the same bytes: no time-of-check gap).
    public static ImportSources ParseSources(byte[] datasetZip, byte[] englishNamesCsv)
    {
        using var zip = new ZipArchive(new MemoryStream(datasetZip, writable: false), ZipArchiveMode.Read);
        var (courseHeaders, courseRows) = ReadCsv(ReadEntry(zip, CurriculumImportManifest.CoursesEntry));
        var (programHeaders, programRows) = ReadCsv(ReadEntry(zip, CurriculumImportManifest.ProgramsEntry));
        var (nameHeaders, nameRows) = ReadCsv(englishNamesCsv);
        return new ImportSources
        {
            DatasetZipSha256 = Sha256Hex(datasetZip),
            EnglishNamesCsvSha256 = Sha256Hex(englishNamesCsv),
            CourseHeaders = courseHeaders,
            NameHeaders = nameHeaders,
            ProgramHeaders = programHeaders,
            Courses = courseRows.Select(r => new SourceCourseRow(r.Line, F(r, 0), F(r, 1), F(r, 2), F(r, 3), F(r, 4), F(r, 5), F(r, 6), F(r, 8), F(r, 9))).ToList(),
            Names = nameRows.Select(r => new SourceNameRow(r.Line, F(r, 0), F(r, 1), F(r, 2), F(r, 3), F(r, 4), F(r, 5), F(r, 6))).ToList(),
            Programs = programRows.Select(r => new SourceProgramRow(r.Line, F(r, 0), F(r, 1), F(r, 2), F(r, 4))).ToList()
        };
    }

    // All source codes, so the database can be asked which of them already exist.
    public static IReadOnlyList<string> SourceCodes(ImportSources sources) =>
        sources.Courses.Select(c => c.Code.Trim()).Where(c => c.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    public static ImportPlan Evaluate(ImportSources src, ImportDbState db, ImportLimits limits)
    {
        var issues = new List<ImportIssue>();
        void Error(string reason, string? code, string message) => issues.Add(new ImportIssue(ImportSeverity.Error, reason, code, message));
        void Warn(string reason, string? code, string message) => issues.Add(new ImportIssue(ImportSeverity.Warning, reason, code, message));

        // Files must be the approved ones.
        if (!string.Equals(src.DatasetZipSha256, CurriculumImportManifest.DatasetZipSha256, StringComparison.OrdinalIgnoreCase))
            Error("E-FILE-HASH", null, "The dataset ZIP is not the approved file (SHA-256 differs).");
        if (!string.Equals(src.EnglishNamesCsvSha256, CurriculumImportManifest.EnglishNamesCsvSha256, StringComparison.OrdinalIgnoreCase))
            Error("E-FILE-HASH", null, "The English names CSV is not the approved file (SHA-256 differs).");
        if (!src.CourseHeaders.SequenceEqual(CurriculumImportManifest.CoursesHeaders))
            Error("E-HEADER", null, "courses.csv columns differ from the approved layout.");
        if (!src.NameHeaders.SequenceEqual(CurriculumImportManifest.NamesHeaders))
            Error("E-HEADER", null, "English names CSV columns differ from the approved layout.");
        if (!src.ProgramHeaders.SequenceEqual(CurriculumImportManifest.ProgramsHeaders))
            Error("E-HEADER", null, "programs.csv columns differ from the approved layout.");
        if (src.Courses.Count != CurriculumImportManifest.ExpectedSourceRows)
            Error("E-ROWCOUNT", null, $"courses.csv has {src.Courses.Count} rows; {CurriculumImportManifest.ExpectedSourceRows} were approved.");
        if (src.Names.Count != CurriculumImportManifest.ExpectedSourceRows)
            Error("E-ROWCOUNT", null, $"English names CSV has {src.Names.Count} rows; {CurriculumImportManifest.ExpectedSourceRows} were approved.");

        // PG1: the program row must still name SE with the approved names (its status is overridden by PG1).
        var seRows = src.Programs.Where(p => p.Code == CurriculumImportManifest.ProgramCode).ToList();
        if (seRows.Count != 1)
            Error("E-SE-CSV", null, $"programs.csv must contain exactly one SE row (found {seRows.Count}).");
        else if (seRows[0].NameAr != CurriculumImportManifest.ProgramNameAr || seRows[0].NameEn != CurriculumImportManifest.ProgramNameEn)
            Error("E-SE-CSV", null, "programs.csv SE names differ from the approved PG1 names.");

        // Duplicates.
        foreach (var g in src.Courses.GroupBy(c => c.Code.Trim().ToUpperInvariant()).Where(g => g.Count() > 1))
            Error("E-DUP-CODE", g.Key, $"Code {g.Key} appears {g.Count()} times in courses.csv.");
        foreach (var g in src.Names.GroupBy(n => n.Code.Trim().ToUpperInvariant()).Where(g => g.Count() > 1))
            Error("E-DUP-CODE", g.Key, $"Code {g.Key} appears {g.Count()} times in the English names CSV.");
        var namesByCode = src.Names.GroupBy(n => n.Code.Trim()).ToDictionary(g => g.Key, g => g.First());
        foreach (var n in src.Names.Where(n => !src.Courses.Any(c => c.Code == n.Code)))
            Error("E-NAMES-MISMATCH", n.Code, "English names CSV code is not in courses.csv.");

        var existing = new HashSet<string>(db.ExistingCourseCodes.Select(c => c.Trim()), StringComparer.OrdinalIgnoreCase);
        var accepted = new List<PlannedCourse>();
        var excluded = new List<ExcludedCourse>();
        foreach (var c in src.Courses)
        {
            var status = c.Status.Trim();
            if (status == CurriculumImportManifest.StatusReview)
            {
                excluded.Add(new ExcludedCourse(c.Code, c.NameAr, "X-REVIEW: status مراجعة (excluded by decision)"));
                if (existing.Contains(c.Code.Trim()))
                    Warn("W-EXCLUDED-CODE-IN-DB", c.Code, "An excluded course code already exists in the database (not imported, not changed).");
                continue;
            }
            if (status != CurriculumImportManifest.StatusConfirmed)
            {
                Error("E-STATUS-UNKNOWN", c.Code, $"Unknown status '{c.Status}'.");
                continue;
            }
            var before = issues.Count(i => i.Severity == ImportSeverity.Error);
            CheckText(c.Code, "code", limits.MaxCodeLength, c.Code, Error);
            CheckText(c.NameAr, "name_ar", limits.MaxNameLength, c.Code, Error);
            if (c.Program != CurriculumImportManifest.DatasetProgramName)
                Error("E-PROGRAM-COL", c.Code, $"program column is '{c.Program}'.");
            if (existing.Contains(c.Code.Trim()))
                Error("E-DB-CODE-EXISTS", c.Code, "A course with this code already exists (CC1, IM3: no duplicate, no overwrite).");
            string nameEn = "";
            if (!namesByCode.TryGetValue(c.Code.Trim(), out var n))
            {
                Error("E-NO-EN-NAME", c.Code, "No approved English name (EN2).");
            }
            else
            {
                nameEn = n.NameEnProposed;
                CheckText(nameEn, "name_en", limits.MaxNameLength, c.Code, Error);
                if (ArabicLetters.IsMatch(nameEn)) Error("E-ARABIC-IN-EN", c.Code, "English name contains Arabic letters.");
                if (n.NameAr != c.NameAr) Error("E-AR-NAME-DIFF", c.Code, "Arabic name differs between the two files.");
                if (n.DatasetStatus != c.Status) Error("E-STATUS-DIFF", c.Code, "Status differs between the two files.");
                if (n.Category != c.Category || n.Type != c.Type) Warn("W-CATEGORY-DIFF", c.Code, "Category or type differs between the files (not imported).");
            }
            if (!string.IsNullOrWhiteSpace(c.NameEnInDataset))
                Warn("W-DATASET-EN", c.Code, "courses.csv has its own English name; the approved EN2 name is used.");
            if (!string.IsNullOrWhiteSpace(c.Notes))
                Warn("W-NOTE", c.Code, c.Notes);
            if (issues.Count(i => i.Severity == ImportSeverity.Error) == before)
                accepted.Add(new PlannedCourse(c.Code, c.NameAr, nameEn));
        }

        var excludedCodes = excluded.Select(e => e.Code).OrderBy(x => x, StringComparer.Ordinal);
        if (!excludedCodes.SequenceEqual(CurriculumImportManifest.ExcludedCodes.OrderBy(x => x, StringComparer.Ordinal)))
            Error("E-EXCLUDED-SET", null, $"Excluded courses ({string.Join(",", excludedCodes)}) differ from the approved 5.");
        if (accepted.Count != CurriculumImportManifest.ExpectedAccepted)
            Error("E-ACCEPTED-COUNT", null, $"{accepted.Count} courses are importable; exactly {CurriculumImportManifest.ExpectedAccepted} were approved.");
        foreach (var g in accepted.GroupBy(a => a.NameAr).Where(g => g.Count() > 1))
            Warn("W-DUP-NAME", null, $"Arabic name '{g.Key}' is used by {string.Join(",", g.Select(x => x.Code))}.");
        foreach (var g in accepted.GroupBy(a => a.NameEn.ToUpperInvariant()).Where(g => g.Count() > 1))
            Warn("W-DUP-NAME", null, $"English name '{g.Key}' is used by {string.Join(",", g.Select(x => x.Code))}.");

        // Program SE in the database: absent -> create; identical -> reuse; anything else -> manual review (IM3).
        string action;
        if (db.ExistingSe == null)
        {
            action = "Create";
        }
        else if (db.ExistingSe.NameAr == CurriculumImportManifest.ProgramNameAr && db.ExistingSe.NameEn == CurriculumImportManifest.ProgramNameEn
                 && db.ExistingSe.IsActive == CurriculumImportManifest.ProgramIsActive)
        {
            action = "ReuseExisting";
        }
        else
        {
            action = "Conflict";
            Error("E-SE-DIFFERENT", null, $"A program with code SE (id {db.ExistingSe.Id}) exists with different names or state; it is not overwritten.");
        }

        return new ImportPlan
        {
            DatasetZipSha256 = src.DatasetZipSha256,
            EnglishNamesCsvSha256 = src.EnglishNamesCsvSha256,
            SourceRows = src.Courses.Count,
            ProgramAction = action,
            ExistingProgramId = db.ExistingSe?.Id,
            Accepted = accepted,
            Excluded = excluded,
            Issues = issues,
            DbState = db,
            PlanHash = ComputePlanHash(src.DatasetZipSha256, src.EnglishNamesCsvSha256, action, db.ExistingSe?.Id, accepted)
        };
    }

    // The Admin's approval is bound to this hash: files, program action and the exact rows to write.
    public static string ComputePlanHash(string zipSha, string namesSha, string programAction, int? existingProgramId,
        IEnumerable<PlannedCourse> accepted)
    {
        var sb = new StringBuilder();
        sb.Append(CurriculumImportManifest.ManifestId).Append('\n')
          .Append(zipSha.ToUpperInvariant()).Append('\n')
          .Append(namesSha.ToUpperInvariant()).Append('\n')
          .Append(programAction).Append('|').Append(existingProgramId?.ToString() ?? "-").Append('\n')
          .Append(CurriculumImportManifest.ProgramCode).Append('|').Append(CurriculumImportManifest.ProgramNameAr).Append('|')
          .Append(CurriculumImportManifest.ProgramNameEn).Append('|').Append(CurriculumImportManifest.ProgramIsActive).Append('\n');
        foreach (var c in accepted.OrderBy(c => c.Code, StringComparer.Ordinal))
            sb.Append(c.Code).Append('|').Append(c.NameAr).Append('|').Append(c.NameEn).Append("|mark=NULL\n");
        return Sha256Hex(Encoding.UTF8.GetBytes(sb.ToString()));
    }

    private static void CheckText(string value, string field, int max, string code, Action<string, string?, string> error)
    {
        if (string.IsNullOrWhiteSpace(value)) { error("E-BLANK", code, $"{field} is blank."); return; }
        if (value != value.Trim()) error("E-WHITESPACE", code, $"{field} has leading or trailing spaces.");
        if (DoubleSpace.IsMatch(value)) error("E-WHITESPACE", code, $"{field} has repeated spaces.");
        if (InvisibleChars.IsMatch(value)) error("E-INVISIBLE", code, $"{field} contains control or invisible characters.");
        if (value.Length > max) error("E-TOO-LONG", code, $"{field} is {value.Length} characters; the maximum is {max}.");
    }

    private static string F(CsvRow row, int index) => index < row.Fields.Length ? row.Fields[index] : "";

    private sealed record CsvRow(int Line, string[] Fields);

    private static byte[] ReadEntry(ZipArchive zip, string name)
    {
        var entry = zip.GetEntry(name) ?? throw new InvalidDataException($"The ZIP has no entry '{name}'.");
        using var stream = entry.Open();
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        return ms.ToArray();
    }

    private static (string[] Headers, List<CsvRow> Rows) ReadCsv(byte[] bytes)
    {
        using var reader = new StreamReader(new MemoryStream(bytes, writable: false), new UTF8Encoding(false), detectEncodingFromByteOrderMarks: true);
        using var parser = new TextFieldParser(reader) { TextFieldType = FieldType.Delimited, HasFieldsEnclosedInQuotes = true, TrimWhiteSpace = false };
        parser.SetDelimiters(",");
        var headers = parser.ReadFields() ?? Array.Empty<string>();
        var rows = new List<CsvRow>();
        while (!parser.EndOfData)
        {
            var line = (int)parser.LineNumber;
            var fields = parser.ReadFields();
            if (fields == null || fields.All(string.IsNullOrEmpty)) continue;
            rows.Add(new CsvRow(line, fields));
        }
        return (headers, rows);
    }
}
