using System.Data;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OBE.Models;
using OBE.Validation;

namespace OBE.Services.CurriculumImport;

// Stage 2 import of Dataset V1.5 into program SE (IM1-IM8, IP16-D6, PG1, EN2, MK8).
// - Validate: reads the approved files and the database (SELECT only), writes the pre-import report file. No database write.
// - Execute: in ONE serializable transaction, re-reads and re-validates everything, requires the Admin-approved plan hash,
//   then creates SE (if absent), the 73 courses (Mark = NULL, ProgramId = SE) and their 73 ProgramCourses links, verifies
//   the result and commits. Any error rolls back everything. Existing rows are never updated or deleted.
public sealed class CurriculumImportService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping // report files only (never served as HTML): readable Arabic
    };

    private readonly AppDbContext _db;
    private readonly CurriculumImportOptions _options;
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<CurriculumImportService> _logger;

    public CurriculumImportService(AppDbContext db, IOptions<CurriculumImportOptions> options, IWebHostEnvironment env,
        ILogger<CurriculumImportService> logger)
    {
        _db = db;
        _options = options.Value;
        _env = env;
        _logger = logger;
    }

    public bool Enabled => _options.Enabled;

    // Configuration problems that prevent any run (null when ready).
    public string? ConfigurationProblem()
    {
        if (!_options.Enabled) return "Curriculum import is disabled.";
        if (string.IsNullOrWhiteSpace(_options.DatasetZipPath) || !File.Exists(_options.DatasetZipPath))
            return "CurriculumImport:DatasetZipPath is not set or the file does not exist.";
        if (string.IsNullOrWhiteSpace(_options.EnglishNamesCsvPath) || !File.Exists(_options.EnglishNamesCsvPath))
            return "CurriculumImport:EnglishNamesCsvPath is not set or the file does not exist.";
        if (string.IsNullOrWhiteSpace(_options.ReportDirectory) || !Path.IsPathFullyQualified(_options.ReportDirectory))
            return "CurriculumImport:ReportDirectory must be an absolute path.";
        var reportDir = Path.GetFullPath(_options.ReportDirectory);
        if (!string.IsNullOrEmpty(_env.WebRootPath)
            && reportDir.StartsWith(Path.GetFullPath(_env.WebRootPath), StringComparison.OrdinalIgnoreCase))
            return "CurriculumImport:ReportDirectory must not be inside wwwroot (reports must not be served).";
        return null;
    }

    // Stage 2 pre-import step: plan + pre-import report. SELECT only; nothing is written to the database.
    public (ImportPlan Plan, string ReportFile) Validate(int adminUserId)
    {
        var runId = NewRunId();
        var plan = BuildPlan();
        var report = WriteReport(runId, "pre-import", new
        {
            reportType = "Pre-import validation (IM1 stage 1 of Stage 2, IM8)",
            runId,
            generatedAtUtc = DateTime.UtcNow,
            adminUserId,
            database = DatabaseIdentity(),
            plan = PlanSummary(plan),
            nextStep = plan.IsValid
                ? "Execute requires this planHash and a separate approval."
                : "Not executable: resolve the errors first."
        }, BuildPlanMarkdown(runId, "Pre-import validation report", plan, adminUserId, null));
        return (plan, report);
    }

    public ImportExecutionResult Execute(string approvedPlanHash, int adminUserId)
    {
        var runId = NewRunId();
        var started = DateTime.UtcNow;
        ImportPlan? plan = null;
        ImportExecutionResult result;
        // IM6: one transaction for every write of the run. Serializable: the code and SE checks below hold until commit.
        using (var transaction = _db.Database.BeginTransaction(IsolationLevel.Serializable))
        {
            try
            {
                // IM3 / CC3: final validation inside the transaction, immediately before writing.
                plan = BuildPlan();
                if (!plan.IsValid)
                {
                    result = Refused(runId, plan.PlanHash, "The plan is not valid now; nothing was written.");
                }
                else if (!string.Equals(plan.PlanHash, approvedPlanHash?.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    result = Refused(runId, plan.PlanHash,
                        "The current plan differs from the approved plan hash (files or database changed); nothing was written.");
                }
                else
                {
                    var before = plan.DbState!;
                    var now = EntityTimestamps.Now();
                    OBE.Models.Program se;
                    var programCreated = false;
                    if (plan.ProgramAction == "Create")
                    {
                        // IM5 step 1: the program first (PG1, isActive = true).
                        se = new OBE.Models.Program
                        {
                            Code = CurriculumImportManifest.ProgramCode,
                            NameAr = CurriculumImportManifest.ProgramNameAr,
                            NameEn = CurriculumImportManifest.ProgramNameEn,
                            IsActive = CurriculumImportManifest.ProgramIsActive,
                            CreatedAt = now,
                            UpdatedAt = now
                        };
                        _db.Programs.Add(se);
                        programCreated = true;
                    }
                    else
                    {
                        se = _db.Programs.Single(p => p.Id == plan.ExistingProgramId);
                    }
                    // IM5 steps 2-3 and IP16-D6: each course with ProgramId = SE and its one link to SE (MK8: Mark = NULL).
                    var courses = new List<Course>();
                    foreach (var c in plan.Accepted)
                    {
                        var course = new Course
                        {
                            Code = c.Code,
                            NameAr = c.NameAr,
                            NameEn = c.NameEn,
                            Mark = null,
                            Program = se,
                            CreatedAt = now,
                            UpdatedAt = now
                        };
                        course.ProgramCourses.Add(new ProgramCourse { Program = se, CreatedAt = now });
                        courses.Add(course);
                    }
                    _db.Courses.AddRange(courses);
                    _db.SaveChanges();

                    var verification = Verify(se.Id, courses.Select(c => c.Id).ToList(), before, programCreated);
                    if (verification.Any(v => v.StartsWith("FAIL", StringComparison.Ordinal)))
                    {
                        throw new InvalidOperationException("Post-write verification failed: " +
                            string.Join("; ", verification.Where(v => v.StartsWith("FAIL", StringComparison.Ordinal))));
                    }
                    transaction.Commit();
                    result = new ImportExecutionResult
                    {
                        RunId = runId,
                        Outcome = "Committed",
                        Message = $"Imported {courses.Count} courses into program SE.",
                        PlanHash = plan.PlanHash,
                        ProgramId = se.Id,
                        ProgramCreated = programCreated,
                        CoursesCreated = courses.Count,
                        LinksCreated = courses.Count,
                        Verification = verification
                    };
                }
            }
            catch (Exception ex)
            {
                // IM7: any unexpected error rolls back the whole run (the transaction is disposed without commit).
                _logger.LogError(ex, "Curriculum import run {RunId} failed and was rolled back.", runId);
                try
                {
                    transaction.Rollback();
                }
                catch (Exception rollbackError)
                {
                    // The transaction is also rolled back when it is disposed without a commit.
                    _logger.LogError(rollbackError, "Curriculum import run {RunId}: explicit rollback failed.", runId);
                }
                _db.ChangeTracker.Clear();
                result = new ImportExecutionResult
                {
                    RunId = runId,
                    Outcome = "RolledBack",
                    Message = "An error occurred; the whole import was rolled back and nothing was written. See the server log.",
                    PlanHash = plan?.PlanHash ?? ""
                };
            }
        }

        // IM8: post-import report for every outcome, written after the transaction ended.
        string? reportFile = null;
        try
        {
            reportFile = WriteReport(runId, "post-import", new
            {
                reportType = "Post-import execution report (IM8)",
                runId,
                startedAtUtc = started,
                finishedAtUtc = DateTime.UtcNow,
                adminUserId,
                database = DatabaseIdentity(),
                approvedPlanHash,
                result,
                plan = plan == null ? null : PlanSummary(plan),
                databaseAfter = SafeTotals()
            }, BuildPlanMarkdown(runId, "Post-import execution report", plan, adminUserId, result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Curriculum import run {RunId}: the post-import report could not be written.", runId);
        }
        return new ImportExecutionResult
        {
            RunId = result.RunId,
            Outcome = result.Outcome,
            Message = result.Message,
            PlanHash = result.PlanHash,
            ProgramId = result.ProgramId,
            ProgramCreated = result.ProgramCreated,
            CoursesCreated = result.CoursesCreated,
            LinksCreated = result.LinksCreated,
            Verification = result.Verification,
            ReportFile = reportFile
        };
    }

    private ImportPlan BuildPlan()
    {
        // Read once; the hashes and the parsed rows come from the same bytes.
        var zip = File.ReadAllBytes(_options.DatasetZipPath!);
        var names = File.ReadAllBytes(_options.EnglishNamesCsvPath!);
        var sources = CurriculumImportPlanner.ParseSources(zip, names);
        var codes = CurriculumImportPlanner.SourceCodes(sources).ToList();
        // SELECT only. The code comparison runs in SQL Server under the column collation (as CC3 in CourseController).
        var existingCodes = _db.Courses.AsNoTracking().Where(c => c.Code != null && codes.Contains(c.Code)).Select(c => c.Code!).ToList();
        var se = _db.Programs.AsNoTracking().Where(p => p.Code == CurriculumImportManifest.ProgramCode)
            .Select(p => new ExistingProgram(p.Id, p.Code, p.NameAr, p.NameEn, p.IsActive)).FirstOrDefault();
        var state = new ImportDbState(existingCodes, se, _db.Courses.Count(), _db.Programs.Count(), _db.ProgramCourses.Count());
        var limits = new ImportLimits(
            MaxLength(typeof(Course), nameof(Course.Code)),
            Math.Min(MaxLength(typeof(Course), nameof(Course.NameAr)), MaxLength(typeof(Course), nameof(Course.NameEn))));
        return CurriculumImportPlanner.Evaluate(sources, state, limits);
    }

    // Checked inside the transaction before commit. Any FAIL throws and rolls back.
    private List<string> Verify(int programId, List<int> courseIds, ImportDbState before, bool programCreated)
    {
        var checks = new List<string>();
        void Check(bool ok, string text) => checks.Add((ok ? "PASS " : "FAIL ") + text);
        var expected = CurriculumImportManifest.ExpectedAccepted;
        Check(courseIds.Count == expected && courseIds.All(id => id > 0), $"{expected} course ids assigned");
        Check(_db.Courses.Count(c => courseIds.Contains(c.Id) && c.ProgramId == programId) == expected, "every new course has ProgramId = SE (IP16-D1)");
        Check(_db.Courses.Count(c => courseIds.Contains(c.Id) && c.Mark == null) == expected, "every new course has Mark = NULL (MK8)");
        Check(_db.ProgramCourses.Count(pc => courseIds.Contains(pc.CourseId)) == expected, "exactly one link per new course");
        Check(_db.ProgramCourses.Count(pc => courseIds.Contains(pc.CourseId) && pc.ProgramId == programId) == expected, "every link points to SE");
        Check(_db.Courses.Count() == before.TotalCourses + expected, "total courses = before + 73");
        Check(_db.ProgramCourses.Count() == before.TotalLinks + expected, "total links = before + 73");
        Check(_db.Programs.Count() == before.TotalPrograms + (programCreated ? 1 : 0), "total programs = before + " + (programCreated ? "1" : "0"));
        Check(_db.Programs.Count(p => p.Code == CurriculumImportManifest.ProgramCode) == 1, "exactly one program SE");
        return checks;
    }

    private ImportExecutionResult Refused(string runId, string planHash, string message) => new()
    {
        RunId = runId,
        Outcome = "Refused",
        Message = message,
        PlanHash = planHash
    };

    private int MaxLength(Type entity, string property) =>
        _db.Model.FindEntityType(entity)?.FindProperty(property)?.GetMaxLength() ?? int.MaxValue;

    private object DatabaseIdentity()
    {
        var connection = _db.Database.GetDbConnection();
        return new { server = connection.DataSource, database = connection.Database };
    }

    private object? SafeTotals()
    {
        try
        {
            return new
            {
                courses = _db.Courses.Count(),
                programs = _db.Programs.Count(),
                programCourses = _db.ProgramCourses.Count(),
                programSe = _db.Programs.Where(p => p.Code == CurriculumImportManifest.ProgramCode).Select(p => (int?)p.Id).FirstOrDefault()
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Could not read totals for the post-import report.");
            return null;
        }
    }

    private static object PlanSummary(ImportPlan plan) => new
    {
        plan.ManifestId,
        plan.PlanHash,
        plan.IsValid,
        plan.DatasetZipSha256,
        plan.EnglishNamesCsvSha256,
        program = new
        {
            code = CurriculumImportManifest.ProgramCode,
            nameAr = CurriculumImportManifest.ProgramNameAr,
            nameEn = CurriculumImportManifest.ProgramNameEn,
            isActive = CurriculumImportManifest.ProgramIsActive,
            action = plan.ProgramAction,
            existingId = plan.ExistingProgramId
        },
        counts = new
        {
            sourceRows = plan.SourceRows,
            accepted = plan.Accepted.Count,
            excluded = plan.Excluded.Count,
            errors = plan.Issues.Count(i => i.Severity == ImportSeverity.Error),
            warnings = plan.Issues.Count(i => i.Severity == ImportSeverity.Warning)
        },
        databaseBefore = plan.DbState == null ? null : new
        {
            plan.DbState.TotalCourses,
            plan.DbState.TotalPrograms,
            plan.DbState.TotalLinks,
            conflictingCourseCodes = plan.DbState.ExistingCourseCodes
        },
        plan.Issues,
        plan.Excluded,
        plan.Accepted
    };

    private static string BuildPlanMarkdown(string runId, string title, ImportPlan? plan, int adminUserId, ImportExecutionResult? result)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# {title}").AppendLine();
        sb.AppendLine($"- Run: `{runId}`  ").AppendLine($"- Generated (UTC): {DateTime.UtcNow:O}  ").AppendLine($"- Admin user id: {adminUserId}");
        if (result != null)
        {
            sb.AppendLine($"- **Outcome: {result.Outcome}**: {result.Message}");
            if (result.ProgramId.HasValue)
                sb.AppendLine($"- Program SE id {result.ProgramId} (created: {result.ProgramCreated}); courses created {result.CoursesCreated}; links created {result.LinksCreated}");
            foreach (var v in result.Verification) sb.AppendLine($"  - {v}");
        }
        if (plan != null)
        {
            sb.AppendLine($"- Plan hash: `{plan.PlanHash}` (valid: {plan.IsValid})");
            sb.AppendLine($"- Program action: {plan.ProgramAction}; source rows {plan.SourceRows}; accepted {plan.Accepted.Count}; excluded {plan.Excluded.Count}");
            sb.AppendLine().AppendLine("## Issues").AppendLine();
            if (plan.Issues.Count == 0) sb.AppendLine("None.");
            foreach (var i in plan.Issues) sb.AppendLine($"- {i.Severity} {i.Reason} {i.CourseCode}: {i.Message}");
            sb.AppendLine().AppendLine("## Excluded").AppendLine();
            foreach (var e in plan.Excluded) sb.AppendLine($"- {e.Code} {e.NameAr}: {e.Reason}");
            sb.AppendLine().AppendLine("## Accepted").AppendLine().AppendLine("| Code | Arabic | English |").AppendLine("|---|---|---|");
            foreach (var a in plan.Accepted) sb.AppendLine($"| {a.Code} | {a.NameAr} | {a.NameEn} |");
        }
        return sb.ToString();
    }

    // IP10: JSON (complete) and Markdown (summary) files; CreateNew, so an existing report is never overwritten.
    private string WriteReport(string runId, string kind, object json, string markdown)
    {
        var dir = Path.GetFullPath(_options.ReportDirectory!);
        Directory.CreateDirectory(dir);
        var baseName = $"curriculum-import-{DateTime.UtcNow:yyyyMMdd'T'HHmmss'Z'}-{kind}-{runId}";
        WriteNew(Path.Combine(dir, baseName + ".json"), JsonSerializer.Serialize(json, JsonOptions));
        WriteNew(Path.Combine(dir, baseName + ".md"), markdown);
        return baseName + ".json";
    }

    private static void WriteNew(string path, string content)
    {
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        using var writer = new StreamWriter(stream, new UTF8Encoding(false));
        writer.Write(content);
    }

    private static string NewRunId() => Guid.NewGuid().ToString("N")[..12];
}
