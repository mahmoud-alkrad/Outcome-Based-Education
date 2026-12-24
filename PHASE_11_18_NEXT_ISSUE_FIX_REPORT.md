# Phase 11.18 — NEW-14: CLO Course Filter Has No "All Courses" Option

Date: 2026-11-30 · Base: HEAD `e47d77b` (`feature/database-setup`) · Worked in worktree branch `phase-11-18` (uncommitted)
Paths are relative to `Outcome-Based-Education-OBE-system-main/OBE/` unless they are repo-root reports.

## 1. Issue

| Field | Value |
|---|---|
| **ID** | **NEW-14**. It is not in `PROJECT_AUDIT.md`. It was first recorded in `PHASE_3_UI_UX_REPORT.md` §8 ("The CLO course filter has no "All" option") and listed again as open in `PHASE_7_FINAL_CLEANUP_REPORT.md` §8 item 7. No later phase fixed it. |
| **Title** | The course filter on the CLO page (`GetCourseGoals`) has no "All Courses" option |
| **Severity** | **Low** (functional UI defect). There is no security or data-integrity impact; the server still validates every CLO it receives. |
| **Location** | `Views/CourseGoal/GetCourseGoals.cshtml`: the `<select id="courseFilter">` (line 487), `filterByCourse()`, and `openModal('add')` |

## 2. Root cause

The filter `<select>` was rendered only with one `<option>` per course. The page script already expects an empty value to mean "no filter":
- `filterByCourse()`: `if (!selectedCourse) { filteredCLOs = [...clos]; }`
- `openModal('add')`: `if (filterVal) document.getElementById('courseId').value = filterVal;`

No option ever had an empty value, so those branches could never run. As a result:
1. **The page opens in an inconsistent state.** `renderTable()` runs on load with `filteredCLOs = [...clos]`, which shows every CLO, while the dropdown shows the first course as if it were selected.
2. **There is no way back to the full list.** Once the user picks a course, the only way to see all CLOs again is to reload the page.
3. **"Add New CLO" always pre-selects a course.** `filterVal` is always a course ID, so the modal is set to the filter's course (on first load, the first course) even when the user never filtered.

**Confirmed present before the change:** at HEAD `e47d77b`, lines 487–495 contained only the `@foreach` course options. The Courses page (`programFilter`, `"all"` → "All Programs") and the College Goals page (`programIdS`, `"all"` → "All Departments") both have an "all" option. The CLO page was the only filtered page without one.

## 3. Why selected

- **Already fixed, so excluded:** all code-fixable `PROJECT_AUDIT.md` issues (Phases 1–11.4) and NEW-01 to NEW-13 (Phases 11.5–11.17).
- **Blocked, so excluded:**
  - Register email enumeration: needs a design decision.
  - OBE-03: needs a Git history rewrite.
  - OBE-08: needs legacy database inspection.
  - OBE-24: needs a migration for the `getdate()` defaults.
- **Re-inspection of the current source** found no remaining security or data defect that can be fixed in source alone:
  - All five controllers validate input and lengths, enforce `AdminOnly` on writes (CLOs are intentionally Instructor-writable; see the `PHASE_1_SECURITY_REPORT.md` role matrix), handle `DbUpdateException`, and use DTOs where entities used to be bound.
  - The description columns are `nvarchar(max)`, so their missing length checks are not a gap.
  - The views use `textContent` builders (OBE-06), send antiforgery headers (OBE-11) and use `showRequestError`. Each modal indexes the same array its table was rendered from.
- **The remaining candidates are the four UI leftovers in Phase 3 §8 / Phase 7 §8.** All four are still present. NEW-14 is the only **functional** one, because it breaks filtering and the Add default. The other three are cosmetic:
  - the layout always highlights "PLOs" (`_Layout.cshtml:436`)
  - a placeholder card "This is the main content area…" (`_Layout.cshtml:475`)
  - the subtitle "Admin Control Panel" for every role (`GetProgram.cshtml:354`)

  Phase 7 grouped these as "UI or business decisions". NEW-14 needs no decision, because the intended behavior is already written in the page's own script and matches the two sibling pages.
- **Not a duplicate:** no earlier phase changed `courseFilter`.

## 4. Files

**Inspected**
- `PROJECT_AUDIT.md`, `PHASE_11_17_NEXT_ISSUE_FIX_REPORT.md`, the headers and open-item sections of Phases 11.1–11.16, `PHASE_3_UI_UX_REPORT.md` §8, and `PHASE_7_FINAL_CLEANUP_REPORT.md` §8
- `Controllers/ProgramController.cs`, `CourseController.cs`, `ProgramGoalController.cs`, `CourseGoalController.cs`, `CollegeGoalController.cs`
- `Models/Inputs/*.cs`, and the column constraints in `Models/AppDbContext.cs` (`HasMaxLength`, indexes only; the connection-string section was not read)
- `Views/Shared/_Layout.cshtml` (script helpers)
- The filter, modal and save scripts in `Views/CourseGoal/GetCourseGoals.cshtml`, `Views/Course/GetAllCourse.cshtml`, `Views/CollegeGoal/GetAllCollage.cshtml`, `Views/ProgramGoal/GetProgramGoals.cshtml` and `Views/Program/GetProgram.cshtml`

**Changed**
- `Outcome-Based-Education-OBE-system-main/OBE/Views/CourseGoal/GetCourseGoals.cshtml`

**Created**
- This report.

## 5. Exact fix

The filter now has a first option with an empty value. There are no script, controller or style changes.

```cshtml
<select class="filter-select" id="courseFilter" onchange="filterByCourse()">
    @* NEW-14: "All Courses" (empty value) matches the unfiltered table shown on load; filterByCourse() and
       openModal('add') already treat an empty value as "no course filter". *@
    <option value="">All Courses</option>
    @if (ViewBag.Course != null)
    ...
```

An empty value (`""`) was used rather than `"all"`, as on the sibling pages, because the existing CLO script tests falsiness (`!selectedCourse`, `if (filterVal)`). An empty value works with that script unchanged; `"all"` would have needed script edits.

## 6. Before / after behavior

| Scenario | Before | After |
|---|---|---|
| Page load | Dropdown shows the first course; table shows **all** CLOs | Dropdown shows "All Courses"; table shows all CLOs (consistent) |
| Pick a course | Table narrows to that course | Unchanged |
| Return to the full list | Impossible without a page reload | Choose "All Courses" |
| "Add New CLO" with no course filtered | Modal course is set to the filter's course (the first course on load) | The filter does not set the modal course; see limitation 1 |
| "Add New CLO" with a course filtered | Modal is pre-set to that course | Unchanged |
| Edit, delete, save, server calls | — | Unchanged |

## 7. Limitations

1. **The modal's own course select still has no placeholder.** `<select id="courseId">` lists only courses, so after `form.reset()` the browser still selects the first course by default. The user can still pick a different course before saving, so that default is a separate, smaller problem; it was left alone to keep this phase to one issue.
2. **Other cosmetic issues on the same page were not changed:**
   - the empty-table row uses `colspan="5"` for 6 columns
   - the fallback label reads "Unknown Program" for a missing course
3. **Not compiled, rendered or run.** The change is one static `<option>` and a Razor comment, checked by reading the code only.
4. **Still open (one issue per phase):**
   - Register email enumeration (design decision)
   - OBE-03, OBE-08 and OBE-24 (blocked)
   - the three cosmetic layout and subtitle items in §3

## 8. Checks not performed

None of the following were done in this phase:
- database connection, SQL or migrations
- tests
- `dotnet build`
- application launch or runtime/browser checks

No connection strings, secrets, credentials or User Secrets were inspected. Nothing was staged, committed or pushed, and no Git history was rewritten. Only NEW-14 was addressed.

## 9. Git status and diff summary

The work is in a separate worktree, `.claude/worktrees/phase-11-18`, on branch `phase-11-18`, created from HEAD `e47d77b`. The main checkout on `feature/database-setup` is untouched.

```
 M Outcome-Based-Education-OBE-system-main/OBE/Views/CourseGoal/GetCourseGoals.cshtml
?? PHASE_11_18_NEXT_ISSUE_FIX_REPORT.md
```

- **`git diff --stat`:** 1 file changed, 3 insertions, 0 deletions:
  - the `<option value="">All Courses</option>` line
  - a 2-line Razor comment, which is not sent to the browser
- **Line endings:** the file is CRLF (UTF-8 with BOM), and the new lines are CRLF too.
- **Commits:** nothing is staged or committed. HEAD is still `e47d77b`.

Phase 11.18 is complete. Phase 11.19 has not been started.
