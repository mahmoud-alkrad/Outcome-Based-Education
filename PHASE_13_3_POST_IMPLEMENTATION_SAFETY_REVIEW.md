# Phase 13.3 — Post-Implementation Safety Review

Date: 2026-12-09 · Branch `feature/openai-chat-integration` · HEAD `cd1f119`
Paths are relative to `Outcome-Based-Education-OBE-system-main/OBE/`. Line numbers are for the working copy after the Phase 13.3 corrections.

**No database connection, no SQL executed, no migration applied, no data imported, no Git operation.**

---

## Summary

| Review | Result |
|---|---|
| 1. Migration | **PASS**, no discrepancies |
| 2. Runtime safety before migration | **FAIL**: course delete, program delete and some course edits fail while `program_courses` is absent. Fixed by deployment order, not code |
| 3. ProgramCourses integrity | **PASS after correction**: 3 small guards added for IP16 and PID-03. Transitional limits remain (§3.3) |
| 4. Course.Mark NULL | **PASS** |
| 5. Course.Code | **PASS**, with a documented concurrency limit |
| 6. Build and static verification | **PASS**: 0 errors, 0 warnings; model matches the migration; no existing change lost |

- **Migration safe to approve for later application:** yes.
- **This build safe to run against the current (unmigrated) database:** **no**. Apply the migration first, or keep running the previous build.

---

## Review 1 — Migration: PASS

Files:
- `Migrations/20261209204327_AddProgramCourses.cs`
- `Migrations/20261209204327_AddProgramCourses.Designer.cs`
- `Migrations/AppDbContextModelSnapshot.cs`

| Check | Evidence | Result |
|---|---|---|
| Only `program_courses` is created | `Up` has one `CreateTable` (line 14) and one `CreateIndex` (line 39), nothing else | Pass |
| Composite key `(program_id, course_id)` | `PrimaryKey("PK_program_courses", x => new { x.program_id, x.course_id })` (line 24); `AppDbContext.cs:243` | Pass |
| Both foreign keys NO ACTION | `ReferentialAction.Restrict` (lines 30, 36). The offline script shows `ON DELETE NO ACTION` for both | Pass |
| `created_at` is the only extra column | Columns: `program_id`, `course_id`, `created_at datetime2 NULL DEFAULT getdate()` (lines 18–20) | Pass |
| Nothing else altered | Snapshot diff has **0 removed lines**. It adds only the `ProgramCourse` entity, its 2 relationships and 2 navigations | Pass |
| Designer matches snapshot | Model bodies compared: identical | Pass |
| `Down` | One `DropTable("program_courses")` (line 48) | Pass |
| Model has no further pending changes | `dotnet ef migrations has-pending-model-changes`: "No changes have been made to the model since the last migration." (offline check) | Pass |

Additional index: `IX_program_courses_course_id` on `course_id`, as designed.

---

## Review 2 — Runtime Safety Before Migration: FAIL (deployment order)

Every query against `ProgramCourses` in the application:

| Location | When it runs | Without the table |
|---|---|---|
| `Controllers/CourseController.cs:196` (`DeleteCourse`) | Every delete of an existing course | **Fails**: SQL "Invalid object name" error, not caught, handled by `UseExceptionHandler` (`Program.cs:178`), so the user gets the error page or a 500. **Regression**: course delete worked before |
| `Controllers/ProgramController.cs:153` (`DeleteProgram`) | Every delete of an existing program that passes the user and mapping checks | **Fails** the same way. **Regression** |
| `Controllers/CourseController.cs:160–161` (`EditCourse`, added in 13.3) | Only when the edit sets the program to a different, non-empty value | **Fails** for those edits. Edits that keep the program, or clear it, don't touch the table |
| `Controllers/ProgramCourseController.cs:61, 99, 126, 143` | Link endpoints | Fail; new feature, no existing behaviour lost |

Not affected: course list (`CourseController.cs:64` includes only `Program`), course create, all other pages. No query uses `Include(… ProgramCourses)` and lazy loading is not enabled.

**Safest deployment order:**
1. Keep the currently deployed build running.
2. Back up the database.
3. After approval, apply `AddProgramCourses`. It only creates an empty table and is reversible through `Down`.
4. Deploy this build.
5. Smoke-test: course delete, program delete, course edit with a program change.

**Code correction considered and not made:** making the pre-checks tolerate a missing table would mean catching database errors or querying the schema at runtime. That hides real failures and adds behaviour that isn't needed once the migration exists. The order above is safer and needs no code.

---

## Review 3 — ProgramCourses Integrity: PASS after correction

### 3.1 Checks

| Requirement | Evidence | Result |
|---|---|---|
| One Course row per course | Links are a separate table with a key on `(ProgramId, CourseId)`; no code copies `Course` rows (`ProgramCourseController.cs:126`) | Pass |
| 1 link = ProgramSpecific, more than 1 = Shared, 0 = Unassigned | `ProgramCourseController.cs:73` (`links.Count switch`) | Pass |
| No inference from category, type or code | No code creates links except `LinkProgram`, which needs an explicit Admin call. There are no category or type fields in `Course` | Pass |
| Admin-only | Class-level `[Authorize(Policy = AppPolicies.AdminOnly)]` (`ProgramCourseController.cs:13`), plus the global auth and antiforgery filters | Pass |
| Duplicate links rejected | `ProgramCourseController.cs:103–106` returns 409; a race hits the primary key, `TrySaveChanges` returns 409 | Pass |
| Unlink does not delete the course | `ProgramCourseController.cs:154` removes only the link | Pass |
| Unlink blocked while that program's CLO→PLO mappings exist | `ProgramCourseController.cs:146–152` | Pass |
| No orphan links on delete | Pre-checks at `CourseController.cs:196` and `ProgramController.cs:153` (including courses removed by the existing `courses.program_id` cascade); both foreign keys are NO ACTION as a backstop | Pass |
| Legacy `Course.ProgramId` and links cannot silently contradict | **Failed before 13.3**, fixed below | Pass after fix |

### 3.2 Corrections made (Phase 13.3)

| ID | File and line | Problem found | Correction |
|---|---|---|---|
| C1 (IP16) | `ProgramCourseController.cs:107–112` | `LinkProgram` allowed linking a course whose `Course.ProgramId` = X to program Y. The course would then say "program X" in its Program field and "program Y" in its links | Refused with 409 `LegacyProgramMismatchMessage` when `ProgramId` is set and differs. A course with no legacy program can still be linked to any number of programs |
| C2 (IP16) | `CourseController.cs:157–164` | `EditCourse` allowed changing the Program field to Y while the course was linked to other programs | Refused with 409 `CourseLinksMismatchMessage` when the new program differs from the current one and the course has a link to any other program. Queried only for that case |
| C3 (PID-03, SC2) | `CourseController.cs:150–156` | A course with CLOs but no PLO mappings could be switched to "no program" in one edit, reclassifying it without the SC2 review (NEW-02 only covers mapped CLOs) | Refused with 409 `CourseHasClosProgramMessage` when the course has a program, the edit clears it, and the course has CLOs |

Messages are bilingual (`CourseController.cs` around lines 108–117; `ProgramCourseController.cs` constants).

- `Course.ProgramId` was not removed, and no values were migrated.
- IP7 (nullable `programId`), NEW-02 (`CourseController.cs:144–149`) and NEW-03 (`CourseGoalController.cs:101–110`) are unchanged.

### 3.3 Remaining transitional limits (IP16, not corrected)

- **State that remains possible:** a course with `ProgramId = null` and exactly one link. Links say ProgramSpecific; legacy code treats `null` as no program or shared. This is the intended state for imported courses until IP16 decides whether `ProgramId` is set on import. It is not a contradiction of two different programs, but:
  - `DeleteProgram`'s cross-program mapping check (`ProgramController.cs:146–147`), NEW-02 and NEW-03 still decide scope from `Course.ProgramId`, not from links.
  - CLO/PLO mapping scope is not yet link-aware (O18, O20 pending).
- **Clearing a legacy program while links remain:** a course with `ProgramId = X`, a link to X and no CLOs can have its program cleared; it stays linked to X. This is consistent, not contradictory.
- **Race conditions:** the C1 and C2 checks are application-level; two simultaneous Admin requests could pass both. Low risk with a single Admin.
- **No SC2 review mechanism yet (SC-T1).** Courses with CLOs therefore cannot be reclassified through the application at all, which is the conservative outcome.

---

## Review 4 — Course.Mark NULL: PASS

| Check | Evidence | Result |
|---|---|---|
| Missing mark becomes NULL | Bound as `decimal? Mark` (`CourseController.cs:70, 122`); stored as given (`:92`, `:169`); no default in the entity or `AppDbContext` | Pass |
| Empty is not converted to 0 | Client sends `Mark` only when present (`GetAllCourse.cshtml:303, 320`); server `null` passes `IsValidMark` (`InputValidation.cs:57–60`) | Pass |
| Valid decimals accepted | `IsValidMark`: `|mark| < 10^16` and at most 2 decimals; client `step="0.01"` (`GetAllCourse.cshtml:139`) and the precision check at `:309` | Pass |
| Invalid input rejected | Non-numeric text: model-binding error → 400 (`CourseController.cs:30`); client `validity.badInput` (`GetAllCourse.cshtml:304`). Over 2 decimals or out of range → 400 (`CourseController.cs:46`) | Pass |
| NULL course can be edited and saved again | Edit form fills `''` for null (`GetAllCourse.cshtml:273`); saving sends no `Mark`, so it binds to null and is valid | Pass |
| Display | `—` for null, without pass/fail colour (`GetAllCourse.cshtml:238`) | Pass |
| No CLO/PLO/grade calculation changed | `Mark` appears only in `CourseController`, `InputValidation` and `GetAllCourse.cshtml`; no calculation code exists or was changed | Pass |

Not verified at runtime (needs the database).

---

## Review 5 — Course.Code: PASS (with a limitation)

- **Create:** `CourseController.cs:79`, `_db.Courses.Any(c => c.Code == Code)` → 409 `DuplicateCourseCodeMessage`.
- **Edit:** `CourseController.cs:135`, `Any(c => c.Code == Code && c.Id != id)` excludes the current course, so saving a course with its own code works.
- **Scope:** system-wide, independent of program (CC1, CC3). Same 409 pattern as `ProgramController`.
- **Normalisation (unchanged):** compared in SQL Server under `SQL_Latin1_General_CP1_CI_AS` (CC5), so case and trailing spaces are ignored, leading spaces are not. Codes are stored as typed.

**Concurrency limitation:** without the CC2 unique index (waiting on CC6 / IP6), two simultaneous create or edit requests with the same code can both pass the check and both be saved. Only the database index closes this. The import (IM3) must also re-check codes inside its transaction.

---

## Review 6 — Build and Static Verification: PASS

| Check | Result |
|---|---|
| Build (VS Code Dev Kit variables unset for the command only, as in Phase 13.2) | **Succeeded: 0 errors, 0 warnings**, after the 13.3 corrections |
| `dotnet ef migrations has-pending-model-changes` | No pending changes; the 13.3 corrections didn't affect the model |
| Tests | Not run: no test project exists, and none may touch the database |
| Runtime and UI checks | Not run (need the database) |
| Existing work preserved | Compared with the pre-Phase-13.2 copies, the only line removed from `CourseController.cs` is the old OBE-19 "required mark" comment replaced in 13.2. The nullable-`programId` hunks (3 `int? programId` sites), the shared-course UI, NEW-02 and NEW-03 are present. Authentication files untouched |
| Source data | Names CSV MD5 `0d83e5c4…` and dataset zip MD5 `007e4ec4…` unchanged |

Tracked diff now: **9 files, 457 insertions, 34 deletions**. That is the Phase 13.2 diff plus the 24 lines of 13.3 corrections in `CourseController.cs`.

`git status`: same 22 entries as after Phase 13.2, plus this report. No staging, commit, push, pull, reset, checkout, clean or stash.

---

## Files Changed in Phase 13.3

| File | Change |
|---|---|
| `Controllers/CourseController.cs` | C2 and C3 guards plus two messages |
| `Controllers/ProgramCourseController.cs` | C1 guard plus one message |
| `PHASE_13_3_POST_IMPLEMENTATION_SAFETY_REVIEW.md` | **New**: this report |

The C1–C3 corrections are not yet recorded in `PHASE_12_3_DATABASE_DESIGN_APPROVED.md`; they implement PC-R9, PC-R13 and SC2 without changing any decision.

---

## Remaining Blockers

1. **Migration approval and application**, in the order in Review 2, before this build runs against the database.
2. **IP16:** make the existing `ProgramId`-based guards and the CLO/PLO mapping scope link-aware, and decide whether imported courses get `ProgramId`.
3. **SC-T1:** the SC2 review mechanism for reclassifying courses with CLOs.
4. **IP6 / CC2:** unique index on `courses.code` and its CC6 plan; this also closes the concurrency gap.
5. **IP14:** the Cascade on `courses.program_id`.
6. **Import:** IP9 (mechanism and staging), IP10 (report storage), and Admin's program selection for the 73 courses.
7. No Admin UI for links yet; there are no automated tests, and nothing has been checked at runtime.
8. All Phase 13.x changes are uncommitted and await review.

**Status:** stopped for review. Migration not applied, no data imported.
