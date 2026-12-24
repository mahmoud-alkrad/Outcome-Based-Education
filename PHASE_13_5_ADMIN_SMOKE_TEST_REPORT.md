# Phase 13.5 — Admin Provisioning & Application Smoke Test Report

Date: 2026-12-10 · Branch `feature/openai-chat-integration` · HEAD `cd1f119`
Database: `OBE` on `DESKTOP-JB6SO1P` (SQL Server Developer Edition, local development).

**Result:**
- Both test accounts were created through normal registration; only the test Admin was promoted (Approach D).
- The temporary bootstrap code was removed.
- 36 smoke tests passed (29 Admin, 7 Instructor), 0 failed, 6 skipped or not covered (§6).
- No existing user or record was changed.
- No curriculum data was imported.

**No passwords or secrets appear in this report.**

---

## 1. Preflight

| Check | Result |
|---|---|
| Branch / HEAD | `feature/openai-chat-integration` / `cd1f119` |
| Git status | 25 entries, the same as after Phase 13.5.1. Tracked diff: 9 files, +457 / −34 (unchanged since Phase 13.3) |
| Database identity | `@@SERVERNAME = DESKTOP-JB6SO1P`, `DB_NAME() = OBE`, Standard Developer Edition |
| Migration history | `InitialCreate`, `Obe19MarkPrecision`, `AddProgramCourses`: Phase 13.4 still applied |
| Admins | 0 |
| Test emails | Both unused |
| `TEST-P135`, `TEST-C135-A/B/D` | Not present |
| Baseline | Saved per table (row counts and checksums) and per row for `users` id 1, `courses` id 1–2, `programs` id 1 |

No conflicts, so I proceeded.

## 2. Test Accounts

| Account | Created via | Initial role | Final role | Active | `program_id` |
|---|---|---|---|---|---|
| `obe-phase135-admin@test.invalid` (id 2) | `POST /User/Register` with antiforgery token → 302 | Instructor | **Admin** | 1 | 1 (`TEST-OBE-P1`) |
| `obe-phase135-instructor@test.invalid` (id 3) | `POST /User/Register` with antiforgery token → 302 | Instructor | **Instructor** | 1 | 1 (`TEST-OBE-P1`) |

**Passwords:**
- Two separate 32-character random passwords, generated with `RandomNumberGenerator`.
- Stored only in `scratchpad\p135\secret\`, with inheritance removed and access limited to the current Windows user.
- Sent to curl as `--data-urlencode password@<file>`, so never on screen or in a command argument.
- Searching all app logs for either password found **0** occurrences.

**Hashing:** both rows hold ASP.NET Identity v3 hashes, created by the app's normal `UserPasswordService.Hash`.

**Roles now:** exactly **1 Admin** (id 2). The existing user id 1 is unchanged (§7).

## 3. Temporary Bootstrap (Approach D): used and removed

1. Copied `Program.cs` first. SHA-256 `F7EA0714…`; Git showed no changes to it.
2. Added the audited block after the legacy-password block, marked `PHASE-13.5-TEMP-BOOTSTRAP-BEGIN/END`.
   - It runs only when `IsDevelopment()` **and** `DevBootstrap:PromoteToAdminEmail` are set.
   - It refuses if any Admin exists, promotes one named active account, and never handles a password.
3. Built: 0 errors, 0 warnings.
4. Ran **once** with the command-line argument `--DevBootstrap:PromoteToAdminEmail=obe-phase135-admin@test.invalid`. Log: `DevBootstrap: user 2 promoted to Admin.`
5. Stopped, then **restored `Program.cs` from the copy**:
   - SHA-256 back to `F7EA0714…`.
   - `git status` shows no change to `Program.cs`.
   - 0 matches for `DevBootstrap` or `PHASE-13.5-TEMP` in source.
   - No `DevBootstrap__PromoteToAdminEmail` environment variable.
   - No configuration file was touched; the value was passed as a one-run argument only.
6. Rebuilt: 0 errors, 0 warnings; the compiled `OBE.dll` contains no `DevBootstrap` string.
7. Restarted **without** the argument: normal startup, no bootstrap log line.

Login, Register, SetRole, `UserPasswordService`, `AppRoles`, policies and cookie validation were **not modified**.

## 4. Dedicated Test Records (created through the Admin application endpoints)

| Record | ID | Program field | Mark | Links at end |
|---|---|---|---|---|
| Program `TEST-P135` (`Phase 13.5 Test Program` / `برنامج اختبار 13.5`, active) | 2 | — | — | courses 1002, 1003 |
| Course `TEST-C135-A` | 1002 | NULL | NULL | → TEST-P135 |
| Course `TEST-C135-B` | 1003 | TEST-P135 (2) | NULL | → TEST-P135 |
| Course `TEST-C135-D` | 1004 | NULL | NULL | none (linked, then unlinked during tests) |

- Course IDs start at 1002 because of SQL Server's identity cache after a restart. This is expected and harmless.
- **Arabic names:** the first create requests sent the Arabic names through the Windows `curl` command line, which turned them into `?`.
  - This was a problem in my test tooling, not in the application.
  - The program and the 3 courses were corrected through the normal `EditProgram` / `EditCourse` endpoints, with the names sent as UTF-8 from files. They are now stored correctly (first character U+0628 / U+0645).
  - **The 2 test accounts' `name_ar` is still `?????`.** No endpoint edits user names, and direct SQL on users is not allowed. This is cosmetic, and only on test accounts.

## 5. Smoke Tests: Tested and Passed

### Admin (`obe-phase135-admin@test.invalid`)

| # | Test | Expected | Result |
|---|---|---|---|
| A1 | Login | 302 to `/Program/GetProgram` | ✅ 302 |
| A2 | Course list page `GET /Course/GetAllCourse` | 200, with the create/edit modal and Mark field | ✅ 200, modal markup present |
| A3 | Program list `GET /Program/GetProgram` | 200 | ✅ 200 |
| A4 | Create program `TEST-P135` | 200 | ✅ 200 (id 2) |
| A5 | Create course A (no program, no mark) | 200, `Mark` NULL | ✅ 200, DB `mark` NULL |
| A6 | Create course B (program 2, no mark) | 200 | ✅ 200, `program_id` 2, mark NULL |
| A7 | Create course D (no program, no mark) | 200 | ✅ 200 |
| A8 | Re-edit A, B, D with no mark | 200, still NULL | ✅ 200; JSON `"mark":null`, DB NULL |
| A9 | Edit A with `Mark=80.5` | 200, stored 80.50 | ✅ |
| A10 | Edit A with `Mark=80.555` (3 decimals) | 400 | ✅ 400, mark message |
| A11 | Edit A with `Mark=abc` | 400, not NULL | ✅ 400; mark still 80.50 |
| A12 | Edit A with `Mark=` (empty) | 200, back to NULL | ✅ 200, DB NULL |
| A13 | Create with existing code `TEST-C135-B` | 409 | ✅ 409, duplicate-code message |
| A14 | Create with `test-c135-b` (other case) | 409 (case-insensitive collation) | ✅ 409 |
| A15 | Edit A to code `TEST-C135-D` | 409 | ✅ 409 |
| A16 | Edit A keeping its own code | 200 | ✅ 200 |
| A17 | Edit A with `programId=abc` | 400, not NULL | ✅ 400 `Invalid Program ID.`; A unchanged |
| L1 | List links for A, before linking | 200, `Unassigned`, `[]` | ✅ |
| L2 | Link A → TEST-P135 | 200 | ✅ 200, success message |
| L3 | List links for A | 200, `ProgramSpecific`, TEST-P135 | ✅ |
| L4 | Duplicate link A → TEST-P135 | 409 | ✅ 409 |
| L5 | Invalid IDs: link `courseId=0`, link `programId=abc`, unlink `courseId=-1`, list `courseId=0` | 400 | ✅ 400 ×4 |
| L6 | Missing records: link course 999999, link program 999999, list course 999999, unlink a link that doesn't exist (D → 2 before linking) | 404 | ✅ 404 ×4 |
| C1 | Link B (Program field = TEST-P135) → TEST-OBE-P1 | 409 | ✅ 409, legacy-mismatch message. **No row written** |
| C1b | Link B → TEST-P135 (matches its Program field) | 200 | ✅ 200 |
| C2 | Edit A (linked to TEST-P135) to Program field = TEST-OBE-P1 | 409 | ✅ 409, links-mismatch message; A unchanged |
| D1 | Link D → TEST-P135, then `DeleteCourse` D | 409, D kept | ✅ 409; D present |
| D2 | `DeleteProgram` TEST-P135 (has links) | 409, program and courses kept | ✅ 409; program 2, B, A, D present |
| U1 | Unlink D → TEST-P135 | 200, course kept | ✅ 200 "The course was not deleted"; D present, `Unassigned` |

C1 and C2 name `TEST-OBE-P1` as the *target*, because it is the only other program and these rules need one. Both requests were refused, so nothing referencing it was written and its row is unchanged (§7).

### Instructor (`obe-phase135-instructor@test.invalid`)

| # | Test | Expected | Result |
|---|---|---|---|
| I1 | Login | 302 | ✅ 302 |
| I2 | Course list `GET /Course/GetAllCourse` (`AdminOrInstructor`) | 200 | ✅ 200 |
| I3 | `GET /ProgramCourse/GetCourseLinks` | 403 | ✅ 403 |
| I4 | `POST /ProgramCourse/LinkProgram` | 403 | ✅ 403 |
| I5 | `POST /ProgramCourse/UnlinkProgram` (on the linked D) | 403 | ✅ 403; link kept |
| I6 | `POST /Course/CreateCourse` | 403 | ✅ 403; no course `TEST-C135-X` |
| I7 | `POST /Course/EditCourse` (D) | 403 | ✅ 403; D unchanged |

Instructor role after the tests: still **Instructor**. No elevation was attempted.

## 6. Skipped and Failed

| Test | Status | Reason |
|---|---|---|
| C3 (clear program of a course with CLOs) | Skipped | Needs a CLO; CLOs are excluded from this phase. Code-reviewed in `PHASE_13_3_POST_IMPLEMENTATION_SAFETY_REVIEW.md` (C3, `CourseController.cs:150–156`) |
| Unlink blocked by CLO→PLO mappings (PC-R13) | Skipped | Needs CLOs, PLOs and mappings; excluded. Code-reviewed in Phase 13.3 |
| `Shared` classification (2+ links) | Skipped | Would need a link from a test course to `TEST-OBE-P1`, the only other program. Not done, to keep existing records out of the link data. The rule (`ProgramCourseController.cs:73`) was code-reviewed |
| Instructor `DeleteCourse` / `CreateProgram` → 403 | Skipped | Dropped from the run to keep destructive calls to a minimum. Same `[Authorize(Policy = AppPolicies.AdminOnly)]` as I4–I7, which returned 403 |
| Instructor `SetRole` → 403 | Skipped | **Blocked by the session safety check, correctly:** it was an attempt to elevate the Instructor, which you asked me not to make. No request was sent |
| Browser rendering (`—` for NULL mark, form JavaScript) | Not covered | No browser automation used. Server responses and markup were checked; client rendering was code-reviewed in Phase 13.3 |
| **Failed** | **None** | |

## 7. Database Before/After

| Table | Before | After | Difference |
|---|---|---|---|
| `users` | 1 | 3 | +2 test accounts (ids 2, 3) |
| `programs` | 1 | 2 | +`TEST-P135` |
| `courses` | 2 | 5 | +`TEST-C135-A/B/D` |
| `program_courses` | 0 | 2 | +(2, 1002), (2, 1003) |
| `__EFMigrationsHistory` | 3 | 3 | Unchanged |
| `course_goals` | 1 | 1 | Unchanged |
| All other tables | 0 | 0 | Unchanged |

**Existing rows, checksum before = after:**

| Row | Checksum |
|---|---|
| `users` id 1 (Instructor, active, program 1) | −739375629 = −739375629 |
| `TEST-OBE-C1` (program 1, mark 75.00) | −1589737960 = −1589737960 |
| `TEST-OBE-C2` (program 1, mark 75.00) | −1839280616 = −1839280616 |
| `TEST-OBE-P1` | 1417397428 = 1417397428 |

- No link references `TEST-OBE-P1` or `TEST-OBE-C1/C2`.
- No schema change, no migration, nothing deleted.
- App logs from both normal runs: 0 `fail` or exception lines.

## 8. Build

`dotnet build` (Dev Kit variables unset for the command only): **succeeded, 0 errors, 0 warnings**. This was checked with the temporary block and again after removing it; the final build is the one without the block.

## 9. Final Git Status

| Item | State |
|---|---|
| Tracked changes | Unchanged: 9 files, +457 / −34. `Program.cs` not modified |
| Untracked files | The same as before, plus `PHASE_13_5_1_ADMIN_PROVISIONING_AUDIT.md` and this report |
| Pre-existing modified and untracked files | All preserved |
| Source data | Names CSV MD5 `0D83E5C4…` and dataset zip MD5 `007E4EC4…` unchanged |
| Git operations | No stage, commit, push, pull, reset, clean, checkout or stash |

Scratchpad files left in place for later phases (outside the repository):
- `C:\Users\User\AppData\Local\Temp\claude\s\885055917501\scratchpad\p135\secret\` (two passwords, restricted access)
- cookie jars (sessions expire after 30 minutes)
- app logs

## 10. Confirmations

- **No curriculum data was imported.** Dataset V1.5 was not loaded. No CLOs, PLOs, students, enrollments, sections, assessments or marks were created.
- **No existing users or records were modified or deleted.** User id 1, `TEST-OBE-P1`, `TEST-OBE-C1` and `TEST-OBE-C2` are unchanged.
- **Nothing was cleaned up**, as instructed. Still present: both test accounts, `TEST-P135`, `TEST-C135-A/B/D` and the two links.

**Cleanup needs separate approval.** Suggested order, through the app as Admin:
1. Unlink A and B.
2. Delete courses A, B and D.
3. Delete program `TEST-P135`.
4. The test accounts can't be removed through the app (there's no user-delete endpoint). Deactivating or deleting them needs a decision.

**Status:** stopped for review. IP16 and import work not started.
