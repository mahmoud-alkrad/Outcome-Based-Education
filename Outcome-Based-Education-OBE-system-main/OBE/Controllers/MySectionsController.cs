using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OBE.Models;
using OBE.Security;
using OBE.Services;
using OBE.UI;

namespace OBE.Controllers
{
    // The signed-in instructor's own sections and their students. Read-only.
    [Authorize(Policy = AppPolicies.InstructorOnly)]
    public class MySectionsController : Controller
    {
        private readonly AppDbContext _db;

        public MySectionsController(AppDbContext db)
        {
            _db = db;
        }

        [HttpGet]
        public IActionResult Index() => View(SectionQueries.Rows(SectionScope.TaughtBy(_db, User)));

        // Another instructor's section is answered like a missing one.
        [HttpGet]
        public IActionResult Details(int id)
        {
            var details = SectionQueries.Details(SectionScope.TaughtBy(_db, User), id);
            return details == null ? NotFound() : View(details);
        }
    }
}
