using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using OBE.Models;
using OBE.Security;
using OBE.Services;
using OBE.UI;
using OBE.Validation;

namespace OBE.Controllers
{
    // Sections, their instructors and their students, administrators only (O16). The database enforces the same rules
    // with unique indexes and foreign keys; the checks here exist to give a clear message.
    // Changes run in a serializable transaction, so what a check read cannot change before the save.
    [Authorize(Policy = AppPolicies.AdminOnly)]
    public class CourseSectionController : Controller
    {
        private const string InvalidCourseMessage = "Choose a valid course. / اختر مقررًا صحيحًا.";
        private const string InvalidYearMessage =
            "Enter the academic year as two consecutive years, e.g. 2026/2027. / أدخل العام الدراسي كسنتين متتاليتين، مثل 2026/2027.";
        private const string InvalidSemesterMessage = "Choose a semester: First, Second or Summer. / اختر الفصل: الأول أو الثاني أو الصيفي.";
        private const string InvalidNumberMessage =
            "Enter a section number of at most 20 characters, e.g. 1 or A. / أدخل رقم شعبة لا يزيد عن 20 حرفًا، مثل 1 أو A.";
        private const string InvalidInstructorMessage =
            "Choose an active account with the Instructor role. / اختر حسابًا فعّالًا بدور عضو هيئة تدريس.";
        private const string DuplicateSectionMessage =
            "This course already has a section with this number in the same academic year and semester. / توجد لهذا المقرر شعبة بالرقم نفسه في العام والفصل نفسيهما.";
        private const string SectionNotFoundMessage = "Section not found. / الشعبة غير موجودة.";
        private const string SectionHasStudentsMessage =
            "This section cannot be deleted because it has enrollment records. / لا يمكن حذف هذه الشعبة لأن لها سجلات تسجيل.";
        private const string SectionHasHistoryMessage =
            "This section cannot be deleted because it has an instructor history. / لا يمكن حذف هذه الشعبة لأن لها سجل تعيينات مدرّسين سابقة.";
        private const string InvalidStudentMessage =
            "Choose an active account with the Student role. / اختر حسابًا فعّالًا بدور طالب.";
        private const string AlreadyInSectionMessage =
            "This student already has an enrollment record in this section. Change its status instead. / لهذا الطالب سجل تسجيل في هذه الشعبة. غيّر حالته بدلًا من ذلك.";
        private const string AlreadyInCourseMessage =
            "This student already has an active or completed enrollment in another section of this course in the same academic year and semester. / " +
            "لهذا الطالب تسجيل نشط أو مكتمل في شعبة أخرى من المقرر نفسه في العام والفصل نفسيهما.";
        private const string OutOfProgramMessage =
            "This course is not linked to the student's program. To enroll the student anyway, confirm the exception and give a reason. / " +
            "هذا المقرر غير مرتبط ببرنامج الطالب. لتسجيله رغم ذلك، أكّد الاستثناء واذكر السبب.";
        private const string ReasonTooLongMessage = "The reason is too long. / السبب أطول من الحد المسموح.";
        private const string InvalidStatusMessage = "Choose a valid status. / اختر حالة صحيحة.";

        private readonly AppDbContext _db;
        private readonly CourseProgramScope _programs;
        private readonly ILogger<CourseSectionController> _logger;

        public CourseSectionController(AppDbContext db, CourseProgramScope programs, ILogger<CourseSectionController> logger)
        {
            _db = db;
            _programs = programs;
            _logger = logger;
        }

        [HttpGet]
        public IActionResult Index()
        {
            return View(new SectionsViewModel
            {
                Sections = SectionQueries.Rows(_db.CourseSections),
                Courses = _db.Courses.AsNoTracking().OrderBy(c => c.Code)
                    .Select(c => new CourseOption(c.Id, c.Code, c.NameEn, c.NameAr)).ToList(),
                Instructors = _db.Users.AsNoTracking()
                    .Where(u => u.Role == AppRoles.Instructor && u.IsActive != false)
                    .OrderBy(u => u.NameEn)
                    .Select(u => new PersonOption(u.Id, u.NameEn, u.NameAr, u.Email)).ToList(),
                UnusedAssignments = _db.CourseInstructors.AsNoTracking()
                    .Where(a => a.EndedAt == null && !a.CourseSections.Any())
                    .OrderBy(a => a.Course.Code)
                    .Select(a => new CourseAssignmentRow(a.Id, a.Course.Code, a.Course.NameEn, a.Course.NameAr,
                        a.Instructor.NameEn, a.Instructor.NameAr, a.Semester)).ToList()
            });
        }

        [HttpGet]
        public IActionResult Details(int id)
        {
            var details = SectionQueries.Details(_db.CourseSections, id);
            if (details == null)
            {
                return NotFound();
            }
            var courseId = details.Section.CourseId;
            var available = _db.Users.AsNoTracking()
                .Where(u => u.Role == AppRoles.Student && u.IsActive != false
                            && !u.CourseEnrollments.Any(e => e.CourseSectionId == id))
                .OrderBy(u => u.NameEn)
                .Select(u => new StudentOption(u.Id, u.NameEn, u.NameAr, u.Email,
                    u.Program != null ? u.Program.Code : null,
                    _db.ProgramCourses.Any(pc => pc.CourseId == courseId && pc.ProgramId == u.ProgramId)))
                .ToList();
            return View(new SectionDetailsViewModel
            {
                Section = details.Section,
                Students = details.Students,
                InstructorPeriods = SectionQueries.InstructorPeriods(_db, id),
                AvailableStudents = available
            });
        }

        [HttpPost]
        public IActionResult CreateSection(int courseId, string? academicYear, string? semester, string? sectionNumber, int instructorId)
        {
            academicYear = academicYear?.Trim();
            sectionNumber = sectionNumber?.Trim();
            var canonicalSemester = AcademicTerms.NormalizeSemester(semester);
            if (!AcademicTerms.IsValidYear(academicYear))
            {
                return BadRequest(InvalidYearMessage);
            }
            if (canonicalSemester == null)
            {
                return BadRequest(InvalidSemesterMessage);
            }
            if (string.IsNullOrEmpty(sectionNumber)
                || InputValidation.TooLong<CourseSection>(_db, nameof(CourseSection.SectionNumber), sectionNumber))
            {
                return BadRequest(InvalidNumberMessage);
            }

            using var transaction = _db.Database.BeginTransaction(IsolationLevel.Serializable);
            if (!_db.Courses.Any(c => c.Id == courseId))
            {
                return BadRequest(InvalidCourseMessage);
            }
            if (!IsActiveUserInRole(instructorId, AppRoles.Instructor))
            {
                return BadRequest(InvalidInstructorMessage);
            }
            if (_db.CourseSections.Any(s => s.CourseId == courseId && s.AcademicYear == academicYear
                                            && s.Semester == canonicalSemester && s.SectionNumber == sectionNumber))
            {
                return Conflict(DuplicateSectionMessage);
            }
            var now = EntityTimestamps.Now();
            var section = new CourseSection
            {
                CourseId = courseId,
                AcademicYear = academicYear!,
                Semester = canonicalSemester,
                SectionNumber = sectionNumber,
                CourseInstructor = AssignmentFor(courseId, instructorId, now),
                CreatedAt = now,
                UpdatedAt = now
            };
            _db.CourseSections.Add(section);
            return SaveWithPeriod(transaction, section, nameof(CreateSection));
        }

        // A section has one instructor at a time. The current period ends and a new one starts; also used to assign someone
        // again after the section's assignment was ended.
        [HttpPost]
        public IActionResult AssignInstructor(int sectionId, int instructorId)
        {
            using var transaction = _db.Database.BeginTransaction(IsolationLevel.Serializable);
            var section = _db.CourseSections.Include(s => s.CourseInstructor).FirstOrDefault(s => s.Id == sectionId);
            if (section == null)
            {
                return NotFound(SectionNotFoundMessage);
            }
            if (!IsActiveUserInRole(instructorId, AppRoles.Instructor))
            {
                return BadRequest(InvalidInstructorMessage);
            }
            var previous = section.CourseInstructor;
            if (previous.InstructorId == instructorId && previous.EndedAt == null)
            {
                return Ok();
            }
            var now = EntityTimestamps.Now();
            EndPeriod(previous, section.Id, now);
            section.CourseInstructor = AssignmentFor(section.CourseId, instructorId, now);
            section.UpdatedAt = now;
            return SaveWithPeriod(transaction, section, nameof(AssignInstructor));
        }

        [HttpPost]
        public IActionResult DeleteSection(int id)
        {
            using var transaction = _db.Database.BeginTransaction(IsolationLevel.Serializable);
            var section = _db.CourseSections.Include(s => s.CourseInstructor).FirstOrDefault(s => s.Id == id);
            if (section == null)
            {
                return NotFound(SectionNotFoundMessage);
            }
            if (_db.CourseEnrollments.Any(e => e.CourseSectionId == id))
            {
                return Conflict(SectionHasStudentsMessage);
            }
            // Ended periods say who taught this section and when; that must not be lost with the section.
            var periods = _db.CourseInstructors.Where(a => a.CourseSectionId == id).ToList();
            if (section.CourseInstructor.EndedAt != null || periods.Any(a => a.EndedAt != null))
            {
                return Conflict(SectionHasHistoryMessage);
            }
            EndPeriod(section.CourseInstructor, section.Id, EntityTimestamps.Now());
            periods.ForEach(a => a.CourseSectionId = null);
            // The two tables reference each other, so the link is cleared first.
            if (!InputValidation.TrySaveChanges(_db, _logger, nameof(DeleteSection)))
            {
                return Conflict(InputValidation.DeleteFailedMessage);
            }
            _db.CourseSections.Remove(section);
            return Save(transaction, nameof(DeleteSection), InputValidation.DeleteFailedMessage);
        }

        // Ends an instructor's period, e.g. after the semester. The section keeps showing who taught it, but the instructor
        // loses the section and its course's CLOs. The row is kept as history, and its end date is never changed again.
        [HttpPost]
        public IActionResult EndAssignment(int id)
        {
            using var transaction = _db.Database.BeginTransaction(IsolationLevel.Serializable);
            var assignment = _db.CourseInstructors.Find(id);
            if (assignment == null)
            {
                return NotFound("Assignment not found. / التعيين غير موجود.");
            }
            assignment.EndedAt ??= EntityTimestamps.Now();
            return Save(transaction, nameof(EndAssignment));
        }

        [HttpPost]
        public IActionResult EnrollStudent(int sectionId, int studentId, bool allowOutOfProgram, string? overrideReason)
        {
            overrideReason = overrideReason?.Trim();
            using var transaction = _db.Database.BeginTransaction(IsolationLevel.Serializable);
            var section = _db.CourseSections.AsNoTracking().FirstOrDefault(s => s.Id == sectionId);
            if (section == null)
            {
                return NotFound(SectionNotFoundMessage);
            }
            if (!IsActiveUserInRole(studentId, AppRoles.Student))
            {
                return BadRequest(InvalidStudentMessage);
            }
            if (_db.CourseEnrollments.Any(e => e.StudentId == studentId && e.CourseSectionId == sectionId))
            {
                return Conflict(AlreadyInSectionMessage);
            }
            if (HasOtherEnrollmentInTerm(studentId, section.CourseId, section.AcademicYear, section.Semester, exceptId: 0))
            {
                return Conflict(AlreadyInCourseMessage);
            }
            // program_courses decides which courses belong to a program (IP16-D1), shared courses included.
            var programId = _db.Users.Where(u => u.Id == studentId).Select(u => u.ProgramId).First();
            var outOfProgram = !programId.HasValue || !_programs.IsLinkedToProgram(section.CourseId, programId.Value);
            if (outOfProgram)
            {
                if (!allowOutOfProgram || string.IsNullOrEmpty(overrideReason))
                {
                    return Conflict(OutOfProgramMessage);
                }
                if (InputValidation.TooLong<CourseEnrollment>(_db, nameof(CourseEnrollment.OverrideReason), overrideReason))
                {
                    return BadRequest(ReasonTooLongMessage);
                }
            }
            var now = EntityTimestamps.Now();
            _db.CourseEnrollments.Add(new CourseEnrollment
            {
                StudentId = studentId,
                CourseSectionId = section.Id,
                CourseId = section.CourseId,
                AcademicYear = section.AcademicYear,
                Semester = section.Semester,
                Status = EnrollmentStatuses.Active,
                OutOfProgram = outOfProgram,
                OverrideByUserId = outOfProgram ? CourseAssignmentScope.UserId(User) : null,
                OverrideReason = outOfProgram ? overrideReason : null,
                CreatedAt = now,
                UpdatedAt = now
            });
            return Save(transaction, nameof(EnrollStudent));
        }

        [HttpPost]
        public IActionResult SetEnrollmentStatus(int id, string? status)
        {
            var canonicalStatus = EnrollmentStatuses.Normalize(status);
            if (canonicalStatus == null)
            {
                return BadRequest(InvalidStatusMessage);
            }
            using var transaction = _db.Database.BeginTransaction(IsolationLevel.Serializable);
            var enrollment = _db.CourseEnrollments.Find(id);
            if (enrollment == null)
            {
                return NotFound("Enrollment not found. / التسجيل غير موجود.");
            }
            if (enrollment.Status == canonicalStatus)
            {
                return Ok();
            }
            // Leaving Withdrawn makes the record count again, so the enrollment rules apply again.
            if (enrollment.Status == EnrollmentStatuses.Withdrawn)
            {
                if (!IsActiveUserInRole(enrollment.StudentId, AppRoles.Student))
                {
                    return BadRequest(InvalidStudentMessage);
                }
                if (HasOtherEnrollmentInTerm(enrollment.StudentId, enrollment.CourseId, enrollment.AcademicYear, enrollment.Semester, enrollment.Id))
                {
                    return Conflict(AlreadyInCourseMessage);
                }
            }
            enrollment.Status = canonicalStatus;
            enrollment.UpdatedAt = EntityTimestamps.Now();
            return Save(transaction, nameof(SetEnrollmentStatus));
        }

        private bool IsActiveUserInRole(int userId, string role) =>
            _db.Users.Any(u => u.Id == userId && u.Role == role && u.IsActive != false);

        private bool HasOtherEnrollmentInTerm(int studentId, int courseId, string academicYear, string semester, int exceptId) =>
            _db.CourseEnrollments.Any(e => e.StudentId == studentId && e.CourseId == courseId && e.Id != exceptId
                                           && e.AcademicYear == academicYear && e.Semester == semester
                                           && e.Status != EnrollmentStatuses.Withdrawn);

        // A new row for every period. The one exception is an assignment still in force that never had a section (made
        // before sections existed): its first section joins it. An ended row is never used again.
        private CourseInstructor AssignmentFor(int courseId, int instructorId, DateTime now) =>
            _db.CourseInstructors
                .Where(a => a.CourseId == courseId && a.InstructorId == instructorId && a.EndedAt == null
                            && a.CourseSectionId == null && !a.CourseSections.Any())
                .OrderBy(a => a.Id)
                .FirstOrDefault()
            ?? new CourseInstructor { CourseId = courseId, InstructorId = instructorId, CreatedAt = now };

        // Keeps an end date that is already set. A row shared with another section (possible only for rows made before
        // course_section_id existed) stays in force for that section.
        private void EndPeriod(CourseInstructor assignment, int sectionId, DateTime now)
        {
            if (!_db.CourseSections.Any(s => s.CourseInstructorId == assignment.Id && s.Id != sectionId))
            {
                assignment.EndedAt ??= now;
            }
        }

        // The section and its instructor row reference each other, so the row gets the section's id in a second save.
        private IActionResult SaveWithPeriod(IDbContextTransaction transaction, CourseSection section, string operation)
        {
            if (!InputValidation.TrySaveChanges(_db, _logger, operation))
            {
                return Conflict(InputValidation.SaveFailedMessage);
            }
            section.CourseInstructor.CourseSectionId = section.Id;
            return Save(transaction, operation);
        }

        private IActionResult Save(IDbContextTransaction transaction, string operation, string failedMessage = InputValidation.SaveFailedMessage)
        {
            if (!InputValidation.TrySaveChanges(_db, _logger, operation))
            {
                return Conflict(failedMessage);
            }
            transaction.Commit();
            return Ok();
        }
    }
}
