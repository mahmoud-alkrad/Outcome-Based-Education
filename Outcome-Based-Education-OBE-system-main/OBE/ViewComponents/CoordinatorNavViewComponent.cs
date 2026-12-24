using Microsoft.AspNetCore.Mvc;
using OBE.Models;
using OBE.Services;
using OBE.UI;

namespace OBE.ViewComponents
{
    /// <summary>One program group of the coordinator's sidebar. <paramref name="CurrentPage"/> is null for a program that is not open.</summary>
    public sealed record CoordinatorNavGroup(CoordinatedProgram Program, string? CurrentPage);

    // The coordinator's part of the sidebar: a group for each program assigned to them. Navigation only: every page checks the
    // assignment again. The programs come from ProgramCoordinatorScope on every request, so another role gets none, and an
    // ended assignment disappears with the next page.
    public class CoordinatorNavViewComponent : ViewComponent
    {
        public const string CoursesPage = "CoordinatorProgram";
        public const string PlosPage = "CoordinatorPlo";
        /// <summary>With more programs than this, only the open program has a group; the dashboard lists them all.</summary>
        public const int MaxGroups = 3;

        private readonly AppDbContext _db;

        public CoordinatorNavViewComponent(AppDbContext db)
        {
            _db = db;
        }

        public IViewComponentResult Invoke()
        {
            // The error page uses the same layout. It must not need the database, whose failure may be what it reports.
            if (IsRoute("controller", "Home") && IsRoute("action", "Error"))
            {
                return Content("");
            }
            var currentPage = IsRoute("controller", CoursesPage) ? CoursesPage : IsRoute("controller", PlosPage) ? PlosPage : null;
            // The id in the address of both pages is the program's.
            var openProgramId = currentPage != null && int.TryParse(RouteData.Values["id"]?.ToString(), out var id) ? id : 0;

            var programs = CoordinatorQueries.Programs(ProgramCoordinatorScope.ProgramsFor(_db, UserClaimsPrincipal));
            var groups = programs
                .Where(p => programs.Count <= MaxGroups || p.Id == openProgramId)
                .Select(p => new CoordinatorNavGroup(p, p.Id == openProgramId ? currentPage : null))
                .ToList();
            return View(groups);
        }

        private bool IsRoute(string key, string value) =>
            string.Equals(RouteData.Values[key]?.ToString(), value, StringComparison.OrdinalIgnoreCase);
    }
}
