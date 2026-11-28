# PHASE 4 — Server-Side Validation & Database Integrity Report

Date: 2026-11-28 · Follow-up to `PROJECT_AUDIT.md` and the Phase 1, 1.1, 2 and 3 reports (none of them were modified).
Paths are relative to `Outcome-Based-Education-OBE-system-main/OBE/`.

## 1. Phase summary

Scope: **OBE-13, OBE-14, OBE-15** (complete) and the **validation part of OBE-19**. The **precision part of OBE-19** needs a schema migration, so it is **not done and needs your approval** (§10.1).

- Every create/edit endpoint for Programs, Courses, PLOs, CLOs and College Goals now validates on the server, the same way for create and edit. Validation runs **before** the record is loaded or changed:
  - required strings (`IsNullOrWhiteSpace`)
  - column lengths, read from `AppDbContext`
  - IDs
  - foreign-key targets
  - Mark
  - `isActive`
- Every `SaveChanges()` in these endpoints and in `Register` now goes through one helper:
  - It catches `DbUpdateException` and logs it server-side with the built-in `ILogger`.
  - The client gets **409** with a fixed EN/AR message. SQL text, constraint names, connection strings and stack traces are never sent.
- `UpdateCollage` returns **404** for an unknown id (it used to return 200).
- `CreateCollage` no longer returns the exception text.
- No packages, schema changes, migrations, view changes or authorization changes.
- **Real SQL Server was used** for the Phase 4 tests (§8, §11). Every suite also ran on EF InMemory.

## 2. Step 1 — Audit before coding

### 2.1 Exact audit IDs and original descriptions (verified in `PROJECT_AUDIT.md`)

| ID | Original description (quoted/condensed from the audit) |
|---|---|
| **OBE-13** | "Database exceptions are not handled (500 errors)". Locations: `ProgramController.cs:36,58`, `CourseController.cs:47,67`, `CourseGoalController.cs:30`, `ProgramGoalController.cs:52`, `UserController.cs:47`. "`SaveChanges()` is not wrapped. Known failure paths include a duplicate program `Code` (unique index), a duplicate email in a registration race (unique index), and an invalid `programId`/`CourseId` (FK violation)." Fix: "Check uniqueness and existence first, catch `DbUpdateException`, and return a 400/409 with a safe message." |
| **OBE-14** | "Internal exception messages returned to the client". Location: `CollegeGoalController.cs:61`. "The response returns `ex.InnerException?.Message` (raw SQL Server error text, including constraint and table names)." Fix: "Log the exception server-side and return a generic message." |
| **OBE-15** | "Edit endpoints have no input validation". Locations: `CourseController.cs:53-68`, `ProgramController.cs:40-60`, `ProgramGoalController.cs:57-74`, `CourseGoalController.cs:34-52`, `CollegeGoalController.cs:66-86`. "The edit endpoints write whatever arrives, including `null`/empty `Code` and names. `UpdateCollage` returns `200 OK` even when the ID does not exist." Fix: "Apply the same validation as create… Return 404 when the entity is missing." |
| **OBE-19** | "Course `Mark` loses fractional values". `decimal(18, 0)` column: "a mark such as `87.5` is rounded when stored. A missing or empty `Mark` silently binds to `0` (non-nullable `decimal` parameter)." Fix: "Use a scaled type such as `decimal(5,2)` (DB migration required) and validate the mark's presence and range." |

The IDs match the task description. One premise needed checking: OBE-15 says "the create endpoints check for empty strings", but **`CreateCollage` and `CreateCourseGoal` did not check any text field**. So "the same validation as create" would have meant no validation for those two entities. They are included because:
- OBE-15's fix needs a create rule to copy.
- `CreateCourseGoal` is also an OBE-13 location (`:30`).
- Phase 2 §5 and Phase 3 §8 recorded both as remaining.

### 2.2 Checklist

| Audit ID | Case | Status before Phase 4 | Current (pre-fix) behaviour, verified by harness | Root cause | Fix | Test |
|---|---|---|---|---|---|---|
| OBE-15 | `EditProgram` | **Still broken** | Empty or missing code/names written (NULL/''). A missing `isActive` silently set the program **inactive**. Invalid id → 404 | No validation; `bool isActive` defaults to false | Shared create/edit rule; `bool? isActive` required; id ≤ 0 → 400 | §8 Program |
| OBE-15 / OBE-19 | `EditCourse` | **Still broken** | Empty Mark → **200 and stored 0** (80 → 0 on SQL Server). Empty names written. Missing programId → `ProgramId = 0` (FK 500 on SQL) | No validation; `decimal Mark`/`int programId` default to 0 | Shared rule; `decimal? Mark` required; program must exist | §8 Course |
| OBE-19 | `CreateCourse` Mark | **Partially fixed** (client only, Phase 3) | A direct POST without Mark → 200, stored 0 | `decimal Mark` | Same rule as edit | §8 Course |
| OBE-19 | Mark precision `decimal(18,0)` | **Still broken, deferred** | 87.5 stored as **88** (confirmed on real SQL Server) | Column scale 0 | **Needs a migration, not done** (§10.1) | Documented by a test |
| OBE-15 | `EditProgramGoal` | **Already fixed** (Phase 2: required fields, 404) | Only gap: values longer than the column → 500 on SQL | — | Required-field rule **not duplicated**. Only the length check and save handling were added | §8 PLO |
| OBE-15 | `UpdateCourseGoal` | **Still broken** | Empty code/descriptions/CourseId written. Unknown CourseId → FK 500 | No validation | Shared create/update rule; course must exist | §8 CLO |
| OBE-15 | `UpdateCollage` | **Partially fixed** (Phase 2: programGoalId) | Empty code/titles written. **Unknown id → 200 OK** with nothing saved | No validation; `if (existing != null)` fell through to `Ok()` | Shared rule; unknown id → 404; id ≤ 0 → 400 | §8 College |
| OBE-15 (create side) | `CreateCollage` text | **Still broken** | Empty code/titles inserted | No validation | Shared rule (descriptions stay optional, as in the form) | §8 College |
| OBE-15 / OBE-13 | `CreateCourseGoal` | **Still broken** | Empty fields inserted. Unknown CourseId → FK 500 | No validation | Shared rule; course must exist | §8 CLO |
| OBE-14 | `CreateCollage` exception text | **Still broken** | Real SQL Server body: `400 "Error saving data: The INSERT statement conflicted with the FOREIGN KEY constraint "FK__college_g__progr__59063A47". The conflict occurred in database "OBE_P4Test_…", ta…` | `catch (Exception ex) => BadRequest(ex.InnerException?.Message)` | Log + generic 409 | §8 DB failures |
| OBE-13 | `CreateProgram`, `EditProgram` | **Still broken** | Duplicate code → 500 with the developer exception page (`Microsoft.EntityFrameworkCore.DbUpdateException…`) | No pre-check, no catch | Uniqueness pre-check → 409, plus catch | §8 |
| OBE-13 | `CreateCourse`, `EditCourse`, `CreateProgramGoal` | **Still broken** | Unknown/missing programId → FK 500 on SQL Server | No existence check, no catch | Existence check → 400, plus catch | §8 |
| OBE-13 | `Register` (`UserController.cs:47`) | **Still broken** | Unknown programId → FK 500. Email race → unique-index 500 | No existence check, no catch | Existence check + catch → Register view with error (same pattern as Phase 1.1) | §8 Register |

Not in scope and not changed: OBE-12 (entity binding/over-posting), OBE-16, OBE-17 (deletes), OBE-24 (timestamps), OBE-25 (dead `ModelState` checks).

## 3. Root causes (summary)

1. Edit actions copied the posted values onto the tracked entity with no checks. MVC binds missing form fields to `null` (strings) or `0`/`false` (non-nullable `int`/`decimal`/`bool`), so a missing value was saved as a real value.
2. Create actions for College Goals and CLOs bound the EF entity and added it as is.
3. FK targets (program, course) and the unique `programs.code` were never checked. InMemory does not enforce them, which is why earlier phases never saw the 500s.
4. `SaveChanges()` was unguarded everywhere except `CreateCollage`. That one caught **every** exception and returned the raw inner message.
5. `UpdateCollage` had `if (existing != null) { … }` and then `return Ok()` in every case.

## 4. Files changed

| File | Change |
|---|---|
| `Validation/InputValidation.cs` (**new**) | `AnyBlank(...)` (`IsNullOrWhiteSpace`). `TooLong<TEntity>(db, property, value)` reads the max length from the EF model (`HasMaxLength` in `AppDbContext`), so limits are not duplicated. `IsValidMark(decimal?)`: the value must be present and fit `decimal(18,0)` (absolute value < 10^18). `TrySaveChanges(db, logger, operation)` catches `DbUpdateException`, logs it with `LogError(ex, …)` and returns false. Holds the two messages `SaveFailedMessage` (EN/AR) and `InvalidMarkMessage` (EN/AR, the same text as the Phase 3 client alert) |
| `Controllers/ProgramController.cs` | `ILogger` injected. `ValidateProgram(...)` is used by create and edit. `isActive` is now `bool?` and required. Duplicate code → 409. Edit: id ≤ 0 → 400, validation runs before `Find`. Both saves use `TrySaveChanges` |
| `Controllers/CourseController.cs` | `ILogger` injected. `ValidateCourse(...)` is used by create and edit: required strings, lengths, `decimal? Mark` required and within the column, program must exist. Edit: id ≤ 0 → 400, validation runs before `Find`. Both saves use `TrySaveChanges` |
| `Controllers/CourseGoalController.cs` | `ILogger` injected. `ValidateCourseGoal(...)` is used by create and update: code, both descriptions, length, course must exist. Update: `Id <= 0` → 400 (was `== 0`). Both saves use `TrySaveChanges`. The class-level policy (Admin or Instructor) is unchanged |
| `Controllers/ProgramGoalController.cs` | `ILogger` injected. Create: `IsNullOrEmpty` → `IsNullOrWhiteSpace`, length check, program must exist. Edit: the Phase 2 rule is unchanged; only the length check was added. Both saves use `TrySaveChanges` |
| `Controllers/CollegeGoalController.cs` | `ILogger` injected. `ValidateCollegeGoal(...)` (code + both titles required, lengths) is used by create and update. Create: the catch-all that returned `ex.InnerException?.Message` is replaced by `TrySaveChanges` → 409. Update: `Id <= 0` → 400, validation runs before loading, **unknown id → 404**, and the save uses `TrySaveChanges`. The Phase 2 programGoalId/link logic is unchanged (it was only moved out of the removed `if` block) |
| `Controllers/UserController.cs` | `ILogger` injected. `Register` checks that `programId` exists (the view error is "Invalid Program ID.") and saves through `TrySaveChanges` (the view error is `SaveFailedMessage`). Login, Logout, SetRole and hashing are untouched |

Line endings stay LF and the BOMs are kept. Messages already in the code are unchanged: "Invalid input", "Program not found", "Invalid Program Goal ID.", "College goal is not exists.", "Email is already registered.", and the Arabic comments. Phase 2 had restored the tracked `obj/Debug/net8.0/OBE.AssemblyInfo.cs` / `.cache` files. They were modified again before this phase started: only the commit-hash stamp had changed, most likely by the IDE. I restored them with `git checkout`.

## 5. Validation rules implemented (from existing code/schema only)

| Entity | Required (whitespace = missing) | Lengths (from `AppDbContext`) | IDs / FKs | Other |
|---|---|---|---|---|
| Program | code, NameEn, NameAr, isActive (`true`/`false`) | code 50, names 255 | edit id > 0, else 400. Unknown id → 404 | Unique code: other program has it → 409 |
| Course | Code, NameEn, NameAr, **Mark** | Code 50, names 255 | programId > 0 and exists (400). Edit id > 0 (400). Unknown id → 404 | Mark: numeric and \|Mark\| < 10^18 |
| CLO | Code, DescriptionEn, DescriptionAr, CourseId | Code 50 | CourseId > 0 and exists (400). Update Id > 0 (400). Unknown id → 404 | — |
| PLO | (create, now also whitespace) code, titles, descriptions | code 50, titles 255 | create programId > 0 and exists (400) | Edit rule from Phase 2 unchanged |
| College Goal | Code, TitleEn, TitleAr. Descriptions optional, as in the form | Code 50, titles 255 | Update Id > 0 (400). Unknown id → **404**. programGoalId as in Phase 2 | — |
| Register | as Phase 1.1 | — | programId > 0 and exists | — |

**Mark range:** the code, views, migration and the real `OBE` database were checked. None of them defines a valid range: no `min`/`max` on the input, no CHECK constraint, no domain constant, and the `courses` table holds no rows. The only number in the code is the display rule `< 50 = fail`. As instructed, **no range was invented**. The server rejects a missing, empty or non-numeric Mark, and values that cannot fit `decimal(18,0)`. An explicit `0` is still accepted, and negative values are still accepted (see §10.2).

## 6. Fixes and status codes

- **400**: invalid or missing input, invalid id (≤ 0 or not a number), missing or unknown FK target. Plain-text bodies, like the existing endpoints.
- **404**: unknown id on EditProgram, EditCourse, UpdateCourseGoal, EditProgramGoal and, new, **UpdateCollage**.
- **409**: duplicate program code ("A program with this code already exists."), or any `DbUpdateException` during save (`SaveFailedMessage`). Phase 3's `showRequestError` shows 4xx text bodies, so the user sees the EN/AR message.
- **403/401**: unchanged. Authorization runs before model validation.
- Only `DbUpdateException` (including `DbUpdateConcurrencyException`) is caught. Other exceptions still go to the existing handler: the developer page in Development, `/Home/Error` otherwise. Nothing is silently ignored.

## 7. Before / after behaviour

| Scenario | Before (measured on unchanged `HEAD`) | After |
|---|---|---|
| EditCourse with empty Mark | 200, Mark 80 → **0** | 400 "Please enter a valid mark / يرجى إدخال علامة صحيحة", row unchanged |
| CreateCourse without Mark | 200, row with Mark 0 | 400, no row |
| EditProgram without `isActive` | 200, program **deactivated** | 400, unchanged |
| Edit with empty code/name (Program, Course, CLO, College Goal) | 200, value overwritten with '' or NULL | 400 "Invalid input", unchanged |
| UpdateCollage with unknown id | **200 OK**, nothing saved | 404 "College goal is not exists." |
| CreateCollage / CreateCourseGoal with empty fields | 200, row inserted | 400, nothing inserted |
| Duplicate program code (create/edit) | 500 + developer exception page | 409 "A program with this code already exists." |
| Unknown programId/CourseId (Course, PLO, CLO, Register) | SQL Server FK error → 500 | 400 "Invalid Program ID." / "Invalid Course ID." |
| Value longer than the column | SQL Server truncation error → 500 | 400 "One or more fields are too long." |
| DB error during CreateCollage | 400 with raw SQL text (FK name, database name, table) | 409 generic EN/AR message, details only in the server log |
| DB error elsewhere (race, row deleted meanwhile) | 500 + exception page | 409 generic EN/AR message, logged |
| Valid requests | 200 | 200, unchanged responses |

## 8. Tests and results

All harnesses are throwaway `WebApplicationFactory` console projects in the session scratchpad and are not added to the repo. They run the real pipeline: cookie auth, policies, antiforgery (token taken from the rendered page and sent as the `RequestVerificationToken` header), controllers and Razor views.
Scratchpad: `C:\Users\User\AppData\Local\Temp\claude\230128e7e2293ec3\46b00045-f232-4865-b874-15babcdcbdc1\scratchpad\`

| Suite | Environment | Result |
|---|---|---|
| **Phase 4** (`p4\Tests.cs`, `dotnet run`) | **EF InMemory** | **306/306 passed** |
| **Phase 4** (`dotnet run -- sql`) | **Real SQL Server** 2025 Developer 17.0.1000.7, local default instance, Windows auth, throwaway DB `OBE_P4Test_<guid>` created with `EnsureCreated` from `AppDbContext` and **dropped afterwards** | **312/312 passed** |
| Phase 4 **baseline**: same harness against unchanged `HEAD` | InMemory / SQL Server | **155 / 133 failures**, so the tests detect the bugs (evidence in §2.2 and §7) |
| Phase 1 (re-run) | InMemory | **73/73** |
| Phase 1.1 (re-run) | InMemory | **107/107** |
| Phase 2 (re-run) | InMemory | **50/50** |
| Phase 3 HTTP (re-run) | InMemory | **111/111** |
| Phase 3 browser checks (re-run) | **Headless Microsoft Edge**, stubbed `fetch`/`alert`, pages rendered by the changed build | **82/82** |

**Stale test data in the Phase 1/1.1 copies (4 checks each, not regressions):**
- Three admin/instructor create checks used the 67-character XSS payload as a `Code`. The column is `nvarchar(50)`, so real SQL Server would reject it; it only passed on InMemory. Those codes are now short (`C-X`, `CLO-X`, `G-X`). The XSS payload is still in the name, title and description fields.
- The `CreateProgramGoal` check posted `programGoalId` instead of `programId`, so it stored `ProgramId = 0`. It now posts `programId=1`.

After these changes both suites pass. The previous phases' copies of the harnesses were not touched.

**Phase 4 checks (both modes):**
- **Missing / empty / whitespace-only**: every required field of CreateProgram, EditProgram, CreateCourse, EditCourse, CreateCourseGoal, UpdateCourseGoal, CreateProgramGoal, CreateCollage and UpdateCollage → 400.
- **Invalid numbers**: Mark missing, `""`, `"   "`, `abc`, 10^18, 10^20 → 400. `isActive` missing or `maybe` → 400.
- **Invalid IDs**: missing, `0`, negative and `abc` ids, programIds and CourseIds → 400.
- **Nonexistent IDs**: unknown id → 404, unknown FK target → 400.
- **Over-length**: values over the column length → 400. Values exactly at the limit (50/255) → 200.
- **For every rejected request**:
  - the row count of all 7 tables is unchanged (no insert)
  - for edits, a snapshot of the target row (all fields + `UpdatedAt` + College Goal links) is identical
- **Valid requests**: succeed and persist: create/edit on all 5 entities, `isActive` true/false, Mark 75 / 0 / 91, the CLO view's `Id=''`, College Goal descriptions empty, and the College Goal link change (Phase 2).
- **Mark 87.5** → 200. Stored 87.5 on InMemory and **88 on SQL Server**. This documents the deferred precision issue.
- **Authorization**:
  - An Instructor POSTing to 8 admin endpoints with **invalid** bodies, and to 3 with valid bodies → 403.
  - Anonymous → 401.
  - Admin without an antiforgery token → 400.
  - Nothing changed.
  - An Instructor can still create and update CLOs.
- **Database failure, 10 endpoints + Register**:
  - InMemory: an interceptor throws a `DbUpdateException` whose message contains SQL and connection-string text (`Server=SECRET-HOST…;Password=hunter2`).
  - SQL Server: just before the save, a **second connection makes a real conflicting change**. SQL Server then raises the real error:
    - unique `UQ__programs__…` / `UQ__users__…`
    - FK `FK__courses__program__…`, `FK__course_go__cours__…`, `FK__program_g__progr__…`, `FK__college_g__progr__…`
    - concurrency (0 rows affected)
  - For each case the checks are:
    - 409 with exactly the safe message (Register: its view with the message)
    - none of 17 leak markers in the body (`Violation`, `FK__`, `dbo.`, `constraint`, `Password=`, `   at `, `Error saving data`, …)
    - not a success, nothing saved (CreateCollage on SQL Server: neither goal nor link row)
    - a `LogError` with the `DbUpdateException` was written by the app
- **SQL-Server-only checks**: the database itself rejects 51-character codes, unknown FKs and Mark 10^18, and accepts an 18-digit Mark. So the pre-checks match the real limits. The Phase 2 College Goal link replace, which deletes and inserts in one `SaveChanges`, was also run on real SQL Server for the first time and works.

## 9. Build results and warnings

`dotnet build` (SDK 8.0.403) on a scratch copy with sources byte-identical to the repo (checked with `cmp`), so the tracked `bin/obj` are not touched: **Build succeeded, 0 errors, 10 warnings.** These are the same **8 distinct pre-existing CS8602** locations as Phase 2/3 (OBE-23). The C# ones moved because lines were added: `CollegeGoalController.cs:39`, `CourseController.cs:66,67`, `ProgramGoalController.cs:58,59`, plus `GetAllCollage.cshtml:179,186,193`. **No new warnings.** Git prints "LF will be replaced by CRLF" for the edited files; that is the local `core.autocrlf` setting, and the files are LF as before.

## 10. Remaining issues

1. **OBE-19 precision needs your approval.** `courses.mark` is `decimal(18, 0)`, so SQL Server still rounds 87.5 to 88. The audit's fix is a migration, for example `decimal(5,2)`. That is a schema change and was not made, as instructed. Rounding is silent today. If you approve, the migration is small: one `AlterColumn` plus `HasColumnType`.
2. **The Mark range is not defined anywhere in the project.** Negative values and values like 250 are accepted. If marks are 0–100, which the `< 50 = fail` display suggests but does not state, please confirm and it is a two-line change in `InputValidation.IsValidMark` (plus an optional client `min`/`max`). It is also needed to choose `decimal(5,2)` in item 1.
3. OBE-12 (entities bound directly, over-posting) is not changed. A client that posts an explicit `Id` on CreateCourseGoal/CreateCollage should now get the safe 409 on SQL Server instead of a 500. That follows from the catch but **was not tested**.
4. `Delete*` actions (OBE-17, needs investigation) and the Login re-hash save are still unwrapped. They are not in the OBE-13 location list.
5. Compatibility:
   - `CreateProgram`/`EditProgram` now **require** `isActive`. The view always sends it.
   - `Register` now requires an existing programId. The form already marks it required with `min=1`.
   - On edit endpoints, an invalid body sent to an unknown id now returns 400 before 404.
6. New length and validation messages are English only, like the existing server messages. The DB-failure and Mark messages are EN/AR. The forms have no `maxlength` attributes (a UI change, not made). The server answers with "One or more fields are too long."
7. `EditCourse` still sets `UpdatedAt = DateTime.Now` (OBE-24), and the dead `ModelState` blocks remain (OBE-25). Both are out of scope.

## 11. SQL Server / browser limitations

- **SQL Server:** a real local instance was found and used for the Phase 4 suite only. The test database was **created from the EF model**, not restored from your `OBE` database.
  - I compared the relevant columns of your `OBE` database through `INFORMATION_SCHEMA`: types, lengths, `decimal(18,0)`, and no CHECK constraints. They match.
  - Its indexes and FK definitions were not compared one by one.
  - Your `OBE` database was **only read**: column metadata, CHECK constraints, and row counts (`programs`, `courses` and `users` are all 0). Nothing was written.
  - Both throwaway databases were dropped. `sys.databases` afterwards lists only `OBE` among names starting with `OBE`.
- The Phase 1–3 suites still run on **InMemory only**.
- **Browser:** headless Edge with stubbed network and dialogs (the Phase 3 method). No real clicks, no real browser → server round-trip, no visual check of how the 409/400 messages look in the alerts.

## 12. Manual verification steps

1. **Course Mark**, as Admin, in browser dev tools on *Courses* (the client blocks an empty Mark, so post directly):
   ```js
   fetch('/Course/EditCourse',{method:'POST',headers:{RequestVerificationToken:getAntiForgeryToken()},
     body:new URLSearchParams({id:'<id>',Code:'C1',NameEn:'x',NameAr:'y',programId:'<programId>',Mark:''})}).then(async r=>[r.status, await r.text()])
   ```
   Expect `400` and the mark message. `SELECT mark FROM courses WHERE id=<id>` must be unchanged.
2. **College Goal 404**: the same pattern with `/CollegeGoal/UpdateCollage` and `Id: '999999'` (plus Code/TitleEn/TitleAr). Expect `404 "College goal is not exists."`.
3. **Duplicate code**: on *Programs*, add a program with an existing code. The alert shows "A program with this code already exists.". Edit a program and clear its English name with spaces. The server answers "Invalid input" if the client check is bypassed.
4. **No leaks**: open *College Goals* in two tabs. In tab 2, delete the PLO that a new goal will use, then save that goal in tab 1. You should see the generic EN/AR message, and the app log (console / logging provider) should contain the full `DbUpdateException`.
5. **Instructor**: the Phase 3 check still applies. A direct POST to `/Program/EditProgram` → 403, even with invalid data.
6. **Decide items 10.1 and 10.2** (precision migration and Mark range).
