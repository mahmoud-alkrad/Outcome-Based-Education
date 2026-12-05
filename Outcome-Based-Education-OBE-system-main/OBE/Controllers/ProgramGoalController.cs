using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OBE.Models;
using OBE.Security;
using OBE.Validation;

namespace OBE.Controllers
{
    [Authorize(Policy = AppPolicies.AdminOrInstructor)]
    public class ProgramGoalController : Controller
    {
        private readonly AppDbContext _db;
        private readonly ILogger<ProgramGoalController> _logger;
        public ProgramGoalController(AppDbContext db, ILogger<ProgramGoalController> logger)
        {
            _db = db;
            _logger = logger;
        }

        // OBE-15: column lengths from AppDbContext, shared by create and edit.
        private bool AnyTooLong(string code, string TitleEn, string TitleAr) =>
            InputValidation.TooLong<ProgramGoal>(_db, nameof(ProgramGoal.Code), code)
            || InputValidation.TooLong<ProgramGoal>(_db, nameof(ProgramGoal.TitleEn), TitleEn)
            || InputValidation.TooLong<ProgramGoal>(_db, nameof(ProgramGoal.TitleAr), TitleAr);
        [HttpGet]
        public IActionResult GetProgramGoals()
        {
            var programGoals = _db.ProgramGoals
                          .Include(x => x.Program) // عشان تجيب اسم البرنامج المرتبط
                          .ToList();
            ViewBag.Programs = _db.Programs.ToList();
            return View(programGoals);
        }
        [HttpPost]
        [Authorize(Policy = AppPolicies.AdminOnly)]
        public IActionResult CreateProgramGoal(string code,string TitleEn,string TitleAr, string DescriptionAr, string DescriptionEn,int programId)
        {
            // OBE-15: whitespace-only values are rejected too (same rule as EditProgramGoal).
            if (InputValidation.AnyBlank(code, TitleAr, TitleEn, DescriptionEn, DescriptionAr))
            {
                return BadRequest("Invalid input");
            }
            if (AnyTooLong(code, TitleEn, TitleAr))
            {
                return BadRequest("One or more fields are too long.");
            }
            // OBE-13: program_goals.program_id is a foreign key; a missing/unknown program used to fail with a 500.
            if (programId <= 0 || !_db.Programs.Any(p => p.Id == programId))
            {
                return BadRequest("Invalid Program ID.");
            }
            // OBE-25: the ModelState.IsValid block that was here could never fail: only strings and programId are
            // bound, and a programId that fails conversion binds to 0, which is already rejected above.
            var now = EntityTimestamps.Now();
            var programGoal = new OBE.Models.ProgramGoal
            {
                Code = code,
               TitleEn = TitleEn,
               TitleAr = TitleAr,
              DescriptionAr = DescriptionAr,
                DescriptionEn = DescriptionEn,
                ProgramId= programId,
               CreatedAt = now,
               UpdatedAt= now
            };
            _db.ProgramGoals.Add(programGoal);
            if (!InputValidation.TrySaveChanges(_db, _logger, nameof(CreateProgramGoal)))
            {
                return Conflict(InputValidation.SaveFailedMessage);
            }
            return Ok();

        }
        // OBE-16: returned when an edit asks to move a PLO to another program.
        private const string ProgramChangeNotAllowedMessage =
            "The program of a program goal (PLO) cannot be changed. Create the PLO in the other program instead. / " +
            "لا يمكن تغيير برنامج هدف البرنامج (PLO). أنشئ هدف البرنامج في البرنامج الآخر بدلاً من ذلك.";

        [HttpPost]
        [Authorize(Policy = AppPolicies.AdminOnly)]
        public IActionResult EditProgramGoal(int id, string code,string TitleEn,string TitleAr, string DescriptionAr, string DescriptionEn, int? programId)
        {
            // Phase 6: a missing, empty or non-numeric id binds to 0 and used to return 404. Like the other edit
            // endpoints it is now rejected with 400 before any query; a valid id that does not exist is still 404.
            if (id <= 0)
            {
                return BadRequest("Invalid ID.");
            }
            // OBE-07: parameter names now match the posted form fields (DescriptionAr/DescriptionEn).
            // Same required-field rule as CreateProgramGoal, so a missing field can never null out stored data.
            if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(TitleAr) || string.IsNullOrWhiteSpace(TitleEn) || string.IsNullOrWhiteSpace(DescriptionEn) || string.IsNullOrWhiteSpace(DescriptionAr))
            {
                return BadRequest("Invalid input");
            }
            if (AnyTooLong(code, TitleEn, TitleAr))
            {
                return BadRequest("One or more fields are too long.");
            }

            var existingProgramGoal = _db.ProgramGoals.Find(id);
            if (existingProgramGoal == null)
            {
                return NotFound("Program Goal not found");
            }
            // OBE-16: a PLO's program is fixed after creation. Moving it would turn its CLO mappings
            // (program_goal_course_goal) into cross-program mappings that the application cannot create or repair.
            // A program id that differs from the stored one used to be ignored silently (200 OK); it is now refused.
            // Omitted (or the same program) = unchanged, as before.
            if (programId.HasValue && programId.Value != existingProgramGoal.ProgramId)
            {
                return BadRequest(ProgramChangeNotAllowedMessage);
            }

            existingProgramGoal.Code = code;
           existingProgramGoal.TitleEn = TitleEn;
           existingProgramGoal.TitleAr = TitleAr;
          existingProgramGoal.DescriptionAr = DescriptionAr;
            existingProgramGoal.DescriptionEn = DescriptionEn;
            // OBE-24: UpdatedAt only when something really changed; CreatedAt is never touched.
            if (EntityTimestamps.HasChanges(_db, existingProgramGoal))
            {
                existingProgramGoal.UpdatedAt = EntityTimestamps.Now();
            }
            if (!InputValidation.TrySaveChanges(_db, _logger, nameof(EditProgramGoal)))
            {
                return Conflict(InputValidation.SaveFailedMessage);
            }
            return Ok(existingProgramGoal);
        }
        [HttpPost]
        [Authorize(Policy = AppPolicies.AdminOnly)]
        public IActionResult DeleteProgramGoal(int id)
        {
            // OBE-17: a missing or non-numeric id binds to 0; reject it before querying.
            if (id <= 0)
            {
                return BadRequest("Invalid ID.");
            }
            var existingProgramGoal = _db.ProgramGoals.Find(id);
            if (existingProgramGoal == null)
            {
                return NotFound("Program Goal not found");
            }
            // OBE-17: program_goal_course_goal.program_goal_id does not cascade (NO ACTION), so a PLO that is still
            // mapped to a CLO cannot be deleted. Say so instead of letting the database refuse it.
            if (_db.ProgramGoalCourseGoals.Any(m => m.ProgramGoalId == id))
            {
                return Conflict(InputValidation.ProgramGoalHasMappingsMessage);
            }
            _db.ProgramGoals.Remove(existingProgramGoal);
            // OBE-17: kept for races (a mapping added after the check above) and any other refusal.
            // Logged server-side; the client gets a generic message.
            if (!InputValidation.TrySaveChanges(_db, _logger, nameof(DeleteProgramGoal)))
            {
                return Conflict(InputValidation.DeleteFailedMessage);
            }
            return Ok("Program Goal deleted successfully");
        }

    }
}
