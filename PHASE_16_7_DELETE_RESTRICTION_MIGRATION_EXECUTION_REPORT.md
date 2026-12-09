# Phase 16.7 — IP16-D5 Migration Execution Report

Date: 2026-12-10 · Branch `feature/openai-chat-integration` · HEAD `cd1f119`
Target: **`OBE` on `DESKTOP-JB6SO1P`** (Standard Developer Edition) only.
Preparation and review: `PHASE_16_7_DELETE_RESTRICTION_MIGRATION_REPORT.md`.

**Result:**
- After a verified backup, exactly one migration, **`20261209220137_CoursesProgramFkNoAction`**, was applied.
- `courses.program_id` is now **`ON DELETE NO ACTION`**, trusted and enabled. There are now 4 migrations.
- **No application data changed.**
- Deleting test programs that have courses is refused with **409**, and nothing was deleted.

## 1. Preflight

| Check | Result |
|---|---|
| Server / database | `DESKTOP-JB6SO1P` / `OBE` / Standard Developer Edition (64-bit) ✅ |
| Connection-string override in the environment (`ConnectionStrings__MvcTest`) | Not set. Also explicitly unset for every `dotnet` command, so `appsettings.json` → `OBE` was used ✅ |
| `dotnet ef migrations list` | 3 applied; **only** `20261209220137_CoursesProgramFkNoAction (Pending)` ✅ |
| Foreign key before | `FK__courses__program__4F7CD00D`: **CASCADE**, trusted, enabled |

## 2. Backup

| Item | Value |
|---|---|
| File | `C:\Program Files\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSQL\Backup\OBE_pre_Phase16_7_FkNoAction_20261210_010840.bak` |
| Existed before | No (`file_exists = 0`), so no earlier backup was overwritten |
| Options | Full, **COPY_ONLY**, **CHECKSUM** |
| Result | `BACKUP DATABASE successfully processed 706 pages` |
| Verification | **`RESTORE VERIFYONLY … WITH CHECKSUM`: "The backup set on file 1 is valid."** |
| File after | Exists; **5,885,952 bytes** (backup set 5,857,280) |
| msdb | db `OBE`, `is_copy_only = 1`, `has_backup_checksums = 1`, finished 2026-12-10 01:08:40; 1 entry for this path |

Note: one read-only query that inspected the file was rejected for naming a column that doesn't exist (`size`; the right name is `size_in_bytes`). This happened after the backup and verification had succeeded, and the query was re-run with the right column.

## 3. Migration applied

Command: `dotnet ef database update 20261209220137_CoursesProgramFkNoAction --context AppDbContext --no-build`

```
Applying migration '20261209220137_CoursesProgramFkNoAction'.
ALTER TABLE [courses] DROP CONSTRAINT [FK__courses__program__4F7CD00D];
ALTER TABLE [courses] ADD CONSTRAINT [FK__courses__program__4F7CD00D] FOREIGN KEY ([program_id]) REFERENCES [programs] ([id]);
Done.
```

No other migration was applied.

## 4. Verification after the migration

| Check | Result |
|---|---|
| `FK__courses__program__4F7CD00D` | **NO_ACTION** (delete), NO_ACTION (update), `is_not_trusted = 0`, `is_disabled = 0` ✅ |
| Other foreign keys (11) | Identical to before |
| `courses` indexes | `PK…`, `IX_courses_program_id`: unchanged |
| `__EFMigrationsHistory` | **4** rows; the new one has `ProductVersion 8.0.22` ✅ |
| Build (Dev Kit workaround) | **0 errors, 0 warnings** ✅ |
| `has-pending-model-changes` | "No changes have been made to the model since the last migration." ✅ |
| `migrations list` | 4 applied, none pending ✅ |

### Data comparison (before → after the migration, and after the tests)

| Table | Rows | `CHECKSUM_AGG` |
|---|---|---|
| `users` | 3 → 3 | 840998829 = |
| `programs` | 2 → 2 | 34075675 = |
| `courses` | 5 → 5 | 51139659 = |
| `course_goals` | 1 → 1 | −1735280450 = |
| `program_courses` | 4 → 4 | 1928552254 = |
| `college_goals`, `college_goal_program_goal`, `course_instructors`, `program_goals`, `program_goal_course_goal` | 0 → 0 | NULL = |

**Per-row checksums** for users 1–3, programs 1–2, courses 1, 2 and 1002–1004, course goal 1, and the 4 links are **identical** after the migration and after the tests. No application data changed.

## 5. Delete test (through the application, Admin `obe-phase135-admin@test.invalid`)

The app ran on the reviewed build with the `OBE` connection; `sys.dm_exec_sessions` showed its session on `OBE`.

| Program | State before | Request | Result |
|---|---|---|---|
| `TEST-P135` (id 2) | 2 courses (1002, 1003), 2 links, 0 CLOs, 0 users | `POST /Program/DeleteProgram id=2` | **409**, PC-R12 message: "This program cannot be deleted because it is linked to courses…" |
| `TEST-OBE-P1` (id 1) | 2 courses (1, 2), 2 links, **1 CLO**, 3 users | `POST /Program/DeleteProgram id=1` | **409**, "users are still registered under it…" |

After both attempts the program, courses, CLO and link rows are **all unchanged** (§4). App log: only the expected "https port" warning.

**What the test shows:**
- Both refusals came from the application's guards, which run before the database. For `TEST-P135` it was the links guard (PC-R12); for `TEST-OBE-P1` it was the users guard.
- The new NO ACTION rule is the safety net behind those guards. Its effect is shown by the metadata in §4: the delete rule is NO_ACTION and the key is trusted.
- Getting the database itself to refuse would need a program with courses but no links and no users. No such record exists, and making one would change data. A database-level test inside a transaction that is always rolled back is possible, but needs separate approval.

## 6. Restrictions kept

| Restriction | Status |
|---|---|
| Other migrations | None |
| CSV import / Phase 16.8 | Not done |
| Authentication / Security / code | Not modified in this step. No code errors appeared |
| Databases or backups deleted | None. All earlier backups are still in place |
| `OBE_Phase16_4_Test`, `OBE_Phase10_2_Test` | Not touched (read-only check: `OBE_Phase16_4_Test` still CASCADE and 3 migrations) |
| Git | No stage, commit, push, reset or clean. Status is the same as after the preparation step, plus the two Phase 16.7 reports |
| Source files | CSV `0D83E5C4…` and ZIP `007E4EC4…`, unchanged |

## 7. Rollback (not done, needs separate approval)

- **Undo the migration:** `dotnet ef database update 20261209204327_AddProgramCourses`. Its Down step restores CASCADE.
- **Or restore the §2 backup** (`RESTORE DATABASE [OBE] … WITH REPLACE`, after stopping the app).

**Status:** done; stopped for review. Phase 16.8 not started.
