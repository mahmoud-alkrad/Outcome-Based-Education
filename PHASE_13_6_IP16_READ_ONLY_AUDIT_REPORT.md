# Phase 13.6 — IP16 Read-Only Audit: ProgramCourses vs Course.ProgramId

Date: 2026-12-10 · Branch `feature/openai-chat-integration` · HEAD `cd1f119eab3ad380c4762f8194f95656ceddbabe`
Paths are relative to `Outcome-Based-Education-OBE-system-main/OBE/` unless they are repo-root documents. Line numbers are for the current working copy.

**Read-only.** This report is the only file created. No code, documentation, database row, schema or source data was changed.

---

## 1. Executive Summary

- `ProgramCourses` exists, is enforced by the database, and is managed only by Admin. But **only 3 code paths read it**:
  - link management
  - two delete pre-checks
- **Every other course-to-program decision still uses `Course.ProgramId`:**
  - NEW-02, NEW-03
  - the `DeleteProgram` mapping check
  - course create and edit
  - the course list, its filter and its "Shared" label
  - the physical `courses.program_id` CASCADE
- **Three places still treat `ProgramId = null` as "shared"**: the course page label and filter, the course form option, and NEW-03's null-equals-null comparison. Under PC-R1–PC-R3, `null` with no links is **Unassigned**, not Shared.
- **No CLO→PLO mapping write path exists.** No controller adds `ProgramGoalCourseGoal` rows. So O11, O18 and SC1 mapping-scope rules are not enforced anywhere today, and they can't be violated through the app either. Any future mapping feature must use links.
- **Current data** (5 courses, 2 links):
  - 2 legacy courses have a program but no link.
  - 1 test course has links but no program.
  - No hard conflicts.
- **ProgramCoordinator** can't be implemented with the current schema: the role isn't assignable and there is no table assigning coordinators to programs.
- **Import:**
  - IP16 is **not** needed before Stage 1, which writes nothing.
  - Stage 2 needs **one decision before it runs**: what `Course.ProgramId` an imported course gets (D1). The full IP16 refactor is not required, as long as imports keep the two sources consistent.
- **Six decisions (D1–D6) are needed** before implementation (§5.3). The recommended sequence has 8 sub-phases (§7). Only two need migrations: IP14 and the final column removal.

---

## 2. Approved Decisions Reviewed

Sources:
- `PHASE_12_3_DATABASE_DESIGN_APPROVED.md`: A7, A9, A11, A12, O11, O12, O13, O18–O20, SC1–SC4, CC4, PC-R1–PC-R13, IM4, IP5, IP14, IP16
- `PHASE_12_3_IMPORT_SPECIFICATION.md` (Revision 3 notice)
- Phase 13.2, 13.3, 13.4 and 13.5 reports

| Decision | Relevance |
|---|---|
| PC-R1–PC-R3 | Classification by link count: 1 = ProgramSpecific, more than 1 = Shared, 0 = Unassigned |
| PC-R4 / CC4 | One `Course` row per course |
| PC-R5 / SC3 | Admin alone manages links |
| PC-R9 | `Course.ProgramId` kept until its dependencies are audited (**this audit**) |
| PC-R10 / SC4 | No inference from category, type, code or name |
| PC-R11 | Unlinking never deletes the course (and so not its CLOs) |
| PC-R12 | No Program or Course delete while links exist |
| PC-R13 / SC2 | Keep CLO→PLO mapping integrity; no automatic reclassification of courses with CLOs |
| A7 / O11 | Shared courses may have cross-program CLO→PLO mappings; program-specific courses only within their program. Text says "`ProgramId = null`" |
| SC1 | A shared course is available **only** to the programs Admin links explicitly |
| A9 / IP14 | New foreign keys Restrict; the existing `courses.program_id` CASCADE is pending (IP14) |
| O18 / O20 / A11 | Coordinator scope to assigned programs; Instructor CLO scope to courses they teach |
| NEW-02 / NEW-03 | No program move of a course, or course move of a CLO, that would make mappings cross-program |
| C1–C3 (Phase 13.3) | Transitional guards keeping `ProgramId` and links from contradicting |

No decision was reopened.

---

## 3. Dependency Inventory

**Source** column: **PID** = relies on `Course.ProgramId` or `Course.Program`. **PC** = relies on `ProgramCourses`. **Both** = uses both.

### 3.A Models and EF Core

| # | File:line | Current behaviour | Source | Required future behaviour | Risk | Dependencies | Recommendation |
|---|---|---|---|---|---|---|---|
| M1 | `Models/Course.cs:10` | `int? ProgramId` (nullable since the uncommitted IP7 change) and `Program` navigation | PID | Kept until the final sub-phase; then removed | High if removed early | All PID rows below | Keep. Remove only in sub-phase 16.8, after every PID dependency is gone |
| M2 | `Models/AppDbContext.cs:122–125` | `courses.program_id` → `programs` with **`DeleteBehavior.Cascade`**. Deleting a program deletes its legacy-owned courses, their CLOs, instructors and CLO mappings | PID | No academic cascade (A9 direction). Pending IP14 | **High** | `DeleteProgram` checks (P2, P3), M1 | Sub-phase 16.7: migration to NO ACTION, after decision D5 |
| M3 | `Models/AppDbContext.cs:241–264`; `Models/ProgramCourse.cs` | Primary key (ProgramId, CourseId); both foreign keys Restrict; index on CourseId; `created_at` | PC | Authoritative relationship | Low | — | Keep unchanged |
| M4 | `Models/Course.cs:31`, `Models/Program.cs:29` | `ProgramCourses` navigations | PC | Used by the new helper (16.1) | Low | — | Keep |
| M5 | `Models/Program.cs` (`Courses` collection) | Inverse of M1 | PID | Removed with M1 | Low | M1 | Remove in 16.8 |
| M6 | `Migrations/AppDbContextModelSnapshot.cs` | Matches the model; `AddProgramCourses` applied | — | — | — | — | 16.7 and 16.8 generate new migrations |
| M7 | `Models/User.cs:10`, `AppDbContext.cs:328–329` | `users.program_id`: one program per user, NO ACTION | (user) | Not a course dependency. Relevant to O10 and O18 (§5.2 X6) | Medium | Coordinator scope | Outside IP16; see X6 |
| M8 | `Models/ProgramGoal.cs:10` | `program_goals.program_id`: a PLO belongs to one program | (PLO) | Unchanged; PLO ownership is correct as is | Low | Mapping rules | Keep |

### 3.B Controllers and Endpoints

| # | File:line | Current behaviour | Source | Required future behaviour | Risk | Dependencies | Recommendation |
|---|---|---|---|---|---|---|---|
| C-1 | `CourseController.cs:51–52` (`ValidateCourse`) | Validates an optional `programId` exists | PID | Unchanged under Option A (D1); removed in 16.8 | Low | V2 | Keep |
| C-2 | `CourseController.cs:64–66` (`GetAllCourse`) | `Include(x => x.Program)`; the view shows the legacy program | PID | Show links and classification | Medium | V1 | 16.5: project linked programs and classification from `ProgramCourses` |
| C-3 | `CourseController.cs:91` (`CreateCourse`) | Stores `ProgramId`; **creates no link**. A course created with a program is ProgramSpecific by its Program field but Unassigned by links | PID | Creating with a program must also create its link, in the same save | **High** (creates a SET_BUT_NO_LINK state) | PC-R1, D1 | 16.3: add the `ProgramCourse` row in the same `SaveChanges` |
| C-4 | `CourseController.cs:147` (**NEW-02**) | Refuses a Program-field change when the course's CLOs have any PLO mapping | PID | Equivalent link-level rule already exists in `UnlinkProgram` (`ProgramCourseController.cs:149`) | Medium | C-5, C-6, X-1 | Keep while `ProgramId` exists. Under Option A it stays valid. Retire in 16.8 |
| C-5 | `CourseController.cs:153` (C3) | Refuses clearing the program of a course with CLOs (SC2) | PID | Same rule on links: removing the last link of a course with CLOs (making it Unassigned) needs SC2 review | Medium | SC-T1 | Keep. Add the link-level equivalent in 16.4 (D3) |
| C-6 | `CourseController.cs:160–161` (C2) | Refuses setting the Program field to a program the course is not linked to, if it has links elsewhere | Both | Under Option A this becomes the sync rule | Low | D1 | Replace with the 16.3 sync logic |
| C-7 | `CourseController.cs:168` | Writes `course.ProgramId` | PID | Under Option A, kept in sync with links | Medium | C-3 | 16.3 |
| C-8 | `CourseController.cs:196` (`DeleteCourse`) | Refuses while links exist (PC-R12) | PC | Correct | Low | — | Keep |
| P-1 | `ProgramController.cs:136` | Refuses delete while users reference the program | (user) | Unchanged | Low | — | Keep |
| P-2 | `ProgramController.cs:146–147` (`DeleteProgram` mapping check) | Refuses delete when a PLO of this program maps to a CLO whose course is not legacy-owned by it. **This mirrors the physical CASCADE path (M2)**, not classification | PID | Must follow the physical cascade as long as M2 exists. After 16.7 the program's courses are no longer deleted, and the check becomes "any mapping to this program's PLOs" | **High** if changed early | M2 | **Do not change before 16.7.** In 16.7, change it with the cascade |
| P-3 | `ProgramController.cs:153` | Refuses delete when the program has links, or one of its legacy-owned courses has links | Both | After 16.7: `pc.ProgramId == id` only | Medium | M2 | Simplify in 16.7 |
| PC-1 | `ProgramCourseController.cs:51–80` (`GetCourseLinks`) | Classification from link count (PC-R1–PC-R3) | PC | The authoritative classification | Low | — | Move the logic into the shared helper (16.1) |
| PC-2 | `ProgramCourseController.cs:103–106` | Duplicate link → 409 | PC | Correct | Low | — | Keep |
| PC-3 | `ProgramCourseController.cs:109–112` (C1) | A course with `ProgramId` = X can't be linked to Y | PID | Under Option A: adding a 2nd link makes the course Shared, so `ProgramId` becomes null (sync). SC2 still applies | Medium | D1, PC-4 | Replace in 16.3 with the sync rule |
| PC-4 | `ProgramCourseController.cs:116–120` (SC2) | For a course with CLOs, only a first link equal to `ProgramId` is allowed | Both | Same SC2 rule using links: a course with CLOs may only receive a link that keeps its classification, until SC2 review exists | Medium | SC-T1, D3 | 16.4: express it with the helper; keep the meaning |
| PC-5 | `ProgramCourseController.cs:149` (PC-R13) | Unlink refused while that program's PLOs are mapped to the course's CLOs | PC | Correct | Low | — | Keep. Add the D3 rule (last link of a course with CLOs) |
| PC-6 | `ProgramCourseController.cs:154` | Removes only the link (PC-R11) | PC | Correct | Low | — | Keep. Under Option A, also sync `ProgramId` |
| G-1 | `CourseGoalController.cs:40` | CLO must reference an existing course | — | Unchanged. Instructor scope (O20) needs `course_instructors`, not links | Low | O20 | Outside IP16 |
| G-2 | `CourseGoalController.cs:50` | Course list for the CLO form | — | Unchanged | Low | — | — |
| G-3 | `CourseGoalController.cs:103–111` (**NEW-03**) | Moving a mapped CLO to another course is refused only if the two courses' `ProgramId` differ. **`null == null` counts as the same program**, so a mapped CLO can move between two no-program courses even if they are linked to different programs | PID | A mapped CLO may move only to a course linked to **every** program whose PLOs it is mapped to | **Medium** (latent: 0 mappings, no mapping write path) | Helper, X-1 | 16.4: re-express with linked-program sets |
| G-4 | `ProgramGoalController.cs:110` (OBE-16) | A mapped PLO can't move to another program | (PLO) | Unchanged | Low | — | Keep |
| G-5 | `ProgramGoalController.cs:147` | PLO delete refused while mapped | (PLO) | Unchanged | Low | — | Keep |
| X-1 | *(none)* | **No endpoint creates CLO→PLO mappings** (no `ProgramGoalCourseGoals.Add` anywhere). Mappings can only come from SQL | — | A future mapping feature must allow a CLO→PLO pair only when the PLO's program is linked to the CLO's course (SC1, O11, PC-R1–PC-R3). Admin: all programs; Coordinator: assigned programs (O18) | High for the future feature; nothing today | Helper, D2, X6 | Build it on the helper (16.6). Not part of the minimal IP16 |
| X-2 | `CollegeGoalController.cs:44, 50, 90, 140` | College goal ↔ PLO; no course involvement | — | Unchanged | — | — | — |
| X-3 | `UserController.cs:41, 102, 116` | Registration requires a program for the user | (user) | Unchanged (Authentication is out of scope) | — | — | Untouched |

### 3.C Business Rules

| Rule | Current implementation | Gap |
|---|---|---|
| Course create | `ProgramId` only (C-3) | Creates no link, so classifications disagree |
| Course edit | `ProgramId`, with guards C-4 to C-6 | Links are only checked, never updated |
| Course delete | Link pre-check plus FK backstop | OK |
| Program delete | Users, cross-program mappings (P-2), links (P-3); then the physical CASCADE deletes legacy-owned courses | Courses with a program but **no links** (e.g. `TEST-OBE-C1` with its CLO) are **cascade-deleted** with the program (IP14) |
| Link / unlink | Links, plus the transitional C1 and SC2 guards | OK. D3 rule missing |
| Classification | `GetCourseLinks` only | The UI and NEW-03 use `ProgramId` |
| CLO create/edit | Any Admin or Instructor, any course | O20 scope not implemented (outside IP16) |
| CLO→PLO mappings | No write path | X-1 |
| Cross-program protections | NEW-02, NEW-03, P-2 use `ProgramId` | G-3 weakness on `null == null` |
| Coordinator scope | Role not assignable (`Security/AppRoles.cs:11`); no assignment table | X6 |
| Listing / filter | `ProgramId` (V1) | Wrong labels |
| Reports / calculations | None exist (A8: computed on demand; not built) | Future reports must use links |

### 3.D Views and UI

| # | File:line | Current behaviour | Source | Required | Risk | Recommendation |
|---|---|---|---|---|---|---|
| V1 | `Views/Course/GetAllCourse.cshtml:164, 191–196, 210–211` | Serialises `programId`; filter "shared" = `programId == null`; label **"Shared / Common Course"** for null | PID | Show classification (Unassigned / ProgramSpecific / Shared) and linked programs from links; filter by link | **Medium**: currently mislabels Unassigned courses as Shared, against PC-R3 | 16.5 |
| V2 | `Views/Course/GetAllCourse.cshtml:111–120, 268, 315–317` | Form option **"Shared / Common Course (No Program)"** sets `ProgramId = null`. It doesn't make a course Shared | PID | Under Option A the form's program field becomes "Initial program (optional)". Shared status comes only from links | Medium | 16.3 / 16.5: relabel; link management UI |
| V3 | *(missing)* | No UI for links: endpoints only | PC | Admin link management on the course page | Medium | 16.5 |
| V4 | `Views/CourseGoal/GetCourseGoals.cshtml:579–580, 624` | Variable named `allPrograms` actually holds courses (naming only) | — | None | Low | Optional rename, outside IP16 |
| V5 | `Views/Course/GetAllCourse - Copy.cshtml` | Untracked copy, not reachable by any action (the view name contains " - Copy") | PID | — | Low | Leave (user file). Mention only |
| V6 | `Views/Program/GetProgram.cshtml`, `Views/ProgramGoal/GetProgramGoals.cshtml` | No course membership shown | — | Optional: course count per program from links | Low | Optional in 16.5 |

---

## 4. Current Data Consistency (read-only queries, development database `OBE`)

| Measure | Value |
|---|---|
| Courses with `ProgramId` set / null / total | 3 / 2 / 5 |
| `ProgramCourses` links | 2: (2, 1002), (2, 1003) |
| CLOs | 1 (on `TEST-OBE-C1`) |
| CLO→PLO mappings / PLOs / course instructors | 0 / 0 / 0 |

| Course | ProgramId | Links | CLOs | Mappings | State |
|---|---|---|---|---|---|
| 1 `TEST-OBE-C1` | 1 | — | 1 | 0 | **Program set, no link.** Unassigned by links but program-specific by its Program field. Has a CLO (SC2) |
| 2 `TEST-OBE-C2` | 1 | — | 0 | 0 | **Program set, no link** |
| 1002 `TEST-C135-A` | NULL | 2 | 0 | 0 | **Null but linked.** ProgramSpecific by links; legacy code treats it as "no program" |
| 1003 `TEST-C135-B` | 2 | 2 | 0 | 0 | Consistent, ProgramSpecific |
| 1004 `TEST-C135-D` | NULL | — | 0 | 0 | Consistent, Unassigned (shown as "Shared" in the UI, V1) |

- **Hard conflicts** (Program field X, link only to Y): **0**.
- **Mappings that would become invalid if the source changes:** none, because there are 0 mappings. The CLO on `TEST-OBE-C1` would become Unassigned by links unless a link (1, 1) is added. That backfill keeps its meaning, so it is SC2-compatible.
- **Backfill candidates:** (program 1, course 1) and (program 1, course 2). They can be created through the existing Admin endpoint, which allows a first link equal to the Program field, even with CLOs. No SQL needed.
- **Program delete risk today:** deleting `TEST-OBE-P1` is blocked by users P-1. If it weren't, the CASCADE would delete C1, C2 and the CLO, because they have no links.

Nothing was repaired or migrated.

---

## 5. Contradictions and Unresolved Issues

### 5.1 Contradictions between approved decisions (not resolved here)

| # | Contradiction | Evidence | Needed |
|---|---|---|---|
| K1 | A7 and O11 define a shared course as `ProgramId = null`. PC-R2 defines Shared as more than 1 link, and PC-R3 defines no links as **Unassigned**. A null-program course with 1 link is "shared" by O11's wording but ProgramSpecific by PC-R1 | Approved doc lines 59, 82 vs §2.15 | **D2:** confirm O11 is read with link classification (the §2.15 note already states the principle is unchanged) |
| K2 | SC-T1 is listed **Open** in §13 (line 966), while §2.15 and IP5 record the ProgramCourses schema as implemented and the migration applied (Phase 13.4) | Approved doc §13 vs §2.15/§13.4 | Documentation update (no decision); record in the next documentation phase. The SC2 mechanism part of SC-T1 is genuinely still open |

### 5.2 Implementations that currently violate an approved decision

| # | Violation | Decision | Severity |
|---|---|---|---|
| X1 | The course page labels every null-program course "Shared / Common Course", and the "shared" filter returns them (V1). Course 1004 is Unassigned | PC-R3 | Medium |
| X2 | The course form offers "Shared / Common Course (No Program)" (V2). Choosing it doesn't make a course Shared | PC-R2, SC1 | Medium |
| X3 | `CreateCourse` with a program creates no link (C-3), so the classification disagrees | PC-R1 | High |
| X4 | Program delete cascades to legacy-owned unlinked courses and their CLOs (M2) | A9 direction (IP14 pending, so not yet a formal violation) | High |
| X5 | NEW-03 treats `null == null` as the same program (G-3) | O11, PC-R13 | Medium (latent) |
| X6 | ProgramCoordinator role can't be assigned and has no program assignment | O18, A12 (still pending, so not yet a formal violation) | Informational for IP16 |

### 5.3 Decisions genuinely required before implementation

| ID | Question | Recommended answer |
|---|---|---|
| **D1** | During the transition, what is `Course.ProgramId`? **Option A:** a synchronised copy of the links (1 link → that program; 0 or more than 1 → null). **Option B:** frozen legacy value, ignored by new code | **Option A.** Keeps NEW-02, NEW-03, P-2 and the CASCADE behaviour meaningful, makes import simple (§8), and leaves removal for later |
| **D2** | Is O11 ("cross-program mapping for shared courses only") evaluated with link classification, so that a CLO may map only to PLOs of programs linked to its course (SC1)? | Yes |
| **D3** | May the **last** link of a course with CLOs be removed (making it Unassigned)? | Not without the SC2 review (SC-T1). Refuse, the same as C3 |
| **D4** | Approve the backfill of links for existing courses with a program and no link (today: (1, 1), (1, 2)), done through the Admin endpoint after a backup | Approve |
| **D5** | IP14: change `courses.program_id` from CASCADE to NO ACTION (migration) | Approve, before `ProgramId` removal and before real curriculum data |
| **D6** | Imported courses (Stage 2): under Option A, a course with exactly 1 selected program gets that `ProgramId` plus the link; with more than 1, `ProgramId = null` plus links | Approve together with D1 |

Not new decisions, but dependencies that block removing `Course.ProgramId`:
- M2 (CASCADE, D5)
- P-2 and P-3
- NEW-02 and NEW-03
- C-1 to C-7, PC-3, PC-4
- V1 and V2
- the snapshot and migrations

A schema migration is needed only for **D5** (16.7) and the **final removal** (16.8). The **data** backfill (D4) needs no schema change.

---

## 6. Risk Assessment

| Risk | Likelihood | Impact | Mitigation |
|---|---|---|---|
| Changing P-2 before the CASCADE is removed lets a program delete leave orphaned cross-program mappings, or fail at the database | Medium | High | Change P-2 only in 16.7, together with the FK |
| Removing `ProgramId` early breaks the guards, UI and FK | Medium | High | 16.8 last, with a grep checklist of zero PID references |
| Classification drift (C-3) during data entry | High | Medium | 16.3 sync before any real data entry or import |
| A course with CLOs reclassified without SC2 review | Low | High | Keep C3 and PC-4; add D3 |
| Program delete cascades real curriculum | Low today (1 test program, users block it) | High after import | D5 before Stage 2, or at least before real use |
| NEW-03 null-equals-null bypass | Low (no mappings) | Medium | 16.4 |
| Regressions without automated tests | High | Medium | Add a test project (§9) before 16.3 |
| Changing authentication accidentally | Low | High | No sub-phase touches `UserController`, `Security/*` or cookie validation |

---

## 7. Recommended Implementation Sequence (each sub-phase needs separate approval)

| Sub-phase | Content | Files | Migration | Data change | Behaviour after | Rollback |
|---|---|---|---|---|---|---|
| **16.0** | Decisions D1–D6 recorded in the approved design document (and K2 fixed) | `PHASE_12_3_DATABASE_DESIGN_APPROVED.md` | No | No | None | Documentation only |
| **16.1** | Read-only helper `CourseProgramScope`: linked program IDs, classification, "is course linked to program". `GetCourseLinks` uses it | New `Services/CourseProgramScope.cs`; `ProgramCourseController.cs`; `Program.cs` (one DI line, outside the authentication code) | No | No | Identical responses | Revert the files |
| **16.2** | Backfill links (D4) for program-set/no-link courses through `POST /ProgramCourse/LinkProgram` as Admin, after a full backup | None | No | +2 link rows today | Program field and links agree for all courses | Unlink through the endpoint, or restore the backup |
| **16.3** | Sync (D1 Option A, D6), in one `SaveChanges`:<br>• `CreateCourse` with a program adds the link<br>• `EditCourse` program change moves the link (still guarded by NEW-02, C3 and the C2 checks)<br>• `LinkProgram` / `UnlinkProgram` recompute `ProgramId`, with SC2 checks first<br>C1 and C2 become the sync rule | `CourseController.cs`, `ProgramCourseController.cs`, helper, `InputValidation.cs` (messages) | No | No (new writes only) | Invariant: `ProgramId` = the only linked program, or null | Revert code; data stays consistent |
| **16.4** | Guards on links:<br>• NEW-03: target course must be linked to every program the CLO is mapped to<br>• D3 last-link rule<br>• PC-4 via the helper<br>NEW-02 kept | `CourseGoalController.cs`, `ProgramCourseController.cs`, `CourseController.cs` | No | No | Same refusals plus the null-equals-null fix | Revert code |
| **16.5** | UI:<br>• classification and linked programs on the course list<br>• filter by link<br>• "Unassigned" vs "Shared" labels<br>• the Program field renamed "Initial program (optional)"<br>• Admin link management panel using the existing endpoints | `Views/Course/GetAllCourse.cshtml`, `CourseController.GetAllCourse` | No | No | X1 and X2 fixed | Revert view |
| **16.6** | *(Optional, future feature)* CLO→PLO mapping endpoints, enforcing D2 and SC1 via the helper. Admin all programs; Coordinator later (needs X6) | New controller | No | No | Mapping scope enforced | Revert |
| **16.7** | IP14 (D5): `courses.program_id` CASCADE → NO ACTION; rewrite P-2 and P-3 accordingly; reviewed migration plus backup | `AppDbContext.cs`, new migration, `ProgramController.cs` | **Yes** | No | Program delete never deletes courses | Migration `Down` or restore the backup |
| **16.8** | Remove `Course.ProgramId`: drop the column, navigation, FK and NEW-02; the form loses the field | Models, `AppDbContext`, controllers, view, new migration | **Yes** | Column dropped (backup first) | Links are the only source | Restore the backup; `Down` re-adds an empty column (data needs the backup) |

**Security:**
- No sub-phase changes authentication, registration, `SetRole`, cookies or policies.
- New or changed endpoints keep `AdminOnly`.
- Coordinator scope (O18) needs a separate schema decision (X6) and is **not** part of IP16.

**Order rationale:**
- The helper and tests come first.
- Data is made consistent (16.2) before the invariant is enforced (16.3).
- Guards move to links before the UI exposes link management.
- Destructive schema work (16.7, 16.8) comes last.

---

## 8. Import Readiness

- **Stage 1 (validation only, no writes):** IP16 is **not** required. Stage 1 reads the CSVs and the database read-only and reports:
  - accepted and excluded records
  - X-REVIEW for the 5 `مراجعة` courses
  - X-PROG until Admin selects programs
  - EN2 names and the PG1 `SE` program
  - `Mark` NULL (MK8)
- **Stage 2 (writes):** the full IP16 refactor is **not** required, but **D1 and D6 must be decided first**, and Stage 2 must write `Course.ProgramId` and `ProgramCourses` consistently in its single transaction (IM6).
  - With only `SE` approved, every imported course has exactly 1 program, so under Option A each gets `ProgramId = SE` **and** the link (SE, course). That state is already handled correctly by all current guards.
  - **Strongly recommended before Stage 2:** 16.3 (so later manual edits can't create drift) and 16.7 (D5, so deleting `SE` can't cascade-delete 73 courses). Today the link check P-3 already blocks that delete, but only as long as the links exist.
- **Risks of importing without unification:**
  - importing with `ProgramId = null` plus a link reproduces the course 1002 state, which shows as "Shared" in the UI and is weak under NEW-03
  - importing with `ProgramId` but no link repeats the course 1/2 state
  - later course edits can drift (C-3)
- **Preserved, unchanged:**
  - 73 confirmed courses as candidates
  - 5 review courses excluded
  - 78 EN2 English names
  - program `SE` (PG1)
  - explicit Admin program selection (IM4)
  - two-stage process (IM1)
  - source CSV and ZIP unchanged (names CSV MD5 `0D83E5C4…`, ZIP MD5 `007E4EC4…`, as of Phase 13.5)

---

## 9. Test Strategy

- **No automated tests exist.** Recommend adding an xUnit test project (separate approval), using EF Core with SQLite in-memory for controller rules, before 16.3.
- **Per sub-phase regression set:**
  - **Classification:** 0, 1 and 2+ links give Unassigned, ProgramSpecific and Shared.
  - **Sync invariant (16.3):** create with and without a program; edit program; link a 2nd program; unlink down to 1 and to 0. `ProgramId` matches the links in every case.
  - **SC2:** a course with CLOs can't become Shared or Unassigned (C3, PC-4, D3).
  - **NEW-02 and NEW-03:** mapped CLO and course moves are refused, including the null-equals-null case (16.4).
  - **Delete:** a linked course or program is refused. After 16.7, a program delete never removes courses.
  - **Authorization:** Instructor gets 403 on all link and course write endpoints; Admin succeeds; anonymous gets 401 or a redirect.
  - **UI (16.5):** labels and filter match the classification.
- **Database checks**, as in Phases 13.4 and 13.5:
  - backup before 16.2, 16.7 and 16.8
  - per-table row counts and checksums before and after
  - catalog check of foreign keys after 16.7
- **Smoke tests** on the dedicated Phase 13.5 records and accounts only.

---

## 10. Git Status and Integrity

| Item | Value |
|---|---|
| Branch / HEAD | `feature/openai-chat-integration` / `cd1f119eab3ad380c4762f8194f95656ceddbabe` |
| Entries before this report | 26 (9 modified tracked, 17 untracked) |
| Tracked diff MD5 | `3cc162b3…` before this report. Unchanged, because no tracked file was touched |

**Modified tracked files:**
- `OBE/Controllers/CourseController.cs`
- `OBE/Controllers/ProgramController.cs`
- `OBE/Migrations/AppDbContextModelSnapshot.cs`
- `OBE/Models/AppDbContext.cs`
- `OBE/Models/Course.cs`
- `OBE/Models/Program.cs`
- `OBE/Validation/InputValidation.cs`
- `OBE/Views/Course/GetAllCourse.cshtml`
- `PHASE_12_3_DATABASE_DESIGN_APPROVED.md`

**Untracked files:**
- the 3 zip files
- `ProgramCourseController.cs`, `ProgramCourse.cs`
- the 2 `AddProgramCourses` migration files
- `GetAllCourse - Copy.cshtml`
- the mistyped `AppRoles.cs` file
- `PHASE_12_3_DESIGN_PROGRESS_BACKUP.md`, `PHASE_12_3_IMPORT_SPECIFICATION.md`
- the Phase 13.1, 13.2, 13.3, 13.4, 13.5.1 and 13.5 reports

**Plus this report:** `PHASE_13_6_IP16_READ_ONLY_AUDIT_REPORT.md` (new, untracked).

No staging, commit, push, pull, reset, clean, checkout or stash.

---

## 11. Statement

**No code, documentation, database record, schema, migration or source data was changed in this phase.**
- Database access was limited to read-only `SELECT` queries on the development database.
- The Phase 13.5 test accounts and test records are unchanged.
- The only file created is this report.

**Status:** stopped for review. IP16 not implemented.
