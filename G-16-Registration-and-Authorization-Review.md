# G-16 — Instructor Registration & Authorization Review (READ-ONLY)

Date: 2026-11-30 · Branch: `feature/database-setup` @ `de529b9` · Database: `OBE` (local)

**Mode:** source review plus one read-only database query that returned no personal data.
- Nothing was registered, submitted, inserted, updated or deleted.
- No file and no Git state was changed.

**Labels:**
- **[Confirmed]**: verified in source or by query.
- **[Unknown]**: not verifiable in this phase.

## 1. Executive summary

- **[Confirmed] Registration always creates an active Instructor.** There is **no role selection**, and no public way to obtain Admin (`UserController.Register`, OBE-05).
- **[Confirmed] Program selection is a free-text number field ("Program ID").** The server checks the value against `programs`. For the test program, the user must type **`1`**.
- **[Confirmed] Passwords are hashed with ASP.NET Core Identity `PasswordHasher<User>` (PBKDF2)** before they are saved. The plaintext is never stored, logged or echoed back.
- **[Confirmed] A successful registration does not sign the user in.** It redirects to `/User/Login` with a one-time success notice (NEW-07).
- **[Confirmed] Authorization is enforced on the server, independently of the UI.** There are three layers:
  1. a global authenticated-user filter
  2. a class-level `AdminOrInstructor` policy on all 5 data controllers
  3. action-level `AdminOnly` on every Program, PLO, College Goal and Course write, and on `SetRole`

  The `canManage` button hiding is UI-only and matches the server rules.
- **[Confirmed] An Instructor cannot reach Admin functionality by URL.** All Admin-only actions are POST endpoints with `AdminOnly`, and a denial returns **403** (`OnRedirectToAccessDenied`).
- **[Confirmed] An Instructor account already exists.** One `users` row: **id 1, role `Instructor`, `is_active` 1, `program_id` 1, created 2026-11-30 20:19:57 UTC** (after G-15's inserts at 20:12:55 UTC). Its password column holds an Identity-format hash; only the format prefix was checked and the value was never printed.
  - This matches the UI registration path exactly.
  - It was **not** created by any phase in this workflow. **[Unknown]** who created it and when they logged in. It is most likely the browser session you mentioned.
- **Main risk (design, not a bug):** self-registration is open to anyone, and every Instructor may **create, edit and delete any CLO in any program**. There is no ownership or course-assignment check (§6, R1).

## 2. Registration workflow

| Step | Source | Behavior **[Confirmed]** |
|---|---|---|
| Route | `GET /User/Register`; `POST /User/Register` (default route `{controller=User}/{action=Login}`) | `Controllers/UserController.cs` `Register()` (line 32) and `Register(string email, string password, int programId, string name_ar, string name_en)` (line 41) |
| Access | `[AllowAnonymous]` on both | Open to anyone. The POST is also `[EnableRateLimiting("register")]`: 10 per 10 minutes per IP, then 429 (NEW-13) |
| Form | `Views/User/Register.cshtml:380`, `<form action="/User/Register" method="POST">` with `@Html.AntiForgeryToken()` | A plain HTML POST. The antiforgery token is checked globally (`AutoValidateAntiforgeryTokenAttribute`) |
| Fields | `Register.cshtml:387–452` | `email` (`type=email`, required, maxlength 255); `password` (`type=password`, required, **minlength 8**); `programId` (`type=number`, required); `name_ar` (text, required, maxlength 255, RTL); `name_en` (text, required, maxlength 255) |
| Client validation | `Register.cshtml` script (`validateInput`, `isValidEmail`, `preventDefault` on invalid) | Usability only. Everything is re-checked on the server |
| Server validation (all errors are collected and shown together, NEW-12) | `UserController.cs:43–106` | 1. Required: email, password, name_ar, name_en. 2. Password ≥ 8 characters. 3. Maximum length from the EF model (255). 4. Email format `^[^\s@]+@[^\s@]+\.[^\s@]+\z`. 5. Duplicate email gives "Email is already registered." 6. `programId > 0` and present in `programs`, otherwise "Invalid Program ID." |
| On error | `return View()` | The form is re-rendered with every message. Email, program ID and names are kept (NEW-08); the **password is never echoed back** |
| User creation | `UserController.cs:112–127` | `new User { Email, ProgramId, NameAr, NameEn, CreatedAt = UpdatedAt = UTC now, IsActive = true, Role = "Instructor" }`, then `Password = _passwords.Hash(user, password)` |
| Database write | `_db.Users.Add(user)`, then `InputValidation.TrySaveChanges` | **One** `INSERT` into `users`. A database failure (for example a concurrent duplicate email hitting the unique index) is logged and shown as a safe message, not a 500 |
| After success | `UserController.cs:136–137` | `TempData["Registered"] = true` and a redirect to `/User/Login`. `Login.cshtml:340` shows a one-time notice. **The user is not signed in automatically** |
| Login | `POST /User/Login` (`UserController.cs:168`) | Looks the user up by email. Rejects a missing user, `is_active = 0` or a wrong password with the generic message "Email and password is not true". On success it signs in a cookie with claims `NameIdentifier`, `Name` (NameEn), `Email` and `Role`, then redirects to a local `ReturnUrl` or `/Program/GetProgram`. Limited to 10 attempts per minute per IP (NEW-10) |
| Prerequisite | — | At least one row in `programs`. **Satisfied:** Program 1, `TEST-OBE-P1` (G-15) |

**Can the workflow safely create a test Instructor through the UI?** **Yes [Confirmed]:**
- The write is a single, validated, hashed `users` insert, with role Instructor and Program 1.
- It is the same path that already produced user id 1.

## 3. Role selection and Program selection

- **Roles [Confirmed]:**
  - `Security/AppRoles.cs` defines `Admin` and `Instructor`. `Normalize()` maps any other or empty value to `Instructor`.
  - The Register form has **no role field**. The server hard-codes `Role = AppRoles.Instructor`.
  - `Admin` can be granted only through `POST /User/SetRole`. That endpoint is `AdminOnly`, has no UI, and blocks self-change.
  - The database contains no Admin, so **no Admin can be created through the UI**.
- **Program [Confirmed]:**
  - `programId` is a **number input with placeholder "Enter program identifier"**. There is **no dropdown**, and program names or codes are **not listed** on the page.
  - To use `TEST-OBE-P1`, the user types **`1`**. The server accepts it because `programs.id = 1` exists.
  - The server does **not** check `programs.isActive`. Program 1 is active (`isActive = 1`), so this does not matter now.

## 4. Authentication and authorization findings

| Layer | Source | Effect **[Confirmed]** |
|---|---|---|
| Cookie auth | `Program.cs:48–97` | Cookie `OBE.Auth`: HttpOnly, SameSite=Lax, Secure "SameAsRequest" in Development and "Always" otherwise; 30-minute sliding expiry; login path `/User/Login` |
| Unauthenticated GET | `OnRedirectToLogin` | 302 to `/User/Login?ReturnUrl=…` (verified at runtime in G-04 and G-11) |
| Unauthenticated POST | `OnRedirectToLogin` | **401**, not a redirect, so `fetch()` scripts cannot mistake it for success |
| Wrong role (any method) | `OnRedirectToAccessDenied` | **403** |
| Per-request revalidation | `OnValidatePrincipal` (NEW-01) | Each request re-reads the `users` row. If the user was deleted, deactivated or had a role change, the cookie is rejected and signed out |
| Global filter | `Program.cs:29–31` | `AuthorizeFilter(RequireAuthenticatedUser)` on every MVC endpoint, unless it is marked `[AllowAnonymous]` |
| Anonymous endpoints | `UserController` (Register GET/POST, Login GET/POST, Logout), `HomeController.Error` | Only these |
| Policies | `Program.cs:100–104` | `AdminOnly` = role Admin; `AdminOrInstructor` = role Admin or Instructor |
| CSRF | `Program.cs:34`, `AddAntiforgery(HeaderName = "RequestVerificationToken")` | Validated on every unsafe method |
| Pipeline order | `Program.cs:186–193` | `UseHttpsRedirection`, then `UseRouting`, `UseRateLimiter`, `UseAuthentication`, `UseAuthorization`. `http://localhost:5199` is redirected (307) to `https://localhost:7051` |

### Access matrix (from attributes)

| Area | Endpoint(s) | Anonymous | Instructor | Admin |
|---|---|---|---|---|
| Programs: list | `GET /Program/GetProgram` | → Login | ✅ | ✅ |
| Programs: create, edit, delete | `POST /Program/CreateProgram`, `EditProgram`, `DeleteProgram` (`AdminOnly`) | 401 | **403** | ✅ |
| PLOs: list | `GET /ProgramGoal/GetProgramGoals` | → Login | ✅ | ✅ |
| PLOs: create, edit, delete | `POST /ProgramGoal/CreateProgramGoal`, `EditProgramGoal`, `DeleteProgramGoal` (`AdminOnly`) | 401 | **403** | ✅ |
| College Goals: list | `GET /CollegeGoal/GetAllCollage` | → Login | ✅ | ✅ |
| College Goals: create, update, delete | `POST /CollegeGoal/CreateCollage`, `UpdateCollage`, `DeleteCollage` (`AdminOnly`) | 401 | **403** | ✅ |
| Courses: list | `GET /Course/GetAllCourse` | → Login | ✅ | ✅ |
| Courses: create, edit, delete | `POST /Course/CreateCourse`, `EditCourse`, `DeleteCourse` (`AdminOnly`) | 401 | **403** | ✅ |
| **CLOs: list** | `GET /CourseGoal/GetCourseGoals` | → Login | ✅ | ✅ |
| **CLOs: create, update, delete** | `POST /CourseGoal/CreateCourseGoal`, `UpdateCourseGoal`, `DeleteCourseGoal` (class `AdminOrInstructor` only) | 401 | ✅ **(allowed)** | ✅ |
| Roles | `POST /User/SetRole` (`AdminOnly`) | 401 | **403** | ✅ (not on self) |
| Home | `GET /Home/Index`, `/Home/Privacy` (global filter only) | → Login | ✅ | ✅ |
| Error | `GET /Home/Error` (`[AllowAnonymous]`) | ✅ | ✅ | ✅ |

## 5. Sidebar visibility vs backend authorization

- **Sidebar [Confirmed]** (`Views/Shared/_Layout.cshtml:415–458`):
  - It shows **the same 5 links to every user**: Programs, College & Dept Goals, Courses, CLOs, PLOs.
  - It has **no role-based filtering**.
  - It shows the user's name and role from the claims (`userName`, `RoleUser`) and a POST Logout form.
  - On anonymous pages that use the layout (`/Home/Error`), the links are shown too. They redirect to Login, so nothing is exposed.
- **This is consistent with the backend.** All 5 linked pages are GET list actions that allow Admin **and** Instructor. There is **no Admin-only page** to hide.
- **Action buttons are UI-only:**
  - The Programs, PLOs, College Goals and Courses views compute `canManage = AuthorizeAsync(User, AdminOnly)` and hide Add, Edit and Delete for non-Admins. The comment says "UI only, the server enforces AdminOnly".
  - The **CLO view has no `canManage`**: Add, Edit and Delete are shown to Instructors. This matches the backend, which allows Instructors to change CLOs.
- **Conclusion:** navigation and buttons are **only** a UI convenience. **Every protected operation is independently enforced on the server**, and a direct URL or crafted POST by an Instructor to an Admin-only action gets 403.
  - This was verified from the attributes and handlers in source.
  - It was **not** exercised at runtime as an Instructor, per this phase's rules.

## 6. Potential risks and issues

| # | Severity | Finding | Status |
|---|---|---|---|
| R1 | **Medium (design)** | **Open self-registration plus CLO write access.** Anyone can register as an Instructor of any program by typing its ID. Every Instructor can then create, edit and delete **any** CLO in **any** course and program. `course_instructors` exists but is never consulted. There is no ownership or assignment check. Earlier phases (Phase 11.17 §3, the Phase 1 role matrix) record CLO access for Instructors as **intentional**, but the combination with open registration is a real data-integrity exposure | [Confirmed] in code; a product decision |
| R2 | Medium | **Email enumeration on Register** ("Email is already registered."), rate-limited by NEW-13 (U-01) | [Confirmed]; open design decision |
| R3 | Low | **Program ID enumeration:** "Invalid Program ID." against success reveals which IDs exist. The input is a free-text number, not a list | [Confirmed] |
| R4 | Low | Registration does **not** check `programs.isActive`, so a user can register into an inactive program | [Confirmed] |
| R5 | Low | **No email verification** or admin approval for new accounts | [Confirmed] |
| R6 | Low | **No UI to create the first Admin or to manage roles.** `SetRole` has no page, and Admin is reachable only through direct SQL | [Confirmed] |
| R7 | Info | The sidebar does not reflect the role. Harmless, because all linked pages are allowed for both roles. The "PLOs" item is always highlighted (U-02) | [Confirmed] |
| R8 | Info | A **pre-existing Instructor account (id 1)** was created outside this workflow after G-15. Its credentials are unknown to this review, and they should stay with whoever created it | [Confirmed] row exists; creator and use [Unknown] |
| R9 | Info | `AccessDeniedPath = /User/Login` is configured but never used, because `OnRedirectToAccessDenied` always returns 403. A browser GET that is denied would show a blank 403. No GET page is Admin-only today, so there is no current impact | [Confirmed] |

**No authorization gap was found:** no backend action is less protected than its UI suggests.

## 7. Proposed safe manual test plan (next phase, not executed)

**Because an Instructor (user id 1) already exists, no new registration is strictly needed.** Two options:

**Option A (recommended): use the existing Instructor account.**
- The person who created it signs in.
- Credentials are never shared with or typed by the assistant.

**Option B: register a second test Instructor through the UI.**

| Field | Value |
|---|---|
| Email | A test address on a reserved domain, e.g. `g17-instructor@example.invalid`. It passes the format rule |
| Password | **Chosen by you:** at least 8 characters, unique and not reused anywhere. Not written into any report |
| Program ID | **`1`** (`TEST-OBE-P1`) |
| Name (English) | `TEST Instructor G17` |
| Name (Arabic) | `مدرس اختبار` |

**Expected success behavior for Option B:**
- a redirect to `/User/Login` with the one-time "registered" notice
- no automatic sign-in
- a new `users` row with `role = Instructor`, `is_active = 1`, `program_id = 1`, an Identity-format hash and UTC timestamps

Check this afterwards with a read-only query that selects no email, name or password.

**After signing in (either option), verify:**
1. The redirect goes to `/Program/GetProgram`, or to the `ReturnUrl` if one was given.
2. The sidebar shows the English name and the role **Instructor**, with 5 links, and every page loads with no console errors.
3. **No** Add, Edit or Delete buttons appear on Programs, Courses, PLOs or College Goals.
4. On **Courses**: `TEST-OBE-C1` and `TEST-OBE-C2` are listed with mark 75.00.
5. **CLO page (NEW-14 to NEW-17):** run the checklist from G-11 §7:
   - "All Courses" is the default
   - the filter shows `TEST-OBE-C1` and `TEST-OBE-C2`
   - `C2` shows "No CLOs Found" across 6 columns
   - Add opens with "-- Select Course --", and saving without a course is refused
   - create 1–2 CLOs in `C1` (these are the only intended writes) and check that the labels show the course name
   - "Unknown Course" is not expected with valid data
6. **Logout** (POST) returns you to Login. Afterwards, `/CourseGoal/GetCourseGoals` redirects to Login.
7. **Optional, with explicit approval:** a direct-URL check that an Instructor gets **403**, for example a POST to `/Program/CreateProgram` with an antiforgery token. `AdminOnly` rejects it before any validation or write.

## 8. Exact files inspected

- `Outcome-Based-Education-OBE-system-main/OBE/Controllers/UserController.cs` (read in full)
- `Outcome-Based-Education-OBE-system-main/OBE/Controllers/HomeController.cs` (attributes)
- `Outcome-Based-Education-OBE-system-main/OBE/Controllers/ProgramController.cs`, `ProgramGoalController.cs`, `CollegeGoalController.cs`, `CourseController.cs`, `CourseGoalController.cs` (class and action attributes, from the G-04 and G-16 greps)
- `Outcome-Based-Education-OBE-system-main/OBE/Program.cs` (lines 26–110 and 176–199)
- `Outcome-Based-Education-OBE-system-main/OBE/Security/AppRoles.cs`, `Security/UserPasswordService.cs` (G-12 read)
- `Outcome-Based-Education-OBE-system-main/OBE/Views/User/Register.cshtml` (form, fields, script)
- `Outcome-Based-Education-OBE-system-main/OBE/Views/User/Login.cshtml` (registered notice, links)
- `Outcome-Based-Education-OBE-system-main/OBE/Views/Shared/_Layout.cshtml` (sidebar, user block, logout)
- `canManage` lines in `Views/Program/GetProgram.cshtml`, `Views/Course/GetAllCourse.cshtml`, `Views/ProgramGoal/GetProgramGoals.cshtml`, `Views/CollegeGoal/GetAllCollage.cshtml`
- **Database (read-only)**:
  - `SELECT COUNT(*)` from `users`
  - for each user row: `id`, `role`, `is_active`, `program_id`, `created_at`, and a `CASE` mapping the password column to a format label only
  - row counts of `programs`, `courses`, `course_goals`, `users`

  No email, name or password value was selected.

## 9. Confirmation

- **No** user was registered or created, and no form was submitted.
- **No** row was inserted, updated or deleted, and **no** migration was run.
- **No** source, configuration, CSS, JavaScript or Razor file was changed.
- **No** Git operation was run apart from the earlier state checks. Nothing was staged, committed, pushed or checked out.
- **No** password, hash, email or name of any user was read or exposed.

## 10. Blockers and unknowns

1. **[Unknown]** Who created user id 1, and whether that browser session is still signed in. The credentials are not available to this review, and should not be.
2. **[Unknown]** Runtime behavior while signed in (button hiding, 403s, CLO page). This needs the next phase, with your sign-in or Option B.
3. **Current data:** `programs` 1, `courses` 2, `users` 1, `course_goals` 0.
4. **Admin-path testing stays blocked.** There is no Admin account, and creating one needs a SQL role change (R6), which is a separate decision.

Stopped after G-16. No registration, runtime testing or G-17 was started.
