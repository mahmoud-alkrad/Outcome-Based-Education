# PHASE 11.11 — NEW-07: Successful Registration Ends on a Bare Plain-Text Page

Date: 2026-11-29 · Branch: `feature/database-setup` · Base: HEAD `cb5d91f`
Paths are relative to `Outcome-Based-Education-OBE-system-main/OBE/` unless they are repo-root reports.

## 1. Issue

| | |
|---|---|
| **ID** | **NEW-07**. It was found during source inspection and listed as still open in `PHASE_11_8_NEW04_REGISTER_FIELD_LENGTH_VALIDATION_REPORT.md` §8 and `PHASE_11_10_NEXT_ISSUE_FIX_REPORT.md` §3/§7 as "a successful registration returns a plain-text `200`". It is not in `PROJECT_AUDIT.md`. |
| **Title** | `POST /User/Register` answers a successful registration with `Ok("User registered successfully.")`. The browser leaves the app's UI for a bare `text/plain` page that has no way onward. |
| **Severity** | **Low–Medium**: a functional flow defect. Every successful registration ends in a dead end. There is no security or data-integrity impact. |
| **Location** | `Controllers/UserController.cs`, end of `Register(string email, ...)` |

## 2. Root cause

`Views/User/Register.cshtml` submits a native HTML form (`<form action="/User/Register" method="POST">`). Its script only calls `preventDefault()` when client-side validation fails. There is no `fetch` and no handling of the response. Every error path in the action returns `View()`, so errors are re-shown in the form, but the success path returned `OkObjectResult` with a string. MVC writes that as a `text/plain` body. The browser therefore replaced the styled Register page with the unstyled text "User registered successfully." That page has no link, so the user had to type `/User/Login` by hand or use the Back button. Pressing Back and resubmitting would post the same registration again and then show "Email is already registered."

## 3. Why this issue was selected

- **Already fixed, so excluded:**
  - NEW-01 to NEW-06 (Phases 11.5–11.10)
  - All `PROJECT_AUDIT.md` issues that can be fixed in code (the verification tables in Phases 11.2–11.4)
- **Blocked by restrictions:**
  - OBE-03: Git history rewrite
  - OBE-08: legacy data needs database inspection
  - OBE-24: `getdate()` defaults need a migration
  - Full cookie revocation (Phase 11.5 §8) needs a schema change
- **Fresh re-inspection of the current source**, to look for anything ranked higher than the known leftovers:
  - **All 6 controllers, read in full.** Every write is validated, existence- and FK-checked, length-checked, and wrapped in `TrySaveChanges`.
  - **Authorization:** Program, Course, PLO and College Goal writes are `AdminOnly`.
  - **CLO writes** are open to Instructors. This is the documented design (`PHASE_1_SECURITY_REPORT.md` §2 role table), not a defect.
  - **Description columns** are `nvarchar(max)` (no `HasMaxLength`), so they need no length check.
  - **Views:** a grep for `innerHTML`, `insertAdjacentHTML`, `.html(` and `Html.Raw` found only the empty-state rows and `Json.Serialize` data islands. The rows are built with `textContent` (OBE-06).
  - **Result:** no new higher-severity defect was found.
- **Remaining candidates, ranked:**
  1. **The plain-text `200` on successful registration.** This breaks the main onboarding flow for every successful user. **Selected.**
  2. Entered values are not kept after a validation error. This is UX friction on error paths only, and the user can still recover.
  3. The "Email is already registered." message allows email enumeration. Fixing it is a design decision (a generic message or email confirmation), not a defect fix.
  4. Password and length errors are reported in sequence rather than together. This is cosmetic.
- **The fix is small and source-only:** one return statement and a small, encoded notice in the Login view. It needs no schema, migration, dependency or configuration change.

## 4. Files inspected and changed

**Inspected:**
- `PROJECT_AUDIT.md`
- `PHASE_1_SECURITY_REPORT.md` (role design)
- `PHASE_10_2_SAFER_DELETE_REPORT.md`
- Phase 11.1–11.10 reports
- `Controllers/*.cs`, all six read in full
- `Program.cs`: MVC options, antiforgery, session, cookie authentication, and whether a cookie policy is present
- `Models/AppDbContext.cs` (column lengths) and `Models/Inputs/*.cs`
- `Views/User/Register.cshtml`: form, submit script, validation summary
- `Views/User/Login.cshtml`: form, validation-summary styles
- A grep of all views for HTML sinks, and for the text "registered successfully" to find anything that depended on the old body. Nothing outside the action used it.

**Changed:**

| File | Change |
|---|---|
| `Controllers/UserController.cs` | The success path now sets a TempData flag and redirects to `Login`. A public constant was added for the TempData key. (+6 / −1) |
| `Views/User/Login.cshtml` | Shows a one-time "Registration successful. Please log in." notice, and adds one CSS rule for it. (+7) |
| `PHASE_11_11_NEXT_ISSUE_FIX_REPORT.md` (new, repo root) | This report |

## 5. Exact fix

```diff
 // Controllers/UserController.cs — end of POST Register
-            return Ok("User registered successfully.");
+            // NEW-07: the Register form is a plain HTML POST, so Ok("...") left the browser on a bare text/plain page
+            // with no way onward. Post/Redirect/Get to the Login page instead; it shows a one-time success notice.
+            TempData[RegisteredTempDataKey] = true;
+            return RedirectToAction(nameof(Login));
         }
+        // NEW-07: TempData key read by Views/User/Login.cshtml to show the "registration succeeded" notice once.
+        public const string RegisteredTempDataKey = "Registered";
```

```diff
 // Views/User/Login.cshtml
             .validation-summary-errors ul { list-style: none; margin: 0; padding: 0; }
+        /* NEW-07: one-time notice after a successful registration */
+        .register-success { color: #15803d; font-size: 0.85rem; margin-bottom: 1rem; }
 ...
             @Html.ValidationSummary(false, "", new { role = "alert" })
+            @* NEW-07: shown once after a successful registration (UserController.Register redirects here). *@
+            @if (TempData[OBE.Controllers.UserController.RegisteredTempDataKey] is true)
+            {
+                <div class="register-success" role="status">Registration successful. Please log in.</div>
+            }
```

**Design notes:**
- **Post/Redirect/Get.** `RedirectToAction(nameof(Login))` sends a `302` to `GET /User/Login`. That action is `[AllowAnonymous]`. A browser refresh after registering no longer re-posts the form.
- **TempData.** `AddControllersWithViews` registers the default `CookieTempDataProvider`. `Program.cs` has no `UseCookiePolicy` or consent requirement, so the TempData cookie is not suppressed. TempData is read and cleared on the first render of Login, so the notice appears once. A later failed login re-renders the view without it. A `bool` round-trips through the default TempData serializer, so `is true` matches.
- **No user input is echoed.** The notice is fixed text, so nothing from the request is shown and there is no injection surface. The key is a constant shared by the controller and the view, so the two cannot drift apart.
- **Not changed:**
  - all validation, its error paths and their messages
  - the password hashing, the role assignment and the save logic
  - the Register view
  - the Login POST logic, authentication and antiforgery
  - The user is not signed in automatically. They log in as before, so the login path (including the `IsActive` check) is unchanged.

## 6. Behavior before / after

| Scenario | Before | After |
|---|---|---|
| Valid registration | `200 text/plain` "User registered successfully.". This is an unstyled dead-end page. | `302` to `/User/Login`. The Login page shows "Registration successful. Please log in." once. |
| Refresh after registering | The browser offers to re-POST the form, which leads to "Email is already registered." | Login is simply reloaded and the notice is gone. |
| Any validation or save error | Re-shows Register with the messages | Unchanged |
| Opening `/User/Login` directly, or after a failed login | No notice | No notice (unchanged) |
| User row written | Same | Same (save logic unchanged) |

## 7. Limitations and remaining risks

- **Not compiled, run or tested.** Build, tests and runtime checks are prohibited, so the change was verified only by reading the code and reviewing the diff.
  - `TempData`, `RedirectToAction` and `ITempDataDictionary` are standard ASP.NET Core MVC APIs.
  - `is true` on an `object?` is a C# 9 constant pattern. The project targets `net8.0`, which uses C# 12.
  - The view references the constant by its fully qualified name, so no `@using` was added.
- **If TempData cookies are blocked**, or a cookie-consent policy is added later without marking the TempData cookie as essential, the redirect still works but the notice does not appear. The account is still created correctly.
- **Automated clients.** A client that relied on the old `200` body would now get a `302`. No such client exists in the repo: the only caller is the Register form, and a grep found no use of the text. The endpoint also requires an antiforgery token, so it was never a public API.
- **The message is in English only**, like the other Register and Login server messages.
- **Still open, not addressed (one issue per phase):**
  - entered values are not kept after a validation error
  - the email enumeration message
  - password/length error ordering
  - OBE-03, OBE-08 and OBE-24 (blocked)

## 8. Restrictions observed and checks not performed

None of the following were done in this phase:
- database connection, SQL or migrations
- tests
- `dotnet build`
- application launch or runtime/browser checks

No connection strings, secrets, credentials or User Secrets were inspected. `Program.cs` was read only around the MVC, antiforgery, session and authentication registrations. Nothing was staged, committed or pushed, and no Git history was rewritten. Only NEW-07 was addressed.

## 9. Git status

```
 M Outcome-Based-Education-OBE-system-main/OBE/Controllers/UserController.cs
 M Outcome-Based-Education-OBE-system-main/OBE/Views/User/Login.cshtml
?? PHASE_11_11_NEXT_ISSUE_FIX_REPORT.md
```

All three are unstaged and uncommitted. `git diff --stat` shows 2 files, +13/−1, so there is no whole-file churn. Git prints "LF will be replaced by CRLF" for both source files; the working copies are uniformly CRLF. Both files keep their UTF-8 BOM.
