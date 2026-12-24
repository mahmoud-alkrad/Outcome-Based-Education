# G-17 — Runtime Verification Report (Manual, User-Performed)

Date: 2026-12-01 · Branch: `feature/database-setup` @ `de529b9` (= `origin`) · App: local, `http://localhost:5199` (redirects to `https://localhost:7051`) · Database: `OBE` (local)

**Mode: documentation only.**
- This phase ran no SQL, EF, build, app or browser automation.
- No source, configuration, database or Git change was made.

## 1. Evidence sources

| Label | Meaning |
|---|---|
| **[USER-MANUAL]** | Observed by the user in a browser while signed in as an Instructor. Reported to the assistant in G-17 and **not independently re-checked** in this phase |
| **[SOURCE]** | Established by source-code review in earlier phases (G-16, Phase 11.18–11.21) |
| **[AUTOMATED]** | Measured by the assistant with scripted HTTP, headless Chrome or SQL checks in earlier phases (G-04, G-11, G-12, G-15) |

**Test data in place before testing** [AUTOMATED, G-15/G-16]:
- Program 1 `TEST-OBE-P1`
- Course 1 `TEST-OBE-C1` and Course 2 `TEST-OBE-C2`
- one Instructor account (user id 1, Program 1), created through the UI outside the assistant's phases

## 2. Test steps and results

| # | Test | Expected | Observed | Source | Result |
|---|---|---|---|---|---|
| T1 | Sign in as the Instructor | Login succeeds, a session is created, and the app opens (default `/Program/GetProgram` or `ReturnUrl`) | Instructor login and session worked | [USER-MANUAL] | ✅ **PASS** |
| T2 | Open the **Courses** page | `TEST-OBE-C1` and `TEST-OBE-C2` are listed | Both test courses were displayed | [USER-MANUAL] | ✅ **PASS** |
| T3 | Open the **CLO** page | The page loads without errors | The CLO page loaded successfully | [USER-MANUAL] | ✅ **PASS** |
| T4 | Open **Add CLO** | The modal opens with the course select and fields | The Add CLO form was reviewed | [USER-MANUAL] | ✅ **PASS** (form opened). See T4a |
| T4a | "-- Select Course --" placeholder; saving without a course is refused (NEW-15) | The placeholder is first, and saving without a course gives "Please fill in all required fields" | **Not explicitly reported** | [SOURCE] only (`GetCourseGoals.cshtml:535`, `saveCLO()`) | ⚪ **NOT VERIFIED** at runtime |
| T5 | Create a test CLO through the UI | It saves and appears in the table with its course name | `TEST-CLO-01` was created and displayed under `TEST-OBE-C1` | [USER-MANUAL] | ✅ **PASS** |
| T6 | Filter on `TEST-OBE-C1` (NEW-14) | Only that course's CLOs are shown | `TEST-CLO-01` was displayed | [USER-MANUAL] | ✅ **PASS** |
| T7 | Filter on `TEST-OBE-C2`, the empty course (NEW-16) | The "No CLOs Found" row is shown, spanning 6 columns | "No CLOs Found" was displayed | [USER-MANUAL]; the 6-column span is [SOURCE] (`colspan="6"`) | ✅ **PASS** (message). Column span not separately confirmed |
| T8 | "All Courses" filter option (NEW-14) | Selecting it shows all CLOs again | **Not explicitly reported** | [SOURCE] (`GetCourseGoals.cshtml:490`) | ⚪ **NOT VERIFIED** at runtime |
| T9 | Course label in the CLO table (NEW-17 context) | It shows the course name. "Unknown Course" appears only for an unresolved course | The CLO was shown under `TEST-OBE-C1` | [USER-MANUAL] | ✅ **PASS** (normal label). The fallback path is not exercised (see §5) |
| T10 | Logout | POST Logout signs the user out and redirects to Login | Logout redirected to Login | [USER-MANUAL] | ✅ **PASS** |
| T11 | Browser **Back** after logout | The user is not returned into the app; protected pages require login again | The user remained on Login | [USER-MANUAL] | ✅ **PASS** |

**Summary:**
- **10 PASS** (T1, T2, T3, T4, T5, T6, T7, T9, T10, T11, counting T4 and T9 by the parts that were observed).
- **2 NOT VERIFIED** (T4a, T8).
- **0 FAIL.**

**Data written during manual testing** [USER-MANUAL]: exactly one CLO, `TEST-CLO-01` in `TEST-OBE-C1`. It was created through the application UI and was not checked by SQL in this phase.

## 3. Relation to earlier phases

- **G-11 §7 had all CLO-page checks BLOCKED** for lack of an account. G-17 resolves T1, T2, T3, T5, T6, T7, T9, T10 and T11 by manual testing. G-11 was **not** edited, and this report supersedes its §7 for those items.
- **G-16** predicted these results from source. They are now confirmed at runtime:
  - Instructors may create CLOs.
  - Successful logins redirect into the app.
  - Logout is POST-only and redirects to Login.

## 4. UI findings (existing defect IDs)

| ID | Finding | Observed | Severity / status (unchanged) | Tracker |
|---|---|---|---|---|
| **U-02** | The sidebar active state highlights **PLOs** while viewing **Courses** and **CLOs** | [USER-MANUAL]. Matches [SOURCE] `_Layout.cshtml:436` hard-coded `class="nav-item active"`, and [AUTOMATED] G-04/G-11 screenshots of the Error page | Low / **OPEN** | Existing ID kept. Evidence added in `PHASE_11_22_FINAL_ISSUE_RECONCILIATION.md` §2.3 |
| **U-03** | The placeholder text *"This is the main content area. You can replace this with your actual content. The sidebar navigation is fully functional with hover effects and active states."* is shown on the **Courses** and **CLO** pages | [USER-MANUAL]. Matches [SOURCE] `_Layout.cshtml:475` (rendered on every page that uses the layout), and [AUTOMATED] G-04/G-11 | Low / **OPEN** | **Already tracked as U-03; no new ID assigned.** Evidence added in the same tracker row |

No new defect was found.

## 5. Remaining untested items and limitations

**Not tested at runtime:**
1. **T4a:** the NEW-15 placeholder, and refusal when saving without a course.
2. **T8:** the NEW-14 "All Courses" option resetting the filter.
3. **NEW-17 "Unknown Course" fallback.** It is unreachable with valid data: `ViewBag.Course` lists every course, and the app requires a valid course on create. Exercising it would need a deliberately inconsistent row, created only by SQL, which needs a separate decision.
4. **CLO edit and delete** (`UpdateCourseGoal`, `DeleteCourseGoal`), including the NEW-03 same-program rule when moving a CLO to another course.
5. **Instructor restrictions:**
   - that Add, Edit and Delete are hidden on Programs, PLOs, College Goals and Courses
   - that a direct POST to an Admin-only action returns **403** (G-16 §4, source only)
6. **Admin role:** no Admin account exists, so Admin-only screens and actions are untested.
7. **Browser console:** not reported for the signed-in pages. The anonymous pages had 0 console messages [AUTOMATED, G-11].
8. **Mobile layout below 512px:** unverified (G-11 §5.3).
9. **Registration as performed by the user:** the existence of user id 1 is [AUTOMATED, G-16]. The registration steps themselves were not documented.

**Limitations:**
- These results are the user's observations. They were not reproduced or measured by the assistant in this phase.
- No screenshots or logs were attached.
- The database state after testing (the CLO row) was not queried in this phase.
- No automated test suite exists.

## 6. Files created or modified

| File | Change |
|---|---|
| `G-17-Runtime-Verification-Report.md` | **Created** (this report) |
| `PHASE_11_22_FINAL_ISSUE_RECONCILIATION.md` (defect tracker, §2.3) | **Modified, documentation only.** It is a tracked file, last committed in `fd34825`, so the change shows as a Git modification, uncommitted. Changes: G-17 runtime evidence appended to the **Evidence** cells of rows **U-02** and **U-03**, plus one dated "Tracker update" note below the table. IDs, titles, severities, statuses and all other rows are unchanged |

## 7. Final checks

- **The diff is documentation only.** The only modified tracked file is the Markdown tracker. The only new file is this report. No `.cs`, `.cshtml`, `.json`, migration or configuration file was touched.
- **No** SQL or EF command, **no** database read or write, and **no** build or app run in this phase.
- **No** Git operation that changes state: nothing staged, committed or pushed. HEAD is still `de529b9`.

Stopped after G-17.
