# Phase 11.22 — Final Issue Reconciliation (Audit Only)

Date: 2026-11-30 · Mode: **audit and report only**
Paths are relative to `Outcome-Based-Education-OBE-system-main/OBE/` unless they are repo-root reports.

**What this phase did not do:**
- No code, existing report or migration was changed.
- No build, test, application launch, runtime check, database connection or SQL was run.
- No secrets, connection strings or User Secrets were opened.
- Nothing was staged, committed or pushed.

**Where this report lives:** it was written to the root of the `phase-11-18` worktree. That is the only tree that holds every report from Phase 11.1 to 11.21 (see §3).

**Sources read:**
- `PROJECT_AUDIT.md`, in full
- Every `PHASE_*.md` report from Phase 1 to Phase 11.21
- The current source in the `phase-11-18` worktree, checked with read-only `grep` and `sed`. `bin/`, `obj/` and the configuration and secrets files were excluded.
- Git metadata for all three worktrees

---

## 1. Executive summary

| | Count |
|---|---|
| Original audit issues (`PROJECT_AUDIT.md`, OBE-01 to OBE-27) | **27** |
| NEW issues found and fixed in Phases 11.5–11.21 (NEW-01 to NEW-17) | **17** |
| Unnumbered items recorded as open in reports (U-01 to U-05) | 5 |
| New finding from this reconciliation (R-01) | 1 |

### Status counts

| Status | Original | NEW | Unnumbered + R-01 | Total |
|---|---|---|---|---|
| FIXED — Source verified | 20 | 0 | 0 | 20 |
| FIXED — Reported, not independently verified | 0 | 0 | 0 | 0 |
| PARTIAL | 0 | 0 | 0 | 0 |
| NEEDS VERIFICATION | 4 | 17 | 0 | 21 |
| OPEN | 0 | 0 | 5 (U-02 to U-05, R-01) | 5 |
| BLOCKED | 3 | 0 | 1 (U-01) | 4 |
| **Total** | **27** | **17** | **6** | **50** |

### How the statuses were assigned

- **FIXED — Source verified:**
  - the fix is present in the current source, and
  - the phase that made it **built and tested it** (Phases 1 to 10.2 report successful builds and test harnesses, some against SQL Server), and
  - no later unbuilt phase reworked that fix.
- **NEEDS VERIFICATION:**
  - the fix is present in the current source, but
  - the phase that made it (Phase 10.4 onward, including 10.6 and 11.1 to 11.21) **never compiled, tested or ran it**.

  No fix was found missing from the source, so no issue is FIXED — Reported, not independently verified.
- **BLOCKED:** the code side is done, or the item needs a decision, but closing it requires a Git history rewrite, a migration, a database inspection or a product decision.

### Overall assessment

- **All 27 original issues and all 17 NEW issues have a fix, or a code-side mitigation, in the source of the `phase-11-18` worktree.** No reported fix was missing on inspection.
- **The tree has not been compiled since Phase 10.2.** Phase 10.2 is the last phase that reports `dotnet build`. Since then, about 25 phases have edited:
  - `UserController.cs`
  - `Program.cs`
  - `Register.cshtml` and `Login.cshtml`
  - `GetCourseGoals.cshtml`
  - the OBE-19 migration
  - CourseController, CourseGoalController and ProgramGoalController

  The biggest single risk is that there is a compile error or behavior regression nobody has seen yet. A build and test pass (§6, step 1) must come before any merge.
- **The fixes are split across three places:**
  - NEW-14 to NEW-16 exist only in local commit `6a2b799` on branch `phase-11-18`. It is not pushed and not on `feature/database-setup`.
  - NEW-17 is uncommitted in that worktree.
- **Every remaining item needs a decision, a migration, a database inspection, a history rewrite, or a small source change that was earlier classed as a UI decision (U-02 to U-04).**

### Limitations

- No status here is runtime-verified by this phase. Results quoted from earlier phases (builds, test harnesses, SQL Server runs) are those phases' own claims, re-read here, not re-run.
- Credential rotation for OBE-03 is **user-reported** (Phase 9.1) and was not verified.

---

## 2. Complete issue inventory

The source evidence comes from the `phase-11-18` worktree (HEAD `6a2b799` plus the uncommitted NEW-17 change). "Where" in §2.2 shows which trees contain the fix.

### 2.1 Original audit issues (OBE-01 to OBE-27)

| ID | Title | Sev. | Status | Evidence (reports · source) | Files | Remaining action |
|---|---|---|---|---|---|---|
| OBE-01 | No authentication/authorization | Critical | **FIXED — Source verified** | Phase 1 §1; Phase 3 (UI follow-up); Phase 11.3 §2 · `Program.cs:32` global `AuthorizeFilter`, `:49` `AddCookie`, `:191` `UseAuthentication()`; `[Authorize(Policy=…)]` on controllers | `Program.cs`, `Controllers/*` | Runtime re-check after the final build (NEW-01 later changed the cookie events) |
| OBE-02 | Plaintext passwords | Critical | **FIXED — Source verified** | Phase 1 §1 · `Program.cs:44` `PasswordHasher<User>`; `Security/UserPasswordService.cs` | `UserController.cs`, `Security/UserPasswordService.cs` | None |
| OBE-03 | Hard-coded `sa` credentials committed | Critical | **BLOCKED** | Phase 1 ("fixed in source"); Phases 8, 9, 9.1, 9.2, 9.3; Phase 11.3 §2 · no `OnConfiguring` or `#warning` in `*.cs`; the connection string comes from configuration only | `Program.cs`, `Models/AppDbContext.cs` | The credential is still in Git history (`e14abb8` on `origin/main`). Needs a history rewrite and force-push, and confirmation that the password was rotated (§4) |
| OBE-04 | Login crashes on wrong credentials | High | **FIXED — Source verified** | Phase 1.1 #2 · `UserController.cs:184`: `user == null \|\| user.IsActive == false \|\| !Verify(...)` before any use of `user` | `UserController.cs` | Regression test only: NEW-09/10/11 later edited Login without a build |
| OBE-05 | Everyone registers as Admin | High | **FIXED — Source verified** | Phase 1 §1 · `UserController.cs:123` `Role = AppRoles.Instructor`; `SetRole` is AdminOnly | `UserController.cs` | None |
| OBE-06 | Stored XSS via `innerHTML` | High | **FIXED — Source verified** | Phase 1 §1 · DOM/`textContent` row builders (`// OBE-06`) in all 4 views. `innerHTML` is used only for clearing and for static "No … Found" rows | `Views/Program/GetProgram.cshtml`, `Views/Course/GetAllCourse.cshtml`, `Views/CourseGoal/GetCourseGoals.cshtml`, `Views/CollegeGoal/GetAllCollage.cshtml` | None |
| OBE-07 | PLO edit wipes descriptions | High | **FIXED — Source verified** | Phase 2 §1 (harness reproduced and fixed); Phase 10.0 · `ProgramGoalController.cs:82` binds `DescriptionAr`/`DescriptionEn` | `ProgramGoalController.cs`, `Views/ProgramGoal/GetProgramGoals.cshtml` | None |
| OBE-08 | College Goal stores a Program ID as a PLO FK | High | **BLOCKED** | Phase 2 §1 (code fix); Phases 10.0, 10.1, 10.5, 10.7 §7 · the view posts `programGoalId` and the controller validates it against `program_goals` | `CollegeGoalController.cs`, `Views/CollegeGoal/GetAllCollage.cshtml` | Code is closed. Legacy rows written before `c4582fb` are not ruled out (§4) |
| OBE-09 | `OnConfiguring` overrides the connection string | High | **FIXED — Source verified** | Phase 1; Phase 11.3/11.4 grep · no `OnConfiguring` in `*.cs` | `Models/AppDbContext.cs` | None |
| OBE-10 | Register crashes when password is missing | High | **NEEDS VERIFICATION** | Phase 1.1 #3 (crash fix, tested); Phase 11.1 (per-field messages and an 8-character server rule; **not built**) · `UserController.cs` `IsNullOrWhiteSpace` checks run before `.Length` | `UserController.cs` | Build and test Register. It has been rewritten by unbuilt Phases 11.1, 11.8, 11.10, 11.12 and 11.16 |
| OBE-11 | No CSRF protection | Medium | **FIXED — Source verified** | Phase 1 §1 · `Program.cs:35` global `AutoValidateAntiforgeryTokenAttribute` | `Program.cs`, views | None |
| OBE-12 | Over-posting via entity binding | Medium | **FIXED — Source verified** | Phase 5 §1 · `Models/Inputs/CourseGoalInput.cs`, `CollegeGoalInput.cs` | `CourseGoalController.cs`, `CollegeGoalController.cs` | None |
| OBE-13 | Unhandled DB exceptions (500) | Medium | **FIXED — Source verified** | Phase 4 (tested on SQL Server) · `InputValidation.TrySaveChanges` plus existence and uniqueness pre-checks (9 `OBE-13` markers) | all CRUD controllers | None |
| OBE-14 | Exception text returned to client | Medium | **FIXED — Source verified** | Phase 4 · no `InnerException` or `ex.Message` returned in `Controllers/` | `CollegeGoalController.cs` | None |
| OBE-15 | Edit endpoints lack validation | Medium | **FIXED — Source verified** | Phase 4 (shared create/edit validators, 404 for unknown id) · 12 `OBE-15` markers | all CRUD controllers | None |
| OBE-16 | Program/College link cannot change on edit | Medium | **NEEDS VERIFICATION** | Phase 2 (College half); Phase 3 (UI); Phase 10.0 (PLO server half still open); **Phase 10.6** (server fix, **no build or test**) · `EditProgramGoal(..., int? programId)` | `ProgramGoalController.cs`, `CollegeGoalController.cs`, `GetProgramGoals.cshtml` | Build and test the 10.6 change |
| OBE-17 | Deletes fail on non-cascading FKs | Medium | **FIXED — Source verified** | Phase 5 (400/404/409); **Phase 10.2** (dependency pre-checks; build succeeded; tested against `OBE_Phase10_2_Test`) · 14 `OBE-17` markers | `ProgramController.cs`, `ProgramGoalController.cs`, others | The delete *policy* (block, cascade or set-null) is a business rule; the current behavior is "block with a 409" (Phase 7 §8.4). `PROJECT_AUDIT.md` still says "Needs Investigation" (§2.4) |
| OBE-18 | Logout does not end the session | Medium | **FIXED — Source verified** | Phase 1.1 #1; Phase 3 · `UserController.cs:214–217` POST `Logout`, `SignOutAsync`, `Session.Clear()` | `UserController.cs`, `_Layout.cshtml` | None |
| OBE-19 | Course `Mark` loses fractions | Medium | **NEEDS VERIFICATION** | Phases 3 and 4 (empty-mark validation, tested); 10.3 (investigation); **10.4** (model, snapshot and a hand-written migration; **not built, not applied**) · `AppDbContext.cs:104` `decimal(18,2)`; `Migrations/20261129194000_Obe19MarkPrecision.cs` exists | `Models/AppDbContext.cs`, `Migrations/*`, `CourseController.cs` | Build, then `dotnet ef migrations has-pending-model-changes` and `script`, then apply in an approved database phase (§4.4) |
| OBE-20 | Unused duplicate `ObeContext` | Low | **FIXED — Source verified** | Phase 7 · `Models/ObeContext.cs` is gone | `Models/` | None |
| OBE-21 | Views render full HTML inside the layout | Low | **FIXED — Source verified** | Phase 3 · only `_Layout`, `_LoginLayout` and the `Layout = null` pages `Login` and `Register` emit `<!DOCTYPE>`, which is correct for them | `Views/*` | None |
| OBE-22 | Stray `}` in the layout | Low | **FIXED — Source verified** | Phase 3 · `_Layout.cshtml:1–6` goes directly from `@{…}` to `<!DOCTYPE html>` | `_Layout.cshtml` | None |
| OBE-23 | Nullable warnings / null `HttpContext` | Low | **NEEDS VERIFICATION** | Phase 7 (0 warnings, built); residual cleanups in **11.2** and **11.3** (`AddHttpContextAccessor` removed; **not built**) · no `IHttpContextAccessor` in `_Layout.cshtml` | `_Layout.cshtml`, `Program.cs` | Build and confirm 0 warnings |
| OBE-24 | Local vs UTC timestamps | Low | **BLOCKED** | Phase 5 (code UTC); Phase 11.3/11.4 · no `DateTime.Now` in code (comments only); `EntityTimestamps.Now()` is UTC; **15 `getdate()` defaults** remain in `Models/AppDbContext.cs` | `Models/AppDbContext.cs`, all controllers | Needs a migration to `getutcdate()` plus a decision about old local-time rows (§4) |
| OBE-25 | Useless `ModelState` checks | Low | **FIXED — Source verified** | Phase 5 · only comments mention `ModelState.IsValid` | `UserController.cs`, `CourseController.cs`, `ProgramGoalController.cs` | None |
| OBE-26 | Unused imports and data | Low | **FIXED — Source verified** | Phase 7 · the imports and `ViewBag.CollegeGoals` are gone | 3 controllers | None |
| OBE-27 | IDE/build artifacts in Git, no `.gitignore` | Low | **FIXED — Source verified** | Phase 7 (`.gitignore`); Phase 8 (`git rm --cached` of 188 files) · `git ls-files` lists 0 `.vs/`, `bin/`, `obj/` or `*.csproj.user` paths; root `.gitignore` present | repo root | The Copilot chat files are still in **history**; they go with the OBE-03 rewrite. See R-01 for a new tracked-path problem |

### 2.2 NEW issues (NEW-01 to NEW-17)

None of these phases ran a build or tests, so every NEW item is **NEEDS VERIFICATION**. Every fix was found in the current source.

"Where" uses these codes:
- **F**: on `feature/database-setup`, which is the main checkout and is pushed (`1f557b5`)
- **W**: in the `phase-11-18` worktree
- **C**: committed in `6a2b799`, local only
- **U**: uncommitted

| ID | Title | Sev. | Status | Report | Source evidence | Files | Where | Remaining action |
|---|---|---|---|---|---|---|---|---|
| NEW-01 | Role and deactivation changes never reach a signed-in user | Medium | NEEDS VERIFICATION | 11.5 | `Program.cs:81` `OnValidatePrincipal` | `Program.cs`, `UserController.cs` | F, W | Runtime: change a role or deactivate a user, then the next request |
| NEW-02 | Editing a course's program creates cross-program PLO↔CLO mappings | Medium | NEEDS VERIFICATION | 11.6 | `NEW-02` markers in `CourseController.cs` | `CourseController.cs` | F, W | Build and test |
| NEW-03 | Moving a mapped CLO to another program's course creates cross-program mappings | Medium | NEEDS VERIFICATION | 11.7 | `NEW-03` markers in `CourseGoalController.cs` | `CourseGoalController.cs` | F, W | Build and test |
| NEW-04 | Register has no server-side max length | Low | NEEDS VERIFICATION | 11.8 | `NEW-04` markers | `UserController.cs` | F, W | Build and test |
| NEW-05 | Register form has no client-side `maxlength` | Low | NEEDS VERIFICATION | 11.9 | `Register.cshtml:392,437,452` `maxlength="255"` | `Views/User/Register.cshtml` | F, W | Browser check. The values should match the column lengths in `AppDbContext` |
| NEW-06 | Register accepts any text as an email | Medium | NEEDS VERIFICATION | 11.10 | `NEW-06` markers | `UserController.cs` | F, W | Build and test |
| NEW-07 | Successful registration ends on a plain-text page | Low–Med | NEEDS VERIFICATION | 11.11 | 4 `NEW-07` markers | `UserController.cs`, `Login.cshtml` | F, W | Runtime flow check |
| NEW-08 | Register input lost on validation errors | Low | NEEDS VERIFICATION | 11.12 | `attemptedValue` helper in `Register.cshtml`; the password is never echoed | `Views/User/Register.cshtml` | F, W | Browser check |
| NEW-09 | Failed login empties the email field | Low | NEEDS VERIFICATION | 11.13 | `Login.cshtml:352` `value="@attemptedEmail"` | `Login.cshtml`, `UserController.cs` | F, W | Browser check |
| NEW-10 | No brute-force throttle on Login | Medium | NEEDS VERIFICATION | 11.14 | `UserController.cs:167` `[EnableRateLimiting(LoginRateLimitPolicy)]`; `Program.cs:190` `UseRateLimiter()` | `Program.cs`, `UserController.cs` | F, W | Runtime: the 11th attempt within a minute should get a 429. The limit is per IP, so check behavior behind a proxy |
| NEW-11 | Login ignores `ReturnUrl` | Low | NEEDS VERIFICATION | 11.15 | `UserController.cs:158,171` `Url.IsLocalUrl`; `LocalRedirect` | `UserController.cs`, `Login.cshtml` | F, W | Runtime and open-redirect test |
| NEW-12 | Register errors shown one at a time | Low | NEEDS VERIFICATION | 11.16 | `NEW-12` marker | `UserController.cs` | F, W | Build and test |
| NEW-13 | No rate limit on Register | Medium | NEEDS VERIFICATION | 11.17 | `UserController.cs:40` `[EnableRateLimiting(RegisterRateLimitPolicy)]`; `Program.cs` "register" policy | `Program.cs`, `UserController.cs` | F, W (also a stale uncommitted copy in `phase-11-17`; see §3) | Runtime: the 11th attempt within 10 minutes should get a 429 |
| NEW-14 | CLO filter has no "All Courses" option | Low | NEEDS VERIFICATION | 11.18 | `GetCourseGoals.cshtml:490` `<option value="">All Courses</option>` | `Views/CourseGoal/GetCourseGoals.cshtml` | **C only** | Merge into `feature/database-setup`; browser check |
| NEW-15 | Add-CLO course select defaults to the first course | Low–Med | NEEDS VERIFICATION | 11.19 | `GetCourseGoals.cshtml:535` `-- Select Course --` | same | **C only** | Merge; browser check |
| NEW-16 | "No CLOs Found" spans 5 of 6 columns | Low | NEEDS VERIFICATION | 11.20 | `GetCourseGoals.cshtml:619` `colspan="6"` | same | **C only** | Merge; browser check |
| NEW-17 | CLO fallback label "Unknown Program" | Low | NEEDS VERIFICATION | 11.21 | `GetCourseGoals.cshtml:625` `'Unknown Course'` | same | **U only** (W) | Commit, then merge |

The main checkout's copy of `GetCourseGoals.cshtml` was confirmed to still have:
- no "All Courses" option and no "-- Select Course --" placeholder
- `colspan="5"` (line 613)
- `'Unknown Program'` (line 619)

This means NEW-14 to NEW-17 are **absent** from `feature/database-setup`.

### 2.3 Unnumbered items and the new reconciliation finding

| ID | Title | Sev. | Status | Evidence | Files | Remaining action |
|---|---|---|---|---|---|---|
| U-01 | "Email is already registered." allows account enumeration on Register | Low–Med | **BLOCKED** (design decision) | Phase 11.1 §8; 11.10 §3; 11.11; 11.13 · `UserController.cs:99` | `UserController.cs` | Choose a generic message, an email-confirmation flow, or accept the risk (§4) |
| U-02 | The layout always marks "PLOs" as the active nav item | Low | **FIXED — Runtime verified** (not yet committed) | Phase 3 §8; Phase 7 §8.7 · pre-fix `_Layout.cshtml:436` hard-coded `class="nav-item active"` · **G-17 (2026-12-01): defect observed at runtime by the user** (PLOs highlighted while viewing Courses and CLOs) · **G-18.1 (2026-12-01): fixed** (active item derived from the current controller; `G-18.1-UI-Fix-Implementation-Report.md`) and **manually verified by the user in the browser on all sidebar pages** | `_Layout.cshtml` | Commit `_Layout.cshtml` with approval, then record the commit hash |
| U-03 | Placeholder card "This is the main content area…" under every page | Low | **FIXED — Runtime verified** (not yet committed) | Phase 3 §8; Phase 7 §8.7 · pre-fix `_Layout.cshtml:475` · **G-17 (2026-12-01): defect observed at runtime by the user** on the Courses and CLO pages · **G-18.1 (2026-12-01): fixed** (placeholder markup removed; `G-18.1-UI-Fix-Implementation-Report.md`) and **manually verified by the user in the browser on all sidebar pages** | `_Layout.cshtml` | Commit `_Layout.cshtml` with approval, then record the commit hash |
| U-04 | The Programs page subtitle says "Admin Control Panel" for every role | Low | **OPEN** | Phase 3 §8; Phase 7 §8.7 · `GetProgram.cshtml:354` | `Views/Program/GetProgram.cshtml` | Needs wording; then a source-only fix |
| U-05 | Admin-only add/edit modal markup is in the page source for Instructors (hidden; the server returns 403) | Low | **OPEN** | Phase 3 §8. Not re-inspected in this phase | Programs, Courses, PLO and College Goal views | Optional cosmetic cleanup |
| **R-01** | **Worktree gitlinks are committed and pushed** (new in this phase, §3.3) | Low (repo hygiene) | **OPEN** | `git ls-tree HEAD .claude/worktrees/` shows two `160000` entries (`phase-11-17` → `4445f17`, `phase-11-18` → `e47d77b`), added by `e47d77b` and `1f557b5`, with no `.gitmodules`. `origin/feature/database-setup` = `1f557b5` | repo root `.claude/worktrees/*` | `git rm --cached` both paths and add `.claude/worktrees/` to `.gitignore`, in a commit you approve |

Two other items from Phase 7 §8.7 were listed as decisions:
- the developer exception page opt-in
- login when the re-hash fails

Phase 6 §1 items 2 and 4 implemented both. `Program.cs:172` confirms the opt-in exists, so they are not counted as open.

> **Tracker update, G-17 and G-18.1 (2026-12-01):**
> - **G-17 (observation):** U-02 and U-03 were observed at runtime by the user during manual Instructor testing (`G-17-Runtime-Verification-Report.md` §4). No code was changed in G-17, and both items stayed OPEN.
> - The placeholder finding is the existing **U-03**, so no new ID was assigned.
> - **G-18.1 (fix and verification):** both items were fixed in `Views/Shared/_Layout.cshtml` (`G-18.1-UI-Fix-Implementation-Report.md`). The user then verified them manually in the browser on all sidebar pages, and both statuses moved to **FIXED — Runtime verified**.
> - The fix is in the working tree only and is **not yet committed**. The commit hash will be added once the commit is approved.
> - IDs and severities (Low) are **unchanged**. No other row was changed by this update.

### 2.4 Duplicates, conflicts and missing reports

- **Duplicate IDs: none.**
  - NEW-01 to NEW-17 each have exactly one report and a distinct title.
  - Phases 11.3 and 11.4 were "no eligible issue" phases.
  - Phase 11.2 addressed an OBE-23 residual, not a new ID.
- **Missing reports: none in the 11.x sequence (11.1 to 11.21).** However, the 11.18 to 11.21 reports exist **only** in the `phase-11-18` worktree. The main checkout has reports up to 11.17.
- **Conflicts and stale text:**
  1. **`PROJECT_AUDIT.md` has no status column.** It still says OBE-17 is "Needs Investigation" and that the OBE-09 runtime check is pending. Later reports supersede both. The file was not edited, by instruction.
  2. **OBE-19 rounding:**
     - Phase 4 says 87.5 was "stored as 88 (confirmed on real SQL Server)".
     - Phase 10.4 says the rounding behavior was "not verified at runtime".

     The Phase 4 observation is the more specific one, and the conflict does not affect the fix.
  3. **The chains are consistent.** Two issues were reported as "partly fixed" in one phase and completed later:
     - OBE-16: Phase 2, then 3, then 10.0, then 10.6
     - OBE-27: Phase 7, then 8

     The later reports close them.
  4. **Phase 11.20 §4 says its HEAD was `e47d77b`** with uncommitted work. Phases 11.18 to 11.20 were later committed as `6a2b799`. This is consistent, and no work was lost.

---

## 3. Worktree and Git reconciliation

### 3.1 Worktrees

| Worktree | Branch / HEAD | Uncommitted changes |
|---|---|---|
| Main checkout `C:\Users\User\Downloads\Outcome-Based-Education-OBE-system-main` | `feature/database-setup` @ `1f557b5`. In sync with `origin/feature/database-setup` (0 ahead, 0 behind) | Only the two gitlink pointers (`.claude/worktrees/phase-11-17` dirty, `phase-11-18` now at `6a2b799-dirty`). **Application source is clean.** |
| `.claude/worktrees/phase-11-17` | **detached HEAD** @ `4445f17` | `M Controllers/UserController.cs`, `M Program.cs`, `?? PHASE_11_17_NEXT_ISSUE_FIX_REPORT.md` |
| `.claude/worktrees/phase-11-18` | `phase-11-18` @ `6a2b799`. Local only, no upstream | `M Views/CourseGoal/GetCourseGoals.cshtml` (NEW-17), `?? PHASE_11_21_NEXT_ISSUE_FIX_REPORT.md`, `?? PHASE_11_22_FINAL_ISSUE_RECONCILIATION.md` (this report) |

**Other refs:**
- `main` and `origin/main` are both at `e14abb8 init project`. Every fix is 30 commits ahead of `main`.
- There are no tags and no stashes.

### 3.2 Commits containing phase fixes

| Range / commit | Contents | On `feature/database-setup`? | Pushed? |
|---|---|---|---|
| `b9452b0` … `0dc7052` | Phases 1 to 10.2 (`f7bfd87` = OBE-17 pre-checks, `d5c6948` = redaction) | Yes | Yes |
| `dbcb66b` … `4445f17` (13 commits named "fix ua") | Phases 10.4/10.6 to 11.16 | Yes | Yes |
| `e47d77b` | NEW-13 (Phase 11.17) and its report, **plus the gitlink `.claude/worktrees/phase-11-17`** | Yes | Yes |
| `1f557b5` | **Only** the gitlink `.claude/worktrees/phase-11-18` (no source) | Yes (tip) | Yes |
| `6a2b799` | NEW-14, NEW-15 and NEW-16, plus reports 11.18 to 11.20 | **No.** Branch `phase-11-18` forks from `e47d77b` | **No** |
| (uncommitted) | NEW-17 plus reports 11.21 and 11.22 | No | No |

The commit messages "fix ua" do not say which phase or issue a commit holds. Mapping them was done from the diffs and reports.

### 3.3 Findings and risks

1. **NEW-14 to NEW-17 are not on the intended branch.** If `phase-11-18` is deleted or the worktree is pruned before merging, `6a2b799` is lost from branch refs and NEW-17 is lost entirely. `6a2b799` would then survive only in the reflog.
2. **The `phase-11-17` worktree is stale and redundant.**
   - Its uncommitted `UserController.cs` matches `e47d77b` exactly.
   - Its `Program.cs` differs from `e47d77b` only in a two-line comment, "Only the Login POST and (NEW-13) the Register POST opt in" versus the committed "(NEW-13 adds a second policy … below.)".
   - Its report also exists in `e47d77b`.

   The risk is that committing from there would create a conflicting duplicate of NEW-13. Nothing unique is at risk, apart from that comment wording.
3. **R-01: gitlinks are committed.**
   - `e47d77b` and `1f557b5` recorded both worktree directories as `160000` gitlink entries. There is no `.gitmodules`, and `.gitignore` has no `.claude` rule.
   - These entries are on `origin`. A clone gets empty, unresolvable "submodule" folders.
   - `git status` in the main checkout will keep showing them as modified whenever a worktree moves. That is why the main checkout reports ` M .claude/worktrees/phase-11-18`.
4. **Nothing is merged to `main`.** `main` is still the initial commit, which contains the OBE-03 credential. Any pull request from `feature/database-setup` to `main` would carry R-01's gitlinks unless they are removed first.

---

## 4. Blocked issues

### 4.1 OBE-03: credential in Git history (Critical)

- **Why blocked:**
  - The source is clean.
  - The old `sa` credential is still in commit `e14abb8` (on `origin/main`) and in every descendant, in 3 files (Phases 8 and 9).
  - Removing it needs a history rewrite and a force-push, which this workflow prohibits.
- **Decision or action needed:**
  1. Confirm that the SQL password was really rotated. This is user-reported only (Phase 9.1).
  2. Approve a `git filter-repo` rewrite of all refs, using the backups prepared in Phase 9.3 (`C:\Users\User\Backups\OBE-pre-history-rewrite-20261129-013651\`).
  3. Force-push and coordinate re-clones.
  4. Optionally include the Copilot chat files (OBE-27 history half).
- **Risks:**
  - If the password was not rotated, the credential stays usable by anyone with repo access.
  - A rewrite invalidates every commit ID, including `6a2b799`, so merge NEW-14 to NEW-17 **first**.
  - The backups themselves hold the secret.
- **Recommended next step:** verify the rotation, merge all outstanding work, then do the rewrite in a dedicated, approved phase following the Phase 9.2/9.3 plan.

### 4.2 OBE-08: legacy College Goal links (High)

- **Why blocked:**
  - The code has been fixed since `c4582fb`.
  - Rows written before it may hold a Program ID in `program_goal_id`.
  - The local `OBE` database had 0 rows (Phase 10.1), but other environments are unknown (Phase 10.7, U1).
- **Decision or action needed (either path closes it):**
  - (a) You state in writing that no database other than the empty local one ever ran code older than `c4582fb`.
  - (b) An approved, read-only inspection of each such database, using the Phase 10.5/10.7 queries.
- **Risk:** silently wrong College Goal ↔ PLO links in any older environment.
- **Recommended next step:** answer question U1 from Phase 10.7. If the answer is "none", close OBE-08 as "resolved in code; no affected data".

### 4.3 OBE-24: database timestamp defaults (Low)

- **Why blocked:**
  - All application writes are UTC.
  - The 15 `getdate()` column defaults in `Models/AppDbContext.cs` (and in the live schema) are local time.
  - Changing them needs a migration, and old local-time rows need a data decision (Phase 7 §8.2/§8.5).
- **Decision or action needed:**
  1. Approve a migration from `getdate()` to `getutcdate()`.
  2. Decide whether existing rows are converted or left as they are, and how dates are displayed.
- **Risk:** low. The defaults apply only when the app omits a value, and it always sets one.
- **Recommended next step:** bundle this with the OBE-19 migration verification in one database phase.

### 4.4 OBE-19: migration not applied (classed as NEEDS VERIFICATION, depends on database work)

- The code, the snapshot and a hand-written migration `20261129194000_Obe19MarkPrecision` exist.
- None of them was built, scripted or applied.
- **Action:** build, then run `dotnet ef migrations has-pending-model-changes`, then `dotnet ef migrations script 20261121224914_InitialCreate 20261129194000_Obe19MarkPrecision`, then apply to a test database and the real database with your approval.

### 4.5 U-01: Register email enumeration (design decision)

- **Why blocked:** the only alternatives are product choices:
  - a generic message (which needs an email-confirmation flow to stay usable)
  - accepting the risk, which NEW-13's rate limit now reduces
- **Recommended next step:** decide. If you choose "accept", record it and close the item.

---

## 5. Verification gaps

| Area | State |
|---|---|
| **Build** | Last reported success: Phase 10.2. **No build of the current tree** (10.4, 10.6, 11.1–11.21 are all unbuilt), including the hand-written migration and the Razor changes |
| **Tests** | Earlier phases used temporary test harnesses (for example Phase 6: 137/137 InMemory, 139/139 SQL Server). No permanent test project exists (`PROJECT_AUDIT.md` §5). None were run after Phase 10.2 |
| **Runtime** | No application launch since Phase 10.2. Unverified flows: login with `ReturnUrl`; register success and redirect; claims re-validation (NEW-01); rate-limit 429s (NEW-10, NEW-13); CLO page filter, modal and empty state |
| **Database** | No connection in Phases 10.3 to 11.22. OBE-08 legacy data and the live FK constraints for OBE-17 were checked only on the Phase 10.1 empty database and the Phase 10.2 test database |
| **Migrations** | `Obe19MarkPrecision` is not generated by tooling, not listed, not scripted and not applied. The OBE-24 migration does not exist |
| **Browser/UI** | No rendering check for NEW-05, 07, 08, 09, 14, 15, 16 or 17, or for the Phase 3 UI changes after the later edits |
| **Security behavior** | Not re-tested: antiforgery on all POSTs; `[Authorize]` policies per role; open-redirect protection (NEW-11); rate-limit partitioning behind a reverse proxy (NEW-10, NEW-13: all clients may share one IP); the claims re-check on role change (NEW-01). OBE-03 rotation is unverified |

---

## 6. Recommended next steps (prioritized)

1. **Consolidate the branches (Git, no history rewrite). This comes first.**
   1. Commit NEW-17 and reports 11.21 and 11.22 on `phase-11-18`.
   2. Merge or fast-forward `phase-11-18` into `feature/database-setup`. It forks from `e47d77b`, and `1f557b5` only adds a gitlink, so a merge is trivial.
   3. Push.
   4. After confirming nothing unique remains, discard the `phase-11-17` worktree's redundant changes and remove that worktree.
   5. Fix **R-01**: `git rm --cached .claude/worktrees/phase-11-17 .claude/worktrees/phase-11-18`, and add `.claude/` to `.gitignore`.
2. **Final build, test and runtime verification (this turns NEEDS VERIFICATION into FIXED).**
   1. Run `dotnet build` and expect 0 errors and the Phase 7 baseline of 0 warnings.
   2. Verify the OBE-19 migration with the EF commands in §4.4.
   3. Run regression tests for Register and Login: OBE-04, OBE-10, NEW-04, 06, 07, 08, 09, 11 and 12.
   4. Test the rate limits (NEW-10, NEW-13) and claims re-validation (NEW-01).
   5. Test the data rules in NEW-02, NEW-03 and OBE-16.
   6. Do a browser pass over the CLO page (NEW-14 to NEW-17) and the Register and Login pages.
   7. Consider adding a permanent test project.
3. **Source-only fixes still available (each is low severity):**
   - U-02: route-aware nav highlight
   - U-03: remove the placeholder card
   - U-04: role-appropriate subtitle, once wording is chosen
   - U-05: optional modal markup cleanup

   These were previously classed as UI decisions. Confirm you want them, then do one per phase.
4. **Issues that need your decisions:**
   - U-01: the enumeration policy
   - OBE-08: question U1 (are there other databases?)
   - OBE-24: the conversion and display policy for old rows
   - OBE-17: the delete policy (the current "block with 409" can be accepted as final)
   - OBE-03: rotation confirmation
5. **Database and migration work (one approved phase, test database first):**
   - apply the OBE-19 migration
   - create and apply the OBE-24 `getutcdate()` migration
   - if needed, run the read-only OBE-08 inspection and an approved correction
6. **Git history and security remediation (last, after steps 1 and 2):**
   - the OBE-03 `filter-repo` rewrite of all refs, optionally including the Copilot files
   - a coordinated force-push and re-clone

   Only after that, open the pull request from `feature/database-setup` to `main`.

---

**Phase 11.22 was audit-only.**
- No source code, migration or existing report was modified. The only file created is this report.
- Nothing was staged, committed or pushed, and no history was rewritten.
- No build, test, run or database access was performed.

Phase 11.22 is complete. Phase 11.23 has not been started.
