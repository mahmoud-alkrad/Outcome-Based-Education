# Phase 13.4 — Database Migration Verification Report

Date: 2026-12-09/10 (server clock) · Branch `feature/openai-chat-integration` · HEAD `cd1f119`

**Result:** backup taken and verified. Exactly one migration applied: `20261209204327_AddProgramCourses`. Schema matches the Phase 13.3 review. No existing data changed. **No curriculum data imported.** Admin-authenticated smoke tests were **skipped**, because the database has no Admin account (see §7).

---

## 1. Repository and Database Identity Checks

| Check | Result |
|---|---|
| Branch / HEAD | `feature/openai-chat-integration` / `cd1f119` (unchanged) |
| Git status | Same 22 entries as after Phase 13.3, plus the 13.3 report. All modified and untracked files preserved |
| Migration files | Same files reviewed in Phase 13.3. MD5: `.cs` `4f2855f1…`, `.Designer.cs` `11872e28…`, snapshot `21f0ada3…`. `has-pending-model-changes`: none |
| Configured connection | `ConnectionStrings:MvcTest` in `appsettings.json`: server `DESKTOP-JB6SO1P`, database `OBE`, Windows authentication (`Trusted_Connection=True`). No user name or password is stored. `appsettings.Development.json` has no connection string. No user-secrets file and no environment override exist. Secrets were not printed |
| Development, not production | Server is this machine (`COMPUTERNAME = DESKTOP-JB6SO1P`). Edition: **SQL Server Standard Developer Edition** 17.0.1000.7, which isn't licensed for production. The data is test data only (`TEST-OBE-P1`, `TEST-OBE-C1/C2`, 1 Instructor) |
| Reachable | Yes (`sqlcmd -E`, and EF `SELECT 1`) |
| Already applied? | No. `__EFMigrationsHistory` held `InitialCreate` and `Obe19MarkPrecision` only; `program_courses` did not exist |
| Pending migrations | `dotnet ef migrations list`: only `20261209204327_AddProgramCourses (Pending)` |
| Recovery model | FULL |

## 2. Backup

| Item | Value |
|---|---|
| Type | Full, `COPY_ONLY` (does not disturb any existing backup chain), `WITH CHECKSUM` |
| File | `C:\Program Files\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSQL\Backup\OBE_pre_AddProgramCourses_20261209_235837.bak` (SQL Server's default backup folder) |
| Database | `OBE` |
| Finished | 2026-12-09 23:58:37 (local) |
| Result | `BACKUP DATABASE successfully processed 690 pages` |
| Verification | `RESTORE VERIFYONLY … WITH CHECKSUM`: **"The backup set on file 1 is valid."** |
| File exists / size | `sys.dm_os_file_exists` = 1; size **5,754,880 bytes** (backup set 5,726,208 bytes) |
| No overwrite | New timestamped name; msdb shows exactly 1 backup ever written to this path |

My Windows account can't list the SQL Server backup folder, so existence and size were confirmed through SQL Server.

## 3. Migration Applied

Command (Dev Kit variables unset for the command only, as in Phase 13.2):

```
dotnet ef database update 20261209204327_AddProgramCourses --context AppDbContext --no-build
```

EF output: `Applying migration '20261209204327_AddProgramCourses'`, then `CREATE TABLE [program_courses]`, `CREATE INDEX [IX_program_courses_course_id]`, history `INSERT`, `Done.`

- No other migration was applied and the migration was not changed.
- No seeder runs (`Security:MigrateLegacyPasswordsOnStartup` is not enabled).

`__EFMigrationsHistory` now: `InitialCreate`, `Obe19MarkPrecision`, `AddProgramCourses` (all 8.0.22).

## 4. Schema Verification (from SQL Server catalog views)

| Item | Found | Expected (Phase 13.3) |
|---|---|---|
| Columns | `program_id int NOT NULL`, `course_id int NOT NULL`, `created_at datetime2 NULL DEFAULT (getdate())` | Match |
| Primary key | `PK_program_courses`, clustered, (`program_id`, `course_id`) | Match |
| Index | `IX_program_courses_course_id`, nonclustered, (`course_id`) | Match |
| FK to programs | `FK_program_courses_programs_program_id`, ON DELETE / ON UPDATE **NO_ACTION** | Match |
| FK to courses | `FK_program_courses_courses_course_id`, ON DELETE / ON UPDATE **NO_ACTION** | Match |
| Rows | 0 | Match |
| Other foreign keys | Delete rules unchanged; existing `courses.program_id` is still CASCADE (IP14, pending) | Unchanged |
| Other tables' data | Row counts and `CHECKSUM_AGG(BINARY_CHECKSUM(*))` of all 9 other tables **identical** before the migration, after it, and at the end of this phase | Unchanged |

Pre-migration counts: `courses` 2, `course_goals` 1, `programs` 1, `users` 1, all other tables 0.

## 5. Build

`dotnet build` (with the same workaround): **succeeded, 0 errors, 0 warnings.**

## 6. Application Startup

- Started with `dotnet run --no-build --no-launch-profile`, `ASPNETCORE_ENVIRONMENT=Development`, `http://localhost:5199`.
- Log: `Now listening on: http://localhost:5199`, `Application started`, `Hosting environment: Development`. **No errors or exceptions logged.**
- Stopped after testing; the stop shows as exit 127 in the task log, which is expected.
- No secrets in the log.

## 7. Smoke Tests

### Tested: passed

| Test | Result |
|---|---|
| Login page loads (`GET /User/Login`) | 200, "Login - System Access" |
| Course list requires sign-in (`GET /Course/GetAllCourse`, anonymous) | 302 to `/User/Login` |
| Admin-only link listing refuses anonymous users (`GET /ProgramCourse/GetCourseLinks?courseId=1`, and `courseId=0`) | 302 to `/User/Login` |
| DB: valid link insert, in a transaction that was rolled back (T1) | Accepted |
| DB: `created_at` default applied (T2) | Not null |
| DB: duplicate link (T3) | Rejected, error 2627 (primary key) |
| DB: link to a missing program (T4) | Rejected, error 547 (foreign key) |
| DB: link to a missing course (T5) | Rejected, error 547 (foreign key) |
| DB: rollback left nothing behind (T7, T8) | 0 rows, 0 open transactions; other tables unchanged |

The T1–T5 checks used the existing test IDs (program 1, course 1) **only inside a transaction that was always rolled back**. They touched only `program_courses`, used no identity values, and nothing was deleted.

### Skipped, and why

| Test | Why skipped |
|---|---|
| Course list contents, course create/edit pages, Mark NULL save and re-edit | Need a signed-in Admin (create/edit are `AdminOnly`). **The database has no Admin user**: `users` holds 1 Instructor. Creating an Admin directly in the database would modify authentication data, which this phase doesn't allow. Registration creates Instructors only |
| Link endpoints as Admin (listing JSON, 409 duplicate, 400 invalid IDs, 404 missing records) | Same reason. The equivalent database-level rules passed (T3–T5); the application-level responses were not exercised |
| Non-Admin denial (Instructor gets 403) | No Instructor password available; not attempted |
| Course and program delete with links, unlink, Edit guards C1–C3 | Destructive or need Admin. Not run against real records, per the rules |
| Anonymous POST requests to delete or link endpoints | Not sent: they targeted real record IDs. Anonymous access is already shown to be refused by the GET tests |

### Failed

None.

## 8. Errors and Unexpected Changes

- No schema or data surprises.
- Only side effects: the new empty table, the history row, and the backup file (plus its msdb history row).
- One test command was blocked by the session's safety check before it ran, because it included anonymous POSTs to delete endpoints. It was replaced with GET-only checks; no request was sent.

## 9. Rollback Readiness and Recovery Procedure

The migration was not rolled back. The backup remains at the path in §2.

To recover, after approval:
1. **Remove the migration only** (keeps all other data): `dotnet ef database update 20261129194000_Obe19MarkPrecision --context AppDbContext`. This runs `Down`, which drops `program_courses`; any links stored by then are lost.
2. **Full restore** (returns the whole database to its state at 23:58:37): stop the app, then
   `RESTORE DATABASE [OBE] FROM DISK = N'…\OBE_pre_AddProgramCourses_20261209_235837.bak' WITH REPLACE;`
   This discards every change made after the backup.
3. In both cases, redeploy a build without the Phase 13.2/13.3 `ProgramCourses` code, or the delete actions will fail again (Phase 13.3, Review 2).

## 10. Final Git Status

Unchanged from the start of this phase, except for this new report:

- 9 modified tracked files (Phase 13.2/13.3 code, snapshot, approved design document).
- Untracked files as before, plus `PHASE_13_4_DATABASE_MIGRATION_VERIFICATION_REPORT.md`.

No staging, commit, push, pull, reset, clean, checkout or stash.

Source files unchanged: names CSV MD5 `0D83E5C4…`, dataset zip MD5 `007E4EC4…`.

## 11. Confirmations

- **No curriculum data imported.** Dataset V1.5 not read into the database. No CLOs, PLOs, students, enrollments, sections, assessments or marks created.
- `program_courses` is empty. `TEST-OBE-C1`, `TEST-OBE-C2` and `TEST-OBE-P1` are unchanged.
- Authentication not modified. IP16 and other pending work not implemented.

## 12. Recommended Next Step

To finish the skipped tests, an Admin account is needed in this development database. How to create one is a decision for you, because it touches authentication data. Once one exists, the Admin smoke tests can be run on dedicated test records (a new test program and course), then cleaned up.

**Status:** stopped for review.
