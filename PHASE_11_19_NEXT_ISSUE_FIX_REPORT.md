# Phase 11.19 — NEW-15: "Add New CLO" Silently Defaults to the First Course

Date: 2026-11-30 · Base: HEAD `e47d77b` (`feature/database-setup`) + uncommitted Phase 11.18 work
Paths are relative to `Outcome-Based-Education-OBE-system-main/OBE/` unless they are repo-root reports.

## 1. Issue

| Field | Value |
|---|---|
| **ID** | **NEW-15**. It is not in `PROJECT_AUDIT.md`. It was recorded as limitation 1 in `PHASE_11_18_NEXT_ISSUE_FIX_REPORT.md` §7 ("The modal's own course select still has no placeholder"). |
| **Title** | The course dropdown in the Add/Edit CLO modal has no placeholder, so a new CLO is pre-assigned to the first course |
| **Severity** | **Low–Medium** (data correctness / UI). It is not a security issue. A user who does not notice the pre-filled value can save a CLO under the wrong course. The server accepts it, because the course ID is valid. |
| **Location** | `Views/CourseGoal/GetCourseGoals.cshtml`: the modal's `<select id="courseId" required>`, `openModal('add')`, `saveCLO()` |

## 2. Root cause

The modal `<select id="courseId">` rendered only one `<option>` per course. A `<select>` with no empty option always has a value, so after `openModal('add')` calls `form.reset()`, the browser selects the **first course**.
- Since NEW-14, choosing "All Courses" in the filter no longer overrides this value (`if (filterVal)` is false).
- The pre-filled course looks like a deliberate choice, and the "required" check can never fail.
- `saveCLO()` has a guard, `if (!courseId || …) alert('Please fill in all required fields')`, but it could never trigger for the course.
- `CourseGoalController.ValidateCourseGoal` only checks that the course exists, so the CLO is saved under the unintended course.

**Confirmed present before the change** (lines 529–537 at the start of this phase): the modal select contained only the `@foreach` course options. Every other required foreign-key dropdown in the app has an empty placeholder:
- Courses → `-- Select Program --` (`GetAllCourse.cshtml:111`)
- PLOs → `-- Choose a Program --` (`GetProgramGoals.cshtml:509`)
- College Goals → `-- Select Program Goal --` (`GetAllCollage.cshtml:111`)

## 3. Why selected

- **Already fixed, so excluded:** all code-fixable `PROJECT_AUDIT.md` issues (Phases 1–11.4) and NEW-01 to NEW-14 (Phases 11.5–11.18).
- **Blocked, so excluded:**
  - Register email enumeration: needs a design decision.
  - OBE-03: needs a Git history rewrite.
  - OBE-08: needs legacy database inspection.
  - OBE-24: needs a migration for the `getdate()` defaults.
- **Remaining candidates** (Phase 11.18 §3/§7; the Phase 11.18 source re-inspection found no open security or data defect in the controllers):
  - **NEW-15**: the only one that can lead to **wrong data being saved**, so it was selected
  - the empty-table row on the CLO page uses `colspan="5"` for 6 columns (cosmetic)
  - the "Unknown Program" fallback label on the CLO page (cosmetic wording)
  - the layout always highlights "PLOs", the placeholder card, and the "Admin Control Panel" subtitle (cosmetic; Phase 7 calls these UI decisions)
- **Not intentional:** the page's own `!courseId` guard and the three sibling modals show that an explicit choice is expected.
- **Not a duplicate:** NEW-14 changed only the *filter* select (`courseFilter`), not the modal select (`courseId`).

## 4. Working directory / worktree and branch

- **Worktree:** `C:\Users\User\Downloads\Outcome-Based-Education-OBE-system-main\.claude\worktrees\phase-11-18`
- **Branch:** `phase-11-18`, created at HEAD `e47d77b` of `feature/database-setup`
- **Why this tree:** it is the only tree that holds the uncommitted Phase 11.18 (NEW-14) change. That change was not applied to the main checkout, so continuing here keeps the work cumulative. The NEW-14 hunk and `PHASE_11_18_NEXT_ISSUE_FIX_REPORT.md` were preserved unchanged.
- **Other trees were not modified:** the main checkout (`feature/database-setup`) and `.claude/worktrees/phase-11-17` were not modified, merged, copied, reset or discarded. Session isolation blocked even a read-only `git status` of the main checkout, so this report does not claim its current state.

## 5. Files

**Inspected**
- `PROJECT_AUDIT.md` (from Phase 11.18), `PHASE_11_18_NEXT_ISSUE_FIX_REPORT.md`
- `Views/CourseGoal/GetCourseGoals.cshtml`: the modal markup, `openModal()` and `saveCLO()`
- The modal `<select>` elements in `Views/Course/GetAllCourse.cshtml`, `Views/ProgramGoal/GetProgramGoals.cshtml`, `Views/CollegeGoal/GetAllCollage.cshtml` and `Views/Program/GetProgram.cshtml`
- `Controllers/CourseGoalController.cs`, `ValidateCourseGoal` (read in Phase 11.18, unchanged since)

**Changed**
- `Outcome-Based-Education-OBE-system-main/OBE/Views/CourseGoal/GetCourseGoals.cshtml` (modal select only)

**Created**
- This report.

## 6. Exact fix

An empty placeholder option is now the first option of the modal course select. There are no script, controller or style changes.

```cshtml
<select id="courseId" required>
    @* NEW-15: empty first option, so "Add New CLO" without a course filter no longer defaults to the
       first course; saveCLO() already refuses an empty courseId ("Please fill in all required fields"). *@
    <option value="">-- Select Course --</option>
    @if (ViewBag.Course != null)
    ...
```

This works with the existing script unchanged:
- `form.reset()` selects the placeholder.
- `openModal('add')` still pre-selects the filtered course when one is chosen.
- `openModal('edit')` still sets `clo.courseId`.
- `saveCLO()`'s existing `!courseId` check rejects an unselected course before any request is sent.

## 7. Before / after behavior

| Scenario | Before | After |
|---|---|---|
| "Add New CLO" with the filter on "All Courses" | Course pre-set to the **first course** | Shows "-- Select Course --"; the user must choose |
| Save without choosing a course | Saved under the first course (200) | "Please fill in all required fields"; no request sent |
| "Add New CLO" with a course filtered | Pre-set to that course | Unchanged |
| Edit CLO | Pre-set to the CLO's course | Unchanged |
| Server validation (`ValidateCourseGoal`) | Rejects a missing or unknown course | Unchanged |
| The filter dropdown (NEW-14) | "All Courses" option | Unchanged |

## 8. Limitations

- **Not compiled, rendered or run.** The change is one static `<option>` and a Razor comment, checked by reading the code only.
- **Edit of a CLO whose course no longer exists:** not possible in practice, because `course_goals.course_id` is a foreign key. If it did happen, the select would now show the placeholder instead of the first course, and saving would be blocked until a course is chosen, which is the safer result.
- **Still open (one issue per phase):**
  - the `colspan="5"` empty row and the "Unknown Program" label on the CLO page
  - the layout nav highlight, the placeholder card, and the "Admin Control Panel" subtitle
  - Register email enumeration (design decision)
  - OBE-03, OBE-08 and OBE-24 (blocked)

## 9. Checks not performed

None of the following were done in this phase:
- database connection, SQL or migrations
- tests
- `dotnet build`
- application launch or runtime/browser checks

No connection strings, secrets, credentials or User Secrets were inspected. Nothing was staged, committed or pushed, and no Git history was rewritten. Only NEW-15 was addressed.

## 10. Git status and diff summary

`git status --short` in the `phase-11-18` worktree:

```
 M Outcome-Based-Education-OBE-system-main/OBE/Views/CourseGoal/GetCourseGoals.cshtml
?? PHASE_11_18_NEXT_ISSUE_FIX_REPORT.md
?? PHASE_11_19_NEXT_ISSUE_FIX_REPORT.md
```

- **`git diff` against HEAD `e47d77b`:** 1 file changed, 6 insertions, 0 deletions, in two hunks:
  - Hunk at line 485, **NEW-14** (Phase 11.18): kept exactly as before.
  - Hunk at line 527, **NEW-15** (this phase): 3 insertions. They are the `<option value="">-- Select Course --</option>` line and a 2-line Razor comment, which is not sent to the browser.
- **Line endings:** the file is CRLF throughout, and the new lines are CRLF too.
- **Commits:** nothing is staged or committed. HEAD is still `e47d77b`.

Phase 11.19 is complete. Phase 11.20 has not been started.
