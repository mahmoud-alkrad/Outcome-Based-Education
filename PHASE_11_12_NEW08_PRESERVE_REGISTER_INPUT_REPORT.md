# Phase 11.12 — NEW-08 Preserve Registration Input on Validation Errors

## Issue
- **ID:** NEW-08
- **Title:** Entered registration values are lost when server-side validation fails
- **Severity:** Low (usability). No security or data-integrity impact. Users had to re-type every field after any server-side error.

## Root cause
`UserController.Register` (POST) binds `email`, `password`, `programId`, `name_ar` and `name_en` as separate action parameters. On every validation failure it calls `return View();` with no model. The inputs in `Views/User/Register.cshtml` are plain HTML `<input>` elements with no `value` attribute, so the re-rendered form was always empty. The error messages appeared, but every value the user had typed was gone.

## Files inspected
- `OBE/Controllers/UserController.cs`: Register GET/POST and the validation flow (not changed)
- `OBE/Views/User/Register.cshtml`: registration form (changed)
- `OBE/OBE.csproj`: only to confirm `<Nullable>enable</Nullable>` for the `string?` helper

## Files changed
- `OBE/Views/User/Register.cshtml` (13 insertions, 4 deletions)

## Exact fix
MVC model binding already stores each submitted form value in `ModelState` (`ModelStateEntry.AttemptedValue`), keyed by the parameter name. The view now reads the safe fields back from there:

```cshtml
@{
    Layout = null;
    // NEW-08: ... The password is deliberately never read here and never echoed.
    Func<string, string?> attemptedValue = key =>
        ViewData.ModelState.TryGetValue(key, out var entry) ? entry?.AttemptedValue : null;
}
```

A `value` attribute was added to four inputs only:

| Input | Added attribute |
|---|---|
| `email` | `value="@attemptedValue("email")"` |
| `programId` | `value="@attemptedValue("programId")"` |
| `name_ar` | `value="@attemptedValue("name_ar")"` |
| `name_en` | `value="@attemptedValue("name_en")"` |

The `password` input was **not** changed and has no `value` attribute.

The controller does not need to change. Every existing `return View();` path now preserves input automatically, because ModelState is populated during binding, before any validation runs.

## Before / after behavior
| Scenario | Before | After |
|---|---|---|
| GET `/User/Register` | Empty form | Empty form. ModelState is empty, the helper returns `null`, and Razor omits the `value` attribute. |
| POST fails (missing field, short password, too long, bad email format, duplicate email, invalid program, save failure) | Error shown, all fields empty | Error shown. Email, Program ID, Arabic name and English name are refilled with what the user submitted. The password field is empty. |
| POST succeeds | Redirect to Login (NEW-07) | Unchanged |

Values are echoed exactly as submitted, without trimming, so the user sees and can correct what was actually rejected. For example, an over-long name is shown in full. The browser `maxlength` stops new typing past the limit, but it does not cut down a value that is already present.

## Security considerations
- **Password is never preserved.** The view never looks up the `password` ModelState key, and the password input has no `value` attribute. After any failure the password must be typed again. The controller still never echoes or logs it.
- **XSS:** Values are written through Razor `@` expressions inside attribute values, and Razor HTML-encodes them. A submitted `"><script>` is rendered as inert text inside the attribute.
- **No new data exposure:** Only values the same client just sent are echoed back. Nothing is read from the database, and nothing else (such as whether an account exists) is revealed beyond the messages that were already shown.
- **Unchanged:** All validation rules (OBE-10, OBE-13, NEW-04, NEW-06), password hashing (OBE-02), forced Instructor role (OBE-05), the antiforgery token, `[AllowAnonymous]`/authorization attributes, the client-side script, `maxlength`/`minlength`, and the NEW-07 success redirect.

## Restrictions honored / checks not performed
- No database connection, SQL, or migrations
- No tests written or run
- No `dotnet build`, and the application was not launched. The Razor change has not been compiled or tried in a browser.
- No secrets, credentials, connection strings, or User Secrets were inspected
- Nothing staged, committed, or pushed, and Git history was not rewritten
- No other issues fixed and no unrelated refactoring

## Diff review
The `git diff` contains only the NEW-08 change in `Register.cshtml`: the helper in the top `@{ }` block and four `value` attributes. Line endings are still consistent CRLF.

## Git status
```
 M Outcome-Based-Education-OBE-system-main/OBE/Views/User/Register.cshtml
?? PHASE_11_12_NEW08_PRESERVE_REGISTER_INPUT_REPORT.md
```
(This report was first saved in the inner project folder by mistake. It was moved to the repository root, next to the other phase reports, at the start of Phase 11.13.)
Branch: `feature/database-setup`. Nothing is staged or committed.

Phase 11.12 is complete. Phase 11.13 has not been started.
