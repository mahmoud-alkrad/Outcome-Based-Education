# PHASE 11.13 — NEW-09: Login Form Empties the Email After a Failed Login

Date: 2026-11-30 · Branch: `feature/database-setup` · Base: HEAD `12e6ddc`
Paths are relative to `Outcome-Based-Education-OBE-system-main/OBE/` unless they are repo-root reports.

## 1. Issue

| | |
|---|---|
| **ID** | **NEW-09**. It was found during source re-inspection in this phase. It is not in `PROJECT_AUDIT.md` or any earlier phase report. |
| **Title** | After a failed login, the Login page comes back with the email field empty, so the user must re-type their email as well as the password. |
| **Severity** | **Low** (usability). There is no security or data-integrity impact. It affects every failed login, which is the most common error path in the app. |
| **Location** | `Views/User/Login.cshtml` (email input); `Controllers/UserController.cs` `Login(string email, string password)` POST, the `return View();` failure path |

## 2. Root cause

`Login.cshtml` is a native HTML form POST. When the credentials are wrong, the account is inactive or a field is empty, `UserController.Login` adds the generic "Email and password is not true" error and returns `View()` with no model. The email `<input>` has no `value` attribute, so the re-rendered form is always empty. This is the same defect NEW-08 fixed in the Register view (Phase 11.12). The Login view was outside that phase's scope.

## 3. Why this issue was selected

- **Already fixed, so excluded:**
  - NEW-01 to NEW-08 (Phases 11.5–11.12)
  - All `PROJECT_AUDIT.md` issues that can be fixed in code (the verification tables in Phases 11.2–11.4)
- **Blocked by restrictions, so excluded:**
  - OBE-03: Git history rewrite
  - OBE-08: legacy data needs database inspection
  - OBE-24: `getdate()` defaults need a migration
  - Full cookie revocation (Phase 11.5 §8) needs a schema change
- **Remaining candidates from the Phase 11.10/11.11 lists, plus this phase's re-inspection:**
  1. **NEW-09: the Login email is not kept after a failed login.** This is a functional defect on the most frequent error path, and the fix is a proven pattern from NEW-08. It is confirmed present in the current source (`Login.cshtml` email input has no `value`). **Selected.**
  2. "Email is already registered." allows email enumeration. Phase 11.11 classed this as a design decision (a generic message needs an email-confirmation flow or a product choice), not a defect fix. It is not selected.
  3. Register password and length errors are reported in sequence rather than together. This is cosmetic, and every error is still reported eventually.
- **Not a duplicate:** NEW-08 changed only `Register.cshtml`. The Login view was untouched until this phase.
- **Re-inspection scope:** the source has changed since Phase 11.11's full controller review only in the Register view (NEW-08). So this phase re-checked the User views and `UserController`, which is where those changes and this defect live. No higher-severity defect was found there.

## 4. Files inspected and changed

**Inspected:**
- `PROJECT_AUDIT.md`
- `PHASE_11_5` to `PHASE_11_12` reports (their open-issue lists)
- `Controllers/UserController.cs` (Login GET/POST)
- `Views/User/Login.cshtml` (form, inputs, script)
- `Views/User/Register.cshtml` (the NEW-08 pattern, for consistency)

**Changed:**

| File | Change |
|---|---|
| `Views/User/Login.cshtml` | Reads the submitted email from ModelState and puts it in the email input's `value` (+5 / −1) |
| `PHASE_11_13_NEXT_ISSUE_FIX_REPORT.md` (new, repo root) | This report |

**Housekeeping (not a code fix):**
- `PHASE_11_12_NEW08_PRESERVE_REGISTER_INPUT_REPORT.md` had been saved in the inner project folder by mistake. It was moved to the repo root next to the other reports, and its Git-status block was updated to the new path. Its content is otherwise unchanged.

## 5. Exact fix

```diff
 // Views/User/Login.cshtml
 @{
     Layout = null;
+    // NEW-09: after a failed login the email field came back empty. Model binding records the submitted value in
+    // ModelState (AttemptedValue); re-render it from there, as Register does (NEW-08). On a GET ModelState is empty,
+    // the value is null and Razor omits the value attribute. The password is deliberately never read or echoed.
+    var attemptedEmail = ViewData.ModelState.TryGetValue("email", out var emailEntry) ? emailEntry?.AttemptedValue : null;
 }
 ...
                        required
-                       autocomplete="email">
+                       autocomplete="email"
+                       value="@attemptedEmail">
```

**Design notes:**
- **Same approach as NEW-08.** Model binding stores the posted `email` in ModelState before the action runs, so the existing `return View();` failure path needs no controller change.
- **Key casing:** the controller adds its error under `"Email"`, while the bound value is under `"email"`. ModelState keys are case-insensitive, so both refer to the same entry. Adding the error does not clear the attempted value.
- **Encoding:** the value is written through a Razor `@` expression inside the attribute, so it is HTML-encoded.

## 6. Behavior before / after

| Scenario | Before | After |
|---|---|---|
| Open `/User/Login` (GET), including the redirect after registration (NEW-07) | Empty form | Empty form. ModelState is empty, so no `value` attribute is written. The registration notice still appears once. |
| Wrong password, unknown email, inactive account, or empty field | Error shown, email field empty | Error shown. **The email is refilled** with what was typed. **The password field is empty.** |
| Successful login | Redirect to `/Program/GetProgram` | Unchanged |

## 7. Security considerations

- **The password is not kept or refilled.** The view never reads the `password` ModelState entry, and the password input has no `value` attribute.
- **No account enumeration added.** The email shown is exactly what the user just typed, and it is shown the same way whether or not the account exists. The generic error message is unchanged.
- **No HTML injection:** the value is HTML-encoded by Razor.
- **Unchanged:**
  - the Login POST logic, password verification and legacy re-hash (OBE-02), the `IsActive` check (OBE-04), the claims and cookie sign-in (OBE-01)
  - the antiforgery token, `[AllowAnonymous]`
  - the client-side script
  - the NEW-07 notice

## 8. Remaining limitations

- **Not compiled, run or tested.** Build, tests and runtime checks are prohibited, so the change was verified only by reading the code and reviewing the diff. `ModelStateDictionary.TryGetValue` and `ModelStateEntry.AttemptedValue` are standard ASP.NET Core MVC APIs, and the same construct is used in `Register.cshtml` (NEW-08), which is also not compiled yet.
- The Login email input has no `maxlength`. That was not added because it would be a separate change. Server-side, the value is only used in a parameterized EF lookup.
- **Still open, not addressed (one issue per phase):**
  - the email enumeration message on Register (design decision)
  - Register password/length error ordering (cosmetic)
  - OBE-03, OBE-08 and OBE-24 (blocked)

## 9. Checks not performed

None of the following were done in this phase:
- database connection, SQL or migrations
- tests
- `dotnet build`
- application launch or runtime/browser checks

No connection strings, secrets, credentials or User Secrets were inspected. Nothing was staged, committed or pushed, and no Git history was rewritten. Only NEW-09 was fixed.

## 10. Git status

```
 M Outcome-Based-Education-OBE-system-main/OBE/Views/User/Login.cshtml
 M Outcome-Based-Education-OBE-system-main/OBE/Views/User/Register.cshtml
?? PHASE_11_12_NEW08_PRESERVE_REGISTER_INPUT_REPORT.md
?? PHASE_11_13_NEXT_ISSUE_FIX_REPORT.md
```

- `Login.cshtml` is the only file changed in this phase (+5 / −1). The working copy is uniformly CRLF, and the UTF-8 BOM is kept. Git prints its usual "LF will be replaced by CRLF" warning.
- `Register.cshtml` is still the uncommitted Phase 11.12 (NEW-08) change. It was not touched in this phase.
- Nothing is staged or committed. HEAD is still `12e6ddc`.

Phase 11.13 is complete. Phase 11.14 has not been started.
