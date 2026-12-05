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
    public class CollegeGoalController : Controller
    {
        private readonly AppDbContext _db;
        private readonly ILogger<CollegeGoalController> _logger;
        public CollegeGoalController(AppDbContext db, ILogger<CollegeGoalController> logger)
        {
            _db = db;
            _logger = logger;
        }

        // OBE-15: same rule for create and update. The form requires code and both titles; descriptions are optional.
        // Returns an error response, or null when valid.
        private IActionResult? ValidateCollegeGoal(CollegeGoalInput college)
        {
            if (InputValidation.AnyBlank(college.Code, college.TitleEn, college.TitleAr))
            {
                return BadRequest("Invalid input");
            }
            if (InputValidation.TooLong<CollegeGoal>(_db, nameof(CollegeGoal.Code), college.Code)
                || InputValidation.TooLong<CollegeGoal>(_db, nameof(CollegeGoal.TitleEn), college.TitleEn)
                || InputValidation.TooLong<CollegeGoal>(_db, nameof(CollegeGoal.TitleAr), college.TitleAr))
            {
                return BadRequest("One or more fields are too long.");
            }
            return null;
        }
        public IActionResult GetAllCollage()
        {
            // OBE-23: CollegeGoalProgramGoal.ProgramGoal is nullable (nullable FK), so the lambda chain
            // ThenInclude(b => b.ProgramGoal).ThenInclude(c => c.Program) raised CS8602. The include path is the same,
            // written as a nameof-checked string, which EF Core loads identically (a missing ProgramGoal is simply not followed).
            var collegeGoals = _db.CollegeGoals
                .Include($"{nameof(CollegeGoal.CollegeGoalProgramGoals)}.{nameof(CollegeGoalProgramGoal.ProgramGoal)}.{nameof(ProgramGoal.Program)}")
                .ToList();
            // OBE-26: ViewBag.CollegeGoals was set here but never read; the view uses the model.
            ViewBag.Programs = _db.Programs.ToList();
            // OBE-08: the modal links a College Goal to a Program Goal (college_goal_program_goal.program_goal_id),
            // so it must list Program Goals, not Programs.
            ViewBag.ProgramGoals = _db.ProgramGoals.Include(pg => pg.Program).OrderBy(pg => pg.ProgramId).ThenBy(pg => pg.Code).ToList();
            return View(collegeGoals);
        }


            [HttpPost]
            [Authorize(Policy = AppPolicies.AdminOnly)]
            public IActionResult CreateCollage(CollegeGoalInput college, int programGoalId)
            {
                if (college == null)
                {
                    return BadRequest("Invalid course goal data.");
                }
                var invalid = ValidateCollegeGoal(college);
                if (invalid != null)
                {
                    return invalid;
                }

                // OBE-08: the FK points to program_goals, so validate a real ProgramGoal id (not a Program id).
                if (programGoalId <= 0 || !_db.ProgramGoals.Any(pg => pg.Id == programGoalId))
                {
                    return BadRequest("Invalid Program Goal ID.");
                }


                // OBE-12: copy only the allowed fields (Id, timestamps and links can no longer be posted).
                // OBE-24: UTC timestamps, like the other entities.
                var now = EntityTimestamps.Now();
                var newCollegeGoal = new CollegeGoal
                {
                    Code = college.Code,
                    TitleAr = college.TitleAr,
                    TitleEn = college.TitleEn,
                    DescriptionAr = college.DescriptionAr,
                    DescriptionEn = college.DescriptionEn,
                    CreatedAt = now,
                    UpdatedAt = now
                };

                newCollegeGoal.CollegeGoalProgramGoals.Add(new CollegeGoalProgramGoal
                {
                    ProgramGoalId = programGoalId,
                    CreatedAt = now
                });

                _db.CollegeGoals.Add(newCollegeGoal);
                // OBE-14: the exception is logged server-side only; the client gets a generic message
                // (it used to receive the raw SQL Server error text).
                if (!InputValidation.TrySaveChanges(_db, _logger, nameof(CreateCollage)))
                {
                    return Conflict(InputValidation.SaveFailedMessage);
                }
                return Ok();
            }
        
        [HttpPost]
        [Authorize(Policy = AppPolicies.AdminOnly)]
        public IActionResult UpdateCollage(CollegeGoalInput college, int? programGoalId)
        {
            if (college == null || college.Id <= 0)
            {
                return BadRequest("Invalid course goal data.");
            }
            // OBE-15: validate before loading, so invalid input never overwrites the stored goal.
            var invalid = ValidateCollegeGoal(college);
            if (invalid != null)
            {
                return invalid;
            }
            // OBE-08: programGoalId is optional (omitted = links unchanged); when sent it must be a real ProgramGoal id.
            if (programGoalId.HasValue && (programGoalId <= 0 || !_db.ProgramGoals.Any(pg => pg.Id == programGoalId)))
            {
                return BadRequest("Invalid Program Goal ID.");
            }
            var existingCollegeGoal = _db.CollegeGoals.Include(c => c.CollegeGoalProgramGoals).FirstOrDefault(c => c.Id == college.Id);
            // OBE-15: an unknown id used to return 200 OK although nothing was saved.
            if (existingCollegeGoal == null)
            {
                return NotFound("College goal is not exists.");
            }
            var linkChanged = false;
            if (programGoalId.HasValue && !existingCollegeGoal.CollegeGoalProgramGoals.Any(l => l.ProgramGoalId == programGoalId))
            {
                // The form edits a single link. Refuse rather than silently drop links it cannot show.
                if (existingCollegeGoal.CollegeGoalProgramGoals.Count > 1)
                {
                    return BadRequest("This college goal is linked to several program goals; its link cannot be changed from this form.");
                }
                _db.CollegeGoalProgramGoals.RemoveRange(existingCollegeGoal.CollegeGoalProgramGoals);
                existingCollegeGoal.CollegeGoalProgramGoals.Add(new CollegeGoalProgramGoal
                {
                    ProgramGoalId = programGoalId,
                    CreatedAt = EntityTimestamps.Now()
                });
                linkChanged = true;
            }
            existingCollegeGoal.Code = college.Code;
            existingCollegeGoal.TitleAr = college.TitleAr;
            existingCollegeGoal.TitleEn = college.TitleEn;
            existingCollegeGoal.DescriptionAr = college.DescriptionAr;
            existingCollegeGoal.DescriptionEn = college.DescriptionEn;
            // OBE-24: UpdatedAt (UTC) only when a field or the program goal link really changed.
            if (EntityTimestamps.HasChanges(_db, existingCollegeGoal) || linkChanged)
            {
                existingCollegeGoal.UpdatedAt = EntityTimestamps.Now();
            }
            if (!InputValidation.TrySaveChanges(_db, _logger, nameof(UpdateCollage)))
            {
                return Conflict(InputValidation.SaveFailedMessage);
            }
            return Ok();
        }
        [HttpPost]
        [Authorize(Policy = AppPolicies.AdminOnly)]
        public IActionResult DeleteCollage(int id)
        {
            // OBE-17: a missing or non-numeric id binds to 0; reject it before querying.
            if (id <= 0)
            {
                return BadRequest("Invalid ID.");
            }
            var collegeGoal = _db.CollegeGoals.Find(id);
            if (collegeGoal == null)
            {
              return NotFound("College goal is not exists.");
            }
            _db.CollegeGoals.Remove(collegeGoal);
            // OBE-17: a database refusal is logged server-side; the client gets a generic message.
            if (!InputValidation.TrySaveChanges(_db, _logger, nameof(DeleteCollage)))
            {
                return Conflict(InputValidation.DeleteFailedMessage);
            }
            return Ok();
        }

    }
}
