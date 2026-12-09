using Microsoft.EntityFrameworkCore;
using OBE.Models;

namespace OBE.Services;

// Phase 16.1 (IP16-D1, IP16-K1, PC-R1 to PC-R3): how a course is classified by its explicit program links.
// The numeric values are fixed so the meaning never depends on declaration order.
public enum CourseProgramClassification
{
    Unassigned = 0,      // no program_courses link
    ProgramSpecific = 1, // exactly one link
    Shared = 2           // two or more links
}

// One program_courses link of a course, with the program fields the Admin screens show.
// LinkedAt is program_courses.created_at.
public sealed record CourseProgramLink(
    int ProgramId,
    string? ProgramCode,
    string? ProgramNameEn,
    string? ProgramNameAr,
    DateTime? LinkedAt);

// Phase 16.1: read-only, single source for course-program questions. program_courses (ProgramCourses) is the
// authoritative relationship (IP16-D1). Course.ProgramId is a transitional compatibility field and is never read here.
// Nothing is inferred from a course's name, code, type or category (SC4, PC-R10).
//
// Missing course handling (the same in every method):
//   - methods that return links, programs or a classification return null when the course does not exist;
//   - yes/no methods return false when the course does not exist (a missing course is linked to nothing).
// Callers that must tell "missing" from "not linked" call CourseExists first or use a nullable-returning method.
// The service has no write methods: it never adds, changes or saves anything. DeriveProgramId (Phase 16.3) only
// calculates the synchronised Course.ProgramId value; the controllers write it.
public class CourseProgramScope
{
    private readonly AppDbContext _db;

    public CourseProgramScope(AppDbContext db)
    {
        _db = db;
    }

    // The single place where the link count is turned into a classification (PC-R1 to PC-R3).
    public static CourseProgramClassification Classify(int linkCount) => linkCount switch
    {
        <= 0 => CourseProgramClassification.Unassigned,
        1 => CourseProgramClassification.ProgramSpecific,
        _ => CourseProgramClassification.Shared
    };

    // Phase 16.3 (IP16-D1): the value Course.ProgramId must hold for a set of links: the program when there is
    // exactly one link, otherwise null (no links, or two or more). Pure calculation; it reads and writes nothing.
    // The write paths (CourseController, ProgramCourseController) assign it in the same SaveChanges as the links.
    public static int? DeriveProgramId(IReadOnlyCollection<int> linkedProgramIds)
    {
        ArgumentNullException.ThrowIfNull(linkedProgramIds);
        var distinct = linkedProgramIds.Distinct().ToList();
        return distinct.Count == 1 ? distinct[0] : null;
    }

    public bool CourseExists(int courseId) =>
        courseId > 0 && _db.Courses.AsNoTracking().Any(c => c.Id == courseId);

    // Program IDs linked to the course, ascending. Null when the course does not exist.
    public IReadOnlyList<int>? GetLinkedProgramIds(int courseId)
    {
        if (!CourseExists(courseId))
        {
            return null;
        }
        return _db.ProgramCourses.AsNoTracking()
            .Where(pc => pc.CourseId == courseId)
            .Select(pc => pc.ProgramId)
            .OrderBy(id => id)
            .ToList();
    }

    // The course's links with their program fields, ordered by program code (one query, no N+1).
    // Null when the course does not exist.
    public IReadOnlyList<CourseProgramLink>? GetLinks(int courseId)
    {
        if (!CourseExists(courseId))
        {
            return null;
        }
        return _db.ProgramCourses.AsNoTracking()
            .Where(pc => pc.CourseId == courseId)
            .OrderBy(pc => pc.Program.Code)
            .Select(pc => new CourseProgramLink(
                pc.ProgramId,
                pc.Program.Code,
                pc.Program.NameEn,
                pc.Program.NameAr,
                pc.CreatedAt))
            .ToList();
    }

    // The linked Program entities (untracked), ordered by code. Null when the course does not exist.
    public IReadOnlyList<OBE.Models.Program>? GetLinkedPrograms(int courseId)
    {
        if (!CourseExists(courseId))
        {
            return null;
        }
        return _db.ProgramCourses.AsNoTracking()
            .Where(pc => pc.CourseId == courseId)
            .Select(pc => pc.Program)
            .OrderBy(p => p.Code)
            .ToList();
    }

    // Null when the course does not exist.
    public CourseProgramClassification? GetClassification(int courseId)
    {
        if (!CourseExists(courseId))
        {
            return null;
        }
        return Classify(_db.ProgramCourses.AsNoTracking().Count(pc => pc.CourseId == courseId));
    }

    // False when the course or the link does not exist.
    public bool IsLinkedToProgram(int courseId, int programId) =>
        courseId > 0 && programId > 0
        && _db.ProgramCourses.AsNoTracking().Any(pc => pc.CourseId == courseId && pc.ProgramId == programId);

    // True when the course is linked to every program in programIds (NEW-03 in CourseGoalController since Phase 16.4, IP16-D2).
    // False when the course does not exist. An empty set is true for an existing course (nothing is required).
    // Duplicate IDs in the set are ignored.
    public bool IsLinkedToAllPrograms(int courseId, IEnumerable<int> programIds)
    {
        ArgumentNullException.ThrowIfNull(programIds);
        var required = programIds.Distinct().ToList();
        if (!CourseExists(courseId))
        {
            return false;
        }
        if (required.Count == 0)
        {
            return true;
        }
        if (required.Any(id => id <= 0))
        {
            return false;
        }
        var linkedRequired = _db.ProgramCourses.AsNoTracking()
            .Count(pc => pc.CourseId == courseId && required.Contains(pc.ProgramId));
        return linkedRequired == required.Count;
    }
}
