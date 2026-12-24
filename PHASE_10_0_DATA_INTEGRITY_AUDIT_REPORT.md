# Phase 10.0 — Data Integrity Audit Report (Read-Only)

**Project:** OBE (ASP.NET Core MVC, .NET 8, EF Core 8.0.22, SQL Server)
**Branch:** `feature/database-setup` (HEAD `4c12f15`)
**Date:** 2026-11-29
**Scope:** OBE-07, OBE-08, OBE-16, OBE-17, OBE-19 from `PROJECT_AUDIT.md`
**Mode:** Audit only. No code, schema or data was changed (see §9).

---

## 1. Executive Summary

`PROJECT_AUDIT.md` was written against an older version of the code. Earlier phases (1–9) changed several of the areas under investigation, so each issue was checked against the **current** code, not the original audit text.

| Issue | Original claim | Current status | Severity now |
|---|---|---|---|
| OBE-07 | Editing a Program Goal wipes both descriptions | **Resolved in code.** Not reproducible by static analysis. Runtime confirmation still recommended. | Low (verify only) |
| OBE-08 | College Goal stores a Program ID in the ProgramGoal FK | **Resolved in code** for new writes. **Potential legacy data corruption** in rows written before the fix. | Medium (data remediation) |
| OBE-16 | Editing a goal does not save its changed relationship | **College Goal: resolved.** Course Goal: never affected. **Program Goal: confirmed, server still ignores `ProgramId`.** It is now mitigated in the UI (dropdown disabled on edit). | Low–Medium (product decision) |
| OBE-19 | Marks lose decimal precision | **Confirmed.** Column is `decimal(18,0)` in the model, snapshot and migration. Fractional marks cannot be stored. | Medium |
| OBE-17 | Deletes may fail on FK relationships | **Confirmed at schema level.** 3 of 10 FKs are `NO ACTION`. Failures are now caught and returned as HTTP 409 instead of 500. `DeleteProgram` is effectively blocked for any program that has users. The actual live-DB constraints are **unverified**. | Medium |

**What still needs a fix:** OBE-19 (schema migration), OBE-17 (clear behavior and messages for blocked deletes), OBE-08 legacy data (audit and remediation), and a product decision on OBE-16 for Program Goals.

---

## 2. Method

- I read every model, controller, input DTO and validation helper, the five CRUD views and their inline JavaScript, `AppDbContext`, the `InitialCreate` migration and `AppDbContextModelSnapshot`.
- I traced each data flow: form field → `FormData` key → action parameter / DTO property → entity property → EF mapping → migration column and constraint.
- I ran `dotnet build` (output to the git-ignored `bin/` and `obj/` folders): **Build succeeded, 0 warnings, 0 errors.**
- **I made no database connection.** The connection string lives in User Secrets or environment variables. Reading it, even only to run metadata queries, would have meant handling a credential, so I skipped it (see §8).

---

## 3. Detailed Analysis

### 3.1 OBE-07 — Program Goal descriptions erased on edit

| Field | Details |
|---|---|
| Issue ID | OBE-07 |
| Status | **Resolved (static analysis).** The original defect is no longer present. Runtime confirmation is recommended. |
| Files examined | `OBE/Controllers/ProgramGoalController.cs:77-117`; `OBE/Views/ProgramGoal/GetProgramGoals.cshtml:531-540, 551-559, 589-599, 612-658`; `OBE/Models/ProgramGoal.cs`; `OBE/Models/AppDbContext.cs` (`ProgramGoal` mapping) |
| Root cause (original) | The action parameters were misspelled `DescrptionAr` / `DescrptionEn`, so model binding never filled them. They stayed `null` and were written over the stored values. |
| Current behavior | **Form → payload:** the textareas `#DescriptionEn` / `#DescriptionAr` are read and appended as `DescriptionEn` / `DescriptionAr` (view lines 619-620, 640-641). **Binding:** the action signature is `EditProgramGoal(int id, string code, string TitleEn, string TitleAr, string DescriptionAr, string DescriptionEn)` (line 77). The names now match; form binding is case-insensitive anyway. **Guard:** lines 87-90 reject null or whitespace values for every field *before* the entity is loaded, so a missing field returns 400 and never reaches the update. **Update:** lines 102-106 assign to the tracked entity from `Find(id)`, and `SaveChanges` persists only the changed columns (`DbSet.Update()` is no longer used). **Pre-fill:** the edit modal fills both textareas from the serialized model (lines 597-598), so the user edits the current values rather than blank fields. |
| Residual observations | (a) Legacy rows with a `NULL` description open with an empty textarea, and the client and server both require it before saving. That is intended and safe. (b) The values are not trimmed. This is cosmetic, not data loss. |
| Impact | None in the current code. Before the fix, every edit silently deleted both descriptions. **Descriptions lost that way cannot be recovered from the application.** Only a database backup made before the fix would have them. |
| Recommended fix | No code change. Optionally run a read-only count of `program_goals` rows with `NULL`/empty descriptions to measure past data loss. |
| Migration required | No |
| Risk | Low |
| Verification tests | T7-1: edit only the Title. Both descriptions in the DB are unchanged. T7-2: edit only `DescriptionAr`. `DescriptionEn` is unchanged and `DescriptionAr` is updated. T7-3: POST without `DescriptionEn` → 400, row unchanged. T7-4: POST with whitespace-only `DescriptionAr` → 400, row unchanged. T7-5: Arabic text with diacritics round-trips byte-for-byte (`nvarchar(max)`). T7-6: an edit with no real change does not bump `UpdatedAt`. |

---

### 3.2 OBE-08 — College Goal relationship (Program vs ProgramGoal)

| Field | Details |
|---|---|
| Issue ID | OBE-08 |
| Status | **Resolved in code** for new writes. **Potential defect in existing data:** rows created before the fix may point to the wrong Program Goal. |
| Files examined | `OBE/Controllers/CollegeGoalController.cs:38-52, 57-104, 108-162`; `OBE/Views/CollegeGoal/GetAllCollage.cshtml:106-120, 174-202, 278-283, 300-330`; `OBE/Models/CollegeGoalProgramGoal.cs`; `OBE/Models/AppDbContext.cs:69-89`; `OBE/Migrations/20261121224914_InitialCreate.cs:155-177` |
| Structural truth (from schema) | `college_goal_program_goal` is a join table with `college_goal_id → college_goals.id` (Cascade) and `program_goal_id → program_goals.id` (Cascade), per `AppDbContext.cs:79-87` and `InitialCreate.cs:165-176`. **No FK points from a college goal to `programs`.** The intended relationship is therefore College Goal ⇄ Program Goal (many-to-many). The link to a Program is derived through `ProgramGoal.ProgramId`. |
| End-to-end trace (current) | **Dropdown:** `<select id="programGoalId">` is filled from `ViewBag.ProgramGoals`, which is a `ProgramGoal` list including `Program` (controller line 50). Each option has `value="@pg.Id"` (a `program_goals.id`), and the label is `Program — Code: Title` (view lines 110-118). **Submitted:** `formData.append('programGoalId', …)` (view line 317). **Bound:** `CreateCollage(CollegeGoalInput college, int programGoalId)` and `UpdateCollage(CollegeGoalInput college, int? programGoalId)`. **Validated:** `_db.ProgramGoals.Any(pg => pg.Id == programGoalId)` (lines 70, 121). **Stored:** `CollegeGoalProgramGoal.ProgramGoalId = programGoalId` (lines 90-94, 140-144). **Referenced entity:** `program_goals`. Display, submitted ID, FK and referenced entity now all agree. |
| Root cause (original) | The dropdown listed `ViewBag.Programs` (`programs.id`), and the controller wrote that value into `program_goal_id`. |
| Legacy-data concern | Any `college_goal_program_goal` row written before the fix holds a **Program ID** in `program_goal_id`. If a Program Goal with the same number existed, the insert succeeded and the row now links to an **unrelated PLO**. The FK cannot detect this because the value is a valid `program_goals.id`. In the UI those goals show the wrong program name and appear under the wrong program filter (view lines 178-191). Static analysis cannot tell which rows are affected. |
| Impact | New data is correct. Old links may silently attach College Goals to the wrong PLO or program, which distorts OBE mapping and reports. |
| Recommended fix | No code change for new writes. For legacy data: (1) run a **read-only** report on a backup or test copy listing each link with its college goal, PLO code and title, and the PLO's program, for a human to review; (2) correct the wrong links with a reviewed, transactional script in a later phase. **Do not auto-correct:** a Program ID and a valid ProgramGoal ID cannot be told apart programmatically. |
| Migration required | No (schema is correct). A data fix script may be needed. |
| Risk | Medium (data correctness; any fix needs human review) |
| Verification tests | T8-1: the dropdown option values equal `program_goals.id` (inspect the DOM against the DB). T8-2: create a college goal with PLO X. The stored `program_goal_id` = X, and the table shows PLO X's program. T8-3: POST a `programGoalId` that is a valid Program ID but not a ProgramGoal ID → 400 "Invalid Program Goal ID". T8-4: POST `programGoalId=0` or missing on create → 400. T8-5: the program filter shows the goal only under PLO X's program. T8-6 (data audit): list the links whose PLO's program does not match what the business expects. |

---

### 3.3 OBE-16 — Relationship changes not persisted on edit

The original issue covered two edit paths. I checked all three goal-edit paths:

| Path | Relationship | Current behavior | Status |
|---|---|---|---|
| College Goal → Program Goal | `college_goal_program_goal` | Persisted (see trace below) | **Resolved** |
| Course Goal → Course | `course_goals.course_id` | `existingCourseGoal.CourseId = courseGoal.CourseId` (`CourseGoalController.cs:99`) after validation (line 35) | **Not affected** |
| Program Goal → Program | `program_goals.program_id` | **The server ignores it.** `EditProgramGoal` has no `programId` parameter (`ProgramGoalController.cs:77`), but the view still appends `ProgramId` (view line 636). The UI disables the dropdown on edit and shows a note (view lines 517-518, 579-580). | **Confirmed by design, mitigated in the UI** |

| Field | Details |
|---|---|
| Issue ID | OBE-16 |
| Status | **College Goal: Resolved. Course Goal: Not affected. Program Goal: Confirmed.** The server cannot change a PLO's program. The UI now blocks the change and says so, so users are no longer misled. |
| Files examined | `OBE/Controllers/CollegeGoalController.cs:108-162`; `OBE/Controllers/ProgramGoalController.cs:77-117`; `OBE/Controllers/CourseGoalController.cs:80-110`; `OBE/Views/ProgramGoal/GetProgramGoals.cshtml:506-518, 575-599, 612-651`; `OBE/Views/CollegeGoal/GetAllCollage.cshtml:193-201, 278-283, 300-330`; `OBE/Validation/EntityTimestamps.cs` |
| College Goal trace | The modal pre-selects `goal.currentProgramGoalId`, which is the first linked ProgramGoal ID (view lines 194-201, 281-282). The posted `programGoalId` is validated (line 121). The goal is loaded **with** `Include(c => c.CollegeGoalProgramGoals)` (line 125), so the links are tracked. If the posted ID differs from every existing link and there is exactly one link, `RemoveRange` marks the old link Deleted and a new link is added to the tracked collection (lines 132-146). `SaveChanges` issues a DELETE and an INSERT. `linkChanged` bumps `UpdatedAt` (line 153). If the goal has more than one link, the edit returns 400 instead of silently dropping links (lines 135-138). |
| Program Goal root cause | The action signature has no `programId` parameter, and no assignment to `ProgramId` exists. This was kept on purpose and only the UI was changed. |
| Why changing a PLO's program is not a trivial fix | Moving a PLO to another program leaves (a) College Goal links showing the new program and (b) `program_goal_course_goal` mappings to CLOs of courses in the **old** program, which is a cross-program mapping. It also changes cascade scope: deleting the old program would no longer remove that PLO. This is a business-rule decision, not a binding bug. |
| Impact | Low. Users cannot reassign a PLO to another program, but the UI now says so. They can delete it and create it again, which loses its mappings. |
| Recommended fix | **Option A (smallest, recommended):** keep the current behavior and stop sending the ignored `ProgramId` on edit, purely for clarity. **Option B:** if the business requires reassignment, add `int programId` to `EditProgramGoal`, validate it as `CreateProgramGoal` does, and assign it only when the PLO has no CLO mappings (or after explicit confirmation). Then enable the dropdown on edit. Decide with the product owner first. |
| Migration required | No |
| Risk | Option A: Low. Option B: Medium (mapping consistency). |
| Verification tests | T16-1: change a College Goal's PLO from X to Y. The DB has exactly one link with `program_goal_id = Y`, and the X link is gone. T16-2: re-save a College Goal without changing the PLO. No link rows change and `UpdatedAt` is unchanged. T16-3: a College Goal with two links where the PLO is changed → 400 and both links remain. T16-4: `UpdateCollage` without `programGoalId` → the links are unchanged. T16-5: change a Course Goal's course. `course_id` is updated. T16-6: crafted POST to `EditProgramGoal` with a different `ProgramId` → `program_id` is unchanged (documents the current contract). T16-7: the edit modal shows the PLO's current program, disabled. |

---

### 3.4 OBE-19 — Mark precision

| Field | Details |
|---|---|
| Issue ID | OBE-19 |
| Status | **Confirmed** (precision loss). The original "empty mark becomes 0" sub-issue is **resolved**. |
| Files examined | `OBE/Models/Course.cs` (`decimal? Mark`); `OBE/Models/AppDbContext.cs:104-106`; `OBE/Migrations/20261121224914_InitialCreate.cs:63`; `OBE/Migrations/AppDbContextModelSnapshot.cs:128-129`; `OBE/Controllers/CourseController.cs:22-45, 54-117`; `OBE/Validation/InputValidation.cs:19-33`; `OBE/Views/Course/GetAllCourse.cshtml:137-138, 213-221, 288-303`; `OBE/Program.cs` |
| Model / config | The property is `decimal?` (nullable) and the column is `HasColumnType("decimal(18, 0)")`. The migration creates `mark decimal(18,0) NULL`, and the snapshot matches. **Scale = 0: no fractional digits can be stored.** |
| Data flow | `<input type="number" id="Mark">` has no `step`, so the default step is 1 and the browser marks `87.5` as a step mismatch. The value is read via JavaScript and posted through `FormData` (line 303), so it is **still sent**. The action binds it as `decimal? Mark`, which now keeps the fraction (`87.5m`). `IsValidMark` checks only that the value is present and `< 10^18`. EF sends the parameter typed as `decimal(18,0)`, so the fraction is dropped before or at storage. Whether SqlClient/SQL Server **rounds** (88) or **truncates** (87) must be confirmed at runtime; the fractional part is lost in either case. |
| Root cause | The column type `decimal(18, 0)` was scaffolded from the original database. |
| Additional observations | (a) **No range rule:** negative marks and marks above 100 are accepted (the comment at `InputValidation.cs:32` acknowledges this). (b) **Culture binding (unverified):** form values bind with the server's current culture, and `Program.cs` configures no `RequestLocalization`. On a host whose culture uses a decimal separator other than `.`, `"87.5"` might fail to bind (→ null → 400). This needs runtime testing on the target host. (c) The response to `EditCourse` returns the tracked entity, which still holds `87.5` in memory, so the client may briefly display a value that differs from the stored one until the page reloads. |
| Impact | A mark of 87.5 is saved as 87 or 88. Values near the 50 pass threshold (e.g. 49.5) may flip between pass and fail. **Fractions already rounded away cannot be recovered.** |
| Recommended fix | 1) Change the column to a scaled type. `decimal(5,2)` fits 0–100.00 with two decimals, but **narrowing** the integer digits from 18 to 3 makes the `ALTER` fail if any stored value is ≥ 1000. Choose it only after a read-only pre-check (`SELECT MIN(mark), MAX(mark) FROM courses`). A safe superset is `decimal(18,2)` (16 integer digits), and `decimal(20,2)` is fully lossless. 2) Update `MarkColumnLimit` in `InputValidation` to match the new precision. 3) Add `step="0.01"` (and `min`/`max` once a range is agreed) to the input. 4) Optionally add a 0–100 range check (a business decision). Do not rewrite existing marks. |
| Migration required | **Yes.** `AlterColumn<decimal>` on `courses.mark`, generated after changing `HasColumnType` (or `HasPrecision(p, 2)`). |
| Risk | Medium. Widening the scale is non-destructive. Narrowing the integer digits can fail the migration (the whole `ALTER` rolls back, no partial loss). Run it on a backup or test copy first. |
| Verification tests | T19-1 (before the fix, test DB): save 87.5 → the stored value is 87 or 88 (documents rounding vs truncation). T19-2 (after): 87.5, 87.25 and 0.01 round-trip exactly. T19-3: an empty mark → 400 and nothing stored. T19-4: non-numeric `"abc"` → 400. T19-5: an existing integer mark is unchanged after the migration (compare a checksum before and after). T19-6: the pass/fail colors for 49.99 and 50.00. T19-7: run on a host with an Arabic or European culture and confirm that `87.5` binds. T19-8: before the migration, confirm that `MAX(ABS(mark))` fits the new precision. |

---

### 3.5 OBE-17 — Delete behavior and FK relationships

#### 3.5.1 FK inventory (from `AppDbContext` and the `InitialCreate` migration)

| # | Dependent.column → Principal | EF config | DB action (migration) | Config refs |
|---|---|---|---|---|
| 1 | `college_goal_program_goal.college_goal_id` → `college_goals` | Cascade | CASCADE | `AppDbContext.cs:81-82`; `InitialCreate.cs:165-170` |
| 2 | `college_goal_program_goal.program_goal_id` → `program_goals` | Cascade | CASCADE | `:86-87`; `:171-176` |
| 3 | `courses.program_id` → `programs` | Cascade | CASCADE | `:119-120`; `:68-73` |
| 4 | `course_goals.course_id` → `courses` | Cascade | CASCADE | `:145-146`; `:144-149` |
| 5 | `course_instructors.course_id` → `courses` | Cascade | CASCADE | `:167-168`; `:193-198` |
| 6 | `course_instructors.instructor_id` → `users` | *(none)* = **ClientSetNull** | **NO ACTION** | `:172`; `:199-203` |
| 7 | `program_goals.program_id` → `programs` | Cascade | CASCADE | `:230-231`; `:94-99` |
| 8 | `program_goal_course_goal.course_goal_id` → `course_goals` | Cascade | CASCADE | `:252-253`; `:220-225` |
| 9 | `program_goal_course_goal.program_goal_id` → `program_goals` | *(none)* = **ClientSetNull** | **NO ACTION** | `:257`; `:226-230` |
| 10 | `users.program_id` → `programs` | *(none)* = **ClientSetNull** | **NO ACTION** | `:298`; `:121-125` |

No relationship uses `Restrict` or database-level `SET NULL`. **ClientSetNull** means EF sets the FK to null **only on dependents already tracked** in the context. Otherwise the DB's `NO ACTION` applies and the delete fails.

The three non-cascading FKs (#6, #9, #10) look deliberate: they avoid SQL Server's "multiple cascade paths" error (Msg 1785). For example, `programs → program_goals → program_goal_course_goal` and `programs → courses → course_goals → program_goal_course_goal` both reach the same table.

#### 3.5.2 Delete endpoint behavior

All delete actions load only the principal (`Find(id)`), call `Remove`, and go through `InputValidation.TrySaveChanges`. That helper catches `DbUpdateException`, logs it server-side and returns **409** with a generic bilingual message. Dependents are never loaded, so ClientSetNull never applies and the outcome is decided by the database.

| Endpoint | DB cascade effect | Can be blocked by | Outcome |
|---|---|---|---|
| `ProgramController.DeleteProgram` (`:123-145`) | Deletes the program's courses, their CLOs, CLO↔PLO mappings (via #8) and instructor assignments (via #5), the program's PLOs and their College-Goal links (via #2). College Goals themselves remain, possibly with no links ("No Programs"). | **#10: any user with `program_id` = this program.** `Register` requires a valid `programId` (`UserController.cs:50`), so **every registered user has a program, and any program with users cannot be deleted.** Also #9: a mapping from this program's PLO to a CLO of a **different** program's course is not removed by cascade (that CLO survives), so NO ACTION fires at the end of the statement. | 409 if blocked. Otherwise a **large silent cascade** removes many rows. |
| `ProgramGoalController.DeleteProgramGoal` (`:120-140`) | Deletes College-Goal links (#2). | **#9: any CLO mapping to this PLO.** | 409 if mapped. |
| `CourseController.DeleteCourse` (`:120-139`) | Deletes CLOs, their mappings and instructor assignments. | None | Succeeds. |
| `CourseGoalController.DeleteCourseGoal` (`:112-132`) | Deletes mappings (#8). | None | Succeeds. |
| `CollegeGoalController.DeleteCollage` | Deletes links (#1). | None | Succeeds. |
| User delete | — | #6 would block it if instructor assignments exist. | **No delete endpoint exists.** |

**Note:** no controller currently creates `program_goal_course_goal` or `course_instructors` rows. Blocking via #6 and #9 is only possible with seeded or manually inserted data, whereas #10 affects every normal installation.

| Field | Details |
|---|---|
| Issue ID | OBE-17 |
| Status | **Confirmed at the code/schema level** (migration and model). The original unhandled 500 is **resolved** (now 409). **Unverified against the live database**: the constraint names (`FK__users__program_i__45F365D3`, …) are SQL Server auto-generated names, so the schema was probably scaffolded from an existing database. That database's actual `delete_referential_action` may differ from the migration. |
| Files examined | `OBE/Models/AppDbContext.cs`; `OBE/Migrations/20261121224914_InitialCreate.cs`; `OBE/Migrations/AppDbContextModelSnapshot.cs`; all five controllers' delete actions; `OBE/Validation/InputValidation.cs:14-49`; `OBE/Controllers/UserController.cs:30-60` |
| Root cause | The three FKs above are `NO ACTION` in the DB, and the delete actions neither check for dependents nor explain what blocks the delete. The generic 409 message does not tell the admin *what* to remove first. |
| Impact | (1) Programs with users cannot be deleted, and the admin only sees a generic "depends on other records" message. (2) PLOs mapped to CLOs cannot be deleted. (3) Successful Program deletes can wipe a large amount of academic data in one click, with no confirmation of the scope. |
| Recommended fix (smallest, no schema change) | In `DeleteProgram`, check `_db.Users.Any(u => u.ProgramId == id)` (and PLO→foreign-CLO mappings) before `Remove`. In `DeleteProgramGoal`, check `_db.ProgramGoalCourseGoals.Any(m => m.ProgramGoalId == id)`. Return a 409 that names the blocker (e.g. "N users are assigned to this program"). Keep the existing `TrySaveChanges` as the safety net. Optionally show the cascade scope in the confirm dialog. **Avoid** switching #9 to Cascade (Msg 1785, multiple cascade paths, and the migration would fail). Switching #10 to `SET NULL` is possible but silently unassigns users; it needs a product decision and a test-DB trial. |
| Migration required | No for the recommended fix. Yes, and uncertain whether SQL Server accepts it, if the delete behaviors are changed. |
| Risk | Pre-checks: Low. Changing FK actions: High (silent cascades or unassigned users; possible migration failure). |
| Verification tests | See §6.2 (test DB only). |

---

## 4. Dependencies Between Issues

- **OBE-08 → OBE-16:** College Goal link editing (OBE-16) is only correct because OBE-08 made the posted ID a ProgramGoal ID. Any OBE-08 legacy-data fix must keep the "single link per edit" rule in `UpdateCollage`.
- **OBE-08 → OBE-17:** links are removed by cascade (#2) when a PLO is deleted. A wrong legacy link to PLO X disappears when X is deleted, even though the user meant a Program. Audit the legacy links (OBE-08) **before** any bulk deletes.
- **OBE-16 (Program Goal) ↔ OBE-17:** allowing a PLO to move to another program changes which program's delete cascades to it, and can create the cross-program mappings that block `DeleteProgram` via #9.
- **OBE-19:** independent. Its migration must not be bundled with FK changes, so each can be rolled back separately.
- **OBE-07:** independent. Already fixed.

## 5. Recommended Fix Order

1. **OBE-08 legacy data audit** (read-only report on a DB copy). This fixes no code but shows how much real data is wrong.
2. **OBE-17 pre-checks with specific messages.** Code only, no migration, low risk.
3. **OBE-19 mark precision.** Pre-check the values, change the model, generate the migration, rehearse on a test copy, back up production, then apply.
4. **OBE-16 Program Goal decision.** Option A (drop the ignored field) or Option B (allow reassignment with rules).
5. **OBE-08 data correction.** Reviewed script, inside a transaction, on a backup first.
6. **OBE-07:** runtime regression test only.

## 6. Database Migration Considerations and Testing Plan

### 6.1 Migration considerations

- **Only OBE-19 requires a migration** (`courses.mark`). Optional FK behavior changes for OBE-17 would need one too; they are not recommended now.
- **History check first.** The migration (`20261121224914_InitialCreate`) may not match a database that existed before it. Confirm (read-only) that `__EFMigrationsHistory` contains `InitialCreate` before adding a new migration. Otherwise `database update` will try to re-create the existing tables.
- `ALTER COLUMN mark decimal(p,2)` is a size-of-data operation on `courses`. It is fast at this scale, but needs a schema lock.
- Increasing the scale while keeping or increasing the integer digits is lossless. Decreasing the integer digits can overflow and the `ALTER` fails atomically.
- Always generate the SQL script first (`dotnet ef migrations script`) and review it before applying anything.
- Take a full database backup before applying it to the real database.

### 6.2 Safe test-database setup (not executed)

1. Use a **separate** SQL Server LocalDB or Developer instance database, e.g. `OBE_Phase10_Test`. Never the real DB.
2. Point the app at it **for that shell session only**, through the `ConnectionStrings__MvcTest` environment variable (do not edit `appsettings*.json` or User Secrets).
3. Create the schema: `dotnet ef database update` against the test DB only. Then confirm with `SELECT name, delete_referential_action_desc FROM sys.foreign_keys` that it matches §3.5.1.
4. Seed: 2 programs (P1, P2); a user in P1; a course in each program; a CLO in each course; 2 PLOs in P1 (X, Y); a mapping X↔CLO(P1); a mapping Y↔CLO(P2); a College Goal linked to X; a course with mark 87.
5. Do **not** use the EF InMemory provider. It enforces neither FKs nor decimal precision, so it cannot reproduce OBE-17 or OBE-19.

### 6.3 Test cases

| ID | Scenario | Expected (current code) |
|---|---|---|
| D-1 | Delete P1 while the user exists | 409, nothing deleted (statement rolled back) |
| D-2 | Delete P2 (no users, but its CLO is mapped from P1's PLO Y) | Expected 200. The cascade P2 → course → CLO(P2) removes the Y↔CLO(P2) mapping, and PLO Y (in P1) is not touched. Record the actual result. |
| D-3 | Move the user away from P1, keep the Y↔CLO(P2) mapping, delete P1 | 409 (Y is deleted by cascade, but the mapping survives because CLO(P2) survives). Confirms the cross-program case. |
| D-4 | Delete PLO X (mapped) | 409, X still present |
| D-5 | Delete an unmapped PLO with a College-Goal link | 200, link row gone, College Goal remains |
| D-6 | Delete a course | 200, its CLOs, mappings and instructor rows gone |
| D-7 | Delete a College Goal | 200, its link rows gone |
| D-8 | Delete with `id=0` or `id=abc` | 400 |
| D-9 | Delete a non-existent id | 404 |
| D-10 | After each 409, check row counts in all 9 tables | Unchanged |
| plus | T7-*, T8-*, T16-*, T19-* above | — |

## 7. Additional Notes

- `ProgramGoalController.EditProgramGoal` returns the entity itself in `Ok(existingProgramGoal)`. Navigation properties are not loaded, so no cycle is serialized today. This is unrelated to these issues and is listed only for awareness.
- No automated test project exists, so all the tests above are manual or scripted against the test DB.

## 8. Limitations

- **No live-database inspection.** The connection string is held in User Secrets or environment variables. To avoid handling or exposing a credential, I ran no `sqlcmd` or `dotnet ef` command that connects to the database. Actual FK actions, the `mark` column type, `__EFMigrationsHistory`, and the extent of OBE-07 and OBE-08 legacy damage are therefore **unverified**. Read-only queries to run later (on a copy is best):
  - `SELECT fk.name, OBJECT_NAME(fk.parent_object_id) AS child, OBJECT_NAME(fk.referenced_object_id) AS parent, fk.delete_referential_action_desc FROM sys.foreign_keys fk;`
  - `SELECT c.precision, c.scale FROM sys.columns c WHERE c.object_id = OBJECT_ID('courses') AND c.name = 'mark';`
  - `SELECT MigrationId FROM __EFMigrationsHistory;`
  - `SELECT MIN(mark), MAX(mark), COUNT(*) FROM courses;`
  - `SELECT COUNT(*) FROM program_goals WHERE description_ar IS NULL OR description_en IS NULL;`
- I did no runtime or HTTP testing, so binding culture, SqlClient rounding vs truncation, and browser behavior are inferred from code and framework behavior.
- I could not see the git history of the data itself, so I cannot tell when the OBE-07 and OBE-08 fixes reached the production database.

## 9. Final Verification

| Check | Result |
|---|---|
| Source files changed | None. `git status` showed a clean tree before the report was written. The only new file is this report (untracked). |
| Database data or schema changed | No. No database connection was made. |
| Migrations run | No |
| Files staged | No |
| Commits created | No |
| Push/pull | No |
| Branch changes | No (still `feature/database-setup`) |
| Build | `dotnet build` succeeded (0 warnings, 0 errors). Output only in the git-ignored `bin/` and `obj/` folders. |

*Phase 10.0 is complete. No fixes were implemented and Phase 10.1 was not started.*
