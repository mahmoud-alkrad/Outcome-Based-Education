using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OBE.Models;
using OBE.Security;
using OBE.Validation;

namespace OBE.Controllers
{
    [Authorize(Policy = AppPolicies.AdminOrInstructor)]
    public class CourseController : Controller
    {
        private readonly AppDbContext _db;
        private readonly ILogger<CourseController> _logger;
        public CourseController(AppDbContext db, ILogger<CourseController> logger)
        {
            _db = db;
            _logger = logger;
        }

        // OBE-15 / OBE-19 / OBE-13: one rule for create and edit. Returns an error response, or null when valid.
        private IActionResult? ValidateCourse(string Code, string NameEn, string NameAr, int programId, decimal? Mark)
        {
            if (InputValidation.AnyBlank(Code, NameEn, NameAr))
            {
                return BadRequest("Invalid input");
            }
            if (InputValidation.TooLong<Course>(_db, nameof(Course.Code), Code)
                || InputValidation.TooLong<Course>(_db, nameof(Course.NameEn), NameEn)
                || InputValidation.TooLong<Course>(_db, nameof(Course.NameAr), NameAr))
            {
                return BadRequest("One or more fields are too long.");
            }
            // OBE-19: Mark is bound as decimal? so an empty or non-numeric value is null (rejected), not 0.
            if (!InputValidation.IsValidMark(Mark))
            {
                return BadRequest(InputValidation.InvalidMarkMessage);
            }
            // OBE-13: courses.program_id is a foreign key; a missing/unknown program used to fail with a 500.
            if (programId <= 0 || !_db.Programs.Any(p => p.Id == programId))
            {
                return BadRequest("Invalid Program ID.");
            }
            return null;
        }
        public IActionResult GetAllCourse()
        {
            var courses = _db.Courses.Include(x=>x.Program).ToList();
            ViewBag.Programs = _db.Programs.ToList();
            return View(courses);
        }
        [HttpPost]
        [Authorize(Policy = AppPolicies.AdminOnly)]
        public IActionResult CreateCourse(string Code,string NameEn,string NameAr,int programId,decimal? Mark)
        {
            var invalid = ValidateCourse(Code, NameEn, NameAr, programId, Mark);
            if (invalid != null)
            {
                return invalid;
            }
            // OBE-25: the ModelState.IsValid block that was here could never fail: only primitives are bound,
            // and a value that fails conversion (programId, Mark) is already rejected by ValidateCourse above.
            var now = EntityTimestamps.Now();
            var course = new OBE.Models.Course
            {
                Code = Code,
               NameEn = NameEn,
               NameAr = NameAr,
               ProgramId= programId,
               Mark= Mark,
                CreatedAt = now,
               UpdatedAt= now
            };
            _db.Courses.Add(course);
            if (!InputValidation.TrySaveChanges(_db, _logger, nameof(CreateCourse)))
            {
                return Conflict(InputValidation.SaveFailedMessage);
            }
            return Ok();


        }
        // NEW-02: returned when an edit asks to move a course whose CLOs are mapped to PLOs to another program.
        private const string CourseHasMappingsMessage =
            "The program of this course cannot be changed because its course goals (CLOs) are mapped to program goals (PLOs). Remove those mappings first. / " +
            "لا يمكن تغيير برنامج هذا المقرر لأن أهدافه (CLOs) مرتبطة بأهداف البرنامج (PLOs). يرجى إزالة هذه الارتباطات أولاً.";

        [HttpPost]
        [Authorize(Policy = AppPolicies.AdminOnly)]
        public IActionResult EditCourse(int id, string Code, string NameEn, string NameAr,decimal? Mark ,int programId)
        {
            // OBE-15 / OBE-19: validate before loading, so invalid input never overwrites the stored course.
            if (id <= 0)
            {
                return BadRequest("Invalid ID.");
            }
            var invalid = ValidateCourse(Code, NameEn, NameAr, programId, Mark);
            if (invalid != null)
            {
                return invalid;
            }
            var course = _db.Courses.Find(id);
            if (course == null)
            {
                return NotFound("the Id is not exists");
            }
            // NEW-02: moving a course to another program while its CLOs are mapped to PLOs (program_goal_course_goal)
            // would turn those mappings into cross-program mappings, which the application cannot create or repair
            // (same rule as OBE-16 for PLOs). A course without such mappings can still be moved; same program = unchanged.
            if (programId != course.ProgramId && _db.ProgramGoalCourseGoals.Any(m => m.CourseGoal!.CourseId == id))
            {
                return Conflict(CourseHasMappingsMessage);
            }
            course.Code = Code;
            course.NameEn = NameEn;
            course.NameAr = NameAr;
            course.ProgramId = programId;
            course.Mark = Mark;
            // OBE-24: UpdatedAt in UTC (was DateTime.Now) and only when something really changed; CreatedAt is never touched.
            if (EntityTimestamps.HasChanges(_db, course))
            {
                course.UpdatedAt = EntityTimestamps.Now();
            }
            if (!InputValidation.TrySaveChanges(_db, _logger, nameof(EditCourse)))
            {
                return Conflict(InputValidation.SaveFailedMessage);
            }
            return Ok(course);
        }
        [HttpPost]
        [Authorize(Policy = AppPolicies.AdminOnly)]
        public IActionResult DeleteCourse(int Id)
        {
            // OBE-17: a missing or non-numeric id binds to 0; reject it before querying.
            if (Id <= 0)
            {
                return BadRequest("Invalid ID.");
            }
            var course = _db.Courses.Find(Id);
            if (course == null)
            {
                return NotFound();
            }
            _db.Courses.Remove(course);
            // OBE-17: a database refusal is logged server-side; the client gets a generic message.
            if (!InputValidation.TrySaveChanges(_db, _logger, nameof(DeleteCourse)))
            {
                return Conflict(InputValidation.DeleteFailedMessage);
            }
            return Ok();
        }
    }
}
