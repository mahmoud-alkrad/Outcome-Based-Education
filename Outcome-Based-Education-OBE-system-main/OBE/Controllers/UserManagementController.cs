using System.Data;
using System.Security.Claims;
using System.Text.RegularExpressions;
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
    // Users & roles, administrators only: the list, account creation (the only way to create an account, O12) and deletion.
    // Role changes use the existing POST /User/SetRole (AdminOnly, rejects invalid roles and self-change).
    [Authorize(Policy = AppPolicies.AdminOnly)]
    public class UserManagementController : Controller
    {
        private readonly AppDbContext _db;
        private readonly UserPasswordService _passwords;
        private readonly ILogger<UserManagementController> _logger;
        // Same account rules as the former public registration (OBE-10, NEW-06).
        private const int MinPasswordLength = 8;
        // \z instead of $: in .NET, $ also matches before a trailing "\n".
        private static readonly Regex EmailFormat = new Regex(@"^[^\s@]+@[^\s@]+\.[^\s@]+\z",
            RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(250));

        public UserManagementController(AppDbContext db, UserPasswordService passwords, ILogger<UserManagementController> logger)
        {
            _db = db;
            _passwords = passwords;
            _logger = logger;
        }

        [HttpGet]
        public IActionResult Index()
        {
            var users = _db.Users.AsNoTracking()
                .OrderBy(u => u.NameEn)
                .Select(u => new UserRow
                {
                    Id = u.Id,
                    NameEn = u.NameEn,
                    NameAr = u.NameAr,
                    Email = u.Email,
                    Role = u.Role,
                    IsActive = u.IsActive != false,
                    ProgramCode = u.Program != null ? u.Program.Code : null,
                    CreatedAt = u.CreatedAt
                })
                .ToList()
                // Same mapping as sign-in: an unknown or empty role is null, and that account cannot sign in (O13).
                .Select(u => new UserRow
                {
                    Id = u.Id, NameEn = u.NameEn, NameAr = u.NameAr, Email = u.Email,
                    Role = AppRoles.Normalize(u.Role), IsActive = u.IsActive,
                    ProgramCode = u.ProgramCode, CreatedAt = u.CreatedAt
                })
                .ToList();
            int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var currentUserId);
            var programs = _db.Programs.AsNoTracking()
                .OrderBy(p => p.Code)
                .Select(p => new ProgramOption(p.Id, p.Code, p.NameEn, p.NameAr))
                .ToList();
            return View(new UserManagementViewModel { Users = users, CurrentUserId = currentUserId, Programs = programs });
        }

        // Creates an Instructor, Student or ProgramCoordinator account. The password is hashed before it is stored and
        // is never logged or returned. A 400 carries a message that the form shows.
        [HttpPost]
        public IActionResult CreateUser(string? email, string? password, string? nameAr, string? nameEn, string? role, int? programId)
        {
            // Allow-list, so Admin (or any other value) is refused even when the request does not come from the form.
            var canonicalRole = AppRoles.Creatable.FirstOrDefault(r => string.Equals(r, role, StringComparison.OrdinalIgnoreCase));
            if (canonicalRole == null)
            {
                return BadRequest("Choose a valid role: Instructor, Student or Program coordinator. / اختر دورًا صحيحًا: عضو هيئة تدريس أو طالب أو منسق برنامج.");
            }
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password)
                || string.IsNullOrWhiteSpace(nameAr) || string.IsNullOrWhiteSpace(nameEn))
            {
                return BadRequest("Email, password and both names are required. / البريد الإلكتروني وكلمة المرور والاسمان مطلوبة.");
            }
            if (password.Length < MinPasswordLength)
            {
                return BadRequest($"Password must be at least {MinPasswordLength} characters long. / يجب ألا تقل كلمة المرور عن {MinPasswordLength} أحرف.");
            }
            if (InputValidation.TooLong<User>(_db, nameof(OBE.Models.User.Email), email)
                || InputValidation.TooLong<User>(_db, nameof(OBE.Models.User.NameAr), nameAr)
                || InputValidation.TooLong<User>(_db, nameof(OBE.Models.User.NameEn), nameEn))
            {
                return BadRequest("The email or a name is too long. / البريد الإلكتروني أو أحد الاسمين أطول من الحد المسموح.");
            }
            if (!EmailFormat.IsMatch(email))
            {
                return BadRequest("Enter a valid email address. / أدخل بريدًا إلكترونيًا صحيحًا.");
            }
            // users.program_id is an affiliation only. It is optional for a coordinator: it does not assign them to a
            // program (CoordinatorAssignmentsController does). A value that is not a number is refused too.
            var programUnreadable = ModelState.TryGetValue(nameof(programId), out var programEntry) && programEntry.Errors.Count > 0;
            var programMissing = !programId.HasValue && canonicalRole != AppRoles.ProgramCoordinator;
            if (programUnreadable || programMissing || (programId.HasValue && !_db.Programs.Any(p => p.Id == programId.Value)))
            {
                return BadRequest("Choose a valid program. / اختر برنامجًا صحيحًا.");
            }
            if (_db.Users.Any(u => u.Email == email))
            {
                return BadRequest("This email is already registered. / هذا البريد الإلكتروني مسجل مسبقًا.");
            }

            var now = EntityTimestamps.Now();
            var user = new User
            {
                Email = email,
                ProgramId = programId,
                NameAr = nameAr,
                NameEn = nameEn,
                CreatedAt = now,
                UpdatedAt = now,
                IsActive = true,
                Role = canonicalRole // always set, so the database default ('Instructor') is never used
            };
            user.Password = _passwords.Hash(user, password);
            _db.Users.Add(user);
            // E.g. the same email created concurrently (unique index).
            if (!InputValidation.TrySaveChanges(_db, _logger, nameof(CreateUser)))
            {
                return Conflict(InputValidation.SaveFailedMessage);
            }
            return Ok();
        }

        // Deletes an account that nothing refers to. An account with teaching, enrollment or program coordinator records, ended
        // and withdrawn ones included, is refused: those records are academic history and are never deleted or changed here.
        [HttpPost]
        [DeadlockConflict(InputValidation.DeadlockMessage)]
        public IActionResult DeleteUser(int id)
        {
            // A missing or non-numeric id binds to 0.
            if (id <= 0)
            {
                return BadRequest(InputValidation.InvalidUserIdMessage);
            }
            var actingUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (actingUserId == id.ToString())
            {
                return BadRequest(InputValidation.CannotDeleteOwnAccountMessage);
            }
            // The checks and the delete run in one serializable transaction: no record can be linked to the account between
            // them, and two administrators cannot delete or demote (UserController.SetRole) each other at the same moment.
            using var transaction = _db.Database.BeginTransaction(IsolationLevel.Serializable);
            AssignmentLocks.Users(_db, id, CourseAssignmentScope.UserId(User));
            var user = _db.Users.Find(id);
            if (user == null)
            {
                return NotFound(InputValidation.UserNotFoundMessage);
            }
            var role = AppRoles.Normalize(user.Role);
            if (IsLastActiveAdmin(_db, user))
            {
                return Conflict(InputValidation.LastActiveAdminMessage);
            }
            // Every foreign key to users, whatever the account's current role is. Sections refer to an instructor only
            // through course_instructors. No status or end-date filter: history counts too.
            if (_db.CourseInstructors.Any(a => a.InstructorId == id))
            {
                return Conflict(InputValidation.UserHasTeachingRecordsMessage);
            }
            if (_db.CourseEnrollments.Any(e => e.StudentId == id))
            {
                return Conflict(InputValidation.UserHasEnrollmentRecordsMessage);
            }
            if (_db.CourseEnrollments.Any(e => e.OverrideByUserId == id))
            {
                return Conflict(InputValidation.UserHasEnrollmentOverridesMessage);
            }
            if (_db.ProgramCoordinators.Any(a => a.UserId == id))
            {
                return Conflict(InputValidation.UserHasCoordinatorRecordsMessage);
            }
            if (_db.ProgramCoordinators.Any(a => a.CreatedByUserId == id || a.EndedByUserId == id))
            {
                return Conflict(InputValidation.UserMadeCoordinatorRecordsMessage);
            }
            _db.Users.Remove(user);
            // The foreign keys have no cascade, so the database also refuses the delete if anything still refers to the account.
            if (!InputValidation.TrySaveChanges(_db, _logger, nameof(DeleteUser), rethrowDeadlock: true))
            {
                return Conflict(InputValidation.DeleteFailedMessage);
            }
            transaction.Commit();
            _logger.LogInformation("Account {DeletedUserId} (role {Role}) was deleted by administrator {ActingUserId}.", id, role, actingUserId);
            return Ok();
        }

        /// <summary>
        /// True when the user is an administrator and no other active administrator exists. Call it inside a serializable
        /// transaction that also saves the change: SQL Server then keeps the rows read here locked until the commit, so of
        /// two conflicting requests one waits and sees the other's result, or is refused as a deadlock victim.
        /// </summary>
        internal static bool IsLastActiveAdmin(AppDbContext db, User user) =>
            AppRoles.Normalize(user.Role) == AppRoles.Admin
            && !db.Users.Any(u => u.Id != user.Id && u.Role == AppRoles.Admin && u.IsActive != false);
    }
}
