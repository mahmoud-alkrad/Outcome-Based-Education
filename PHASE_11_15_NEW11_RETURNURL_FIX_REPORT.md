# Phase 11.15 — NEW-11: Restore ReturnUrl After Login

## 1. Issue

- **ID:** NEW-11
- **Title:** Login ignores `ReturnUrl` and always redirects to `GetProgram`
- **Severity:** Low (usability). There is no security impact as the code stands, but the fix touches redirect handling, so it has to avoid creating an open redirect.

## 2. Root cause

- Cookie authentication (`Program.cs`) sets `LoginPath = "/User/Login"`. When an anonymous GET hits an `[Authorize]` page (or a session expires), the middleware redirects to `/User/Login?ReturnUrl=<original path>`.
- `UserController.Login()` (GET) took no parameters, so that value was dropped.
- `Login.cshtml` posts to the fixed `/User/Login` with no field that carries the value.
- `Login(email, password)` (POST) ended with an unconditional `RedirectToAction("GetProgram","Program")`.
- After logging in, the user always landed on the Programs page instead of the page they asked for.

## 3. Why selected

- Phase 11.14 confirmed NEW-11 and listed it as the next open source-only candidate.
- The other candidates were not chosen:
  - **Register email enumeration:** needs a design decision.
  - **Register error ordering:** cosmetic.
  - **OBE-03 / OBE-08 / OBE-24:** blocked. They need Git history rewriting, database access or migrations, which this phase prohibits.
- This phase confirmed that NEW-11 was still present in the current source before changing anything (see §2).

## 4. Files inspected / changed

**Inspected:**
- `PROJECT_AUDIT.md`: searched for NEW-11 and `ReturnUrl`.
- `PHASE_11_14_NEXT_ISSUE_FIX_REPORT.md`, where NEW-11 is first described.
- `OBE/Program.cs`:
  - lines 28–80 only: the MVC filters (global `AutoValidateAntiforgeryTokenAttribute`), the antiforgery options and the cookie authentication options/events
  - the NEW-10 rate-limiter lines
  - connection-string lines were not read
- `OBE/Controllers/UserController.cs`: usings, Login GET/POST, Logout
- `OBE/Views/User/Login.cshtml`: the whole file
- `OBE/OBE.csproj`: the `Nullable` setting only (it is `enable`, so `string?` is valid)

**Changed:**
- `Outcome-Based-Education-OBE-system-main/OBE/Controllers/UserController.cs` (+15 / −2)
- `Outcome-Based-Education-OBE-system-main/OBE/Views/User/Login.cshtml` (+5)

## 5. Exact implementation

`UserController.cs`, Login GET:
```csharp
public IActionResult Login(string? returnUrl)
{
    // NEW-11: the cookie middleware sends ?ReturnUrl=... here; keep it (local URLs only) for the form.
    ViewData[ReturnUrlViewDataKey] = Url.IsLocalUrl(returnUrl) ? returnUrl : null;
    return View();
}
// NEW-11: ViewData key read by Views/User/Login.cshtml to round-trip the (already validated) return URL.
public const string ReturnUrlViewDataKey = "ReturnUrl";
```

`UserController.cs`, Login POST. The signature and the start of the method:
```csharp
public async Task<IActionResult> Login (string email , string password, string? returnUrl)
{
    // NEW-11: only a local URL is ever kept or followed (Url.IsLocalUrl rejects absolute, "//host" and "/\host").
    var safeReturnUrl = Url.IsLocalUrl(returnUrl) ? returnUrl : null;
    ViewData[ReturnUrlViewDataKey] = safeReturnUrl;
    ... (unchanged lookup / IsActive / Verify / failure path / claims / SignInAsync)
```
The end of the method, after `SignInAsync`:
```csharp
    // NEW-11: return to the page that required login; LocalRedirect re-checks locality and throws otherwise.
    if (safeReturnUrl != null)
    {
        return LocalRedirect(safeReturnUrl);
    }
    return RedirectToAction("GetProgram","Program");
```

`Login.cshtml`, inside the form right after `@Html.AntiForgeryToken()`:
```cshtml
@* NEW-11: carries the local return URL (validated by UserController.Login) through the POST. *@
@if (ViewData[OBE.Controllers.UserController.ReturnUrlViewDataKey] is string returnUrl)
{
    <input type="hidden" name="returnUrl" value="@returnUrl" />
}
```

**Notes:**
- Model binding is case-insensitive, so the middleware's `ReturnUrl` query key binds to `returnUrl`.
- On a failed login, the POST has already set `ViewData`, so the re-rendered form still carries the value. A user who mistypes the password once is not sent back to the default page.

## 6. Before / after behavior

| Scenario | Before | After |
|---|---|---|
| Anonymous GET to a protected page, then successful login | Redirect to `/Program/GetProgram` | Redirect to the originally requested local URL, including its query string |
| Same, but the first attempt fails and the second succeeds | Redirect to `GetProgram` | The return URL survives the failed attempt; redirect to the requested URL |
| Direct visit to `/User/Login` (no `ReturnUrl`) | `GetProgram` | `GetProgram` (unchanged); no hidden field is rendered |
| Login after Register (NEW-07 redirect) | `GetProgram` | `GetProgram` (unchanged) |
| `ReturnUrl` is external or malformed (`https://evil.example`, `//evil.example`, `/\evil.example`, `javascript:...`) | `GetProgram` | Discarded on GET and again on POST; `GetProgram` (unchanged) |
| Failed login | Generic error, email refilled | Unchanged (same error, same NEW-09 refill) |
| More than 10 POSTs per minute from one IP | 429 | Unchanged (the NEW-10 limiter runs before the action) |

## 7. Security validation (open-redirect prevention)

- **Validated at every entry point.** The value is checked with `IUrlHelper.IsLocalUrl` both when it arrives on the GET and again on the POST. The POST check matters because an attacker can post a forged `returnUrl` without going through the GET. `IsLocalUrl` accepts only:
  - paths starting with a single `/` and not followed by `/` or `\`
  - app-relative paths starting with `~/`

  It rejects absolute URLs, protocol-relative `//host`, `/\host` and empty values.
- **Second check when redirecting.** The redirect uses `LocalRedirect(...)`, not `Redirect(...)`. `LocalRedirectResult` checks locality again and throws rather than redirect to a non-local URL, so the redirect cannot be external even if the earlier check were bypassed.
- **No reflected XSS.** The hidden field value is written with Razor `@returnUrl`, which HTML-attribute-encodes it, and only values that already passed `IsLocalUrl` are rendered.
- **Nothing else changed:**
  - **Antiforgery:** the global `AutoValidateAntiforgeryTokenAttribute` and the form's `@Html.AntiForgeryToken()` are untouched. The hidden field is an ordinary form field covered by the same token check.
  - **Rate limiting:** `[EnableRateLimiting(LoginRateLimitPolicy)]` (NEW-10) is untouched.
  - **Login checks and claims:** the user lookup, the `IsActive` rejection (OBE-04), password verification with legacy re-hash (OBE-02), the generic error message, the claims list (OBE-01), `SignInAsync` and the cookie options are unchanged.
  - **Cookie events:** `OnRedirectToLogin` (401 for non-GET) and `OnRedirectToAccessDenied` (403) are unchanged. Only GET requests are ever redirected to Login with a `ReturnUrl`, so the user is always returned to a GET URL.
- **Authorization still applies.** A local return URL the user is not authorized for still goes through normal authorization after the redirect and receives a 403. The redirect grants no access.

## 8. Remaining limitations

- **Not compiled, run or tested.** Build, tests and runtime checks are prohibited, so the change was verified only by reading the code and reviewing the diff. `Url.IsLocalUrl` and `LocalRedirect` are standard `Controller` / `IUrlHelper` APIs. `string?` is valid because `<Nullable>enable</Nullable>` is set.
- **Return links into other apps are dropped.** If the app is ever hosted under a path base, `IsLocalUrl` still accepts paths within the same host. Links pointing to other apps on the same host are dropped by design.
- **Non-page URLs are followed.** A local URL that is not a page (for example a POST-only action) is still followed after login and returns its normal 404/405. It is harmless and cannot be external.
- **Register link drops the URL.** The "Register Here" link does not forward `ReturnUrl`. After Register, the user returns to Login without it and lands on `GetProgram`, the existing behavior. Changing this would be scope creep.
- **Still open, not addressed (one issue per phase):**
  - Register email enumeration (design decision)
  - Register error ordering (cosmetic)
  - OBE-03, OBE-08 and OBE-24 (blocked)

## 9. Checks not performed

None of the following were done in this phase:
- database connection, SQL or migrations
- tests
- `dotnet build`
- application launch or runtime/browser checks

No connection strings, secrets, credentials or User Secrets were inspected. Nothing was staged, committed or pushed, and no Git history was rewritten. Only NEW-11 was fixed.

## 10. Git status

```
 M Outcome-Based-Education-OBE-system-main/OBE/Controllers/UserController.cs
 M Outcome-Based-Education-OBE-system-main/OBE/Views/User/Login.cshtml
?? PHASE_11_15_NEW11_RETURNURL_FIX_REPORT.md
```

- `git diff --stat`: 2 files, 20 insertions, 2 deletions. Every hunk is part of the NEW-11 change.
- **Line endings:** after editing, the working copies were briefly LF-only. They were restored to uniform CRLF, matching what Phase 11.14 recorded. The UTF-8 BOM is kept, and `Login.cshtml` still has no trailing newline, as in HEAD. Git's diff shows only content changes (autocrlf = true).
- Nothing is staged or committed. HEAD is still `8bc537c`.

Phase 11.15 is complete. Phase 11.16 has not been started.
