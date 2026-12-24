# Phase G-04 — Runtime & Browser Verification Report

Date: 2026-11-30 · Repository: `C:\Users\User\Downloads\Outcome-Based-Education-OBE-system-main`

## Overall status: **PARTIAL**

**What passed:**
- The application starts with the existing configuration and connects to its database.
- Every anonymous page renders with **no HTTP 500, no Razor error and no browser console error**.
- All protected routes correctly redirect to Login.

**What was blocked:**
- Every signed-in page (Programs, PLOs, College Goals, Courses, CLOs) and role-based navigation.
- These need a login with an existing account. Credentials were not available, and creating a user was prohibited.

---

## 1. Branch and Git status

- **Branch:** `feature/database-setup` @ `9d440f9`, 3 commits ahead of `origin/feature/database-setup`
- **Code under test:** the merged HEAD plus the uncommitted 3-line compile fix from `COMPILE_ERROR_FIX_REPORT.md`
- **Git status was identical before and after this phase:**

```
## feature/database-setup...origin/feature/database-setup [ahead 3]
 m .claude/worktrees/phase-11-17
 M .claude/worktrees/phase-11-18
 M Outcome-Based-Education-OBE-system-main/OBE/Controllers/UserController.cs
?? COMPILE_ERROR_FIX_REPORT.md
?? CONSOLIDATION_AND_VERIFICATION_REPORT.md
?? GIT_CONSOLIDATION_INVENTORY_REPORT.md
```

(Plus this report.) Nothing was staged, committed, pushed or merged. No application code was changed.

## 2. Startup

| Item | Result |
|---|---|
| Configuration | Existing `https` launch profile (`Properties/launchSettings.json`): `ASPNETCORE_ENVIRONMENT=Development`, `https://localhost:7051` and `http://localhost:5199`. The connection string comes from the existing configuration (User Secrets in Development), loaded by the app. **It was not read, printed or changed** |
| Only override | `Security__MigrateLegacyPasswordsOnStartup=false`. It is already the code default; it was forced off so the optional startup password migration (the only startup path that writes to the DB) could not run. No connection or database setting was changed |
| **Startup succeeded?** | **Yes**: "Now listening on: https://localhost:7051", "…http://localhost:5199", "Application started", "Hosting environment: Development" |
| Startup errors | **None** |
| Warnings | 1: `KestrelServer[8]` "The ASP.NET Core developer certificate is not trusted." This is environmental only; `dotnet dev-certs https --trust` fixes it |
| Log totals (whole run) | 17 lines, **0** `fail:`/`crit:`/exception entries |

## 3. Database dependency

- **Startup needs only a configured connection string.** It does not open a connection, because the migration flag is off.
- **No anonymous GET page queries the database.** Login, Register and Error render without it. Register's "Program ID" is a plain number input, not a database-filled list.
- **Connectivity check, read-only:** exactly **one** failed-login POST was sent, with a non-existent address (`g04-verify-nonexistent@example.invalid`).
  - The source shows that a failed login only runs `SELECT … WHERE email = …`.
  - It writes nothing: the hash re-save happens only on a *successful* verify.
  - Result: **200**, the generic error message, and no exception in the log. This means the configured database was **reachable and answered the query**.
- **No other request touched the database.** There were no writes, migrations, SQL or record changes.

## 4. Pages and routes inspected

All requests were anonymous, over HTTPS, using `curl` for status codes and headless Chrome for rendering.

| Route | Status | Result |
|---|---|---|
| `/` | 200 | Login page (default route `{controller=User}/{action=Login}`) |
| `/User/Login` | 200 | Renders correctly (screenshot reviewed) |
| `/User/Login?ReturnUrl=%2FCourseGoal%2FGetCourseGoals` | 200 | Hidden `returnUrl` = `/CourseGoal/GetCourseGoals` (NEW-11) |
| `/User/Register` | 200 | Renders correctly: Email, Password ("Minimum 8 characters"), Program ID, Arabic name (RTL), English name; 3 × `maxlength="255"` (NEW-05) |
| `POST /User/Login` (one failed attempt, read-only) | 200 | "Email and password is not true"; email kept in the field (NEW-09); `returnUrl` kept (NEW-11) |
| `/Home/Error` | 200 | Generic error page inside the layout. No exception details (none occurred) |
| `/Home/Index`, `/Home/Privacy` | 302 | → `/User/Login?ReturnUrl=…` |
| `/Program/GetProgram` | 302 | → Login (OBE-01) |
| `/ProgramGoal/GetProgramGoals` | 302 | → Login |
| `/CollegeGoal/GetAllCollage` | 302 | → Login |
| `/Course/GetAllCourse` | 302 | → Login |
| `/CourseGoal/GetCourseGoals` | 302 | → Login |
| `/User/Logout` (GET) | 405 | Correct: Logout is POST-only (OBE-18) |
| `/Nope/Missing` | 404 | Correct |
| `http://localhost:5199/User/Login` | 307 | → `https://localhost:7051/User/Login` (HTTPS redirection) |

## 5. Browser console findings

- **Method:** headless Chrome 
  - **Command:** `chrome.exe --headless=new --enable-logging=stderr --v=0 --virtual-time-budget=6000 --screenshot … --dump-dom`
  - **Profile:** a temporary, isolated profile in the session scratchpad. Your Chrome profile was not used.
  - **Certificate:** `--ignore-certificate-errors`, because the dev certificate is untrusted.
- **Control test:**
  - A local page that calls `console.error(...)` and an undefined function was captured correctly. It produced `CONSOLE: "G04-CONTROL-ERROR"` and `Uncaught ReferenceError`.
  - This proves the capture works.
- **Results:**

| Page | Console messages | JS errors | Rendered |
|---|---|---|---|
| `/User/Login` | 0 | 0 | ✅ DOM 12.1 KB, screenshot reviewed |
| `/User/Register` | 0 | 0 | ✅ DOM 15.5 KB, screenshot reviewed |
| `/User/Login?ReturnUrl=…` | 0 | 0 | ✅ DOM 12.2 KB |
| `/Home/Error` | 0 | 0 | ✅ DOM 19.2 KB, screenshot reviewed |

## 6. HTTP errors

- **No HTTP 500** on any request.
- The only non-2xx responses were expected ones:
  - 302 to Login on protected routes
  - 405 for GET Logout
  - 404 for an unknown route
  - 307 from HTTP to HTTPS
- **No Razor rendering errors.** All views compiled at build time, and every rendered page is complete.

## 7. Navigation findings

- **Links and assets** were extracted from the Login, Register and Error pages (every `href`, `src` and `action`), and each local one was requested.
  - `/User/Login` 200, `/User/Register` 200
  - the 5 section links (Programs, PLOs, College Goals, Courses, CLOs) each 302 to Login
  - `/User/Logout` (a form target) 405 on GET, as designed
  - **No broken local links.**
- **External assets:** only Google Fonts (`fonts.googleapis.com`, `fonts.gstatic.com`), not tested. The pages reference no local CSS, JS or image files.
- **Cross-links:** Login → "Register Here" → `/User/Register`.
- **Observations on the layout, which anonymous users can see through `/Home/Error` (no data is exposed):**
  1. The full sidebar (all 5 sections) and a **Logout** button are shown to anonymous visitors on the error page. The links only lead to Login, so this is cosmetic.
  2. **"PLOs" is always highlighted as active**, even on the Error page. This is the existing open item **U-02**.
  3. The placeholder card "This is the main content area. You can replace this…" is shown. This is the existing open item **U-03**.
  4. The error page shows ASP.NET's stock "Development Mode" explanation text. It is static template text, not exception detail.
  5. Register asks for a free-text **"Program ID"** number instead of a program list. This is a usability observation only. It is not a regression and was not changed.

None of these is a verification blocker, so no code fix was needed.

## 8. Screens and pages that could not be verified

| Not verified | Reason |
|---|---|
| Programs, PLOs, College Goals, Courses, CLOs pages (including the CLO fixes NEW-14 to NEW-17) | They need a signed-in user. No credentials were available, and creating a user is prohibited |
| Role-based navigation (Admin vs Instructor buttons and policies), `SetRole` | Same reason |
| Successful login, Logout POST, ReturnUrl redirect after login, claims re-validation (NEW-01) | They need valid credentials. A successful login can also **write** (password hash upgrade), so it is not safe under these rules |
| Registration success (NEW-07), duplicate-email path, any create/edit/delete | They would create or modify persistent records. Prohibited |
| Interactive client-side behavior (Register JS validation on submit, modals, filters) | Headless Chrome was used in render-only mode, with no clicking or typing. No interactive browser automation tool was available in this session |
| Real-browser layout across sizes | Only checked at 1366×900 |

**To finish verifying the signed-in pages**, one of these is needed:
- you sign in yourself and spot-check the five section pages, or
- you provide a test account on a **test** database and allow the login.

## 9. Exact commands used

```sh
# state
git branch --show-current; git rev-parse --short HEAD; git status --short --branch

# start (background), in Outcome-Based-Education-OBE-system-main/OBE
export Security__MigrateLegacyPasswordsOnStartup=false
dotnet run --no-build --launch-profile https          # build from COMPILE_ERROR_FIX_REPORT.md

# routes
curl -sk -o <file> -D <headers> -w "%{http_code}" https://localhost:7051<route>     # each route in §4
curl -s -o /dev/null -w '%{http_code} %{redirect_url}' http://localhost:5199/User/Login

# one read-only failed login (antiforgery token from the GET page, cookie jar)
curl -sk -b jar -X POST --data-urlencode "__RequestVerificationToken=<token>" \
     --data-urlencode "email=g04-verify-nonexistent@example.invalid" \
     -d "password=NotARealPassword1&returnUrl=%2FCourseGoal%2FGetCourseGoals" https://localhost:7051/User/Login

# links: href/src/action extracted with grep from the 3 pages; each local URL requested with curl

# browser (isolated profile in the scratchpad)
chrome.exe --headless=new --disable-gpu --no-first-run --user-data-dir=<scratch>\chrome-prof \
  --ignore-certificate-errors --enable-logging=stderr --v=0 --virtual-time-budget=6000 \
  --window-size=1366,900 --screenshot=<scratch>\shot_<page>.png https://localhost:7051/<page>
chrome.exe --headless=new … --dump-dom https://localhost:7051/<page>
# control test: same flags on a local page containing console.error() + an undefined call

# stop: background task stopped; log scanned for warn/fail/crit/exception
```

## 10. Summary

| Check | Result |
|---|---|
| Startup / runtime errors | ✅ None (1 environmental dev-certificate warning) |
| HTTP 500 errors | ✅ None |
| Broken navigation / links | ✅ None (local) |
| Razor rendering errors | ✅ None |
| Login page | ✅ Renders; failed login gives a generic message and keeps the email and ReturnUrl |
| Registration page | ✅ Renders (not submitted, by rule) |
| Role-based navigation | ⛔ Blocked (needs sign-in) |
| Console errors | ✅ 0 on all 4 pages (capture proven by the control test) |
| Database | ✅ Reachable (one read-only query); nothing modified |
| **Overall** | **PARTIAL** |

Phase G-04 is complete. No next phase was started.
