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
    public class ProgramGoalController : Controller
    {
        private readonly AppDbContext _db;
        private readonly ProgramGoalService _service;
        public ProgramGoalController(AppDbContext db, ProgramGoalService service)
        {
            _db = db;
            _service = service;
        }

        [HttpGet]
        public IActionResult GetProgramGoals()
        {
            var programGoals = _db.ProgramGoals
                          .Include(x => x.Program)
                          .ToList();
            ViewBag.Programs = _db.Programs.ToList();
            return View(programGoals);
        }

        // The rules of the three writes are in ProgramGoalService. These actions only bind the form and choose the response.
        [HttpPost]
        [Authorize(Policy = AppPolicies.AdminOnly)]
        [DeadlockConflict(InputValidation.DeadlockMessage)]
        public IActionResult CreateProgramGoal(string code,string TitleEn,string TitleAr, string DescriptionAr, string DescriptionEn,int programId)
        {
            // OBE-25: a programId that fails conversion binds to 0, which the service refuses.
            var result = _service.Create(programId, new ProgramGoalFields(code, TitleEn, TitleAr, DescriptionEn, DescriptionAr));
            return Refusal(result) ?? Ok();
        }

        [HttpPost]
        [Authorize(Policy = AppPolicies.AdminOnly)]
        [DeadlockConflict(InputValidation.DeadlockMessage)]
        public IActionResult EditProgramGoal(int id, string code,string TitleEn,string TitleAr, string DescriptionAr, string DescriptionEn, int? programId)
        {
            var result = _service.Edit(id, new ProgramGoalFields(code, TitleEn, TitleAr, DescriptionEn, DescriptionAr), programId);
            return Refusal(result) ?? Ok(result.Goal);
        }

        [HttpPost]
        [Authorize(Policy = AppPolicies.AdminOnly)]
        [DeadlockConflict(InputValidation.DeadlockMessage)]
        public IActionResult DeleteProgramGoal(int id)
        {
            return Refusal(_service.Delete(id)) ?? Ok("Program Goal deleted successfully");
        }

        /// <summary>The response to a write that was refused, or null when it was saved.</summary>
        private IActionResult? Refusal(ProgramGoalResult result) => result.Status switch
        {
            ProgramGoalStatus.Saved => null,
            ProgramGoalStatus.Invalid => BadRequest(result.Message),
            ProgramGoalStatus.NotFound => NotFound(result.Message),
            ProgramGoalStatus.Conflict => Conflict(result.Message),
            _ => throw new InvalidOperationException($"Unknown result {result.Status}.")
        };
    }
}
