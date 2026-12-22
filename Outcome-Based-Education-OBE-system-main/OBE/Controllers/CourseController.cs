using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OBE.Models;
using System.Data;
using OBE.Security;
using OBE.Services;
using OBE.Validation;

namespace OBE.Controllers
{
    [Authorize(Policy = AppPolicies.AdminOrInstructor)]
    public class CourseController : Controller
    {
        private readonly AppDbContext _db;
        private readonly ILogger<CourseController> _logger;
        private readonly CourseProgramScope _scope;
        public CourseController(AppDbContext db, ILogger<CourseController> logger, CourseProgramScope scope)
        {
            _db = db;
            _logger = logger;
            _scope = scope;
        }

        // OBE-15 / OBE-19 / OBE-13: one rule for create and edit. Returns an error response, or null when valid.
        private IActionResult? ValidateCourse(string Code, string NameEn, string NameAr, int? programId, decimal? Mark)
        {
            // Phase 13.2: programId and Mark are nullable, so a value that fails conversion (e.g. "abc") also binds to null.
            // An absent or empty value means "no program" / "no mark"; a malformed value is rejected, never treated as null.
            if (HasBindingError(nameof(programId)))
            {
                return BadRequest("Invalid Program ID.");
            }
            if (HasBindingError(nameof(Mark)))
            {
                return BadRequest(InputValidation.InvalidMarkMessage);
            }
            if (InputValidation.AnyBlank(Code, NameEn, NameAr))
            {
                return BadRequest("Invalid input");
            }
            if (InputValidation.TooLong<Course>(_db, nameof(Course.Code), Code)
                || InputValidation.TooLong<Course>(_db, nameof(Course.NameEn), NameEn)
                || InputValidation.TooLong<Course>(_db, nameof(Course.NameAr), NameAr))
            {
                return BadRequest("One or more fields are too long.");
            }
            // OBE-19 / MK8: Mark is bound as decimal?. An empty value is null (allowed: no official mark) and is never
            // stored as 0. A supplied mark must fit decimal(18, 2) with at most 2 decimal places.
            if (!InputValidation.IsValidMark(Mark))
            {
                return BadRequest(InputValidation.InvalidMarkMessage);
            }
            // Shared courses may have no program. If a program is supplied, it must exist.
            if (programId.HasValue &&
                (programId.Value <= 0 || !_db.Programs.Any(p => p.Id == programId.Value)))
            {
                return BadRequest("Invalid Program ID.");
            }
            return null;
        }

        private bool HasBindingError(string key) =>
            ModelState.TryGetValue(key, out var entry) && entry.Errors.Count > 0;

        public IActionResult GetAllCourse()
        {
            var courses = _db.Courses.Include(x=>x.Program).ToList();
            ViewBag.Programs = _db.Programs.ToList();
            // Design system: read-only data for the list (program links and CLO counts per course).
            ViewBag.CourseLinks = _db.ProgramCourses.Select(l => new int[] { l.CourseId, l.ProgramId }).ToList();
            ViewBag.CloCounts = _db.CourseGoals.Where(g => g.CourseId != null).GroupBy(g => g.CourseId!.Value)
                .Select(g => new { CourseId = g.Key, Count = g.Count() })
                .ToDictionary(x => x.CourseId, x => x.Count);
            return View(courses);
        }
        [HttpPost]
        [Authorize(Policy = AppPolicies.AdminOnly)]
        public IActionResult CreateCourse(string Code, string NameEn, string NameAr, int? programId, decimal? Mark)
        {
            var invalid = ValidateCourse(Code, NameEn, NameAr, programId, Mark);
            if (invalid != null)
            {
                return invalid;
            }
            // CC1 / CC3 (Phase 13.2): course codes are unique system-wide. Same pattern as programs (ProgramController).
            // The comparison runs in SQL Server under the column collation (no index yet: CC2 is pending CC6).
            if (_db.Courses.Any(c => c.Code == Code))
            {
                return Conflict(InputValidation.DuplicateCourseCodeMessage);
            }
            // OBE-25: the ModelState.IsValid block that was here could never fail: only primitives are bound,
            // and a value that fails conversion (programId, Mark) is already rejected by ValidateCourse above.
            var now = EntityTimestamps.Now();
            var course = new OBE.Models.Course
            {
                Code = Code,
               NameEn = NameEn,
               NameAr = NameAr,
               ProgramId= programId,
               Mark= Mark,
                CreatedAt = now,
               UpdatedAt= now
            };
            // Phase 16.3 (IP16-D1): a course created with a program also gets that program's link (program_courses),
            // in the same SaveChanges, so the two representations are never inconsistent. Without a program the course
            // is created with no links (Unassigned) and ProgramId stays null.
            if (programId.HasValue)
            {
                course.ProgramCourses.Add(new ProgramCourse { ProgramId = programId.Value, CreatedAt = now });
            }
            _db.Courses.Add(course);
            if (!InputValidation.TrySaveChanges(_db, _logger, nameof(CreateCourse)))
            {
                return Conflict(InputValidation.SaveFailedMessage);
            }
            return Ok();


        }
        // NEW-02: returned when an edit asks to move a course whose CLOs are mapped to PLOs to another program.
        private const string CourseHasMappingsMessage =
            "The program of this course cannot be changed because its course goals (CLOs) are mapped to program goals (PLOs). Remove those mappings first. / " +
            "لا يمكن تغيير برنامج هذا المقرر لأن أهدافه (CLOs) مرتبطة بأهداف البرنامج (PLOs). يرجى إزالة هذه الارتباطات أولاً.";

        // Phase 13.3 (PID-03, SC2): returned when an edit would clear the program of a course that already has CLOs.
        private const string CourseHasClosProgramMessage =
            "The program of this course cannot be removed because it has course goals (CLOs). Changing its classification needs an explicit academic review first (SC2). / " +
            "لا يمكن إزالة برنامج هذا المقرر لأن له أهدافًا (CLOs). يتطلب تغيير تصنيفه مراجعة أكاديمية واعتمادًا صريحًا أولاً (SC2).";

        // Phase 13.3 (IP16): returned when a program change would contradict the course's program links.
        private const string CourseLinksMismatchMessage =
            "The program of this course cannot be set to this value because the course is linked to other programs. Remove those program links first. / " +
            "لا يمكن تعيين هذا البرنامج للمقرر لأنه مرتبط ببرامج أخرى. يرجى إزالة روابط البرامج الأخرى أولاً.";

        [HttpPost]
        [Authorize(Policy = AppPolicies.AdminOnly)]
        public IActionResult EditCourse(int id, string Code, string NameEn, string NameAr, decimal? Mark, int? programId)
        {
            // OBE-15 / OBE-19: validate before loading, so invalid input never overwrites the stored course.
            if (id <= 0)
            {
                return BadRequest("Invalid ID.");
            }
            var invalid = ValidateCourse(Code, NameEn, NameAr, programId, Mark);
            if (invalid != null)
            {
                return invalid;
            }
            // CC1 / CC3 (Phase 13.2): unique system-wide, excluding the course being edited.
            if (_db.Courses.Any(c => c.Code == Code && c.Id != id))
            {
                return Conflict(InputValidation.DuplicateCourseCodeMessage);
            }
            // Phase 16.3 (IP16-D1): the links are read and the links and ProgramId are written in one serializable
            // transaction, so a concurrent link change cannot leave ProgramId out of step. Disposed = rolled back.
            using var transaction = _db.Database.BeginTransaction(IsolationLevel.Serializable);
            var course = _db.Courses.Find(id);
            if (course == null)
            {
                return NotFound("the Id is not exists");
            }
            // NEW-02: moving a course to another program while its CLOs are mapped to PLOs (program_goal_course_goal)
            // would turn those mappings into cross-program mappings, which the application cannot create or repair
            // (same rule as OBE-16 for PLOs). A course without such mappings can still be moved; same program = unchanged.
            if (programId != course.ProgramId && _db.ProgramGoalCourseGoals.Any(m => m.CourseGoal!.CourseId == id))
            {
                return Conflict(CourseHasMappingsMessage);
            }
            // Phase 13.3 (PID-03, SC2): clearing the program of a course that has CLOs (even without PLO mappings) would
            // reclassify it as a course with no program without the academic review SC2 requires.
            if (course.ProgramId.HasValue && !programId.HasValue && _db.CourseGoals.Any(cg => cg.CourseId == id))
            {
                return Conflict(CourseHasClosProgramMessage);
            }
            // Phase 16.3 (IP16-D1): program_courses is authoritative. The form's Program field (shown from the stored,
            // synchronised ProgramId) is read as the requested single program, turned into a target link set, and
            // ProgramId is then derived from that set. Replaces the Phase 13.3 C2 check with the same intent.
            var linked = _scope.GetLinkedProgramIds(id)!; // the course exists (found above, same transaction)
            // Intent of C1: a stored ProgramId that names a program the course is not linked to, while it has links,
            // is a contradiction. It is reported, never silently overwritten.
            if (course.ProgramId.HasValue && linked.Count > 0 && !linked.Contains(course.ProgramId.Value))
            {
                return Conflict(InputValidation.CourseProgramOutOfSyncMessage);
            }
            List<int> target;
            if (programId == course.ProgramId)
            {
                // Program field unchanged: keep the links. A legacy program with no link yet is recorded as its link
                // (the D4 backfill rule); otherwise ProgramId is re-derived (e.g. null with one link becomes that program).
                target = linked.Count == 0 && course.ProgramId.HasValue
                    ? new List<int> { course.ProgramId.Value }
                    : linked.ToList();
            }
            else if (!programId.HasValue)
            {
                // Program field cleared: remove the link to the program that was shown. Other links stay.
                target = linked.Where(p => p != course.ProgramId).ToList();
            }
            else
            {
                // Program field set to P: allowed only when the course has no link to a program other than the one
                // shown or P itself. A course linked to other programs (e.g. shared) is managed through its links.
                if (linked.Any(p => p != course.ProgramId && p != programId.Value))
                {
                    return Conflict(CourseLinksMismatchMessage);
                }
                target = new List<int> { programId.Value };
            }
            var added = target.Except(linked).ToList();
            var removed = linked.Except(target).ToList();
            if (added.Count > 0 || removed.Count > 0)
            {
                var hasClos = _db.CourseGoals.Any(cg => cg.CourseId == id);
                // IP16-D3: never remove the last link of a course with CLOs (C3 above covers the same case by ProgramId).
                if (hasClos && target.Count == 0)
                {
                    return Conflict(InputValidation.LastLinkHasClosMessage);
                }
                // SC2 / PC-4: a course with CLOs may only gain the first link that records its current program.
                var recordsCurrentProgram = linked.Count == 0 && added.Count == 1 && course.ProgramId == added[0];
                if (hasClos && added.Count > 0 && !recordsCurrentProgram)
                {
                    return Conflict(InputValidation.CourseHasClosReclassifyMessage);
                }
                // PC-R13: a link is only removed when there is no mapping to that program's PLOs. NEW-02 above already
                // refuses any program change with mappings; this keeps the rule explicit for the removed programs.
                if (removed.Count > 0 && _db.ProgramGoalCourseGoals.Any(m => m.CourseGoal!.CourseId == id
                        && m.ProgramGoal != null && m.ProgramGoal.ProgramId.HasValue && removed.Contains(m.ProgramGoal.ProgramId.Value)))
                {
                    return Conflict(CourseHasMappingsMessage);
                }
                var linkedAt = EntityTimestamps.Now();
                foreach (var programToRemove in removed)
                {
                    var link = _db.ProgramCourses.Find(programToRemove, id);
                    if (link != null)
                    {
                        _db.ProgramCourses.Remove(link);
                    }
                }
                foreach (var programToAdd in added)
                {
                    _db.ProgramCourses.Add(new ProgramCourse { ProgramId = programToAdd, CourseId = id, CreatedAt = linkedAt });
                }
            }
            course.Code = Code;
            course.NameEn = NameEn;
            course.NameAr = NameAr;
            course.ProgramId = CourseProgramScope.DeriveProgramId(target);
            course.Mark = Mark;
            // OBE-24: UpdatedAt in UTC (was DateTime.Now) and only when something really changed; CreatedAt is never touched.
            if (EntityTimestamps.HasChanges(_db, course))
            {
                course.UpdatedAt = EntityTimestamps.Now();
            }
            if (!InputValidation.TrySaveChanges(_db, _logger, nameof(EditCourse)))
            {
                return Conflict(InputValidation.SaveFailedMessage);
            }
            transaction.Commit();
            // Phase 16.3: the tracked course now holds its new links (course -> ProgramCourses -> Course), which the
            // JSON serializer would reject as a cycle. Return an untracked copy with the same fields, as before.
            return Ok(ResponseCopy(course));
        }

        // Same JSON shape as returning the tracked course before Phase 16.3 (scalars set, navigations empty or null).
        private static OBE.Models.Course ResponseCopy(OBE.Models.Course course) => new OBE.Models.Course
        {
            Id = course.Id,
            ProgramId = course.ProgramId,
            Code = course.Code,
            NameAr = course.NameAr,
            NameEn = course.NameEn,
            CreatedAt = course.CreatedAt,
            UpdatedAt = course.UpdatedAt,
            Mark = course.Mark
        };
        [HttpPost]
        [Authorize(Policy = AppPolicies.AdminOnly)]
        public IActionResult DeleteCourse(int Id)
        {
            // OBE-17: a missing or non-numeric id binds to 0; reject it before querying.
            if (Id <= 0)
            {
                return BadRequest("Invalid ID.");
            }
            var course = _db.Courses.Find(Id);
            if (course == null)
            {
                return NotFound();
            }
            // Phase 13.2 (PC-R12): program_courses.course_id is Restrict; report the reason instead of a generic failure.
            if (_db.ProgramCourses.Any(pc => pc.CourseId == Id))
            {
                return Conflict(InputValidation.CourseHasProgramLinksMessage);
            }
            // O15: course_instructors and course_sections use Restrict.
            if (_db.CourseInstructors.Any(a => a.CourseId == Id) || _db.CourseSections.Any(s => s.CourseId == Id))
            {
                return Conflict(InputValidation.CourseHasSectionsMessage);
            }
            _db.Courses.Remove(course);
            // OBE-17: a database refusal is logged server-side; the client gets a generic message.
            if (!InputValidation.TrySaveChanges(_db, _logger, nameof(DeleteCourse)))
            {
                return Conflict(InputValidation.DeleteFailedMessage);
            }
            return Ok();
        }
    }
}
