using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OBE.Models;
using OBE.Security;
using OBE.Services;
using OBE.UI;
using OBE.Validation;

namespace OBE.Controllers
{
    // Which coordinators are responsible for which programs, administrators only (A11). A program can have several
    // coordinators and a coordinator several programs. Nothing is deleted: ending an assignment keeps it as history (D2).
    [Authorize(Policy = AppPolicies.AdminOnly)]
    public class CoordinatorAssignmentsController : Controller
    {
        public const string InvalidProgramMessage = "Choose a valid program. / اختر برنامجًا صحيحًا.";
        public const string InactiveProgramMessage =
            "This program is inactive, so it cannot get a new coordinator. / هذا البرنامج غير نشط، فلا يمكن تعيين منسق جديد له.";
        public const string InvalidCoordinatorMessage =
            "Choose an active account with the Program coordinator role. / اختر حسابًا فعّالًا بدور منسق برنامج.";
        public const string AlreadyAssignedMessage =
            "This coordinator is already assigned to this program. / هذا المنسق معيّن على هذا البرنامج مسبقًا.";
        public const string AssignmentNotFoundMessage = "Assignment not found. / التعيين غير موجود.";
        public const string AssignmentChangedMessage =
            "This assignment was changed meanwhile and was not ended. Reload the page. / تغيّر هذا التعيين في الأثناء ولم يُلغَ. أعد تحميل الصفحة.";
        public const string EndDeadlockMessage =
            "The assignment was not ended, and the coordinator still has access. Reload the page and try again. / " +
            "لم يُلغَ التعيين، وما زال المنسق يملك الوصول. أعد تحميل الصفحة وحاول مجددًا.";

        private readonly AppDbContext _db;
        private readonly ILogger<CoordinatorAssignmentsController> _logger;

        public CoordinatorAssignmentsController(AppDbContext db, ILogger<CoordinatorAssignmentsController> logger)
        {
            _db = db;
            _logger = logger;
        }

        [HttpGet]
        public IActionResult Index() => View(CoordinatorQueries.AdminPage(_db));

        [HttpPost]
        [DeadlockConflict(InputValidation.DeadlockMessage)]
        public IActionResult Assign(int programId, int userId)
        {
            var actingUserId = CourseAssignmentScope.UserId(User);
            using var transaction = _db.Database.BeginTransaction(IsolationLevel.Serializable);
            AssignmentLocks.Users(_db, userId, actingUserId);
            AssignmentLocks.Program(_db, programId);

            var program = _db.Programs.AsNoTracking().FirstOrDefault(p => p.Id == programId);
            if (program == null)
            {
                return BadRequest(InvalidProgramMessage);
            }
            // D11: an unknown state (null) counts as inactive, as on the program pages.
            if (program.IsActive != true)
            {
                return Conflict(InactiveProgramMessage);
            }
            if (!_db.Users.Any(u => u.Id == userId && u.Role == AppRoles.ProgramCoordinator && u.IsActive != false))
            {
                return BadRequest(InvalidCoordinatorMessage);
            }
            if (_db.ProgramCoordinators.Any(a => a.UserId == userId && a.ProgramId == programId && a.EndedAt == null))
            {
                return Conflict(AlreadyAssignedMessage);
            }
            var assignment = new ProgramCoordinator
            {
                UserId = userId,
                ProgramId = programId,
                CreatedAt = EntityTimestamps.Now(),
                CreatedByUserId = actingUserId
            };
            _db.ProgramCoordinators.Add(assignment);
            // The unique index on open assignments also refuses a duplicate (D16).
            if (!InputValidation.TrySaveChanges(_db, _logger, nameof(Assign), rethrowDeadlock: true))
            {
                return Conflict(InputValidation.SaveFailedMessage);
            }
            transaction.Commit();
            _logger.LogInformation("Assignment {AssignmentId}: administrator {ActingUserId} assigned coordinator {UserId} to program {ProgramId}.",
                assignment.Id, actingUserId, userId, programId);
            return Ok();
        }

        [HttpPost]
        [DeadlockConflict(EndDeadlockMessage)]
        public IActionResult End(int id)
        {
            // Only to know which account to lock first. It is read before the transaction, so it holds no lock, and as a
            // single value, so the row itself is read again from the database below.
            var userId = _db.ProgramCoordinators.Where(a => a.Id == id).Select(a => (int?)a.UserId).FirstOrDefault();
            if (userId == null)
            {
                return NotFound(AssignmentNotFoundMessage);
            }
            var actingUserId = CourseAssignmentScope.UserId(User);
            using var transaction = _db.Database.BeginTransaction(IsolationLevel.Serializable);
            AssignmentLocks.Users(_db, userId.Value, actingUserId);
            AssignmentLocks.Assignment(_db, id);

            var assignment = _db.ProgramCoordinators.Find(id);
            if (assignment == null)
            {
                return NotFound(AssignmentNotFoundMessage);
            }
            if (assignment.UserId != userId)
            {
                return Conflict(AssignmentChangedMessage);
            }
            // Already ended, perhaps by another administrator: the first date and name are kept.
            if (assignment.EndedAt != null)
            {
                return Ok();
            }
            assignment.EndedAt = EntityTimestamps.Now();
            assignment.EndedByUserId = actingUserId;
            if (!InputValidation.TrySaveChanges(_db, _logger, nameof(End), rethrowDeadlock: true))
            {
                return Conflict(InputValidation.SaveFailedMessage);
            }
            transaction.Commit();
            _logger.LogInformation("Assignment {AssignmentId} was ended by administrator {ActingUserId}.", id, actingUserId);
            return Ok();
        }
    }
}
