# PHASE 11.1 — OBE-10 Registration Password Validation Fix

Date: 2026-11-29 · Branch: `feature/database-setup`
Paths are relative to `Outcome-Based-Education-OBE-system-main/OBE/`.

## 1. Issue and root cause

**OBE-10 (`PROJECT_AUDIT.md`, High):** `POST /User/Register` read `password.Length` before checking `string.IsNullOrEmpty(password)`. An empty form field binds to `null`, so the action threw `NullReferenceException` and returned HTTP 500 instead of a validation message.

**State at the start of this phase:** the crash itself had already been fixed in Phase 1.1 (`PHASE_1_1_SECURITY_REPORT.md` §1 #3). An `IsNullOrWhiteSpace` check on all fields ran before `password.Length`. Inspection confirmed this. Two problems in the same password validation path were still open (`PHASE_1_1_SECURITY_REPORT.md` §5, `PHASE_3_UI_UX_REPORT.md`):

1. **Unclear error.** Any missing field produced one generic message, `"please enter All fileds"` (with a typo). The message did not say which field was missing.
2. **Client/server rule mismatch.** The Register form requires 8 characters (`minlength="8"`, the helper text "Minimum 8 characters", and the JS check). The server accepted 6. A direct POST could therefore register a password of 6–7 characters, below the documented rule.

## 2. Files inspected

- `Controllers/UserController.cs`: Register (GET/POST), Login, Logout, SetRole
- `Views/User/Register.cshtml`: form, antiforgery token, `ValidationSummary`, client-side validation
- `OBE.csproj`: `<Nullable>enable</Nullable>`
- Previous reports: `PROJECT_AUDIT.md` (OBE-10), `PHASE_1_SECURITY_REPORT.md` (OBE-02/05/11), `PHASE_1_1_SECURITY_REPORT.md` (the original OBE-10 fix), `PHASE_4_VALIDATION_REPORT.md` (OBE-13 programId / `TrySaveChanges`), `PHASE_5_DATA_PROTECTION_REPORT.md` (overposting, UTC timestamps, Register `ModelState` usage)

## 3. Files changed

| File | Change |
|---|---|
| `Controllers/UserController.cs` | Register's required-field and password-length validation only (see §4) |
| `PHASE_11_1_OBE10_REGISTER_VALIDATION_FIX_REPORT.md` (new, repo root) | This report |

`Views/User/Register.cshtml` was **not** changed. Its `@Html.ValidationSummary(false, "", new { role = "alert" })` already shows errors attached to a field (`false` = do not exclude property errors), and its client rule is already 8 characters.

## 4. Exact fix

In `Register(string email, string password, int programId, string name_ar, string name_en)`:

- **Per-field required checks, before any `.Length` access.** Each of `email`, `password`, `name_ar` and `name_en` is checked with `string.IsNullOrWhiteSpace`. Each missing field adds its own `ModelState` error keyed by the field name:
  - `email` → "Email is required."
  - `password` → "Password is required."
  - `name_ar` → "Arabic name is required."
  - `name_en` → "English name is required."

  All of them are collected, so a form with several empty fields shows every problem at once. A local `missingField` flag is set by these four checks. If it is set, the action returns `View()`. The flag is used instead of `ModelState.ErrorCount` so that model-binding errors (for example a blank `programId`) do not change the existing programId handling ("Invalid Program ID.").
- **Length check only after the required checks pass.** It uses a new constant, `private const int MinPasswordLength = 8;`, which matches the view's `minlength="8"`. The message is "Password must be at least 8 characters long." `password!` only tells the compiler the variable is not null. The required check has already made that true, so runtime behaviour is unchanged.
- The order of the remaining checks is unchanged: required fields → length → duplicate email → programId exists (OBE-13) → create user → `TrySaveChanges`.

A dedicated input model with `[Required]`/`[MinLength]` was considered and **not** introduced. The action binds primitives on purpose: Phase 5 relies on this to block overposting of `Role`, `IsActive`, `CreatedAt` and `Id`. The fix needed no binding change, so the smaller change was kept.

## 5. Validation behaviour

| Input | Result |
|---|---|
| password missing (`null`) | 200 Register view, "Password is required." — no exception |
| password `""` | same as above |
| password whitespace only (`"   "`) | same as above |
| password 1–7 characters (non-blank) | 200 Register view, "Password must be at least 8 characters long." |
| password ≥ 8 characters | continues to the duplicate-email and programId checks |
| other required fields blank | 200 view with that field's message. Several blank fields → all their messages together |

On every validation failure, no user is created, nothing is saved, and the password is not echoed back or logged.

## 6. Preserved behaviour

- **Hashing:** unchanged. `user.Password = _passwords.Hash(user, password)` (OBE-02). Only the hash is stored.
- **Roles:** unchanged. `Role = AppRoles.Instructor` is hard-coded, and because the action binds primitives, a posted `role=Admin` cannot be bound (OBE-05).
- **Authentication:** `[AllowAnonymous]` on Register is unchanged. Login, Logout and SetRole are not touched.
- **Antiforgery:** the global `AutoValidateAntiforgeryTokenAttribute` and the form's `@Html.AntiForgeryToken()` are unchanged (OBE-11).
- OBE-13 (programId check, `TrySaveChanges`) and OBE-24 (UTC timestamps) are unchanged.

## 7. Remaining limitations

- **Existing users are not affected** by the 8-character minimum. Login does not check length. Only new registrations are affected, and browser users were already held to 8 by the form.
- The minimum is defined in two places, the controller constant and the view's `minlength="8"`/JS. They must be changed together.
- Not addressed (out of scope, pre-existing): email format is only checked client-side; "Email is already registered." allows email enumeration; field values entered are not kept after a validation error; a successful registration returns a plain-text `200`.
- Phase 1.1's test harness asserted the old generic message "please enter All fileds". If that scratch harness is reused, that assertion must be updated to the per-field messages.

## 8. Not performed

Explicit confirmation: in this phase **no** database connection, **no** SQL, **no** migrations, **no** tests, **no** `dotnet build` and **no** application run or other runtime checks were performed. No connection strings, secrets, User Secrets, credential environment variables or credential files were read. Nothing was staged, committed or pushed. The change was checked by reviewing the code and diff only.
