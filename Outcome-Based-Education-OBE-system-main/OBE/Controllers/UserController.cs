using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using OBE.Models;
using OBE.Security;
using OBE.Validation;

namespace OBE.Controllers
{
    public class UserController : Controller
    {
        private readonly AppDbContext _db;
        private readonly UserPasswordService _passwords;
        private readonly ILogger<UserController> _logger;
        // OBE-10: one server-side minimum, kept equal to the Register view's minlength="8".
        private const int MinPasswordLength = 8;
        // NEW-06: server-side copy of the Register view's isValidEmail() pattern (local@domain.tld, no spaces).
        // \z instead of $: in .NET, $ also matches before a trailing "\n", which the JavaScript pattern rejects.
        private static readonly Regex EmailFormat = new Regex(@"^[^\s@]+@[^\s@]+\.[^\s@]+\z",
            RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(250));
        public UserController(AppDbContext db, UserPasswordService passwords, ILogger<UserController> logger)
        {
            _db = db;
            _passwords = passwords;
            _logger = logger;
        }
        [AllowAnonymous]
        public IActionResult Register()
        {
         return View();
        }
        // NEW-13: name of the rate-limiter policy registered in Program.cs (per-IP registration attempt limit).
        public const string RegisterRateLimitPolicy = "register";
        [HttpPost]
        [AllowAnonymous]
        [EnableRateLimiting(RegisterRateLimitPolicy)]
        public IActionResult Register(string email,string password,int programId,string name_ar,string name_en)
        {
            // OBE-10: validate required fields before touching password (null/empty/whitespace never reaches .Length).
            // Each missing field gets its own message in the Register view; the password is never logged or echoed back.
            var missingField = false;
            if (string.IsNullOrWhiteSpace(email))
            {
                missingField = true;
                ModelState.AddModelError("email", "Email is required.");
            }
            if (string.IsNullOrWhiteSpace(password))
            {
                missingField = true;
                ModelState.AddModelError("password", "Password is required.");
            }
            if (string.IsNullOrWhiteSpace(name_ar))
            {
                missingField = true;
                ModelState.AddModelError("name_ar", "Arabic name is required.");
            }
            if (string.IsNullOrWhiteSpace(name_en))
            {
                missingField = true;
                ModelState.AddModelError("name_en", "English name is required.");
            }
            // NEW-12: the checks below used to return after the first failure, so a form with several independent
            // problems showed only one message per submit. Each check now records its error and the form is
            // re-rendered once at the end with all of them. Checks that depend on an earlier one for the same field
            // (email: required -> length -> format -> duplicate) still run only when that earlier check passed.
            // A local flag (not ModelState.ErrorCount) keeps model-binding errors out of the decision, as in OBE-10.
            var invalid = missingField;
            // OBE-10: the minimum matches the Register form's client rule (8 characters); only checked when present.
            if (!string.IsNullOrWhiteSpace(password) && password.Length < MinPasswordLength)
            {
                invalid = true;
                ModelState.AddModelError("password", $"Password must be at least {MinPasswordLength} characters long.");
            }
            // NEW-04: reject values longer than the users columns (HasMaxLength in AppDbContext) before any query or save,
            // so an over-long value gets its own field message instead of the generic save-failed message.
            var emailTooLong = AddTooLongError("email", nameof(OBE.Models.User.Email), "Email", email);
            var tooLongField = emailTooLong;
            tooLongField |= AddTooLongError("name_ar", nameof(OBE.Models.User.NameAr), "Arabic name", name_ar);
            tooLongField |= AddTooLongError("name_en", nameof(OBE.Models.User.NameEn), "English name", name_en);
            invalid |= tooLongField;
            // NEW-06: the email format was only checked by the Register view's script, so a direct POST could store
            // any non-empty text as an account email. Same rule as the view's isValidEmail(); runs only after the
            // required and length checks passed, so the input is non-empty and at most 255 characters.
            var emailUsable = !string.IsNullOrWhiteSpace(email) && !emailTooLong;
            if (emailUsable && !EmailFormat.IsMatch(email))
            {
                invalid = true;
                emailUsable = false;
                ModelState.AddModelError("email", "Please enter a valid email address.");
            }
            // The duplicate lookup only runs for a well-formed email, exactly as before.
            if (emailUsable && _db.Users.Any(u => u.Email == email))
            {
                invalid = true;
                ModelState.AddModelError("email", "Email is already registered.");
            }
            // OBE-13: users.program_id is a foreign key; an unknown program used to fail with a 500.
            if (programId <= 0 || !_db.Programs.Any(p => p.Id == programId))
            {
                invalid = true;
                ModelState.AddModelError("programId", "Invalid Program ID.");
            }
            if (invalid)
            {
                return View();
            }
            // OBE-24: UTC timestamps, like the other entities (was DateTime.Now).
            var now = EntityTimestamps.Now();
            var user = new User
            {
                Email = email,
                ProgramId = programId,
                NameAr = name_ar,
                NameEn = name_en,
                CreatedAt = now,
                UpdatedAt = now,
                IsActive = true,
                // OBE-05: public registration always gets the least-privileged role.
                Role = AppRoles.Instructor
            };
            // OBE-02: store only the hash, never the plaintext password.
            user.Password = _passwords.Hash(user, password);
            _db.Users.Add(user);
            // OBE-13: e.g. the same email registered concurrently (unique index) -> safe message, no 500.
            if (!InputValidation.TrySaveChanges(_db, _logger, nameof(Register)))
            {
                ModelState.AddModelError("", InputValidation.SaveFailedMessage);
                return View();
            }
            // NEW-07: the Register form is a plain HTML POST, so Ok("...") left the browser on a bare text/plain page
            // with no way onward. Post/Redirect/Get to the Login page instead; it shows a one-time success notice.
            TempData[RegisteredTempDataKey] = true;
            return RedirectToAction(nameof(Login));
        }
        // NEW-07: TempData key read by Views/User/Login.cshtml to show the "registration succeeded" notice once.
        public const string RegisteredTempDataKey = "Registered";
        // NEW-04: adds a field-specific error when value exceeds the User property's max length declared in
        // AppDbContext (HasMaxLength), the same source InputValidation.TooLong uses, so the limit is not duplicated.
        private bool AddTooLongError(string key, string property, string label, string? value)
        {
            var max = _db.Model.FindEntityType(typeof(User))?.FindProperty(property)?.GetMaxLength();
            if (!max.HasValue || value == null || value.Length <= max.Value)
            {
                return false;
            }
            ModelState.AddModelError(key, $"{label} must be at most {max.Value} characters long.");
            return true;
        }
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
            if (user == null || user.IsActive == false || !_passwords.Verify(user, password))
            {
                ModelState.AddModelError("Email", "Email and password is not true");
                return View();
            }

            // OBE-01: issue an authentication cookie with identity and role claims.
            var role = AppRoles.Normalize(user.Role);
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.NameEn ?? user.Email),
                new Claim(ClaimTypes.Email, user.Email),
                new Claim(ClaimTypes.Role, role)
            };
            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));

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
            var user = _db.Users.Find(userId);
            if (user == null)
            {
                return NotFound("User not found.");
            }
            user.Role = canonical;
            // OBE-24: UTC, like the other entities (was DateTime.Now). The role logic above is unchanged.
            user.UpdatedAt = EntityTimestamps.Now();
            // Phase 6: a database failure (e.g. the user was deleted meanwhile) used to be an unhandled 500.
            // The exception is logged server-side; the client gets the generic message and nothing is saved.
            if (!InputValidation.TrySaveChanges(_db, _logger, nameof(SetRole)))
            {
                return Conflict(InputValidation.SaveFailedMessage);
            }
            return Ok();
        }
    }
}
