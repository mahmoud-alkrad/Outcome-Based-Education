# Phase G-12 — Database Empty-State & Test Data Readiness Audit

Date: 2026-11-30 · Branch: `feature/database-setup` @ `de529b9` · Mode: **read-only**

**What this phase did not do:**
- No data was inserted, updated or deleted.
- No migration was run, and no source, configuration or Git change was made.
- No connection string, password or hash was read or printed.

**How the databases were queried:** with `sqlcmd -E` (Windows integrated authentication against the local default instance) and `SELECT` statements only, against catalog views and row counts. No application data values were read, because there are none.

## 1. Key findings

1. **Both databases are empty:** 0 rows in all 9 application tables of `OBE` and of `OBE_Phase10_2_Test`.
2. **Why `OBE` is empty: it has never held data, and the app cannot seed it.**
   - It was created by the `InitialCreate` migration on 2026-11-22 01:50:55.
   - Its identity counters are all `NULL`, so **no row has ever been inserted**.
   - The project has **no seed mechanism of any kind** (§2).
   - On an empty database, **no account can be bootstrapped through the UI** (§6).
3. **Why `OBE_Phase10_2_Test` is empty: it was a single-purpose test database.**
   - Phase 10.2 created it on 2026-11-29 for one test.
   - Its identity counters show exactly **1** program, course, PLO and CLO were ever inserted. All of them were removed by that phase's cascading program delete.
   - **No user was ever inserted** (`users` identity is `NULL`).
4. **Which database the app uses: very likely `OBE`.** This was inferred without reading configuration:
   - `sys.dm_db_index_usage_stats` shows `OBE.users` read at **22:29:25 today**, matching the G-11 failed-login check.
   - `OBE_Phase10_2_Test.users` has no such read.
5. **Correction to earlier reports: the OBE-19 migration has been applied to `OBE`.**
   - `OBE.__EFMigrationsHistory` now lists `20261121224914_InitialCreate` **and** `20261129194000_Obe19MarkPrecision`, and `courses.mark` is `decimal(18,2)`.
   - The usage statistics show the `courses` schema change and the history-row write at **2026-11-30 22:33:49**, after G-11.
   - **No phase in this workflow applied it.** It was done outside this session, by a person or another tool.
   - `G-04`, `G-11` and the 11.22 reconciliation said "not applied anywhere". That is now out of date for `OBE`.
   - `OBE_Phase10_2_Test` still has only `InitialCreate` (`mark` is `decimal(18,0)`).

## 2. Seed mechanisms

Searched in `*.cs`, `*.cshtml`, `*.sql` and `*.json` (excluding `bin/obj`, and excluding config values):

| Mechanism | Found? |
|---|---|
| EF `HasData` | **No** |
| Seed methods / `DbInitializer` / `IHostedService` / `BackgroundService` | **No** |
| `InsertData` in migrations | **No** (0 in all migration files) |
| `EnsureCreated` / `Database.Migrate()` at startup | **No** |
| SQL seed scripts / `*seed*` files | **No** |
| Default admin or user creation | **No** |
| Development-only seed logic | **No** |

**The only startup database access is the opt-in legacy-password migration.**
- It runs only when `Security:MigrateLegacyPasswordsOnStartup=true` (`Program.cs:159`).
- It updates existing users only and never creates one.
- G-04 and G-11 forced it off.

## 3. Entities, relationships and creation order

| # | Table (entity) | Depends on | FK (delete rule) | DB-required columns | App-required on create (server validation) |
|---|---|---|---|---|---|
| 1 | `programs` (Program) | — | — | none besides `id`; `code` is **unique** (`UQ__programs__…`) | code, NameEn, NameAr; code unique (409 on duplicate) |
| 2 | `program_goals` (PLO) | programs | `program_id` → programs (**cascade**) | none (FK nullable) | code, TitleEn, TitleAr, DescriptionEn, DescriptionAr, existing programId |
| 3 | `courses` (Course) | programs | `program_id` → programs (**cascade**) | none (FK nullable); `mark` `decimal(18,2)` in `OBE` | Code, NameEn, NameAr, existing programId, valid Mark |
| 4 | `course_goals` (CLO) | courses | `course_id` → courses (**cascade**) | none (FK nullable) | code, DescriptionEn, DescriptionAr, existing CourseId (`CourseGoalController.cs:40`) |
| 5 | `users` (User) | programs (optional) | `program_id` → programs (**no action**, so it blocks program delete) | `name_ar`, `name_en`, `email` (**unique**), `password` NOT NULL; `role` default `'Instructor'`; `is_active` default `1` | Register: email (format and length), password at least 8 characters, name_ar, name_en, **existing programId** |
| 6 | `program_goal_course_goal` (PLO↔CLO) | program_goals, course_goals | CLO side cascade; PLO side **no action** | none | No UI creates it. NEW-02 and NEW-03 keep it same-program |
| 7 | `course_instructors` | courses, users | course cascade; instructor no action | none | No UI |
| 8 | `college_goals`, `college_goal_program_goal` | program_goals | cascade | none | Admin UI only |

Column limits come from the model:
- `code` is 50 characters (the mapping `correlation_level` is 10).
- Names, titles and email are 255.
- `role` is 20.
- `password` is 255.

All timestamps are written as UTC by the app. The DB defaults are `getdate()` (OBE-24).

## 4. Authentication requirements

**Login** (`UserController.Login`):
- The user is looked up by email.
- The login is refused if the user is missing, **`is_active = 0`**, or the password check fails. Every refusal gives the same generic message.

**Passwords** (`Security/UserPasswordService.cs`):
- New passwords are ASP.NET Core Identity `PasswordHasher<User>` hashes (PBKDF2).
- A **legacy plaintext** value is still accepted once (constant-time compare). It is then **re-hashed and saved on the first successful login**.
- A hash produced with outdated parameters is also re-saved on login.
- So **a successful login can write to `users`**.

**Roles:**
- `Admin` or `Instructor` (`AppRoles`). Any other stored value is treated as `Instructor`.
- Register **always** creates `Instructor` (OBE-05).
- The only way to grant `Admin` is `POST /User/SetRole`, which is **AdminOnly**, and an admin cannot change their own role.

**Session check:**
- On each request, `OnValidatePrincipal` (NEW-01) re-reads the user.
- The cookie is rejected if the user was deleted, deactivated, or had a role change.

**Access per role:**

| Area | Instructor | Admin |
|---|---|---|
| View all list pages (Programs, PLOs, College Goals, Courses, **CLOs**) | ✅ | ✅ |
| **Create, edit or delete CLOs** (`CourseGoalController` has a class-level `AdminOrInstructor` policy only) | ✅ | ✅ |
| Create, edit or delete Programs, PLOs, Courses, College Goals; `SetRole` | ❌ (AdminOnly) | ✅ |

## 5. Database compatibility

| | `OBE` (used by the app) | `OBE_Phase10_2_Test` |
|---|---|---|
| Created | 2026-11-22 01:50:55 | 2026-11-29 22:02:37 |
| State | ONLINE | ONLINE |
| `__EFMigrationsHistory` | `InitialCreate`, **`Obe19MarkPrecision`** (EF 8.0.22) | `InitialCreate` only |
| `courses.mark` | `decimal(18,2)`, **matches the current model** | `decimal(18,0)`, **one migration behind** (fractional marks would be rounded) |
| Rows (all 9 tables) | 0 | 0 |
| Identity `last_value` | all `NULL` (never inserted) | programs, courses, program_goals, course_goals = 1; users = `NULL` |
| Compatible with the current code | **Yes, fully** | Yes for reads and writes, but `Mark` loses its fractional part until `Obe19MarkPrecision` is applied |

## 6. Can test data be created through the UI?

**No, not on an empty database.** There is a circular dependency:
1. Register needs an **existing Program** (`UserController.cs:102`, "Invalid Program ID.").
2. Creating a Program needs **Admin**.
3. Admin can only be granted by an existing **Admin** (`SetRole`).
4. No seed, default admin or bootstrap path exists.

**With one Program and one Course present, the UI can do the rest for Instructor testing:**
- Register creates a correctly hashed Instructor account, so no password ever has to be written by hand.
- An Instructor can then create, edit and delete CLOs through the CLO page. That is exactly the NEW-14 to NEW-17 area.

## 7. Is SQL insertion safe?

| Insert | Risk | Notes |
|---|---|---|
| 1 `programs` row, 1 `courses` row (and optionally 1 `program_goals` row) | **Low** | No secrets, no constraints beyond the unique program code. Each row can be removed cleanly: deleting the program cascades to its courses, PLOs and CLOs |
| A `users` row with a hand-written password | **Risky, avoid.** | Either a plaintext password sits in the table until the first login (the legacy path re-hashes it, which is a write), or a hash must be generated outside the app. Use Register instead |
| A one-row `UPDATE users SET role = 'Admin' WHERE email = …` for a self-registered test account | **Low to medium** | This is the only way to get an Admin without code. Target it by exact email in the test database. NEW-01 then forces a re-login |
| A CLO with `course_id = NULL` | **Low, test-only** | The **only** way to reach the NEW-17 "Unknown Course" fallback. `ViewBag.Course` is *all* courses and the FK is enforced, so valid data never hits it. The column is nullable, so SQL can create the case. Delete it afterwards |

**General rules for any insertion:**
- Run it only against a database you designate as a test database.
- Use explicit column lists.
- Guard with `IF DB_NAME() = '<test db>'`.
- Avoid `getdate()`-dependent assertions (OBE-24).
- Record the inserted IDs for cleanup.
- Delete `users` rows **before** their program. The FK is `NO ACTION`, so a program with users cannot be deleted (OBE-17 returns a 409).

## 8. Safe minimum test-data plan (proposed, not executed)

**Target:** `OBE` is the database the app already uses and is empty, never-used dev data. The alternative is `OBE_Phase10_2_Test`, but that needs **you** to point the app's configuration at it and to apply `Obe19MarkPrecision` there first.

1. **SQL** (approved phase, guarded): insert 1 Program (for example code `TST-P1`, English and Arabic names) and 1 Course in it (code `TST-C1`, names, `mark` 75).
   - Optionally add a second Course `TST-C2` in the same program. It makes the filter tests meaningful (All Courses versus one course; an empty course for the "No CLOs Found" state).
2. **UI:** register one test Instructor on `/User/Register` with the new program's ID. The password is hashed by the app.
3. **UI, as that Instructor, on the CLO page:**
   - create 2 or 3 CLOs, which exercises NEW-15's "-- Select Course --" placeholder and its refusal
   - then check NEW-14 (All Courses and per-course filter) and NEW-16 (the empty course shows "No CLOs Found" across 6 columns)
4. **Optional, for NEW-17:** insert 1 CLO with `course_id = NULL` (SQL, test only), check that the "Unknown Course" label appears, then delete that row.
5. **Optional, for Admin and role checks:** run the one-row `UPDATE` of a second registered test account's role to `Admin`. Check the Admin-only buttons and policies, and that the Instructor sees no Admin actions and gets 403 on Admin endpoints.
6. **Cleanup:** delete the test users, then the program. The cascade removes the courses, PLOs and CLOs.

## 9. Recommended next step

1. **Decide the target database and confirm it in writing.**
   - Recommended: `OBE`, which is empty and is the database the app already points at.
   - Before that, **confirm who applied `Obe19MarkPrecision` at 22:33:49** and that it was intended.
2. **Approve a dedicated write phase (G-13)** limited to §8 steps 1 and 2: SQL for Program and Course only, guarded by `DB_NAME()`, plus one UI registration.
3. Then run the authenticated CLO verification that was blocked in G-11.

## 10. Commands used (all read-only)

- `grep` over the source for the seed patterns in §2, plus a read of `Models/AppDbContext.cs`, `Models/*.cs`, `Migrations/20261121224914_InitialCreate.cs`, `Security/UserPasswordService.cs`, `Security/AppRoles.cs`, and the relevant `UserController` and `CourseGoalController` lines.
- `Get-Service MSSQL*`: one default instance (`MSSQLSERVER`), running.
- `sqlcmd -S . -E -C` with `SELECT` only:
  - `sys.databases` (name, creation date, state)
  - per database: `DB_NAME()`, `__EFMigrationsHistory`, row counts from `sys.partitions`, the `courses.mark` type from `sys.columns`, `sys.identity_columns.last_value`
  - `sys.dm_os_sys_info.sqlserver_start_time` and `sys.dm_db_index_usage_stats` for both databases

**Not done:** no application configuration, User Secrets or connection string was read. No data values were selected (the tables are empty).

Stopped after G-12.
