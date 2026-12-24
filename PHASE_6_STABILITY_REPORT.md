# PHASE 6 — Remaining Error Handling & Stability Report

Date: 2026-11-29 · Follow-up to `PROJECT_AUDIT.md` and the Phase 1, 1.1, 2, 3, 4 and 5 reports (none of them were modified).
Paths are relative to `Outcome-Based-Education-OBE-system-main/OBE/`.

## 1. Summary

Phase 6 covers the four items that Phase 5 §9.1 left open (items 4 and 6). All four are done.

- No schema change, migration or package.
- No view change.
- No change to authentication, authorization, roles, password hashing or business rules.
- Your `OBE` database was not used.

| # | Item | Result |
|---|---|---|
| 1 | `SetRole` save | The save now goes through the Phase 4 helper. A database failure is logged and returns **409** with the fixed EN/AR message. Before, it was an unhandled **500**, and in Development the response showed the full `DbUpdateConcurrencyException`. Role rules and authorization are unchanged. |
| 2 | `UserPasswordService` re-hash save | A database failure while storing the upgraded hash is logged, and the stored row stays as it was. **A correct login still succeeds**; before, it failed with a 500. The upgrade is tried again at the next login. The opt-in startup migration no longer throws on a save failure. All timestamps are now **UTC**. The hashing algorithm and `Verify` results are unchanged. |
| 3 | `EditProgramGoal` id | A missing, empty, `0`, negative, non-numeric, decimal or out-of-range id now returns **400 `Invalid ID.`** before any query; before, it returned 404. A valid id that does not exist still returns **404 `Program Goal not found`**. |
| 4 | Unexpected exceptions | Every environment now shows only the generic `/Home/Error` page (status **500**), and the exception handler logs the full exception server-side. Before, the developer exception page was shown to anyone using the app in Development, which all 3 launch profiles use. It showed stack traces, SQL text and connection details. It is now available only as an explicit opt-in, in Development only (§3.4). |

**Tests:**
- The new Phase 6 harness passes **137/137 on InMemory** and **139/139 on real SQL Server**.
- Against the unchanged `HEAD`, the same harness fails **32** (InMemory) and **34** (SQL Server) checks, so the tests detect the problems.
- The Phase 1, 1.1, 2, 3 (HTTP), 4 and 5 suites all still pass. Phase 4 and Phase 5 also pass on SQL Server.

**Build:** 0 errors, and the same 6 pre-existing warnings as Phase 5.

## 2. Audit IDs

None of the four items has its own audit ID. They are follow-ups that earlier phases recorded:

| Item | Related audit ID / origin |
|---|---|
| 1 SetRole | **OBE-13** ("Database exceptions are not handled (500 errors)"). `SetRole` is not in OBE-13's location list; it was added in Phase 1 (OBE-05). It was listed as remaining in Phase 4 §10.4 and Phase 5 §9.1.6. |
| 2 UserPasswordService | **OBE-13** (unhandled save) and **OBE-24** ("Inconsistent timestamps (local vs UTC)"). The service was added in Phase 1 (OBE-02). Listed as remaining in Phase 4 §10.4 and Phase 5 §9.1.4. |
| 3 EditProgramGoal id | **OBE-15** ("Edit endpoints have no input validation"). The other edit endpoints got the `id ≤ 0 → 400` rule in Phase 4. Listed as remaining in Phase 5 §9.1.6. |
| 4 Unexpected exceptions | **OBE-13** ("In Development mode the developer exception page shows SQL details") and **OBE-14** ("Internal exception messages returned to the client"). Listed as remaining in Phase 4 §6 and Phase 5 §9.1.6. |

## 3. What was changed and why

### 3.1 SetRole (`Controllers/UserController.cs`)
- `_db.SaveChanges()` is replaced by `InputValidation.TrySaveChanges(_db, _logger, nameof(SetRole))`. On failure the action returns `Conflict(InputValidation.SaveFailedMessage)`.
- This is the same helper, message and status code as every other save since Phase 4. It catches `DbUpdateException`, which includes `DbUpdateConcurrencyException`, and logs it with `LogError(ex, "Database update failed in {Operation}.")`.
- Nothing else changed:
  - the AdminOnly policy
  - the role check (case-insensitive, stored in its canonical form)
  - the "cannot change your own role" rule
  - `404 User not found.`
  - the UTC timestamp from Phase 5
  - `200` on success

### 3.2 UserPasswordService (`Security/UserPasswordService.cs`)
- `ILogger<UserPasswordService>` is injected. DI resolves it, so no registration change was needed.
- New private `TrySave(operation)`:
  - It catches `DbUpdateException` and logs it. The log contains only the operation name and the user id, never a password or hash.
  - It then discards the pending changes on the tracked `User` entities: their values are set back to the original values and their state to `Unchanged`. So the tracked entity matches the database again, and a later `SaveChanges` in the same request cannot write the half-applied change.
- **Login re-hash (`SaveNewHash`)**: this runs only **after** the password was verified, for legacy plaintext rows and for outdated hash formats. If the save fails:
  - `Verify` still returns `true`, as it would without the failure.
  - The failure is logged.
  - The row keeps its current value, and the upgrade is tried again at the next successful login.

  Why login is not refused: the stored hash is a side effect of verification and does not decide it. Before, the same failure was an unhandled 500, so a correct password could not log in while the database refused writes. Wrong passwords, inactive accounts and unknown emails never reach the save, and their behaviour is unchanged (tested).
- **`MigrateAllLegacyPasswords`** (opt-in startup task, `Security:MigrateLegacyPasswordsOnStartup`): if the save fails, it logs the error and returns `0`, and the app keeps starting. Before, the exception stopped the app at startup. Nothing is written, and each account is still upgraded at its next login. The existing startup log line then reports "0 account(s) re-hashed", next to the logged error.
- **UTC**: both `DateTime.Now` became `EntityTimestamps.Now()`, which is `DateTime.UtcNow`, the clock that every other write has used since Phase 5.
- **Unchanged**:
  - `Hash`, `Verify` and its results
  - `IsIdentityHash`
  - the constant-time comparison
  - the PBKDF2 hasher and its settings

### 3.3 EditProgramGoal (`Controllers/ProgramGoalController.cs`)
- `if (id <= 0) return BadRequest("Invalid ID.");` is now the first statement. This is the same text and the same position as in `EditProgram` and `EditCourse` (Phase 4).
- MVC binds a missing, empty, non-numeric, decimal (`1.5`) or out-of-range (`99999999999`) `int` to `0`, so all of these get 400.
- The required-field rule (Phase 2), the length rule (Phase 4), `404 Program Goal not found`, the UTC change-only timestamp (Phase 5) and the 409 on a save failure are unchanged.
- The AdminOnly policy still runs first: an Instructor gets 403 even with `id=0`.

### 3.4 Unexpected exceptions (`Program.cs`)
**Review findings (HEAD):**
- **Production**: `UseExceptionHandler("/Home/Error")` already returned a generic 500 page and logged the exception (`Microsoft.AspNetCore.Diagnostics.ExceptionHandlerMiddleware`, Error level). I confirmed this works for:
  - fetch POSTs (re-executed as POST, antiforgery header still valid)
  - GET pages
  - anonymous POSTs (`/User/Login`)
- **Development**: there was no handler, so ASP.NET Core's built-in **developer exception page** answered. It shows the exception type, message (for example SQL constraint names and connection-string text), stack trace, headers and cookies. Every launch profile in `Properties/launchSettings.json` (http, https, IIS Express) sets `ASPNETCORE_ENVIRONMENT=Development`, so everyone who used a locally run or demo instance saw these details. It was also logged, by the developer-page middleware.
- No controller returns exception text anymore. The Phase 4 fix for OBE-14 still holds; a grep for `ex.Message` / `InnerException` finds nothing.
- The client (`showRequestError` in `_Layout.cshtml`) never shows a 5xx body. It shows "The server could not complete the request (HTTP 500)". So no UI change was needed.

**Change:**
- `UseExceptionHandler("/Home/Error")` now runs in **every** environment.
- The developer exception page is used only if **both** of these are true:
  - the environment is Development
  - `ErrorHandling:ShowDeveloperExceptionPage=true` is set

  The setting is not set anywhere in the repo. To turn it on locally: `dotnet user-secrets set "ErrorHandling:ShowDeveloperExceptionPage" "true"`.
- HSTS is still enabled only outside Development, as before.

**Effects:**
- Status codes are unchanged: unexpected errors are still 500, and all handled 400/401/403/404/409 responses are unchanged (tested).
- The exception is still logged in full.

## 4. Files changed

| File | Change |
|---|---|
| `Controllers/UserController.cs` | `SetRole`: safe save → 409 (+6 lines) |
| `Security/UserPasswordService.cs` | Logger injected; `TrySave` with log + discard; re-hash and migration saves go through it; `DateTime.Now` → `EntityTimestamps.Now()` (UTC) |
| `Controllers/ProgramGoalController.cs` | `EditProgramGoal`: `id <= 0` → 400 `Invalid ID.` (+6 lines) |
| `Program.cs` | Generic exception handler in all environments; developer page only by explicit opt-in in Development |
| `PHASE_6_STABILITY_REPORT.md` (**new**) | This report |

**Not changed:** views, models, `AppDbContext`, migrations, `Security/AppRoles.cs`, the other controllers and `Validation/*`.

- Line endings stay LF and BOMs are unchanged. I checked this against `HEAD`.
- The tracked `obj/Debug/net8.0/OBE.AssemblyInfo.cs` and `.cache` had again been modified outside this phase, with only the commit-hash stamp changed. I restored them with `git checkout`, as in Phases 4 and 5.
- Nothing is committed.

## 5. Before / after behaviour

| Scenario | Before (measured on unchanged `HEAD`) | After |
|---|---|---|
| SetRole, user deleted meanwhile (real SQL Server) | **500** + developer page: `Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException: The database operation was expected to affect 1 row(s)…` with a stack trace | **409** with the safe EN/AR message; full exception in the log |
| SetRole, other DB failure (simulated) | 500 + exception text incl. `Password=hunter2` | 409 safe message, role unchanged, logged |
| SetRole invalid role / own account / unknown user / Instructor / anonymous / no token | 400 / 400 / 404 / 403 / 401 / 400 | identical |
| Legacy-password login, re-hash save fails | **500** (`DbUpdateException` page), user not signed in | 302 signed in, row unchanged, logged; next login upgrades it |
| Outdated-hash (Identity V2) login, upgrade save fails | 500 | 302, row unchanged, logged |
| Re-hash timestamp | `updated_at` = **local time** (UTC+3 here) | UTC |
| Startup legacy migration, save fails | `DbUpdateException` thrown, so the app does not start | logged, returns 0, nothing written, app starts |
| EditProgramGoal id missing / `''` / `0` / `-1` / `abc` / `1.5` / `99999999999` | 404 `Program Goal not found` (or 400 `Invalid input` if the body was also invalid) | **400 `Invalid ID.`** |
| EditProgramGoal unknown valid id | 404 | 404 (unchanged) |
| Unexpected exception, Development (default) | 500 + **developer page** (type, message, SQL/connection text, stack) | 500 + generic Error page; full exception logged |
| Unexpected exception, Production | 500 + generic Error page, logged | identical |
| Development with `ErrorHandling:ShowDeveloperExceptionPage=true` | — | developer page (explicit local opt-in) |

## 6. Tests and results

**Setup:**
- The harnesses are throwaway `WebApplicationFactory` console projects in the session scratchpad. They are **not** added to the repo.
- They run the real pipeline:
  - cookie auth and policies
  - antiforgery: the token is taken from a rendered page and sent as the `RequestVerificationToken` header (or as a form field for Login)
  - controllers and Razor views
- Production hosts use an `https://localhost` base address, because their auth cookie is `Secure`.

**Scratchpad** (`C:\Users\User\AppData\Local\Temp\claude\230128e7e2293ec3\b2aefed1-223c-4948-b591-6d86c5b28cba\scratchpad\`):
- `build\` is a copy of the changed repo sources, checked byte-identical with `diff -r`. Building there leaves the repo's tracked `bin/obj` untouched.
- `base\` is `git archive HEAD`, the unchanged code.
- `p6\Tests.cs` is the Phase 6 harness. `p6base\` compiles the same file against `base\`.
- `prev\p1 … p4` and `p5\` are copies of the earlier harnesses, pointed at the new build. The originals are unchanged.
- Logs: `p6-inmem.log`, `p6-sql.log`, `p6base-*.log`, `prev\*.log`, `p5-*.log`.

| Suite | Database | Result |
|---|---|---|
| **Phase 6** (`p6`) | **EF Core InMemory** | **137/137 passed** |
| **Phase 6** (`p6`, `-- sql`) | **Real SQL Server** 17.0.1000.7, local default instance, Windows auth. Throwaway DB `OBE_P6Test_<guid>` created with `EnsureCreated` from `AppDbContext` and **dropped afterwards** | **139/139 passed** |
| Phase 6 **baseline** (unchanged `HEAD`) | InMemory / SQL Server | **32 / 34 failed**, so the tests detect the problems (§5) |
| Phase 1 (re-run) | InMemory | 73/73 |
| Phase 1.1 (re-run) | InMemory | 107/107 |
| Phase 2 (re-run) | InMemory | 50/50 |
| Phase 3 HTTP (re-run) | InMemory | 111/111 |
| Phase 4 (re-run) | InMemory | 306/306 |
| Phase 4 (re-run) | **Real SQL Server**, throwaway `OBE_P4Test_<guid>`, dropped | 312/312 |
| Phase 5 (re-run) | InMemory | 167/167 |
| Phase 5 (re-run) | **Real SQL Server**, throwaway `OBE_P5Test_<guid>`, dropped | 176/176 |

The SQL Server suite has 2 more checks than InMemory because of the real re-hash concurrency case (§6.2).

The baseline fails the 4 "logged by the exception handler" checks in Development because on `HEAD` the developer-page middleware logged the exception, not the exception handler. Those exceptions **were** logged before too; what failed in the baseline is the leak in the response.

### 6.1 SetRole checks
- Valid change → 200. A case-insensitive role is stored in its canonical form (`admin` → `Admin`) with a UTC `UpdatedAt`.
- **DB failure** → 409 with exactly the safe message, and none of 16 leak markers in the body (`Exception:`, `DbUpdate`, `   at `, `Password=`, `CK__`, `dbo.`, `SECRET`, …). A `LogError` from `UserController` carries the `DbUpdateException`.
  - InMemory: an interceptor throws a `DbUpdateException` whose inner message contains SQL and connection-string text. The role and `UpdatedAt` are unchanged.
  - SQL Server: just before the save, a second connection deletes the target row. That is a real `DbUpdateConcurrencyException`. No row is re-created.
- **Unchanged rules**: Instructor → 403, anonymous → 401, Admin without token → 400, invalid role → 400 `Invalid role.`, own account → 400, unknown user → 404 `User not found.` For each of these, an armed failure hook proves the save was never reached, and the user row is unchanged.

### 6.2 UserPasswordService checks
- Legacy plaintext login with a failing save:
  - 302, and the session works (GET `/Program/GetProgram` → 200)
  - the stored row is byte-identical (still legacy, same `UpdatedAt`)
  - a `LogError` from `UserPasswordService` carries the `DbUpdateException`
  - **the password does not appear in any captured log entry** (all categories and levels)
- Next login → 302. The row is now an Identity hash, with `UpdatedAt` = UTC now and `CreatedAt` unchanged. The correct password still works and a wrong one is rejected.
- Identity **V2** hash (`SuccessRehashNeeded` path): the same failure and retry checks; the hash is upgraded with a UTC timestamp.
- **No save attempted, and the row is unchanged**, for each of:
  - current hash with the correct password (302)
  - current hash with a wrong password
  - legacy row with a wrong password
  - inactive legacy account with the correct password (rejected, as before)
  - unknown email
- **Real SQL Server**: the account row is deleted by another connection between lookup and re-hash, which raises a real `DbUpdateConcurrencyException`. The result is no 500, no leak, and the failure is logged. For information: the login itself returned 302, because verification had already succeeded (§8.2).
- `MigrateAllLegacyPasswords`:
  - Failing save: no exception, returns 0, all rows unchanged, logged.
  - Retry: every remaining legacy row is hashed with a UTC `UpdatedAt` (4 accounts on SQL Server, 6 on InMemory), and a migrated account logs in.

### 6.3 EditProgramGoal checks
- For each id (missing, `''`, `0`, `-1`, `abc`, `1.5`, `99999999999`), with a valid body and with an invalid body: 400 `Invalid ID.`, and the snapshot of all PLOs is unchanged.
- Unknown valid id → 404 `Program Goal not found`.
- Existing id with a blank code → 400 `Invalid input`. Existing id with a 51-character code → 400 `One or more fields are too long.`
- Valid edit → 200: saved, UTC `UpdatedAt`, the JSON response is unchanged.
- DB failure → 409 with the safe message, logged.
- Instructor → 403 and anonymous → 401, with a real id and with `id=0`. Admin without a token → 400. Nothing changed.

### 6.4 Unexpected-exception checks
The same checks run in 4 hosts:
- Development (default)
- Production
- Production with the opt-in flag set (it must be ignored)
- Development with the opt-in flag set

Three triggers:
1. fetch POST `/Program/CreateProgram`: an `InvalidOperationException` thrown inside `SaveChanges`. This is not a `DbUpdateException`, so it is not handled by the controller.
2. GET `/ProgramGoal/GetProgramGoals`: an exception while EF materializes the data.
3. Anonymous POST `/User/Login`: an exception during the user lookup.

In the first 3 hosts, each trigger gives:
- **500**
- the generic page (`An error occurred while processing your request.`)
- no leak markers
- the full exception logged by `ExceptionHandlerMiddleware`
- nothing saved

With the explicit opt-in, the developer page shows the details, which proves the switch works.

Handled responses are unchanged in all 4 hosts:
- 404 body
- 409 on a `DbUpdateException`
- anonymous POST → 401
- anonymous GET → 302 to Login
- `/Home/Error` itself renders 200

**Not run:** the Phase 3 headless-Edge browser checks. No view or script changed, and the 5xx alert text comes from the unchanged `showRequestError`. There was no manual click-through in a real browser.

## 7. Build

`dotnet build` (SDK 8.0.403) on the scratch copy: **Build succeeded, 0 errors, 6 warnings**. These are the same 4 pre-existing **CS8602** locations as Phase 5 (OBE-23): `CollegeGoalController.cs:40` and `GetAllCollage.cshtml:179, 186, 193`. **No new warnings.**

Git prints "LF will be replaced by CRLF" for the edited files. That comes from the local `core.autocrlf` setting; the files are LF, as in `HEAD`.

## 8. Remaining issues

1. **Developer exception page is now opt-in.** While debugging locally, developers see the generic page plus the full exception in the console or log. To get the old page back, set `ErrorHandling:ShowDeveloperExceptionPage=true` (it has an effect in Development only). The template text in `Views/Shared/Error.cshtml` ("Development Mode… Swapping to Development environment…") is unchanged, since it is UI. It reveals nothing, but you may want to remove it later.
2. **Login when the re-hash cannot be saved.** I chose to let a verified login succeed and retry the upgrade later. The stored value stays legacy plaintext until a save succeeds, which is the same state as before the login. If you prefer to refuse the login while the database cannot be written, it is a one-line change in `SaveNewHash`; tell me.
   - Edge case (SQL test): if the account is deleted by someone else **during** the login, the login completes and the user gets a cookie for an account that no longer exists. The same race existed before for a deletion just after the lookup. The app has no user-delete endpoint.
3. **Only `DbUpdateException` is handled in the services and controllers.** Other database errors, such as a connection failure that is not wrapped, still reach the global handler: a generic 500, logged. This is intended.
4. **Exceptions after the response has started** (for example, inside a Razor view that is already streaming) cannot be turned into the Error page. The connection is aborted and the exception is logged. This is standard ASP.NET Core behaviour; no case was found in this app.
5. Still open from earlier phases, not in scope:
   - OBE-19 Mark precision migration and Mark range (Phase 4 §10.1–10.2)
   - delete policy for programs with users or mapped PLOs (Phase 5 §9.1.1)
   - DB defaults `getdate()` and old local-time rows (Phase 5 §9.1.3)
   - date display without `Z` (Phase 5 §9.1.5)
   - OBE-21/22/23/26/27 clean-ups
6. **Compatibility:** `EditProgramGoal` with an invalid id now returns 400 instead of 404; the view always sends a real id. `SetRole` can now return 409.

**Databases:** your `OBE` database was **not used and not modified** in this phase. All SQL Server runs used throwaway databases created from the EF model. Afterwards, `sys.databases` lists only `OBE` among names starting with `OBE`.

## 9. Manual verification steps

1. **Generic error page in Development:** run the app with the normal `https` profile. To force an unexpected error, temporarily stop SQL Server after logging in, then open *Program Goals*. Expect the generic "An error occurred while processing your request." page with a Request ID, and no stack trace. The console log shows the full exception (`ExceptionHandlerMiddleware`). Start SQL Server again.
2. **Opt-in developer page:** run `dotnet user-secrets set "ErrorHandling:ShowDeveloperExceptionPage" "true"` in `OBE/`, repeat step 1, and the developer page appears. Remove the setting with `dotnet user-secrets remove "ErrorHandling:ShowDeveloperExceptionPage"`.
3. **EditProgramGoal id:** as Admin, in the browser dev tools on *Program Goals*:
   ```js
   fetch('/ProgramGoal/EditProgramGoal',{method:'POST',headers:{RequestVerificationToken:getAntiForgeryToken()},
     body:new URLSearchParams({id:'0',code:'X',TitleEn:'t',TitleAr:'ع',DescriptionEn:'d',DescriptionAr:'د'})}).then(async r=>[r.status, await r.text()])
   ```
   Expect `[400, "Invalid ID."]`. With `id:'999999'`, expect `[404, "Program Goal not found"]`.
4. **SetRole:** as Admin, the same pattern with `/User/SetRole` and `{userId:'<another user id>', role:'Instructor'}` → 200. With your own id → `400 "You cannot change your own role."`. As an Instructor → 403.
5. **Re-hash timestamp:** for a user whose `users.password` still holds plaintext (if any), log in once. `SELECT updated_at FROM users WHERE email='…'` now shows UTC (local time minus 3 h here), and `password` is a hash.
6. **Decide on items 8.1 and 8.2** (keep the developer page opt-in? keep login-on-re-hash-failure?).
