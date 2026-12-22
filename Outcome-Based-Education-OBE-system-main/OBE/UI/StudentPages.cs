using Microsoft.EntityFrameworkCore;
using OBE.Models;
using OBE.Validation;

namespace OBE.UI
{
    /// <summary>A table of the signed-in student's enrollments (Views/Shared/_StudentCourseTable).</summary>
    public sealed record StudentCourseTable(string Caption, IReadOnlyList<StudentCourseRow> Rows);

    /// <summary>The student's start page. Every number is counted from the student's own enrollments.</summary>
    public sealed class StudentDashboardViewModel
    {
        public string NameEn { get; init; } = "";
        public string NameAr { get; init; } = "";
        public StudentCourseHistory Courses { get; init; } = new(Array.Empty<StudentCourseRow>());
    }

    /// <summary>The student's enrollments by status. Only stored enrollments appear; nothing is inferred.</summary>
    public sealed class StudentCourseHistory
    {
        public StudentCourseHistory(IReadOnlyList<StudentCourseRow> all)
        {
            All = all;
            Active = WithStatus(EnrollmentStatuses.Active);
            Completed = WithStatus(EnrollmentStatuses.Completed);
            Withdrawn = WithStatus(EnrollmentStatuses.Withdrawn);
        }

        public IReadOnlyList<StudentCourseRow> All { get; }
        public IReadOnlyList<StudentCourseRow> Active { get; }
        public IReadOnlyList<StudentCourseRow> Completed { get; }
        public IReadOnlyList<StudentCourseRow> Withdrawn { get; }

        private IReadOnlyList<StudentCourseRow> WithStatus(string status) => All.Where(c => c.Status == status).ToList();
    }

    /// <summary>The signed-in user's own account. The password is deliberately not part of it.</summary>
    public sealed class StudentProfile
    {
        public string NameEn { get; init; } = "";
        public string NameAr { get; init; } = "";
        public string Email { get; init; } = "";
        public string? ProgramCode { get; init; }
        public string? ProgramNameEn { get; init; }
        public string? ProgramNameAr { get; init; }
        public bool IsActive { get; init; }
        public DateTime? CreatedAt { get; init; }
    }

    /// <summary>Read models of the student pages. The caller passes the records the student may see (SectionScope).</summary>
    public static class StudentQueries
    {
        /// <summary>Newest term first.</summary>
        public static IReadOnlyList<StudentCourseRow> Rows(IQueryable<CourseEnrollment> enrollments) =>
            enrollments.AsNoTracking()
                .Select(e => new StudentCourseRow(
                    e.Id, e.CourseSection.Course.Code, e.CourseSection.Course.NameEn, e.CourseSection.Course.NameAr,
                    e.CourseSection.CourseInstructor.Instructor.NameEn, e.CourseSection.CourseInstructor.Instructor.NameAr,
                    e.CourseSection.SectionNumber, e.AcademicYear, e.Semester, e.Status))
                .ToList()
                .OrderByDescending(c => c.AcademicYear).ThenByDescending(c => AcademicTerms.SemesterOrder(c.Semester))
                .ThenBy(c => c.CourseCode)
                .ToList();

        /// <summary>Courses with their CLOs, newest term first. Pass only enrollments that may show outcomes.</summary>
        public static IReadOnlyList<StudentCourseDetails> WithOutcomes(IQueryable<CourseEnrollment> enrollments) =>
            enrollments.AsNoTracking()
                .Select(e => new StudentCourseDetails
                {
                    EnrollmentId = e.Id,
                    CourseCode = e.CourseSection.Course.Code,
                    CourseNameEn = e.CourseSection.Course.NameEn,
                    CourseNameAr = e.CourseSection.Course.NameAr,
                    InstructorNameEn = e.CourseSection.CourseInstructor.Instructor.NameEn,
                    InstructorNameAr = e.CourseSection.CourseInstructor.Instructor.NameAr,
                    SectionNumber = e.CourseSection.SectionNumber,
                    AcademicYear = e.AcademicYear,
                    Semester = e.Semester,
                    Status = e.Status,
                    Outcomes = e.CourseSection.Course.CourseGoals
                        .OrderBy(g => g.Code).ThenBy(g => g.Id)
                        .Select(g => new CourseOutcomeRow(g.Code, g.DescriptionEn, g.DescriptionAr))
                        .ToList()
                })
                .ToList()
                .OrderByDescending(c => c.AcademicYear).ThenByDescending(c => AcademicTerms.SemesterOrder(c.Semester))
                .ThenBy(c => c.CourseCode)
                .ToList();

        public static StudentProfile? Profile(IQueryable<User> account) =>
            account.AsNoTracking()
                .Select(u => new StudentProfile
                {
                    NameEn = u.NameEn,
                    NameAr = u.NameAr,
                    Email = u.Email,
                    ProgramCode = u.Program!.Code,
                    ProgramNameEn = u.Program.NameEn,
                    ProgramNameAr = u.Program.NameAr,
                    IsActive = u.IsActive != false,
                    CreatedAt = u.CreatedAt
                })
                .FirstOrDefault();
    }
}
