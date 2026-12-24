using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OBE.Models;
using OBE.Security;
using OBE.Services;
using OBE.UI;
using OBE.Validation;

namespace OBE.Controllers
{
    // The PLOs of one assigned program: the coordinator sees them, and changes them while the program is active.
    // The rules of the writes are in ProgramGoalService, shared with the administrator. This controller only adds the scope,
    // which the service checks inside its transaction. The program of an existing PLO is read from the database, never from
    // the request. A program or PLO outside the scope is refused in the same way as one that does not exist.
    [Authorize(Policy = AppPolicies.ProgramCoordinatorOnly)]
    public class CoordinatorPloController : Controller
    {
        private readonly AppDbContext _db;
        private readonly ProgramGoalService _service;

        public CoordinatorPloController(AppDbContext db, ProgramGoalService service)
        {
            _db = db;
            _service = service;
        }

        // GET /CoordinatorPlo/Index/{programId}
        [HttpGet]
        public IActionResult Index([FromRoute(Name = "id")] int programId)
        {
            var programs = ProgramCoordinatorScope.ProgramsFor(_db, User);
            var page = CoordinatorQueries.Plos(programs.Where(p => p.Id == programId)).FirstOrDefault();
            if (page == null)
            {
                return Forbid();
            }
            page.AssignedPrograms = CoordinatorQueries.Programs(programs);
            return View(page);
        }

        // POST /CoordinatorPlo/Create/{programId}
        [HttpPost]
        [DeadlockConflict(InputValidation.DeadlockMessage)]
        public IActionResult Create([FromRoute(Name = "id")] int programId, [FromForm] string? code, [FromForm] string? titleEn,
            [FromForm] string? titleAr, [FromForm] string? descriptionEn, [FromForm] string? descriptionAr) =>
            Answer(_service.Create(programId, new ProgramGoalFields(code, titleEn, titleAr, descriptionEn, descriptionAr), Scope()));

        // The id comes only from the form, so an id in the address cannot replace it. No program is accepted.
        [HttpPost]
        [DeadlockConflict(InputValidation.DeadlockMessage)]
        public IActionResult Edit([FromForm] int id, [FromForm] string? code, [FromForm] string? titleEn,
            [FromForm] string? titleAr, [FromForm] string? descriptionEn, [FromForm] string? descriptionAr) =>
            Answer(_service.Edit(id, new ProgramGoalFields(code, titleEn, titleAr, descriptionEn, descriptionAr), programId: null, Scope()));

        [HttpPost]
        [DeadlockConflict(InputValidation.DeadlockMessage)]
        public IActionResult Delete([FromForm] int id) => Answer(_service.Delete(id, Scope()));

        private ProgramWriteScope Scope() =>
            new(ProgramCoordinatorScope.ProgramsFor(_db, User), ProgramCoordinatorScope.EditableProgramsFor(_db, User));

        private IActionResult Answer(ProgramGoalResult result) => result.Status switch
        {
            ProgramGoalStatus.Saved => Ok(),
            ProgramGoalStatus.Invalid => BadRequest(result.Message),
            // The same answer for both, so it does not reveal whether a PLO of another program exists.
            ProgramGoalStatus.NotFound or ProgramGoalStatus.Forbidden => Forbid(),
            ProgramGoalStatus.Conflict => Conflict(result.Message),
            _ => throw new InvalidOperationException($"Unknown result {result.Status}.")
        };
    }
}
