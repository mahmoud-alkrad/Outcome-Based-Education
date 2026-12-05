# Phase 11.17 — NEW-13: No Throttling on the Anonymous Register Endpoint

## 1. Issue

| Field | Value |
|---|---|
| **ID** | **NEW-13**. It was found during source re-inspection in this phase. It is not in `PROJECT_AUDIT.md`, but `PHASE_11_16_NEW12_REGISTER_VALIDATION_ERRORS_REPORT.md` §8 records it: "The Login rate limiter (NEW-10) does not cover Register." |
| **Title** | `POST /User/Register` has no rate limit |
| **Severity** | **Medium** (security / abuse resistance). The endpoint is anonymous and has no throttle. It writes rows and runs a deliberately expensive hash. |
| **Location** | `Controllers/UserController.cs`, `Register(...)` (POST); `Program.cs`, `AddRateLimiter` |

## 2. Root cause

NEW-10 (Phase 11.14) added an in-memory per-IP rate limiter, but only the Login POST opts in (`[EnableRateLimiting(LoginRateLimitPolicy)]`). The Register POST is the only other anonymous state-changing endpoint, and it had no limit.

Every Register request runs up to two database lookups (duplicate email and Program ID existence). Every valid request also runs a PBKDF2 hash (`UserPasswordService.Hash`) and inserts a `users` row. As a result, one client could:

- **Create accounts in bulk** with no bound. Each account is an active Instructor (OBE-05), so this is junk data that can sign in and read every page.
- **Spend server CPU** on the hash and database work with no limit.
- **Check whether an email is registered** with unlimited requests. The "Email is already registered." message is the separate open design decision, but the missing throttle is what made bulk probing possible.

The antiforgery token (OBE-11) does not prevent this. The token is freely available from the public Register GET page.

**Confirmed present before the change:** at HEAD (`4445f17`), `Register` (POST) had only `[HttpPost]` and `[AllowAnonymous]`. `Program.cs` registered only the `"login"` policy, and its comment says "no other endpoint is limited."

## 3. Why selected

- **Already fixed, so excluded:** NEW-01 to NEW-12 (Phases 11.5–11.16, committed; the working tree was clean at the start). All code-fixable `PROJECT_AUDIT.md` issues (Phases 11.2–11.4).
- **Blocked, so excluded:**
  - Register email enumeration: needs a design decision (generic message plus a confirmation flow).
  - OBE-03: needs a Git history rewrite.
  - OBE-08: needs legacy database inspection.
  - OBE-24: needs a migration for the `getdate()` defaults.
- **Considered and rejected:** Instructors can create, edit and delete CLOs (`CourseGoalController` has no `AdminOnly`). This is intentional according to the role matrix in `PHASE_1_SECURITY_REPORT.md` (§ role table, line 23), so it is not a defect.
- **Why NEW-13:** it is the only remaining unprotected anonymous write endpoint, so it is a security gap. The fix reuses the NEW-10 mechanism (shared framework, no package, no schema, no database). It does not decide the enumeration question. It only bounds the request rate, which is useful whatever the message design ends up being.
- **Not a duplicate:** NEW-10 covered Login only, and Phases 11.14–11.16 record that Register was left out.

## 4. Files

**Inspected**
- `PROJECT_AUDIT.md`
- Phase reports 11.1 and 11.10–11.16, and `PHASE_1_SECURITY_REPORT.md` (role matrix)
- `Controllers/UserController.cs`
- `Program.cs` from the MVC registration onward. The connection-string lines were not examined.
- The authorization attributes of every controller (searched)

**Changed**
- `Outcome-Based-Education-OBE-system-main/OBE/Program.cs`
- `Outcome-Based-Education-OBE-system-main/OBE/Controllers/UserController.cs`

**Created**
- This report.

## 5. Exact fix

`UserController.cs`: a policy-name constant and the attribute on the Register POST only. The Register GET is not limited.

```csharp
// NEW-13: name of the rate-limiter policy registered in Program.cs (per-IP registration attempt limit).
public const string RegisterRateLimitPolicy = "register";
[HttpPost]
[AllowAnonymous]
[EnableRateLimiting(RegisterRateLimitPolicy)]
public IActionResult Register(...)
```

`Program.cs`, inside the existing `AddRateLimiter`:

- A second policy with the same shape as Login: a fixed window per client IP, 10 permits per **10 minutes**, no queue.
- The shared `OnRejected` text changed from "Too many login attempts. Please wait a minute and try again." to "Too many attempts. Please wait a few minutes and try again." It is now shown for both policies, and the Register window is longer than one minute. The exact wait is still sent in the `Retry-After` header.
- A one-line comment was added to the NEW-10 header, which previously said only Login was limited.

```csharp
options.AddPolicy(OBE.Controllers.UserController.RegisterRateLimitPolicy, httpContext =>
    RateLimitPartition.GetFixedWindowLimiter(
        httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 10,
            Window = TimeSpan.FromMinutes(10),
            QueueLimit = 0,
            AutoReplenishment = true
        }));
```

The pipeline order is unchanged. `UseRateLimiter()` already runs after `UseRouting()`, so endpoint metadata is visible.

## 6. Before / after behavior

| Scenario | Before | After |
|---|---|---|
| Normal registration (valid or invalid), up to 10 POSTs per 10 minutes from one IP | Handled by the action | Unchanged, including NEW-07, NEW-08 and NEW-12 behavior |
| 11th and later Register POST within the window from one IP | Handled (no limit) | `429`, `Retry-After`, plain-text message; the action does not run, so there are no lookups, hash or insert |
| GET `/User/Register` | Unlimited | Unlimited (unchanged) |
| Login POST, more than 10 per minute | `429`, "Too many login attempts. Please wait a minute…" | `429`, "Too many attempts. Please wait a few minutes…" (same limit, same header) |
| Login and Register counters | n/a | Separate. Using Register does not use up Login attempts. |

## 7. Remaining limitations

- **Not compiled, run or tested.** Build, tests and runtime checks are prohibited, so the change was verified only by reading the code and reviewing the diff. The change uses only the APIs NEW-10 already uses (`AddPolicy`, `RateLimitPartition.GetFixedWindowLimiter`, `FixedWindowRateLimiterOptions`, `[EnableRateLimiting]`). `Microsoft.AspNetCore.RateLimiting` is already imported in `UserController.cs`.
- **Proxy and NAT:** the same caveat as NEW-10. There is no `UseForwardedHeaders`, so clients behind one proxy or campus NAT share one bucket. Many students registering at once from one network can hit 429. If that is expected, raise `PermitLimit` or configure forwarded headers.
- **In-memory and per instance:** counters reset when the app restarts and are not shared across servers.
- **Not a full anti-automation control:** an attacker with many IPs is only slowed per IP. A CAPTCHA or email confirmation would need new dependencies or a design decision.
- **Enumeration is reduced, not solved:** the "Email is already registered." message remains. Only the probing rate is bounded. This is still an open design decision.
- **Rejection page:** a plain-text 429, as for Login, not the styled Register view.
- **Login message wording changed:** the Login 429 text is now generic. The limit and status code are unchanged.
- **Still open (one issue per phase):**
  - Register email enumeration (design decision)
  - OBE-03, OBE-08 and OBE-24 (blocked)

## 8. Checks not performed

None of the following were done in this phase:
- database connection, SQL or migrations
- tests
- `dotnet build`
- application launch or runtime/browser checks

No connection strings, secrets, credentials or User Secrets were inspected. Nothing was staged, committed or pushed, and no Git history was rewritten. Only NEW-13 was addressed.

## 9. Git status

```
 M Outcome-Based-Education-OBE-system-main/OBE/Controllers/UserController.cs
 M Outcome-Based-Education-OBE-system-main/OBE/Program.cs
?? PHASE_11_17_NEXT_ISSUE_FIX_REPORT.md
```

- **`git diff --stat`:** 2 files, 19 insertions, 1 deletion. Every hunk is part of NEW-13: the Register policy constant and attribute, the Register policy registration, the shared rejection text, and the related comments. No other method, view or file was touched.
- **Line endings:**
  - `UserController.cs` is all CRLF (253 lines), as before.
  - `Program.cs` is all LF (199 lines), as it was at HEAD; the diff shows no whole-file change.
  - Git's "LF will be replaced by CRLF" warning for `Program.cs` comes from the existing autocrlf setting and is not new.
- **Commits:** nothing is staged or committed. HEAD is still `4445f17`.

Phase 11.17 is complete. Phase 11.18 has not been started.
