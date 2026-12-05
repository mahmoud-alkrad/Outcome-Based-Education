# Phase 11.17 — NEW-13: No Rate Limiting on the Register Endpoint

## 1. Issue

| Field | Value |
|---|---|
| **ID** | NEW-13. It was found during source inspection. It is not in `PROJECT_AUDIT.md`. Phase 11.14 §5–§6 and Phase 11.16 §8 recorded it as a known residual gap ("Register … not limited"; "The Login rate limiter (NEW-10) does not cover Register"). |
| **Title** | `POST /User/Register` is anonymous and accepts an unlimited number of requests. |
| **Severity** | Medium (security / availability). The endpoint is unauthenticated and creates accounts. |
| **Location** | `Controllers/UserController.cs` (the `Register` POST action) and `Program.cs` (the `AddRateLimiter` registration) |

## 2. Root cause

NEW-10 (Phase 11.14) added an in-memory rate limiter, but only the Login POST opted in. Its `[EnableRateLimiting]` attribute was the only one in the codebase, and there is no global limiter. As a result, every Register POST ran the full action with no limit at all:

- up to two indexed lookups (duplicate email, Program ID existence);
- for a valid form, a PBKDF2 password hash (OBE-02) and a database insert.

One client could therefore do three things without bound:
- create Instructor accounts in bulk (spam accounts);
- use the CPU-heavy hash and the inserts to load the server and database;
- probe "Email is already registered." for many addresses. This is the still-open enumeration issue: a limit does not resolve it, but it does slow it down.

**Confirmed present before the change:** at HEAD `4445f17`, the Register POST carries only `[HttpPost]` and `[AllowAnonymous]`. The `Program.cs` limiter defines only the `login` policy, and its comment reads "Only the Login POST opts in … no other endpoint is limited."

## 3. Why selected

- It is the highest-priority remaining issue that can be fixed in source code alone. It is a security gap on an anonymous, state-changing endpoint. It reuses the NEW-10 infrastructure that is already in place, so it needs no package, schema, migration, database or design decision.
- The other open items were excluded:
  - **Register email enumeration:** needs a product/design decision. Not addressed.
  - **OBE-03:** needs a Git history rewrite.
  - **OBE-08:** needs legacy database inspection.
  - **OBE-24:** needs a migration.
- **Not a duplicate:** NEW-10 covers Login only. No earlier phase added a policy for Register.
- **Note on prior work:** an uncommitted, unreported draft of this exact change was already in the working copy at the start of this phase. It is the `UserController.cs` and `Program.cs` hunks below, apart from the one comment fix. It was adopted, not discarded, after the review in §5. No other uncommitted change was present.

## 4. Files

**Inspected**
- `PROJECT_AUDIT.md` (issue index; no rate-limit entry)
- `PHASE_11_14_NEXT_ISSUE_FIX_REPORT.md` (NEW-10 design, pipeline order, scope statement)
- `PHASE_11_15_NEW11_RETURNURL_FIX_REPORT.md` and `PHASE_11_16_NEW12_REGISTER_VALIDATION_ERRORS_REPORT.md` (open-issue lists)
- `Controllers/UserController.cs`, lines 1–45 (usings, Register GET/POST attributes)
- `Program.cs`, only the `using` lines, the `AddRateLimiter` block (lines 112–154) and the middleware order (`UseRouting` → `UseRateLimiter` → `UseAuthentication`). The connection-string lines were not read.

**Changed**

| File | Change |
|---|---|
| `Controllers/UserController.cs` | Adds a `RegisterRateLimitPolicy = "register"` constant and `[EnableRateLimiting(RegisterRateLimitPolicy)]` on the Register **POST** only (+3 / −0) |
| `Program.cs` | Adds a second `AddPolicy` for `register`, makes the shared rejection text neutral, and corrects the NEW-10 scope comment (+17 / −2) |

**Created**
- This report.

## 5. Exact fix

**`UserController.cs`**

```csharp
// NEW-13: name of the rate-limiter policy registered in Program.cs (per-IP registration attempt limit).
public const string RegisterRateLimitPolicy = "register";
[HttpPost]
[AllowAnonymous]
[EnableRateLimiting(RegisterRateLimitPolicy)]
public IActionResult Register(string email,string password,int programId,string name_ar,string name_en)
```

`using Microsoft.AspNetCore.RateLimiting;` was already present from NEW-10.

**`Program.cs`**, inside the existing `AddRateLimiter`:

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

Two further changes in the same block:
- **Rejection body:** "Too many login attempts. Please wait a minute and try again." becomes "Too many attempts. Please wait a few minutes and try again." The `OnRejected` handler is shared by both policies, so the text no longer names Login, and the exact wait is still sent in `Retry-After`.
- **Scope comment:** the NEW-10 comment now says that Login and Register opt in. The draft had left the stale "no other endpoint is limited" line in place. This was the only change this phase made to the draft.

**Review of the adopted draft**
- **Same structure as NEW-10:** a constant on the controller is referenced from `Program.cs`, and the policy is partitioned by IP.
- **Pipeline order already correct:** `UseRateLimiter()` runs after `UseRouting()`, so the endpoint metadata can be seen, and before MVC. A rejected Register request therefore never reaches antiforgery, the database or the hash.
- **No new usings needed:** `System.Threading.RateLimiting` and `Microsoft.AspNetCore.RateLimiting` were already imported.

## 6. Before / after behavior

| Request | Before | After |
|---|---|---|
| Register POSTs 1–10 from one IP within a 10-minute window | Processed | Processed exactly as before: all NEW-12 validation, OBE-02 hashing, forced Instructor role (OBE-05), NEW-07 redirect |
| 11th and later Register POSTs from that IP in the window | Processed, with no limit | `429` with `Retry-After` and a plain-text message. The action does not run: no database lookups, no hash, no insert. The limit resets when the window ends |
| `GET /User/Register` | Not limited | Not limited (unchanged) |
| Login POST | 10 per minute per IP (NEW-10) | Same limit. The policies are separate, so Register attempts do not use up Login permits. Only the 429 body text changed |
| All other endpoints | Not limited | Not limited (unchanged) |

## 7. Remaining limitations

- **Not compiled, run or tested.** Build, tests and runtime checks are prohibited. The change uses the same APIs as NEW-10, which are already in this file and were reviewed in Phase 11.14.
- **Limiter properties shared with NEW-10:**
  - it is in-memory and per instance, and resets on restart;
  - it is keyed on `RemoteIpAddress`. Behind a reverse proxy, every client shares the proxy's IP unless forwarded headers are configured, and users behind NAT share a budget;
  - a distributed attacker with many IPs is slowed down, not stopped.
- **The limit value is a judgment call.** 10 per 10 minutes is generous for a person, whose failed validations also count. Adjust `PermitLimit` or `Window` if a lab or classroom registers many users from one shared IP.
- **The 429 response is plain text,** not the Register view. This is the same as NEW-10.
- **Enumeration is mitigated, not resolved.** It remains an open design decision.
- **Still open, not addressed (one issue per phase):**
  - Register email enumeration (design decision)
  - OBE-03, OBE-08 and OBE-24 (blocked)

## 8. Checks not performed

None of the following were done in this phase:
- database connection, SQL or migrations
- tests
- `dotnet build`
- application launch or runtime checks

No connection strings, secrets, credentials or User Secrets were inspected. Nothing was staged, committed or pushed, and no Git history was rewritten.

## 9. Git status

The session harness requires background jobs to edit in an isolated worktree. This phase therefore worked in a **detached worktree at HEAD `4445f17`**, with no new branch and no commit:

`.claude/worktrees/phase-11-17`

The draft diff was copied there from the main checkout. The main checkout was not modified: it still holds the draft without the comment fix, and without this report.

```
 M Outcome-Based-Education-OBE-system-main/OBE/Controllers/UserController.cs
 M Outcome-Based-Education-OBE-system-main/OBE/Program.cs
?? PHASE_11_17_NEXT_ISSUE_FIX_REPORT.md
```

- **`git diff --stat`:** 2 files, 20 insertions, 2 deletions. Every hunk is part of NEW-13, so only one issue was addressed.
- **Encoding and line endings:** both files keep their UTF-8 BOM and CRLF line endings.
- **Commits:** nothing is staged or committed. HEAD is still `4445f17`.

Phase 11.17 is complete. Phase 11.18 has not been started.
