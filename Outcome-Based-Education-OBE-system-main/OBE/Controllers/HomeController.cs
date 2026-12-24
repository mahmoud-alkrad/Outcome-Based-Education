using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OBE.Models;
using OBE.Security;
using OBE.Services;
using OBE.UI;

namespace OBE.Controllers
{
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly AppDbContext _db;

        public HomeController(ILogger<HomeController> logger, AppDbContext db)
        {
            _logger = logger;
            _db = db;
        }

        // Dashboard: read-only counts for the signed-in staff roles (same policy as the data pages it summarises).
        [Authorize(Policy = AppPolicies.AdminOrInstructor)]
        public IActionResult Index()
        {
            return View(DashboardQueries.Build(_db, User));
        }

        // The student's dashboard. The student comes from the cookie; the request carries no student id.
        [HttpGet]
        [Authorize(Policy = AppPolicies.StudentOnly)]
        public IActionResult Student()
        {
            var account = StudentQueries.Profile(SectionScope.AccountOf(_db, User));
            return View(new StudentDashboardViewModel
            {
                NameEn = account?.NameEn ?? "",
                NameAr = account?.NameAr ?? "",
                Courses = new StudentCourseHistory(StudentQueries.Rows(SectionScope.EnrollmentsOf(_db, User)))
            });
        }

        // The coordinator's dashboard: the programs assigned to them, with current counts. The request carries no user or program id.
        [HttpGet]
        [Authorize(Policy = AppPolicies.ProgramCoordinatorOnly)]
        public IActionResult Coordinator()
        {
            return View(CoordinatorQueries.Dashboard(ProgramCoordinatorScope.ProgramsFor(_db, User)).ToList());
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [Microsoft.AspNetCore.Authorization.AllowAnonymous]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
