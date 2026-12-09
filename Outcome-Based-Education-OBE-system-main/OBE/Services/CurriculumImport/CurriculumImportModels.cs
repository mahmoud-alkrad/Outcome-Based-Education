namespace OBE.Services.CurriculumImport;

// Stage 2 configuration (IP9). Bound from "CurriculumImport". Nothing is configured in appsettings.json: the operator
// supplies the values for the run only (environment variables or user secrets). Disabled = every endpoint returns 404.
public sealed class CurriculumImportOptions
{
    public const string Section = "CurriculumImport";
    public bool Enabled { get; set; }
    public string? DatasetZipPath { get; set; }
    public string? EnglishNamesCsvPath { get; set; }
    // IP10: reports are files in this directory (outside wwwroot), created with CreateNew and never overwritten.
    public string? ReportDirectory { get; set; }
}

public sealed record SourceCourseRow(int Line, string Code, string NameAr, string NameEnInDataset, string CreditHours,
    string Category, string Type, string Program, string Status, string Notes);

public sealed record SourceNameRow(int Line, string Code, string NameAr, string NameEnProposed, string TranslationStatus,
    string DatasetStatus, string Category, string Type);

public sealed record SourceProgramRow(int Line, string Code, string NameAr, string NameEn, string Status);

public sealed class ImportSources
{
    public string DatasetZipSha256 { get; init; } = "";
    public string EnglishNamesCsvSha256 { get; init; } = "";
    public IReadOnlyList<string> CourseHeaders { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> NameHeaders { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> ProgramHeaders { get; init; } = Array.Empty<string>();
    public IReadOnlyList<SourceCourseRow> Courses { get; init; } = Array.Empty<SourceCourseRow>();
    public IReadOnlyList<SourceNameRow> Names { get; init; } = Array.Empty<SourceNameRow>();
    public IReadOnlyList<SourceProgramRow> Programs { get; init; } = Array.Empty<SourceProgramRow>();
}

public sealed record ExistingProgram(int Id, string? Code, string? NameAr, string? NameEn, bool? IsActive);

// Read-only database facts the plan depends on (read inside the import transaction when executing).
public sealed record ImportDbState(IReadOnlyCollection<string> ExistingCourseCodes, ExistingProgram? ExistingSe,
    int TotalCourses, int TotalPrograms, int TotalLinks);

public sealed record ImportLimits(int MaxCodeLength, int MaxNameLength);

public sealed record PlannedCourse(string Code, string NameAr, string NameEn);

public sealed record ExcludedCourse(string Code, string NameAr, string Reason);

public sealed record ImportIssue(string Severity, string Reason, string? CourseCode, string Message);

public sealed class ImportPlan
{
    public string ManifestId { get; init; } = CurriculumImportManifest.ManifestId;
    public string DatasetZipSha256 { get; init; } = "";
    public string EnglishNamesCsvSha256 { get; init; } = "";
    public int SourceRows { get; init; }
    // "Create" (SE absent) or "ReuseExisting" (an identical SE exists). Anything else is an error.
    public string ProgramAction { get; init; } = "";
    public int? ExistingProgramId { get; init; }
    public IReadOnlyList<PlannedCourse> Accepted { get; init; } = Array.Empty<PlannedCourse>();
    public IReadOnlyList<ExcludedCourse> Excluded { get; init; } = Array.Empty<ExcludedCourse>();
    public IReadOnlyList<ImportIssue> Issues { get; init; } = Array.Empty<ImportIssue>();
    public ImportDbState? DbState { get; init; }
    public string PlanHash { get; init; } = "";
    public bool IsValid => Issues.All(i => i.Severity != ImportSeverity.Error);
}

public static class ImportSeverity
{
    public const string Error = "Error";
    public const string Warning = "Warning";
}

public sealed class ImportExecutionResult
{
    public string RunId { get; init; } = "";
    // Committed, Refused (nothing written: plan invalid or plan hash mismatch), RolledBack (error during the write).
    public string Outcome { get; init; } = "";
    public string Message { get; init; } = "";
    public string PlanHash { get; init; } = "";
    public int? ProgramId { get; init; }
    public bool ProgramCreated { get; init; }
    public int CoursesCreated { get; init; }
    public int LinksCreated { get; init; }
    public IReadOnlyList<string> Verification { get; init; } = Array.Empty<string>();
    public string? ReportFile { get; init; }
}
