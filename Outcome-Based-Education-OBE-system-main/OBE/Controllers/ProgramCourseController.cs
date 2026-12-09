using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OBE.Models;
using OBE.Security;
using OBE.Services;
using OBE.Validation;

namespace OBE.Controllers
{
    // Phase 13.2: explicit program-course links (program_courses), managed by Admin only (SC3, PC-R5).
    // One link = program-specific, more than one = shared, none = unassigned (PC-R1 to PC-R3).
    // Links are never inferred from category, type or code prefix (SC4, PC-R10), and unlinking never deletes the course (PC-R11).
    // Phase 16.3 (IP16-D1): Course.ProgramId is a synchronised compatibility field. Every link change here also sets it
    // from the links (one link = that program, none or several = null) in the same transaction.
    [Authorize(Policy = AppPolicies.AdminOnly)]
    public class ProgramCourseController : Controller
    {
        private readonly AppDbContext _db;
        private readonly ILogger<ProgramCourseController> _logger;
        private readonly CourseProgramScope _scope;

        public ProgramCourseController(AppDbContext db, ILogger<ProgramCourseController> logger, CourseProgramScope scope)
        {
            _db = db;
            _logger = logger;
            _scope = scope;
        }

        private const string InvalidIdsMessage = "Invalid course or program ID. / رقم المقرر أو البرنامج غير صحيح.";
        private const string CourseNotFoundMessage = "Course not found. / المقرر غير موجود.";
        private const string ProgramNotFoundMessage = "Program not found. / البرنامج غير موجود.";
        private const string LinkExistsMessage =
            "This course is already linked to this program. / هذا المقرر مرتبط بهذا البرنامج مسبقًا.";
        private const string LinkNotFoundMessage =
            "This course is not linked to this program. / هذا المقرر غير مرتبط بهذا البرنامج.";

        // SC2 / PC-R13: a course with CLOs is not reclassified by a link change without a reviewed conversion.
        private const string CourseHasClosLinkMessage =
            "This link would change the classification of a course that already has course goals (CLOs). " +
            "Such a change needs an explicit academic review first (SC2). / " +
            "هذا الربط يغيّر تصنيف مقرر له أهداف (CLOs) قائمة. يتطلب هذا التغيير مراجعة أكاديمية واعتمادًا صريحًا أولاً (SC2).";

        // Phase 13.3 (IP16): the legacy Course.ProgramId and the links must not contradict each other.
        private const string LegacyProgramMismatchMessage =
            "This course is assigned to a different program in its Program field. Change the course's program, or set it to no program, before linking it to another program. / " +
            "هذا المقرر مسند إلى برنامج آخر في حقل البرنامج. يرجى تغيير برنامج المقرر أو تركه دون برنامج قبل ربطه ببرنامج آخر.";

        // O11 / §9 / PC-R13: removing the link would leave CLO -> PLO mappings to a program the course no longer serves.
        private const string UnlinkHasMappingsMessage =
            "This link cannot be removed because the course goals (CLOs) of this course are mapped to program goals (PLOs) of this program. Remove those mappings first. / " +
            "لا يمكن إزالة هذا الربط لأن أهداف هذا المقرر (CLOs) مرتبطة بأهداف هذا البرنامج (PLOs). يرجى إزالة هذه الارتباطات أولاً.";

        // Lists the programs a course is linked to (for the Admin screen and for review).
        [HttpGet]
        public IActionResult GetCourseLinks(int courseId)
        {
            if (courseId <= 0)
            {
                return BadRequest(InvalidIdsMessage);
            }
            // Phase 16.1: links and classification come from CourseProgramScope (program_courses only).
            // Null means the course does not exist. The response shape is unchanged.
            var scopeLinks = _scope.GetLinks(courseId);
            if (scopeLinks == null)
            {
                return NotFound(CourseNotFoundMessage);
            }
            var links = scopeLinks
                .Select(l => new
                {
                    programId = l.ProgramId,
                    programCode = l.ProgramCode,
                    programNameEn = l.ProgramNameEn,
                    programNameAr = l.ProgramNameAr,
                    createdAt = l.LinkedAt
                })
                .ToList();
            var classification = CourseProgramScope.Classify(links.Count).ToString();
            return Ok(new { courseId, classification, links });
        }

        [HttpPost]
        public IActionResult LinkProgram(int courseId, int programId)
        {
            // A missing or non-numeric id binds to 0 and is rejected here.
            if (courseId <= 0 || programId <= 0)
            {
                return BadRequest(InvalidIdsMessage);
            }
            // Phase 16.3 (IP16-D1): read the links and write the link plus the derived ProgramId in one serializable
            // transaction, so concurrent link changes cannot leave ProgramId out of step. Disposed = rolled back.
            using var transaction = _db.Database.BeginTransaction(IsolationLevel.Serializable);
            var course = _db.Courses.Find(courseId);
            if (course == null)
            {
                return NotFound(CourseNotFoundMessage);
            }
            if (!_db.Programs.Any(p => p.Id == programId))
            {
                return NotFound(ProgramNotFoundMessage);
            }
            var existingProgramIds = _scope.GetLinkedProgramIds(courseId)!; // the course exists (found above)
            if (existingProgramIds.Contains(programId))
            {
                return Conflict(LinkExistsMessage);
            }
            // Phase 16.3 (C1 replaced by the synchronisation rule, Phase 16.0 gate G3). C1's intent is kept: a stored
            // Course.ProgramId that names a program which is neither linked nor the program being linked contradicts the
            // links, and is refused rather than silently overwritten. Otherwise linking a second program is allowed and
            // makes the course Shared (ProgramId = null), subject to SC2 below.
            if (course.ProgramId.HasValue && course.ProgramId.Value != programId
                && !existingProgramIds.Contains(course.ProgramId.Value))
            {
                return Conflict(LegacyProgramMismatchMessage);
            }
            // SC2 / PC-R13: for a course that already has CLOs, the only link allowed without review is the first link that
            // records its current program (Course.ProgramId). Any other link would make it program-specific to a different
            // program or shared, which would change the meaning of its existing CLOs and their PLO mappings (O11).
            var recordsCurrentProgram = existingProgramIds.Count == 0 && course.ProgramId == programId;
            if (!recordsCurrentProgram && _db.CourseGoals.Any(cg => cg.CourseId == courseId))
            {
                return Conflict(CourseHasClosLinkMessage);
            }

            _db.ProgramCourses.Add(new ProgramCourse
            {
                ProgramId = programId,
                CourseId = courseId,
                CreatedAt = EntityTimestamps.Now()
            });
            // Phase 16.3 (IP16-D1): ProgramId follows the links, in the same SaveChanges.
            SyncProgramId(course, existingProgramIds.Append(programId).ToList());
            // A concurrent duplicate link hits the composite primary key and is reported as a conflict.
            if (!InputValidation.TrySaveChanges(_db, _logger, nameof(LinkProgram)))
            {
                return Conflict(InputValidation.SaveFailedMessage);
            }
            transaction.Commit();
            return Ok(new { message = "Program linked to the course. / تم ربط البرنامج بالمقرر." });
        }

        [HttpPost]
        public IActionResult UnlinkProgram(int courseId, int programId)
        {
            if (courseId <= 0 || programId <= 0)
            {
                return BadRequest(InvalidIdsMessage);
            }
            // Phase 16.3 (IP16-D1): same serializable transaction pattern as LinkProgram.
            using var transaction = _db.Database.BeginTransaction(IsolationLevel.Serializable);
            var link = _db.ProgramCourses.Find(programId, courseId);
            if (link == null)
            {
                return NotFound(LinkNotFoundMessage);
            }
            // O11 / §9 / PC-R13: keep CLO -> PLO mapping integrity.
            if (_db.ProgramGoalCourseGoals.Any(m => m.CourseGoal!.CourseId == courseId && m.ProgramGoal!.ProgramId == programId))
            {
                return Conflict(UnlinkHasMappingsMessage);
            }
            var course = _db.Courses.Find(courseId)!; // the link's foreign key guarantees the course exists
            var existingProgramIds = _scope.GetLinkedProgramIds(courseId)!;
            // Phase 16.3 (intent of C1): a stored ProgramId that is not one of the course's links is not overwritten.
            if (course.ProgramId.HasValue && !existingProgramIds.Contains(course.ProgramId.Value))
            {
                return Conflict(LegacyProgramMismatchMessage);
            }
            var remaining = existingProgramIds.Where(p => p != programId).ToList();
            // IP16-D3: the last link of a course with CLOs is never removed (no reclassification to Unassigned before
            // the SC2 review mechanism exists).
            if (remaining.Count == 0 && _db.CourseGoals.Any(cg => cg.CourseId == courseId))
            {
                return Conflict(InputValidation.LastLinkHasClosMessage);
            }
            // PC-R11: only the link is removed; the course and its data are untouched (apart from the synchronised ProgramId).
            _db.ProgramCourses.Remove(link);
            SyncProgramId(course, remaining);
            if (!InputValidation.TrySaveChanges(_db, _logger, nameof(UnlinkProgram)))
            {
                return Conflict(InputValidation.DeleteFailedMessage);
            }
            transaction.Commit();
            return Ok(new { message = "Program link removed. The course was not deleted. / تمت إزالة ربط البرنامج، ولم يُحذف المقرر." });
        }

        // Phase 16.3 (IP16-D1): sets Course.ProgramId to the value derived from the course's links after the change
        // (one link = that program, otherwise null). UpdatedAt only when the value really changes (OBE-24).
        private void SyncProgramId(OBE.Models.Course course, IReadOnlyCollection<int> linksAfterChange)
        {
            course.ProgramId = CourseProgramScope.DeriveProgramId(linksAfterChange);
            if (EntityTimestamps.HasChanges(_db, course))
            {
                course.UpdatedAt = EntityTimestamps.Now();
            }
        }
    }
}
