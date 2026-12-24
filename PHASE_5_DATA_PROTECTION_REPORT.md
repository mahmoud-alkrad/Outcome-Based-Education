# PHASE 5 — Data Protection & Controller Cleanup Report

Date: 2026-11-29 · Follow-up to `PROJECT_AUDIT.md` and the Phase 1, 1.1, 2, 3 and 4 reports (none of them were modified).
Paths are relative to `Outcome-Based-Education-OBE-system-main/OBE/`.

## 1. Summary

Scope: **OBE-12, OBE-17, OBE-24, OBE-25**. All four are done. Nothing else was changed: no schema change, no migration, no package, no view change, and no change to authentication, roles or passwords.

Phase 4 was still uncommitted when this phase started, so Phase 5 builds on that working tree.

| ID | Result |
|---|---|
| **OBE-12** Over-posting | `CreateCourseGoal`/`UpdateCourseGoal` and `CreateCollage`/`UpdateCollage` now bind input DTOs, and only allowed fields are copied to new entities. **This also closes a privilege escalation that was not in the audit:** an Instructor could create **Courses and Programs** (Admin-only) and PLO↔CLO mappings by nesting `Course.*` / `ProgramGoalCourseGoals[n].*` fields in the CLO form. Confirmed on real SQL Server before the fix (§6). |
| **OBE-17** Deletes | All 5 delete endpoints: an id ≤ 0, missing or non-numeric → **400**. Unknown id → 404 (unchanged). A database failure is logged and returns **409** with a fixed EN/AR message. Before: an unhandled **500**, with the full exception on the developer page. Success responses are unchanged. |
| **OBE-24** Timestamps | Every timestamp the app writes is now **UTC**. On create, `CreatedAt` = `UpdatedAt`. Edits set `UpdatedAt` **only when a value really changed**. Edits never write `CreatedAt` (the `DbSet.Update()` calls that marked every column as modified were removed). |
| **OBE-25** Dead `ModelState` checks | The 3 blocks that could never run were removed (`Login`, `CreateCourse`, `CreateProgramGoal`). The real validation that already covers those inputs is kept. `Register`'s meaningful `ModelState` errors are untouched. |

Tests: a new Phase 5 harness passes **167/167 on InMemory** and **176/176 on real SQL Server**. The same harness against the Phase 4 code fails **87 / 92** checks, so the tests detect the bugs. The Phase 1, 1.1, 2, 3 (HTTP) and 4 suites all still pass. Phase 4 also passes on SQL Server (312/312). Details in §7.

## 2. Audit IDs (verified in `PROJECT_AUDIT.md`)

| ID | Audit text (condensed) | Locations then → now |
|---|---|---|
| OBE-12 | "Over-posting via direct entity binding": `CourseGoal`/`CollegeGoal` bound from the form, so clients can set `Id`, `CreatedAt`, `UpdatedAt` and navigation collections. "`CreateCourseGoal` adds the entity as-is." Fix: DTOs, map only allowed fields. | `CourseGoalController` Create/Update, `CollegeGoalController` Create/Update. All other POST actions bind primitives only (reviewed, §3.1). |
| OBE-17 | "Deletes may fail on non-cascading foreign keys" (Needs Investigation): `ProgramGoalCourseGoal → ProgramGoal`, `User → Program` and `CourseInstructor → User` have no `OnDelete`, so `DeleteProgram`/`DeleteProgramGoal` "probably throws an FK violation (500) that the code does not handle". | Investigated on real SQL Server: confirmed (§6). |
| OBE-24 | "Inconsistent timestamps (local vs UTC)": `DateTime.Now` in CollegeGoal/Course edit/CourseGoal/User, `DateTime.UtcNow` elsewhere. Fix: UTC everywhere. | All controllers. The DB default `getdate()` is schema and was not changed (§9). |
| OBE-25 | "Useless `ModelState` checks": `UserController` (Login), `CourseController` (CreateCourse), `ProgramGoalController` (CreateProgramGoal). They bind only primitives, so `IsValid` is effectively always true. | Same three blocks. |

## 3. What was changed and why

### 3.1 OBE-12 — over-posting
Every POST action was reviewed:

| Action | Binding before | Risk | Change |
|---|---|---|---|
| `CourseGoal/CreateCourseGoal` (Admin **or Instructor**) | `CourseGoal` entity, added as is | `Id`, `CreatedAt`, `UpdatedAt`, plus **nested graphs**: `Course.*` and `Course.Program.*` inserted a new Course/Program, and `ProgramGoalCourseGoals[n].*` inserted mappings. All of these were reachable by an Instructor. | Binds `CourseGoalInput` (Id, CourseId, Code, DescriptionAr, DescriptionEn). A **new** `CourseGoal` is built from those fields. Server sets `CreatedAt`/`UpdatedAt`. `Id` is ignored. |
| `CourseGoal/UpdateCourseGoal` | entity, then explicit copy | Bound graph not attached, so low risk | Binds `CourseGoalInput`. Same explicit copy. |
| `CollegeGoal/CreateCollage` (Admin) | entity, added (links replaced, `CreatedAt` overwritten) | `Id` (identity-insert error), forged `UpdatedAt` | Binds `CollegeGoalInput`. New entity with the allowed fields. Server timestamps. The link comes only from `programGoalId`, as before. |
| `CollegeGoal/UpdateCollage` | entity, then explicit copy | low | Binds `CollegeGoalInput`. |
| Program / Course / ProgramGoal create+edit, `Register`, `SetRole`, `Login`, deletes | primitives only | none: extra form fields are not bound | none (covered by tests: forged `CreatedAt`, `Role=Admin`, `IsActive=false`, `Id` have no effect) |

The DTOs keep the parameter names and form field names, so the views are unchanged. The CLO view's `Id=''` on create still works.

### 3.2 OBE-17 — deletes
`DeleteProgram`, `DeleteCourse`, `DeleteProgramGoal`, `DeleteCourseGoal`, `DeleteCollage`:
1. `id <= 0` → `400 "Invalid ID."`, before any query. A missing, empty, non-numeric or decimal id binds to 0. Same text as the Phase 4 edit endpoints.
2. Unknown id → 404 with the **same body as before**.
3. `SaveChanges` goes through the Phase 4 helper `InputValidation.TrySaveChanges`:
   - It catches `DbUpdateException` (FK refusal, concurrency).
   - It logs with `ILogger.LogError(ex, "Database update failed in {Operation}.")`.
   - The client gets `409` + new `InputValidation.DeleteFailedMessage` (EN/AR, no SQL or details).
   - The Phase 3 `showRequestError` already shows 4xx text bodies, so no view change was needed.
4. Success: same status and body as before (`{"message":"Deleted"}`, empty, `"Program Goal deleted successfully"`, `"Course goal deleted successfully."`).
5. Authorization is unchanged. Admin-only deletes still return 403 for Instructors, and the policy runs before the id check. `DeleteCourseGoal` stays open to Instructors, as before.

**Intended delete behaviour (block, cascade or set null) is a business decision.** It was not changed. The DB constraints decide, and the app now reports a refusal safely (§9.1).

### 3.3 OBE-24 — timestamps
- New `Validation/EntityTimestamps.cs`:
  - `Now()` returns `DateTime.UtcNow`.
  - `HasChanges(db, entity)` runs `DetectChanges` and returns true when the tracked entity is `Modified`.
- **Creates** (Program, Course, PLO, CLO, College Goal + link, Register) set `CreatedAt` and `UpdatedAt` to the same UTC value.
  - Before: Program and College Goal left `UpdatedAt` to the DB default `getdate()` (local time) or null on InMemory.
  - College Goal, its link and Register used `DateTime.Now`.
  - CLO stored whatever the client posted.
- **Edits** (Program, Course, PLO, CLO, College Goal):
  - The value is assigned, then `UpdatedAt = UtcNow` is set only if `HasChanges` is true. For College Goals, a link change also counts.
  - The redundant `DbSet.Update()` calls were removed. The entities are already tracked through `Find`, and `Update()` marked **every** column as modified, including `CreatedAt`.
  - No-op edits now return 200 without writing anything.
  - Validation failures return before any assignment (Phase 4).
  - When the save fails, nothing is persisted.
- `SetRole`: only the clock changed (`Now` → `UtcNow`). The role logic is unchanged.

### 3.4 OBE-25 — ModelState
Removed blocks, with the reason each could never run:
- **`Login`**: binds `string email, string password`. String binding never adds a `ModelState` error. Its message ("you dont have account") was unrelated. Authentication logic is unchanged; the test proves identical responses.
- **`CreateCourse`**: binds strings, `int programId` and `decimal? Mark`. A failed conversion leaves `programId = 0` or `Mark = null`, and Phase 4's `ValidateCourse` already rejects both **before** this block. `ModelState.Remove("Program")` removed a key that is never bound.
- **`CreateProgramGoal`**: strings plus `int programId`. Same reasoning: `programId = 0` is rejected earlier.

`Register`'s `ModelState.AddModelError` calls are real view messages and were kept.

## 4. Files changed

| File | Change |
|---|---|
| `Models/Inputs/CourseGoalInput.cs` (**new**) | CLO input DTO (OBE-12) |
| `Models/Inputs/CollegeGoalInput.cs` (**new**) | College Goal input DTO (OBE-12) |
| `Validation/EntityTimestamps.cs` (**new**) | UTC clock + `HasChanges` (OBE-24) |
| `Validation/InputValidation.cs` | + `DeleteFailedMessage` (OBE-17) |
| `Controllers/CourseGoalController.cs` | DTO binding + explicit mapping on create; DTO on update; UTC + change-only `UpdatedAt`; delete id check + safe save |
| `Controllers/CollegeGoalController.cs` | Same as CourseGoalController; link `CreatedAt` UTC; a link change counts as an update |
| `Controllers/CourseController.cs` | Dead `ModelState` block removed; edit `Now` → UTC, change-only, `Update()` removed; delete id check + safe save |
| `Controllers/ProgramController.cs` | Create sets `UpdatedAt`; change-only `UpdatedAt`, `Update()` removed; delete id check + safe save |
| `Controllers/ProgramGoalController.cs` | Dead `ModelState` block removed; change-only `UpdatedAt`, `Update()` removed; delete id check + safe save |
| `Controllers/UserController.cs` | Dead `ModelState` block in `Login` removed; `Register`/`SetRole` timestamps UTC |

No views, `Program.cs`, `Security/*`, models, `AppDbContext` or migrations were touched. The existing files keep their LF line endings and UTF-8 BOM. The new files are LF without a BOM, like `InputValidation.cs`. The tracked `obj/Debug/net8.0/OBE.AssemblyInfo*.cs/.cache` had again been modified outside this phase (only the commit-hash stamp, most likely by the IDE). I restored them with `git checkout`, as in Phase 4.

## 5. Before / after behaviour

| Scenario | Before (measured on the Phase 4 code) | After |
|---|---|---|
| Instructor posts a CLO with `Course.Code=…&Course.ProgramId=…` | **A new Course is inserted** (courses 4 → 5), the CLO is re-pointed to it, then 500 (JSON object cycle) | 200, CLO stored with the posted `CourseId`, no Course/Program created |
| …with `ProgramGoalCourseGoals[0].ProgramGoalId=…` | **Mapping row inserted** (1 → 2), then 500 | 200, no mapping |
| CLO create with `Id=<existing>` | SQL: 409 (identity insert); InMemory: 500 `ArgumentException` | 200, new row with a generated id; existing CLO unchanged |
| CLO create with `Id=999999` | InMemory: stored **with id 999999** | generated id |
| CLO create with forged `CreatedAt/UpdatedAt=2000-01-01` | stored as 2000-01-01 | server UTC time |
| College Goal create with `Id`, timestamps, `CollegeGoalProgramGoals[n]` | identity-insert failure / forged `UpdatedAt` | 200, only `programGoalId` linked, server UTC time |
| Delete, id missing / `''` / `0` / `-1` / `abc` / `1.5` | 404 (looked up id 0) | 400 `Invalid ID.` |
| Delete program that still has users (SQL Server) | **500** + developer page (`DbUpdateException … REFERENCE constraint`) | 409 safe EN/AR message, logged, nothing deleted |
| Delete PLO mapped to a CLO (SQL Server) | **500** + developer page | 409, logged, nothing deleted |
| Delete of a row removed meanwhile (all 5) | 500 (`DbUpdateConcurrencyException`) | 409, logged |
| Successful deletes | 200 + body | unchanged |
| Create Program | `CreatedAt` UTC, `UpdatedAt` = `getdate()` local (SQL) or null | both UTC, equal |
| Create College Goal / CLO / Register | local time (`Now` or `getdate()`) | UTC |
| Edit Course / CLO / College Goal | `UpdatedAt` local time | UTC |
| Edit with identical values (all 5) | `UpdatedAt` rewritten; all columns sent in UPDATE | 200, nothing written |
| Edit, `CreatedAt` | re-sent unchanged in every UPDATE | never written |
| `CreateCourse` with `programId=abc` / `Mark=abc`, `CreateProgramGoal` with `programId=abc` | 400 from the Phase 4 checks (`ModelState` block never reached) | identical 400 responses |
| Login without fields / wrong password / correct | view with error / view / 302 | identical |

## 6. OBE-17 investigation results (real SQL Server)

- `users.program_id → programs` has **no cascade**. `DeleteProgram` on a program that has users was refused by SQL Server. Before: 500. Now: 409.
- `program_goal_course_goal.program_goal_id → program_goals` has **no cascade**. `DeleteProgramGoal` on a mapped PLO was refused. Before: 500. Now: 409.
- **Information only:** I also deleted a program whose own PLO is mapped to a CLO of its own course. SQL Server **accepted** it (200), because the cascades through `courses → course_goals → program_goal_course_goal` remove the mapping in the same statement. So the result of `DeleteProgram` depends on how the data is connected, and that behaviour comes from the schema. Unchanged.
- `course_instructors.instructor_id → users` (no cascade) is not reachable: there is no user-delete endpoint.
- **InMemory does not enforce FKs or cascades for untracked rows.** On InMemory the delete failures are simulated with an interceptor that throws a `DbUpdateException`. The College Goal link cleanup is checked on SQL Server only.

## 7. Tests and results

Harnesses are throwaway `WebApplicationFactory` console projects in the session scratchpad. They are **not** added to the repo. They run the real pipeline:
- cookie auth and policies
- antiforgery: the token is taken from a rendered page and sent as the `RequestVerificationToken` header
- controllers and Razor views

They run in `Development` (developer exception page, the worst case for leaks).

Scratchpad: `C:\Users\User\AppData\Local\Temp\claude\230128e7e2293ec3\6f36ca16-0861-401d-9630-f36a93f85560\scratchpad\`
- `build\` is a byte-identical copy of the repo sources (checked with `diff -r`), so the repo's tracked `bin/obj` are not touched.
- `p5\Tests.cs` is the Phase 5 harness. `p5base\` compiles the same file against the Phase 4 sources.
- `prev\p1 … p4` are copies of the earlier harnesses, repointed to the new build. The originals are unchanged.
- Logs: `p5-inmem.log`, `p5-sql.log`, `p5base-*.log`, `prev\*.log`.

| Suite | Database | Result |
|---|---|---|
| **Phase 5** (`p5`) | **EF Core InMemory** | **167/167 passed** |
| **Phase 5** (`p5`, `-- sql`) | **Real SQL Server** 17.0.1000.7, local default instance, Windows auth. Throwaway DB `OBE_P5Test_<guid>` created with `EnsureCreated` from `AppDbContext` and **dropped afterwards** | **176/176 passed** |
| Phase 5 **baseline** (Phase 4 code) | InMemory / SQL Server | **87 / 92 failed**, so the tests detect the bugs |
| Phase 1 (re-run) | InMemory | 73/73 |
| Phase 1.1 (re-run) | InMemory | 107/107 |
| Phase 2 (re-run) | InMemory | 50/50 |
| Phase 3 HTTP (re-run) | InMemory | 111/111 |
| Phase 4 (re-run) | InMemory | 306/306 |
| Phase 4 (re-run) | **Real SQL Server**, throwaway `OBE_P4Test_<guid>`, dropped | 312/312 |

Some baseline failures are knock-on effects: for example, once a no-op edit had rewritten `UpdatedAt`, the later "unchanged" checks in that sequence also fail. The root failures are the ones in §5.

**Phase 5 checks:**
- **Over-posting:**
  - Nested `Course.*` / `Course.Program.*` / `ProgramGoalCourseGoals[n].*` as Instructor: no new rows, CLO keeps the posted `CourseId`.
  - `Id` = existing and `Id` = 999999 on CLO create.
  - Forged `CreatedAt`/`UpdatedAt` on CLO and College Goal create.
  - College Goal create with `Id` + extra links.
  - `UpdateCourseGoal` with forged timestamps and nested Course.
  - `UpdateCollage` with forged timestamps and links.
  - `EditProgram` with extra `CreatedAt`/`Id`.
  - `Register` with `Role=Admin`, `IsActive=false`, `CreatedAt`, `Id`.
  - CLO create response is still the created entity as JSON.
- **Deletes (all 5):**
  - Missing, `''`, `0`, `-1`, `abc` and `1.5` ids → 400 with nothing deleted (row counts of all 9 tables).
  - Unknown id → 404 with the original body.
  - Valid → original status/body, row gone.
  - Instructor → 403 (also with an invalid id); anonymous → 401.
  - DB failure (real FK and concurrency on SQL Server, simulated on InMemory) → 409 with exactly the safe message.
  - None of 17 leak markers appear in the response (`FK__`, `dbo.`, `REFERENCE`, `Password=`, `   at `, `DbUpdate`, …).
  - Data unchanged, and a `LogError` with the `DbUpdateException` was written.
- **Timestamps:**
  - Each create → `CreatedAt` = `UpdatedAt` = UTC now. The machine is **UTC+3**, so local time fails the check, which is how the baseline failures were detected.
  - Each edit with identical values → full snapshot unchanged.
  - Each edit with invalid input → 400, unchanged.
  - Each edit with a simulated save failure → 409, unchanged.
  - Each edit with a real change → `UpdatedAt` = UTC now, `CreatedAt` = the seeded 2020-01-01.
  - College Goal link-only change → `UpdatedAt` updated.
  - `SetRole` → UTC.
- **ModelState:**
  - Conversion errors on `programId`/`Mark` → the same 400 messages.
  - Extra `Program`/`Program.Code` fields → 200, no Program created.
  - Login without fields / wrong / correct → unchanged.
  - Register errors still shown.

**Not run:** the Phase 3 headless-Edge browser checks. Phase 5 changed no view or script (the views are byte-identical to Phase 4), and the error-display path for 4xx bodies is covered by those checks from Phase 3/4. There was no manual click-through in a real browser.

## 8. Build

`dotnet build` (SDK 8.0.403) on the scratch copy: **Build succeeded, 0 errors, 6 warnings at 4 locations**, all pre-existing **CS8602** (OBE-23):
- `CollegeGoalController.cs:40` (was :39; one `using` line was added)
- `GetAllCollage.cshtml:179, 186, 193`

The 4 CS8602 warnings that Phase 4 reported in `CourseController.cs:66,67` and `ProgramGoalController.cs:58,59` were inside the removed dead `ModelState` blocks, so they are gone. **No new warnings.** Git's "LF will be replaced by CRLF" messages come from the local `core.autocrlf` setting; the files are LF.

## 9. Remaining issues and manual verification

### 9.1 Remaining issues (not changed, need a decision or are out of scope)
1. **Delete policy (OBE-17, business decision).** A program with users, or a PLO mapped to a CLO, cannot be deleted. The user now gets a clear but generic 409 instead of a 500. The alternatives are a pre-check with a specific message ("program has N users"), cascading, or set-null. They change business rules or the schema, so they were not done.
2. **A concurrent delete returns 409, not 404.** If the row was already deleted by someone else between load and save, the message says "changed meanwhile". This is deliberate and simple; tell me if you prefer a 404.
3. **Old timestamps stay mixed.** Rows written before this phase hold local time (UTC+3 here), and no data was migrated. The DB defaults are still `getdate()`, which is local time. That only affects rows inserted outside the app, because the app now always sends values. Changing them to `getutcdate()` needs a migration.
4. **`UserPasswordService` (login re-hash of legacy passwords) still writes `users.updated_at = DateTime.Now`.** This is password logic, which this phase is not allowed to change. It is a one-line change if you approve.
5. **Display:** the list pages call `new Date(createdAt)` on values without a `Z` suffix (SQL `datetime` comes back without a kind), so the browser treats UTC as local time. Only the date is shown, so dates can be one day off only for records created within 3 hours of midnight UTC. A view change was not in scope.
6. Not in Phase 5 scope:
   - The `SetRole` and login re-hash saves are still not wrapped.
   - `EditProgramGoal` with id ≤ 0 returns 404 instead of 400.
   - Unexpected non-`DbUpdateException` errors still go to the developer exception page in Development and to `/Home/Error` otherwise.
7. **Compatibility:**
   - Delete with a missing or invalid id now returns 400 instead of 404. The views always send a real id.
   - No-op edits no longer change `UpdatedAt`.
   - A newly created Program now has `UpdatedAt` = `CreatedAt`.
   - The `CreateCourseGoal` response no longer echoes ignored client fields.

### 9.2 Databases
Your `OBE` database was **not used and not modified** in this phase. The SQL Server suites ran only on throwaway databases created from the EF model. Afterwards `sys.databases` lists only `OBE` among names starting with `OBE`.

### 9.3 Manual verification steps
1. **Delete blocked by users:** as Admin, register a user for program X (Register form), then delete program X on *Programs*. Expect the alert "This record could not be deleted because other records depend on it…". The app log contains the full `DbUpdateException`. The program and the user still exist.
2. **Invalid delete id:** in the dev tools console on *Programs*:
   ```js
   fetch('/Program/DeleteProgram',{method:'POST',headers:{RequestVerificationToken:getAntiForgeryToken()},body:new URLSearchParams({id:'0'})}).then(async r=>[r.status, await r.text()])
   ```
   Expect `[400, "Invalid ID."]`.
3. **Over-posting:** logged in as an **Instructor**, on *Course Goals*:
   ```js
   fetch('/CourseGoal/CreateCourseGoal',{method:'POST',headers:{RequestVerificationToken:getAntiForgeryToken()},body:new URLSearchParams({CourseId:'<courseId>',Code:'T1',DescriptionEn:'e',DescriptionAr:'ع','Course.Code':'HACK','Course.NameEn':'x','Course.ProgramId':'<programId>'})}).then(r=>r.status)
   ```
   Expect `200`. `SELECT * FROM courses WHERE code='HACK'` returns no rows.
4. **Timestamps:** edit a course without changing anything and save. `updated_at` must not change. Change the name and save. `updated_at` is now UTC (local time minus 3 h here) and `created_at` is unchanged.
5. Decide on items 9.1.1, 9.1.3 and 9.1.4.
