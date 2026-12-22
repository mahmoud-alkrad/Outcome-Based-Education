using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using OBE.Models;
using OBE.Security;

namespace OBE.Services;

// O20: which courses' CLOs a signed-in user may reach. An administrator reaches all of them; anyone else only those of
// the courses of which they currently teach a section. The single place for this rule, used by every page that shows or
// changes CLOs. Read-only. Fails closed: a missing or unreadable user id matches no assignment.
// An assignment counts only while it is in force (ended_at is null) and a section uses it. An ended assignment, or one
// without a section (e.g. made before sections existed), gives no access.
public static class CourseAssignmentScope
{
    public static IQueryable<Course> CoursesFor(AppDbContext db, ClaimsPrincipal user)
    {
        if (user.IsInRole(AppRoles.Admin))
        {
            return db.Courses;
        }
        var userId = UserId(user);
        return db.Courses.Where(c => c.CourseInstructors.Any(ci => ci.InstructorId == userId && ci.EndedAt == null && ci.CourseSections.Any()));
    }

    // A CLO without a course belongs to no assignment, so only an administrator reaches it.
    public static IQueryable<CourseGoal> CourseGoalsFor(AppDbContext db, ClaimsPrincipal user)
    {
        if (user.IsInRole(AppRoles.Admin))
        {
            return db.CourseGoals;
        }
        var userId = UserId(user);
        return db.CourseGoals.Where(g => g.Course != null && g.Course.CourseInstructors.Any(ci => ci.InstructorId == userId && ci.EndedAt == null && ci.CourseSections.Any()));
    }

    public static bool CanManageCourseGoals(AppDbContext db, ClaimsPrincipal user, int? courseId)
    {
        if (user.IsInRole(AppRoles.Admin))
        {
            return true;
        }
        var userId = UserId(user);
        return courseId.HasValue
            && db.CourseInstructors.AsNoTracking().Any(ci => ci.CourseId == courseId && ci.InstructorId == userId && ci.EndedAt == null && ci.CourseSections.Any());
    }

    // Identity values start at 1, so 0 never matches a user.
    internal static int UserId(ClaimsPrincipal user) =>
        int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;
}
