using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OBE.Models;
using OBE.Security;
using OBE.Services;
using OBE.Validation;

namespace OBE.Controllers
{
    [Authorize(Policy = AppPolicies.AdminOrInstructor)]
    public class ProgramController : Controller
    {
        private readonly AppDbContext _db;
        private readonly ILogger<ProgramController> _logger;
        public ProgramController(AppDbContext db, ILogger<ProgramController> logger)
        {
            _db = db;
            _logger = logger;
        }

        // OBE-15: one rule for create and edit. Returns an error response, or null when the input is valid.
        private IActionResult? ValidateProgram(string code, string NameEn, string NameAr, bool? isActive)
        {
            if (InputValidation.AnyBlank(code, NameEn, NameAr) || !isActive.HasValue)
            {
                return BadRequest("Invalid input");
            }
            if (InputValidation.TooLong<OBE.Models.Program>(_db, nameof(OBE.Models.Program.Code), code)
                || InputValidation.TooLong<OBE.Models.Program>(_db, nameof(OBE.Models.Program.NameEn), NameEn)
                || InputValidation.TooLong<OBE.Models.Program>(_db, nameof(OBE.Models.Program.NameAr), NameAr))
            {
                return BadRequest("One or more fields are too long.");
            }
            return null;
        }

        [HttpGet]
        public IActionResult GetProgram()
        {
            var programs = _db.Programs.ToList();
            // Design system: read-only counts shown in the list (linked courses and PLOs per program).
            ViewBag.CourseCounts = _db.ProgramCourses.GroupBy(l => l.ProgramId)
                .Select(g => new { ProgramId = g.Key, Count = g.Count() })
                .ToDictionary(x => x.ProgramId, x => x.Count);
            ViewBag.PloCounts = _db.ProgramGoals.Where(g => g.ProgramId != null).GroupBy(g => g.ProgramId!.Value)
                .Select(g => new { ProgramId = g.Key, Count = g.Count() })
                .ToDictionary(x => x.ProgramId, x => x.Count);
            return View(programs);
        }
        [HttpPost]
        [Authorize(Policy = AppPolicies.AdminOnly)]
        public IActionResult CreateProgram(string code,string NameEn,string NameAr, bool? isActive)
        {
            // OBE-15: whitespace-only values and a missing/invalid isActive are rejected
            // (isActive used to fall back to false silently).
            var invalid = ValidateProgram(code, NameEn, NameAr, isActive);
            if (invalid != null)
            {
                return invalid;
            }
            // OBE-13: programs.code has a unique index; report a duplicate instead of a 500.
            if (_db.Programs.Any(p => p.Code == code))
            {
                return Conflict("A program with this code already exists.");
            }
            // OBE-24: UpdatedAt is set with CreatedAt (UTC), as for Courses and Program Goals; it used to come
            // from the database default getdate() (local time).
            var now = EntityTimestamps.Now();
           var program = new OBE.Models.Program
            {
                Code = code,
                NameEn = NameEn,
                NameAr = NameAr,
               IsActive = isActive,
               CreatedAt = now,
               UpdatedAt = now
            };
            _db.Programs.Add(program);
            if (!InputValidation.TrySaveChanges(_db, _logger, nameof(CreateProgram)))
            {
                return Conflict(InputValidation.SaveFailedMessage);
            }
            return Ok(program);
        }
        [HttpPost]
        [Authorize(Policy = AppPolicies.AdminOnly)]
        public IActionResult EditProgram(int id, string code, string NameEn, string NameAr, bool? isActive)
        {
            // OBE-15: validate before loading, so invalid input can never overwrite the stored program.
            if (id <= 0)
            {
                return BadRequest("Invalid ID.");
            }
            var invalid = ValidateProgram(code, NameEn, NameAr, isActive);
            if (invalid != null)
            {
                return invalid;
            }

            var existingProgram = _db.Programs.Find(id);

            if (existingProgram == null)
            {
                return NotFound("Program not found");
            }
            // OBE-13: unique programs.code
            if (_db.Programs.Any(p => p.Code == code && p.Id != id))
            {
                return Conflict("A program with this code already exists.");
            }

            existingProgram.Code = code;
            existingProgram.NameEn = NameEn;
            existingProgram.NameAr = NameAr;
            existingProgram.IsActive = isActive;
            // OBE-24: UpdatedAt only when something really changed; CreatedAt is never touched.
            if (EntityTimestamps.HasChanges(_db, existingProgram))
            {
                existingProgram.UpdatedAt = EntityTimestamps.Now();
            }

            if (!InputValidation.TrySaveChanges(_db, _logger, nameof(EditProgram)))
            {
                return Conflict(InputValidation.SaveFailedMessage);
            }

            return Ok(existingProgram);
        }
        [HttpPost]
        [Authorize(Policy = AppPolicies.AdminOnly)]
        [DeadlockConflict(InputValidation.DeadlockMessage)]
        public IActionResult DeleteProgram(int id)
        {
            // OBE-17: a missing or non-numeric id binds to 0; reject it before querying.
            if (id <= 0)
            {
                return BadRequest("Invalid ID.");
            }
            // The checks and the delete run in one serializable transaction: no coordinator, user, course link or PLO can be
            // added to the program between them.
            using var transaction = _db.Database.BeginTransaction(IsolationLevel.Serializable);
            AssignmentLocks.Program(_db, id);
            var program = _db.Programs.Find(id);

            if (program != null)
            {
                // D15: ended assignments are history and count too.
                if (_db.ProgramCoordinators.Any(a => a.ProgramId == id))
                {
                    return Conflict(InputValidation.ProgramHasCoordinatorRecordsMessage);
                }
                // OBE-17: check the foreign keys that do not cascade, so the user is told why the delete is refused.
                // users.program_id -> programs is NO ACTION.
                if (_db.Users.Any(u => u.ProgramId == id))
                {
                    return Conflict(InputValidation.ProgramHasUsersMessage);
                }
                // program_goal_course_goal.program_goal_id is NO ACTION: a PLO that is mapped to a CLO cannot be deleted. This
                // check names the mappings to CLOs outside the program; any other PLO is refused below (D17).
                if (_db.ProgramGoalCourseGoals.Any(m => m.ProgramGoal!.ProgramId == id
                        && (m.CourseGoal == null || m.CourseGoal.Course == null || m.CourseGoal.Course.ProgramId != id)))
                {
                    return Conflict(InputValidation.ProgramHasCrossProgramMappingsMessage);
                }
                // Phase 13.2 (PC-R12): program_courses has Restrict on both keys. A delete is refused when this program has
                // links, or when one of its own courses has links. Courses are never deleted with a program (Phase 16.7).
                if (_db.ProgramCourses.Any(pc => pc.ProgramId == id || pc.Course.ProgramId == id))
                {
                    return Conflict(InputValidation.ProgramHasCourseLinksMessage);
                }
                // D17: program_goals.program_id still cascades in the database, so only this check keeps the PLOs and their
                // college goal links.
                if (_db.ProgramGoals.Any(g => g.ProgramId == id))
                {
                    return Conflict(InputValidation.ProgramHasPlosMessage);
                }
                _db.Programs.Remove(program);
                // OBE-17: kept for any other refusal, e.g. a course whose program_id still names this program without a link.
                // Logged server-side; the client gets a generic message.
                if (!InputValidation.TrySaveChanges(_db, _logger, nameof(DeleteProgram), rethrowDeadlock: true))
                {
                    return Conflict(InputValidation.DeleteFailedMessage);
                }
                transaction.Commit();
                return Ok(new { message = "Deleted" });
            }

            return NotFound();
        }
    }
}
