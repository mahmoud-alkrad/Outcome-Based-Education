namespace OBE.Services.CurriculumImport;

// Stage 2 (Dataset V1.5 -> program SE). The approved, fixed facts of this import, pinned from Stage 1
// (STAGE_1_IMPORT_VALIDATION_REPORT.md) and the approved design (PG1, EN2, Q15.7, MK8, IM1-IM8, IP16-D6).
// The importer refuses to plan or run if the source files or the outcome differ from what was approved.
public static class CurriculumImportManifest
{
    public const string ManifestId = "OBE-V1.5-SE-STAGE1-2026-12-10";

    // SHA-256 of the approved, unmodified source files (Stage 1). Any other bytes are refused.
    public const string DatasetZipSha256 = "1A85B5F7C9DAE84AE8878C09F33E9CE61C4CAD4DE1347004C6864AEC0BC7BECC";
    public const string EnglishNamesCsvSha256 = "1A632CEB9560F8C991AA5256555EF9EEA0153C98E74BF3F8550CE32DE838B9D1";

    // Entries read directly from the ZIP (it is never extracted or changed).
    public const string CoursesEntry = "OBE_Software_Engineering_Dataset_v1_5/courses.csv";
    public const string ProgramsEntry = "OBE_Software_Engineering_Dataset_v1_5/programs.csv";

    public static readonly string[] CoursesHeaders =
        { "course_code", "course_name_ar", "course_name_en", "credit_hours", "requirement_category", "course_type", "program", "source", "status", "notes" };
    public static readonly string[] NamesHeaders =
        { "course_code", "course_name_ar", "course_name_en_proposed", "translation_status", "dataset_course_status", "requirement_category", "course_type", "credit_hours_source" };
    public static readonly string[] ProgramsHeaders =
        { "program_code", "program_name_ar", "program_name_en", "source", "status", "notes" };

    // PG1: the program, as approved (the CSV's "مراجعة" status and "assumed code" note are overridden by PG1).
    public const string ProgramCode = "SE";
    public const string ProgramNameAr = "هندسة البرمجيات";
    public const string ProgramNameEn = "Software Engineering";
    public const bool ProgramIsActive = true;

    // The value of courses.csv "program" for every course of this program.
    public const string DatasetProgramName = "هندسة البرمجيات";

    public const string StatusConfirmed = "مؤكد";
    public const string StatusReview = "مراجعة";

    // The 5 courses excluded by decision (status "مراجعة").
    public static readonly string[] ExcludedCodes = { "182108", "501334", "505453", "184113", "185110" };

    public const int ExpectedSourceRows = 78;
    public const int ExpectedAccepted = 73;
}
