# Phase 16.2 — Approved ProgramCourses Backfill (IP16-D4) Report

Date: 2026-12-10 (local) · Branch `feature/openai-chat-integration` · HEAD `cd1f119`
Database: `OBE` on `DESKTOP-JB6SO1P` (SQL Server Standard Developer Edition, local development).

**Result:**
- Exactly the two approved links were created through the Admin endpoint: (program 1 → course 1) and (program 1 → course 2).
- A fresh copy-only backup was taken first and passed `RESTORE VERIFYONLY`.
- Nothing else in the database changed.

No CSV import, migration, code, authentication or Git change.

---

## 1. Preconditions (checked before any write)

| # | Check | Result |
|---|---|---|
| 1 | Target database | `@@SERVERNAME = DESKTOP-JB6SO1P`, `DB_NAME() = OBE`, Standard Developer Edition: the verified local development database (same as Phases 13.4–13.5) ✅ |
| 2 | Migration history | `InitialCreate`, `Obe19MarkPrecision`, `AddProgramCourses`, as expected ✅ |
| 3 | Target links absent | `program_courses` held only (2, 1002) and (2, 1003). Count of (1, 1) and (1, 2): **0** ✅ |
| 4 | Target records as approved | Course 1 `TEST-OBE-C1`: `program_id = 1`, 1 CLO, 0 mappings. Course 2 `TEST-OBE-C2`: `program_id = 1`, 0 CLOs, 0 mappings. Program 1 `TEST-OBE-P1` exists ✅ |
| 5 | Data unchanged since earlier phases | Row checksums for user 1, courses 1–2 and program 1 match the Phase 13.5 values (−739375629, −1589737960, −1839280616, 1417397428) ✅ |
| 6 | Backup and verification | §2 ✅ |

Notes on the preflight:
- The first preflight batch was rejected because I named a column that doesn't exist (`programs.is_active`). It was a read-only `SELECT`, so nothing ran. It was re-run without that column.

No discrepancy or conflict was found, so I proceeded.

## 2. Backup

| Item | Value |
|---|---|
| File | `C:\Program Files\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSQL\Backup\OBE_pre_Phase16_2_Backfill_20261210_003021.bak` |
| Type | Full, **`COPY_ONLY`**, **`WITH CHECKSUM`** |
| Database | `OBE` |
| Finished | 2026-12-10 00:30:36 (local) |
| Result | `BACKUP DATABASE successfully processed 706 pages` |
| Verification | `RESTORE VERIFYONLY … WITH CHECKSUM`: **"The backup set on file 1 is valid."** |
| File present / size | `sys.dm_os_file_exists` = 1; **5,885,952 bytes** (backup set 5,857,280) |
| msdb record | type D, `is_copy_only` 1, `has_backup_checksums` 1 |
| No overwrite | Checked that the file did not exist before; msdb shows **1** backup ever written to this path |

**The first backup statement was rejected by SQL Server before it ran.** I had combined the conflicting options `FORMAT` and `NOINIT` (error 3031).
- No backup started, no file was created, and nothing was written to the database.
- The statement was reissued with the same options that worked in Phase 13.4 (`COPY_ONLY, CHECKSUM`), to the same new, still non-existent path.
- This was a mistake in how I wrote the command, not a backup or verification failure, so the stop condition did not apply.

The earlier backup `OBE_pre_AddProgramCourses_20261209_235837.bak` (Phase 13.4) is still in place.

## 3. Execution

The application was started unchanged (the Phase 16.1 build, Development environment). As the Phase 13.5 test Admin:

| Step | Request | Response |
|---|---|---|
| Before | `GET /ProgramCourse/GetCourseLinks?courseId=1` | 200 `{"courseId":1,"classification":"Unassigned","links":[]}` |
| Before | `GET /ProgramCourse/GetCourseLinks?courseId=2` | 200 `{"courseId":2,"classification":"Unassigned","links":[]}` |
| Link 1 | `POST /ProgramCourse/LinkProgram` `courseId=1&programId=1` (antiforgery header) | **200** "Program linked to the course." |
| Link 2 | `POST /ProgramCourse/LinkProgram` `courseId=2&programId=1` | **200** "Program linked to the course." |

Both requests passed the endpoint's existing rules unchanged:
- The legacy-mismatch guard C1: `program_id` 1 = target 1.
- The SC2 guard for course 1, which has a CLO: this is the first link and it matches the course's current program.

No other request wrote data. The app log has 0 errors. The app was stopped afterwards.

## 4. Verification After

### Links and classification

| Course | Links | Classification (`GetCourseLinks`) |
|---|---|---|
| 1 `TEST-OBE-C1` | (1 → `TEST-OBE-P1`), created 2026-12-09T21:30:57.82 UTC | **ProgramSpecific** |
| 2 `TEST-OBE-C2` | (1 → `TEST-OBE-P1`), created 2026-12-09T21:30:58.42 UTC | **ProgramSpecific** |

`program_courses` now holds (1, 1), (1, 2), (2, 1002) and (2, 1003).

### Before/after comparison (all tables, row counts and `CHECKSUM_AGG`)

| Table | Rows before | Rows after | Checksum |
|---|---|---|---|
| `program_courses` | 2 | **4** | changed (expected: +2 rows) |
| `users` | 3 | 3 | identical |
| `courses` | 5 | 5 | identical |
| `programs` | 2 | 2 | identical |
| `course_goals` | 1 | 1 | identical |
| `__EFMigrationsHistory` | 3 | 3 | identical |
| `college_goals`, `college_goal_program_goal`, `course_instructors`, `program_goals`, `program_goal_course_goal` | 0 | 0 | identical |

**Per-row checksums:** all 11 rows of `users` (1–3), `courses` (1, 2, 1002–1004), `programs` (1, 2) and `course_goals` (1) are **identical** before and after. Courses 1 and 2 keep `program_id = 1` and `updated_at = 2026-11-30T20:12:55`; they were not modified. The existing links (2, 1002) and (2, 1003) are unchanged.

### Consistency after the backfill (read-only)

- Every course whose `program_id` is set now has the matching link: courses 1, 2 and 1003.
- Course 1002 (`TEST-C135-A`) is still "null but linked" (no Program value, 1 link). This is outside D4 and is handled by 16.3 (D1 synchronisation).

## 5. Restrictions Kept

| Restriction | Status |
|---|---|
| CSV import | None |
| Phase 16.3 / 16.4 / later | Not started |
| Migration | None created or applied (history unchanged) |
| Test records | None deleted or modified. Only the two approved links were added |
| Authentication / Security | Not modified |
| Code | Not modified (the running build is the reviewed Phase 16.1 build) |
| Git | Status identical before and after, apart from this new report. No stage, commit, push, reset or clean |
| Source data | Names CSV MD5 `0D83E5C4…`, dataset ZIP MD5 `007E4EC4…`, unchanged |

## 6. Rollback

Not needed, and not done.

- **Option 1, through the app:** as Admin, `POST /ProgramCourse/UnlinkProgram` for (1, 1) and (1, 2). This removes only the links. Course 1's CLO has no PLO mappings, so the PC-R13 guard allows it.
- **Option 2, full restore:** restore the backup in §2 (`RESTORE DATABASE [OBE] FROM DISK = N'…OBE_pre_Phase16_2_Backfill_20261210_003021.bak' WITH REPLACE`), after stopping the app. This discards every change made after 00:30:36.
- Both need separate approval.

**Status:** stopped for review. Phase 16.3 not started.
