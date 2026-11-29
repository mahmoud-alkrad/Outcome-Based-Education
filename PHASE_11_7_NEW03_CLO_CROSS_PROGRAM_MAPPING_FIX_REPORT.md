# PHASE 11.7 — NEW-03 Course Goal Cross-Program Mapping Prevention

Date: 2026-11-29 · Branch: `feature/database-setup` (HEAD `bfd514b`)

The working tree was clean at the start of this phase.

Paths are relative to `Outcome-Based-Education-OBE-system-main/OBE/` unless they start at the repo root.

## 1. Issue

| Field | Value |
|---|---|
| **ID** | **NEW-03** (found in Phase 11.6 §9; not in `PROJECT_AUDIT.md`) |
| **Title** | Moving a mapped CLO to a course in another program creates cross-program PLO↔CLO mappings |
| **Severity** | **Medium**: data integrity / business logic (same class as NEW-02 and OBE-16) |
| **Location** | `Controllers/CourseGoalController.cs`, `UpdateCourseGoal`: the unconditional `existingCourseGoal.CourseId = courseGoal.CourseId;` |

## 2. Evidence that it was unresolved

- **The project's rule:** Phase 10.6 (OBE-16) found that a PLO↔CLO mapping across programs is invalid, because a CLO contributes only to its own program's PLOs. The app also has no code that writes or repairs `program_goal_course_goal`. Phase 11.6 (NEW-02) applied the same rule to `CourseController.EditCourse`.
- **The remaining path, in source at HEAD `bfd514b`:**
  - `UpdateCourseGoal` validated the input. `ValidateCourseGoal` checks that the target course exists. It then found the CLO and wrote `CourseId` with no other check.
  - Before this fix, `CourseGoalController.cs` did not reference `ProgramGoalCourseGoals` anywhere. The only guards were in `CourseController`, `ProgramController` and `ProgramGoalController`.
- **Reachable from the normal UI:** the edit modal in `Views/CourseGoal/GetCourseGoals.cshtml` uses an editable `<select id="courseId">` (line 529). It is pre-filled with the CLO's course (line 659) and posted as `CourseId` to `/CourseGoal/UpdateCourseGoal` (lines 691–695).
  - The controller's policy is `AdminOrInstructor`, so an Instructor can also trigger this.
- **Downstream effect:** the CLO's mappings to the old program's PLOs become cross-program. `ProgramController.DeleteProgram` (Phase 10.2) then refuses to delete either program involved, and the app offers no way to fix this.

## 3. Root cause

The rule that a mapping must stay inside one program was enforced in two places:

- when a PLO changes program (OBE-16);
- when a course changes program (NEW-02).

A CLO moving to a course in another program is the third way to break the same rule, and nothing guarded it.

## 4. Files inspected

- Repo root:
  - `PROJECT_AUDIT.md` (grep)
  - `PHASE_11_6_NEXT_ISSUE_FIX_REPORT.md` (read in full)
  - `PHASE_10_6_OBE16_PROGRAM_GOAL_REASSIGNMENT_FIX_REPORT.md`, `PHASE_10_2_SAFER_DELETE_REPORT.md` and `PHASE_11_5_NEXT_ISSUE_FIX_REPORT.md` (grep for cross-program / `UpdateCourseGoal`)
- Read in full: `Controllers/CourseGoalController.cs`
- Read in part or by grep:
  - `Models/Inputs/CourseGoalInput.cs`, `Models/ProgramGoalCourseGoal.cs`, `Models/Course.cs`, `Models/CourseGoal.cs`
  - `Views/CourseGoal/GetCourseGoals.cshtml` (edit modal and request)
  - existing `ProgramGoalCourseGoals` guards in `CourseController.cs`, `ProgramController.cs` and `ProgramGoalController.cs`
- Git, read-only: `git status`, `git diff`, `git rev-parse`.

## 5. Files changed

| File | Change |
|---|---|
| `Controllers/CourseGoalController.cs` | +1 private bilingual message constant, +1 guard in `UpdateCourseGoal`; 16 lines added including comments |
| `PHASE_11_7_NEW03_CLO_CROSS_PROGRAM_MAPPING_FIX_REPORT.md` (new, repo root) | This report |

The file's UTF-8 BOM and LF line endings were kept. Git prints its usual "LF will be replaced by CRLF" warning, which comes from the local `autocrlf` setting.

## 6. Exact fix

```diff
+        // NEW-03: returned when an update asks to move a CLO that is mapped to PLOs to a course in another program.
+        private const string CourseGoalHasMappingsMessage =
+            "This course goal (CLO) cannot be moved to a course in another program because it is mapped to program goals (PLOs). Remove those mappings first. / " +
+            "لا يمكن نقل هدف المقرر (CLO) إلى مقرر في برنامج آخر لأنه مرتبط بأهداف البرنامج (PLOs). يرجى إزالة هذه الارتباطات أولاً.";
+
 ...
             if (existingCourseGoal == null)
             {
                 return NotFound("Course goal not found.");
             }
+            // NEW-03: moving a mapped CLO to a course in another program would turn its PLO mappings
+            // (program_goal_course_goal) into cross-program mappings. The target course was validated above.
+            if (courseGoal.CourseId != existingCourseGoal.CourseId)
+            {
+                var currentProgramId = _db.Courses.Where(c => c.Id == existingCourseGoal.CourseId).Select(c => c.ProgramId).FirstOrDefault();
+                var targetProgramId = _db.Courses.Where(c => c.Id == courseGoal.CourseId).Select(c => c.ProgramId).FirstOrDefault();
+                if (targetProgramId != currentProgramId && _db.ProgramGoalCourseGoals.Any(m => m.CourseGoalId == existingCourseGoal.Id))
+                {
+                    return Conflict(CourseGoalHasMappingsMessage);
+                }
+            }
             existingCourseGoal.Code = courseGoal.Code;
```

**Design notes:**
- **Target course exists:** `ValidateCourseGoal` already returns `400 "Invalid Course ID."` for a missing or unknown course, before the new guard runs. No duplicate check was added.
- **Conventions:** the change follows NEW-02 and OBE-16:
  - a private bilingual message constant;
  - `409 Conflict`;
  - a guard placed after validation and the `NotFound` check, before any field is written.
- **Narrow on purpose:**
  - A CLO with no mappings can still move to any valid course.
  - A mapped CLO can still move to another course in the **same** program, since its mappings stay inside that program.
  - Only a move that changes program **and** has mappings is refused.
- **Queries:** two projections of `Course.ProgramId` plus one `EXISTS` over `program_goal_course_goal`. They run only when the course actually changes.
- **Nothing is saved on refusal:** the method returns before `Code`, `DescriptionAr`, `DescriptionEn` or `CourseId` are assigned, and before `SaveChanges`.
- **UI:** the view already handles a 409. `showRequestError` shows the response text.

## 7. Before / after behavior

| Situation | Before | After |
|---|---|---|
| Edit CLO text, same course | Saved | Saved (unchanged; no extra query) |
| Move CLO to another course, same program (mapped or not) | Saved | Saved (unchanged) |
| Move CLO with no mappings to a course in another program | Saved | Saved (unchanged) |
| Move mapped CLO to a course in another program | Saved (`200`). Mappings become cross-program, and `DeleteProgram` is then blocked for both programs | **`409`** with the bilingual message; nothing saved |
| Invalid input / unknown course / unknown CLO id | 400 / 400 / 404 | Unchanged (checked before the new guard) |

## 8. Remaining limitations

- **Not compiled, run or tested**, because build, tests and runtime checks are prohibited. It was checked only by reading the code and reviewing the diff.
  - `CourseGoalInput.CourseId`, `CourseGoal.CourseId` and `Course.ProgramId` are all `int?`, so the `!=` comparisons are valid nullable comparisons.
  - The `Where/Select/FirstOrDefault` and `Any` query style matches existing code.
- **Legacy rows:**
  - If the current course has `program_id = NULL`, or the CLO has `course_id = NULL`, the current program resolves to `null`.
  - Moving such a mapped CLO to a course that has a program is then refused.
  - This matches the NEW-02 behavior for legacy rows, but such rows can only be fixed outside the app.
- **No in-app way to remove mappings** (known since Phase 10.2). The message is accurate, but an administrator must remove the mappings outside these screens first.
- **Existing cross-program mappings** already in the database are not detected or repaired; that would need data inspection.
- **Concurrency:** the check and the save are not in one transaction, the same as NEW-02 and OBE-16. There is a narrow race only if a mapping were created at the same moment, but no app code creates mappings.
- **Not addressed (one issue per phase):** the Register field-length checks, and OBE-03, OBE-08 and OBE-24.

## 9. Prohibited operations: confirmation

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

## 10. Finalization

- `git diff --stat`: `OBE/Controllers/CourseGoalController.cs | 16 ++++++++++++++++` (two hunks, as in §6).
- `git status` after this phase:
  - `M Outcome-Based-Education-OBE-system-main/OBE/Controllers/CourseGoalController.cs`
  - `?? PHASE_11_7_NEW03_CLO_CROSS_PROGRAM_MAPPING_FIX_REPORT.md`
- Only NEW-03 was addressed.
