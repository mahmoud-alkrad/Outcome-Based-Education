using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OBE.Models;
using OBE.Models.Inputs;
using System.Data;
using OBE.Security;
using OBE.Services;
using OBE.Validation;

namespace OBE.Controllers
{
    [Authorize(Policy = AppPolicies.AdminOrInstructor)]
    public class CourseGoalController : Controller
    {
        private readonly AppDbContext _db;
        private readonly ILogger<CourseGoalController> _logger;
        private readonly CourseProgramScope _scope;
        public CourseGoalController(AppDbContext db, ILogger<CourseGoalController> logger, CourseProgramScope scope)
        {
            _db = db;
            _logger = logger;
            _scope = scope;
        }

        // NEW-03 (Phase 16.4, IP16-D2): returned when an update asks to move a CLO that is mapped to PLOs to a course that
        // is not linked (program_courses) to every program of those PLOs.
        private const string CourseGoalHasMappingsMessage =
            "This course goal (CLO) cannot be moved to this course because it is mapped to program goals (PLOs) of a program the course is not linked to. Remove those mappings first, or link the course to those programs. / " +
            "لا يمكن نقل هدف المقرر (CLO) إلى هذا المقرر لأنه مرتبط بأهداف (PLOs) برنامج غير مرتبط بهذا المقرر. يرجى إزالة هذه الارتباطات أولاً، أو ربط المقرر بتلك البرامج.";

        // O18: returned when an instructor asks to delete a CLO that is mapped to PLOs.
        private const string MappedCourseGoalDeleteMessage =
            "This course goal (CLO) cannot be deleted because it is mapped to one or more program goals (PLOs). Contact the system administrator. / " +
            "لا يمكن حذف هدف المقرر (CLO) لأنه مرتبط بهدف برنامج (PLO) واحد أو أكثر. يرجى التواصل مع مسؤول النظام.";

        // OBE-15 / OBE-13: same rule for create and update (the form requires course, code and both descriptions).
        // Returns an error response, or null when valid.
        private IActionResult? ValidateCourseGoal(CourseGoalInput courseGoal)
        {
            if (InputValidation.AnyBlank(courseGoal.Code, courseGoal.DescriptionEn, courseGoal.DescriptionAr))
            {
                return BadRequest("Invalid input");
            }
            if (InputValidation.TooLong<CourseGoal>(_db, nameof(CourseGoal.Code), courseGoal.Code))
            {
                return BadRequest("One or more fields are too long.");
            }
            // course_goals.course_id is a foreign key; a missing/unknown course used to fail with a 500.
            if (courseGoal.CourseId is not > 0 || !_db.Courses.Any(c => c.Id == courseGoal.CourseId))
            {
                return BadRequest("Invalid Course ID.");
            }
            return null;
        }

        // O20: every action below is limited to the courses assigned to the instructor (CourseAssignmentScope);
        // an administrator is not limited. The check is on the server, whatever id or CourseId the request carries.
        public IActionResult GetCourseGoals()
        {
            var courseGoals = CourseAssignmentScope.CourseGoalsFor(_db, User).Include(x => x.Course).ToList();
            ViewBag.Course = CourseAssignmentScope.CoursesFor(_db, User).ToList();
            return View(courseGoals);
        }
        [HttpPost]
        public IActionResult CreateCourseGoal(CourseGoalInput courseGoal)
        {
            if (courseGoal == null)
            {
                return BadRequest("Invalid course goal data.");
            }
            var invalid = ValidateCourseGoal(courseGoal);
            if (invalid != null)
            {
                return invalid;
            }
            if (!CourseAssignmentScope.CanManageCourseGoals(_db, User, courseGoal.CourseId))
            {
                return Forbid();
            }
            // OBE-12: copy only the allowed fields. Id, timestamps and nested Course/Program/ProgramGoal links
            // can no longer be posted (the bound entity graph used to be inserted as is).
            var now = EntityTimestamps.Now();
            var newCourseGoal = new CourseGoal
            {
                CourseId = courseGoal.CourseId,
                Code = courseGoal.Code,
                DescriptionAr = courseGoal.DescriptionAr,
                DescriptionEn = courseGoal.DescriptionEn,
                CreatedAt = now,
                UpdatedAt = now
            };
            _db.CourseGoals.Add(newCourseGoal);
            if (!InputValidation.TrySaveChanges(_db, _logger, nameof(CreateCourseGoal)))
            {
                return Conflict(InputValidation.SaveFailedMessage);
            }
            return Ok(newCourseGoal);
        }
        [HttpPost]
        public IActionResult UpdateCourseGoal(CourseGoalInput courseGoal)
        {
            if (courseGoal == null || courseGoal.Id <= 0)
            {
                return BadRequest("Invalid course goal data.");
            }
            var invalid = ValidateCourseGoal(courseGoal);
            if (invalid != null)
            {
                return invalid;
            }
            // Phase 16.4: the mapping check below and the save run in one serializable transaction, so a concurrent unlink
            // (ProgramCourseController, also serializable) cannot remove a link the check relied on. Disposed = rolled back.
            using var transaction = _db.Database.BeginTransaction(IsolationLevel.Serializable);
            var existingCourseGoal = _db.CourseGoals.Find(courseGoal.Id);
            if (existingCourseGoal == null)
            {
                return NotFound("Course goal not found.");
            }
            // O20: both the CLO's stored course and the requested one, so a CLO can be neither taken from nor moved to
            // a course that is not assigned to the instructor.
            if (!CourseAssignmentScope.CanManageCourseGoals(_db, User, existingCourseGoal.CourseId)
                || !CourseAssignmentScope.CanManageCourseGoals(_db, User, courseGoal.CourseId))
            {
                return Forbid();
            }
            // NEW-03 (Phase 16.4, IP16-D2): a CLO may only be mapped to PLOs of programs explicitly linked to its course.
            // A mapped CLO can therefore move only to a course linked (program_courses) to every program of its mapped
            // PLOs. Replaces the Course.ProgramId comparison, under which two shared courses (both NULL) looked equal.
            // A mapped PLO without a program cannot be checked against links, so the move is refused (conservative).
            // The target course was validated above.
            if (courseGoal.CourseId != existingCourseGoal.CourseId)
            {
                var mappedProgramIds = _db.ProgramGoalCourseGoals
                    .Where(m => m.CourseGoalId == existingCourseGoal.Id)
                    .Select(m => m.ProgramGoal == null ? null : m.ProgramGoal.ProgramId)
                    .Distinct()
                    .ToList();
                if (mappedProgramIds.Count > 0
                    && (mappedProgramIds.Any(p => !p.HasValue)
                        || !_scope.IsLinkedToAllPrograms(courseGoal.CourseId!.Value, mappedProgramIds.Select(p => p!.Value))))
                {
                    return Conflict(CourseGoalHasMappingsMessage);
                }
            }
            existingCourseGoal.Code = courseGoal.Code;
            existingCourseGoal.DescriptionAr = courseGoal.DescriptionAr;
            existingCourseGoal.DescriptionEn = courseGoal.DescriptionEn;
            existingCourseGoal.CourseId = courseGoal.CourseId;
            // OBE-24: UpdatedAt (UTC) only when something really changed; CreatedAt is never touched.
            if (EntityTimestamps.HasChanges(_db, existingCourseGoal))
            {
                existingCourseGoal.UpdatedAt = EntityTimestamps.Now();
            }
            if (!InputValidation.TrySaveChanges(_db, _logger, nameof(UpdateCourseGoal)))
            {
                return Conflict(InputValidation.SaveFailedMessage);
            }
            transaction.Commit();
            return Ok(existingCourseGoal);
        }
        [HttpPost]
        public IActionResult DeleteCourseGoal( int id)
        {
            // OBE-17: a missing or non-numeric id binds to 0; reject it before querying.
            if (id <= 0)
            {
                return BadRequest("Invalid ID.");
            }
            var courseGoal = _db.CourseGoals.Find(id);
            if (courseGoal == null)
            {
                return NotFound("Course goal not found.");
            }
            if (!CourseAssignmentScope.CanManageCourseGoals(_db, User, courseGoal.CourseId))
            {
                return Forbid();
            }
            // O18: instructors do not manage CLO-PLO mappings, and the database removes a CLO's mappings with it (cascade).
            // So only an administrator may delete a mapped CLO.
            if (!User.IsInRole(AppRoles.Admin) && _db.ProgramGoalCourseGoals.Any(m => m.CourseGoalId == id))
            {
                return Conflict(MappedCourseGoalDeleteMessage);
            }
            _db.CourseGoals.Remove(courseGoal);
            // OBE-17: a database refusal is logged server-side; the client gets a generic message.
            if (!InputValidation.TrySaveChanges(_db, _logger, nameof(DeleteCourseGoal)))
            {
                return Conflict(InputValidation.DeleteFailedMessage);
            }
            return Ok("Course goal deleted successfully.");

        }
        }
}
