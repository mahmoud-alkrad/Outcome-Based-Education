using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OBE.Models;
using OBE.Security;
using OBE.Services;
using OBE.UI;

namespace OBE.Controllers
{
    // The signed-in student's own account data. Read-only.
    [Authorize(Policy = AppPolicies.StudentOnly)]
    public class MyProfileController : Controller
    {
        private readonly AppDbContext _db;

        public MyProfileController(AppDbContext db)
        {
            _db = db;
        }

        [HttpGet]
        public IActionResult Index()
        {
            var profile = StudentQueries.Profile(SectionScope.AccountOf(_db, User));
            return profile == null ? NotFound() : View(profile);
        }
    }
}
