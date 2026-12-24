# Phase G-14 — Safe Test Data Plan & SQL Draft

Date: 2026-11-30 · Branch: `feature/database-setup` @ `de529b9` · Target: SQL Server database **`OBE`** (G-13)

**Mode:** read-only inspection of source and migrations.
- No SQL Server connection and no SQL execution.
- No migration, build, test or app run.
- No source, configuration or Git change.
- No credentials involved.

**The SQL in §5 is a DRAFT for review. It has not been run.**

## 1. Schema findings

All names were verified from `Migrations/20261121224914_InitialCreate.cs`, `Migrations/20261129194000_Obe19MarkPrecision.cs`, `Models/AppDbContext.cs` and `Models/*.cs`.

**Schema-wide facts:**
- No migration names a schema, so tables are in the database's default schema. The draft checks for `dbo.*` and aborts if it is not there.
- There are **no** check constraints, sequences or triggers anywhere.
- Every table's `id` is `int IDENTITY(1,1)`.

| Table | Columns used by the draft (type, null) | Defaults | Keys and indexes | FKs (delete rule) |
|---|---|---|---|---|
| `programs` | `id` int identity; `code` nvarchar(50) NULL; `name_ar` / `name_en` nvarchar(255) NULL; `created_at` / `updated_at` datetime2 NULL; **`isActive`** bit NULL | `created_at` and `updated_at` default `getdate()`; **`isActive` has no default** | PK `PK__programs__3213E83F7C32F630`; **unique** `UQ__programs__357D4CF9C9C8BE4E` on `code` (filtered `code IS NOT NULL`) | — (parent of `program_goals`, `courses`, `users`) |
| `courses` | `id` int identity; `program_id` int NULL; `code` nvarchar(50) NULL; `name_ar` / `name_en` nvarchar(255) NULL; `created_at` / `updated_at` datetime2 NULL; `mark` **decimal(18,2)** NULL (after `Obe19MarkPrecision`, which is applied to `OBE` per G-12) | timestamps `getdate()` | PK; `IX_courses_program_id`; **no uniqueness on `code`** | `program_id` → `programs` **CASCADE** |
| `program_goals` (PLO) | `program_id`, `code`, `title_ar` / `title_en`, `description_ar` / `description_en` (nvarchar(max)), timestamps | `getdate()` | PK | `program_id` → `programs` CASCADE |
| `course_goals` (CLO) | `course_id`, `code` (50), `description_ar` / `description_en` (max), timestamps | `getdate()` | PK | `course_id` → `courses` CASCADE |
| `users` | `program_id` NULL; `name_ar`, `name_en`, `email`, `password` **NOT NULL** (255); `role` nvarchar(20) NULL; `is_active` bit NULL; timestamps | `role` = `'Instructor'`, `is_active` = `1` | **unique** `email` | `program_id` → `programs` **NO ACTION** |
| `course_instructors` | `course_id`, `instructor_id`, `semester`, `created_at` | `getdate()` | PK | course CASCADE; instructor NO ACTION |
| `program_goal_course_goal` | `program_goal_id`, `course_goal_id`, `correlation_level` (10) | `getdate()` | PK | CLO CASCADE; PLO NO ACTION |
| `college_goals` / `college_goal_program_goal` | — | — | — | CASCADE both sides |

**App-level rules the draft must match** (so the rows behave like app-created rows):

| Rule | Source | Consequence for the draft |
|---|---|---|
| A Program needs non-blank `code`, `NameEn` and `NameAr`, and **`isActive` set**; `code` must be unique | `ProgramController.ValidateProgram`, `CreateProgram` (409 on duplicate) | Set all of them; check `code` first |
| `GetProgram.cshtml:499` calls `program.isActive.toString()` | View script | **`isActive` must not be NULL** (a NULL would throw a JS error in the edit modal). The draft writes `1` |
| Timestamps are written as **UTC** (`EntityTimestamps.Now()`), with `CreatedAt = UpdatedAt` on create | All controllers (OBE-24) | Use `SYSUTCDATETIME()` explicitly, **not** the local-time `getdate()` default |
| A Course needs non-blank `Code`, `NameEn` and `NameAr`, an existing `programId`, and a `Mark` that is present, with at most 2 decimals and an absolute value below 10¹⁶ | `CourseController.ValidateCourse`, `InputValidation.IsValidMark` | `mark = 75.00` |
| Course `code` is not unique in the DB or the app | — | The draft adds its own "not already present" check |

## 2. Minimum valid test data

| Goal | What must exist | Created by |
|---|---|---|
| 1. Program listing | 1 Program | **SQL bootstrap.** The UI needs an Admin (§3) |
| 1b. Program creation through the UI | An **Admin** account | Not possible without SQL on `users`. **Out of scope** (§3) |
| 2. Course listing and selection | 1 Program, plus **at least 1 Course**. **2 Courses** are needed to test filtering, "All Courses", and the "No CLOs Found" empty state for one course | **SQL bootstrap.** Course creation is AdminOnly |
| 3. CLO creation and listing | 1 Course and an Admin-or-Instructor account | **UI:** Instructors may create, edit and delete CLOs (`CourseGoalController` has the class-level `AdminOrInstructor` policy only) |
| 4. Instructor permissions and authentication | 1 Instructor account | **UI:** `/User/Register` with the TEST program's ID. The password is hashed by the app |

**Conclusion: "one TEST Program only" is valid but not sufficient.**
- It unblocks registration and the Program list.
- It does **not** allow any CLO testing, because CLOs need a Course and only an Admin can create one.
- The smallest sufficient bootstrap is **1 Program and 2 Courses**.
  - Course 2 is what makes NEW-14 (filter and All Courses) and NEW-16 (the empty state) testable.
  - If you want strictly one course, drop the second course block. NEW-14 and NEW-16 then remain only partly testable.

## 3. Registration and bootstrap dependency findings

| Question | Finding (source) |
|---|---|
| Can Register create the first account without an existing Program? | **No.** `UserController.cs:102`: `programId <= 0 \|\| !_db.Programs.Any(p => p.Id == programId)` gives "Invalid Program ID." |
| Must a Program exist before registration? | **Yes.** Exactly that check. `program_id` is a real FK |
| Is an initial Admin required? | **Only for Admin-only actions:** creating, editing or deleting Programs, PLOs, Courses and College Goals, and `SetRole`. **Not** for CLO testing, which works as an Instructor |
| Does the UI offer a safe way to create the initial Program? | **No.** `CreateProgram` is `[Authorize(Policy = AdminOnly)]`, an Admin can only be made by an Admin (`SetRole`), and no seed or default admin exists (G-12 §2) |
| Password hashing | ASP.NET Core Identity `PasswordHasher<User>` (PBKDF2), applied by `Register` (`UserPasswordService.Hash`). Minimum length 8 (server and client) |
| Role and active status for new accounts | Register **always** sets `Role = "Instructor"` and `IsActive = true` (`UserController.cs:121–123`). Login refuses `is_active = 0` |
| Accounts in the draft | **None.** No user or admin row, no password and no hash is created by SQL |

## 4. UI vs SQL creation

| Data | UI possible on an empty DB? | Plan |
|---|---|---|
| Program | ❌ (needs Admin) | **SQL** (draft, §5) |
| Course × 2 | ❌ (needs Admin) | **SQL** (draft, §5) |
| Instructor account | ✅ once the Program exists | **UI:** `/User/Register` |
| CLOs | ✅ as an Instructor | **UI:** CLO page (this also exercises NEW-15) |
| PLO, PLO↔CLO mapping, College Goals | ❌ (Admin, or no UI) | Not needed for NEW-14 to NEW-17. Skipped |
| Admin account | ❌ | **Not created.** Admin-only screens stay unverified unless you decide otherwise later |
| CLO with no course (to reach the NEW-17 "Unknown Course" label) | ❌ (the app validates the course) | **Not included.** Reaching it needs SQL that bends the data model. Optional, separate decision |

## 5. Proposed SQL script (DRAFT ONLY, not executed)

```sql
/* ============================================================================
   OBE — Phase G-14 TEST DATA BOOTSTRAP (DRAFT, NOT EXECUTED)
   Purpose : minimal non-production data so runtime verification can proceed:
             1 TEST program + 2 TEST courses. NO users, NO passwords, NO admin.
   Target  : database [OBE] only (G-13). Requires the backup taken beforehand.
   Safety  : one batch, one transaction, XACT_ABORT; aborts unless every
             precondition holds; inserts only rows that do not exist yet;
             never updates or deletes anything; safe to re-run (idempotent).
   Run with: sqlcmd -S . -E -C -f 65001 -i <this file>   (UTF-8 for Arabic text)
   ============================================================================ */
USE [OBE];
GO
SET NOCOUNT ON;
SET XACT_ABORT ON;

/* ---- 1. Preconditions (no changes yet) ---------------------------------- */
IF DB_NAME() <> N'OBE'
    THROW 50001, N'Aborted: not connected to database OBE.', 1;

IF OBJECT_ID(N'dbo.programs', N'U') IS NULL OR OBJECT_ID(N'dbo.courses', N'U') IS NULL
    THROW 50002, N'Aborted: dbo.programs / dbo.courses not found.', 1;

IF COL_LENGTH(N'dbo.programs', N'isActive') IS NULL
   OR COL_LENGTH(N'dbo.courses', N'program_id') IS NULL
   OR COL_LENGTH(N'dbo.courses', N'mark') IS NULL
    THROW 50003, N'Aborted: expected columns are missing (schema mismatch).', 1;

IF NOT EXISTS (SELECT 1 FROM dbo.__EFMigrationsHistory
               WHERE MigrationId = N'20261129194000_Obe19MarkPrecision')
    THROW 50004, N'Aborted: migration Obe19MarkPrecision is not applied.', 1;

/* ---- 2. Inserts (single transaction) ------------------------------------- */
DECLARE @now datetime2 = SYSUTCDATETIME();      -- app writes UTC (OBE-24)
DECLARE @programId int;

BEGIN TRANSACTION;

    -- 2a. TEST program: reuse if it already exists, otherwise insert.
    SELECT @programId = id
    FROM dbo.programs WITH (UPDLOCK, HOLDLOCK)
    WHERE code = N'TEST-OBE-P1';

    IF @programId IS NULL
    BEGIN
        INSERT INTO dbo.programs (code, name_en, name_ar, isActive, created_at, updated_at)
        VALUES (N'TEST-OBE-P1',
                N'TEST Program (verification only)',
                N'برنامج اختبار (للتحقق فقط)',
                1, @now, @now);
        SET @programId = SCOPE_IDENTITY();
    END;

    -- 2b. TEST course 1 (will receive CLOs created through the UI).
    IF NOT EXISTS (SELECT 1 FROM dbo.courses WITH (UPDLOCK, HOLDLOCK)
                   WHERE code = N'TEST-OBE-C1' AND program_id = @programId)
        INSERT INTO dbo.courses (program_id, code, name_en, name_ar, mark, created_at, updated_at)
        VALUES (@programId, N'TEST-OBE-C1',
                N'TEST Course 1 (verification only)',
                N'مقرر اختبار 1 (للتحقق فقط)',
                75.00, @now, @now);

    -- 2c. TEST course 2 (kept without CLOs: filter + "No CLOs Found" state).
    IF NOT EXISTS (SELECT 1 FROM dbo.courses WITH (UPDLOCK, HOLDLOCK)
                   WHERE code = N'TEST-OBE-C2' AND program_id = @programId)
        INSERT INTO dbo.courses (program_id, code, name_en, name_ar, mark, created_at, updated_at)
        VALUES (@programId, N'TEST-OBE-C2',
                N'TEST Course 2 (verification only)',
                N'مقرر اختبار 2 (للتحقق فقط)',
                75.00, @now, @now);

COMMIT TRANSACTION;

/* ---- 3. Report what exists (read-only) ----------------------------------- */
SELECT id AS program_id, code, name_en, isActive FROM dbo.programs WHERE code = N'TEST-OBE-P1';
SELECT id AS course_id, program_id, code, name_en, mark
FROM dbo.courses WHERE code IN (N'TEST-OBE-C1', N'TEST-OBE-C2') ORDER BY code;
GO
```

## 6. Line-by-line explanation

| Lines | What they do |
|---|---|
| Header comment | Records the purpose, scope (no users or passwords), target, safety properties, and how to run it with UTF-8 (`-f 65001`) so the Arabic names are not garbled |
| `USE [OBE]; GO` | Switches to `OBE`. The batch ends here. **Everything after it is one batch**, so a `THROW` stops the rest of the script |
| `SET NOCOUNT ON` | Suppresses row-count chatter |
| `SET XACT_ABORT ON` | Any runtime error rolls back the whole transaction. No partial insert can remain |
| `IF DB_NAME() <> 'OBE' THROW 50001` | Second guard against running against the wrong database |
| `OBJECT_ID('dbo.programs'/'dbo.courses')` check, `THROW 50002` | Aborts if the tables are not in `dbo` (the default schema is not stated in the migrations) |
| `COL_LENGTH(...)` checks, `THROW 50003` | Aborts if `programs.isActive`, `courses.program_id` or `courses.mark` is missing, which would mean a schema mismatch |
| `__EFMigrationsHistory` check, `THROW 50004` | Aborts unless `Obe19MarkPrecision` is applied, so `mark` is `decimal(18,2)` as the model expects |
| `DECLARE @now = SYSUTCDATETIME()` | One UTC timestamp for all rows, with `created_at = updated_at`, as the app does |
| `BEGIN TRANSACTION` | All inserts commit together or not at all |
| `SELECT @programId … WITH (UPDLOCK, HOLDLOCK) WHERE code = 'TEST-OBE-P1'` | Looks for an existing TEST program and locks the key range, so a parallel run cannot insert a duplicate. This is the **idempotency** step |
| `IF @programId IS NULL INSERT programs (...)` | Inserts the program only if it is absent. Explicit column list. `isActive = 1`, because NULL breaks the Programs page JS. Names are prefixed `TEST` and marked "verification only". `id` comes from IDENTITY and is not supplied |
| `SET @programId = SCOPE_IDENTITY()` | Captures the new program's ID from this scope (unaffected by triggers, of which there are none) |
| Course 1 block | Inserts `TEST-OBE-C1` under the TEST program unless it is already there. `mark = 75.00` passes `IsValidMark` and fits `decimal(18,2)` |
| Course 2 block | Same for `TEST-OBE-C2`. It stays without CLOs, to test filtering and the empty state |
| `COMMIT TRANSACTION` | Makes the inserts permanent |
| Final `SELECT`s | Read-only. They show the program ID (needed for **Register**) and the course IDs. They touch only `TEST-OBE-*` rows |

**What it never does:**
- no `UPDATE`, `DELETE`, `TRUNCATE`, `DROP` or `ALTER`
- no `users` or `course_goals` rows
- no change to existing records (an existing TEST program is reused, not modified)

## 7. Risks and safeguards

| Risk | Safeguard |
|---|---|
| Wrong database | `USE [OBE]` plus a `DB_NAME()` guard. G-13 confirmed `OBE` is the app's database |
| Schema drift | Table, column and migration checks abort before any write |
| Partial insert | One transaction with `XACT_ABORT ON` |
| Duplicates on re-run | Existence checks under `UPDLOCK, HOLDLOCK`. The unique index on `programs.code` is a final backstop (the transaction would roll back) |
| Overwriting real data | No `UPDATE`. Rows are identified only by `TEST-OBE-*` codes. `OBE` is currently empty (G-12) |
| JS error from a NULL `isActive` | `isActive = 1` explicitly |
| Local vs UTC time mix (OBE-24) | `SYSUTCDATETIME()` instead of the `getdate()` defaults |
| Garbled Arabic text | `N'…'` literals, and run with `sqlcmd -f 65001` from a UTF-8 file. The worst case is a cosmetic name issue (fix it through a later UI edit by an Admin, or a re-run on a clean DB) |
| Credential exposure | No users, passwords or hashes. Windows authentication (`-E`), so no credential appears in the command |
| Test data left behind | All rows are clearly `TEST-OBE-*`. Cleanup later (separate approved step, not drafted here, per the no-delete rule): delete the TEST **users first** (the `users → programs` FK is NO ACTION), then the TEST program, which cascades to its courses and CLOs. Restoring the pre-change backup is the alternative |
| Recovery | The backup taken before this phase (as you stated) allows a full restore |

**Review against the schema (step 5):**
- Every column name and type matches the migrations and model.
- No NOT NULL column is omitted. There are none in `programs` or `courses` apart from `id`.
- Neither FK nor the unique index can be violated by this script.
- The identity values are generated by the server.
- The values satisfy every app-level validator, so the rows can later be listed, selected and edited in the UI like app-created rows.
- The script is idempotent.

## 8. Exact next action recommended

1. **Review and approve this draft**, or ask for "Program only" by removing blocks 2b and 2c, accepting that CLO testing stays blocked.
2. **In an approved execution phase (G-15):**
   1. Save the script as UTF-8.
   2. Confirm the backup again.
   3. Run `sqlcmd -S . -E -C -f 65001 -i <file>` once.
   4. Record the returned `program_id`.
   5. Re-run the read-only row counts from G-12.
3. **Then, through the UI:**
   1. Register one test Instructor on `/User/Register` with that `program_id`.
   2. Sign in.
   3. Run the G-11 §7 CLO checklist: create CLOs in `TEST-OBE-C1` and leave `TEST-OBE-C2` empty.

**State after this phase:** no SQL was executed and no database was modified. No source, configuration or Git change was made. This report is the only file created.
