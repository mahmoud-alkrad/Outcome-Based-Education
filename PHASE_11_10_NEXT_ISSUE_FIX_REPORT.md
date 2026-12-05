# PHASE 11.10 — NEW-06 Registration Server-Side Email Format Validation

Date: 2026-11-29 · Branch: `feature/database-setup`
Paths are relative to `Outcome-Based-Education-OBE-system-main/OBE/` unless they are repo-root reports.

## 1. Issue

| | |
|---|---|
| **ID** | **NEW-06** (found during source inspection; listed in `PHASE_11_8_NEW04_REGISTER_FIELD_LENGTH_VALIDATION_REPORT.md` §8 as "email format is only checked client-side") |
| **Title** | `POST /User/Register` accepts any non-empty text as an email address. The format is checked only in the browser. |
| **Severity** | **Medium**: validation / data integrity. It is not exploitable for privilege escalation: the role is still `Instructor`, and authorization is unchanged. |
| **Location** | `Controllers/UserController.cs`, `Register(string email, ...)` |

## 2. Root cause

The format rule existed only in the Register view's script (`isValidEmail()` in `Views/User/Register.cshtml`: `/^[^\s@]+@[^\s@]+\.[^\s@]+$/`) and in the browser's `type="email"` check. The server action checked only that `email` was present (`IsNullOrWhiteSpace`), not too long (NEW-04), and not already registered. Anything that bypasses the page script was accepted and stored in `users.email`: a crafted POST (the antiforgery token is easy to get from the public Register page), disabled JavaScript, or a DOM edit. Examples are `abc`, `a b@c.d` and `x@y`. Email is the login identifier (`Login` looks the user up by email), so such a row is a malformed account identity.

## 3. Why this issue was selected

- **Already fixed, so excluded:**
  - NEW-01: cookie revalidation (Phase 11.5)
  - NEW-02: course program change (Phase 11.6)
  - NEW-03: CLO cross-program move (Phase 11.7)
  - NEW-04: server-side field lengths (Phase 11.8)
  - NEW-05: client `maxlength` (Phase 11.9)
  - All `PROJECT_AUDIT.md` issues that can be fixed in code (Phases 11.2–11.4 verification tables)
- **Blocked by this phase's restrictions:**
  - OBE-03: Git history rewrite / force-push
  - OBE-08: legacy data needs database inspection
  - OBE-24: `getdate()` defaults need a migration
  - Phase 1.1 / 11.5 §8: full revocation of a replayed cookie needs a schema change (security stamp)
- **Remaining source-only candidates** (Phase 11.8 §8), ranked:
  1. **Email format only checked client-side.** This is a server-side validation gap that lets malformed data reach the database. **Selected.**
  2. "Email is already registered." allows enumeration. This is inherent to any open registration form, and the fix is a design decision (generic message or email confirmation), not a defect fix. Lower priority.
  3. Entered values are not kept after a validation error. UX only.
  4. A successful registration returns a plain-text `200`. UX only.
  5. Error ordering between the password and length messages. UX only.
- The fix is code-only, one guard in one action, with no schema, migration or dependency change.

## 4. Files inspected and changed

**Inspected:**
- Reports: `PROJECT_AUDIT.md`, `PHASE_11_2` … `PHASE_11_9` reports, `PHASE_7_FINAL_CLEANUP_REPORT.md`
- `Controllers/UserController.cs` (whole file)
- `Views/User/Register.cshtml`:
  - the email input
  - `@Html.ValidationSummary`
  - `validateInput()` / `isValidEmail()`
- Grep over `*.cs`, excluding `bin`, `obj` and `Migrations`, for `EmailAddress|MailAddress|IsValidEmail|Regex`. No existing server-side email validator was found.

**Changed:**

| File | Change |
|---|---|
| `Controllers/UserController.cs` | +13 lines: `using System.Text.RegularExpressions;`, a static `EmailFormat` regex, and one format guard in `POST Register` |
| `PHASE_11_10_NEXT_ISSUE_FIX_REPORT.md` (new, repo root) | This report |

## 5. Exact fix

```diff
 using System.Security.Claims;
+using System.Text.RegularExpressions;
 ...
         private const int MinPasswordLength = 8;
+        // NEW-06: server-side copy of the Register view's isValidEmail() pattern (local@domain.tld, no spaces).
+        // \z instead of $: in .NET, $ also matches before a trailing "\n", which the JavaScript pattern rejects.
+        private static readonly Regex EmailFormat = new Regex(@"^[^\s@]+@[^\s@]+\.[^\s@]+\z",
+            RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(250));
 ...
             if (tooLongField)
             {
                 return View();
             }
+            // NEW-06: the email format was only checked by the Register view's script, ...
+            if (!EmailFormat.IsMatch(email))
+            {
+                ModelState.AddModelError("email", "Please enter a valid email address.");
+                return View();
+            }
             if (_db.Users.Any(u => u.Email == email))
```

**Design notes:**
- **Same rule as the client.** The pattern matches the view's `isValidEmail()`, so every address the page accepts is also accepted by the server, and no legitimate user sees a new rejection. `$` was replaced by `\z`. In .NET, `$` also matches before a final `\n`, so `"a@b.c\n"` would have passed. The JavaScript `$` (without the `m` flag) does not allow that.
- **Placement.** The guard runs after the required-field, password and length checks, and before the duplicate-email query. Malformed input never reaches the database, and the regex never sees more than 255 characters. The pattern has no nested quantifiers. The 250 ms timeout is a defensive bound only.
- **Message.** The message is the same English text as the view's inline hint ("Please enter a valid email address"). It is shown through the existing `@Html.ValidationSummary`.
- **Not changed:**
  - the value is not trimmed or normalized
  - the other validation messages and their order
  - the Login action
  - the view, models, authentication and antiforgery

## 6. Behavior before / after

| Posted `email` | Before | After |
|---|---|---|
| `user@example.com` | Registered | Registered (unchanged) |
| `abc`, `x@y`, `a b@c.d`, `@b.c`, `a@@b.c` | **Stored as the account email** | Rejected with "Please enter a valid email address.", nothing saved |
| `"a@b.c\n"` (trailing newline, crafted request) | Stored | Rejected |
| Missing / whitespace / over 255 chars | Existing messages | Unchanged (these checks run first) |
| Valid but already registered | "Email is already registered." | Unchanged |

## 7. Limitations and remaining risks

- **Not compiled, run or tested**, because build, tests and runtime checks are prohibited. The change was verified only by reading the code and reviewing the diff.
  - `Regex(string, RegexOptions, TimeSpan)` and `IsMatch(string)` are standard .NET APIs.
  - `email` is a non-nullable `string` parameter and is proven non-whitespace before this point, so there is no nullable warning.
- **The rule is deliberately loose**, like the client's. It does not validate RFC 5322 or check that the domain exists. A stricter rule would reject addresses the page currently accepts and would need the view changed as well.
- **Legacy rows.** Accounts already registered with a malformed email are not detected or repaired. That would need database inspection, which is forbidden. Login is unaffected, because Login does not apply the format rule.
- **The pattern is duplicated** in the view and the controller, so a future change must update both. The same applies to the `minlength=8` / `MinPasswordLength` and `maxlength=255` pairs.
- **Still open, not addressed (one issue per phase):**
  - email enumeration message
  - entered values not kept after an error
  - plain-text `200` on success
  - password/length error ordering
  - OBE-03, OBE-08 and OBE-24 (blocked)

## 8. Checks not performed due to restrictions

None of the following were done in this phase:
- database connection, SQL or migrations
- tests
- `dotnet build`
- application launch or runtime/browser checks

No connection strings, secrets, credentials or User Secrets were inspected. Nothing was staged, committed or pushed, and no Git history was rewritten. Only NEW-06 was addressed.

## 9. Git status

```
 M Outcome-Based-Education-OBE-system-main/OBE/Controllers/UserController.cs
?? PHASE_11_10_NEXT_ISSUE_FIX_REPORT.md
```

Both are unstaged and uncommitted. Git prints "LF will be replaced by CRLF the next time Git touches it" for `UserController.cs`. The diff is still 3 hunks (+13 lines, no deletions), so there is no whole-file line-ending churn. The file's UTF-8 BOM is preserved.
