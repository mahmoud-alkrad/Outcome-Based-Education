# Phase 12.3 — Design Progress Backup

Date: 2026-12-09 · Branch: `feature/openai-chat-integration` · Documentation only

This file preserves the state of Phase 12.3 so that work can resume in a new session. It does **not** replace or override the authoritative design document. Where this file and `PHASE_12_3_DATABASE_DESIGN_APPROVED.md` differ, the approved design document governs for decisions recorded there; items marked **Requires Review** below must be reconciled explicitly before use.

---

## 1. Project and phase context

- **Project:** OBE (Outcome-Based Education) system, ASP.NET Core MVC, EF Core, SQL Server. Code under `Outcome-Based-Education-OBE-system-main/OBE/`.
- **Phase 12.3:** database design for student enrollment, sections, assessments, per-CLO student marks, CLO/PLO calculation, roles, and the initial curriculum import from Dataset V1.5. **Documentation and design only. No implementation has started.**
- **Authoritative design document:** `PHASE_12_3_DATABASE_DESIGN_APPROVED.md` (Arabic). Supporting documents: `PHASE_12_3_DATABASE_DESIGN_AUDIT.md`, `PHASE_12_3_DATABASE_DESIGN_DECISIONS_ADDENDUM.md` (source of O1–O20).
- **Dataset:** `C:\Users\User\Downloads\OBE_Software_Engineering_Dataset_v1_5 (1).zip` (identical to `..._v1_5.zip`). Files: `programs.csv` (1 row), `courses.csv` (78), `course_prerequisites.csv` (7), `requirement_rules.csv` (5), `REVIEW_REQUIRED.csv` (11), `README_AR.md`.
- **Proposed English names:** `C:\Users\User\Downloads\OBE_V1.5_Proposed_English_Course_Names.csv` (78 rows, all `Provisional`).

### Git state at the time of this backup

Local commits on `feature/openai-chat-integration`, **not pushed** (4 ahead of `origin`):

| Commit | Message |
|---|---|
| `42fb4d7` | docs(phase-12.3): approve Dataset V1.5 Q14 decision |
| `3eb8a8a` | docs(phase-12.3): document shared course rules |
| `f407fd2` | docs(phase-12.3): approve global course code uniqueness |
| `cd1f119` | docs(phase-12.3): document temporary Course.Mark decision |

Pre-existing uncommitted changes (not part of Phase 12.3 documentation; left untouched):
- Modified: `OBE/Controllers/CourseController.cs`, `OBE/Views/Course/GetAllCourse.cshtml` (make `programId` optional for shared courses; decision pending, see §5).
- Untracked: `OBE/Controllers.zip`, `OBE/Models.zip`, `OBE/Views.zip`, `OBE/Views/Course/GetAllCourse - Copy.cshtml` (identical to the committed view), `ntent .Outcome-Based-Education-OBE-system-mainOBESecurityAppRoles.cs` (repo root; looks like a mistyped redirect).
- This backup file itself is new and uncommitted.

---

## 2. Recovered approved decisions (from project documentation)

All items in this section were recovered from `PHASE_12_3_DATABASE_DESIGN_APPROVED.md` (committed `cd1f119`). Summaries are English paraphrases; **the Arabic text in that document is authoritative**.

### 2.1 A1–A12 (§2.1 of the approved document)

| ID | Summary |
|---|---|
| A1 | Assessment-based grading (Option B): one independent mark per student **per CLO within each assessment** |
| A2 | Academic year format `2026/2027`; semesters `First`, `Second`, `Summer`, used uniformly |
| A3 | Enrollment statuses `Active`, `Withdrawn`, `Completed`; withdrawn records kept, excluded from calculations per rules |
| A4 | Correlation levels H = 3, M = 2, L = 1 |
| A5 | Individual CLO/PLO threshold ≥ 50%; section CLO achieved if ≥ 70% of active students reach it; program PLO achieved if ≥ 70% of students with complete relevant evidence reach it |
| A6 | Missing required mark → `Incomplete`, not zero; assessment weights per CLO must total 100% |
| A7 | A shared course may have `ProgramId = null` and serve several programs; mapping and calculation stay per program |
| A8 | CLO/PLO results computed on demand; final percentages not stored initially |
| A9 | All new foreign keys `Restrict`/`NoAction` |
| A10 | Keep and evolve `course_instructors`; add `course_sections`; one instructor per section; students enroll in a section |
| A11 | `program_coordinators` table, managed by Admin; coordinators manage PLOs and CLO→PLO mappings of assigned programs only; cannot create/edit/delete programs or courses |
| A12 | Roles Admin, Instructor, Student, ProgramCoordinator; keep existing authentication; public registration creates no privileged accounts |

### 2.2 O1–O20 (§2.2, from the Addendum §1)

| ID | Summary |
|---|---|
| O1 | Assessment belongs to one section; instructor/student scope limited to their sections |
| O2 | S1: `course_sections.course_instructor_id` → `course_instructors`; exactly one instructor per section |
| O3 | No enrollment in two sections of the same course in the same year and semester; retakes allowed in other terms |
| O4 | Retake: only the latest attempt counts for PLO; earlier attempts kept |
| O5 | A final course mark exists, independent of CLO/PLO, computed from weighted assessments; details undecided |
| O6 | Excused absence → make-up assessment; `Incomplete` until done; never zero |
| O7 | Draft/publish; publish only when weights per CLO total exactly 100%; unpublished assessments excluded |
| O8 | Section CLO denominator includes `Active` and `Completed`, excludes `Withdrawn` |
| O9 | Students with incomplete evidence temporarily excluded from the denominator, shown `Incomplete` |
| O10 | Student's program official for PLO reports only after Admin approval |
| O11 | Cross-program CLO→PLO mapping only for shared courses (`ProgramId = null`) |
| O12 | Student self-registration stays `Pending` until Admin approval |
| O13 | Empty/unknown role → login refused, no automatic default |
| O14 | Admin selects one or more academic years for a program PLO report |
| O15 | Evolve `course_instructors`: `course_id`, `instructor_id` NOT NULL; course delete `Cascade` → `Restrict` |
| O16 | Academic operation permissions (Admin sections/enrollment; instructor assessments for own sections; CLO management) |
| O17 | Legacy self-registered Instructor accounts stay active; Admin reviews |
| O18 | Admin full PLO/mapping authority; coordinator within assigned programs |
| O19 | Report visibility per role |
| O20 | Admin manages all CLOs; Instructor only for courses they teach |

### 2.3 Q14 — Dataset V1.5 (§2.3, commit `42fb4d7`)

| ID | Summary |
|---|---|
| Q14.1 | Dataset V1.5 is the initial source for **program and course** data |
| Q14.2 | No record with status `مراجعة` (under review) is imported before approval |
| Q14.3 | No CLOs or PLOs are created from Dataset V1.5 (it contains none) |
| Q14.4 | Study-plan import is separate from student, enrollment and assessment data |

### 2.4 SC1–SC4 — Shared courses (§2.4 and §9, commit `3eb8a8a`)

| ID | Summary |
|---|---|
| SC1 | A shared course is available **only** to programs explicitly selected by Admin through the proposed `ProgramCourses` relationship; never automatically to all programs |
| SC2 | A course with existing CLOs or CLO→PLO mappings is not automatically converted to shared; blocked until reviewed and explicitly approved |
| SC3 | Only Admin creates/edits/deletes shared-course definitions and manages `ProgramCourses` links; coordinators limited to PLO and CLO→PLO management in assigned programs |
| SC4 | Shared vs program-specific is decided **individually per course**; never inferred from `requirement_category`, `course_type`, or code prefix |
| §9 qualification | A ProgramCoordinator may manage CLO→PLO mappings of a shared course **only if** that course is explicitly linked to the coordinator's program through `ProgramCourses`; otherwise they cannot manage its mappings or add their program's PLOs |

**`ProgramCourses` itself is a technical proposal, not an approved schema change** (open item SC-T1).

### 2.5 CC1–CC6 — Global course-code uniqueness (§2.5, commit `f407fd2`)

| ID | Summary |
|---|---|
| CC1 | `Course.Code` unique across the whole system, independent of `ProgramId` |
| CC2 | Future implementation includes a database-level unique index on `Course.Code` |
| CC3 | Application-level duplicate validation also kept, for a clear user error |
| CC4 | A shared course is one `Course` record linked via `ProgramCourses`, never duplicated per program |
| CC5 | Separately approved read-only database inspection before implementation |
| CC6 | No migration or data cleanup until inspection results are reviewed and a remediation plan approved |

**CC5 inspection was performed (read-only, approved) on 2026-12-09.** Database `OBE` (Development, local SQL Server, Windows auth), collation `SQL_Latin1_General_CP1_CI_AS`, `courses.code nvarchar(50) NULL`, no index covering `code`. Results: 2 courses; 0 NULL, 0 empty/whitespace, 0 duplicates (exact, trimmed, case-insensitive); no overlap with the 78 dataset codes. The 2 rows are test records `TEST-OBE-C1` (id 1) and `TEST-OBE-C2` (id 2), program_id 1, Arabic names "مقرر اختبار 1/2 (للتحقق فقط)", created per `G-15-Execution-Report.md`. **The remediation plan (CC6) is not yet approved; the results are not recorded in the approved design document.**

### 2.6 MK1–MK6 — Temporary `Course.Mark` decision (§2.6, commit `cd1f119`)

| ID | Summary (as committed) |
|---|---|
| MK1 | Keep `Course.Mark` unchanged for now |
| MK2 | No change to its type (`decimal(18, 2)`) or nullability |
| MK3 | No default value assigned to `Course.Mark` during Dataset V1.5 import |
| MK4 | Not used in new CLO, PLO or final-grade calculations |
| MK5 | Final role deferred to Q3 |
| MK6 | No migration or code change authorized |

The committed §2.6 also notes that current validation (`InputValidation.IsValidMark`) requires a Mark, so importing through the current app path conflicts with MK3; the import path remains under DS-1.

---

## 3. Latest decisions (approved in the latest discussion; **not yet in the approved design document**)

Source: user instruction of 2026-12-09 in the Claude Code session. These are recorded here as stated. They have **not** been added to `PHASE_12_3_DATABASE_DESIGN_APPROVED.md`.

### 3.1 DS-1 — English course names

- The 78 proposed English names in `OBE_V1.5_Proposed_English_Course_Names.csv` are **`Provisional`**, not official university-approved names.
- Keep them in that separate CSV file.
- **Do not import provisional translations into the database.**
- **Do not add a `TranslationStatus` field or migration** at this stage.
- Preserve the distinction between provisional and official names.

### 3.2 Q15 — Official English names only

- Courses with **official** English names may be imported.
- Courses with only provisional translations are temporarily **excluded**.
- Courses without official English names are temporarily **excluded**.
- Excluded courses are recorded for later review.
- Never use placeholder or invented English names.
- **Do not relax** the existing `name_en` requirement.
- Do not overwrite existing English names without explicit authorization.

### 3.3 MK3 (latest wording) — Official course mark only

- `Course.Mark` must represent the documented **official** course mark.
- Never invent a mark or use an arbitrary default value.
- Courses without a verified official mark are temporarily **excluded** and recorded for review.
- Do not use `Course.Mark` automatically in CLO/PLO calculations.
- No database changes or migrations at this stage.

### 3.4 Reconciliation required (not resolved here)

1. **MK3 wording differs from the committed MK3/MK5.** Committed MK3 says only "no default value during import"; committed MK5 defers the field's role to Q3. The latest MK3 additionally defines `Course.Mark` as "the documented official course mark" and adds an exclusion rule. This assigns a meaning that MK5 deferred. **Requires Review** before updating the approved document.
2. **Combined effect on the import (observation, not a decision).** Dataset V1.5 contains no official English names (all 78 are `Provisional`) and no mark values. Under Q15 and the latest MK3, **all 78 courses are currently excluded**. In addition, the only program record is `مراجعة` (Q14.2). As things stand, no course is importable until official English names and verified official marks are obtained.
3. **ID collision.** "MK3" now refers to two wordings. A future update should either amend MK3 explicitly or assign a new ID.
4. Q15 is a new decision ID; Q1–Q14 exist in §13.1 of the approved document.

---

## 4. Decision-status table

| Decision ID | Description | Status | Notes |
|---|---|---|---|
| A1–A12 | Core design decisions | Approved | Approved doc §2.1 |
| O1–O20 | Addendum decisions | Approved | Approved doc §2.2; Addendum §1 |
| Q14.1–Q14.4 | Dataset V1.5 as initial source; exclusions; no CLO/PLO; separate import | Approved | §2.3, commit `42fb4d7` |
| SC1–SC4 | Shared-course rules | Approved | §2.4, §9, commit `3eb8a8a` |
| §9 coordinator qualification | Coordinator manages shared-course mappings only if linked via `ProgramCourses` | Approved | §9, §15, commit `3eb8a8a` |
| CC1–CC6 | Global unique `Course.Code` | Approved | §2.5, commit `f407fd2` |
| MK1–MK6 | Temporary `Course.Mark` decision (as committed) | Approved | §2.6, commit `cd1f119` |
| DS-1 English names | Provisional names kept in CSV; not imported; no TranslationStatus field | Approved (latest) | Not yet in approved doc |
| Q15 | Import only courses with official English names | Approved (latest) | Not yet in approved doc |
| MK3 (latest wording) | `Course.Mark` = official mark; exclude courses without one | Requires Review | Differs from committed MK3/MK5 (§3.4) |
| `ProgramCourses` schema | Link table for shared courses | Pending | Technical proposal only (SC-T1) |
| DS-1 compatibility review | Dataset V1.5 vs database design | Pending (open) | Approved doc §13.1 |
| SC-T1 | `ProgramCourses` design; SC2 enforcement for CLOs without mappings; meaning of `ProgramId = null` meanwhile | Pending (open) | §13.1 |
| CC-T1 | Inspection done; remediation plan and index details | Pending (open) | Inspection results in §2.5 of this file |
| K20 | Data risk for the unique index | Pending | Inspection found no issues; plan not approved |
| Q1–Q13 | Open technical questions | Pending (open) | Approved doc §13.1 |
| Q3 | Final course mark, weights, relation to `courses.mark` | Pending (open) | Affects MK5 and the latest MK3 |
| `programId = null` code change | Uncommitted `CourseController.cs` + view change | Pending (user decision) | Audit recommended Modify: reject malformed `programId` |
| Course classification per course | Shared vs program-specific for each of the 78 courses | Pending | SC4; no classification made |
| Program record `SE` | Official code and approval | Pending | `programs.csv` status `مراجعة` |
| Test records `TEST-OBE-C1/C2` | Keep or remove | Pending | Do not block the index; no removal recommended without decision |

---

## 5. Pending decisions and unresolved questions

Recorded from DS-1 audits in this session. **None of these is approved.**

1. Program record: official code (`SE` is described as assumed) and approval.
2. Shared vs program-specific classification for each course (SC4), including other-department prefixes (505, 507, 508, 509).
3. Plan-structure data with no target in the schema: `credit_hours`, `requirement_category`, `course_type`, prerequisites (7, all `مراجعة`), requirement rules (5; 4 `مراجعة`). In scope or deferred.
4. Five courses under review: 182108, 501334, 505453, 184113, 185110 (excluded under Q14.2).
5. `REVIEW_REQUIRED.csv` inconsistencies: stale entries for 501305, 503499 (hours), 503496 (prerequisites never recorded); 501334 missing; 503410 and 508352 approval evidence unclear. Proposed: `courses.csv` status authoritative after approval (**not approved**).
6. Source of **official** English names (Q15) and of **verified official** marks (latest MK3).
7. Reconcile the latest MK3 wording with committed MK3/MK5 (§3.4).
8. Uncommitted `programId = null` change: keep, modify (reject malformed values), or reject; commit controller and view together if kept.
9. Untracked files (zip archives, view copy, mistyped file at repo root): keep or delete.
10. CC6 remediation plan and CC-T1 index details (name, NULL filter vs `NOT NULL`, trimming, case handling).
11. Q1–Q13 (approved doc §13.1).

---

## 6. Existing restrictions (in force)

- Documentation and design only; **no implementation** without explicit, separate approval per step (approved doc §12, §14).
- Do not modify application source code, models, controllers, views or configuration without approval.
- Do not connect to the database or run SQL without explicit approval; any approved inspection is read-only (`SELECT` only, `-K ReadOnly`).
- No migrations, database updates, imports or seeders.
- No builds or tests unless approved.
- Do not modify Dataset V1.5 or the proposed-names CSV.
- Do not stage, commit or push unless explicitly instructed; when committing, stage only the named file, verify `git diff --cached --name-only`, never push.
- Preserve existing uncommitted changes and untracked files.
- Never print connection strings or credentials. The configured connection is `ConnectionStrings:MvcTest` in `OBE/appsettings.json` (database `OBE`); no user-secrets file or environment override exists.
- Do not invent names, marks, codes or approvals; mark unverifiable items as requiring review.

---

## 7. Exact next task

**Next topic: Import Validation & Error Handling (design only).**

Pending design topics, **not approved implementation decisions**:
- Validation rules before import.
- Handling invalid records.
- Import error reporting.
- Partial success versus complete import failure.
- Duplicate detection.
- Protection of existing records.
- Import logging and traceability.
- Recording excluded records and exclusion reasons.

Subsequent work:
1. Review the source CSV files.
2. Validate course codes and relationships.
3. Review excluded records.
4. Prepare the import execution plan.
5. Review the plan before authorizing implementation.

---

## 8. Status summary

- **Approved and committed (local only):** A1–A12, O1–O20, Q14, SC1–SC4 (+ coordinator qualification), CC1–CC6, MK1–MK6.
- **Approved in the latest discussion, not yet in the approved document:** DS-1 English-names handling, Q15. The latest MK3 wording requires review against the committed MK3/MK5.
- **Open:** DS-1, SC-T1, CC-T1 (inspection done, plan pending), Q1–Q13 (incl. Q3).
- **Import readiness:** **not ready.** Under the current decisions no Dataset V1.5 course is importable (§3.4).
- **Implementation:** not started. No migrations, imports or code changes for Phase 12.3.
- **Git:** 4 local commits not pushed; this backup file uncommitted.

---

## 9. Resuming in a new Claude Code session

1. Open the repository root `C:\Users\User\Downloads\Outcome-Based-Education-OBE-system-main` on branch `feature/openai-chat-integration`.
2. Read this file first, then `PHASE_12_3_DATABASE_DESIGN_APPROVED.md` §2 (decisions), §9, §13.1 (open items), §14, §15.
3. Run read-only checks: `git status --short`, `git log --oneline -6`, `git rev-list --count origin/feature/openai-chat-integration..HEAD` (expect the state in §1 unless changed since).
4. If PowerShell shows Arabic as garbled text, run `[Console]::OutputEncoding = [System.Text.Encoding]::UTF8` or read files in an editor.
5. Ask the user to confirm §3.4 (MK3 reconciliation) and whether DS-1/Q15 should be added to the approved design document.
6. Then begin the next task in §7 (design discussion only). Do not implement, connect to the database, import, or commit without explicit approval.
