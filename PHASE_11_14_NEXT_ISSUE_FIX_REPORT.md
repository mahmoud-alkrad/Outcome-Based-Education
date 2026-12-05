# PHASE 11.14 — NEW-10: No Brute-Force Throttling on the Login Endpoint

Date: 2026-11-30 · Branch: `feature/database-setup` · Base: HEAD `04d85f0`
Paths are relative to `Outcome-Based-Education-OBE-system-main/OBE/` unless they are repo-root reports.

## 1. Issue

| | |
|---|---|
| **ID** | **NEW-10**. It was found during source re-inspection in this phase. It is not in `PROJECT_AUDIT.md` or any earlier phase report (a search of all reports for "brute", "lockout" and "rate limit" finds nothing). |
| **Title** | `POST /User/Login` accepts an unlimited number of login attempts, so passwords can be guessed by automated brute force or credential stuffing. |
| **Severity** | **Medium** (security, authentication). The endpoint is anonymous. Passwords only need 8 characters (OBE-10), and the only cost to an attacker is one PBKDF2 verification per request. |
| **Location** | `Controllers/UserController.cs` `Login(string email, string password)` POST; `Program.cs` (middleware pipeline) |

## 2. Root cause

Login has no limit at any layer:
- The application has no rate limiter.
- The `users` table has no failed-attempt counter or lockout columns.
- The Login action does not count failures.

Every POST is verified, and the result comes back right away. The generic error message (OBE-04) stops account enumeration, but it does nothing to stop repeated password guesses against a known email.

## 3. Why this issue was selected

- **Already fixed, so excluded:**
  - NEW-01 to NEW-09 (Phases 11.5–11.13). They are committed in `04d85f0` and earlier, and the working tree was clean at the start of this phase.
  - All `PROJECT_AUDIT.md` issues that can be fixed in code (Phases 11.2–11.4)
- **Blocked by restrictions, so excluded:**
  - OBE-03: Git history rewrite
  - OBE-08: database inspection
  - OBE-24: migration for the `getdate()` defaults
  - A persistent per-account lockout: it would need new `users` columns and a migration
- **Candidates verified against the current source, ranked:**
  1. **NEW-10: no login throttling.** This is a security gap on an anonymous authentication endpoint. .NET 8 includes an in-memory rate limiter in the shared framework, so the fix needs no package, no schema change and no database. **Selected.**
  2. **No `ReturnUrl` after login.** It was confirmed: the form posts to the fixed `/User/Login`, and the action always redirects to `GetProgram`. After a session expires, the user loses the page they were on. This is a usability problem only. Not selected.
  3. **Register email enumeration** ("Email is already registered."). It is still present at `UserController.cs` line 91. This is a design decision (it needs a generic message plus an email-confirmation flow), as Phases 11.10 and 11.11 concluded. Not selected.
  4. **Register password/length/format errors are reported one at a time.** It is still present: there are early `return View();` statements after each group. This is cosmetic. Not selected.
- **Not a duplicate:** no earlier phase touched throttling. OBE-04 (generic error) and OBE-02 (hashing) are separate controls, and neither was changed.

## 4. Files inspected and changed

**Inspected:**
- `PROJECT_AUDIT.md` and every phase report, searched for throttling, lockout and `ReturnUrl`
- `PHASE_11_10`, `11_11` and `11_13` reports (open-issue lists)
- `Controllers/UserController.cs`
- `Views/User/Login.cshtml` (form target and script)
- `Program.cs`: filters, authentication and pipeline order. The connection-string lines were deliberately skipped and not read.
- `OBE.csproj`: only the `TargetFramework`, to confirm `net8.0`

**Changed:**

| File | Change |
|---|---|
| `Program.cs` | 2 `using` lines; an `AddRateLimiter(...)` registration with one named policy; `app.UseRateLimiter()` after `UseRouting()` (+32 / −0) |
| `Controllers/UserController.cs` | `using Microsoft.AspNetCore.RateLimiting;`; a `LoginRateLimitPolicy` constant; `[EnableRateLimiting(LoginRateLimitPolicy)]` on the Login **POST** only (+4 / −0) |
| `PHASE_11_14_NEXT_ISSUE_FIX_REPORT.md` (new, repo root) | This report |

## 5. Exact fix

```diff
 // Controllers/UserController.cs
+using Microsoft.AspNetCore.RateLimiting;
 ...
+        // NEW-10: name of the rate-limiter policy registered in Program.cs (per-IP login attempt limit).
+        public const string LoginRateLimitPolicy = "login";
         [HttpPost]
         [AllowAnonymous]
+        [EnableRateLimiting(LoginRateLimitPolicy)]
         public async Task<IActionResult> Login (string email , string password)
```

```diff
 // Program.cs
+using Microsoft.AspNetCore.RateLimiting;
+using System.Threading.RateLimiting;
 ...
+builder.Services.AddRateLimiter(options =>
+{
+    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
+    options.AddPolicy(OBE.Controllers.UserController.LoginRateLimitPolicy, httpContext =>
+        RateLimitPartition.GetFixedWindowLimiter(
+            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
+            _ => new FixedWindowRateLimiterOptions
+            {
+                PermitLimit = 10,
+                Window = TimeSpan.FromMinutes(1),
+                QueueLimit = 0,
+                AutoReplenishment = true
+            }));
+    options.OnRejected = async (context, cancellationToken) =>
+    {
+        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
+        {
+            context.HttpContext.Response.Headers.RetryAfter =
+                ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(System.Globalization.CultureInfo.InvariantCulture);
+        }
+        context.HttpContext.Response.ContentType = "text/plain; charset=utf-8";
+        await context.HttpContext.Response.WriteAsync(
+            "Too many login attempts. Please wait a minute and try again.", cancellationToken);
+    };
+});
 var app = builder.Build();
 ...
 app.UseRouting();
+app.UseRateLimiter();
 app.UseAuthentication();
```

**Design notes:**
- **Scope:** only the Login POST opts in. There is no global limiter, so the Login GET, Register and all authenticated endpoints behave as before.
- **Partition:** the client IP. One attacker IP cannot lock out other users, unlike a per-email partition, which would let anyone block a victim's account.
- **Limit:** 10 attempts per IP per one-minute fixed window, with no queue. This caps guessing at about 14,400 per IP per day, down from unlimited. It is generous for a person, who rarely mistypes a password 10 times in a minute.
- **Pipeline order:** `UseRateLimiter()` runs after `UseRouting()`, so the endpoint's `[EnableRateLimiting]` metadata can be seen. It runs before MVC, so rejected requests never reach antiforgery, the database or password hashing. That also removes the hashing CPU cost of a flood.
- **Rejection response:** `429 Too Many Requests` with `Retry-After` in seconds and a short plain-text message. No account information is given.

## 6. Behavior before / after

| Scenario | Before | After |
|---|---|---|
| Normal login, success or failure, up to 10 POSTs per minute from one IP | Handled by the action | Unchanged. This includes the NEW-09 email refill and the generic error. |
| 11th and later login POSTs from the same IP within the window | Each one verified, with no limit | `429` with `Retry-After`. The action does not run, so there is no DB lookup and no hash verification. The limit resets when the window ends. |
| GET `/User/Login`, Register, all other endpoints | Not limited | Not limited (unchanged) |

## 7. Remaining limitations and risks

- **Not compiled, run or tested.** Build, tests and runtime checks are prohibited, so the change was verified only by reading the code and reviewing the diff. `AddRateLimiter`, `UseRateLimiter`, `[EnableRateLimiting]`, `RateLimitPartition.GetFixedWindowLimiter`, `FixedWindowRateLimiterOptions`, `MetadataName.RetryAfter` and `IHeaderDictionary.RetryAfter` are standard ASP.NET Core 7+/8 APIs in the shared framework, so no package reference is needed. `ImplicitUsings` supplies `StatusCodes`, `TimeSpan` and `WriteAsync` (already relied on by existing code in `Program.cs`).
- **Reverse proxy / NAT:**
  - The app has no `UseForwardedHeaders` configuration. Behind a reverse proxy, every client shares the proxy's IP and therefore one bucket of 10 attempts per minute.
  - The same happens for users behind one campus NAT.
  - If the app is deployed behind a proxy, configure forwarded headers, or raise `PermitLimit`.
- **In-memory and per instance:** counters reset when the app restarts and are not shared across several server instances.
- **Not a per-account lockout:**
  - An attacker who controls many IPs (a botnet, or IPv6 address rotation) is slowed only per IP.
  - A persistent per-account lockout or a CAPTCHA would need schema changes, a migration or new dependencies. Those are out of scope.
- **Rejection page:** the rejection is a plain-text page, not the styled Login view. Only someone exceeding 10 attempts per minute sees it. They can go back to the Login page once the window ends.
- **Still open, not addressed (one issue per phase):**
  - `ReturnUrl` is ignored after login (usability)
  - Register email enumeration (design decision)
  - Register error ordering (cosmetic)
  - OBE-03, OBE-08 and OBE-24 (blocked)

## 8. Checks not performed

None of the following were done in this phase:
- database connection, SQL or migrations
- tests
- `dotnet build`
- application launch or runtime/browser checks

No connection strings, secrets, credentials or User Secrets were inspected. The connection-string lines of `Program.cs` were deliberately not read. Nothing was staged, committed or pushed, and no Git history was rewritten. Only NEW-10 was fixed.

## 9. Git status

```
 M Outcome-Based-Education-OBE-system-main/OBE/Controllers/UserController.cs
 M Outcome-Based-Education-OBE-system-main/OBE/Program.cs
?? PHASE_11_14_NEXT_ISSUE_FIX_REPORT.md
```

- The diff is insertions only: `Program.cs` +32 and `UserController.cs` +4. All of it is the NEW-10 change, so only one issue was fixed.
- Both files are still uniformly CRLF with the UTF-8 BOM kept. Git prints its usual "LF will be replaced by CRLF" warning.
- Nothing is staged or committed. HEAD is still `04d85f0`.

Phase 11.14 is complete. Phase 11.15 has not been started.
