# Phase G-11 — Runtime & Browser Verification Report

Date: 2026-11-30 · Mode: **verification only.** No source, configuration, migration, schema or Git change was made. Nothing was staged, committed, pushed or deleted, and no database writes were made.

## Result summary

| Area | Result |
|---|---|
| Startup with the existing configuration | ✅ **PASS** |
| Public pages (Home, Login, Register, Error) | ✅ **PASS** (HTTP, rendering, console) |
| Protected-route authorization | ✅ **PASS** |
| Safe regression checks on the G-10 changes | ✅ **PASS** |
| Responsive layout below 512px | ⚠️ **INCONCLUSIVE** (tool limitation, §5.3) |
| **CLO page, NEW-14 to NEW-17** | ⛔ **BLOCKED**: needs an existing account |
| Role-based navigation and authorization in the UI | ⛔ **BLOCKED**: same reason |

**Merge readiness: NOT YET READY for `main`** (§8).

---

## 1. Commit and environment tested

| Item | Value |
|---|---|
| Branch | `feature/database-setup` |
| HEAD | `de529b9c54ffc76893cbca389ae7e8c91f3b115b`. Equal to `origin/feature/database-setup` (live `git ls-remote`); the G-10 push is present |
| Working tree | No tracked changes. Untracked: `PHASE_G08_…`, `PHASE_G09_…`, `PHASE_G10_…` reports |
| Startup project | `Outcome-Based-Education-OBE-system-main/OBE/OBE.csproj` (.NET 8, SDK 8.0.403) |
| Runtime configuration | Existing launch profile `https` (`Properties/launchSettings.json`): `ASPNETCORE_ENVIRONMENT=Development`, `https://localhost:7051` and `http://localhost:5199`. The connection string comes from the existing configuration and was loaded by the app; **it was not read or printed** |
| Only override | `Security__MigrateLegacyPasswordsOnStartup=false`. This is the code default, forced off so the optional startup password migration (a database write) cannot run. No connection or database setting was changed |
| Browser | Google Chrome, headless (`--headless=new`), with an isolated temporary profile in the session scratchpad |

## 2. Methods

- **Startup:** `dotnet run --launch-profile https`. It built the current HEAD, then started. The log was captured to the scratchpad.
- **HTTP checks:** `curl -sk` for each route (status code, `Location` header, body scan for leaked exception or SQL text). Antiforgery tokens and cookies came from the GET pages.
- **Browser:** `chrome --headless=new --enable-logging=stderr --v=0 --virtual-time-budget=6000 --window-size=W,H --screenshot=…`. Console messages were counted from the `CONSOLE` log lines.
  - G-04 already proved this method captures console errors, using a control page with `console.error` and an undefined function.
- **No interactive automation** (clicking or typing) was available in this session. A browser automation tool is not connected.

## 3. Startup

| Check | Result |
|---|---|
| Build and start | ✅ "Now listening on: https://localhost:7051", "…http://localhost:5199", "Application started", "Hosting environment: Development" |
| Errors | ✅ **0** `fail:`, `crit:` or exception entries (18 log lines in total) |
| Warnings | 1, environmental only: `KestrelServer[8]` "The ASP.NET Core developer certificate is not trusted." `dotnet dev-certs https --trust` fixes it |

## 4. Public pages and routes

| Route | Status | Result |
|---|---|---|
| `/` (Home, the default route to Login) | 200 | ✅ Login page |
| `/User/Login` | 200 | ✅ |
| `/User/Register` | 200 | ✅ |
| `/Home/Error` | 200 | ✅ Generic error page. No exception or SQL text |
| `/Home/Index`, `/Home/Privacy` | 302 | ✅ → `/User/Login?ReturnUrl=…` |
| `/Program/GetProgram`, `/ProgramGoal/GetProgramGoals`, `/CollegeGoal/GetAllCollage`, `/Course/GetAllCourse`, **`/CourseGoal/GetCourseGoals`** | 302 | ✅ All → Login with `ReturnUrl` (anonymous access is correctly denied) |
| `GET /User/Logout` | 405 | ✅ POST-only (OBE-18) |
| `/Nope/Missing` | 404 | ✅ |
| `http://localhost:5199/` | 307 | ✅ → HTTPS |

**Other checks:**
- **Leak scan** of every public response body (`SqlException`, stack trace, `at OBE.`, `Microsoft.Data`, `Server=`, `Password=`): **0 matches**.
- **Security headers and cookies on Login:**
  - `X-Frame-Options: SAMEORIGIN`
  - the antiforgery cookie is `HttpOnly` and `SameSite=Strict`
  - the TempData cookie is `HttpOnly` and `SameSite=Lax`
- **Browser console**, 0 messages on each of 7 loads:
  - Home, Login, Register and Error at 1366×900
  - Login, Register and Error at 390×844

## 5. Layout

### 5.1 Desktop (1366×900)
- Login, Register and Error render fully, with no visible errors. The screenshots are in the scratchpad.
- **Known open items are visible on the Error page:**
  - U-02: "PLOs" is always highlighted in the nav.
  - U-03: the placeholder card "This is the main content area…" is shown.
  - The full sidebar and a Logout button are shown to anonymous visitors. The links only lead to Login, so no data is exposed.
- **Not regressions:** these were first recorded in G-04 and Phase 3, and they are unchanged.

### 5.2 Narrow widths
- At a 390px window, all three pages appeared **cut off on the right**.

### 5.3 Why the narrow-width result is inconclusive
- **A control page shows the cut-off comes from the tool.** The control page has `width=device-width` and simply reports `innerWidth`. It reported **512**, not 390. Headless Chrome on this machine therefore lays pages out at a minimum of 512px and crops the screenshot to 390px.
- **The pages' own markup is correct:**
  - all three declare `<meta name="viewport" content="width=device-width, initial-scale=1.0">`
  - they have mobile breakpoints (`@media (max-width: 640px)` in Login and Register, `768px` in the layout)
- **Result: not confirmed as a bug, and also not verified.** A follow-up run at supported widths (520px and 700px) was **stopped at your request**. Real-device or DevTools device-mode checks are still needed.

## 6. Regression checks (safe, non-writing) on the G-10 changes

| # | Check | Covers | Result |
|---|---|---|---|
| G1 | The current HEAD **builds and runs**. `dotnet run` compiled it, including the Razor views and `GetCourseGoals.cshtml` | `d2b3aa2` compile fix; NEW-14 to NEW-17 Razor markup compiles | ✅ PASS |
| G2 | `POST /User/Register` with all fields empty | Register path in `UserController.cs`, the file the compile fix touched. Validation runs **before** any database access, so nothing is written | ✅ 200 with "Email / Password / Arabic name / English name is required." |
| G3 | One failed `POST /User/Login` with a non-existent address (`g11-verify-nonexistent@example.invalid`) and a ReturnUrl of `/CourseGoal/GetCourseGoals` | Login, plus a **read-only** database query (a failed login never writes) | ✅ 200, generic "Email and password is not true", email kept in the field (NEW-09), `returnUrl` kept (NEW-11); 0 errors in the log, so the **database is reachable** |
| G4 | `POST /User/Register` without an antiforgery token | OBE-11 | ✅ 400 |
| G5 | Gitlink cleanup (R-01) | `6daf2f2` | ✅ Startup and build unaffected. (G-10 already confirmed the pushed tree has no `.claude/*` entries) |

## 7. CLO page (NEW-14 to NEW-17): BLOCKED

`/CourseGoal/GetCourseGoals` requires a signed-in Admin or Instructor (`AdminOrInstructor` policy). Anonymous requests are redirected to Login, which was verified.

**No existing test account or credentials were provided.** As the rules require, none were invented or created.

| Required check | Status | What it would verify |
|---|---|---|
| Course selection loads (filter and modal populated from `ViewBag.Course`) | ⛔ BLOCKED | NEW-14, NEW-15 |
| Empty state when no CLOs match ("No CLOs Found" spanning 6 columns) | ⛔ BLOCKED | NEW-16 |
| Course filtering and selection | ⛔ BLOCKED | NEW-14 |
| "All Courses" shows the unfiltered list | ⛔ BLOCKED | NEW-14 |
| "-- Select Course --" placeholder; Add without a course is refused by `saveCLO()` | ⛔ BLOCKED | NEW-15 |
| CLO data and course labels | ⛔ BLOCKED | — |
| "Unknown Course" fallback | ⛔ BLOCKED | NEW-17 (needs a CLO whose course is missing from `ViewBag.Course`, which the FK normally prevents) |
| No JS, Razor or runtime errors on the page | ⛔ BLOCKED (Razor compile ✅ via G1) | all |
| Role-based navigation and authorization (Admin vs Instructor buttons and policies) | ⛔ BLOCKED | OBE-01 / Phase 3 |

**What is needed to unblock (one of these):**
1. **You sign in yourself** and spot-check the CLO page using the checklist above, with DevTools open to the Console. This takes about 5 minutes.
2. **You provide an existing test account** on a **test** database, and explicitly approve logging in. Note the risk: a successful login can upgrade a legacy password hash, which is a database write (`UserPasswordService`). That is why logging in needs your explicit OK.
3. **Separately, with your approval:** a harness that runs the CLO page's script against mock data in a browser. It would need no database or account, but it covers the client logic only, not the real page.

## 8. Remaining risks and merge recommendation

**Remaining risks:**
1. **The NEW-14 to NEW-17 behavior has never been exercised in a browser.** It was verified only by code review and a successful Razor compile. These are the main changes in this branch that are not covered.
2. **Signed-in flows are unverified**: CRUD, roles, NEW-01 claims re-validation, logout, and the post-login redirect.
3. **Mobile layout below 512px** is unverified (§5.3).
4. **There are no automated tests.** No test project exists.
5. **Phase 11.22 items are still open or blocked:**
   - OBE-03 credential history rewrite
   - OBE-08 legacy data
   - OBE-24 migration
   - the OBE-19 migration (built but not applied)
   - U-01 to U-05

**Recommendation: NOT YET READY to merge `feature/database-setup` into `main`.**
- The branch builds, starts cleanly, and passes every public and anonymous check.
- But the branch's main user-facing changes (the CLO page) and all signed-in behavior have not been verified at runtime.
- **The minimum to reach "ready":** complete the §7 checklist through option 1 or 2 with no failures, and check the mobile layout once in a real browser.
- The OBE-03 history rewrite should also be scheduled before or right after the merge. It rewrites commit IDs, so coordinate it.

## 9. Evidence

Evidence is stored in the session scratchpad (`…\scratchpad\g11\`), outside the repository:
- the startup log (`g11-app.log`)
- the HTTP headers and bodies of every route
- `console` logs for 7 browser loads
- screenshots: `home_desktop`, `login_desktop`, `register_desktop`, `error_desktop` (1366×900) and the cropped 390px `*_mobile` captures, which are not meaningful (§5.3)

The app was stopped at the end of the phase.

**State after G-11:**
- HEAD is `de529b9`, in sync with `origin`.
- There are no tracked changes. The untracked files are the G-08, G-09 and G-10 reports and this report.

Stopped after G-11.
