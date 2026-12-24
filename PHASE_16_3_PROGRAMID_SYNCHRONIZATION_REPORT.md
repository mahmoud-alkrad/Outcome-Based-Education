# Phase 16.3 — Course.ProgramId Synchronization (IP16-D1) Report

Date: 2026-12-10 · Branch `feature/openai-chat-integration` · HEAD `cd1f119`
Database: `OBE` on `DESKTOP-JB6SO1P` (local development, Standard Developer Edition).

**Result:**
- Every application write that creates, edits, links or unlinks a course now sets `Course.ProgramId` from its `program_courses` links, in the same transaction as the link changes:
  - one link: that program
  - no links: `NULL`
  - two or more links: `NULL`
- Course 1002 was synchronised to `ProgramId = 2`.
- After the tests, every course is consistent (0 inconsistent rows).

**Checks:**
- Build: 0 errors, 0 warnings.
- No pending EF model changes, no migration.

## 0. Decisions taken before implementation (user answers in this phase)

| Question | Answer |
|---|---|
| C1 (Phase 13.3: a course with `ProgramId` X cannot be linked to Y) | **Replaced by the synchronisation rule** (Phase 16.0 gate G3). C1's intent is kept: a stored `ProgramId` that names a program the course is not linked to is refused, never overwritten |
| Database writes for verification | **Approved with a backup:**<br>• a COPY_ONLY + CHECKSUM backup first<br>• fix course 1002 through `EditCourse`<br>• runtime tests only on the Phase 13.5 records (`TEST-P135`, `TEST-C135-A/B/D`)<br>• a temporary link to `TEST-OBE-P1` allowed for the Shared case, then removed<br>• `TEST-OBE-C1/C2` not touched, nothing deleted |

## 1. Write paths inspected

| Path | Before | After (Phase 16.3) |
|---|---|---|
| `CourseController.CreateCourse` | Set `ProgramId` only, no link | With a program, also adds its `ProgramCourse` link in the same `SaveChanges`. Without one, no links and `ProgramId = NULL` |
| `CourseController.EditCourse` | Wrote `ProgramId` from the form, with checks C2 (mismatch) and C3 (CLOs) | Turns the Program field into a target set of links, adds or removes the differences, and **derives** `ProgramId` from the target. Serializable transaction |
| `ProgramCourseController.LinkProgram` | Added the link only (C1 refused any other program) | Adds the link and synchronises `ProgramId` in one serializable transaction. A second program is allowed (Shared, `ProgramId = NULL`), subject to SC2 |
| `ProgramCourseController.UnlinkProgram` | Removed the link only | Removes the link, synchronises `ProgramId`, and applies D3. Serializable transaction |
| `CourseController.DeleteCourse`, `ProgramController.DeleteProgram` | Unchanged (they refuse while links exist) | Unchanged |
| Other writes of `Course.ProgramId` | None (checked with grep across `Controllers` and `Services`) | None |

### How `EditCourse` reads the Program field
The form shows the stored, synchronised `ProgramId`.

| Program field sent | Current links | Result |
|---|---|---|
| Unchanged | any | Links kept. `ProgramId` re-derived: null with one link becomes that program. A legacy `ProgramId` with no link gets its link, as under the D4 rule |
| Cleared | e.g. {X} | Link to the shown program removed. Other links stay |
| Changed to P | only the shown program, or none | Target {P}: the old link is removed and P's link added |
| Changed to P | the course is linked to another program (e.g. Shared) | **409** `CourseLinksMismatchMessage` (from C2). A shared course's links are managed with Link and Unlink |

## 2. Protections kept

| Rule | Where | Status |
|---|---|---|
| **C1 intent** | Link, Unlink, Edit: a stored `ProgramId` that is not among the links → 409 `CourseProgramOutOfSyncMessage` / `LegacyProgramMismatchMessage` | Kept. The literal C1 was replaced, as decided |
| **SC2 / PC-4** | Link and Edit: a course with CLOs may only gain the first link that records its current program | Kept, and now also covers Edit |
| **PC-R13** | Unlink: refused while CLO→PLO mappings to that program exist. Edit: refused when removing links that have mappings | Kept |
| **IP16-D3** | Unlink and Edit: the last link of a course with CLOs cannot be removed → 409 `LastLinkHasClosMessage` | **New** |
| **C3 (PID-03)** | Edit: clearing the program of a course with CLOs | Kept unchanged, before the new checks |
| **NEW-02** | Edit: changing the program while CLOs are mapped | Kept unchanged |
| **NEW-03** | `CourseGoalController.EditCourseGoal` | Not modified. See §6 |
| Duplicate link | Link → 409 | Kept |
| `AdminOnly` | Link, Unlink, Edit, Create | Unchanged |

## 3. Files changed in this phase

| File | Change |
|---|---|
| `OBE/Services/CourseProgramScope.cs` | +12 / −1: `static int? DeriveProgramId(IReadOnlyCollection<int>)`, the one place for the D1 rule. It is a pure calculation; the service still writes nothing. Header comment updated |
| `OBE/Controllers/CourseController.cs` | +103 / −10: injects `CourseProgramScope`; Create adds the link; Edit synchronises in a transaction; `ResponseCopy`, so the JSON response keeps its earlier shape and avoids a course→links→course cycle |
| `OBE/Controllers/ProgramCourseController.cs` | +47 / −9: serializable transactions in Link and Unlink; C1 replaced by its intent; D3; `SyncProgramId`; header comment corrected (it no longer says `ProgramId` is never read) |
| `OBE/Validation/InputValidation.cs` | +16: three bilingual messages (`LastLinkHasClosMessage`, `CourseHasClosReclassifyMessage`, `CourseProgramOutOfSyncMessage`) |
| `PHASE_16_3_PROGRAMID_SYNCHRONIZATION_REPORT.md` | New (this report) |

Unchanged:
- `Program.cs`: only the 2 Phase 16.1 lines.
- Authentication, Security, `UserController`, the views and the models.
- Migrations and the snapshot.

## 4. Build and model

- **Build:** `dotnet build` with the Dev Kit environment workaround: **0 errors, 0 warnings**. The first build failed on a missing `using Microsoft.EntityFrameworkCore;`, which was added.
- **Model:** `dotnet ef migrations has-pending-model-changes`: **"No changes have been made to the model since the last migration."**
- **Tests:** there is no automated test project (unchanged since Phase 16.1), so no new framework was added. The behaviour was checked at runtime (§5).

## 5. Data actions and runtime tests

### Backup (before any write)
- **File:** `C:\Program Files\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSQL\Backup\OBE_pre_Phase16_3_Sync_20261210_004215.bak`
- **Options:** COPY_ONLY, CHECKSUM. 706 pages; 5,857,280 bytes.
- **Verification:** `RESTORE VERIFYONLY`: "The backup set on file 1 is valid."
- **New file:** it did not exist before; 1 entry in msdb.

### Tests (Phase 16.3 build, Admin `obe-phase135-admin@test.invalid` unless stated)

| # | Case | Response | State after |
|---|---|---|---|
| S1 | **Sync course 1002**: `EditCourse` with the same fields and `programId = 2` | 200 | `program_id = 2`, links {2} ✅ |
| T1 | Link 1004 → 2 (0 → 1) | 200 | `program_id = 2`, links {2} ✅ |
| T2 | Link 1004 → 1 (1 → 2, **Shared**) | 200 | `program_id = NULL`, links {1, 2}; `GetCourseLinks` = **Shared** ✅ |
| T3 | Edit the shared 1004 with `programId = 2` | **409** mismatch | Unchanged ✅ |
| T4 | Edit the shared 1004 with the Program field empty | 200 | Links {1, 2} kept, `NULL` ✅ |
| T5 | Delete 1004 while it is linked | **409** | Unchanged ✅ |
| T6 | Unlink 1004 from 1 (2 → 1) | 200 | `program_id = 2`, links {2} ✅ |
| T7 | Unlink 1004 from 2 (1 → 0) | 200 | `NULL`, no links ✅ |
| T8 | Edit 1004 with `programId = 2` (0 → 1) | 200 | `2`, links {2} ✅ |
| T9 | Edit 1004 with `programId = 1` (move) | 200 | `1`, links {1} ✅ |
| T10 | Edit 1004 with the Program field empty (1 → 0) | 200 | `NULL`, no links ✅ |
| T11 | Duplicate link 1002 → 2 | **409** | — |
| T12 | `courseId = 0`, `courseId = abc` | **400** ×2 | — |
| T13 | Missing course, program or link | **404** ×3 | — |
| T14 | Instructor calls `LinkProgram` | **403** | Unchanged ✅ |
| T15 | Edit with `programId = abc` | **400** | Unchanged ✅ |

The `EditCourse` responses keep the earlier JSON shape: `id, programId, code, nameAr, nameEn, createdAt, updatedAt, mark`, plus empty navigation properties.

### Required checks

| Course | Required | Actual |
|---|---|---|
| 1 `TEST-OBE-C1` | `ProgramId = 1`, one link | ✅ (row unchanged) |
| 2 `TEST-OBE-C2` | `ProgramId = 1`, one link | ✅ (row unchanged) |
| 1002 `TEST-C135-A` | `ProgramId = 2` | ✅ |
| 1003 `TEST-C135-B` | `ProgramId = 2`, one link | ✅ (row unchanged) |
| 1004 `TEST-C135-D` | No links, `NULL` | ✅ (back to its original state) |

A read-only query counted courses whose `ProgramId` differs from the value derived from their links: **0**.

### Before/after comparison (`CHECKSUM_AGG` and per-row checksums)
- **Changed rows:** only courses **1002** (`program_id` NULL → 2, `updated_at`) and **1004** (`updated_at` only: its links were added and then removed).
- **Unchanged:** courses 1, 2 and 1003; programs 1 and 2; users 1–3; `course_goals`.
- **`program_courses`:** same 4 rows and same checksum (1004's temporary links were removed).
- **Other:** all other tables are unchanged, and the migration history is unchanged (3).

## 6. Not verified, and known limitations

1. **The guards that need a course with CLOs (D3, SC2/PC-4, C3, PC-R13) were not tested at runtime.** The only course with a CLO is `TEST-OBE-C1`, which the approval excludes, and this phase may not create CLOs. They were checked by code review:
   - D3 in Unlink and Edit
   - SC2 in Link and Edit
   - C3 and NEW-02 unchanged
2. **C1 intent (a `ProgramId` that disagrees with the links):** after the sync no course is in that state, and creating one would need direct SQL. Checked by code review only.
3. **`CreateCourse` with a program** was not tested at runtime. It would create a new record that this phase may not delete. Checked by code review: the link is added through the navigation property in the same `SaveChanges`.
4. **NEW-03 (moving a CLO between courses)** still compares `Course.ProgramId`. Two shared courses both have `NULL`, so they look equal.
   - This is not reachable today: SC2 stops a course with CLOs from becoming shared, and the application has no endpoint that creates CLO→PLO mappings.
   - Moving NEW-03 onto the links (`IsLinkedToAllPrograms`) is Phase 16.4 work, and it was not done.
5. **Concurrency:** the transactions are `Serializable` and cover the read of links and the writes. Without a CC2 index, the duplicate course-code limitation is unchanged.
6. **Changes outside the application** (direct SQL or a future import) are not synchronised automatically. Stage 2 import must follow IP16-D6.
7. **Pending:** these rules are not yet recorded in the approved design document.
   - C1 replaced by its intent
   - D3 in Edit
   - Edit reads the Program field as the single requested program

## 7. Restrictions kept

| Restriction | Status |
|---|---|
| Phase 16.4 / 16.5 / 16.7 / 16.8 | Not started |
| CSV import | None |
| Migration | None created or applied |
| Authentication / Security | Not modified |
| Records deleted | None |
| Git | No stage, commit, push, reset or clean. Git status is the same as at the start of the phase, apart from this report |
| Source files | Names CSV MD5 `0D83E5C4…` and dataset ZIP MD5 `007E4EC4…`, unchanged |

## 8. Rollback

- **Code:** the copies of the 4 files from before this phase are in the session scratchpad (`p163/`).
- **Data, option 1:** `EditCourse` on 1002 with an empty Program field would remove its link, which is a different state. The original state ("ProgramId NULL with one link") cannot be produced under the new rule.
- **Data, option 2:** restore the §5 backup.

Each option needs separate approval.

**Status:** stopped for review. Phase 16.4 not started.
