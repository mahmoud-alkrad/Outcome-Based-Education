using Microsoft.EntityFrameworkCore;
using OBE.Models;
using OBE.Validation;

namespace OBE.UI
{
    /// <summary>Read models of the section pages. The caller passes the sections the user may see.</summary>
    public static class SectionQueries
    {
        public static IReadOnlyList<SectionRow> Rows(IQueryable<CourseSection> sections) =>
            sections.AsNoTracking()
                .Select(s => new SectionRow
                {
                    Id = s.Id,
                    CourseId = s.CourseId,
                    CourseCode = s.Course.Code,
                    CourseNameEn = s.Course.NameEn,
                    CourseNameAr = s.Course.NameAr,
                    AcademicYear = s.AcademicYear,
                    Semester = s.Semester,
                    SectionNumber = s.SectionNumber,
                    InstructorId = s.CourseInstructor.InstructorId,
                    InstructorNameEn = s.CourseInstructor.Instructor.NameEn,
                    InstructorNameAr = s.CourseInstructor.Instructor.NameAr,
                    AssignmentId = s.CourseInstructorId,
                    AssignmentEnded = s.CourseInstructor.EndedAt != null,
                    HasInstructorHistory = s.CourseInstructor.EndedAt != null || s.InstructorPeriods.Any(p => p.EndedAt != null),
                    ActiveStudents = s.Enrollments.Count(e => e.Status == EnrollmentStatuses.Active),
                    Enrollments = s.Enrollments.Count()
                })
                .ToList()
                .OrderByDescending(s => s.AcademicYear).ThenByDescending(s => AcademicTerms.SemesterOrder(s.Semester))
                .ThenBy(s => s.CourseCode).ThenBy(s => s.SectionNumber)
                .ToList();

        public static IReadOnlyList<InstructorPeriodRow> InstructorPeriods(AppDbContext db, int sectionId) =>
            db.CourseInstructors.AsNoTracking()
                .Where(a => a.CourseSectionId == sectionId)
                .OrderByDescending(a => a.Id)
                .Select(a => new InstructorPeriodRow(a.Instructor.NameEn, a.Instructor.NameAr, a.CreatedAt, a.EndedAt))
                .ToList();

        /// <summary>Null when the section does not exist or is not one of <paramref name="sections"/>.</summary>
        public static SectionDetailsViewModel? Details(IQueryable<CourseSection> sections, int id)
        {
            var one = sections.Where(s => s.Id == id);
            var section = Rows(one).FirstOrDefault();
            if (section == null)
            {
                return null;
            }
            var students = one.AsNoTracking()
                .SelectMany(s => s.Enrollments)
                .OrderBy(e => e.Student.NameEn)
                .Select(e => new EnrollmentRow
                {
                    Id = e.Id,
                    NameEn = e.Student.NameEn,
                    NameAr = e.Student.NameAr,
                    Email = e.Student.Email,
                    ProgramCode = e.Student.Program != null ? e.Student.Program.Code : null,
                    Status = e.Status,
                    OutOfProgram = e.OutOfProgram,
                    OverrideReason = e.OverrideReason,
                    OverrideByEn = e.OverrideByUser != null ? e.OverrideByUser.NameEn : null,
                    OverrideByAr = e.OverrideByUser != null ? e.OverrideByUser.NameAr : null,
                    CreatedAt = e.CreatedAt
                })
                .ToList();
            return new SectionDetailsViewModel { Section = section, Students = students };
        }
    }
}
