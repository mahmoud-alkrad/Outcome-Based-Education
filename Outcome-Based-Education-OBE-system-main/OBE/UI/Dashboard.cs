using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using OBE.Models;
using OBE.Services;

namespace OBE.UI
{
    /// <summary>Read-only figures for the dashboard. Every number is counted from the database; nothing is estimated.</summary>
    public sealed class DashboardViewModel
    {
        public int ProgramsTotal { get; init; }
        public int ProgramsActive { get; init; }
        public int CoursesTotal { get; init; }
        public int CoursesWithClos { get; init; }
        public int ClosTotal { get; init; }
        public int PlosTotal { get; init; }
        public int CollegeGoalsTotal { get; init; }
        public int CloPloLinks { get; init; }
        public int CollegeGoalPloLinks { get; init; }

        // Course classification by program links (0 = unassigned, 1 = program-specific, 2+ = shared).
        public int CoursesUnassigned { get; init; }
        public int CoursesProgramSpecific { get; init; }
        public int CoursesShared { get; init; }

        public int PlosWithoutCollegeGoal { get; init; }
        public int ProgramsWithoutPlos { get; init; }

        public IReadOnlyList<ProgramSummary> Programs { get; init; } = Array.Empty<ProgramSummary>();
        public IReadOnlyList<RecentChange> RecentChanges { get; init; } = Array.Empty<RecentChange>();

        public int CoursesWithoutClos => CoursesTotal - CoursesWithClos;
    }

    public sealed class ProgramSummary
    {
        public int Id { get; init; }
        public string? Code { get; init; }
        public string? NameEn { get; init; }
        public string? NameAr { get; init; }
        public bool IsActive { get; init; }
        public int Courses { get; init; }
        public int CoursesWithClos { get; init; }
        public int Plos { get; init; }
        public int PlosLinkedToClos { get; init; }
    }

    public sealed class RecentChange
    {
        public string Kind { get; init; } = "";
        public string? Code { get; init; }
        public string? NameEn { get; init; }
        public string? NameAr { get; init; }
        public DateTime When { get; init; }
        public bool IsNew { get; init; }
    }

    public static class DashboardQueries
    {
        public const string KindProgram = "program";
        public const string KindCourse = "course";
        public const string KindClo = "clo";
        public const string KindPlo = "plo";
        public const string KindCollegeGoal = "goal";

        // The totals are counts over all data for every staff user. Only the recent changes show CLO text, so only they
        // depend on the user (O20).
        public static DashboardViewModel Build(AppDbContext db, ClaimsPrincipal user)
        {
            var programs = db.Programs.AsNoTracking()
                .Select(p => new { p.Id, p.Code, p.NameEn, p.NameAr, p.IsActive })
                .ToList();
            var courseIds = db.Courses.AsNoTracking().Select(c => c.Id).ToList();
            var links = db.ProgramCourses.AsNoTracking().Select(l => new { l.ProgramId, l.CourseId }).ToList();
            var cloCourseIds = db.CourseGoals.AsNoTracking()
                .Where(g => g.CourseId != null)
                .Select(g => g.CourseId!.Value)
                .Distinct()
                .ToHashSet();
            var plos = db.ProgramGoals.AsNoTracking().Select(g => new { g.Id, g.ProgramId }).ToList();
            var ploIdsLinkedToClos = db.ProgramGoalCourseGoals.AsNoTracking()
                .Where(m => m.ProgramGoalId != null)
                .Select(m => m.ProgramGoalId!.Value)
                .Distinct()
                .ToHashSet();
            var ploIdsLinkedToCollegeGoals = db.CollegeGoalProgramGoals.AsNoTracking()
                .Where(m => m.ProgramGoalId != null && m.CollegeGoalId != null)
                .Select(m => m.ProgramGoalId!.Value)
                .Distinct()
                .ToHashSet();

            var linkCountByCourse = links.GroupBy(l => l.CourseId).ToDictionary(g => g.Key, g => g.Count());
            int LinkCount(int courseId) => linkCountByCourse.TryGetValue(courseId, out var n) ? n : 0;

            var programSummaries = programs
                .Select(p =>
                {
                    var programCourseIds = links.Where(l => l.ProgramId == p.Id).Select(l => l.CourseId).Distinct().ToList();
                    var programPloIds = plos.Where(g => g.ProgramId == p.Id).Select(g => g.Id).ToList();
                    return new ProgramSummary
                    {
                        Id = p.Id,
                        Code = p.Code,
                        NameEn = p.NameEn,
                        NameAr = p.NameAr,
                        IsActive = p.IsActive == true,
                        Courses = programCourseIds.Count,
                        CoursesWithClos = programCourseIds.Count(cloCourseIds.Contains),
                        Plos = programPloIds.Count,
                        PlosLinkedToClos = programPloIds.Count(ploIdsLinkedToClos.Contains)
                    };
                })
                .OrderBy(p => p.Code)
                .ToList();

            return new DashboardViewModel
            {
                ProgramsTotal = programs.Count,
                ProgramsActive = programs.Count(p => p.IsActive == true),
                CoursesTotal = courseIds.Count,
                CoursesWithClos = courseIds.Count(cloCourseIds.Contains),
                ClosTotal = db.CourseGoals.AsNoTracking().Count(),
                PlosTotal = plos.Count,
                CollegeGoalsTotal = db.CollegeGoals.AsNoTracking().Count(),
                CloPloLinks = db.ProgramGoalCourseGoals.AsNoTracking().Count(),
                CollegeGoalPloLinks = db.CollegeGoalProgramGoals.AsNoTracking().Count(),
                CoursesUnassigned = courseIds.Count(id => LinkCount(id) == 0),
                CoursesProgramSpecific = courseIds.Count(id => LinkCount(id) == 1),
                CoursesShared = courseIds.Count(id => LinkCount(id) >= 2),
                PlosWithoutCollegeGoal = plos.Count(g => !ploIdsLinkedToCollegeGoals.Contains(g.Id)),
                ProgramsWithoutPlos = programSummaries.Count(p => p.Plos == 0),
                Programs = programSummaries,
                RecentChanges = RecentChanges(db, user, 8)
            };
        }

        private static IReadOnlyList<RecentChange> RecentChanges(AppDbContext db, ClaimsPrincipal user, int take)
        {
            static RecentChange Make(string kind, string? code, string? en, string? ar, DateTime? created, DateTime? updated) => new()
            {
                Kind = kind,
                Code = code,
                NameEn = en,
                NameAr = ar,
                When = (updated ?? created)!.Value,
                IsNew = updated == null || (created != null && updated <= created)
            };

            var list = new List<RecentChange>();
            list.AddRange(db.Programs.AsNoTracking().Where(x => x.UpdatedAt != null || x.CreatedAt != null)
                .OrderByDescending(x => x.UpdatedAt ?? x.CreatedAt).Take(take)
                .Select(x => new { x.Code, x.NameEn, x.NameAr, x.CreatedAt, x.UpdatedAt }).ToList()
                .Select(x => Make(KindProgram, x.Code, x.NameEn, x.NameAr, x.CreatedAt, x.UpdatedAt)));
            list.AddRange(db.Courses.AsNoTracking().Where(x => x.UpdatedAt != null || x.CreatedAt != null)
                .OrderByDescending(x => x.UpdatedAt ?? x.CreatedAt).Take(take)
                .Select(x => new { x.Code, x.NameEn, x.NameAr, x.CreatedAt, x.UpdatedAt }).ToList()
                .Select(x => Make(KindCourse, x.Code, x.NameEn, x.NameAr, x.CreatedAt, x.UpdatedAt)));
            list.AddRange(CourseAssignmentScope.CourseGoalsFor(db, user).AsNoTracking().Where(x => x.UpdatedAt != null || x.CreatedAt != null)
                .OrderByDescending(x => x.UpdatedAt ?? x.CreatedAt).Take(take)
                .Select(x => new { x.Code, x.DescriptionEn, x.DescriptionAr, x.CreatedAt, x.UpdatedAt }).ToList()
                .Select(x => Make(KindClo, x.Code, x.DescriptionEn, x.DescriptionAr, x.CreatedAt, x.UpdatedAt)));
            list.AddRange(db.ProgramGoals.AsNoTracking().Where(x => x.UpdatedAt != null || x.CreatedAt != null)
                .OrderByDescending(x => x.UpdatedAt ?? x.CreatedAt).Take(take)
                .Select(x => new { x.Code, x.TitleEn, x.TitleAr, x.CreatedAt, x.UpdatedAt }).ToList()
                .Select(x => Make(KindPlo, x.Code, x.TitleEn, x.TitleAr, x.CreatedAt, x.UpdatedAt)));
            list.AddRange(db.CollegeGoals.AsNoTracking().Where(x => x.UpdatedAt != null || x.CreatedAt != null)
                .OrderByDescending(x => x.UpdatedAt ?? x.CreatedAt).Take(take)
                .Select(x => new { x.Code, x.TitleEn, x.TitleAr, x.CreatedAt, x.UpdatedAt }).ToList()
                .Select(x => Make(KindCollegeGoal, x.Code, x.TitleEn, x.TitleAr, x.CreatedAt, x.UpdatedAt)));
            return list.OrderByDescending(x => x.When).Take(take).ToList();
        }
    }
}
