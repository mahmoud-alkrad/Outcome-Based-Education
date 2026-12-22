using System.Security.Claims;
using OBE.Models;
using OBE.Validation;

namespace OBE.Services;

// Which sections and enrollments a signed-in user may read on their own pages. The user always comes from the
// authentication cookie, never from the request. Read-only. Fails closed: an unreadable user id matches nothing.
public static class SectionScope
{
    /// <summary>The sections currently taught by the signed-in instructor (not those whose assignment ended).</summary>
    public static IQueryable<CourseSection> TaughtBy(AppDbContext db, ClaimsPrincipal user)
    {
        var userId = CourseAssignmentScope.UserId(user);
        return db.CourseSections.Where(s => s.CourseInstructor.InstructorId == userId && s.CourseInstructor.EndedAt == null);
    }

    /// <summary>The signed-in student's own enrollments.</summary>
    public static IQueryable<CourseEnrollment> EnrollmentsOf(AppDbContext db, ClaimsPrincipal user)
    {
        var userId = CourseAssignmentScope.UserId(user);
        return db.CourseEnrollments.Where(e => e.StudentId == userId);
    }

    /// <summary>The enrollments that let the signed-in student read the course's outcomes: Active only, not Withdrawn or Completed.</summary>
    public static IQueryable<CourseEnrollment> ActiveEnrollmentsOf(AppDbContext db, ClaimsPrincipal user) =>
        EnrollmentsOf(db, user).Where(e => e.Status == EnrollmentStatuses.Active);

    /// <summary>The signed-in user's own account.</summary>
    public static IQueryable<User> AccountOf(AppDbContext db, ClaimsPrincipal user)
    {
        var userId = CourseAssignmentScope.UserId(user);
        return db.Users.Where(u => u.Id == userId);
    }
}
