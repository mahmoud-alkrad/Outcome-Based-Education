# Phase 13.2 — Import Foundation Implementation Report

Date: 2026-12-09 · Branch `feature/openai-chat-integration`
Paths are relative to `Outcome-Based-Education-OBE-system-main/OBE/` unless they are repo-root documents.

**No migration applied. No database connection. No data imported. No Git operation.**

---

## 1. Initial Repository Baseline

| Item | Value | Compared with Phase 13.1 §1 |
|---|---|---|
| Branch / HEAD | `feature/openai-chat-integration` / `cd1f119` | Same |
| Ahead of origin | 4 | Same |
| Modified | `Controllers/CourseController.cs`, `Views/Course/GetAllCourse.cshtml`, `PHASE_12_3_DATABASE_DESIGN_APPROVED.md` | Same (working-copy diff hash unchanged) |
| Untracked | zip archives, `GetAllCourse - Copy.cshtml`, progress backup, import specification, mistyped `AppRoles.cs` file, and `PHASE_13_1_SAFE_IMPORT_PREPARATION_REPORT.md` | Same, plus the 13.1 report (expected) |
| Source files (MD5) | names CSV `0d83e5c4…`, dataset zip `007e4ec4…` | Same before and after this phase |

**Result:** no material difference, so editing went ahead.

Before editing, the files to be changed were copied to `C:\Users\User\AppData\Local\Temp\claude\s\885055917501\scratchpad\p132_backup\`. This copy is temporary and outside the repository.

---

## 2. Decisions Documented

Recorded in `PHASE_12_3_DATABASE_DESIGN_APPROVED.md` (Arabic, the authoritative design document):

| ID | Section | Summary |
|---|---|---|
| EN2 | §2.12 | The 78 English names are approved for this project's import. EN1 wording is kept; a note after the EN1 table says EN2 lifts the "provisional" restriction for this import |
| Q15.7 | §2.12 | EN2 names satisfy Q15.1. The `name_en` requirement is not relaxed (Q15.5) |
| PG1 | §2.13 | `SE` / `هندسة البرمجيات` / `Software Engineering` / `isActive = true` |
| MK8 | §2.14 | `Course.Mark` may be `NULL`. No invented marks, never zero, the column is unchanged, and the mark is not used in calculations. MK1–MK7 are kept. MK8 replaces **MK7.3 only** for this import |
| PC-R1–PC-R13 | §2.15 | ProgramCourses rules exactly as given. PC-D1 from Phase 13.1 is withdrawn because it contradicts PC-R1 |
| — | §2.9 note | Data status updated (shown as an update; the old wording is kept) |
| — | §13.4 update | IP1 and IP3 resolved; IP2, IP4, IP5 and IP7 partly resolved; new item **IP16** (audit of `Course.ProgramId` dependencies and the SC2 review mechanism) |
| — | §14, §15, status | Checklist, history entry and status line updated |

**Representation note (§2.15).** A7 and O11 describe a shared course as `ProgramId = null`. PC-R1–PC-R3 now classify by number of links. The principle is unchanged, and the existing guards still use `Course.ProgramId` until IP16. This is documented, not silently reinterpreted.

**Import specification.** `PHASE_12_3_IMPORT_SPECIFICATION.md` has a short **Revision 3 notice** at the top that points to these decisions. The Revision 2 text is unchanged.

`PHASE_12_3_DESIGN_PROGRESS_BACKUP.md` is unchanged (historical backup).

---

## 3. Files Changed and Why

| File | Status | Why |
|---|---|---|
| `Models/ProgramCourse.cs` | **New** | `ProgramCourse` entity |
| `Models/Course.cs` | Modified (+3) | `ProgramCourses` navigation |
| `Models/Program.cs` | Modified (+3) | `ProgramCourses` navigation |
| `Models/AppDbContext.cs` | Modified (+30) | `DbSet<ProgramCourse>` and the `program_courses` mapping |
| `Controllers/ProgramCourseController.cs` | **New** | Admin-only `GetCourseLinks`, `LinkProgram`, `UnlinkProgram` |
| `Controllers/CourseController.cs` | Modified (on top of the uncommitted IP7 work) | Rejects malformed `programId` and `Mark`, CC3 duplicate check on create and edit, link pre-check on delete, MK8 comment |
| `Controllers/ProgramController.cs` | Modified (+6) | Link pre-check in `DeleteProgram` (PC-R12) |
| `Validation/InputValidation.cs` | Modified | `IsValidMark` accepts `NULL` (MK8); new duplicate-code and link messages |
| `Views/Course/GetAllCourse.cshtml` | Modified (on top of the uncommitted IP7 work) | Mark is optional, `—` is shown for `NULL`, non-numeric marks are rejected, an empty mark is not sent |
| `Migrations/20261209204327_AddProgramCourses.cs` and `.Designer.cs` | **New** (generated) | Migration, for review only |
| `Migrations/AppDbContextModelSnapshot.cs` | Modified (+48, generated) | New entity and navigations only |
| `PHASE_12_3_DATABASE_DESIGN_APPROVED.md` | Modified | §2 above |
| `PHASE_12_3_IMPORT_SPECIFICATION.md` | Modified (untracked) | Revision 3 notice only |
| `PHASE_13_2_IMPORT_FOUNDATION_IMPLEMENTATION_REPORT.md` | **New** | This report |

**Preserved existing work:**
- A line comparison against the pre-edit copies shows the only lines removed from `CourseController.cs` and `GetAllCourse.cshtml` are the old required-Mark lines.
- All pre-existing nullable-`programId` hunks are present.
- NEW-02 (`CourseController`) and NEW-03 (`CourseGoalController`) are unchanged.
- Authentication and `AppRoles` were not touched.

---

## 4. ProgramCourses Implementation

**Schema** (`AppDbContext.cs`, `ProgramCourse.cs`):
- Table `program_courses`.
- Primary key `(program_id, course_id)` (PC-R6).
- `created_at datetime2 NULL DEFAULT getdate()`; the app writes UTC (PC-R7).
- Both foreign keys use `DeleteBehavior.Restrict`, which becomes `ON DELETE NO ACTION` on SQL Server (PC-R8).
- Index `IX_program_courses_course_id`.
- `Course.ProgramId` is not changed, read or written by the link code (PC-R9).

**Endpoints** (`ProgramCourseController`, class-level `[Authorize(Policy = AppPolicies.AdminOnly)]`, plus the global authenticated-user and antiforgery filters):

| Action | Rules |
|---|---|
| `GET GetCourseLinks(courseId)` | ids > 0 (400). Course exists (404). Returns the links plus `classification`: `Unassigned`, `ProgramSpecific` or `Shared` (PC-R1–R3) |
| `POST LinkProgram(courseId, programId)` | ids > 0 (400). Course and program exist (404). Duplicate link (409). **SC2 / PC-R13:** for a course that already has CLOs, only a first link equal to its current `Course.ProgramId` is allowed; any other link would reclassify it and is refused (409). A concurrent duplicate hits the primary key and gets 409 |
| `POST UnlinkProgram(courseId, programId)` | ids > 0 (400). Link exists (404). **PC-R13 / O11:** refused (409) while the course's CLOs are mapped to that program's PLOs. Only the link is removed, never the course (PC-R11) |

**Delete protection (PC-R12):**
- `DeleteCourse` is refused while the course has links.
- `DeleteProgram` is refused while the program has links, **or while any of its own courses (deleted by the existing `courses.program_id` cascade) has links**.
- Both return clear bilingual messages instead of the generic database failure.

**Not done:**
- No Admin UI for links yet; the endpoints return JSON.
- `Course.ProgramId` values were not copied into links. That migration of data isn't proven safe until IP16.

---

## 5. Course.Code Validation

- **Create:** `_db.Courses.Any(c => c.Code == Code)` returns 409 `DuplicateCourseCodeMessage`.
- **Edit:** `Any(c => c.Code == Code && c.Id != id)`, checked before the course is loaded.
- **Scope:** system-wide, regardless of program (CC1, CC3). Same 409 pattern as `ProgramController.cs:54, 99`.

**Current normalisation (unchanged, documented):**
- The comparison runs in SQL Server under the column collation, recorded in CC5 as `SQL_Latin1_General_CP1_CI_AS`, so case and trailing spaces are ignored.
- Leading spaces are not ignored, and codes are stored as typed, without trimming.

**Limitations:**
- No unique index (CC2 waits on CC6), so two simultaneous requests could still both pass the check.
- The importer must apply the same check in stage 1.

---

## 6. Course.Mark Nullable Behaviour (MK8)

I checked every use of `Mark` before changing anything. It is used only in `CourseController` (create and edit), `InputValidation.IsValidMark` and `GetAllCourse.cshtml`, where it is displayed and coloured. **No CLO, PLO or final-grade calculation uses it**, so MK4 and MK8.5 are not affected.

| Case | Server | Client |
|---|---|---|
| Empty or absent | `null` is accepted and stored as `NULL`; never 0 | Empty field is not sent |
| Valid number (at most 2 decimals, within `decimal(18,2)`) | Accepted | Accepted |
| More than 2 decimals or out of range | 400 `InvalidMarkMessage` | Rejected |
| Non-numeric text | Model-binding error, 400 (**not treated as `NULL`**) | Rejected through `validity.badInput` |
| Display of `NULL` | — | `—`, without the pass/fail colour |
| Editing a course with `NULL` | Form opens with an empty Mark and can be saved as `NULL` | — |

The database column is unchanged (`decimal(18, 2) NULL`). No default value was added.

---

## 7. Course.ProgramId Compatibility

- The existing uncommitted nullable `programId` work is kept.
- **Fixed (audit PID-02):** a non-empty, non-numeric `programId` now fails model binding and is rejected with `400 Invalid Program ID.` It no longer silently becomes `NULL`. An absent value still means no program, as before.
- `programId <= 0` and unknown ids are still rejected.
- NEW-02 (`CourseController` guard on program changes for mapped courses) and NEW-03 (`CourseGoalController`) are unchanged.
- **Still open (IP16):** with the uncommitted change, a course whose CLOs have no mappings can be switched to "no program" in one edit (audit PID-03). The link-based classification and the legacy `ProgramId` can also disagree until the dependency audit.

---

## 8. Migration Contents and Review Status

`20261209204327_AddProgramCourses`:
- generated with `dotnet ef migrations add` (EF Core tools 8.0.22)
- **not applied**
- `dotnet ef database update` was **not run**

The offline SQL script below came from `dotnet ef migrations script Obe19MarkPrecision AddProgramCourses`. Generating it produces text only and does not connect to the database.

```sql
CREATE TABLE [program_courses] (
    [program_id] int NOT NULL,
    [course_id] int NOT NULL,
    [created_at] datetime2 NULL DEFAULT ((getdate())),
    CONSTRAINT [PK_program_courses] PRIMARY KEY ([program_id], [course_id]),
    CONSTRAINT [FK_program_courses_courses_course_id] FOREIGN KEY ([course_id]) REFERENCES [courses] ([id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_program_courses_programs_program_id] FOREIGN KEY ([program_id]) REFERENCES [programs] ([id]) ON DELETE NO ACTION
);
CREATE INDEX [IX_program_courses_course_id] ON [program_courses] ([course_id]);
```

- `Down` drops `program_courses` only.
- **Snapshot review:** the diff contains only the new entity, its two relationships and the two new navigations. There are **no changes to any existing table, column, index or delete behaviour**.
- **Review status:** awaiting your review. Applying it needs separate approval.

---

## 9. Import Foundation Status

**Boundary in this phase:**
- No import code was written: no file reader, no stage-1 service, no stage-2 writer.
- Reason: the input mechanism and staging location (IP9) and the report storage (IP10) are still pending. The per-course program selection also has no agreed input format yet.
- What exists in code is the set of building blocks stage 1 needs: duplicate-code rule, Mark rule, link model, validation messages.

**Stage 1 design (validate only, no writes to application tables):**

| Step | Rule |
|---|---|
| Read | `programs.csv`, `courses.csv` and `OBE_V1.5_Proposed_English_Course_Names.csv`; UTF-8 BOM, RFC 4180 quoting (row 187113 contains commas) |
| Approval overrides | Program `SE` approved through **PG1**; English names approved through **EN2/Q15.7**. The old `Provisional` and program `مراجعة` labels are **not** used for these items |
| Status | Course `status = مراجعة` → excluded `X-REVIEW` (182108, 501334, 505453, 184113, 185110) |
| Name | Join on `course_code`. Missing or blank name → `X-NAME`. Length ≤ 255 (all 78 are ≤ 54) |
| Mark | No mark in the source → `NULL` (MK8). Never 0 or a placeholder |
| Duplicates | Code repeated in the file → `X-DUP` (both rows). Code already in `courses` → identical gives `SKIP-EXISTING`, different gives `X-CONFLICT` for manual Admin review (IM3) |
| Programs | Requires an **explicit Admin selection** of 1 or more programs per course (IM4, PC-R1–R3). None → `X-PROG` (unassigned). Never inferred from category, type or prefix (SC4, PC-R10) |
| Output | Validation report (IM8): counts, accepted records, excluded records with reason codes, conflicts, the decisions used (EN2, PG1, MK8) |

**Expected stage-1 result with today's data:**
- 1 program accepted (`SE`).
- 5 courses `X-REVIEW`.
- 73 courses blocked only by `X-PROG` until Admin supplies the program selection.

**Stage 2** (documented, not implemented, nothing automatic):
1. Admin approves the stage-1 report.
2. Re-validate inside one transaction (IM6).
3. Write programs, then courses (with `Mark = NULL`, `ProgramId` per IP16 decision), then `program_courses` (IM5).
4. Any unexpected error rolls back the whole run (IM7).
5. Post-import report and relationship verification (IM8).

Nothing creates CLOs, PLOs, students, enrollments, sections, assessments or marks (Q14.3, Q14.4).

---

## 10. Build and Test Results

| Check | Result |
|---|---|
| `dotnet build` (plain) | **Failed for environmental reasons, not because of the code.** The VS Code C# Dev Kit injects `CustomAfterMicrosoftCommonTargets`, which loads a task needing the .NET 10 runtime (`MSB4062`) |
| `dotnet build` with those two variables unset **for the command only** | **Succeeded: 0 errors, 0 warnings.** Run before and after the migration was added. No settings or files were changed |
| `dotnet ef migrations add AddProgramCourses` | Succeeded; generation only |
| `dotnet ef migrations script …` | Succeeded; SQL printed only, not executed |
| Tests | **Not run.** The solution has no test project, and adding one is out of scope |
| Database | Not connected. No `database update`, SQL or import |
| Runtime / manual UI check | **Not run** (needs the database) |

---

## 11. Remaining Risks and Blockers

1. **The migration is not applied.** Until it is, any request that touches `ProgramCourses` will fail at runtime because the table doesn't exist. That includes `DeleteCourse` and `DeleteProgram`, which now pre-check links, and the three link endpoints. **Apply the migration (with approval) before running this build against the database**, or keep running the previous build.
2. **IP16:** legacy `Course.ProgramId` versus link-based classification. NEW-02, NEW-03 and the `DeleteProgram` check still use `ProgramId`. The audit PID-03 gap is still open. The SC2 review mechanism for reclassifying courses with CLOs is undefined (SC-T1).
3. Program selection per course for the 73 courses (IM4) is still Admin input, so it is still pending.
4. IP6 (CC2 index and CC6 plan), IP14 (Cascade `courses.program_id`), IP9 and IP10 (import mechanism and storage), IP8 (DS-1) are still pending.
5. No Admin UI for links yet.
6. The duplicate-code check can be bypassed by simultaneous requests until CC2 exists. Leading spaces in codes are not normalised.
7. Nothing was verified at runtime and there are no automated tests.
8. The uncommitted IP7 work and all Phase 13.2 changes are still uncommitted and await review.

---

## 12. Full Final Git Diff Summary

Tracked files (`git diff --stat`):

```
 OBE/Controllers/CourseController.cs            |  44 +++-
 OBE/Controllers/ProgramController.cs           |   6 +
 OBE/Migrations/AppDbContextModelSnapshot.cs    |  48 ++++
 OBE/Models/AppDbContext.cs                     |  30 +++
 OBE/Models/Course.cs                           |   3 +
 OBE/Models/Program.cs                          |   3 +
 OBE/Validation/InputValidation.cs              |  27 ++-
 OBE/Views/Course/GetAllCourse.cshtml           |  53 +++--
 PHASE_12_3_DATABASE_DESIGN_APPROVED.md         | 253 ++++++++++++++++++++-
 9 files changed, 433 insertions(+), 34 deletions(-)
```

The `CourseController.cs`, `GetAllCourse.cshtml` and approved-document counts include the changes that were already uncommitted before this phase.

**New untracked files:**
- `OBE/Models/ProgramCourse.cs`
- `OBE/Controllers/ProgramCourseController.cs`
- `OBE/Migrations/20261209204327_AddProgramCourses.cs` and `.Designer.cs`
- `PHASE_13_2_IMPORT_FOUNDATION_IMPLEMENTATION_REPORT.md`

**Already untracked, now modified:** `PHASE_12_3_IMPORT_SPECIFICATION.md` (Revision 3 notice).

**Unchanged:**
- `PHASE_12_3_DESIGN_PROGRESS_BACKUP.md`
- `PHASE_13_1_SAFE_IMPORT_PREPARATION_REPORT.md`
- the zip archives
- `GetAllCourse - Copy.cshtml`
- the mistyped `AppRoles.cs` file
- both source data files (MD5 verified)

No staging, commit, push, pull, reset, checkout, clean or stash.

**Status:** awaiting review. No migration applied, no import run.
