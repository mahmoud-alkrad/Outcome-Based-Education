# Phase 16.4 — Program Link and CLO Mapping Guards Report

Date: 2026-12-10 · Branch `feature/openai-chat-integration` · HEAD `cd1f119`

**Result:**
- **NEW-03:** it now checks the `ProgramCourses` links (`CourseProgramScope.IsLinkedToAllPrograms`) instead of comparing `Course.ProgramId`. A mapped CLO can move only to a course that is linked to every program of its mapped PLOs.
- **SC2 review:**
  - SC2 does **not** block shared courses with CLOs; it blocks *converting* a course with CLOs. So it is not removed.
  - One open question is recorded: **SC2-Q1**, adding a program to an already-shared course that has CLOs.
- **Design document:** records the Phase 16.3 rules and this phase's rule (IP16-S1–IP16-S4).
- **Checks:**
  - Build: 0 errors, 0 warnings.
  - No pending EF model changes.
  - All runtime tests ran on a **separate database copy**; `OBE` itself did not change.

## 1. Decisions reviewed

| Source | Used for |
|---|---|
| A7, O11, SC1–SC4 (Phase 12.3) | Shared courses serve several programs. Cross-program mapping only for shared courses. No automatic conversion of a course with CLOs |
| PC-R1–PC-R13 (Phase 13.2) | Classification by link count. PC-R13: keep mapping integrity when links change |
| IP16-D1–D3, IP16-K1 (Phase 16.0) | D2: a CLO maps only to PLOs of programs explicitly linked to its course. D3: the last link of a course with CLOs is kept |
| Phase 16.3 | Sync of `ProgramId`, C1 replaced by its intent, D3 in Edit |

## 2. NEW-03 fix (`CourseGoalController.UpdateCourseGoal`)

| | Before | After |
|---|---|---|
| Rule | Refused moving a mapped CLO when `ProgramId` of source ≠ target | Refused when the target course is **not linked to every program** of the CLO's mapped PLOs |
| Two shared courses (`NULL` = `NULL`) with different programs | **Allowed** (the gap reported in 16.3) | Refused |
| Shared {1,2} → course linked {2}, CLO mapped only to program 2 | Refused (`NULL` ≠ 2) | Allowed: valid under IP16-D2 |
| Mapped PLO whose program is `NULL` | Depended on the courses' `ProgramId` | Refused, because it cannot be checked against links |
| CLO without mappings | Moves freely | Moves freely (unchanged) |
| Concurrency | No transaction | Serializable transaction, the same as Link and Unlink, so a concurrent unlink cannot undermine the check |

The message was updated (bilingual). Authorization (`AdminOrInstructor`) is unchanged.

## 3. SC2 / PC-4 analysis

- **What it blocks today:** for a course that has CLOs, any new link except the first link that records its current program (in Link and in Edit).
- **Shared courses with CLOs:** these **are possible**. A course is linked to its programs first, and CLOs are added afterwards. Test course D in §5 did exactly that.
  - This matches A7: "يمكن ربط نفس الـ CLO بـ PLOs في برامج مختلفة".
  - It also matches IP16-D2: only PLOs of the linked programs.
- **What SC2 actually blocks:** *converting* an existing course with CLOs (ProgramSpecific → Shared, or to another program) without review. That is SC2's own wording, and the review mechanism (SC-T1) is still open. **Removing the guard would contradict SC2**, so it was kept.
- **Mapping integrity:** a CLO→PLO mapping to a program that isn't linked to the course cannot arise through the application:
  - there is no endpoint that creates mappings
  - unlink is guarded by PC-R13
  - program change by NEW-02
  - CLO move by the new NEW-03
  - PLO program change by OBE-16
- **Open question SC2-Q1 [PENDING, not guessed]:** should an *already-shared* course with CLOs be allowed to gain another program?
  - Today this is refused (test S2).
  - SC2's text covers conversion *to* shared, not the expansion of an existing shared course.
  - It breaks no existing mapping, but it widens the CLOs' scope.
  - **Proposal:** decide it explicitly (allow it under D2, or keep refusing until the SC2 mechanism exists). **Behaviour was not changed.**

## 4. Files changed

| File | Change |
|---|---|
| `OBE/Controllers/CourseGoalController.cs` | +26 / −9: injects `CourseProgramScope`; NEW-03 checks links in a serializable transaction; new message |
| `OBE/Services/CourseProgramScope.cs` | +1 / −1: comment only (`IsLinkedToAllPrograms` is now used by NEW-03) |
| `PHASE_12_3_DATABASE_DESIGN_APPROVED.md` | **+35 / −0.** New §2.17 (IP16-S1–S4, SC2 review, SC2-Q1), a row in §2.11, notes in §2.15 and §9, status in §13.4, items in §14, history in §15, footer. No existing decision text was changed |
| `PHASE_16_4_LINK_AND_MAPPING_GUARDS_REPORT.md` | New (this report) |

Unchanged in this phase: `CourseController`, `ProgramCourseController`, `ProgramGoalController`, Authentication, Security, `Program.cs`, the models and the migrations.

## 5. Runtime tests — separate database copy

**Setup (approved option "نسخة قاعدة منفصلة"):**
- **Backup of `OBE`:** a new COPY_ONLY + CHECKSUM backup, `…\Backup\OBE_pre_Phase16_4_TestCopy_20261210_004855.bak`; `RESTORE VERIFYONLY` reported it valid.
- **Copy:** restored as the new database **`OBE_Phase16_4_Test`**, with its own files `OBE_Phase16_4_Test.mdf/_log.ldf`.
- **App:** run with the environment variable `ConnectionStrings__MvcTest` pointing at the copy. No configuration file was changed. `sys.dm_exec_sessions` showed the app's only session on `OBE_Phase16_4_Test`.
- **Test data (copy only):**
  - **Through the app:** program `TEST-P164`, PLOs `PLO-T164-P1`/`P2`, CLOs `CLO-T164-A`/`D`/`D2`, courses `TEST-C164-U` (no program) and `TEST-C164-W` (program 2).
  - **By SQL:** the 3 mappings A→PLO2, D→PLO1 and D→PLO2. SQL was used because no endpoint exists.
  - **Starting state:** A (1002) {2}; D (1004) Shared {1,2}, linked before its CLOs were added; C1 (1) {1} with a CLO; U unassigned; W {2}.

| # | Case | Expected | Result |
|---|---|---|---|
| N1 | Mapped CLO-A (P2): A{2} → W{2}, and back | 200 | ✅ 200, 200 |
| N2 | CLO-A (P2) → C2{1} | 409 | ✅ 409 |
| N3 | B linked → Shared {1,2}; CLO-D (P1,P2): D{1,2} → B{1,2}, and back | 200 | ✅ 200, 200 |
| N4 | CLO-D (P1,P2) → A{2} | 409 | ✅ 409 |
| N5 | C2 → Shared {1,3}; CLO-D (P1,P2) → C2{1,3}. **The old rule allowed this (NULL = NULL)** | 409 | ✅ 409 |
| N6 | CLO-A (P2): A{2} → D{1,2}, and back. The old rule refused this | 200 | ✅ 200, 200 |
| N7 | CLO-A (mapped) → U (no links) | 409 | ✅ 409 |
| N7b | Unmapped CLO-D2 → U, and back | 200 | ✅ 200, 200 |
| N8 | `GetCourseLinks` U | Unassigned | ✅ |
| S1 | Link A (has CLOs, {2}) → 1 | 409 SC2 | ✅ |
| S2 | Link shared D (has CLOs) → 3 | 409 SC2 (SC2-Q1) | ✅ |
| S3 | Edit A program → 1 (mapped CLO) | 409 NEW-02 | ✅ |
| S4 | Edit C1 program → 2 (CLO, no mappings) | 409 SC2 | ✅ |
| S5 | Edit C1, Program field cleared | 409 C3 | ✅ |
| D1 | Unlink the last link of C1 (has CLOs) | 409 D3 | ✅ |
| R1/R2 | Unlink D from 1, and from 2 (mapped) | 409 PC-R13 | ✅ ✅ |
| R3 | Unlink A from 2 (mapped, last link) | 409 PC-R13 | ✅ |
| R4 | Unlink B from 1 (no CLOs): Shared → ProgramSpecific | 200, `ProgramId = 2` | ✅ |
| R5 | Edit shared D, Program field empty | 200, links kept | ✅ |
| I1–I3 | C1 intent: W's `program_id` set to 3 by SQL while its links are {2}; then unlink, link and edit | 409 ×3 | ✅ (then restored to 2) |
| CreateCourse | With program 2 (not tested in 16.3) | Link {2} created | ✅ |

**Invariants in the copy after all tests:**
- **IP16-D2:** **0** mappings to a PLO whose program is not linked to the CLO's course.
- **IP16-D1:** **0** courses whose `ProgramId` differs from the value derived from their links.

**App log:** only the expected "https port" warning.

**`OBE` unchanged:** `CHECKSUM_AGG` and row counts of all 11 tables are identical before and after.

## 6. Limitations and notes

1. **SC2-Q1 is pending** (§3). The SC2 review mechanism (SC-T1) is still open.
2. **Creating mappings:** there is no endpoint. When one is built, it must enforce IP16-D2 (`IsLinkedToProgram`) and the ProgramCoordinator scope (§9).
3. **Instructors can move CLOs:** `UpdateCourseGoal` allows `AdminOrInstructor`. This predates this phase and was not changed. The new NEW-03 guard applies to Instructors too.
4. **Message wording:** `LegacyProgramMismatchMessage` (from 13.3) says "before linking it". It is also returned by Unlink since 16.3, so its wording is imprecise there. It was not changed.
5. **The scratch database `OBE_Phase16_4_Test` was kept**, as agreed, until you decide whether to delete it. An older `OBE_Phase10_2_Test` also exists and was not touched.
6. **Not done:** Phase 16.5/16.7/16.8, the IP14 migration, removing `Course.ProgramId`, any import, any data deletion.

## 7. Restrictions kept

| Restriction | Status |
|---|---|
| Import / Migration | None |
| Data deleted | None |
| `OBE` database | Unchanged (checksums). Only a backup was read from it |
| Authentication / Security | Not modified |
| Git | No stage, commit, push, reset or clean. The only new status entry is ` M …/CourseGoalController.cs`, apart from this report |
| Source files | CSV MD5 `0d83e5c4…` and ZIP MD5 `007e4ec4…`, unchanged |

**Status:** stopped for review.
