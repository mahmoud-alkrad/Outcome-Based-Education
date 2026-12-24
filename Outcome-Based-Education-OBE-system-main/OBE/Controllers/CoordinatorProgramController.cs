using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OBE.Models;
using OBE.Security;
using OBE.Services;
using OBE.UI;

namespace OBE.Controllers
{
    // The coordinator's workspace for one assigned program: its courses and their CLOs. Read-only.
    // Every request reads the assignment again (ProgramCoordinatorScope), and all data is reached through the program found
    // that way, never by an id from the request alone. A program that is not assigned to the coordinator, or a course that is
    // not linked to that program, is refused in the same way as one that does not exist, so the answer does not reveal which.
    [Authorize(Policy = AppPolicies.ProgramCoordinatorOnly)]
    public class CoordinatorProgramController : Controller
    {
        private readonly AppDbContext _db;

        public CoordinatorProgramController(AppDbContext db)
        {
            _db = db;
        }

        // GET /CoordinatorProgram/Details/{programId}
        [HttpGet]
        public IActionResult Details([FromRoute(Name = "id")] int programId)
        {
            var workspace = CoordinatorQueries.Workspace(Assigned(programId)).FirstOrDefault();
            return workspace == null ? Forbid() : View(workspace);
        }

        // GET /CoordinatorProgram/Course/{programId}?courseId=
        [HttpGet]
        public IActionResult Course([FromRoute(Name = "id")] int programId, int courseId)
        {
            var course = CoordinatorQueries.CourseOutcomes(Assigned(programId), courseId).FirstOrDefault();
            return course == null ? Forbid() : View(course);
        }

        private IQueryable<OBE.Models.Program> Assigned(int programId) =>
            ProgramCoordinatorScope.ProgramsFor(_db, User).Where(p => p.Id == programId);
    }
}
