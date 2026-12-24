# Phase 11.16 — NEW-12: Collect Register Validation Errors

## 1. Issue

| Field | Value |
|---|---|
| **ID** | NEW-12 |
| **Title** | Register validation errors are returned one at a time instead of all together |
| **Severity** | Low (cosmetic / usability). No security or data-integrity impact. |
| **Location** | `Controllers/UserController.cs`, `Register(string email, string password, int programId, string name_ar, string name_en)` (POST) |

## 2. Root cause

The required-field checks (OBE-10) were already collected under a `missingField` flag. Every check after them ended in its own `return View();`:

1. the required-field group
2. password minimum length (OBE-10)
3. the too-long group (NEW-04)
4. email format (NEW-06)
5. duplicate email
6. Program ID (OBE-13)

As a result, only the first failing group was reported. For example, a POST with a 5-character password **and** an over-long English name **and** an invalid Program ID showed only the password message. The user fixed it, resubmitted, and then saw the length message, and so on. A form with N independent problems could take up to N round trips.

**Confirmed present before the change:** HEAD `UserController.cs` had separate `return View();` statements after each of checks 1–6, as listed above. Phase 11.14 §38 and Phase 11.15 §8 ("Register error ordering (cosmetic)") recorded the issue as still open.

## 3. Why selected

- It is the issue this phase was asked to fix. It is source-only, with no database, schema or design decision involved.
- The other open items were not chosen:
  - **Register email enumeration:** needs a product decision.
  - **OBE-03:** Git history rewrite.
  - **OBE-08:** needs legacy database inspection.
  - **OBE-24:** needs a migration.

## 4. Files

**Inspected**
- `PROJECT_AUDIT.md` (searched; NEW-12 is not listed there by ID).
- `PHASE_11_1_OBE10_REGISTER_VALIDATION_FIX_REPORT.md`: why a local flag is used instead of `ModelState.ErrorCount`.
- `PHASE_11_12_NEW08_PRESERVE_REGISTER_INPUT_REPORT.md`: how entered values are preserved.
- `PHASE_11_14_NEXT_ISSUE_FIX_REPORT.md` and `PHASE_11_15_NEW11_RETURNURL_FIX_REPORT.md`: where the issue was identified.
- `Controllers/UserController.cs`: the Register GET/POST actions and `AddTooLongError`.
- `Views/User/Register.cshtml`: how errors are rendered. `@Html.ValidationSummary(false, ...)` lists every ModelState error, so no view change was needed.

**Changed**
- `Outcome-Based-Education-OBE-system-main/OBE/Controllers/UserController.cs`. This was the only source file changed.

**Created**
- This report.

## 5. Exact fix

Inside `Register` (POST) only:

- The intermediate `return View();` statements were removed. Each failing check now sets a local `invalid` flag, which starts as `missingField`, and adds its ModelState error. A single `if (invalid) return View();` runs after the last check and before the `User` entity is built.
- A local flag is used instead of `ModelState.ErrorCount` for the same reason as OBE-10: model-binding errors, such as a blank `programId`, must not change the decision.
- Checks that depend on each other still run in sequence. Only independent checks are combined:
  - **Password length:** runs only when the password is present (`!string.IsNullOrWhiteSpace(password) && password.Length < 8`). This replaces the old `password!` null-forgiving dereference, which relied on the early return.
  - **Too-long checks (email, Arabic name, English name):** always run. `AddTooLongError` already returns `false` for null values. The email result is kept in `emailTooLong`.
  - **Email format:** runs only when the email is present and not too long (`emailUsable`). The regex therefore still only sees non-empty input of at most 255 characters, as NEW-06 required.
  - **Duplicate email:** runs only when the email passed the required, length and format checks, exactly as before.
  - **Program ID:** always runs (`programId <= 0 || !_db.Programs.Any(...)`). It does not depend on any other field.

```csharp
var invalid = missingField;
if (!string.IsNullOrWhiteSpace(password) && password.Length < MinPasswordLength) { invalid = true; /* error */ }
var emailTooLong = AddTooLongError("email", ...);
var tooLongField = emailTooLong;
tooLongField |= AddTooLongError("name_ar", ...);
tooLongField |= AddTooLongError("name_en", ...);
invalid |= tooLongField;
var emailUsable = !string.IsNullOrWhiteSpace(email) && !emailTooLong;
if (emailUsable && !EmailFormat.IsMatch(email)) { invalid = true; emailUsable = false; /* error */ }
if (emailUsable && _db.Users.Any(u => u.Email == email)) { invalid = true; /* error */ }
if (programId <= 0 || !_db.Programs.Any(p => p.Id == programId)) { invalid = true; /* error */ }
if (invalid) { return View(); }
```

Everything after this point is unchanged.

## 6. Before / after behavior

| Submission | Before | After |
|---|---|---|
| All fields valid | Account created, redirect to Login (NEW-07) | Same |
| Name missing + password too short | "Arabic name is required." only | Both messages |
| Password too short + English name too long + bad Program ID | Password message only | All three messages |
| Malformed email + bad Program ID | Email format message only | Both messages |
| Over-long email | Length message only (no format check) | Same: the format and duplicate checks are skipped for that field |
| Missing email | "Email is required." | Same: no length, format or duplicate message for email |
| Existing email + bad Program ID | "Email is already registered." only | Both messages |
| Existing email only | "Email is already registered." | Same |
| Concurrent duplicate at save time | Generic save-failed message (OBE-13) | Same |

After any failed submission, the form keeps the safe entered values (email, Program ID, names) and never re-fills the password. This is unchanged from NEW-08 and NEW-09, because the values come from ModelState, which binding fills before any check runs.

## 7. Validation rules not weakened

- **Required fields:** the same four checks and messages.
- **Password minimum length:** still 8 characters with the same message. The rule is identical for every non-blank password, and a blank password was already rejected as required.
- **Maximum lengths:** still read from `HasMaxLength` through `AddTooLongError`, unchanged.
- **Email format:** same regex, timeout, and `\z` anchor.
- **Duplicate email:** same query and message, still checked only for a well-formed email. The save-time unique-index fallback is unchanged.
- **Program ID:** same `<= 0` check and existence query, with the same message.
- **Account creation:** still happens only when every check passes. No path can now reach `new User` that could not before.
- **Password hashing (OBE-02):** unchanged.
- **Forced `AppRoles.Instructor` role (OBE-05):** unchanged.
- **Attributes, antiforgery and authorization:** the action's `[HttpPost]` and `[AllowAnonymous]` attributes, the global antiforgery and authorization filters, and the view's antiforgery token are untouched.
- **NEW-07:** the Post/Redirect/Get redirect to Login, using the TempData key, is unchanged.
- **NEW-08 / NEW-09:** preservation of entered values is unaffected. The password is never echoed back.

## 8. Remaining limitations

- **Not compiled, run or tested.** Build, tests and runtime checks are prohibited, so the change was verified only by reading the code and reviewing the diff. With `<Nullable>enable</Nullable>`, `string.IsNullOrWhiteSpace` carries `[NotNullWhen(false)]`, so `password.Length` and `EmailFormat.IsMatch(email)` need no null-forgiving operator.
- **More database lookups on invalid submissions.** The Program ID lookup now runs even when other fields fail (for example when required fields are missing). The duplicate-email lookup now runs even when the password or a name is invalid. Each is one indexed `Any()` query. The Login rate limiter (NEW-10) does not cover Register, and neither did it before.
- **Enumeration is unchanged.** Showing "Email is already registered." next to other errors reveals no more than before, because an attacker could already get that message by sending an otherwise valid form. Register email enumeration is still an open design decision and was not addressed.
- **One email message at most.** The email field still shows at most one message, because its checks remain sequential on purpose.
- **Binding errors for Program ID.** A blank or non-numeric `programId` shows the framework's binding message next to "Invalid Program ID." in the summary. This could already happen before, whenever another error occurred.
- **Still open, not addressed (one issue per phase):**
  - Register email enumeration (design decision)
  - OBE-03, OBE-08 and OBE-24 (blocked)

## 9. Checks not performed

None of the following were done in this phase:
- database connection, SQL or migrations
- tests
- `dotnet build`
- application launch or runtime/browser checks

No connection strings, secrets, credentials or User Secrets were inspected. Nothing was staged, committed or pushed, and no Git history was rewritten.

## 10. Git status

```
 M Outcome-Based-Education-OBE-system-main/OBE/Controllers/UserController.cs
?? PHASE_11_16_NEW12_REGISTER_VALIDATION_ERRORS_REPORT.md
```

- **`git diff --stat`:** 1 file, 26 insertions, 19 deletions. Every hunk is inside `Register` (POST) and is part of the NEW-12 change. No other method, view or file was touched.
- **Encoding and line endings:** the UTF-8 BOM is kept. The working copy was restored to CRLF after editing, as in earlier phases (autocrlf = true), so the diff shows only content changes.
- **Commits:** nothing is staged or committed. HEAD is still `3488818`.

Phase 11.16 is complete. Phase 11.17 has not been started.
