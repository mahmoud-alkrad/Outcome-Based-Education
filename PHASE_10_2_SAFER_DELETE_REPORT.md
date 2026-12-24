# Phase 10.2 — OBE-17 Safer Delete Operations

**Project:** OBE (ASP.NET Core MVC, .NET 8, EF Core 8.0.22, SQL Server)
**Branch:** `feature/database-setup` (based on HEAD `91ba233`)
**Date:** 2026-11-29
**Scope:** OBE-17: delete operations that can fail on foreign keys

---

## 1. Executive Summary

- I reviewed **6 delete paths**: five delete actions, plus the user/instructor case, which has no delete endpoint. Only **two** delete actions can be refused by a foreign key: `DeleteProgram` and `DeleteProgramGoal`. The other three only trigger cascades.
- Both actions now **check the blocking dependencies first** and return **HTTP 409** with a specific bilingual (English/Arabic) message. Before, they reached the database and returned a generic "could not be deleted" 409.
- The existing `TrySaveChanges` fallback is **kept**. A dependency added between the check and the save still gets a safe, generic 409, with details logged server-side only.
- **No FK behavior, cascade, schema or migration was changed.** Authorization and validation were not touched. HTTP status conventions are unchanged: 400 for an invalid id, 404 when the record is missing, 409 when the delete is refused, 200 on success.
- `dotnet build`: **Build succeeded, 0 warnings, 0 errors.**
- **M-3 passed against the isolated test database `OBE_Phase10_2_Test`** (§8.1). Deleting a program whose PLO is mapped only to a CLO of the same program returned **HTTP 200**. SQL Server cascaded through both paths and removed the mapping, so pre-check 2 is correctly scoped and needs no change. The other scenarios (M-1, M-2, M-4 to M-10) are **not yet run**. The original `OBE` database was not modified (§8.1).

## 2. Initial Findings (before this phase)

- Every delete action already rejected `id <= 0` (400), returned 404 for an unknown id, and wrapped `SaveChanges` in `InputValidation.TrySaveChanges`. A `DbUpdateException` was logged and mapped to `Conflict(DeleteFailedMessage)`. That message is generic: "other records depend on it or it was changed meanwhile."
- **No action checked dependencies before deleting.** A blocked delete cost a failed database round trip, and the user wasn't told *what* was blocking it.
- No database details reached the client: no SQL text, constraint names or exception messages. This was already handled in OBE-14/OBE-17.
- The client helper `showRequestError` (`Views/Shared/_Layout.cshtml:364-387`) shows the text of a non-HTML response for any status other than 401, 403 or 5xx. A plain-string 409 body therefore reaches the user unchanged, so **no view change is needed.**

## 3. Delete Operations Reviewed

| Entity | Action | Authorization | Can an FK block it? | Changed |
|---|---|---|---|---|
| Program | `ProgramController.DeleteProgram` | AdminOnly | **Yes**: users; PLO↔CLO mappings across programs | **Yes** |
| ProgramGoal (PLO) | `ProgramGoalController.DeleteProgramGoal` | AdminOnly | **Yes**: PLO↔CLO mappings | **Yes** |
| Course | `CourseController.DeleteCourse` | AdminOnly | No (all reachable FKs cascade) | No |
| CourseGoal (CLO) | `CourseGoalController.DeleteCourseGoal` | AdminOrInstructor (class level) | No (mappings cascade) | No |
| CollegeGoal | `CollegeGoalController.DeleteCollage` | AdminOnly | No (links cascade) | No |
| User / Instructor | — | — | `course_instructors.instructor_id` is NO ACTION, but **no delete endpoint exists** | No (nothing to change) |

## 4. FK Dependency Analysis

Sources: `Models/AppDbContext.cs` (EF mapping) and `Migrations/20261121224914_InitialCreate.cs` (database). The live FK actions of the local database were confirmed in Phase 10.1 for the join table only.

| # | FK (dependent → principal) | DB `ON DELETE` | EF delete behavior |
|---|---|---|---|
| 1 | `courses.program_id` → `programs` | CASCADE | Cascade |
| 2 | `program_goals.program_id` → `programs` | CASCADE | Cascade |
| 3 | **`users.program_id` → `programs`** | **NO ACTION** | ClientSetNull (default, nullable FK) |
| 4 | `course_goals.course_id` → `courses` | CASCADE | Cascade |
| 5 | `college_goal_program_goal.college_goal_id` → `college_goals` | CASCADE | Cascade |
| 6 | `college_goal_program_goal.program_goal_id` → `program_goals` | CASCADE | Cascade |
| 7 | `course_instructors.course_id` → `courses` | CASCADE | Cascade |
| 8 | **`course_instructors.instructor_id` → `users`** | **NO ACTION** | ClientSetNull |
| 9 | `program_goal_course_goal.course_goal_id` → `course_goals` | CASCADE | Cascade |
| 10 | **`program_goal_course_goal.program_goal_id` → `program_goals`** | **NO ACTION** | ClientSetNull |

**What each delete cascades to and what blocks it**

- **Program.** Cascades to courses (#1) and from there to CLOs (#4), course_instructors (#7) and the CLOs' mappings (#9). Also cascades to PLOs (#2) and from there to college-goal links (#6).
  - Blocked by **users** in the program (#3).
  - Blocked by **mappings of its PLOs** that the course cascade path does not reach (#10). These are mappings whose CLO belongs to a course of *another* program, a CLO with no course, or a course with no program.
- **ProgramGoal.** Cascades to college-goal links (#6). **Blocked by any PLO↔CLO mapping** (#10).
- **Course.** Cascades to CLOs (#4), their mappings (#9) and course_instructors (#7). No NO ACTION FK is reachable.
- **CourseGoal.** Cascades to mappings (#9). Nothing blocks it.
- **CollegeGoal.** Cascades to links (#5). Nothing blocks it.
- **User / Instructor.** Would be blocked by #8, but the application has no user delete action (`UserController` has only Register, Login, Logout and SetRole).

**EF ClientSetNull note.** For #3, #8 and #10 EF would set the FK to NULL on *tracked* dependents instead of letting the database refuse the delete. Both delete actions load only the principal (`Find`), and `Any(...)` queries do not track entities. The database's NO ACTION rule therefore applies, as the pre-checks assume.

## 5. Changes Implemented

### 5.1 `DeleteProgram` — `Controllers/ProgramController.cs:123-162`

| Field | Details |
|---|---|
| Entity | Program |
| Endpoint | `POST /Program/DeleteProgram` (`id`), AdminOnly |
| Pre-check 1 | `_db.Users.Any(u => u.ProgramId == id)` → `409 ProgramHasUsersMessage` (line 136) |
| Pre-check 2 | `_db.ProgramGoalCourseGoals.Any(m => m.ProgramGoal!.ProgramId == id && (m.CourseGoal == null \|\| m.CourseGoal.Course == null \|\| m.CourseGoal.Course.ProgramId != id))` → `409 ProgramHasCrossProgramMappingsMessage` (line 146) |
| Order | 400 invalid id → 404 not found → users check → mapping check → delete |
| Race handling | `TrySaveChanges` → `409 DeleteFailedMessage` is unchanged (line 154) |
| Queries added | Up to 2 `EXISTS` queries, only when the program exists |

The SQL generated by pre-check 2 was checked offline (`ToQueryString()`, no database connection):

```sql
... FROM program_goal_course_goal p
LEFT JOIN program_goals p0 ON p.program_goal_id = p0.id
LEFT JOIN course_goals c  ON p.course_goal_id = c.id
LEFT JOIN courses c0      ON c.course_id = c0.id
WHERE p0.program_id = @id
  AND (c.id IS NULL OR c0.id IS NULL OR c0.program_id <> @id OR c0.program_id IS NULL)
```

The query handles NULLs correctly. A mapping with no PLO is excluded, because it doesn't reference this program. A mapping whose CLO, course or course program is missing counts as a blocker, because the cascade won't remove it.

### 5.2 `DeleteProgramGoal` — `Controllers/ProgramGoalController.cs:120-146`

| Field | Details |
|---|---|
| Entity | ProgramGoal (PLO) |
| Endpoint | `POST /ProgramGoal/DeleteProgramGoal` (`id`), AdminOnly |
| Pre-check | `_db.ProgramGoalCourseGoals.Any(m => m.ProgramGoalId == id)` → `409 ProgramGoalHasMappingsMessage` (line 134) |
| Order | 400 invalid id → 404 not found → mapping check → delete |
| Race handling | `TrySaveChanges` → `409 DeleteFailedMessage` is unchanged (line 141) |
| Queries added | 1 `EXISTS` query on the indexed FK column |

### 5.3 Messages — `Validation/InputValidation.cs`

Three new bilingual constants follow the existing `DeleteFailedMessage` pattern: `ProgramHasUsersMessage`, `ProgramHasCrossProgramMappingsMessage` and `ProgramGoalHasMappingsMessage`. Each names the blocking records and what has to happen first. None contains table names, constraint names, SQL or exception text.

### 5.4 Review correction made in this pass

The comment on pre-check 2 originally stated as fact that SQL Server removes **same-program** mappings through the second cascade path. That is the expected behavior, but it has not been verified at runtime. I reworded the comment to say so and to point to the 409 fallback. This is a comment-only change.

**Update after M-3 (§8.1):** M-3 verified the behavior on SQL Server 17. A same-program mapping is removed by the course cascade path in the same `DELETE` statement, and it does not block the delete. The comment in `ProgramController.cs` (above pre-check 2) was then updated in a separate, comment-only edit to match. It now says the same-program mapping "is removed by that path in the same DELETE statement, so it does not block the delete", and cites test M-3 (this report, section 8.1): the delete returned 200, and the program, course, CLO, PLO and mapping were all removed. No executable code changed.

### 5.5 Not changed, by design

- `DeleteCourse`, `DeleteCourseGoal`, `DeleteCollage`: no NO ACTION FK is reachable, so a pre-check would only add a query. The generic fallback still covers concurrency, for example a row deleted by someone else between `Find` and `SaveChanges`.
- Instructor delete: no endpoint exists. Adding one is out of scope.
- Synchronous `Any` instead of `AnyAsync`: every action in these controllers is synchronous, as are the existing checks such as `_db.ProgramGoals.Any(...)`. Making the actions async would change more than needed. The generated `EXISTS` SQL is the same either way.

## 6. Before vs After Behavior

| Scenario | Before | After |
|---|---|---|
| Delete a program with users | DB refusal → 409 generic "could not be deleted…" | **409 "users are still registered under it…"**, no DB write attempted |
| Delete a program whose PLO is mapped to a CLO in another program | DB refusal → 409 generic | **409 "…mapped to course goals (CLOs) of courses outside this program…"** |
| Delete a program with only same-program mappings | Expected 200 (cascade) | Unchanged: **200, verified by M-3** (§8.1) |
| Delete a PLO mapped to any CLO | DB refusal → 409 generic | **409 "…still mapped to one or more course goals (CLOs)…"** |
| Dependency added after the pre-check (race) | 409 generic | 409 generic (unchanged) |
| `id <= 0` / unknown id | 400 / 404 | 400 / 404 (unchanged) |
| Non-admin caller | 403 (policy) | 403 (unchanged) |
| Course / CLO / College Goal delete | 200 (cascades) | Unchanged |

## 7. Build Results

`dotnet build` (in `OBE/`, output to the git-ignored `bin/` and `obj/`):

```
Build succeeded.
    0 Warning(s)
    0 Error(s)
```

The baseline before the changes was also 0 warnings and 0 errors. There is no test project in the repository, so no automated tests were run.

## 8. Manual Testing Required

Run these against a **separate test database**, never production. Seed: programs P1 and P2; a user U in P1; course C1 in P1 and C2 in P2; CLO L1 in C1 and L2 in C2; PLOs X and Y in P1. Mapping rows must be inserted directly into the test database, because the application has no screen for them.

| ID | Steps | Expected |
|---|---|---|
| M-1 | Delete P1 while U exists | 409 with the users message; P1 and all children still present |
| M-2 | Move U out of P1, map Y↔L2 (cross-program), delete P1 | 409 with the cross-program message; nothing deleted |
| M-3 | Map X↔L1 only (same program), no users, delete P1 | 200 is expected (P1, C1, L1, X, Y and the mapping removed). **Result: PASS, 200, all rows removed (§8.1).** |
| M-4 | Delete P2 when it has no users and its CLO L2 is mapped from P1's PLO Y | 200; the mapping is removed by cascade and Y is untouched |
| M-5 | Delete PLO X while it is mapped | 409 with the PLO message; X still present |
| M-6 | Delete an unmapped PLO that has a College Goal link | 200; the link is removed, the College Goal remains |
| M-7 | Race: open two sessions, pass the pre-check, add a user to P1 before the save (e.g. with a breakpoint) | 409 generic message; the error is logged server-side; no SQL text in the response |
| M-8 | Check the browser alert for each 409 | Shows "Failed to delete: <message>" in English and Arabic |
| M-9 | Non-admin (Instructor) POSTs to either delete | 403, unchanged |
| M-10 | Delete a course, a CLO and a College Goal | 200, cascades as before |

Status: **M-3 run and passed** (§8.1). M-1, M-2 and M-4 to M-10 **not yet run**.

### 8.1 M-3 result — same-program cascade (2026-11-29)

**Outcome: PASS.** SQL Server accepted the delete and cascaded it to every dependent row, including the PLO↔CLO mapping.

**Evidence base.** No log files were written. Every value below comes from the command output recorded during the test session on 2026-11-29, and from the test files kept outside the repo (`schema.sql`, `apply.sql`, and the runner `Program.cs` / `runner.csproj` in the session scratchpad). Items that this evidence does not establish are marked **Not verified**.

**Preflight (all read-only, before anything was created)**

| Check | Recorded result | Status |
|---|---|---|
| Server identity | `@@SERVERNAME` = `DESKTOP-JB6SO1P`; `SERVERPROPERTY('InstanceName')` = NULL (default instance), reached as `localhost` | Verified |
| Edition / version | `Standard Developer Edition (64-bit)`, ProductVersion `17.0.1000.7` | Verified |
| Authentication | Windows integrated (`sqlcmd -E`); the login is the local Windows account (name omitted). No SQL login or password used | Verified |
| Permissions | The login is a member of `dbcreator` and `sysadmin` | Verified |
| Databases on the instance | `master`, `tempdb`, `model`, `msdb`, `OBE` (created 2026-11-22 01:50:55). No others | Verified |
| `OBE_Phase10_2_Test` | `DB_ID('OBE_Phase10_2_Test') IS NULL`, so it **did not exist** | Verified |
| EF tooling | `dotnet-ef` 8.0.22 (matches EF Core 8.0.22) | Verified |
| DbContext connection source | `AppDbContext` has no `OnConfiguring`, so it uses only the options it is given | Verified (code search) |
| App connection string | Not used, and its value was not displayed. The `dotnet ef migrations script` step starts the app's host, which loads `appsettings.json`. For that process the connection string was overridden by `ConnectionStrings__MvcTest`, set to a connection for the test database | Verified (override); the config file was loaded by the tool |
| Database context of the first preflight query | That `sqlcmd` call had no `-d`, so it ran in the login's default database. It queried only server-level catalogs (`sys.databases`, `SERVERPROPERTY`, role checks) and read no `OBE` tables | **Not verified** which database was the default |

**Environment**

| Item | Value |
|---|---|
| Server | `localhost`: default instance `DESKTOP-JB6SO1P`, SQL Server `17.0.1000.7` Standard Developer Edition (64-bit) |
| Authentication | Windows integrated. No stored credential was used |
| Test database | **`OBE_Phase10_2_Test`**. Created 2026-11-29 22:02:37 from `master`, with a guard that raises an error and stops if it already exists (`sqlcmd` exit code 0). It was never dropped or recreated |
| Schema | The existing migration `20261121224914_InitialCreate`, exported offline with `dotnet ef migrations script` and run only with `sqlcmd -d OBE_Phase10_2_Test`, behind a `DB_NAME()` guard. The first attempt failed on `QUOTED_IDENTIFIER` (a `sqlcmd` default) and its transaction rolled back. The re-run with `-I` succeeded |
| Schema check | `__EFMigrationsHistory` = `InitialCreate`; 10 tables; all 10 FKs match §4, including `program_goal_course_goal.program_goal_id` = NO ACTION |
| Schema state after the failed first attempt | 1 table (`__EFMigrationsHistory`, created before the migration transaction by an `IF OBJECT_ID(...) IS NULL` guard), `@@TRANCOUNT` = 0, so the re-run was safe |

**Seed data:** `P1` (program), `C1` in P1, `CLO1` in C1, `PLO1` in P1, and one mapping `PLO1↔CLO1`. No users and no cross-program mappings. All five rows received id 1. Seeding was refused if the test database already held any program, user or mapping.

**Execution**
- A scratch console app (outside the repo) instantiated the real `ProgramController` with a fresh, empty `AppDbContext` on the test database and called `DeleteProgram(P1)`.
- `DB_NAME()` was checked before seeding, before the delete and after the delete. Each check returned `OBE_Phase10_2_Test`. The app would have aborted on any other name.
- Checked before the delete: the same-program mapping is present (1), cross-program mappings = 0, users in P1 = 0, tracked entities = 0.

**Observed**

| Step | Result |
|---|---|
| Pre-check 1 (users) | `EXISTS` → false, so the delete was not blocked |
| Pre-check 2 (cross-program mappings) | `EXISTS` → false, so the delete was not blocked |
| SQL issued by EF | One statement: `DELETE FROM [programs] OUTPUT 1 WHERE [id] = @p0` |
| SQL Server | Accepted it. No `DbUpdateException`: the controller's logger wrote to the console and recorded no error |
| Action result | `OkObjectResult`, **HTTP 200**, body `{"message":"Deleted"}` |
| Rows after the delete | Fresh context, `DB_NAME()` = `OBE_Phase10_2_Test`: program 0, course 0, CLO 0, PLO 0, mapping 0; totals in all five tables 0; users 0 |
| Runner exit code | 0 (no abort guard fired) |

**Cascade behavior.**
- **Verified (observed):** a single `DELETE FROM [programs]` statement succeeded, and afterwards the course, CLO, PLO and mapping rows were all gone. The FK definitions recorded in the schema check mean these rows can only have been removed by the cascades:
  - `programs → courses → course_goals → program_goal_course_goal` (all CASCADE)
  - `programs → program_goals` (CASCADE)
- **Verified:** the NO ACTION FK `program_goal_course_goal.program_goal_id` did not block the delete when the mapping's CLO belonged to the same program. Pre-check 2 is therefore correctly scoped: it blocks only mappings the cascade cannot reach.
- **Not verified (inferred):** the order in which SQL Server applies the cascades and the NO ACTION check inside the statement. No execution plan was captured. The outcome is consistent with the NO ACTION check being evaluated after the cascades.

**Limits of this test**
- The action was called directly, not over HTTP. The `AdminOnly` policy and antiforgery filters were therefore not exercised. Neither changed in this phase (M-9 covers authorization).
- Only M-3 was run.
- The test database `OBE_Phase10_2_Test` was **left in place** (dropping is not allowed). It holds the schema and no rows.

**Original database (`OBE`)**

| Statement | Status |
|---|---|
| No command in the test targeted `OBE` by name. Database creation used `-d master`. Schema, seeding, the delete and the verification used `-d OBE_Phase10_2_Test` or the runner's hardcoded `Database=OBE_Phase10_2_Test` | Verified |
| Every step that wrote data was preceded by a `DB_NAME()` check that returned `OBE_Phase10_2_Test` (the `apply.sql` guard, and the runner guards before seeding and before the delete) | Verified |
| No `OBE` data was modified. No write statement ran against it, and `OBE` was not used as a target or copied from | Verified |
| A planned read-only check that would have connected to `OBE` was blocked by the permission system before it ran. It was removed from the procedure and did not run | Verified |
| No session connected to `OBE` at all | **Not verified** for the first preflight query only. It ran in the login's default database, which was not checked (it read server-level catalogs only, no `OBE` tables) |

## 9. Known Limitations

- **No in-app way to resolve the blockers.** The application has no screen to move a user to another program or to remove a PLO↔CLO mapping. Nothing in the controllers writes `program_goal_course_goal`. The messages name the blocker accurately, but an administrator currently has to resolve it outside these screens. A management UI would be a separate feature.
- ~~Same-program cascade behavior (M-3) is unverified.~~ **Resolved:** verified by M-3 (§8.1). The `ProgramController.cs` comment now cites this result (see §5.4).
- `DeleteCourseGoal` is allowed for Instructors. That rule is unchanged here; whether it is intended belongs in an authorization review, not OBE-17.

## 10. Files Changed

| File | Change |
|---|---|
| `Outcome-Based-Education-OBE-system-main/OBE/Controllers/ProgramController.cs` | Two dependency pre-checks in `DeleteProgram`; comments |
| `Outcome-Based-Education-OBE-system-main/OBE/Controllers/ProgramGoalController.cs` | One dependency pre-check in `DeleteProgramGoal`; comments |
| `Outcome-Based-Education-OBE-system-main/OBE/Validation/InputValidation.cs` | Three blocked-delete message constants |
| `PHASE_10_2_SAFER_DELETE_REPORT.md` | This report (new) |

No views, models, `AppDbContext`, migrations or other controllers were changed.

## 11. Safety Confirmation

- FK delete behaviors, cascades and the database schema: **not changed.**
- Migrations: **none created.** The existing `InitialCreate` migration was applied **only** to the isolated test database `OBE_Phase10_2_Test`, as an offline-generated SQL script (§8.1).
- Original `OBE` database: **not modified, not targeted and no tables read** in this phase. Whether the first M-3 preflight query's default database was `OBE` is **not verified**; that query read server-level catalogs only (§8.1).
- Test database `OBE_Phase10_2_Test`: created and used for M-3 only (schema, seed rows, one program delete). It was **not dropped**. It now holds the schema and no rows.
- The earlier SQL check used `ToQueryString()` with a placeholder connection string that is never opened.
- Authorization attributes and input validation: **unchanged.**
- No credentials or connection strings appear in the code changes or in this report.
- Git: at the time of writing, the Phase 10.2 changes (the three source files and this report) were prepared as a single commit on `feature/database-setup`. **Nothing was pushed.** Phase 10.3 was not started.
