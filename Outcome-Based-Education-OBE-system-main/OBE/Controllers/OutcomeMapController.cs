using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OBE.Models;
using OBE.Security;
using OBE.Services;
using OBE.UI;

namespace OBE.Controllers
{
    // CLO–PLO mapping: a read-only matrix of the mappings already recorded (program_goal_course_goal).
    // There are no mapping create/edit endpoints yet, so this page does not change data.
    [Authorize(Policy = AppPolicies.AdminOrInstructor)]
    public class OutcomeMapController : Controller
    {
        private readonly AppDbContext _db;

        public OutcomeMapController(AppDbContext db)
        {
            _db = db;
        }

        [HttpGet]
        public IActionResult Index(int? programId)
        {
            var programs = _db.Programs.AsNoTracking()
                .OrderBy(p => p.Code)
                .Select(p => new ProgramOption(p.Id, p.Code, p.NameEn, p.NameAr))
                .ToList();
            var selected = programId.HasValue && programs.Any(p => p.Id == programId.Value)
                ? programId
                : programs.FirstOrDefault()?.Id;
            if (selected == null)
            {
                return View(new OutcomeMapViewModel { Programs = programs });
            }

            var plos = _db.ProgramGoals.AsNoTracking()
                .Where(g => g.ProgramId == selected)
                .OrderBy(g => g.Code)
                .Select(g => new MapPlo(g.Id, g.Code, g.TitleEn, g.TitleAr))
                .ToList();
            // O20: an instructor sees only the courses assigned to them, and so only those courses' CLOs and mappings.
            var visibleCourses = CourseAssignmentScope.CoursesFor(_db, User);
            var courseIds = _db.ProgramCourses.AsNoTracking()
                .Where(l => l.ProgramId == selected && visibleCourses.Any(c => c.Id == l.CourseId))
                .Select(l => l.CourseId)
                .ToList();
            var clos = _db.CourseGoals.AsNoTracking()
                .Where(g => g.CourseId != null && courseIds.Contains(g.CourseId.Value))
                .Select(g => new { g.Id, CourseId = g.CourseId!.Value, g.Code, g.DescriptionEn, g.DescriptionAr })
                .ToList();
            var courses = _db.Courses.AsNoTracking()
                .Where(c => courseIds.Contains(c.Id))
                .OrderBy(c => c.Code)
                .Select(c => new { c.Id, c.Code, c.NameEn, c.NameAr })
                .ToList()
                .Select(c => new MapCourse(c.Id, c.Code, c.NameEn, c.NameAr,
                    clos.Where(g => g.CourseId == c.Id).OrderBy(g => g.Code)
                        .Select(g => new MapClo(g.Id, g.Code, g.DescriptionEn, g.DescriptionAr)).ToList()))
                .ToList();
            var ploIds = plos.Select(p => p.Id).ToList();
            var cloIds = clos.Select(c => c.Id).ToList();
            var linkGroups = _db.ProgramGoalCourseGoals.AsNoTracking()
                .Where(m => m.ProgramGoalId != null && m.CourseGoalId != null
                            && ploIds.Contains(m.ProgramGoalId.Value) && cloIds.Contains(m.CourseGoalId.Value))
                .Select(m => new { m.Id, CloId = m.CourseGoalId!.Value, PloId = m.ProgramGoalId!.Value, m.CorrelationLevel, m.CreatedAt })
                .ToList()
                .GroupBy(m => (m.CloId, m.PloId))
                .ToList();
            // Display only. When a pair has more than one row, the cell shows one of them, chosen the same way every time:
            // strongest recognised level (H > M > L; an unrecognised value ranks last and keeps its recorded text),
            // then the latest CreatedAt (missing dates last), then the highest Id. The rows themselves are not changed.
            var links = linkGroups.ToDictionary(g => g.Key, g => g
                .OrderByDescending(m => CorrelationStrength.Of(m.CorrelationLevel))
                .ThenByDescending(m => m.CreatedAt)
                .ThenByDescending(m => m.Id)
                .First().CorrelationLevel);
            var duplicatePairs = linkGroups.Count(g => g.Count() > 1);

            return View(new OutcomeMapViewModel
            {
                Programs = programs,
                SelectedProgramId = selected,
                Plos = plos,
                Courses = courses,
                Links = links,
                DuplicatePairs = duplicatePairs
            });
        }
    }
}
