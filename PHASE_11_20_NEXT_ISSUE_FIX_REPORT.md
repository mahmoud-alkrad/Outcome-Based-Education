# Phase 11.20 — NEW-16: The CLO Table's "No CLOs Found" Row Spans 5 of 6 Columns

Date: 2026-11-30 · Base: HEAD `e47d77b` + uncommitted Phase 11.18 (NEW-14) and 11.19 (NEW-15) work
Paths are relative to `Outcome-Based-Education-OBE-system-main/OBE/` unless they are repo-root reports.

## 1. Issue

| Field | Value |
|---|---|
| **ID** | **NEW-16**. It is not in `PROJECT_AUDIT.md`. It was recorded as an open limitation in `PHASE_11_18_NEXT_ISSUE_FIX_REPORT.md` §7 item 2 and `PHASE_11_19_NEXT_ISSUE_FIX_REPORT.md` §8 ("the empty-table row uses `colspan="5"` for 6 columns"). |
| **Title** | The empty-state row in the CLO table (`GetCourseGoals`) spans only 5 of the table's 6 columns |
| **Severity** | **Low** (cosmetic / table structure). There is no security, data or functional impact. |
| **Location** | `Views/CourseGoal/GetCourseGoals.cshtml`, `renderTable()`, the `filteredCLOs.length === 0` branch (line 619) |

## 2. Root cause

The CLO table header has **6** columns, and none of them is conditional:
- CLO ID
- Code
- Course
- Description (English)
- Description (Arabic)
- Actions

(lines 506–511). CLOs are Instructor-writable, so the Actions column is always rendered. The empty-state row was hard-coded to `<td colspan="5">`. The row is one cell short, which causes two visible problems:
- "No CLOs Found" is centred across columns 1–5 rather than the whole table, so it sits off-centre.
- The Actions column is left as a gap at the end of the row.

**Confirmed present before the change:** line 619 read `` tbody.innerHTML = `<tr><td colspan="5" …>No CLOs Found</td></tr>`; ``. The sibling pages size the empty row to their real column count:
- `GetAllCourse.cshtml:202`: `canManage ? 8 : 7`
- `GetAllCollage.cshtml:234`: `canManage ? 7 : 6`
- `GetProgram.cshtml:601`: `canManage ? 7 : 6`
- `GetProgramGoals.cshtml:453`: `canManage ? 6 : 5`

## 3. Why selected

- **Already fixed, so excluded:**
  - all code-fixable `PROJECT_AUDIT.md` issues (Phases 1–11.4). This includes OBE-17, the only audit entry still labelled "Needs Investigation" in the audit text, which was resolved in `PHASE_10_2_SAFER_DELETE_REPORT.md`.
  - NEW-01 to NEW-15 (Phases 11.5–11.19)
- **Blocked, so excluded:**
  - Register email enumeration: needs a design decision.
  - OBE-03: needs a Git history rewrite.
  - OBE-08: needs legacy database inspection.
  - OBE-24: needs a migration.
- **Remaining candidates** (Phase 11.18 §3/§7, Phase 11.19 §8). All were re-verified as still present; all are cosmetic.
  - **`colspan="5"` empty row: selected.** It is a structural mismatch with a single correct value and no design decision behind it. It now shows up in normal use: since NEW-14 added "All Courses", users routinely filter to a course that has no CLOs, and that renders this row.
  - **"Unknown Program" fallback label** (line 625): the text is wrong (it should name a course), but it only appears for a CLO whose course is missing, which the `course_goals.course_id` foreign key prevents in practice. Lower impact.
  - **Layout "PLOs" highlight, placeholder card, and "Admin Control Panel" subtitle:** Phase 7 §8 classes these as UI or business decisions.
- **Not intentional:** every sibling table sizes its empty row to its column count.
- **Not a duplicate:** no earlier phase changed this line.

## 4. Working directory / worktree and branch

- **Worktree:** `C:\Users\User\Downloads\Outcome-Based-Education-OBE-system-main\.claude\worktrees\phase-11-18`
- **Branch:** `phase-11-18` (HEAD `e47d77b`)
- **Why this tree:** it holds the cumulative uncommitted work from Phases 11.18 and 11.19. Both earlier hunks and both earlier reports were kept unchanged.
- **Other trees were not touched:** no other worktree or the main checkout was modified, merged, copied, reset or discarded.

## 5. Files

**Inspected**
- `PROJECT_AUDIT.md` (status markers, OBE-17 entry)
- `PHASE_11_18_NEXT_ISSUE_FIX_REPORT.md` and `PHASE_11_19_NEXT_ISSUE_FIX_REPORT.md`
- `PHASE_10_2_SAFER_DELETE_REPORT.md` (OBE-17 status)
- `Views/CourseGoal/GetCourseGoals.cshtml`: the table header and `renderTable()`
- The empty-row `colspan` lines in `Views/Course/GetAllCourse.cshtml`, `Views/CollegeGoal/GetAllCollage.cshtml`, `Views/Program/GetProgram.cshtml` and `Views/ProgramGoal/GetProgramGoals.cshtml`

**Changed**
- `Outcome-Based-Education-OBE-system-main/OBE/Views/CourseGoal/GetCourseGoals.cshtml` (line 619 only)

**Created**
- This report.

## 6. Exact fix

```diff
         if (filteredCLOs.length === 0) {
-            tbody.innerHTML = `<tr><td colspan="5" style="text-align:center; padding:20px;">No CLOs Found</td></tr>`;
+            tbody.innerHTML = `<tr><td colspan="6" style="text-align:center; padding:20px;">No CLOs Found</td></tr>`;
             return;
```

A fixed `6` is used rather than a `canManage` ternary, as on the sibling pages, because the CLO page renders the Actions column for every user who can reach it.

## 7. Before / after behavior

| Scenario | Before | After |
|---|---|---|
| No CLOs at all, or filter on a course with no CLOs | "No CLOs Found" centred over 5 columns; an empty gap under "Actions" | Message spans and centres across all 6 columns |
| Table with CLOs | — | Unchanged |
| Filter, Add, Edit, Delete, server calls | — | Unchanged |

## 8. Limitations

- **Not compiled, rendered or run.** This is a single attribute value, checked by reading the code only.
- **If an Actions column is ever made role-conditional** on this page, this value must become conditional too.
- **Still open (one issue per phase):**
  - the "Unknown Program" fallback label (line 625)
  - the layout nav highlight, the placeholder card, and the "Admin Control Panel" subtitle
  - Register email enumeration (design decision)
  - OBE-03, OBE-08 and OBE-24 (blocked)

## 9. Checks not performed

None of the following were done in this phase:
- database connection, SQL or migrations
- tests
- `dotnet build`
- application launch or runtime/browser checks

No connection strings, secrets, credentials or User Secrets were inspected. Nothing was staged, committed or pushed, and no Git history was rewritten. **Exactly one issue (NEW-16) was addressed.**

## 10. Git status and diff summary

```
 M Outcome-Based-Education-OBE-system-main/OBE/Views/CourseGoal/GetCourseGoals.cshtml
?? PHASE_11_18_NEXT_ISSUE_FIX_REPORT.md
?? PHASE_11_19_NEXT_ISSUE_FIX_REPORT.md
?? PHASE_11_20_NEXT_ISSUE_FIX_REPORT.md
```

**`git diff --stat` vs HEAD:** 1 file, 7 insertions, 1 deletion, in three hunks:
- @487: **NEW-14** (Phase 11.18), +3, unchanged
- @529: **NEW-15** (Phase 11.19), +3, unchanged
- @612: **NEW-16** (this phase), 1 line changed: `colspan="5"` → `colspan="6"`

**Line endings:**
- The edit was first applied with `sed -i`, which in Git Bash rewrote the whole file with LF endings.
- CRLF was then restored for every line with a binary-safe `perl -pi` pass.
- `file` now reports "UTF-8 (with BOM) text, with CRLF line terminators", and the BOM was kept.
- `git diff --stat` and `git diff --ignore-cr-at-eol --stat` give the same result (7+/1−), which confirms that no line-ending churn remains against the CRLF HEAD.

Nothing is staged or committed. HEAD is still `e47d77b`.

Phase 11.20 is complete. Phase 11.21 has not been started.
