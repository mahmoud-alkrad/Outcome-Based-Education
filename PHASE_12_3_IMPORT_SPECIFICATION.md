# Phase 12.3 — Import Specification (Dataset V1.5: Programs and Courses)

Date: 2026-12-09 · Branch: `feature/openai-chat-integration` · HEAD `cd1f119` · **Documentation and read-only inspection only**
Revision: 2 — reconciled with the decisions approved in the Phase 12.3 discussion (see §17).

> **Revision 3 notice (Phase 13.2, 2026-12-09).** The Revision 2 text below is kept unchanged as history. The following later decisions are recorded in `PHASE_12_3_DATABASE_DESIGN_APPROVED.md` §2.12–§2.15 and take precedence where this document says otherwise:
> - **EN2 / Q15.7:** the 78 English names are approved for this project's import. X-NAME no longer applies to them; DL-1, DL-2 and PD-1 are resolved.
> - **PG1:** program `SE` is approved (`SE`, `هندسة البرمجيات`, `Software Engineering`, `isActive = true`). DL-4 and PD-3 are resolved.
> - **MK8:** `Course.Mark` may be `NULL` when no documented official mark exists. X-MARK and DL-3 no longer exclude courses; no mark is invented and zero is never used.
> - **PC-R1–PC-R13:** one link = program-specific, more than one = shared, none = unassigned; Admin-only links; Restrict both ways.
> - **IP16-D6 (Phase 16.0):** Stage 2 writes `Course.ProgramId` and `ProgramCourses` together in one transaction: one selected program gives `ProgramId` equal to that program plus its link; several give `ProgramId = NULL` plus all links; none rejects the course. See `PHASE_12_3_DATABASE_DESIGN_APPROVED.md` §2.16.
> - Still in force: the 5 `مراجعة` course exclusions (Q14.2), IM1–IM8, CC1–CC6, SC1–SC4.
> - Implementation status and the stage-1 design: `PHASE_13_2_IMPORT_FOUNDATION_IMPLEMENTATION_REPORT.md`. No import has been run; the `AddProgramCourses` migration exists but is not applied.
Paths are relative to `Outcome-Based-Education-OBE-system-main/OBE/` unless they are repo-root reports.

**Sources consulted (read-only):**
- `PHASE_12_3_DATABASE_DESIGN_APPROVED.md` (committed, Arabic; authoritative for the decisions recorded in it)
- `PHASE_12_3_DATABASE_DESIGN_DECISIONS_ADDENDUM.md` (O1–O20)
- `PHASE_12_3_DATABASE_DESIGN_AUDIT.md`
- `PHASE_12_3_DESIGN_PROGRESS_BACKUP.md` (untracked; records EN1 (formerly "DS-1 English names"), Q15, the official-mark clarification now MK7, and the CC5 inspection results)
- Phase 12.3 discussion, 2026-12-09: approval of IM1–IM8 and of the identifier reconciliation in this revision
- Source code: `Models/*.cs`, `Models/AppDbContext.cs`, `Migrations/AppDbContextModelSnapshot.cs`, `Controllers/CourseController.cs` (including the uncommitted diff), `Controllers/ProgramController.cs`, `Validation/InputValidation.cs`
- Dataset V1.5 `C:\Users\User\Downloads\OBE_Software_Engineering_Dataset_v1_5 (1).zip` (read from a temporary copy; original unmodified)
- `C:\Users\User\Downloads\OBE_V1.5_Proposed_English_Course_Names.csv` (read only)

**Status labels used in this document**

| Label | Meaning |
|---|---|
| **Approved** | Approved in committed project documentation, or explicitly approved in the Phase 12.3 discussion. §17 shows which |
| **Pending Decision** | A business or technical decision not yet taken. It is not assumed here |
| **Implementation Gap** | An approved rule that the current code or schema does not support |
| **Dataset Limitation** | A fact about the source files that prevents import, independent of any decision or code |

> This specification does not approve any schema change, migration or import run. Where English summaries here differ from the Arabic text of the approved design document, the Arabic text governs. Decisions approved only in the Phase 12.3 discussion are **not yet recorded** in `PHASE_12_3_DATABASE_DESIGN_APPROVED.md` (PD-12).

---

## 1. Executive Summary

- **Scope.** Stage-one curriculum import from Dataset V1.5: **programs and courses only** (Q14.1). No CLOs, PLOs, students, enrollments or assessments (Q14.3, Q14.4).
- **Recovered from committed documentation (Approved):** A1–A12, O1–O20, Q14.1–Q14.4, SC1–SC4 with the §9 coordinator qualification, CC1–CC6, MK1–MK6. DS-1 (dataset compatibility review) remains **open**.
- **Approved in the Phase 12.3 discussion:**
  - **EN1** — provisional English names are not imported (formerly recorded as "DS-1 English names"; renamed to remove the collision with DS-1).
  - **Q15** — official English names only.
  - **MK7** — import-time rule for `Course.Mark`: only a documented official mark is written; otherwise the course is excluded. Recorded as a **separate ID**. MK3 and MK5 are unchanged.
  - **IM1–IM8** — import procedure: two-stage import, invalid-record exclusion, duplicate and conflict handling, course–program mapping validation, dependency-aware ordering, single transaction, rollback, pre/post-import audit reports.
- **Dataset limitations.** 0 of 78 courses have an English name in `courses.csv`; all 78 proposed English names are `Provisional`. The dataset has **no mark column**. The single program (`SE`) has status `مراجعة`, and its code is described as assumed. 5 courses are `مراجعة`.
- **Result.** **0 of 1 program and 0 of 78 courses are importable today.**
- **Implementation gaps.** No `ProgramCourses` relationship, no unique index on `courses.code` (CC2), no app-level course-code duplicate check (CC3), no import code, staging, explicit transactions or audit storage.
- **Readiness: NOT READY for implementation** (§15).

---

## 2. Scope and Restrictions

### 2.1 In scope (Approved, Q14)

| Item | Source file | Basis |
|---|---|---|
| Program definition | `programs.csv` | Q14.1 |
| Course definitions | `courses.csv` | Q14.1 |
| Course ↔ program association | Admin selection, validated per IM4 | Q14.1, SC1, SC3, CC4, IM4 |

### 2.2 Out of scope

| Item | Basis | Status |
|---|---|---|
| CLOs and PLOs (absent from dataset) | Q14.3 | Approved |
| Students, enrollments, sections, assessments, marks | Q14.4 | Approved |
| Provisional English names (`OBE_V1.5_Proposed_English_Course_Names.csv`) | EN1 | Approved |
| `course_prerequisites.csv` (7 rows, all `مراجعة`) | Q14.2; no target table | Pending Decision (later scope or deferred) |
| `requirement_rules.csv` (5 rows, 4 `مراجعة`) | No target table | Pending Decision |
| `credit_hours`, `requirement_category`, `course_type` | No target column in `courses` | Pending Decision |
| `REVIEW_REQUIRED.csv` | Review list, not import data | Pending Decision (§13.3) |

### 2.3 Restrictions in force (Approved: addendum §4, approved document §12/§14, progress backup §6)

- No code, entity, controller, service or configuration change without separate approval.
- No database connection or SQL without explicit approval. Any approved inspection is read-only.
- No migrations, database updates, seeders or imports.
- No builds or tests unless approved.
- Do not modify Dataset V1.5 or the proposed-names CSV.
- No stage, commit or push unless explicitly instructed.
- Do not invent names, marks, codes or approvals.

---

## 3. Approved Design Decisions

The origin of every decision (committed documentation vs Phase 12.3 discussion) is in §17.

### 3.1 Decisions recovered from committed documentation

| ID | Summary | Status | Record |
|---|---|---|---|
| A1–A12 | Core enrollment and assessment design | Approved | Approved doc §2.1 |
| A7 | Shared course may have `ProgramId = null` and serve several programs | Approved | §2.1 |
| A9 | New FKs `Restrict`/`NoAction` | Approved | §2.1 |
| O1–O20 | Addendum decisions | Approved | Addendum §1; approved doc §2.2 |
| O11 | Cross-program CLO→PLO mapping only for shared courses | Approved | §2.2 |
| Q14.1 | Dataset V1.5 is the initial source of program and course data | Approved | §2.3, commit `42fb4d7` |
| Q14.2 | No record with status `مراجعة` is imported before approval | Approved | §2.3 |
| Q14.3 | No CLOs or PLOs created from Dataset V1.5 | Approved | §2.3 |
| Q14.4 | Curriculum import separate from student, enrollment and assessment data | Approved | §2.3 |
| SC1 | Shared course available only to programs Admin selects explicitly through `ProgramCourses` | Approved | §2.4, commit `3eb8a8a` |
| SC2 | A course with CLOs or CLO→PLO mappings is not converted to shared automatically | Approved | §2.4 |
| SC3 | Only Admin manages shared-course definitions and `ProgramCourses` links | Approved | §2.4 |
| SC4 | Shared vs program-specific decided per course; never inferred from `requirement_category`, `course_type` or code prefix | Approved | §2.4 |
| §9 qualification | Coordinator manages a shared course's mappings only if it is linked to their program through `ProgramCourses` | Approved | §9, §15 |
| CC1 | `Course.Code` unique system-wide | Approved | §2.5, commit `f407fd2` |
| CC2 | Database-level unique index on `Course.Code` | Approved | §2.5 |
| CC3 | Application-level duplicate check with a clear error | Approved | §2.5 |
| CC4 | A shared course is one `Course` row linked via `ProgramCourses`, never duplicated | Approved | §2.5 |
| CC5 | Read-only inspection of existing codes | Approved; performed 2026-12-09 | §2.5; results in progress backup §2.5 only |
| CC6 | No migration or cleanup until results reviewed and a remediation plan approved | Approved; **plan Pending Decision** | §2.5 |
| MK1 | `Course.Mark` unchanged for now | Approved | §2.6, commit `cd1f119` |
| MK2 | Type `decimal(18, 2)` and nullability unchanged | Approved | §2.6 |
| MK3 | **No default value** assigned to `Course.Mark` during Dataset V1.5 import | Approved (original wording preserved) | §2.6 |
| MK4 | `Course.Mark` not used in CLO, PLO or final-grade calculations | Approved | §2.6 |
| MK5 | Final role of `Course.Mark` deferred to Q3 | Approved (original wording preserved) | §2.6 |
| MK6 | No migration or code change authorized | Approved | §2.6 |
| DS-1 | Technical compatibility review of Dataset V1.5 against the DB design | **Pending Decision (open)** — original meaning preserved | Approved doc §2.3, §13.1 |
| SC-T1 | `ProgramCourses` table design and migration | **Pending Decision (open)** | §13.1 |
| CC-T1 | Index details and remediation plan | **Pending Decision (open)**; inspection done | §13.1 |
| Q1–Q13 | Open technical questions (Q3: final course mark and relation to `courses.mark`) | **Pending Decision (open)** | §13.1 |

### 3.2 Decisions approved in the Phase 12.3 discussion

| ID | Decision | Status | Relation to committed decisions |
|---|---|---|---|
| **EN1** | The 78 proposed English names are `Provisional`, not official. They stay in the separate CSV, are **not imported**, and no `TranslationStatus` field or migration is added. The provisional/official distinction is preserved | Approved | Formerly recorded as "DS-1 English names" in the progress backup §3.1. Renamed EN1; DS-1 keeps its original meaning |
| **Q15** | Import only courses with **official** English names. Provisional-only or missing → temporarily excluded and recorded. No placeholder or invented names. The `name_en` requirement is not relaxed. Existing English names are not overwritten without explicit authorization | Approved | New ID; independent of Q1–Q14 |
| **MK7** | Official-mark clarification for import: a value is written to `Course.Mark` only if it is a **documented, verified official course mark**. No invented or arbitrary values. Courses without one are temporarily excluded and recorded for review. `Course.Mark` is not used automatically in CLO/PLO calculations. No database change or migration | Approved | Supplements MK3; **does not replace MK3 or MK5**. MK5 still defers the field's final role and meaning to Q3. MK7 governs only what may be written during import. Formerly "MK3 (latest wording)" in the progress backup §3.3 |
| **IM1** | **Two-stage import**: stage 1 validates and reports with no writes to application tables; stage 2 imports only the Admin-approved set | Approved | Applies Q14.2, Q15, MK7, CC1 |
| **IM2** | **Invalid-record exclusion**: any record failing a validation check (§5) is excluded from the import, recorded with its reason code(s) and retained for later review | Approved | Applies Q14.2, Q15, MK7, CC1, SC1, SC4 |
| **IM3** | **Duplicate and conflict handling**: duplicates are detected by Course Code (CC1–CC3). No automatic overwriting of existing records. Conflicts are excluded from the import and resolved by manual Admin review | Approved | Extends Q15's no-overwrite rule to all fields |
| **IM4** | **Course–program mapping validation**: every course must be associated with programs explicitly selected by Admin; each referenced program must exist, be approved and pass foreign-key validation before writing | Approved | Applies SC1, SC3, SC4, CC4, Q14.2 |
| **IM5** | **Dependency-aware ordering**: parent records are written before dependent records (programs → courses → program–course links) | Approved | — |
| **IM6** | **Single transaction**: all writes for one approved import run in one database transaction | Approved | — |
| **IM7** | **Rollback**: any unexpected technical error rolls back the whole transaction; no partial data remains | Approved | — |
| **IM8** | **Pre-import and post-import audit reports** are produced for every import run | Approved | Extends Q15's "excluded courses are recorded" |

Approval of IM1–IM8 concerns the **rules**. Their technical realisation (mechanism, staging storage, audit storage, who runs the import) remains Pending Decision (§14).

### 3.3 Identifier reconciliation

| Former reference | Now | Reason |
|---|---|---|
| "DS-1" (English names), progress backup §3.1 | **EN1** | DS-1 already names the open compatibility review in the approved document |
| "DS-1" (compatibility review), approved doc §13.1 | **DS-1** (unchanged, open) | Original meaning preserved |
| "MK3 (latest wording)", progress backup §3.3 | **MK7** | MK3 and MK5 are committed; the clarification is recorded separately rather than rewriting them |
| MK3, MK5 | Unchanged | Original committed text preserved |
| IR-1 … IR-14 (revision 1 of this document) | Withdrawn; replaced by Q15, MK7, CC1–CC3, SC1/SC3 and IM1–IM8 | Reference labels only; never decision IDs |

---

## 4. Source Data Requirements

### 4.1 Files (read from the dataset copy)

| File | Rows | Header | Notes |
|---|---|---|---|
| `programs.csv` | 1 | `program_code, program_name_ar, program_name_en, source, status, notes` | `SE`, `هندسة البرمجيات`, `Software Engineering`, status `مراجعة`. Notes say the code `SE` is assumed, not official |
| `courses.csv` | 78 | `course_code, course_name_ar, course_name_en, credit_hours, requirement_category, course_type, program, source, status, notes` | All `course_name_en` empty. All `credit_hours = 3`. All `program = هندسة البرمجيات`. No mark column |
| `course_prerequisites.csv` | 7 | `course_code, prerequisite_course_code, relationship_type, source, status, notes` | All `مراجعة` |
| `requirement_rules.csv` | 5 | `requirement_category, course_type, available_courses_count, required_credit_hours, source, status, notes` | 1 `مؤكد`, 4 `مراجعة` |
| `REVIEW_REQUIRED.csv` | 11 | `item, issue, why_it_needs_review, action` | Includes missing PLOs and CLOs |
| `README_AR.md` | — | — | States this is a preliminary version, "not official data approved for final import" |
| Proposed names CSV (separate) | 78 | `course_code, course_name_ar, course_name_en_proposed, translation_status, dataset_course_status, requirement_category, course_type, credit_hours_source` | All `Provisional` (EN1). Row 187113 has a quoted name containing commas |

**Encoding:** UTF-8 with BOM. A parser must strip the BOM and support RFC 4180 quoting.

### 4.2 Course data profile

| Attribute | Value |
|---|---|
| Status `مؤكد` / `مراجعة` | 73 / 5 |
| Under review | 182108, 501334, 505453, 184113, 185110 |
| Duplicate codes inside the file | 0 |
| Code length | All 6 digits |
| Category × type | University elective 23 · Specialization elective 17 · Specialization compulsory 26 · College compulsory 6 · University compulsory 6 |
| Code prefixes | 181 (8), 182 (6), 183 (5), 184 (1), 185 (7), 187 (1), 188 (7), 501 (16), 503 (18), 505 (4), 507 (1), 508 (2), 509 (2) |
| Overlap with existing DB codes | None (CC5 inspection, progress backup §2.5) |

### 4.3 Dataset limitations (facts, not decisions)

| # | Limitation | Effect |
|---|---|---|
| DL-1 | `course_name_en` is empty for all 78 courses | All fail Q15 |
| DL-2 | Only provisional English names exist (separate CSV) | Not usable (EN1, Q15) |
| DL-3 | No mark column in any file | All fail MK7 |
| DL-4 | Program `SE` has status `مراجعة`; code described as assumed | Program fails Q14.2; no approved program for any course |
| DL-5 | 5 courses have status `مراجعة` | Fail Q14.2 |
| DL-6 | All prerequisites `مراجعة`; 4 of 5 requirement rules `مراجعة` | Fail Q14.2 (and no target schema) |
| DL-7 | No shared/program-specific classification in the data; the `program` column is the same for all rows | SC4 classification must come from Admin |
| DL-8 | `REVIEW_REQUIRED.csv` is inconsistent with `courses.csv` (§13.3) | Review needed |

### 4.4 Field mapping to the current schema

| Target column (`courses`) | Constraint today | Source | Status |
|---|---|---|---|
| `code` nvarchar(50) NULL | No unique index | `course_code` | Mapping clear; CC2 index is an **Implementation Gap** |
| `name_ar` nvarchar(255) | Required by app (`AnyBlank`) | `course_name_ar` | Mapping clear |
| `name_en` nvarchar(255) | Required by app (`AnyBlank`) | No official source (DL-1, DL-2) | Rule Approved (Q15); source **Pending Decision** (PD-1) |
| `mark` decimal(18,2) NULL | Required by app (`IsValidMark`) | No source (DL-3) | Rule Approved (MK3, MK7); source and meaning **Pending Decision** (PD-2, Q3) |
| `program_id` int NULL, FK Cascade | Committed code requires it; uncommitted change makes it optional | Admin selection (IM4) | Rule Approved; null semantics **Pending Decision** (SC-T1, PD-7) |
| `created_at`, `updated_at` | Default `getdate()`; app writes UTC | Generated | — |

| Target column (`programs`) | Constraint today | Source | Status |
|---|---|---|---|
| `code` nvarchar(50) | Filtered unique index (`code IS NOT NULL`) | `program_code` (`SE`, assumed) | **Pending Decision** (PD-3) |
| `name_ar`, `name_en` | Required by app (`AnyBlank`) | `program_name_ar`, `program_name_en` | Whether Q15's "official" requirement applies to program names is **Pending Decision** (PD-3) |
| `isActive` | Required by app | Not in dataset | **Pending Decision** (PD-3) |

---

## 5. Pre-Import Validation

Performed in stage 1 (IM1). A record failing any check is excluded and recorded with its reason (IM2, §13).

| # | Check | Basis | Status |
|---|---|---|---|
| V1 | Record `status = مؤكد`; `مراجعة` → excluded | Q14.2 | Approved |
| V2 | Official English name present; empty or provisional-only → excluded; no placeholders | Q15, EN1 | Approved |
| V3 | Documented, verified official mark present; otherwise excluded; never a default | MK3, MK7 | Approved |
| V4 | Code, Arabic name, English name non-blank after trimming | `ValidateCourse` → `AnyBlank` | Current rule |
| V5 | Lengths within column limits (code 50, names 255) | `InputValidation.TooLong` | Current rule |
| V6 | Mark fits `decimal(18,2)` with at most 2 decimals | `InputValidation.IsValidMark` | Current rule |
| V7 | Code unique within the source file | CC1, IM3 | Approved |
| V8 | Code not already in `courses` (§6) | CC1, CC3, IM3 | Approved |
| V9 | Programs explicitly selected by Admin; each exists, is approved, and passes FK validation | SC1, SC3, Q14.2, IM4 | Approved |
| V10 | Shared/program-specific classification recorded per course, not inferred | SC4 | Approved rule; **no classification exists** (PD-4) |
| V11 | Code normalization for comparison (trimming, case, collation) | CC5, CC-T1 | **Pending Decision** (PD-6) |
| V12 | Whether codes must match a format (e.g. 6 digits) | — | **Pending Decision** (PD-16); not enforced without approval |

---

## 6. Duplicate and Conflict Handling

**Approved:** CC1, CC3, CC4, Q15, IM3.

| Case | Handling | Status |
|---|---|---|
| Same code twice in the source file | Exclude both; record as conflict for manual review | Approved (IM2, IM3). Currently 0 cases |
| Code exists in DB, identical data | Not written again; recorded as "already present" | Approved (IM3: no overwrite) |
| Code exists in DB, different data | **Not overwritten.** Excluded and recorded as a conflict for manual Admin review | Approved (Q15, IM3) |
| Shared course needed by several programs | One `Course` row plus several `ProgramCourses` links | Approved (CC4); schema **Pending Decision** (SC-T1) |
| Codes differing only by spaces or case | Per CC-T1 | **Pending Decision** (PD-6) |
| Existing test rows `TEST-OBE-C1`, `TEST-OBE-C2` | No overlap with dataset codes | Keep or remove **Pending Decision** (PD-13) |

**Implementation gaps:**
- `CourseController.CreateCourse` / `EditCourse` have **no** duplicate-code check (`ProgramController` has one for programs at `:54`, `:99`) → CC3 gap.
- No unique index on `courses.code` → CC2 gap. CC6 blocks adding it until a remediation plan is approved (**Pending Decision**, PD-6).
- CC5 results (2026-12-09): 2 rows, 0 NULL, 0 empty, 0 duplicates, collation `SQL_Latin1_General_CP1_CI_AS`. Not yet recorded in the approved design document.

---

## 7. Course–Program Mapping

**Approved:** A7, SC1–SC4, CC4, O11, §9 qualification, IM4.

- A program-specific course has `courses.program_id` = its program.
- A shared course is one row linked to each program Admin selects through `ProgramCourses` (SC1, CC4); never available to all programs automatically.
- Admin alone selects programs (SC3). The import never derives associations without that selection (IM4). The dataset `program` column is therefore source information, not Admin's selection.
- Classification is decided per course (SC4); not derived from `requirement_category`, `course_type` or code prefix.
- Every referenced program must exist and be approved before writing (IM4, Q14.2).

| # | Item | Status |
|---|---|---|
| M1 | `ProgramCourses` table, entity, mapping and migration do not exist | Implementation Gap; design and migration **Pending Decision** (SC-T1, PD-5) |
| M2 | Meaning of `ProgramId = null` before `ProgramCourses` exists | **Pending Decision** (SC-T1) |
| M3 | Per-course classification of the 78 courses | **Pending Decision** (PD-4) |
| M4 | How Admin records the program selection (import screen, reviewed file, other) | **Pending Decision** (PD-9) |
| M5 | Uncommitted `programId` nullable change in `CourseController` / `GetAllCourse.cshtml` | **Pending Decision** (PD-7) |
| M6 | `courses.program_id` FK is `Cascade`: deleting a program deletes its courses. A9 covers new FKs only | **Pending Decision** (PD-15); unchanged |
| M7 | SC2 does not affect stage-one import (no CLOs in dataset) | Approved; no import action |

---

## 8. Foreign-Key Dependencies

**Current schema (`AppDbContext.cs`, model snapshot):**

| FK | Nullable | Delete behaviour | Relevance |
|---|---|---|---|
| `courses.program_id → programs.id` | Yes | Cascade | Program must exist before a program-specific course |
| `course_goals.course_id → courses.id` | Yes | Cascade | Not imported (Q14.3) |
| `program_goals.program_id → programs.id` | Yes | Cascade | Not imported (Q14.3) |
| `course_instructors.course_id → courses.id` | Yes | Cascade (to become Restrict, O15) | Not imported (Q14.4) |
| `users.program_id → programs.id` | Yes | NoAction | Not imported |
| `ProgramCourses` (proposed) | — | Not designed | **Pending Decision** (SC-T1); A9 implies `Restrict`/`NoAction` |

**Import order (Approved, IM5):**
1. `programs` — approved records with an official code only (Q14.2, PD-3).
2. `courses` — after their program exists (program-specific), or per SC-T1 (shared).
3. `ProgramCourses` links — after the course and each selected program exist (only once SC-T1 is approved).
4. Prerequisites and requirement rules — out of scope until a target schema and decision exist.

**FK validation (Approved, IM4):** every `program_id` and every `ProgramCourses` program reference must resolve to an existing, approved program in stage 1 and again inside the stage-2 transaction.

---

## 9. Import Execution Strategy

**Approved (IM1).**

**Stage 1 — Validate and report (no writes to application tables):**
1. Read source files (BOM-aware, RFC 4180).
2. Apply V1–V12 (§5) and duplicate checks (§6).
3. Classify every record: *importable*, *excluded* (reason codes, §13), *conflict* (manual review).
4. Produce the pre-import report (IM8, §11).
5. Admin reviews the report, resolves conflicts manually (IM3), selects programs per course (IM4) and approves the importable set.

**Stage 2 — Approved import:**
1. Re-validate the approved set against the current database (codes, programs).
2. Write in dependency order (IM5) inside one transaction (IM6).
3. Produce the post-import report (IM8) and run verification (§12).

**Pending (technical realisation, not rules):**
- Where stage-1 results are held (report file vs staging table; a table is a schema change) — PD-9.
- Import mechanism (application feature, admin tool, script). The current UI path requires a mark (`IsValidMark`), which is consistent with MK7 but means no dataset course can pass it today (DL-3) — PD-9, DS-1.
- Who may run the import (Admin-only is consistent with SC3 and current `AdminOnly` course actions, but is not decided for imports) — PD-9.

---

## 10. Transaction and Rollback

**Approved (IM6, IM7).**

- All writes for one approved import run in **one database transaction** (IM6).
- Excluded and conflict records are removed in stage 1 (IM2, IM3), so they never cause a rollback. Partial success means "the approved subset imported in full", never "some writes committed after a failure".
- Any unexpected technical error (DB exception, constraint or FK violation, concurrent unique-key conflict) **rolls back the whole transaction**; no data from that run remains (IM7).
- After a rollback, stage 1 is re-run before any retry.

**Implementation gap:** no explicit transactions exist in the code (`BeginTransaction` is not used). `InputValidation.TrySaveChanges` wraps a single `SaveChanges` and maps `DbUpdateException` to `false`. A multi-step import (programs then courses then links) needs explicit transaction handling.

---

## 11. Audit Trail and Reports

**Approved (IM8, Q15):** a pre-import and a post-import report for every run; excluded records are recorded.

**Pre-import report content:**
- Source file names, sizes and checksum; dataset version (V1.5).
- Counts: total, importable, excluded (by reason), conflicts.
- Per record: code, Arabic name, status, reason codes, selected program(s), classification.
- Approving Admin and date.

**Post-import report content:**
- Run identifier, start/end time (UTC), outcome (committed / rolled back).
- Rows inserted per table with new ids.
- Records already present and conflicts left for review.
- Error summary on rollback (details logged server-side only, consistent with `TrySaveChanges`).

The content lists above are the proposed minimum; adjust when the realisation is decided.

**Pending / gaps:**
- No audit table, import log or `created_by` column exists → Implementation Gap.
- Audit storage (database table vs file) and retention → **Pending Decision** (PD-10). A table is a schema change needing separate approval.

---

## 12. Post-Import Verification

Proposed checks. Any database check needs separate approval and is read-only.

| # | Check | Basis |
|---|---|---|
| P1 | Inserted course count = approved importable count | IM8 |
| P2 | Every imported code appears exactly once in `courses` | CC1 |
| P3 | No imported row has an empty or provisional English name | Q15, EN1 |
| P4 | No imported row has a default or unverified mark | MK3, MK7 |
| P5 | Program-specific courses reference the selected program; shared courses have exactly the selected `ProgramCourses` links | SC1, CC4, IM4 |
| P6 | No `مراجعة` record was imported | Q14.2 |
| P7 | No CLOs, PLOs, mappings, students or enrollments created | Q14.3, Q14.4 |
| P8 | Pre-existing rows (including `TEST-OBE-C1/C2`) unchanged | IM3 |
| P9 | Excluded-record list matches the pre-import report | IM2, IM8 |

---

## 13. Excluded Records

### 13.1 Exclusion reason codes (Approved via IM2)

| Code | Reason | Basis |
|---|---|---|
| X-REVIEW | Status `مراجعة` | Q14.2 |
| X-NAME | No official English name (empty or provisional only) | Q15, EN1 |
| X-MARK | No documented, verified official mark | MK7 (no default: MK3) |
| X-DUP | Duplicate or conflicting code (file or database) | CC1, IM3 |
| X-PROG | Program not approved, not selected, or not existing | SC1, Q14.2, IM4 |
| X-CLASS | Shared/program-specific classification not decided | SC4 |
| X-SCHEMA | No target schema (prerequisites, rules, hours, category, type) | Scope pending (PD-11) |

### 13.2 Current exclusion status (from the files)

| Record set | Count | Reasons |
|---|---|---|
| Program `SE` | 1 | X-REVIEW (code assumed, not official) |
| Courses 182108, 501334, 505453, 184113, 185110 | 5 | X-REVIEW, X-NAME, X-MARK, X-CLASS, X-PROG |
| Remaining courses (`مؤكد`) | 73 | X-NAME, X-MARK, X-CLASS, X-PROG |
| Prerequisites | 7 | X-REVIEW, X-SCHEMA |
| Requirement rules | 5 | X-SCHEMA (4 also X-REVIEW) |

**Importable now: 0 programs, 0 courses.** Each of X-NAME, X-MARK and X-PROG alone excludes every course.

### 13.3 Known inconsistencies in `REVIEW_REQUIRED.csv` (Pending Decision, PD-14)

- Entries for 501305 and 503499 appear stale (README V1.2/V1.4 record their approval). 503496 is listed for prerequisites never recorded.
- 501334 is `مراجعة` in `courses.csv` but absent from `REVIEW_REQUIRED.csv`.
- Proposal (not approved): `courses.csv` status is authoritative.

---

## 14. Pending Decisions

None of the following is approved by this document.

| # | Decision needed | Blocks | Status |
|---|---|---|---|
| PD-1 | Source of **official** English course names | All courses (X-NAME) | Pending Decision |
| PD-2 | Source of documented official marks (MK7); final meaning and role of `Course.Mark` (MK5 → Q3) | All courses (X-MARK) | Pending Decision |
| PD-3 | Official program code and approval of program `SE`; whether its English name counts as official; `isActive` value | Program and all courses | Pending Decision |
| PD-4 | Per-course shared/program-specific classification (SC4) | Mapping | Pending Decision |
| PD-5 | `ProgramCourses` schema and migration (SC-T1); meaning of `ProgramId = null` meanwhile | Shared courses | Pending Decision |
| PD-6 | CC6 remediation plan and CC-T1 index details (name, NULL filter vs `NOT NULL`, trimming, case) | DB-level duplicate guarantee | Pending Decision |
| PD-7 | Uncommitted `programId` nullable change in `CourseController` and `GetAllCourse.cshtml` | Shared courses through the app | Pending Decision |
| PD-8 | DS-1 technical compatibility review | Import authorization | Pending Decision (open) |
| PD-9 | Import mechanism, staging location, program-selection method, who may run the import | Implementation of IM1/IM4 | Pending Decision |
| PD-10 | Audit storage (table vs file) and retention | Implementation of IM8 | Pending Decision |
| PD-11 | Scope of prerequisites, requirement rules, credit hours, category, type | Later stages | Pending Decision |
| PD-12 | Record EN1, Q15, MK7, IM1–IM8, the identifier reconciliation and the CC5 results in `PHASE_12_3_DATABASE_DESIGN_APPROVED.md` | Traceability | Pending (separate documentation task) |
| PD-13 | Keep or remove `TEST-OBE-C1/C2` | Verification baseline | Pending Decision |
| PD-14 | `REVIEW_REQUIRED.csv` inconsistencies (§13.3) | Data approval | Pending Decision |
| PD-15 | Existing `Cascade` delete on `courses.program_id` | Protection of imported data | Pending Decision |
| PD-16 | Course-code format rule | Validation | Pending Decision |

---

## 15. Implementation Readiness Assessment

| Area | Ready? | Reason |
|---|---|---|
| Scope | Yes | Q14.1–Q14.4 approved |
| Import rules | Yes | Q15, EN1, MK3, MK7, CC1–CC3, SC1–SC4, IM1–IM8 approved |
| Source data | **No** | Dataset limitations DL-1 to DL-5 (§4.3) |
| Validation | Partly | V1–V10 defined; V11, V12 pending |
| Duplicate handling | **No** | CC2 index and CC3 check not implemented; CC6 plan pending |
| Course–program mapping | **No** | `ProgramCourses` not designed (SC-T1); no classifications (SC4) |
| FK order | Partly | Approved (IM5); `ProgramCourses` missing |
| Execution, transaction, rollback, audit | **No** | Rules approved (IM1, IM6–IM8); mechanism and storage pending (PD-9, PD-10); no implementation |
| Decision records | **No** | Discussion-approved decisions not yet in the approved design document (PD-12) |

**Verdict: NOT READY for implementation.** The rules are now defined, but the current dataset yields **zero importable records**, and the schema, classification and source-data decisions are still pending.

---

## 16. Recommended Next Steps

Each step needs separate approval. None is started by this document.

1. **Documentation:** record EN1, Q15, MK7, IM1–IM8, the identifier reconciliation (§3.3) and the CC5 results in the approved design document (PD-12).
2. **Data acquisition:** official English names (PD-1), documented official marks (PD-2), official program code and approval (PD-3). Resolve the five `مراجعة` courses and `REVIEW_REQUIRED.csv` (PD-14).
3. **Classification:** Admin classifies each course and selects programs (PD-4).
4. **Schema design (approval required):** `ProgramCourses` (PD-5), CC2 index after the CC6 plan (PD-6), any staging or audit table (PD-9, PD-10). Decide on the `Cascade` FK (PD-15).
5. **Code decision:** keep, modify or reject the uncommitted `programId` change (PD-7).
6. **DS-1 compatibility review** (PD-8), then a written import implementation plan for review before any code is authorized.

---

## 17. Decision Traceability

### 17.1 Recovered from committed project documentation

| IDs | Document | Commit |
|---|---|---|
| A1–A12 | `PHASE_12_3_DATABASE_DESIGN_APPROVED.md` §2.1 | `c90f5cf` |
| O1–O20 | `PHASE_12_3_DATABASE_DESIGN_DECISIONS_ADDENDUM.md` §1; approved doc §2.2 | `c90f5cf` |
| Q14.1–Q14.4; DS-1 (open compatibility review) | Approved doc §2.3, §13.1 | `42fb4d7` |
| SC1–SC4; §9 coordinator qualification; SC-T1 (open) | Approved doc §2.4, §9, §13.1 | `3eb8a8a` |
| CC1–CC6; CC-T1 (open) | Approved doc §2.5, §13.1 | `f407fd2` |
| MK1–MK6 | Approved doc §2.6 | `cd1f119` |
| Q1–Q13 (open) | Approved doc §13.1 | `c90f5cf` and later |

### 17.2 Approved in the Phase 12.3 discussion (not yet in committed documentation)

| ID | Approved | Written record so far |
|---|---|---|
| EN1 | 2026-12-09 (as "DS-1 English names"); renamed EN1 in this revision | Progress backup §3.1 (untracked); this document |
| Q15 | 2026-12-09 | Progress backup §3.2 (untracked); this document |
| MK7 | 2026-12-09 (as "MK3 latest wording"); recorded separately as MK7 in this revision | Progress backup §3.3 (untracked); this document |
| IM1–IM8 | 2026-12-09 (import specification reconciliation instruction) | This document only |
| Identifier reconciliation (§3.3) | 2026-12-09 | This document only |

### 17.3 Recorded but not a decision

| Item | Record |
|---|---|
| CC5 inspection results | Progress backup §2.5 (untracked) |
| Dataset limitations DL-1 to DL-8 | This document §4.3 (read from the files) |

---

## Document Status

- Revision 2 modified only this file. No application code, entity, controller, service, view, configuration, migration, CSV or other document was changed.
- No database connection and no SQL. Database facts come from the progress backup's record of the earlier approved CC5 inspection.
- No build, test, migration or import was run.
- No Git operation was performed. Existing uncommitted changes and untracked files are unchanged.

**Status:** `Import Specification (Rev. 2) — Documentation Only — Not Ready for Implementation`.
