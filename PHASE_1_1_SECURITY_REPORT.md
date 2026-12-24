# PHASE 1.1 — Security Follow-up Report

Date: 2026-11-28 · Follow-up to `PHASE_1_SECURITY_REPORT.md` (that report was not modified).
Paths are relative to `Outcome-Based-Education-OBE-system-main/OBE/`.

## 1. Summary

| # | Issue | Status |
|---|---|---|
| 1 | Logout did not sign out (OBE-18) | **Fixed.** POST-only `Logout` with an antiforgery check; calls `SignOutAsync` and clears the session; the layout button now submits a POST form |
| 2 | Inactive users could log in (OBE-04) | **Fixed.** `is_active = 0` is rejected with the same generic login error |
| 3 | Register returned 500 for a null/empty password (OBE-10) | **Fixed.** Required-field check runs first (null/empty/whitespace); errors are shown in the view |
| 4 | Login/Register errors not displayed | **Fixed.** A validation summary is added to both forms |
| 5 | Admin role management UI | **No UI built.** No user-management page exists. `POST /User/SetRole` stays Admin-only and now also blocks an admin from changing their own role |

No packages added. Cookie auth, roles and policies are unchanged.

## 2. Changes by file

| File | Change |
|---|---|
| `Controllers/UserController.cs` | **Register:** the `IsNullOrWhiteSpace` check on all fields runs before `password.Length`. Failures return `View()` with ModelState errors instead of `BadRequest` text or a 500, using the same messages and the same 6-character minimum. The order is required fields → length → duplicate email. Success is unchanged (`200 "User registered successfully."`). **Login:** `user.IsActive == false` is added to the existing invalid-credentials condition. It is checked before `Verify`, so an inactive legacy plaintext row is not re-hashed. `NULL` counts as active (the DB default is 1). **New `[HttpPost][AllowAnonymous][ValidateAntiForgeryToken] Logout()`:** `SignOutAsync(cookie scheme)`, `Session.Clear()`, redirect to Login. **SetRole:** returns 400 if `userId` is the caller's own `NameIdentifier` |
| `Views/Shared/_Layout.cshtml` | The `<a asp-action="Login"><button>` wrapper is replaced by `<form id="logoutForm" method="post" action="/User/Logout">` with `@Html.AntiForgeryToken()` and the same button (`type="button"`, same class and contents). `logout()` keeps the `confirm()` and then submits the form (the GET navigation and `alert` are removed) |
| `Views/User/Login.cshtml`, `Views/User/Register.cshtml` | `@Html.ValidationSummary(false, "", new { role = "alert" })` inside the form. Small CSS: hidden when there are no errors, `var(--accent)` colour when there are. Layout and markup are otherwise unchanged |

`is_active` mapping checked: `User.IsActive` (`bool?`) → column `users.is_active`, `HasDefaultValue(true)`, in `AppDbContext`.

## 3. Build
`dotnet build` (scratch copy of the project, so tracked `bin/obj` are not touched): **succeeded, 0 errors, 11 warnings.** These are the same pre-existing CS8602 warnings as Phase 1. No new warnings.

## 4. Tests: **107/107 passed** (executed)
This is the Phase 1 `WebApplicationFactory` harness (real pipeline, controllers and Razor views) with **EF Core InMemory in place of SQL Server**. It lives in the session scratchpad and is not added to the repo. All 73 Phase 1 checks still pass. There are 34 new checks:

- **Logout:** the layout renders a POST form with a token, and the old GET navigation is gone. `GET /User/Logout` → 404 and the user is still signed in. POST without a token → 400 and the user is still signed in. POST with a token → 302 to the Login page, and `OBE.Auth` is expired (`expires=1970`). After logout, a protected page → 302 to login and a protected POST → 401.
- **Inactive:** an inactive user with a hashed password and an inactive user with a legacy plaintext password are both rejected with the correct password: no auth cookie, and the same generic message as a wrong password. Both rows are unchanged: the password is not re-hashed, and role and `is_active` are kept. `is_active = NULL` can still log in.
- **Register:** a missing, empty or whitespace password → 200 view with "please enter All fileds" (no 500). A short password shows the length error. A missing email or duplicate email shows the error. Invalid attempts create no users. The password is not echoed in the response. A valid registration is unchanged (200 and Instructor).
- **Login errors:** a wrong password or unknown email renders the generic error in the summary. A plain GET renders no error.
- **SetRole:** an admin changing their own role → 400 and the role is unchanged. An admin changing another user's role → 200. An Instructor → 403 (Phase 1 check, still passing).

## 5. Remaining issues / limitations
- **Stateless cookie:** logout deletes the browser's cookie, but a copy of the cookie captured before logout still works until it expires (30 min, sliding). The test shows a replay → 200. Server-side revocation would need a security stamp or session store, which is an architecture change and out of scope.
- **Deactivating a signed-in user** does not end their current session. They keep access until the cookie expires (same root cause).
- **No role-management UI:** use `POST /User/SetRole` (`userId`, `role` = `Admin`/`Instructor`, `RequestVerificationToken` header) as an Admin, or update `users.role` in the DB.
- Pre-existing, unchanged: the client-side password rule is 8 characters but the server rule is 6. "Email is already registered." allows email enumeration. Register success still returns a plain-text page. Entered field values are not kept after a validation error. Instructors still see admin-only buttons.

## 6. Not tested
- Anything against the **real SQL Server** (none is available on this machine). `is_active` behaviour on real rows has not been verified.
- **Clicking Logout in a real browser** (the `confirm()` and form submit). The equivalent HTTP POST was tested.
- Visual check of the validation summary styling.

## 7. Manual steps
1. In a browser: log in, click Logout, confirm, then check that the Back button or a direct URL goes to Login.
2. Submit Register with a bad password or a duplicate email, and a wrong login, and check that the red messages look right.
3. All Phase 1 manual steps still apply, especially rotating the leaked `sa` password.
