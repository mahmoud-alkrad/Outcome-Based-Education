using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using OBE.Models;
using OBE.Security;
using OBE.Services;
using OBE.Validation;

namespace OBE.Controllers
{
    public class UserController : Controller
    {
        private readonly AppDbContext _db;
        private readonly UserPasswordService _passwords;
        private readonly ILogger<UserController> _logger;
        public UserController(AppDbContext db, UserPasswordService passwords, ILogger<UserController> logger)
        {
            _db = db;
            _passwords = passwords;
            _logger = logger;
        }
        // O12/A12: public registration is closed, so there is no Register action here (GET and POST return 404).
        // Accounts are created by administrators only: UserManagementController.CreateUser.
        [HttpGet]
        [AllowAnonymous]
        public IActionResult Login(string? returnUrl)
        {
            // NEW-11: the cookie middleware sends ?ReturnUrl=... here; keep it (local URLs only) for the form.
            ViewData[ReturnUrlViewDataKey] = Url.IsLocalUrl(returnUrl) ? returnUrl : null;
            return View();
        }
        // NEW-11: ViewData key read by Views/User/Login.cshtml to round-trip the (already validated) return URL.
        public const string ReturnUrlViewDataKey = "ReturnUrl";
        // NEW-10: name of the rate-limiter policy registered in Program.cs (per-IP login attempt limit).
        public const string LoginRateLimitPolicy = "login";
        // The Arabic name, for display only (_Layout). ClaimTypes.Name keeps the English name. Sessions started before this
        // claim existed do not have it, so readers must fall back to ClaimTypes.Name.
        public const string NameArClaimType = "obe:name_ar";
        [HttpPost]
        [AllowAnonymous]
        [EnableRateLimiting(LoginRateLimitPolicy)]
        public async Task<IActionResult> Login (string email , string password, string? returnUrl)
        {
            // NEW-11: only a local URL is ever kept or followed (Url.IsLocalUrl rejects absolute, "//host" and "/\host").
            var safeReturnUrl = Url.IsLocalUrl(returnUrl) ? returnUrl : null;
            ViewData[ReturnUrlViewDataKey] = safeReturnUrl;

            // OBE-25: a ModelState.IsValid check stood here. Binding two strings can never add a ModelState error,
            // so it never ran (and its message was unrelated). The real checks follow.

            // OBE-02: look the user up by email, then verify the password hash
            // (legacy plaintext rows are verified once and re-hashed).
            var user = string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password)
                ? null
                : _db.Users.FirstOrDefault(u => u.Email == email);
            // OBE-04: inactive accounts (is_active = 0) are rejected with the same generic error.
            // Checked before Verify so an inactive legacy row is not re-hashed (row stays unchanged).
            // O13: an account with an empty or unknown role is rejected the same way; no default role is assumed.
            var role = AppRoles.Normalize(user?.Role);
            if (user == null || user.IsActive == false || role == null || !_passwords.Verify(user, password))
            {
                ModelState.AddModelError("Email", "Email and password is not true");
                return View();
            }

            // OBE-01: issue an authentication cookie with identity and role claims.
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.NameEn ?? user.Email),
                new Claim(NameArClaimType, user.NameAr ?? ""),
                new Claim(ClaimTypes.Email, user.Email),
                new Claim(ClaimTypes.Role, role)
            };
            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));

            // A12: students and coordinators have their own home page. The return URL is not followed for them, because
            // it can only be a page of another role (403), e.g. after their role was changed while signed in.
            if (role is AppRoles.Student or AppRoles.ProgramCoordinator)
            {
                return RedirectToAction(AppRoles.HomeAction(role), "Home");
            }
            // NEW-11: return to the page that required login; LocalRedirect re-checks locality and throws otherwise.
            if (safeReturnUrl != null)
            {
                return LocalRedirect(safeReturnUrl);
            }
            return RedirectToAction("GetProgram","Program");
        }

        // OBE-18: POST-only logout; removes the auth cookie and clears the session.
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            HttpContext.Session.Clear();
            return RedirectToAction("Login", "User");
        }

        // OBE-05: only administrators can change a user's role (e.g. promote to Admin).
        [HttpPost]
        [Authorize(Policy = AppPolicies.AdminOnly)]
        [DeadlockConflict(InputValidation.DeadlockMessage)]
        public IActionResult SetRole(int userId, string role)
        {
            var canonical = AppRoles.All.FirstOrDefault(r => string.Equals(r, role, StringComparison.OrdinalIgnoreCase));
            if (canonical == null)
            {
                return BadRequest("Invalid role.");
            }
            // An admin cannot change their own role (prevents accidental self-lockout / self-modification).
            if (User.FindFirstValue(ClaimTypes.NameIdentifier) == userId.ToString())
            {
                return BadRequest("You cannot change your own role.");
            }
            // The links checked below and the save run in one serializable transaction (as in CourseSectionController).
            using var transaction = _db.Database.BeginTransaction(System.Data.IsolationLevel.Serializable);
            AssignmentLocks.Users(_db, userId, CourseAssignmentScope.UserId(User));
            var user = _db.Users.Find(userId);
            if (user == null)
            {
                return NotFound(InputValidation.UserNotFoundMessage);
            }
            // Same rule, in the same kind of transaction, as UserManagementController.DeleteUser: two simultaneous requests
            // of administrators against each other can never leave the system without an active administrator.
            if (canonical != AppRoles.Admin && UserManagementController.IsLastActiveAdmin(_db, user))
            {
                return Conflict(InputValidation.LastActiveAdminRoleMessage);
            }
            if (canonical != AppRoles.Student && _db.CourseEnrollments.Any(e => e.StudentId == userId && e.Status != EnrollmentStatuses.Withdrawn))
            {
                return Conflict(InputValidation.UserHasEnrollmentsMessage);
            }
            if (canonical != AppRoles.Instructor && (_db.CourseInstructors.Any(a => a.InstructorId == userId && a.EndedAt == null)
                    || _db.CourseSections.Any(s => s.CourseInstructor.InstructorId == userId)))
            {
                return Conflict(InputValidation.UserHasAssignmentsMessage);
            }
            // D14: never ended automatically. No database constraint covers this rule, so the locks above matter.
            if (canonical != AppRoles.ProgramCoordinator && ProgramCoordinatorScope.HasActiveAssignment(_db, userId))
            {
                return Conflict(InputValidation.UserHasActiveCoordinatorAssignmentsMessage);
            }
            user.Role = canonical;
            // OBE-24: UTC, like the other entities (was DateTime.Now). The role logic above is unchanged.
            user.UpdatedAt = EntityTimestamps.Now();
            // Phase 6: a database failure (e.g. the user was deleted meanwhile) used to be an unhandled 500.
            // The exception is logged server-side; the client gets the generic message and nothing is saved.
            if (!InputValidation.TrySaveChanges(_db, _logger, nameof(SetRole), rethrowDeadlock: true))
            {
                return Conflict(InputValidation.SaveFailedMessage);
            }
            transaction.Commit();
            return Ok();
        }
    }
}
