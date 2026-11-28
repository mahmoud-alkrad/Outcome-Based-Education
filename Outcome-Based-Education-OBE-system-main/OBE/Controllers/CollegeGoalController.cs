using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OBE.Models;
using OBE.Security;

namespace OBE.Controllers
{
    [Authorize(Policy = AppPolicies.AdminOrInstructor)]
    public class CollegeGoalController : Controller
    {
        private readonly AppDbContext _db;
        public CollegeGoalController(AppDbContext db)
        {
            _db = db;
        }
        public IActionResult GetAllCollage()
        {
            var collegeGoals = _db.CollegeGoals.Include(x =>x.CollegeGoalProgramGoals).ThenInclude(b=>b.ProgramGoal).ThenInclude(c=>c.Program).ToList();
            ViewBag.CollegeGoals = collegeGoals;
            ViewBag.Programs = _db.Programs.ToList();
            // OBE-08: the modal links a College Goal to a Program Goal (college_goal_program_goal.program_goal_id),
            // so it must list Program Goals, not Programs.
            ViewBag.ProgramGoals = _db.ProgramGoals.Include(pg => pg.Program).OrderBy(pg => pg.ProgramId).ThenBy(pg => pg.Code).ToList();
            return View(collegeGoals);
        }


            [HttpPost]
            [Authorize(Policy = AppPolicies.AdminOnly)]
            public IActionResult CreateCollage(CollegeGoal college, int programGoalId)
            {
                if (college == null)
                {
                    return BadRequest("Invalid course goal data.");
                }

                // OBE-08: the FK points to program_goals, so validate a real ProgramGoal id (not a Program id).
                if (programGoalId <= 0 || !_db.ProgramGoals.Any(pg => pg.Id == programGoalId))
                {
                    return BadRequest("Invalid Program Goal ID.");
                }


                college.CreatedAt = DateTime.Now;


                college.CollegeGoalProgramGoals = new List<CollegeGoalProgramGoal>();


                college.CollegeGoalProgramGoals.Add(new CollegeGoalProgramGoal
                {
                    ProgramGoalId = programGoalId,
                    CreatedAt = DateTime.Now
                   
                });

                try
                {
                  
                    _db.CollegeGoals.Add(college);
                    _db.SaveChanges();
                    return Ok();
                }
                catch (Exception ex)
                {
                   
                    return BadRequest($"Error saving data: {ex.InnerException?.Message ?? ex.Message}");
                }
            }
        
        [HttpPost]
        [Authorize(Policy = AppPolicies.AdminOnly)]
        public IActionResult UpdateCollage(CollegeGoal college, int? programGoalId)
        {
            if (college == null || college.Id == 0)
            {
                return BadRequest("Invalid course goal data.");
            }
            // OBE-08: programGoalId is optional (omitted = links unchanged); when sent it must be a real ProgramGoal id.
            if (programGoalId.HasValue && (programGoalId <= 0 || !_db.ProgramGoals.Any(pg => pg.Id == programGoalId)))
            {
                return BadRequest("Invalid Program Goal ID.");
            }
            var existingCollegeGoal = _db.CollegeGoals.Include(c => c.CollegeGoalProgramGoals).FirstOrDefault(c => c.Id == college.Id);
                if (existingCollegeGoal != null)
                {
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
                            CreatedAt = DateTime.Now
                        });
                    }
                    existingCollegeGoal.Code = college.Code;
                    existingCollegeGoal.TitleAr = college.TitleAr;
                    existingCollegeGoal.TitleEn = college.TitleEn;
                    existingCollegeGoal.DescriptionAr = college.DescriptionAr;
                    existingCollegeGoal.DescriptionEn = college.DescriptionEn;
                    existingCollegeGoal.UpdatedAt = DateTime.Now;
                    _db.SaveChanges();
                }
             
            
            return Ok();
        }
        [HttpPost]
        [Authorize(Policy = AppPolicies.AdminOnly)]
        public IActionResult DeleteCollage(int id)
        {
            var collegeGoal = _db.CollegeGoals.Find(id);
            if (collegeGoal == null)
            {
              return NotFound("College goal is not exists.");
            }
            _db.CollegeGoals.Remove(collegeGoal);
            _db.SaveChanges();
            return Ok();
        }

    }
}
