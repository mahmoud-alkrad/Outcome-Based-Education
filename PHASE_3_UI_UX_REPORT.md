# PHASE 3 — UI/UX & Authorization Visibility Report

Date: 2026-11-28 · Follow-up to `PROJECT_AUDIT.md`, `PHASE_1_SECURITY_REPORT.md`, `PHASE_1_1_SECURITY_REPORT.md` and `PHASE_2_BUSINESS_LOGIC_REPORT.md`. None of those files were modified.
Paths are relative to `Outcome-Based-Education-OBE-system-main/OBE/`.

## 1. Phase summary

`PROJECT_AUDIT.md` does not assign issues to phases, so the Phase 3 set below was mapped from the audit by scope (UI/UX, authorization visibility, client-side validation, failed-request feedback). Each row is either an original audit ID or a remaining issue already recorded in a previous phase report. No new audit IDs were invented.

| # | Source | Issue | Status |
|---|---|---|---|
| 1 | **OBE-01 follow-up**: Phase 1 report §4 and Phase 1.1 report §5 ("Instructors still see admin-only buttons"). Not a separate audit ID | Add/Edit/Delete shown to Instructors on Programs, Courses, PLOs and College Goals, although the server returns 403 | **Fixed** (UI). The server-side `[Authorize]` policies are unchanged |
| 2 | Same follow-up (Phase 1 §4: "the existing scripts show their error alert") | Failed requests showed a blank `Error: ` (the 401/403/antiforgery-400 bodies are empty), and four delete handlers dropped the server's message | **Fixed** |
| 3 | **OBE-16** (UI part) | The PLO edit modal requires a program, but `EditProgramGoal` ignores it, so users think they reassigned the PLO | **Fixed** (UI). The dropdown is read-only in edit mode and a note explains why. The College Goal half was fixed in Phase 2 |
| 4 | **OBE-07 / OBE-15** (client side of the Phase 2 server rule) | PLO descriptions are required by the server (create, and edit since Phase 2), but the form did not check them, so the user got `Error: Invalid input` | **Fixed** |
| 5 | **OBE-19** (UI part) | Mark is marked `*` but an empty mark was accepted and silently stored as 0 (shown as "fail") | **Fixed** (client side). The column precision `decimal(18,0)` is out of scope |
| 6 | **OBE-21** | CRUD views emitted a second `<!DOCTYPE>/<html>/<head>/<body>` inside the layout | **Fixed** |
| 7 | **OBE-22** | A stray `}` in `_Layout.cshtml` was rendered before `<!DOCTYPE html>` | **Fixed** |
| 8 | **OBE-18** | Logout did not sign out | **Already fixed in Phase 1.1**: verified, not changed |

Navigation vs. authorization was checked: all 5 sidebar links point to pages that both roles may open (`AdminOrInstructor`). An Instructor gets 200 on every one, so no menu item needed hiding.

No packages were added. No changes were made to controllers, models, `AppDbContext`, migrations, `Program.cs`, authentication, password hashing or configuration.

## 2. Root causes

1. **Admin buttons for Instructors:** Phase 1 added `[Authorize(Policy = AdminOnly)]` to the write actions, but the views render their buttons unconditionally.
2. **Unhelpful error alerts:** the handlers did `alert('Error: ' + await response.text())`. The cookie events return a bare 401/403, and antiforgery failures return an empty 400, so the user saw just `Error: `. The delete handlers on Programs, PLOs, CLOs and College Goals used fixed texts ("Failed to delete. Try again.", "Error deleting item"), which hid the server's message. Also, a 5xx body in Development is the exception text, and it would have been shown in full.
3. **OBE-16:** `EditProgramGoal` has no `programId` parameter, but `savePLO()` required the program dropdown in both modes.
4. **PLO descriptions:** `savePLO()` checked only code and titles.
5. **OBE-19:** `saveCourse()` did not check `Mark`, and the input had no `required`. `EditCourse` stores an empty Mark as `0`. The test confirmed this: `200`, stored Mark = 0.
6. **OBE-21:** the views were written as standalone pages and later given `Layout = _Layout`.
7. **OBE-22:** an extra `}` after the layout's code block.

## 3. Files changed

| File | Change |
|---|---|
| `Views/_ViewImports.cshtml` | `@using OBE.Security`, `@using Microsoft.AspNetCore.Authorization`, `@inject IAuthorizationService AuthorizationService` so views can evaluate the same policies as the controllers |
| `Views/Shared/_Layout.cshtml` | Removed the stray `}` (OBE-22). Added `showRequestError(response, prefix)`: <br>• **401**: an EN/AR "session expired" alert, then navigates to `/User/Login` <br>• **403**: an EN/AR "no permission" alert <br>• **5xx**: a generic message with the status code, not the body <br>• **empty or HTML body**: a "reload the page" hint for 400, otherwise `HTTP <status>` <br>• **anything else**: the server's text message as before |
| `Views/Program/GetProgram.cshtml` | `canManage` = `AuthorizeAsync(User, AdminOnly)`. Add button and Actions `<th>` are rendered only if `canManage`. The JS `const canManage` makes `renderTable` skip the actions cell and fixes the empty-row `colspan`. Save and delete failures use `showRequestError`. The document wrapper was removed |
| `Views/Course/GetAllCourse.cshtml` | Same `canManage` gating. `Mark` input `required`, and `saveCourse()` rejects an empty or non-numeric mark with an EN/AR message before sending. The empty-row `colspan` now matches the column count (it was 7 for 8 columns). `showRequestError` is used and the wrapper was removed |
| `Views/ProgramGoal/GetProgramGoals.cshtml` | Same gating (Razor-rendered rows: the Actions `<td>`, header and empty-state hint are gated). Edit mode: `selectProgramId.disabled = true` and an EN/AR note is shown. Add mode re-enables it. The program is required only in add mode. Required check now includes both descriptions (trimmed). `showRequestError` is used and the wrapper was removed |
| `Views/CollegeGoal/GetAllCollage.cshtml` | Same `canManage` gating. `showRequestError` for save/delete. Wrapper removed (the jQuery `<script>` stays where it was) |
| `Views/CourseGoal/GetCourseGoals.cshtml` | **No gating**: Instructors may manage CLOs. `showRequestError` for save/delete. Wrapper removed |

Removing the wrappers deleted only `<!DOCTYPE>`, `<html>`, `<head>`, `<meta>`, `<title>`, `</head>`, `<body>`, `</body>`, `</html>`. Each view's `<style>` and `<script>` blocks are unchanged and in the same order. Browsers already ignored the nested tags, so the rendering should be the same. This was not visually confirmed (see §9).

Line endings are unchanged (LF). Success messages, `confirm()` prompts, field names posted to the server, Arabic labels and placeholders are unchanged.

## 4. Before / after behaviour

| Scenario | Before | After |
|---|---|---|
| Instructor opens Programs / Courses / PLOs / College Goals | Add, Edit and Delete visible; clicking gave `Error: ` or "Failed to delete" (403) | No Add button, no Actions column; read-only table |
| Instructor opens CLOs | Full CRUD | Unchanged (full CRUD) |
| Admin on any page | Full CRUD | Unchanged |
| Instructor POSTs directly to an admin endpoint | 403 | 403 (unchanged; verified for all 12 endpoints) |
| Save returns 403 | `Error: ` | `Error: You do not have permission to perform this action.` + Arabic |
| Session expired (401) | `Error: ` and stays on page | Session-expired alert, then redirect to Login |
| Antiforgery failure (empty 400) | `Error: ` | "The request was rejected. Please reload the page and try again." |
| Server 500 (Development) | Raw exception text in alert | "The server could not complete the request (HTTP 500)…" |
| Delete returns 404 "Program not found" | "Failed to delete. Try again." | "Failed to delete: Program not found" |
| PLO edit | Program dropdown editable and required, change silently ignored | Dropdown shows the current program, disabled, with a note |
| PLO save without descriptions | Request sent → `Error: Invalid input` | Blocked client-side: "Please fill in all required fields" |
| Course save with empty Mark | Saved as 0 (red "fail" badge) | Blocked client-side: "Please enter a valid mark / يرجى إدخال علامة صحيحة" |
| Page source | `}` before `<!DOCTYPE>`, two `<html>/<head>/<body>/<title>` | One of each |

## 5. Tests performed and results

**Environment: EF Core InMemory, not SQL Server.** The harnesses are throwaway `WebApplicationFactory` projects in the session scratchpad and are not added to the repo. They run the real middleware pipeline (cookie auth, policies, antiforgery), controllers and Razor views. Scratchpad: `C:\Users\User\AppData\Local\Temp\claude\230128e7e2293ec3\cedf1182-6575-40da-ae2e-84a5cf786d54\scratchpad\`.

| Suite | Result |
|---|---|
| Phase 1 harness (re-run) | **73/73 passed** |
| Phase 1.1 harness (re-run) | **107/107 passed** |
| Phase 2 harness (re-run) | **50/50 passed** |
| **New Phase 3 HTTP harness** (`p3\Tests.cs`) | **111/111 passed** |
| **New Phase 3 browser checks** (headless Microsoft Edge, `p3\browser\*.js`, `p3\run-browser.sh`) | **82/82 passed** |

**Note on the Phase 1/1.1 harnesses:** before any Phase 3 change, both had 1 failing check, `Admin CreateCollage -> 200`. The check still posted `programId`, which Phase 2 deliberately renamed to `programGoalId`. This was a stale test, not a regression. The two scratch copies were updated to post `programGoalId=1` (seed PLO id 1). Then they passed on the unchanged code and again after the Phase 3 changes.

**Baseline check:** the Phase 3 HTTP harness run against the original `HEAD` views fails **44 of 111** checks. So the tests do detect every issue listed above.

**Phase 3 HTTP checks (111):**
- **Visibility:** for each role and each of the 4 admin-only pages:
  - the page returns 200
  - the Add button (`openModal('add')`) is rendered only for Admin
  - the `<th>Actions</th>` header is rendered only for Admin
  - the JS flag is `canManage = true/false`
  - on PLOs, the Razor row buttons `deletePLO(10)` / `openModal('edit', 10)` are rendered only for Admin
- **CLO page for Instructor:** the Add button, the Actions header and the edit/delete builders are still present, and the page is not gated.
- **Navigation:** all 5 sidebar links are present for an Instructor, and each one returns 200.
- **Markup:** on all 9 rendered pages, the response starts with `<!DOCTYPE html>`, and there is exactly one each of `<!DOCTYPE`, `<html`, `<head>`, `</head>`, `<body`, `</body>`, `</html>` and `<title>`. The `showRequestError` helper is present, and the Phase 1.1 logout POST form and antiforgery tokens are intact.
- **Backend:** an Instructor POSTing to Create/Edit/Delete on Program, Course, ProgramGoal and CollegeGoal (12 endpoints) gets **403**, and no rows change.
- **Admin writes still work:** CreateProgram, CreateCourse (Mark 75), EditProgramGoal (descriptions kept; posted `ProgramId=2` ignored, program stays 1), CreateCollage with `programGoalId`. CreateProgramGoal without descriptions returns `400 "Invalid input"`.
- **Instructor CLO create:** 200.
- **Empty-body cases the helper must explain:** an antiforgery failure returns 400 with an empty body, and a 403 has an empty body.
- **Logout:** a POST returns 302 to `/`, the default route (= `User/Login`). After that, a page GET returns 302 and a fetch POST returns 401.

**Browser checks (82), headless Microsoft Edge:**
- **Setup:** each rendered page was saved to a file with a test script injected. The script replaces `fetch`, `alert` and `confirm` with stubs, then calls the page's own functions (`openModal`, `saveProgram`, `savePLO`, …).
- **All 10 page/role combinations:**
  - no JS errors during load
  - the header column count equals the row cell count
  - Add/Edit/Delete are visible for Admin (and on CLOs for Instructor), and hidden with no Actions header for Instructor on the 4 admin-only pages
- **Programs:** edit modal populated; save 403 → permission message; 400 "Invalid input" → shown; empty 400 → reload hint; 500 with exception text → generic message without it; HTML body → not dumped; delete 404/403 → server/permission message; missing field → no request.
- **Courses:**
  - empty or non-numeric Mark → no request, plus the mark message
  - Mark 75 → request sent with `Mark=75`
  - Mark 0 → accepted
  - edit modal shows the stored mark
  - delete 404 with an empty body → `HTTP 404`
- **PLOs:**
  - Edit: current program preselected, dropdown disabled, note shown.
  - Add: dropdown re-enabled and reset, note hidden.
  - Missing or whitespace-only descriptions → no request. Add without a program → message.
  - A complete add sends the request.
  - Edit with the disabled dropdown still sends `id`, the titles and `DescriptionEn`.
  - Delete 404 → server message.
- **College Goals:** edit preselects the linked PLO (Phase 2); 400 → server message; posts `programGoalId` and not `programId` (Phase 2); delete 403 → permission message.
- **CLOs (Instructor):** 400/404 → server messages; the request carries the `RequestVerificationToken` header (Phase 1); 401 → session-expired alert and navigation to `/User/Login`.

## 6. Build result

`dotnet build` (SDK 8.0.403) on a scratch copy of the project, so the tracked `bin/obj` are not touched: **Build succeeded, 0 errors, 10 warnings.**

## 7. Warnings

- The 10 warnings are the same **8 distinct pre-existing CS8602** locations reported in Phase 2: `CollegeGoalController.cs:19`, `CourseController.cs:36,37`, `ProgramGoalController.cs:39,40`, and `GetAllCollage.cshtml` (3 lines in the `allGoals` projection; OBE-23). MSBuild counts the Razor ones more than once. **No new warnings.**
- `git` reports "LF will be replaced by CRLF" for the edited views. That is the local `core.autocrlf` setting. The files are LF in the index and the working tree, as before.
- No tracked `obj/` files were changed in this phase.

## 8. Remaining issues (not fixed; outside Phase 3 or not in the audit)

- **Server-side validation (OBE-15 / OBE-19, Phase 4 territory):** the client checks are for usability only.
  - `EditCourse` still stores an empty Mark as 0 (confirmed by the harness), and the Mark column still has scale 0.
  - `EditProgram`, `EditCourse`, `CreateCollage`/`UpdateCollage` and `CreateCourseGoal` still accept empty text fields if called directly.
  - `UpdateCollage` still returns 200 for an unknown id.
- **OBE-13 / OBE-14:** unhandled `DbUpdateException`s (500), and `CreateCollage` returns the exception text in its 400 body. The new helper hides 5xx bodies but not that 400 text.
- **OBE-16 (server half):** `EditProgramGoal` still cannot change a PLO's program. The UI now says so instead of pretending.
- **Admin-only modal markup** for the add/edit forms is still in the page source for Instructors (hidden, never opened, and the server returns 403). This is cosmetic. Removing it would need changes to page scripts that reference the modal.
- **Seen during review but not in the audit, so not changed:**
  - The layout always marks "PLOs" as the active nav item.
  - The layout renders a placeholder card ("This is the main content area…") under every page.
  - The Programs page subtitle says "Admin Control Panel" for every role.
  - The CLO course filter has no "All" option.
- **OBE-23** (view/controller CS8602), **OBE-17, OBE-20, OBE-24–27:** untouched.
- Phase 1.1 limitations still apply (stateless cookie, no role-management UI, 8-character client rule vs. 6-character server rule on Register).

## 9. Not tested

- **Real SQL Server:** none is available on this machine. All data tests ran on EF Core InMemory.
- **Interactive browser use:** the browser checks ran in headless Edge with stubbed `fetch`/`alert`/`confirm`, calling the page functions directly. Real mouse clicks, real network round-trips from the browser, native `alert`/`confirm` dialogs, and the 401 redirect actually loading the Login page (it was intercepted) were not exercised.
- **Visual appearance:** no screenshots were compared. In particular, the effect of removing the wrappers (OBE-21) and the look of the read-only PLO dropdown and its note were not checked visually.
- The jQuery CDN script was reachable during the browser run. Offline behaviour was not tested.

## 10. Manual verification steps

1. **Instructor view:** log in as an Instructor and open Programs, Courses, PLOs and College Goals. There should be no "+ Add New …" button and no Actions column. Open CLOs: Add, ✏️ and 🗑️ are present and work.
2. **Admin view:** log in as Admin. All four pages show Add and the Actions column. Create, edit and delete one record on each page; the success alerts and the page reload behave as before.
3. **Backend still enforced:** as an Instructor, in browser dev tools on any page, run:
   ```js
   fetch('/Program/DeleteProgram', {method:'POST', headers:{RequestVerificationToken: getAntiForgeryToken()}, body:new URLSearchParams({id:'<id>'})}).then(r => r.status)
   ```
   Expect `403`, and the program must still exist.
4. **PLO edit:** as Admin, click ✏️ on a PLO. The program dropdown shows its program, is greyed out, and the EN/AR note is visible. Click "Add New PLO": the dropdown is enabled again. Try saving a new PLO with empty descriptions: you should get "Please fill in all required fields" and no request in the Network tab.
5. **Course mark:** Add New Course with Mark left empty → "Please enter a valid mark / يرجى إدخال علامة صحيحة", and nothing is saved.
6. **Error messages:**
   - Delete a record in one tab, then delete the same record in a second tab that is still showing it. You should get "Failed to delete: …not found…" (or `HTTP 404`).
   - Log out in one tab, then click Save in another. You should get the session-expired alert, then the Login page.
7. **Markup:** View Source on any CRUD page. It starts with `<!DOCTYPE html>` (no `}`), with one `<html>`, `<head>` and `<body>`. Check that each page looks the same as before.
8. Logout (Phase 1.1) and the Phase 2 College Goal / PLO checks in their reports still apply.
