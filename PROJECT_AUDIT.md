# PROJECT AUDIT — OBE (Outcome-Based Education) System

Audit date: 2026-11-22 · Scope: `Outcome-Based-Education-OBE-system-main/OBE` (all controllers, models, config, Razor views)
Paths below are relative to `Outcome-Based-Education-OBE-system-main/OBE/`.

## 1. Project Overview

An ASP.NET Core MVC web app for managing OBE data: Programs, Program Goals (PLOs), College Goals, Courses, Course Goals (CLOs), and Users.

- **Stack:** .NET 8 (`net8.0`), ASP.NET Core MVC + Razor views, EF Core 8.0.22 (SQL Server, database-first scaffold), session-based "login", vanilla JS + jQuery `fetch` calls for CRUD.
- **Structure:** 7 controllers, 2 DbContexts (`AppDbContext`, `ObeContext`), 10 models, ~13 views. No test project, no linter config.

## 2. Executive Summary

| Severity | Count |
|---|---|
| Critical | 3 |
| High | 7 |
| Medium | 9 |
| Low | 8 |
| **Total** | **27** |

The main risks are that there is **no authentication or authorization** on any endpoint, passwords are stored and compared in **plaintext**, and the **`sa` database credentials are committed**. There are also two **functional data bugs**: editing a Program Goal clears its descriptions, and College Goals are linked to the wrong table's IDs.

## 3. Critical & High Priority Issues

| ID | Title | Severity |
|---|---|---|
| OBE-01 | No authentication/authorization on any controller | Critical |
| OBE-02 | Passwords stored and compared in plaintext | Critical |
| OBE-03 | Hard-coded `sa` DB credentials committed to source | Critical |
| OBE-04 | Login crashes (NullReferenceException) on wrong credentials | High |
| OBE-05 | Every registered user gets `Role = "Admin"` | High |
| OBE-06 | Stored XSS via `innerHTML` template rendering | High |
| OBE-07 | Editing a Program Goal wipes its descriptions (parameter name typo) | High |
| OBE-08 | College Goal links a **Program** ID into the **ProgramGoal** foreign key | High |
| OBE-09 | `OnConfiguring` overrides the configured connection string | High |
| OBE-10 | Register crashes when password is missing | High |

## 4. All Detected Issues

### OBE-01 — No authentication/authorization on any controller
- **Severity:** Critical · **Category:** Security
- **Location:** `Program.cs:32` (`UseAuthorization()` without any auth scheme); all controllers in `Controllers/` (no `[Authorize]` anywhere)
- **Problem:** Login only writes `CurrentUserName`/`Role` into the session (`UserController.cs:65-66`). No action checks the session, and no authentication middleware or `[Authorize]` attribute exists.
- **Why:** Anyone can call `/Program/DeleteProgram`, `/Course/EditCourse` and the other endpoints directly without logging in. Because deletes cascade, one request can wipe large parts of the database.
- **Fix:** Add cookie authentication (`AddAuthentication().AddCookie()`, `UseAuthentication()`), sign the user in with claims on login, and apply `[Authorize]` globally (with `[AllowAnonymous]` on Login/Register) plus role-based policies.

### OBE-02 — Passwords stored and compared in plaintext
- **Severity:** Critical · **Category:** Security
- **Location:** `Controllers/UserController.cs:37` (`Password = password`), `:64` (`u.Password == password`)
- **Problem:** The raw password is saved to the `users.password` column and compared in a SQL query.
- **Why:** Any database leak or backup exposes every user's password.
- **Fix:** Hash passwords with `PasswordHasher<User>` (ASP.NET Core Identity) or BCrypt/Argon2. Look the user up by email, then verify the hash.

### OBE-03 — Hard-coded `sa` DB credentials committed to source
- **Severity:** Critical · **Category:** Security / Configuration
- **Location:** `appsettings.json:3`; `Models/AppDbContext.cs:38`; `Models/ObeContext.cs:38`
- **Problem:** The connection string uses `User Id=sa;Password=***REDACTED***` (the SQL Server sysadmin account with a weak password), along with `Persist Security Info=True` and `TrustServerCertificate=True`. The build also emits warning CS1030 about this.
- **Why:** The credentials are in git history. The app runs with full server privileges, so any SQL-level compromise affects the whole server.
- **Fix:** Rotate the `sa` password. Create a least-privilege DB login. Move secrets to User Secrets or environment variables. Remove the hard-coded strings from the DbContexts and drop `Persist Security Info`.

### OBE-04 — Login crashes on wrong credentials
- **Severity:** High · **Category:** Runtime error
- **Location:** `Controllers/UserController.cs:64-71`
- **Problem:** `user.NameEn` and `user.Role` are read (lines 65-66) **before** the `if (user == null)` check (line 67). The compiler confirms this with CS8602/CS8604.
- **Why:** Any failed login throws a `NullReferenceException` and returns a 500 instead of the validation message. The null check is unreachable in the failure case.
- **Fix:** Move the null check directly after the query, before using `user`. Also reject users with `IsActive == false`.

### OBE-05 — Every registered user becomes Admin
- **Severity:** High · **Category:** Security / Logic
- **Location:** `Controllers/UserController.cs:44` (`Role = "Admin"`)
- **Problem:** The public Register endpoint hard-codes the Admin role, which overrides the DB default `"Instructor"` (`AppDbContext.cs:292`).
- **Why:** Anyone can self-register as an administrator, so roles become meaningless once authorization is added.
- **Fix:** Default new users to the least-privileged role. Only let existing admins assign elevated roles.

### OBE-06 — Stored XSS via `innerHTML` template rendering
- **Severity:** High · **Category:** Security
- **Location:** `Views/Program/GetProgram.cshtml:608-622`, `Views/Course/GetAllCourse.cshtml:226-243`, `Views/CourseGoal/GetCourseGoals.cshtml:626-644`, `Views/CollegeGoal/GetAllCollage.cshtml:236-253`
- **Problem:** User-supplied fields (`code`, `nameEn`, `titleEn`, `descriptionEn`, …) are put into HTML template literals and assigned with `tbody.innerHTML += row` without escaping. `Json.Serialize` prevents breaking out of the `<script>` tag, but the values are turned back into HTML on the client.
- **Why:** A value such as `<img src=x onerror=...>` saved as a program name runs in every viewer's browser. Combined with OBE-01, anyone can plant it.
- **Fix:** Build rows with `document.createElement` and `textContent`, or HTML-escape every value before putting it in the template.

### OBE-07 — Editing a Program Goal wipes its descriptions
- **Severity:** High · **Category:** Logic bug / Data loss
- **Location:** `Controllers/ProgramGoalController.cs:57` (params `DescrptionAr`, `DescrptionEn`) vs `Views/ProgramGoal/GetProgramGoals.cshtml:628-629` (sends `DescriptionEn`, `DescriptionAr`)
- **Problem:** The parameter names are misspelled, so model binding never fills them. Both stay `null`, and lines 69-70 write `null` over the stored descriptions.
- **Why:** Every edit silently deletes both descriptions.
- **Fix:** Rename the parameters to `DescriptionAr`/`DescriptionEn`, or bind to a DTO. Validate the edit input the same way create does.

### OBE-08 — College Goal stores a Program ID as a ProgramGoal foreign key
- **Severity:** High · **Category:** Logic bug / Database
- **Location:** `Controllers/CollegeGoalController.cs:24,44-46`; `Views/CollegeGoal/GetAllCollage.cshtml:110-118,313`
- **Problem:** The dropdown lists `ViewBag.Programs` (`Program.Id`), but the controller assigns that value to `CollegeGoalProgramGoal.ProgramGoalId`, a foreign key to `program_goals`.
- **Why:** The goal is linked to whichever Program Goal happens to have that numeric ID. If no such ID exists, the insert fails with an FK error. The view then shows the program of an unrelated PLO, and filtering by program gives wrong results.
- **Fix:** Either list Program Goals in the dropdown and post a `programGoalId`, or change the data model if College Goals are meant to link to Programs.

### OBE-09 — `OnConfiguring` overrides the DI-configured connection string
- **Severity:** High · **Category:** Configuration
- **Location:** `Models/AppDbContext.cs:36-38` (no `if (!optionsBuilder.IsConfigured)` guard); `Program.cs:8-9`
- **Problem:** EF Core calls `OnConfiguring` even when options come from DI. The unconditional `UseSqlServer("...hard-coded...")` call runs after the `appsettings.json` connection string is applied.
- **Why:** Changing `ConnectionStrings:MvcTest` (or setting environment variables in production) has no effect; the app always connects to `DESKTOP-BGRK7SD\SQLEXPRESS`. *Needs Investigation:* confirm at runtime that the last `UseSqlServer` call wins. Based on EF Core's options-extension behavior this is the expected result.
- **Fix:** Remove the `OnConfiguring` override, or wrap it in `if (!optionsBuilder.IsConfigured)`.

### OBE-10 — Register crashes when password is missing
- **Severity:** High · **Category:** Runtime error / Validation
- **Location:** `Controllers/UserController.cs:22` vs `:30`
- **Problem:** `password.Length` is read before the `string.IsNullOrEmpty(password)` check. An empty form field binds to `null`.
- **Why:** The request fails with a 500 `NullReferenceException` instead of a validation message.
- **Fix:** Run the null/empty checks first, then the length check. Use a view model with `[Required]`, `[EmailAddress]` and `[MinLength]`.

### OBE-11 — No CSRF protection on state-changing POST endpoints
- **Severity:** Medium · **Category:** Security
- **Location:** All `[HttpPost]` actions; `Views/User/Login.cshtml:320`, `Views/User/Register.cshtml:370` (plain `<form action=...>` with no antiforgery token); all `fetch` POSTs in the views
- **Problem:** No `[ValidateAntiForgeryToken]` attribute, no global `AutoValidateAntiforgeryTokenAttribute`, and the forms are hand-written without the token.
- **Why:** Once authentication exists, another site can make a logged-in user create or delete records.
- **Fix:** Add `AutoValidateAntiforgeryTokenAttribute` globally, render `@Html.AntiForgeryToken()`, and send the token header in `fetch` calls.

### OBE-12 — Over-posting via direct entity binding
- **Severity:** Medium · **Category:** Security / Validation
- **Location:** `Controllers/CourseGoalController.cs:23,34`; `Controllers/CollegeGoalController.cs:24,66`
- **Problem:** The actions bind EF entities (`CourseGoal`, `CollegeGoal`) directly from the form. Clients can set `Id`, `CreatedAt`, `UpdatedAt` and navigation collections. `CreateCourseGoal` adds the entity as-is.
- **Why:** A client can post arbitrary fields. For example, a non-zero `Id` causes an identity-insert error (500), and a client can forge the timestamps.
- **Fix:** Bind to dedicated input DTOs and map only the allowed fields.

### OBE-13 — Database exceptions are not handled (500 errors)
- **Severity:** Medium · **Category:** Error handling / Database
- **Location:** `ProgramController.cs:36,58`, `CourseController.cs:47,67`, `CourseGoalController.cs:30`, `ProgramGoalController.cs:52`, `UserController.cs:47`
- **Problem:** `SaveChanges()` is not wrapped. Known failure paths include a duplicate program `Code` (unique index `AppDbContext.cs:183`), a duplicate email in a registration race (unique index `:268`), and an invalid `programId`/`CourseId` (FK violation).
- **Why:** These return unhandled 500 errors. In Development mode the developer exception page shows SQL details.
- **Fix:** Check uniqueness and existence first, catch `DbUpdateException`, and return a 400/409 with a safe message.

### OBE-14 — Internal exception messages returned to the client
- **Severity:** Medium · **Category:** Security / Error handling
- **Location:** `Controllers/CollegeGoalController.cs:61`
- **Problem:** The response returns `ex.InnerException?.Message` (raw SQL Server error text, including constraint and table names).
- **Why:** This leaks schema details to the client.
- **Fix:** Log the exception server-side and return a generic message.

### OBE-15 — Edit endpoints have no input validation
- **Severity:** Medium · **Category:** Validation
- **Location:** `CourseController.cs:53-68`, `ProgramController.cs:40-60`, `ProgramGoalController.cs:57-74`, `CourseGoalController.cs:34-52`, `CollegeGoalController.cs:66-86`
- **Problem:** The create endpoints check for empty strings, but the edit endpoints write whatever arrives, including `null`/empty `Code` and names. `UpdateCollage` returns `200 OK` even when the ID does not exist (lines 73-85).
- **Why:** Records can be emptied through the API, and clients get a false success response.
- **Fix:** Apply the same validation as create (ideally DataAnnotations on DTOs). Return 404 when the entity is missing.

### OBE-16 — Program/College links cannot be changed on edit
- **Severity:** Medium · **Category:** Logic bug
- **Location:** `Controllers/ProgramGoalController.cs:57` (no `programId` parameter, though the view sends `ProgramId` at `GetProgramGoals.cshtml:624`); `Controllers/CollegeGoalController.cs:66-82` (ignores the posted `programId`)
- **Problem:** The edit modal requires choosing a program, but the server discards it. The ProgramGoal edit modal also never pre-selects the current program (`GetProgramGoals.cshtml:578-587`).
- **Why:** Users think they reassigned the goal, but nothing changed.
- **Fix:** Accept and persist the program (or program goal) ID on edit, and pre-select it in the modal.

### OBE-17 — Deletes may fail on non-cascading foreign keys
- **Severity:** Medium · **Category:** Database · **Status:** Needs Investigation
- **Location:** `AppDbContext.cs:257-259` (ProgramGoalCourseGoal → ProgramGoal, no `OnDelete`), `:298-300` (User → Program), `:172-174` (CourseInstructor → User)
- **Problem:** These relationships use EF's default `ClientSetNull`. The dependent rows are not loaded before `Remove`, so whether the delete succeeds depends on the actual DB constraint (most likely `NO ACTION`).
- **Why:** `DeleteProgram` or `DeleteProgramGoal` on a record with users or mappings probably throws an FK violation (500) that the code does not handle.
- **Fix:** Check the DB schema. Decide the intended behavior (block with a message, cascade, or set null) and implement it explicitly.

### OBE-18 — Logout does not end the session
- **Severity:** Medium · **Category:** Security / Logic
- **Location:** `Views/Shared/_Layout.cshtml:381-386, 449-455`; no Logout action in `UserController.cs`
- **Problem:** "Logout" just navigates to the Login page; the session is never cleared. The JS fallback uses a relative URL (`'User/Login'`), which resolves to `/Program/User/Login` (404) from nested routes.
- **Why:** The session (name and role) stays alive after "logout".
- **Fix:** Add a POST `Logout` action that calls `HttpContext.Session.Clear()` (and `SignOutAsync` once auth exists), and use an absolute URL.

### OBE-19 — Course `Mark` loses fractional values
- **Severity:** Medium · **Category:** Database / Calculation
- **Location:** `Models/AppDbContext.cs:105-106` (`decimal(18, 0)`); `CourseController.cs:21,53`
- **Problem:** The column has scale 0, so a mark such as `87.5` is rounded when stored. A missing or empty `Mark` silently binds to `0` (non-nullable `decimal` parameter), so the course shows as a "fail" (< 50, `GetAllCourse.cshtml:215`).
- **Why:** Stored marks are wrong.
- **Fix:** Use a scaled type such as `decimal(5,2)` (DB migration required) and validate the mark's presence and range.

### OBE-20 — Duplicate, unused DbContext (`ObeContext`)
- **Severity:** Low · **Category:** Dead code
- **Location:** `Models/ObeContext.cs` (a full copy of `AppDbContext`, never registered or used)
- **Why:** It duplicates the hard-coded credentials (OBE-03) and is a maintenance risk if the two copies drift apart.
- **Fix:** Delete it.

### OBE-21 — Views render full HTML documents inside the layout
- **Severity:** Low · **Category:** Code quality / Markup
- **Location:** e.g. `Views/Course/GetAllCourse.cshtml:7-12` (and the other CRUD views), which set `Layout = _Layout` while also emitting `<!DOCTYPE html><html><head>…<body>`
- **Why:** This produces invalid nested `<html>`/`<body>` elements. Behavior depends on how the browser recovers.
- **Fix:** Remove the document wrapper from views and move per-page CSS/JS into `@section`s.

### OBE-22 — Stray `}` rendered in layout output
- **Severity:** Low · **Category:** Bug (markup)
- **Location:** `Views/Shared/_Layout.cshtml:7`
- **Problem:** An extra `}` after the code block is output as literal text before `<!DOCTYPE html>`.
- **Fix:** Remove the line.

### OBE-23 — Possible null `HttpContext` / nullable warnings
- **Severity:** Low · **Category:** Runtime robustness
- **Location:** `_Layout.cshtml:4`, `GetAllCollage.cshtml:179,186,193`, `CourseController.cs:32-33`, `ProgramGoalController.cs:35-36`, `CollegeGoalController.cs:16`
- **Problem:** The compiler reports CS8602 at these locations. Only `UserController.cs:65-66` (OBE-04) is a confirmed crash; the others are low-risk.
- **Fix:** Use `Context.Session` in views and null-safe access.

### OBE-24 — Inconsistent timestamps (local vs UTC)
- **Severity:** Low · **Category:** Logic / Data consistency
- **Location:** `DateTime.Now` in `CollegeGoalController.cs:38,47,80`, `CourseController.cs:65`, `CourseGoalController.cs:49`, `UserController.cs:41-42`; `DateTime.UtcNow` in `CourseController.cs:43-44`, `ProgramController.cs:33,55`, `ProgramGoalController.cs:48-49,71`. The DB default is `getdate()` (local).
- **Why:** Created and updated times are not comparable across tables, or even within one record (Course create uses UTC, Course edit uses local time).
- **Fix:** Use UTC everywhere (`DateTime.UtcNow`, `getutcdate()`).

### OBE-25 — Useless `ModelState` checks
- **Severity:** Low · **Category:** Dead code / Validation
- **Location:** `UserController.cs:59-63`, `CourseController.cs:27-35`, `ProgramGoalController.cs:30-39`
- **Problem:** The actions bind only primitives with no validation attributes, so `ModelState.IsValid` is effectively always true. The Login error text ("you dont have account") is unrelated to the check.
- **Fix:** Replace these with real view-model validation.

### OBE-26 — Unused imports and data
- **Severity:** Low · **Category:** Dead code / Performance
- **Location:** `CourseGoalController.cs:3` (`Microsoft.Identity.Client`), `UserController.cs:2-3` (`EntityFrameworkCore`, `IdentityModel.Tokens`), `CollegeGoalController.cs:17` (`ViewBag.CollegeGoals` is set but never used by the view)
- **Fix:** Remove them.

### OBE-27 — IDE and build artifacts committed to git; no `.gitignore`
- **Severity:** Low · **Category:** Repository hygiene / Security
- **Location:** `.vs/` (including `.vs/OBE/copilot-chat/.../sessions/*`), `OBE/bin/`, `OBE/obj/`, `OBE.csproj.user`; no `.gitignore` at the repo root
- **Why:** Repository bloat and constant spurious diffs (the `obj/` files already show as modified). Committed Copilot chat sessions may contain private context.
- **Fix:** Add the standard Visual Studio `.gitignore` and `git rm --cached` these folders.

**Performance note (Low, not counted separately):** list pages load whole tables without pagination or `AsNoTracking()` (e.g. `CollegeGoalController.cs:16-18`). This is fine at the current scale but will degrade as data grows.

## 5. Failed Checks

| Check | Result |
|---|---|
| `dotnet build` (.NET SDK 8.0.403, run on a scratch copy so tracked `bin/obj` were not touched) | **Succeeded, 14 warnings:** CS8602/CS8604 nullability (see OBE-04, OBE-23) and CS1030 connection-string `#warning` ×2 (OBE-03) |
| Unit/integration tests | **None exist**: no test project in `OBE.sln` |
| Linting / analyzers | No lint or analyzer configuration in the repo; only the compiler warnings above |
| Runtime / DB checks | Not run (requires the author's local SQL Server). OBE-09 and OBE-17 are marked Needs Investigation |

## 6. Recommendations (prioritized)

1. **Lock down access:** add cookie authentication with `[Authorize]` and roles, default new users to a non-admin role, and add antiforgery validation (OBE-01, 05, 11).
2. **Fix credential handling:** hash passwords, rotate the `sa` password, use a least-privilege DB user, move secrets out of git, and remove `OnConfiguring` and `ObeContext` (OBE-02, 03, 09, 20).
3. **Fix the crashes and data bugs:** the Login null check, the Register validation order, the ProgramGoal edit parameter names, and the College Goal FK mapping (OBE-04, 10, 07, 08).
4. **Escape client-side rendering** to remove the stored XSS (OBE-06).
5. **Introduce DTOs with DataAnnotations** for all create/edit actions, handle `DbUpdateException`, and return proper 400/404/409 responses (OBE-12–16).
6. **Fix the data model:** the `Mark` precision, the FK delete behavior, and UTC timestamps (OBE-17, 19, 24).
7. **Clean up:** add a `.gitignore`, fix the layout markup, remove dead code, and add a test project for the controller logic (OBE-21–27).
