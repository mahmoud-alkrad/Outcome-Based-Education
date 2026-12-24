# PHASE 11.5 — Next Remaining Issue (NEW-01)

Date: 2026-11-29 · Branch: `feature/database-setup` (HEAD `3a45ba4`)

The working tree at the start of this phase held only the uncommitted Phase 11.3 and 11.4 work:
- the `Program.cs` −1 line change
- the two Phase 11.3 / 11.4 reports

Paths are relative to `Outcome-Based-Education-OBE-system-main/OBE/` unless they start at the repo root.

## 1. Selected issue

| Field | Value |
|---|---|
| **ID** | **NEW-01** (found during source inspection; not in `PROJECT_AUDIT.md`) |
| **Title** | Role changes and account deactivation never reach a signed-in user (claims are never re-checked) |
| **Severity** | **Medium**: security / authorization |
| **Location** | `Program.cs`, `AddCookie(...)` options: `SlidingExpiration = true` and no `OnValidatePrincipal`. `Controllers/UserController.cs`: `Login` (the claims are built once), `SetRole` (writes `users.role` only) |

## 2. Why this issue was selected

- Phases 11.3 and 11.4 showed that every audit issue is either fixed, or blocked by a history rewrite (OBE-03), database inspection (OBE-08) or a migration (OBE-24). This phase allows a new, evidence-based defect.
- Re-inspecting the source found candidates. NEW-01 is the highest-priority one because it is a **security / authorization** defect: an Admin who is demoted, or a user who is deactivated, keeps their access.
- The other candidate was lower-impact: Register has no length check on `email`, `name_ar` and `name_en` (255 chars). An over-long value is already caught by `TrySaveChanges`, so there is no 500, only a misleading generic message. It was **not** changed (one issue per phase).
- The fix is **code-only**: one cookie-authentication event. It needs no schema change, migration, SQL or new dependency.

## 3. Evidence that it was unresolved

- `UserController.Login` puts `ClaimTypes.Role` (from `users.role`) into the cookie once, after checking `IsActive == false`. Nothing reads `users` again for that cookie.
- `UserController.SetRole` updates `users.role` in the database and returns `200`, with a comment saying "only administrators can change a user's role". The target user's existing cookie keeps the old role claim.
- `Program.cs` sets `ExpireTimeSpan = 30 min` with `SlidingExpiration = true`. The cookie is reissued while the user keeps making requests, so the stale claim can live **indefinitely**, not only for 30 minutes.
- A grep for `OnValidatePrincipal`, `SecurityStamp` and `RejectPrincipal` in `*.cs` and `*.cshtml` (excluding `bin/` and `obj/`) found **no matches** before the fix.
- Earlier reports do not cover it:
  - Phase 1.1 §41 lists only *cookie replay after logout* as a limitation, and calls server-side revocation out of scope.
  - Phase 1.1 §11 fixed inactive users **at login** only.
  - No phase addresses role or active-state changes for existing sessions.

**Concrete scenario (before the fix):**
1. Admin A promotes user B to Admin, then demotes B with `SetRole(B, "Instructor")`.
2. B's existing cookie still says `Role = Admin`.
3. B can still create, edit and delete Programs, Courses, PLOs and College Goals, and call `SetRole` on other users.
4. This continues for as long as B keeps the session active.

The same applies to setting `users.is_active = 0`, and to deleting the users row.

## 4. Root cause

Authentication is a stateless cookie created by `SignInAsync`. Phase 1 (OBE-01) read the role and active state only in `Login`. No cookie validation hook re-checks them against the `users` table. Because of `SlidingExpiration`, the stale principal is renewed instead of expiring.

## 5. Files

**Inspected:**
- Repo root:
  - `PROJECT_AUDIT.md`
  - `PHASE_1_SECURITY_REPORT.md` (role design; Instructor may manage CLOs by design)
  - `PHASE_1_1_SECURITY_REPORT.md` (inactive-user fix and stateless-cookie note)
  - `PHASE_11_2/11_3/11_4` reports
- Read in full:
  - `Program.cs`
  - `Controllers/UserController.cs`, `CourseController.cs`, `CourseGoalController.cs`, `ProgramController.cs`, `ProgramGoalController.cs`, `CollegeGoalController.cs`
  - `Validation/InputValidation.cs`
  - `Security/AppRoles.cs`, `Security/UserPasswordService.cs`
  - `Models/Inputs/*.cs`
  - `Models/AppDbContext.cs`, lines 236–305 (`users` mapping)
- Grep only:
  - `Models/AppDbContext.cs` (`HasMaxLength` and column types)
  - `Views/**` (rendering and role checks)
  - `OBE.csproj` (package references, `ImplicitUsings`)
- Git, read-only: `git log`, `git status`, `git diff`.

**Changed:**

| File | Change |
|---|---|
| `Program.cs` | +2 `using` lines; new `options.Events.OnValidatePrincipal` handler, 21 lines including the comment (§6) |
| `PHASE_11_5_NEXT_ISSUE_FIX_REPORT.md` (new, repo root) | This report |

`Program.cs` also still carries the uncommitted Phase 11.3 change: the `AddHttpContextAccessor()` line was removed. That change is not part of this phase.

## 6. Exact fix

```diff
-using Microsoft.AspNetCore.Authentication.Cookies;
+using System.Security.Claims;
+using Microsoft.AspNetCore.Authentication;
+using Microsoft.AspNetCore.Authentication.Cookies;
 ...
         options.Events.OnRedirectToAccessDenied = context => { ... };
+        // NEW-01: the role and active state were read only at login and then kept in the (sliding) cookie, ...
+        options.Events.OnValidatePrincipal = async context =>
+        {
+            var idValue = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
+            var cookieRole = context.Principal?.FindFirstValue(ClaimTypes.Role);
+            var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
+            var account = int.TryParse(idValue, out var userId)
+                ? await db.Users.AsNoTracking()
+                    .Where(u => u.Id == userId)
+                    .Select(u => new { u.IsActive, u.Role })
+                    .FirstOrDefaultAsync()
+                : null;
+            if (account == null || account.IsActive == false || AppRoles.Normalize(account.Role) != cookieRole)
+            {
+                context.RejectPrincipal();
+                await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
+            }
+        };
     });
```

**Design notes:**
- It uses the standard ASP.NET Core cookie hook (`CookieAuthenticationEvents.OnValidatePrincipal` with `RejectPrincipal` and `SignOutAsync`). There is no new dependency, service or schema change.
- It follows the existing rules exactly:
  - `IsActive == false` is rejected; `NULL` is still allowed, matching `Login`.
  - The role is compared with `AppRoles.Normalize(...)`, the same normalization `Login` uses to write the claim.
- On a role change the cookie is **ended**, not silently rewritten. The user logs in again and gets the current role from `Login`. This keeps a single code path that issues claims.
- The query is `AsNoTracking`, reads two columns and uses the scoped request `AppDbContext`. The rest of the request is not affected.
- Rejected requests then follow the existing events:
  - GET requests are redirected to `/User/Login`.
  - Non-GET requests (`fetch`) get `401`.
  - `[AllowAnonymous]` endpoints (Login, Register, Logout) keep working.
- The UTF-8 BOM and LF line endings of `Program.cs` were kept.

## 7. Before / after behavior

| Situation | Before | After |
|---|---|---|
| Active user, role unchanged | Authenticated | Authenticated (one extra two-column query per request) |
| Admin demoted with `SetRole` while signed in | Keeps Admin rights for as long as the session stays active | Next request: cookie ended; must log in again and gets Instructor |
| Instructor promoted to Admin while signed in | Keeps Instructor rights until logging out and in again | Next request: cookie ended; logging in again gives Admin |
| `users.is_active` set to 0 while signed in | Full access continues | Next request: cookie ended. Login is refused, as before |
| Users row deleted | Cookie still works | Next request: cookie ended |
| `is_active = NULL` | Allowed | Allowed (unchanged, same as Login) |
| Cookie missing or with an invalid `NameIdentifier` | — | Rejected |

## 8. Remaining limitations

- **Not compiled, run or tested**, because build, tests and runtime checks are prohibited. It was verified only by reading the code and reviewing the diff. The APIs used already appear elsewhere in the project, or are standard in .NET 8:
  - `FindFirstValue` with `using System.Security.Claims`, as in `UserController`
  - `SignOutAsync` with `using Microsoft.AspNetCore.Authentication`
  - `GetRequiredService` and `FirstOrDefaultAsync` via implicit usings and `Microsoft.EntityFrameworkCore`
- **Database dependency:** every authenticated request now runs one small `users` query. If the database is unreachable, authenticated requests fail through the existing `/Home/Error` handler. Almost every page already queries the database, so the practical effect is small. A time-based throttle was not added, to keep the change minimal.
- **Still open, not part of NEW-01:** replaying a cookie captured before logout (Phase 1.1 §41). It is only ended now if the account's role or active state has changed since. Full revocation would need a security stamp or server-side session store, and a schema change.
- **Other issues still open:**
  - OBE-03 (history rewrite)
  - OBE-08 (legacy data review)
  - OBE-24 (`getdate()` defaults, migration)
  - The Register field-length message noted in §2

## 9. Prohibited operations: confirmation

None of these were performed:

- database connection or SQL
- migrations
- tests
- `dotnet build`
- application launch or runtime check
- inspection of connection strings, secrets, credentials, User Secrets or credential-related environment variables
- staging, committing or pushing
- history rewrite or force-push

Only read-only Git commands were used.

## 10. Finalization

- `git diff`, `Program.cs` only:
  - hunk 1: `using` lines (NEW-01)
  - hunk 2: `OnValidatePrincipal` (NEW-01)
  - hunk 3: the Phase 11.3 `AddHttpContextAccessor()` removal, not changed in this phase
- `git status`:
  - `M Outcome-Based-Education-OBE-system-main/OBE/Program.cs`
  - `?? PHASE_11_3_NEXT_CODE_ONLY_ISSUE_FIX_REPORT.md` (Phase 11.3)
  - `?? PHASE_11_4_NEXT_ISSUE_FIX_REPORT.md` (Phase 11.4)
  - `?? PHASE_11_5_NEXT_ISSUE_FIX_REPORT.md` (new, this phase)
- Only one issue (NEW-01) was addressed in this phase.
