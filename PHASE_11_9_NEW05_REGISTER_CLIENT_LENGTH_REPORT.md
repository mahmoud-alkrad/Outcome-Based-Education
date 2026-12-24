# PHASE 11.9 — NEW-05 Registration Client-Side Max Length

Date: 2026-11-29 · Branch: `feature/database-setup`
Paths are relative to `Outcome-Based-Education-OBE-system-main/OBE/` unless they are repo-root reports.

## 1. Issue

| | |
|---|---|
| **ID** | **NEW-05** (listed as a remaining limitation in `PHASE_11_8_NEW04_REGISTER_FIELD_LENGTH_VALIDATION_REPORT.md` §8: "No client-side limit") |
| **Title** | Registration form has no client-side maximum length for Email, Arabic name and English name |
| **Severity** | **Low**: UX only. Since Phase 11.8 the server rejects over-long values with a field-specific message, so there is no data or security impact. |

## 2. Root cause

Phase 11.8 added server-side checks in `POST Register` (`AddTooLongError`), which read the limit from the EF model (`HasMaxLength(255)` for `User.Email`, `User.NameAr` and `User.NameEn` in `Models/AppDbContext.cs`). `Views/User/Register.cshtml` was left unchanged and its `email`, `name_ar` and `name_en` inputs had no `maxlength` attribute. The browser therefore let the user type any length, and the user only learned about the limit after a full round-trip to the server.

## 3. Files inspected and changed

**Inspected:**
- `PHASE_11_8_NEW04_REGISTER_FIELD_LENGTH_VALIDATION_REPORT.md`
- `Views/User/Register.cshtml`
- `Models/AppDbContext.cs` (only the `HasMaxLength` lines for the three `User` properties, to confirm the limit is 255)
- `Controllers/UserController.cs` (only a search to confirm the Phase 11.8 `AddTooLongError` checks are present; not modified)

**Changed:**

| File | Change |
|---|---|
| `Views/User/Register.cshtml` | `maxlength="255"` added to the `email`, `name_ar` and `name_en` inputs |
| `PHASE_11_9_NEW05_REGISTER_CLIENT_LENGTH_REPORT.md` (new, repo root) | This report |

## 4. Exact changes

`git diff` (3 hunks, +4 / −1; the −1 only moves the closing `>` of the `name_en` input to the new line):

```diff
@@ -384,6 +384,7 @@
                        name="email"
                        placeholder="your.email@example.com"
                        required
+                       maxlength="255"
                        autocomplete="email">
@@ -426,6 +427,7 @@
                            name="name_ar"
                            placeholder="الاسم بالعربية"
                            required
+                           maxlength="255"
                            dir="rtl">
@@ -438,7 +440,8 @@
                            id="name_en"
                            name="name_en"
                            placeholder="Name in English"
-                           required>
+                           required
+                           maxlength="255">
```

Not changed: the `password` and `programId` inputs, every validation message (both the `.validation-error` texts and the server messages), the inline validation script, the CSS, the controller, the models, authentication and antiforgery.

## 5. Before / after behavior

| Field | Before | After |
|---|---|---|
| `email` | Unlimited typing/pasting. Over 255 characters → submit → server message "Email must be at most 255 characters long." | Browser stops input at 255 characters (pasted text is truncated). The server check is still in place as the authoritative guard. |
| `name_ar` | Same as above, with "Arabic name must be at most 255 characters long." | Browser stops input at 255 characters; server check unchanged |
| `name_en` | Same as above, with "English name must be at most 255 characters long." | Browser stops input at 255 characters; server check unchanged |
| `password`, `programId` | Unchanged | Unchanged |

Notes:
- `maxlength` counts UTF-16 code units. That is the same unit as the server-side `string.Length` check and `nvarchar(255)`, so the client and server limits match, including for Arabic text.
- `maxlength` is advisory and can be bypassed, for example by crafted requests or by editing the DOM. The Phase 11.8 server-side check remains the real enforcement.
- The limit is written as a literal `255` in the view, while the server reads it from the EF model. If the column length changes later, the view must be updated as well.

## 6. Restrictions and checks not performed

In this phase none of the following were done: database connection, SQL, migrations, tests, `dotnet build`, or application launch and runtime/browser checks. The change was reviewed in the source and the diff only. No connection strings, secrets, credentials or User Secrets were inspected. Nothing was staged, committed or pushed. No Git history was rewritten. No other issue was fixed: only NEW-05 was addressed.

## 7. Git status

After the change, before this report was written:

```
 M Outcome-Based-Education-OBE-system-main/OBE/Views/User/Register.cshtml
```

With this report: the above, plus `?? PHASE_11_9_NEW05_REGISTER_CLIENT_LENGTH_REPORT.md`. Both are unstaged and uncommitted.

Git prints the notice "LF will be replaced by CRLF the next time Git touches it" for `Register.cshtml`. The diff is still limited to the 3 hunks above, so the edit did not cause whole-file line-ending churn.
