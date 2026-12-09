# Phase 13.1 — Safe Import Preparation Report

Date: 2026-12-09 · Read-only inspection plus this report · **No implementation**
Paths are relative to `Outcome-Based-Education-OBE-system-main/OBE/` unless they are repo-root documents.

---

## 1. Repository Safety Baseline

| Item | Value |
|---|---|
| Branch | `feature/openai-chat-integration` |
| HEAD | `cd1f119eab3ad380c4762f8194f95656ceddbabe` (`docs(phase-12.3): document temporary Course.Mark decision`) |
| Ahead of `origin` | 4 commits, not pushed |
| Modified (uncommitted) | `OBE/Controllers/CourseController.cs`, `OBE/Views/Course/GetAllCourse.cshtml`, `PHASE_12_3_DATABASE_DESIGN_APPROVED.md` |
| Untracked | `OBE/Controllers.zip`, `OBE/Models.zip`, `OBE/Views.zip`, `OBE/Views/Course/GetAllCourse - Copy.cshtml`, `PHASE_12_3_DESIGN_PROGRESS_BACKUP.md`, `PHASE_12_3_IMPORT_SPECIFICATION.md`, `ntent .Outcome-Based-Education-OBE-system-mainOBESecurityAppRoles.cs` |
| This report | Did not exist before; creating it overwrites nothing |
| Source files (unchanged, MD5) | `OBE_V1.5_Proposed_English_Course_Names.csv` `0d83e5c4…`; `OBE_Software_Engineering_Dataset_v1_5 (1).zip` `007e4ec4…` |

**Safety note for the next phase:** the duplicate-code check (§3) and part of the `ProgramCourses` work (§4) touch `CourseController.cs`, which has **uncommitted, unapproved** changes (the IP7 change that makes `programId` optional). Any edit must build on that working copy without discarding it, and should wait for the IP7 decision (§6).

---

## 2. Documentation Corrections Required

### 2.1 New decisions given in this phase (to be recorded; not yet written to any document)

Existing IDs are not reused and their meanings do not change. The proposed new IDs are:

| Proposed ID | Decision (as given 2026-12-09) | Effect on existing decisions |
|---|---|---|
| **EN2** | The 78 English course names in `OBE_V1.5_Proposed_English_Course_Names.csv` are **approved for this project's import**. They are no longer provisional for this project | Replaces EN1.1 and EN1.3 **for this project's import**. EN1 text stays as history. EN1.2 (keep the names in the separate CSV) and EN1.4 (no `TranslationStatus` field or migration) still apply |
| **Q15.7** | For this project, names approved under EN2 count as "official English names" under Q15.1 | Q15.1–Q15.6 unchanged. Q15.5 (do not relax `name_en`) and Q15.6 (no overwrite) still apply. **Please confirm this wording**: it is my reading of "no longer provisional for this project's import" |
| **PG1** | Program `SE` is approved for this project: code `SE`, Arabic `هندسة البرمجيات`, English `Software Engineering` | Meets Q14.2 for the program record. Closes the code and approval parts of IP3 / PD-3 |

**Unchanged and still in force:**
- Q14.2: the 5 `مراجعة` courses 182108, 501334, 505453, 184113, 185110 stay excluded.
- Q14.3 and Q14.4.
- MK1–MK7.
- IM1–IM8, SC1–SC4, CC1–CC6.
- A1–A12, O1–O20.

**Source-file caveat:** the CSVs themselves still say `translation_status = Provisional` and `programs.csv status = مراجعة`. They must not be edited. The importer must take approval from EN2 and PG1, not from those columns, and IM8 reports should name EN2 and PG1 as the basis.

### 2.2 Statements that become outdated

These should be updated in a separate, approved documentation task. **No document was changed in this phase.**

| File | Line(s) | Current statement | Proposed correction |
|---|---|---|---|
| `PHASE_12_3_DATABASE_DESIGN_APPROVED.md` | 171, 173 (EN1.1, EN1.3) | Names are provisional and not imported | Keep the text. Add a note: "superseded for this project's import by EN2 (§2.7)" |
| same | after 186 (§2.7) | — | Add EN2 and Q15.7 tables, marked "approved 2026-12-09" |
| same | new §2.x | — | Add PG1 |
| same | 221 | All 78 proposed names are `Provisional` | "Approved for this project under EN2" |
| same | 223 | `SE` is `مراجعة` and its code is assumed | "Approved under PG1" |
| same | 225 | 0 of 1 program, 0 of 78 courses importable | Replace with the figures in §6.1 |
| same | 936 (IP1) | Official English-name source pending | Resolved by EN2 and Q15.7 |
| same | 938 (IP3) | `SE` code and approval pending | Code and approval resolved by PG1. `isActive` value still pending |
| same | §15 | — | Add a history entry |
| `PHASE_12_3_IMPORT_SPECIFICATION.md` | 39–40, 62, 123 | Names provisional; 0 of 1 / 0 of 78 importable | Reference EN2 and PG1; update the figures |
| same | 184 (DL-4), 203, 391 | `SE` `مراجعة`, code assumed | Approved under PG1 |
| same | 380, 392–393, 397 | X-NAME applies to every course | X-NAME no longer applies to the 73 `مؤكد` courses |
| same | 413 (PD-1), 415 (PD-3), 455 | Pending | Resolved (except `isActive`) |
| `PHASE_12_3_DESIGN_PROGRESS_BACKUP.md` | 15, 136, 163, 180, 192, 201 | Provisional names; `SE` pending | Add a short dated "superseded by EN2/PG1" note, or leave as history. Your choice |

Checked: all 78 names are non-empty and at most 54 characters long, within the `name_en` limit of 255. The CSV holds 73 `مؤكد` rows and 5 `مراجعة` rows.

---

## 3. Course Code Validation Findings

**Current state:**
- `CreateCourse` (`Controllers/CourseController.cs:55-83`) and `EditCourse` (`:91-130`) do **not** check for duplicate `Code`.
- There is no unique index on `courses.code` (`Models/AppDbContext.cs:96-98`; snapshot; `InitialCreate.cs:258-259`).
- Programs already use the pattern to copy: `ProgramController.cs:54-57` (create) and `:99-102` (edit) return `409 Conflict`.

**Smallest safe change (CC3)** — application code only, no index:

```csharp
// CourseController: new constant, next to CourseHasMappingsMessage (:85)
private const string DuplicateCourseCodeMessage =
    "A course with this code already exists. / يوجد مقرر بهذا الرمز مسبقًا.";

// CreateCourse, after ValidateCourse (after :61)
if (_db.Courses.Any(c => c.Code == Code))
{
    return Conflict(DuplicateCourseCodeMessage);
}

// EditCourse, after ValidateCourse (after :102), before loading
if (_db.Courses.Any(c => c.Code == Code && c.Id != id))
{
    return Conflict(DuplicateCourseCodeMessage);
}
```

**Notes:**
- **Matching rules.** The comparison runs in SQL under collation `SQL_Latin1_General_CP1_CI_AS`, the collation recorded in CC5. Case and trailing spaces are ignored. Leading spaces are not ignored, and codes are stored exactly as typed (`:67`, `:115`). Trimming is a separate CC-T1 decision; it is not part of this minimal change.
- **Concurrency.** Two simultaneous requests can still both pass the check until the CC2 index exists. That is acceptable under CC6 for now. The index stays out of scope.
- **Importer.** It must apply the same check during stage 1 (IM3), plus a check for codes repeated inside the file itself.
- **Before building.** Confirm how `GetAllCourse.cshtml` shows a 409 response body. The program page relies on the same pattern.

---

## 4. ProgramCourses Implementation Design

This is a design only. **No entity, mapping, controller or migration has been created.**

### 4.1 Schema

Table `program_courses`, named in snake_case like the existing tables:

| Column | Type | Rule |
|---|---|---|
| `program_id` | `int NOT NULL` | PK part 1; FK → `programs.id`, **Restrict** |
| `course_id` | `int NOT NULL` | PK part 2; FK → `courses.id`, **Restrict** |
| `created_at` | `datetime2 NULL DEFAULT getdate()` | Same convention as the other tables. The app writes UTC through `EntityTimestamps.Now()` |

- Primary key `(program_id, course_id)`, so the same link cannot be added twice.
- Index `IX_program_courses_course_id`. The primary key already covers lookups by `program_id`.
- On SQL Server, EF's `DeleteBehavior.Restrict` produces `NO ACTION`. Both foreign keys are non-cascading, so there is no multiple-cascade-path problem.

### 4.2 Code shape (for the next phase)

```csharp
// Models/ProgramCourse.cs
public partial class ProgramCourse
{
    public int ProgramId { get; set; }
    public int CourseId { get; set; }
    public DateTime? CreatedAt { get; set; }
    public virtual Program Program { get; set; } = null!;
    public virtual Course Course { get; set; } = null!;
}
// Course.cs and Program.cs: add  ICollection<ProgramCourse> ProgramCourses
// AppDbContext: DbSet<ProgramCourse> ProgramCourses, plus:
modelBuilder.Entity<ProgramCourse>(entity =>
{
    entity.ToTable("program_courses");
    entity.HasKey(e => new { e.ProgramId, e.CourseId });
    entity.Property(e => e.ProgramId).HasColumnName("program_id");
    entity.Property(e => e.CourseId).HasColumnName("course_id");
    entity.Property(e => e.CreatedAt).HasDefaultValueSql("(getdate())").HasColumnName("created_at");
    entity.HasOne(e => e.Program).WithMany(p => p.ProgramCourses)
          .HasForeignKey(e => e.ProgramId).OnDelete(DeleteBehavior.Restrict);
    entity.HasOne(e => e.Course).WithMany(c => c.ProgramCourses)
          .HasForeignKey(e => e.CourseId).OnDelete(DeleteBehavior.Restrict);
    entity.HasIndex(e => e.CourseId);
});
```

- **Migration:** `AddProgramCourses`. It creates the table only and does not touch `courses.program_id`. Not created in this phase.

### 4.3 Management (Admin only, SC3)

- **Endpoints:** a new `ProgramCourseController`, or two actions on `CourseController`, each with `[Authorize(Policy = AppPolicies.AdminOnly)]`:
  - `LinkProgram(int courseId, int programId)`
  - `UnlinkProgram(int courseId, int programId)`
- **Validation:**
  - both ids must be greater than 0 and must exist
  - an existing link → `409`
  - saving goes through `InputValidation.TrySaveChanges`
- **Program selection:** always explicit (SC1, IM4). No link is ever created from `requirement_category`, `course_type` or the code prefix (SC4).
- **UI:** a program picker on the course page for Admin only. Its design is left to the implementation phase.

### 4.4 Rules that need your confirmation before implementation (not yet approved)

| # | Proposed rule | Basis |
|---|---|---|
| PC-D1 | Only courses with `ProgramId = null` (shared) can be linked. A program-specific course stays owned by its `ProgramId` and is not linked to other programs | SC1, O11 |
| PC-D2 | `UnlinkProgram` is refused while the course's CLOs are mapped to that program's PLOs | §9 qualification, O11 |
| PC-D3 | Setting `ProgramId` to a value is refused while the course has links. Switching a course with CLOs to shared requires explicit review | SC2 (SC-T1 open) |
| PC-D4 | `DeleteProgram` and `DeleteCourse` get a pre-check with a clear message when links exist. Today the database would refuse with the generic `DeleteFailedMessage` | A9, `ProgramController.cs:123-162`, `CourseController.cs:133-152` |

### 4.5 Keeping `Course.ProgramId` for now

`Course.ProgramId` stays as it is. These dependencies must be audited before its role changes:

| Location | Use |
|---|---|
| `CourseController.cs:22-44, 70, 111, 118` | Validation, create, the NEW-02 guard, edit |
| `CourseGoalController.cs:105-107` | NEW-03 guard |
| `ProgramController.cs:146-147` | Cross-program mapping check before delete |
| `GetAllCourse.cshtml:164, 188-196, 210-211, 267, 306-309` | Display, filter, edit form |
| `AppDbContext.cs:119-122` | FK with **Cascade**. Deleting a program deletes its own courses (IP14, still pending) |

---

## 5. Course.Mark Technical Findings

### 5.1 Facts

| Layer | Evidence | `NULL` allowed? |
|---|---|---|
| Entity | `Models/Course.cs:22` `public decimal? Mark` | Yes |
| EF mapping | `AppDbContext.cs`: `HasColumnType("decimal(18, 2)")`, no `IsRequired` | Yes |
| Schema | `InitialCreate.cs:63` `mark decimal(18,0) nullable: true`; `Obe19MarkPrecision` changed the precision only; snapshot `decimal?` | **Yes — the database accepts `NULL`** |
| Server validation | `InputValidation.IsValidMark` (`InputValidation.cs:54-57`) requires `mark.HasValue`; called by `ValidateCourse` (`CourseController.cs:35`) for both create and edit | **No — rejected with `InvalidMarkMessage`** |
| Client validation | `GetAllCourse.cshtml:138-139` (`required`), `:296-300` (rejects empty input) | No |
| Dataset | No mark column in any Dataset V1.5 file | — |

**Consequences:**
- Through the current UI and controller path, no course can be saved without a mark.
- An importer that writes through `AppDbContext` directly would bypass `ValidateCourse`, and the database would accept `NULL`. **The importer must enforce MK7 itself.**
- A course stored with `NULL` could not be edited in the UI without entering a mark. Whether any such rows exist now cannot be checked, because database access was not permitted.

### 5.2 Safest recommendation (separate from the facts)

- **Keep MK7 unchanged.** Under MK7 the 73 `مؤكد` courses stay excluded until a documented official mark exists for each one.
- **If you want courses imported without marks,** that needs a **new, explicit decision with its own ID** (for example MK8) that changes MK7 for this project. It would also need separate approval for the matching validation change, so that edits of courses with a `NULL` mark still work. None of this is proposed as approved here.
- **Do not** use a placeholder value, `0`, or any value derived from credit hours.

---

## 6. Remaining Blockers and Recommended Next Phase

### 6.1 Import status once EN2 and PG1 are recorded

| Record | Result | Remaining reason |
|---|---|---|
| Program `SE` | Importable **once the `isActive` value is decided** (the app requires it, `ProgramController.cs:23`) | `isActive` |
| 73 `مؤكد` courses | Pass the English-name and status checks. **Still 0 importable** | **MK7: no official marks.** Per-course classification (SC4) and program selection (IM4) also pending |
| 5 `مراجعة` courses | Excluded | Q14.2 (kept) |

### 6.2 Blockers

1. **Official course marks (MK7)** for the 73 courses, or a new explicit mark decision (§5.2).
2. Per-course classification, shared or program-specific (SC4, IP4), and the program selection for each course.
3. `ProgramCourses` rules PC-D1 to PC-D4 confirmed; entity, mapping and migration approved and implemented.
4. **IP7:** keep, modify or reject the uncommitted `programId` change. If kept, also fix how it handles a malformed `programId` (audit PID-02) and a course with CLOs but no mappings (PID-03).
5. CC3 check (§3) implemented. CC2 index after the CC6 plan.
6. `isActive` value for `SE`; the `Cascade` delete decision (IP14).
7. Import mechanism and staging location (IP9), audit storage (IP10).
8. Documentation update recording EN2, Q15.7 and PG1 (§2).

### 6.3 Recommended Phase 13.2 (each step needs separate approval)

1. Confirm EN2, Q15.7, PG1 and PC-D1 to PC-D4, then apply the documentation corrections in §2.2.
2. Decide IP7.
3. Implement the CC3 duplicate check (§3). Application code only.
4. Implement the `ProgramCourses` entity, mapping and Admin endpoints (§4), and **create** the `AddProgramCourses` migration for review. Do not apply it yet.
5. Decide where official marks come from, or record a new mark decision.
6. Then design the importer (IM1–IM8).

---

## 7. Files Changed

| File | Change |
|---|---|
| `PHASE_13_1_SAFE_IMPORT_PREPARATION_REPORT.md` | **Created** (this report) |

Nothing else was changed:
- No application code, entity, view, configuration, migration, document or CSV.
- No database connection, SQL, migration, build or test.
- No Git staging, commit, push, reset, checkout, clean or stash.
- Existing modified and untracked files are as recorded in §1.

**Status:** awaiting review. Implementation has not started.
