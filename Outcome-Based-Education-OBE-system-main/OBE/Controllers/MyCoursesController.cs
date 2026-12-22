using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OBE.Models;
using OBE.Security;
using OBE.Services;
using OBE.UI;

namespace OBE.Controllers
{
    // The signed-in student's own courses and their outcomes (CLOs). Read-only. The student comes from the cookie.
    [Authorize(Policy = AppPolicies.StudentOnly)]
    public class MyCoursesController : Controller
    {
        private readonly AppDbContext _db;

        public MyCoursesController(AppDbContext db)
        {
            _db = db;
        }

        [HttpGet]
        public IActionResult Index() => View(StudentQueries.Rows(SectionScope.EnrollmentsOf(_db, User)));

        [HttpGet]
        public IActionResult History() => View(new StudentCourseHistory(StudentQueries.Rows(SectionScope.EnrollmentsOf(_db, User))));

        // The CLOs of every course with an Active enrollment.
        [HttpGet]
        public IActionResult Outcomes() => View(StudentQueries.WithOutcomes(SectionScope.ActiveEnrollmentsOf(_db, User)));

        // GET /MyCourses/Details/{enrollmentId}. The default route names this segment "id".
        // Another student's enrollment, and one that is not Active, are answered like a missing one.
        [HttpGet]
        public IActionResult Details([FromRoute(Name = "id")] int enrollmentId)
        {
            var course = StudentQueries.WithOutcomes(SectionScope.ActiveEnrollmentsOf(_db, User).Where(e => e.Id == enrollmentId)).FirstOrDefault();
            return course == null ? NotFound() : View(course);
        }
    }
}
