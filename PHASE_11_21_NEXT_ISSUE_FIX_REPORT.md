# Phase 11.21 — NEW-17: CLO Table Fallback Label Says "Unknown Program" Instead of "Unknown Course"

Date: 2026-11-30 · Base: HEAD `6a2b799` (Phases 11.18–11.20 committed)
Paths are relative to `Outcome-Based-Education-OBE-system-main/OBE/` unless they are repo-root reports.

## 1. Issue

| Field | Value |
|---|---|
| **ID** | **NEW-17**. It is not in `PROJECT_AUDIT.md`. It was recorded as an open limitation in `PHASE_11_20_NEXT_ISSUE_FIX_REPORT.md` §3 and §8 ("Unknown Program" fallback label, line 625). |
| **Title** | The CLO table (`GetCourseGoals`) labels a CLO with an unresolved course as "Unknown Program" |
| **Severity** | **Low** (cosmetic / wrong label text). There is no security, data or functional impact. |
| **Location** | `Views/CourseGoal/GetCourseGoals.cshtml`, `renderTable()`, line 625 |

## 2. Root cause

The page's lookup list is named `allPrograms` (line 579), but it is built from `ViewBag.Course`: `{ id = p.Id, name = p.NameEn }` for each **course**. In `renderTable()`, each CLO's `courseId` is resolved against that list and the result is shown in the **Course** column. The fallback string was copied from `Views/Course/GetAllCourse.cshtml:208`. On that page the lookup really is a program, so "Unknown Program" is correct there. On the CLO page it is the wrong word.

**Confirmed present before the change:** line 625 read `const courseName = progObj ? progObj.name : 'Unknown Program';`.

## 3. Why selected

- **Already fixed, so excluded:**
  - all code-fixable `PROJECT_AUDIT.md` issues (Phases 1–11.4)
  - NEW-01 to NEW-16 (Phases 11.5–11.20, the last three committed in `6a2b799`)
- **Blocked, so excluded:**
  - Register email enumeration: needs a design decision.
  - OBE-03: needs a Git history rewrite.
  - OBE-08: needs legacy database inspection.
  - OBE-24: needs a migration.
- **Intentional or a design decision, so excluded:** the layout "PLOs" nav highlight, the placeholder card, and the "Admin Control Panel" subtitle. Phase 7 §8 classes these as UI or business decisions.
- **Remaining source-only candidate:** this label. It was re-verified as still present. It has a single correct value, matching the column header "Course" and the source data `ViewBag.Course`.
- **Not intentional:** the column is "Course" and the data is courses. The string is a copy-paste remnant.
- **Not a duplicate:** no earlier phase changed this line. `GetAllCourse.cshtml:208` is a different, correct use of the label and was left alone.

## 4. Working directory / worktree and branch

- **Worktree:** `C:\Users\User\Downloads\Outcome-Based-Education-OBE-system-main\.claude\worktrees\phase-11-18`
- **Branch:** `phase-11-18`
- **HEAD:** `6a2b799` ("fix: improve CLO course selection and empty state"). It was verified present before any change.
- **Other trees were not touched:**
  - the main checkout (`feature/database-setup`)
  - `phase-11-17`

  None of them was modified, merged, copied, reset or discarded.

## 5. Files

**Inspected**
- `PHASE_11_20_NEXT_ISSUE_FIX_REPORT.md` (remaining-candidate list)
- `PROJECT_AUDIT.md` (status list, via the Phase 11.20 summary)
- `Views/CourseGoal/GetCourseGoals.cshtml`:
  - the `allPrograms` definition (lines 579–581)
  - `filterByCourse()`
  - `renderTable()`
  - `openModal()`
- A search for "Unknown Program" and "Unknown Course" across `Views/`. It found `Views/Course/GetAllCourse.cshtml:208`, which is correct there and was not changed.

**Changed**
- `Outcome-Based-Education-OBE-system-main/OBE/Views/CourseGoal/GetCourseGoals.cshtml` (line 625 only)

**Created**
- This report.

## 6. Exact fix

```diff
         filteredCLOs.forEach((clo, index) => {
             const progObj = allPrograms.find(p => p.id === clo.courseId);
-                const courseName = progObj ? progObj.name : 'Unknown Program';
+                const courseName = progObj ? progObj.name : 'Unknown Course';
```

Only the string literal changed. The misleading variable names (`allPrograms`, `progObj`) and the extra indentation on this line were left as they are, to avoid unrelated refactoring.

## 7. Before / after behavior

| Scenario | Before | After |
|---|---|---|
| CLO whose `courseId` is not in the course list | Course column shows "Unknown Program" | Course column shows "Unknown Course" |
| CLO whose course resolves | Course name shown | Unchanged |
| Filter, Add, Edit, Delete, empty state, server calls | — | Unchanged |

## 8. Limitations

- **The fallback is rarely visible.** The `course_goals.course_id` foreign key normally guarantees the course exists. The label shows only if `ViewBag.Course` omits a course, for example because of a future scoping change.
- **Not compiled, rendered or run.** This is a single string-literal change, checked by reading the code only.
- **Still open:**
  - the layout nav highlight, the placeholder card, and the "Admin Control Panel" subtitle (design decisions)
  - Register email enumeration (design decision)
  - OBE-03, OBE-08 and OBE-24 (blocked)
- **Remaining source-only work:** none of the items still open can be fixed from source alone without a decision from you, so the source-only backlog appears to be used up.

## 9. Checks not performed

None of the following were done in this phase:
- database connection, SQL or migrations
- tests
- `dotnet build`
- application launch or runtime/browser checks

No connection strings, secrets, credentials or User Secrets were inspected. Nothing was staged, committed or pushed, and no Git history was rewritten. **Exactly one issue (NEW-17) was addressed.**

## 10. Git status and diff summary

```
 M Outcome-Based-Education-OBE-system-main/OBE/Views/CourseGoal/GetCourseGoals.cshtml
?? PHASE_11_21_NEXT_ISSUE_FIX_REPORT.md
```

**`git diff --stat` vs HEAD `6a2b799`:** 1 file, 1 insertion, 1 deletion, in one hunk at line 622.

**File encoding:**
- The edit was made with a binary-safe `perl -pi` substitution.
- `file` still reports "UTF-8 (with BOM) text, with CRLF line terminators".
- There is no line-ending churn.

Nothing is staged or committed. HEAD is still `6a2b799`.

Phase 11.21 is complete. Phase 11.22 has not been started.
