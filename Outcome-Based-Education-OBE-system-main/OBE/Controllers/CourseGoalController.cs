using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OBE.Models;
using OBE.Models.Inputs;
using OBE.Security;
using OBE.Validation;

namespace OBE.Controllers
{
    [Authorize(Policy = AppPolicies.AdminOrInstructor)]
    public class CourseGoalController : Controller
    {
        private readonly AppDbContext _db;
        private readonly ILogger<CourseGoalController> _logger;
        public CourseGoalController(AppDbContext db, ILogger<CourseGoalController> logger)
        {
            _db = db;
            _logger = logger;
        }

        // NEW-03: returned when an update asks to move a CLO that is mapped to PLOs to a course in another program.
        private const string CourseGoalHasMappingsMessage =
            "This course goal (CLO) cannot be moved to a course in another program because it is mapped to program goals (PLOs). Remove those mappings first. / " +
            "لا يمكن نقل هدف المقرر (CLO) إلى مقرر في برنامج آخر لأنه مرتبط بأهداف البرنامج (PLOs). يرجى إزالة هذه الارتباطات أولاً.";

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

        public IActionResult GetCourseGoals()
        {
          var courseGoals = _db.CourseGoals.Include(x=>x.Course).ToList();
            ViewBag.Course = _db.Courses.ToList();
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
            var existingCourseGoal = _db.CourseGoals.Find(courseGoal.Id);
            if (existingCourseGoal == null)
            {
                return NotFound("Course goal not found.");
            }
            // NEW-03: moving a mapped CLO to a course in another program would turn its PLO mappings
            // (program_goal_course_goal) into cross-program mappings. The target course was validated above.
            if (courseGoal.CourseId != existingCourseGoal.CourseId)
            {
                var currentProgramId = _db.Courses.Where(c => c.Id == existingCourseGoal.CourseId).Select(c => c.ProgramId).FirstOrDefault();
                var targetProgramId = _db.Courses.Where(c => c.Id == courseGoal.CourseId).Select(c => c.ProgramId).FirstOrDefault();
                if (targetProgramId != currentProgramId && _db.ProgramGoalCourseGoals.Any(m => m.CourseGoalId == existingCourseGoal.Id))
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
