# PHASE 11.6 — Next Genuine Issue (NEW-02)

Date: 2026-11-29 · Branch: `feature/database-setup` (HEAD `3a45ba4`)

The working tree at the start of this phase held only the uncommitted Phase 11.3–11.5 work: `Program.cs` and three reports.

Paths are relative to `Outcome-Based-Education-OBE-system-main/OBE/` unless they start at the repo root.

## 1. Issue

| Field | Value |
|---|---|
| **ID** | **NEW-02** (found during source inspection; not in `PROJECT_AUDIT.md`) |
| **Title** | Editing a course's program turns its PLO↔CLO mappings into cross-program mappings |
| **Severity** | **Medium**: data integrity / business logic |
| **Location** | `Controllers/CourseController.cs`, `EditCourse`: the unconditional `course.ProgramId = programId;` |

## 2. Evidence and why it is unresolved

- **The project's own rule:** Phase 10.6 (OBE-16, `PHASE_10_6_..._REPORT.md` §39) established that a PLO↔CLO mapping across programs is invalid in the OBE model, because a CLO contributes only to its own program's PLOs. The application also cannot create or repair such a mapping, since no code writes `program_goal_course_goal` (§44). Phase 10.6 therefore made `EditProgramGoal` refuse to move a PLO to another program.
- **The same invalid state, still reachable from the course side:**
  - `EditCourse` validated `programId` (it must exist), then wrote `course.ProgramId = programId` with no further check.
  - Every CLO of that course stays mapped to the **old** program's PLOs, so after the edit each of those mappings crosses programs.
  - The course edit modal sends `programId` (`Views/Course/GetAllCourse.cshtml`, `/Course/EditCourse`), so any Admin can trigger this with a normal edit.
- **A downstream effect already exists in the code:** `ProgramController.DeleteProgram` refuses to delete a program that has cross-program mappings (`ProgramHasCrossProgramMappingsMessage`, Phase 10.2). After such a course move, the **old program can no longer be deleted**, and there is no in-app way to fix it.
- **Not fixed by earlier phases:**
  - Phase 10.6 changed only `ProgramGoalController`.
  - Phase 10.2 handles cross-program mappings only at delete time.
  - Before this fix, `EditCourse` contained no reference to `ProgramGoalCourseGoals`.

## 3. Root cause

The rule "a mapping must stay within one program" was enforced only when a PLO changes its program (OBE-16). A course carries its CLOs into the new program, which is the other way to break the same rule, and it was not guarded.

## 4. Selection rationale

- It was preferred over the remaining candidate, Register's missing 255-character length checks (noted in Phase 11.5 §2), because it is a **data-integrity** defect. Without the fix, the app can create records it cannot repair, and those records then block deletes.
- The Register issue only produces a misleading generic message; `TrySaveChanges` already prevents a 500.
- Excluded issues: OBE-03, OBE-08 and OBE-24 still need a history rewrite, database inspection or a migration.
- A related path was **not** changed, keeping to one issue per phase: `CourseGoalController.UpdateCourseGoal` can move a mapped CLO to a course in another program (§9).

## 5. Files inspected

- Repo root:
  - `PROJECT_AUDIT.md`
  - `PHASE_10_6_OBE16_PROGRAM_GOAL_REASSIGNMENT_FIX_REPORT.md`
  - `PHASE_10_2_SAFER_DELETE_REPORT.md`
  - `PHASE_1_SECURITY_REPORT.md`, `PHASE_1_1_SECURITY_REPORT.md`
  - `PHASE_11_5_NEXT_ISSUE_FIX_REPORT.md`
- Read in full:
  - `Controllers/CourseController.cs`, `CourseGoalController.cs`, `ProgramController.cs`, `ProgramGoalController.cs`, `CollegeGoalController.cs`, `UserController.cs`, `HomeController.cs`
  - `Validation/InputValidation.cs`
- Grep only:
  - `Models/Course.cs`, `CourseGoal.cs`, `ProgramGoalCourseGoal.cs`
  - `Views/Course/GetAllCourse.cshtml` (edit request and error handling)
  - `Views/Shared/_Layout.cshtml` (`showRequestError`)
  - `Views/User/Register.cshtml`, `Login.cshtml` (forms)
- Git, read-only: `git status`, `git diff`, `git show HEAD:<file>`.

## 6. Files changed

| File | Change |
|---|---|
| `Controllers/CourseController.cs` | +1 private message constant, +1 guard in `EditCourse`, 12 lines added including comments (§7) |
| `PHASE_11_6_NEXT_ISSUE_FIX_REPORT.md` (new, repo root) | This report |

The file's UTF-8 BOM and LF line endings were kept.

## 7. Exact implementation

```diff
+        // NEW-02: returned when an edit asks to move a course whose CLOs are mapped to PLOs to another program.
+        private const string CourseHasMappingsMessage =
+            "The program of this course cannot be changed because its course goals (CLOs) are mapped to program goals (PLOs). Remove those mappings first. / " +
+            "لا يمكن تغيير برنامج هذا المقرر لأن أهدافه (CLOs) مرتبطة بأهداف البرنامج (PLOs). يرجى إزالة هذه الارتباطات أولاً.";
+
         [HttpPost]
         [Authorize(Policy = AppPolicies.AdminOnly)]
         public IActionResult EditCourse(int id, string Code, string NameEn, string NameAr,decimal? Mark ,int programId)
 ...
             if (course == null)
             {
                 return NotFound("the Id is not exists");
             }
+            // NEW-02: moving a course to another program while its CLOs are mapped to PLOs ...
+            if (programId != course.ProgramId && _db.ProgramGoalCourseGoals.Any(m => m.CourseGoal!.CourseId == id))
+            {
+                return Conflict(CourseHasMappingsMessage);
+            }
             course.Code = Code;
```

**Design notes:**
- The guard follows the existing conventions:
  - a private bilingual message constant, as in OBE-16 `ProgramChangeNotAllowedMessage`
  - `409 Conflict`, as for the mapping blockers in `DeleteProgramGoal` and `DeleteProgram`
  - a check placed after the existing validation and the `NotFound` check, before any field is written
- It is **narrower than OBE-16**, on purpose. The course modal is built for changing a course's program, so a move stays allowed when none of the course's CLOs has a mapping. Only a move that would create cross-program mappings is refused.
- The query is a single `EXISTS` over `program_goal_course_goal` joined to `course_goals`. It runs only when the program actually changes.
- On refusal nothing is written: the code, names and mark are not saved either. The user gets the message and can resubmit without the program change. A refused PLO edit (OBE-16) behaves the same way.
- The view already handles a 409: `showRequestError` shows the response text.

## 8. Before / after behavior

| Situation | Before | After |
|---|---|---|
| Edit course, same program | Saved | Saved (unchanged; no extra query) |
| Move course to another program, no CLO mappings | Saved | Saved (unchanged) |
| Move course to another program, a CLO is mapped to a PLO | Saved (`200`); mappings become cross-program; the old program can no longer be deleted | **`409`** with the bilingual message; nothing saved |
| Invalid input / unknown program / unknown id | 400 / 400 / 404 | Unchanged (checked before the new guard) |

## 9. Remaining limitations and risks

- **Not compiled, run or tested**, because build, tests and runtime checks are prohibited. It was verified only by reading the code and reviewing the diff.
  - The guard uses the same navigation-property query style (`m.CourseGoal!...`) that `ProgramController.DeleteProgram` already uses.
  - `Course.ProgramId` is `int?`, so `int != int?` is a valid lifted comparison.
- **Legacy rows:** a course with `program_id = NULL` that has mapped CLOs now also refuses any program assignment. This is consistent with the rule, but it means such a row can only be fixed outside the app.
- **No in-app way to remove mappings** (known since Phase 10.2 §240). The message is accurate, but an administrator must remove mappings outside these screens before moving the course.
- **Existing cross-program mappings** already in the database are not detected or repaired; that would need data inspection.
- **Related, not fixed (one issue per phase):**
  - **`UpdateCourseGoal`:** a CLO with mappings can be moved to a course in a different program, which creates the same cross-program state. It is the next candidate.
  - **Register:** no field-length checks.
  - **Still blocked:** OBE-03, OBE-08 and OBE-24.

## 10. Prohibited operations: confirmation

None of these were performed:

- database connection or SQL
- migrations
- tests
- `dotnet build`
- application launch or runtime check
- inspection of connection strings, secrets, credentials, User Secrets or credential-related environment variables
- staging, committing or pushing
- history rewrite or force-push

Only read-only Git commands were used.

## 11. Finalization

- `git diff -- Controllers/CourseController.cs`: two hunks, the constant and the guard, as shown in §7.
- `Program.cs` still holds the uncommitted Phase 11.3 and 11.5 changes. It was not touched in this phase.
- `git status`:
  - `M Outcome-Based-Education-OBE-system-main/OBE/Controllers/CourseController.cs` (this phase)
  - `M Outcome-Based-Education-OBE-system-main/OBE/Program.cs` (Phases 11.3 / 11.5)
  - `?? PHASE_11_3_NEXT_CODE_ONLY_ISSUE_FIX_REPORT.md`
  - `?? PHASE_11_4_NEXT_ISSUE_FIX_REPORT.md`
  - `?? PHASE_11_5_NEXT_ISSUE_FIX_REPORT.md`
  - `?? PHASE_11_6_NEXT_ISSUE_FIX_REPORT.md` (new, this phase)
- Only one issue (NEW-02) was addressed in this phase.
