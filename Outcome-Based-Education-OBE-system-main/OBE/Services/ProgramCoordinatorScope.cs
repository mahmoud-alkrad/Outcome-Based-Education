using System.Security.Claims;
using OBE.Models;
using OBE.Security;

namespace OBE.Services;

// A11: which programs a signed-in coordinator may reach. The single place for this rule. Read-only, and read from the
// database on every request, so an ended assignment stops working on the next one. users.program_id is an affiliation and
// is never used here. Fails closed: another role, or an unreadable user id, matches no assignment.
public static class ProgramCoordinatorScope
{
    /// <summary>The programs the coordinator may see: those with an assignment in force.</summary>
    public static IQueryable<OBE.Models.Program> ProgramsFor(AppDbContext db, ClaimsPrincipal user)
    {
        var userId = user.IsInRole(AppRoles.ProgramCoordinator) ? CourseAssignmentScope.UserId(user) : 0;
        return db.Programs.Where(p => p.ProgramCoordinators.Any(a => a.UserId == userId && a.EndedAt == null));
    }

    /// <summary>The programs the coordinator may change: an inactive program is read-only (D3).</summary>
    public static IQueryable<OBE.Models.Program> EditableProgramsFor(AppDbContext db, ClaimsPrincipal user) =>
        ProgramsFor(db, user).Where(p => p.IsActive == true);

    public static bool HasActiveAssignment(AppDbContext db, int userId) =>
        db.ProgramCoordinators.Any(a => a.UserId == userId && a.EndedAt == null);
}
