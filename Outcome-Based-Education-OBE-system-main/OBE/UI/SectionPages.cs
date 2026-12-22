using Microsoft.AspNetCore.Mvc.Rendering;
using OBE.Validation;

namespace OBE.UI
{
    public sealed record CourseOption(int Id, string? Code, string? NameEn, string? NameAr);
    public sealed record PersonOption(int Id, string NameEn, string NameAr, string Email);

    /// <summary>A student who can be enrolled in the section. InProgram: the course is linked to the student's program.</summary>
    public sealed record StudentOption(int Id, string NameEn, string NameAr, string Email, string? ProgramCode, bool InProgram);

    public sealed class SectionRow
    {
        public int Id { get; init; }
        public int CourseId { get; init; }
        public string? CourseCode { get; init; }
        public string? CourseNameEn { get; init; }
        public string? CourseNameAr { get; init; }
        public string AcademicYear { get; init; } = "";
        public string Semester { get; init; } = "";
        public string SectionNumber { get; init; } = "";
        public int InstructorId { get; init; }
        public string InstructorNameEn { get; init; } = "";
        public string InstructorNameAr { get; init; } = "";
        public int AssignmentId { get; init; }
        /// <summary>The instructor's assignment has ended and nobody else was assigned yet.</summary>
        public bool AssignmentEnded { get; init; }
        /// <summary>Someone taught this section before or the assignment ended, so it cannot be deleted.</summary>
        public bool HasInstructorHistory { get; init; }
        public int ActiveStudents { get; init; }
        /// <summary>Enrollments of every status. A section that has any cannot be deleted.</summary>
        public int Enrollments { get; init; }
    }

    /// <summary>An instructor's assignment to a course that no section uses.</summary>
    public sealed record CourseAssignmentRow(int Id, string? CourseCode, string? CourseNameEn, string? CourseNameAr,
        string InstructorNameEn, string InstructorNameAr, string? Note);

    /// <summary>One period in which an instructor taught the section. EndedAt is null for the current one.</summary>
    public sealed record InstructorPeriodRow(string NameEn, string NameAr, DateTime? StartedAt, DateTime? EndedAt);

    public sealed class SectionsViewModel
    {
        public IReadOnlyList<SectionRow> Sections { get; init; } = Array.Empty<SectionRow>();
        public IReadOnlyList<CourseOption> Courses { get; init; } = Array.Empty<CourseOption>();
        public IReadOnlyList<PersonOption> Instructors { get; init; } = Array.Empty<PersonOption>();
        public IReadOnlyList<CourseAssignmentRow> UnusedAssignments { get; init; } = Array.Empty<CourseAssignmentRow>();
    }

    public sealed class EnrollmentRow
    {
        public int Id { get; init; }
        public string NameEn { get; init; } = "";
        public string NameAr { get; init; } = "";
        public string Email { get; init; } = "";
        public string? ProgramCode { get; init; }
        public string Status { get; init; } = "";
        public bool OutOfProgram { get; init; }
        public string? OverrideReason { get; init; }
        public string? OverrideByEn { get; init; }
        public string? OverrideByAr { get; init; }
        public DateTime? CreatedAt { get; init; }
    }

    /// <summary>One section with its students: the administrator's page and the instructor's read-only page.</summary>
    public sealed class SectionDetailsViewModel
    {
        public SectionRow Section { get; init; } = new();
        public IReadOnlyList<EnrollmentRow> Students { get; init; } = Array.Empty<EnrollmentRow>();
        /// <summary>Administrator page only, newest first.</summary>
        public IReadOnlyList<InstructorPeriodRow> InstructorPeriods { get; init; } = Array.Empty<InstructorPeriodRow>();
        /// <summary>Administrator page only.</summary>
        public IReadOnlyList<StudentOption> AvailableStudents { get; init; } = Array.Empty<StudentOption>();
    }

    /// <summary>One of the signed-in student's own enrollments.</summary>
    public sealed record StudentCourseRow(int EnrollmentId, string? CourseCode, string? CourseNameEn, string? CourseNameAr,
        string InstructorNameEn, string InstructorNameAr, string SectionNumber, string AcademicYear, string Semester, string Status)
    {
        /// <summary>Whether to show the link to the course's outcomes. Display only: the page checks the enrollment again.</summary>
        public bool CanViewOutcomes => Status == EnrollmentStatuses.Active;
    }

    public sealed record CourseOutcomeRow(string? Code, string? DescriptionEn, string? DescriptionAr);

    /// <summary>The course of one of the signed-in student's own Active enrollments, with its CLOs. Holds no other student's data.</summary>
    public sealed class StudentCourseDetails
    {
        public int EnrollmentId { get; init; }
        public string? CourseCode { get; init; }
        public string? CourseNameEn { get; init; }
        public string? CourseNameAr { get; init; }
        public string? InstructorNameEn { get; init; }
        public string? InstructorNameAr { get; init; }
        public string SectionNumber { get; init; } = "";
        public string AcademicYear { get; init; } = "";
        public string Semester { get; init; } = "";
        public string Status { get; init; } = "";
        public IReadOnlyList<CourseOutcomeRow> Outcomes { get; init; } = Array.Empty<CourseOutcomeRow>();
    }

    public static class SectionHtmlHelperExtensions
    {
        public static string SemesterName(this IHtmlHelper html, string semester) => semester switch
        {
            AcademicTerms.First => html.T("First", "الأول"),
            AcademicTerms.Second => html.T("Second", "الثاني"),
            AcademicTerms.Summer => html.T("Summer", "الصيفي"),
            _ => semester
        };

        public static string EnrollmentStatusName(this IHtmlHelper html, string status) => status switch
        {
            EnrollmentStatuses.Active => html.T("Active", "نشط"),
            EnrollmentStatuses.Withdrawn => html.T("Withdrawn", "منسحب"),
            EnrollmentStatuses.Completed => html.T("Completed", "مكتمل"),
            _ => status
        };

        /// <summary>Tone of the status label (.ui-status--*). The text carries the meaning.</summary>
        public static string EnrollmentStatusTone(this IHtmlHelper html, string status) => status switch
        {
            EnrollmentStatuses.Active => "accent",
            EnrollmentStatuses.Withdrawn => "warning",
            _ => "neutral"
        };

        /// <summary>A name in the interface language, or the other language when it is empty.</summary>
        public static string LocalName(this IHtmlHelper html, string? english, string? arabic) =>
            html.IsArabicUi()
                ? (string.IsNullOrWhiteSpace(arabic) ? english ?? "" : arabic)
                : (string.IsNullOrWhiteSpace(english) ? arabic ?? "" : english);
    }
}
