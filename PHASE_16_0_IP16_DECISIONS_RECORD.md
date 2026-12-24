# Phase 16.0 — IP16 Design Decisions Record

Date: 2026-12-10 · Branch `feature/openai-chat-integration` · HEAD `cd1f119eab3ad380c4762f8194f95656ceddbabe`
Source audit: `PHASE_13_6_IP16_READ_ONLY_AUDIT_REPORT.md`. Authoritative record: `PHASE_12_3_DATABASE_DESIGN_APPROVED.md` §2.16.

**Documentation only.** No code, schema, data, migration or import changes. D4 was not executed, and the D5 migration was neither created nor applied.

---

## 1. Identifiers

The decisions were called **D1–D6** and the ambiguity **K1** in the Phase 13.6 report.
- `K1` is **already used** in the approved document: risk K1 in §13.2 (empty `course_instructors` rows).
- To avoid reusing an identifier, they are recorded with a scoped prefix:

| Phase 13.6 name | Recorded ID |
|---|---|
| D1–D6 | **IP16-D1 – IP16-D6** |
| K1 | **IP16-K1** |

The meaning is unchanged. Below, "D1" means IP16-D1, and so on.

## 2. Approved Decisions (status: APPROVED, design only)

### IP16-D1 — Transitional `Course.ProgramId`: Option A
`Course.ProgramId` stays temporarily as a **synchronised compatibility field derived from `ProgramCourses`**:
- exactly one link: `ProgramId` = that linked program's ID
- zero links: `ProgramId = NULL`
- more than one link: `ProgramId = NULL`

**`ProgramCourses` is the authoritative relationship.** No application code or import process may intentionally leave the two representations inconsistent.

### IP16-D2 — CLO-to-PLO scope
O11 is interpreted using the authoritative `ProgramCourses` links:
- A CLO may map to a PLO only if the PLO's program is explicitly linked to the CLO's course.
- A shared course may map only to PLOs of its explicitly linked programs.
- A null `Course.ProgramId` alone never grants cross-program mapping permission.

### IP16-D3 — Last-link removal when CLOs exist
- The last program link of a course that has CLOs may not be removed.
- The course must not become Unassigned until the SC2 review mechanism exists and approves the reclassification.
- The existing C3 (`CourseController`) and PC-4 (SC2 condition in `LinkProgram`) safeguards stay.

### IP16-D4 — Backfill of existing missing links
The design and target records are approved, for the development database only:
- Program 1 → Course 1 (`TEST-OBE-C1`)
- Program 1 → Course 2 (`TEST-OBE-C2`)

It may run only after a **fresh full backup** and **separate execution approval**. **Not performed in Phase 16.0.**

### IP16-D5 — IP14 delete behaviour
- `courses.program_id` changes from `ON DELETE CASCADE` to **`ON DELETE NO ACTION`**.
- The migration must ensure that deleting a Program never silently deletes its Courses, CLOs or related academic records.
- It needs a separately reviewed migration, a backup and execution approval. **Not created or applied in Phase 16.0.**

### IP16-D6 — Import synchronisation (Stage 2, under D1)

| Admin selection | Result |
|---|---|
| Exactly one program | `Course.ProgramId` = that program, plus the matching `ProgramCourses` link |
| More than one program | `Course.ProgramId = NULL`, plus all explicitly selected links |
| No program | **The course is rejected from import.** No program is inferred |

- Both representations are written in the same database transaction (IM6).
- The explicit Admin program-selection rule (IM4) stays mandatory.

## 3. IP16-K1 — Classification Clarification

- The phrase `ProgramId = null` in A7 and O11 is a **legacy description**, not the authoritative definition of Shared.
- **Authoritative classification** (PC-R1–PC-R3):
  - 0 links = **Unassigned**
  - 1 link = **ProgramSpecific**
  - 2 or more links = **Shared**
- No classification may be inferred from `Course.ProgramId`, course type, category, code or name (SC4, PC-R10).
- **The approved business intent of A7 and O11 is unchanged.** A shared course serves several programs, and cross-program mapping is limited to shared courses, within their explicitly linked programs (SC1, D2).
- The A7 and O11 wording in §2.1 and §2.2 was **not edited**. A clarification note was added in §2.16 and §9.

## 4. SC-T1 Status

| Part | Status |
|---|---|
| `ProgramCourses` schema, constraints and migration | **Done.** Implemented in Phase 13.2, applied and verified in Phase 13.4 |
| Meaning of `ProgramId = null` | **Resolved** by D1 and K1 |
| SC2 review mechanism for reclassifying courses with CLOs | **Open.** Not implemented. Until it exists: courses with CLOs can't be reclassified in ways that break mapping integrity (C3, PC-4), and last-link removal is blocked (D3) |

SC-T1 stays listed as open in §13.1, with an update note separating the parts. It is **not** marked complete.

## 5. Execution Approval Gates

Each gate needs **separate, explicit approval**. Nothing below is authorised by this record.

| Gate | Sub-phase | Content | Preconditions | Migration | Data change |
|---|---|---|---|---|---|
| G1 | 16.1 | Read-only `CourseProgramScope` helper; `GetCourseLinks` uses it | Approval | No | No |
| G2 | 16.2 | **D4** backfill of (1, 1) and (1, 2) through `POST /ProgramCourse/LinkProgram` as Admin | Fresh full backup, verified; execution approval | No | +2 link rows |
| G3 | 16.3 | **D1** synchronisation in create, edit, link and unlink (one `SaveChanges`); C1 and C2 replaced by the sync rule | G2 done; test project recommended | No | New writes only |
| G4 | 16.4 | **D2** and **D3** guards on links (NEW-03 by linked-program sets; last-link rule); NEW-02 kept | G3 | No | No |
| G5 | 16.5 | UI: classification, linked programs, Unassigned vs Shared labels, link management panel | G3 | No | No |
| G6 | 16.6 | *(Future)* CLO→PLO mapping endpoints enforcing **D2** and SC1 | G4; coordinator schema decision for O18 | No | No |
| G7 | 16.7 | **D5** migration: `courses.program_id` → NO ACTION; rewrite the `DeleteProgram` checks P-2 and P-3 | Reviewed migration; full backup; execution approval | **Yes** | No |
| G8 | 16.8 | Remove `Course.ProgramId` | Every PID dependency gone (audit §5.3); backup; approval | **Yes** | Column dropped |
| G-IMP | Stage 2 import | **D6** synchronised writes in one transaction | D1 and D6 approved (done); G3 and G7 strongly recommended first; IM1–IM8 gates | No | Import |

Authentication (Security Phase 1.1) is not touched by any gate.

## 6. Documentation Files Changed

| File | Change |
|---|---|
| `PHASE_12_3_DATABASE_DESIGN_APPROVED.md` | **Modified, additions only**, except one table row extended in place (below) |
| `PHASE_16_0_IP16_DECISIONS_RECORD.md` | **New**: this record |

Changes to `PHASE_12_3_DATABASE_DESIGN_APPROVED.md`:
- **§2.4:** update note after the SC-T1 paragraph.
- **§2.11:** new source row for Phase 16.0, explaining the `IP16-` prefix.
- **§2.15:** update note: migration applied in Phase 13.4; C1–C3 added in Phase 13.3.
- **New §2.16:** IP16-D1–IP16-D6 table, IP16-K1 clarification, relation to earlier decisions.
- **§9:** K1 and D2 clarification bullet.
- **§13.1, SC-T1 row:** the original text is kept verbatim and an "update Phase 16.0" sentence is appended. This is the only line changed rather than added.
- **§13.4:** Phase 16.0 status table (IP5 applied; IP14 designed by D5; IP16 decided, implementation pending; IP4; SC-T1).
- **§14:** decisions checklist item; SC-T1 sub-items (schema done, SC2 open); migration applied; IP16 execution items (D4, D5, code).
- **§15:** history entry.
- **Status footer:** Phase 16.0 line.

**Not modified:**
- `PHASE_12_3_IMPORT_SPECIFICATION.md`
- `PHASE_12_3_DESIGN_PROGRESS_BACKUP.md`
- any source, migration, CSV or ZIP file

### Proposed cross-reference (not applied, needs approval)

The import specification's Revision 3 notice doesn't yet mention how Stage 2 writes `Course.ProgramId`. I propose adding one line to that notice:

> - **IP16-D6 (Phase 16.0):** Stage 2 writes `Course.ProgramId` and `ProgramCourses` together in one transaction: one selected program gives `ProgramId` = that program plus its link; several give `ProgramId = NULL` plus all links; none rejects the course. See `PHASE_12_3_DATABASE_DESIGN_APPROVED.md` §2.16.

It is not strictly required, because the approved document is authoritative. **Not edited; awaiting your decision.**

## 7. Diff Review Result

Compared `PHASE_12_3_DATABASE_DESIGN_APPROVED.md` with a copy taken before editing:
- **64 lines added, 1 line changed.** The changed line is the SC-T1 row; its original text is verified as an unchanged prefix of the new line.
- Lines for **A7, O11, SC2, PC-R9 and IM4 are byte-identical** before and after. No approved decision text was edited or reopened.
- D1–D6 and K1 are recorded consistently:
  - with the same wording in §2.16 and this record
  - cross-referenced in §2.11, §9, §13.1, §13.4, §14, §15 and the status footer
- The source-code part of the Git diff is unchanged: MD5 `38fb0a5f…` before and after. No implementation or database action occurred.
- Unchanged files:

| File | MD5 |
|---|---|
| `PHASE_12_3_IMPORT_SPECIFICATION.md` | `fdabae9d…` |
| `PHASE_12_3_DESIGN_PROGRESS_BACKUP.md` | `3845d8e4…` |
| Names CSV | `0D83E5C4…` |
| Dataset ZIP | `007E4EC4…` |

## 8. Git Status

Branch `feature/openai-chat-integration`, HEAD `cd1f119eab3ad380c4762f8194f95656ceddbabe`.

**Modified tracked files (9):**
- `OBE/Controllers/CourseController.cs`
- `OBE/Controllers/ProgramController.cs`
- `OBE/Migrations/AppDbContextModelSnapshot.cs`
- `OBE/Models/AppDbContext.cs`
- `OBE/Models/Course.cs`
- `OBE/Models/Program.cs`
- `OBE/Validation/InputValidation.cs`
- `OBE/Views/Course/GetAllCourse.cshtml`
- `PHASE_12_3_DATABASE_DESIGN_APPROVED.md` (also changed in this phase)

**Untracked files:**
- the 3 zip files
- `OBE/Controllers/ProgramCourseController.cs`, `OBE/Models/ProgramCourse.cs`
- the 2 `20261209204327_AddProgramCourses` migration files
- `GetAllCourse - Copy.cshtml`
- the mistyped `AppRoles.cs` file
- `PHASE_12_3_DESIGN_PROGRESS_BACKUP.md`, `PHASE_12_3_IMPORT_SPECIFICATION.md`
- the Phase 13.1, 13.2, 13.3, 13.4, 13.5.1, 13.5 and 13.6 reports
- **new:** `PHASE_16_0_IP16_DECISIONS_RECORD.md`

No staging, commit, push, pull, reset, clean, checkout or stash. All earlier modified and untracked files are preserved.

## 9. Confirmation

**No code, schema, data, migration or import changes were made in Phase 16.0.**
- The database was not accessed.
- The D4 backfill was not performed, and the D5 migration was not created.
- The Phase 13.5 test accounts and records are untouched.

**Status:** stopped for review. Phase 16.1 not started.
