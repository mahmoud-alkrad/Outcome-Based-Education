using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OBE.Models;
using OBE.Security;
using OBE.Services;
using OBE.UI;

namespace OBE.Controllers
{
    // The signed-in coordinator's own account data and assigned programs. Read-only.
    [Authorize(Policy = AppPolicies.ProgramCoordinatorOnly)]
    public class CoordinatorAccountController : Controller
    {
        private readonly AppDbContext _db;

        public CoordinatorAccountController(AppDbContext db)
        {
            _db = db;
        }

        [HttpGet]
        public IActionResult Index()
        {
            var account = CoordinatorQueries.Account(SectionScope.AccountOf(_db, User), ProgramCoordinatorScope.ProgramsFor(_db, User));
            return account == null ? NotFound() : View(account);
        }
    }
}
