using Microsoft.EntityFrameworkCore;
using OBE.Models;
using OBE.Security;

namespace OBE.UI
{
    /// <summary>A program as shown on the coordinator's own page.</summary>
    public sealed record CoordinatedProgram(int Id, string? Code, string? NameEn, string? NameAr, bool IsActive);

    /// <summary>A program on the coordinator's dashboard, with the current counts.</summary>
    /// <param name="Courses">Courses linked to this program. A shared course counts once in each of its programs.</param>
    /// <param name="CoursesWithClos">Those of them that have at least one CLO.</param>
    public sealed record DashboardProgram(CoordinatedProgram Program, int Plos, int Courses, int CoursesWithClos);

    /// <summary>A course of a program, with the number of its CLOs.</summary>
    public sealed record ProgramCourseRow(int CourseId, string? Code, string? NameEn, string? NameAr, int Outcomes);

    /// <summary>One program and its courses.</summary>
    public sealed class ProgramWorkspace
    {
        public CoordinatedProgram Program { get; init; } = null!;
        public IReadOnlyList<ProgramCourseRow> Courses { get; init; } = Array.Empty<ProgramCourseRow>();
    }

    /// <summary>One course of a program and its CLOs.</summary>
    public sealed class ProgramCourseOutcomes
    {
        public CoordinatedProgram Program { get; init; } = null!;
        public string? CourseCode { get; init; }
        public string? CourseNameEn { get; init; }
        public string? CourseNameAr { get; init; }
        public IReadOnlyList<CourseOutcomeRow> Outcomes { get; init; } = Array.Empty<CourseOutcomeRow>();
    }

    public sealed record PloRow(int Id, string? Code, string? TitleEn, string? TitleAr, string? DescriptionEn, string? DescriptionAr);

    /// <summary>One program and its PLOs.</summary>
    public sealed class ProgramPlos
    {
        public CoordinatedProgram Program { get; init; } = null!;
        public IReadOnlyList<PloRow> Plos { get; init; } = Array.Empty<PloRow>();
        /// <summary>All programs of the coordinator, to move between them.</summary>
        public IReadOnlyList<CoordinatedProgram> AssignedPrograms { get; set; } = Array.Empty<CoordinatedProgram>();
    }

    /// <summary>One assignment, in force or ended.</summary>
    public sealed class CoordinatorAssignmentRow
    {
        public int Id { get; init; }
        public int ProgramId { get; init; }
        public string? ProgramCode { get; init; }
        public string? ProgramNameEn { get; init; }
        public string? ProgramNameAr { get; init; }
        public string? NameEn { get; init; }
        public string? NameAr { get; init; }
        public string? Email { get; init; }
        public bool AccountIsActive { get; init; }
        public DateTime CreatedAt { get; init; }
        public string? CreatedByEn { get; init; }
        public string? CreatedByAr { get; init; }
        public DateTime? EndedAt { get; init; }
        public string? EndedByEn { get; init; }
        public string? EndedByAr { get; init; }
    }

    /// <summary>The signed-in coordinator's own account. The password and users.program_id are deliberately not part of it.</summary>
    /// <param name="Programs">The programs assigned to the coordinator.</param>
    public sealed record CoordinatorAccount(string? NameEn, string? NameAr, string? Email, IReadOnlyList<CoordinatedProgram> Programs);

    public sealed record CoordinatorOption(int Id, string? NameEn, string? NameAr, string? Email);

    public sealed class CoordinatorAssignmentsViewModel
    {
        public IReadOnlyList<CoordinatedProgram> Programs { get; init; } = Array.Empty<CoordinatedProgram>();
        public IReadOnlyList<CoordinatorAssignmentRow> Assignments { get; init; } = Array.Empty<CoordinatorAssignmentRow>();
        /// <summary>Active accounts with the ProgramCoordinator role.</summary>
        public IReadOnlyList<CoordinatorOption> Coordinators { get; init; } = Array.Empty<CoordinatorOption>();
    }

    /// <summary>Read models of the coordinator pages. The caller passes the programs the user may see.</summary>
    public static class CoordinatorQueries
    {
        public static IReadOnlyList<CoordinatedProgram> Programs(IQueryable<OBE.Models.Program> programs) =>
            programs.AsNoTracking().OrderBy(p => p.Code)
                .Select(p => new CoordinatedProgram(p.Id, p.Code, p.NameEn, p.NameAr, p.IsActive == true))
                .ToList();

        // The counts are read on each request and stored nowhere. There is no total over programs: it would count shared courses twice.
        /// <param name="programs">The programs, already limited to those the user may see.</param>
        public static IQueryable<DashboardProgram> Dashboard(IQueryable<OBE.Models.Program> programs) =>
            programs.AsNoTracking().OrderBy(p => p.Code).ThenBy(p => p.Id)
                .Select(p => new DashboardProgram(
                    new CoordinatedProgram(p.Id, p.Code, p.NameEn, p.NameAr, p.IsActive == true),
                    p.ProgramGoals.Count,
                    p.ProgramCourses.Count,
                    p.ProgramCourses.Count(l => l.Course.CourseGoals.Any())));

        // Courses come only from program_courses, so a shared course appears in each program it is linked to, and once in each
        // (the pair is the key). Course.ProgramId is not read (IP16-D1). Nothing here names another program or a PLO mapping.
        /// <param name="program">The program, already limited to those the user may see.</param>
        public static IQueryable<ProgramWorkspace> Workspace(IQueryable<OBE.Models.Program> program) =>
            program.AsNoTracking().Select(p => new ProgramWorkspace
            {
                Program = new CoordinatedProgram(p.Id, p.Code, p.NameEn, p.NameAr, p.IsActive == true),
                Courses = p.ProgramCourses.OrderBy(l => l.Course.Code).ThenBy(l => l.CourseId)
                    .Select(l => new ProgramCourseRow(l.CourseId, l.Course.Code, l.Course.NameEn, l.Course.NameAr, l.Course.CourseGoals.Count))
                    .ToList()
            });

        /// <summary>Empty when the course is not linked to the program.</summary>
        /// <param name="program">The program, already limited to those the user may see.</param>
        public static IQueryable<ProgramCourseOutcomes> CourseOutcomes(IQueryable<OBE.Models.Program> program, int courseId) =>
            program.AsNoTracking().SelectMany(p => p.ProgramCourses).Where(l => l.CourseId == courseId)
                .Select(l => new ProgramCourseOutcomes
                {
                    Program = new CoordinatedProgram(l.Program.Id, l.Program.Code, l.Program.NameEn, l.Program.NameAr, l.Program.IsActive == true),
                    CourseCode = l.Course.Code,
                    CourseNameEn = l.Course.NameEn,
                    CourseNameAr = l.Course.NameAr,
                    Outcomes = l.Course.CourseGoals.OrderBy(g => g.Code).ThenBy(g => g.Id)
                        .Select(g => new CourseOutcomeRow(g.Code, g.DescriptionEn, g.DescriptionAr))
                        .ToList()
                });

        /// <param name="program">The program, already limited to those the user may see.</param>
        public static IQueryable<ProgramPlos> Plos(IQueryable<OBE.Models.Program> program) =>
            program.AsNoTracking().Select(p => new ProgramPlos
            {
                Program = new CoordinatedProgram(p.Id, p.Code, p.NameEn, p.NameAr, p.IsActive == true),
                Plos = p.ProgramGoals.OrderBy(g => g.Code).ThenBy(g => g.Id)
                    .Select(g => new PloRow(g.Id, g.Code, g.TitleEn, g.TitleAr, g.DescriptionEn, g.DescriptionAr))
                    .ToList()
            });

        /// <param name="account">The account, already limited to the signed-in user's own.</param>
        /// <param name="programs">The programs, already limited to those the user may see.</param>
        public static CoordinatorAccount? Account(IQueryable<User> account, IQueryable<OBE.Models.Program> programs)
        {
            var user = account.AsNoTracking().Select(u => new { u.NameEn, u.NameAr, u.Email }).FirstOrDefault();
            return user == null ? null : new CoordinatorAccount(user.NameEn, user.NameAr, user.Email, Programs(programs));
        }

        public static CoordinatorAssignmentsViewModel AdminPage(AppDbContext db) => new()
        {
            Programs = Programs(db.Programs),
            Assignments = db.ProgramCoordinators.AsNoTracking()
                .OrderByDescending(a => a.Id)
                .Select(a => new CoordinatorAssignmentRow
                {
                    Id = a.Id,
                    ProgramId = a.ProgramId,
                    ProgramCode = a.Program.Code,
                    ProgramNameEn = a.Program.NameEn,
                    ProgramNameAr = a.Program.NameAr,
                    NameEn = a.User.NameEn,
                    NameAr = a.User.NameAr,
                    Email = a.User.Email,
                    AccountIsActive = a.User.IsActive != false,
                    CreatedAt = a.CreatedAt,
                    CreatedByEn = a.CreatedByUser.NameEn,
                    CreatedByAr = a.CreatedByUser.NameAr,
                    EndedAt = a.EndedAt,
                    EndedByEn = a.EndedByUser != null ? a.EndedByUser.NameEn : null,
                    EndedByAr = a.EndedByUser != null ? a.EndedByUser.NameAr : null
                })
                .ToList(),
            Coordinators = db.Users.AsNoTracking()
                .Where(u => u.Role == AppRoles.ProgramCoordinator && u.IsActive != false)
                .OrderBy(u => u.NameEn)
                .Select(u => new CoordinatorOption(u.Id, u.NameEn, u.NameAr, u.Email))
                .ToList()
        };
    }
}
