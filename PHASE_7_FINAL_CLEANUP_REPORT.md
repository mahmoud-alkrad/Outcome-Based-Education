# PHASE 7 — Final Cleanup & Remaining Issues Report

Date: 2026-11-29 · Follow-up to `PROJECT_AUDIT.md` and the Phase 1, 1.1, 2, 3, 4, 5 and 6 reports (none of them were modified).
Paths are relative to `Outcome-Based-Education-OBE-system-main/OBE/` unless they start at the repo root.

## 1. Summary

- When this phase started, the working tree was **clean** (Phases 1–6 were committed; `HEAD` = `68c106a`). There were no uncommitted changes to preserve.
- Nothing in this phase changed the schema, added a migration, changed `Mark`, changed delete rules, or touched authentication, authorization, roles or password hashing. No packages were added and nothing was committed.

| ID | Result |
|---|---|
| **OBE-23** Nullable warnings (CS8602) | **Fixed.** The last 4 locations (6 warnings) are gone, and the build now has **0 warnings**. The causes were fixed, with no `!`, no `#pragma` and no `<Nullable>` change. The page output is proven identical to before (§6). |
| **OBE-26** Unused imports and data | **Fixed.** All 4 items listed in the audit were removed. |
| **OBE-27** Artifacts in git, no `.gitignore` | **Partly fixed.** A root `.gitignore` was added. The already-tracked files were **not** untracked, because that changes the index and the repository contents. The command to do it is in §8. |
| **OBE-20** Unused `ObeContext` | **Fixed** (it is an open audit cleanup item). The unreferenced file was deleted, as the audit's fix says. |
| **OBE-21**, **OBE-22** | **Verified already fixed (Phase 3).** Not changed. |
| UTC date display | **Reviewed and deliberately not changed.** It needs a decision (§5). |

## 2. Audit text for each ID (from `PROJECT_AUDIT.md`)

| ID | Audit text (condensed) |
|---|---|
| OBE-20 | "Duplicate, unused DbContext (`ObeContext`)", "a full copy of `AppDbContext`, never registered or used … a maintenance risk". Fix: "Delete it." |
| OBE-21 | "Views render full HTML documents inside the layout". |
| OBE-22 | "Stray `}` rendered in layout output", `_Layout.cshtml:7`. |
| OBE-23 | "Possible null `HttpContext` / nullable warnings": `_Layout.cshtml:4`, `GetAllCollage.cshtml:179,186,193`, `CourseController.cs:32-33`, `ProgramGoalController.cs:35-36`, `CollegeGoalController.cs:16`. Fix: "Use `Context.Session` in views and null-safe access." |
| OBE-26 | "Unused imports and data": `CourseGoalController.cs:3` (`Microsoft.Identity.Client`), `UserController.cs:2-3` (`EntityFrameworkCore`, `IdentityModel.Tokens`), `CollegeGoalController.cs:17` (`ViewBag.CollegeGoals` is set but never used by the view). Fix: "Remove them." |
| OBE-27 | "IDE and build artifacts committed to git; no `.gitignore`": `.vs/` (including Copilot chat sessions), `OBE/bin/`, `OBE/obj/`, `OBE.csproj.user`. Fix: "Add the standard Visual Studio `.gitignore` and `git rm --cached` these folders." |

## 3. What was changed, and why

### 3.1 OBE-23: nullable warnings
Baseline `dotnet build` of `HEAD`: **6 warnings at 4 locations**. Earlier phases had already removed the other audit locations:
- `_Layout.cshtml` now reads claims through `User` (Phase 1).
- The `CourseController` and `ProgramGoalController` warnings were inside the dead `ModelState` blocks removed in Phase 5.

The 4 remaining locations had **one root cause**. The navigations `CollegeGoalProgramGoal.ProgramGoal` and `ProgramGoal.Program` are nullable, because their FK columns are nullable. The compiler cannot carry a `Where(x != null)` check into a following `Select` lambda.

| Location | Before | After |
|---|---|---|
| `Controllers/CollegeGoalController.cs:40` | `.Include(x => x.CollegeGoalProgramGoals).ThenInclude(b => b.ProgramGoal).ThenInclude(c => c.Program)`. `c` is `ProgramGoal?`. This is an expression tree that EF only reads, so nothing is ever dereferenced. | `.Include($"{nameof(CollegeGoal.CollegeGoalProgramGoals)}.{nameof(CollegeGoalProgramGoal.ProgramGoal)}.{nameof(ProgramGoal.Program)}")`. It is the same include path, and `nameof` still checks every name at compile time. EF Core loads it the same way. |
| `Views/CollegeGoal/GetAllCollage.cshtml:179` (`programNames`) | `.Where(b => b.ProgramGoal != null && b.ProgramGoal.Program != null).Select(b => b.ProgramGoal.Program.NameEn)` | `.Select(b => b.ProgramGoal?.Program).OfType<OBE.Models.Program>().Select(p => p.NameEn)` |
| `…GetAllCollage.cshtml:186` (`linkedProgramIds`) | the same pattern with `.Program.Id` | the same pattern with `p.Id` |
| `…GetAllCollage.cshtml:193` (`currentProgramGoalId`) | `.Where(b => b.ProgramGoal != null).Select(b => b.ProgramGoal.Id)` | `.Select(b => b.ProgramGoal).OfType<OBE.Models.ProgramGoal>().Select(pg => pg.Id)` |

`OfType<T>()` drops nulls and returns a non-nullable sequence. The result has the same elements in the same order. The type names are fully qualified because the top-level `Program` class from `Program.cs` has the same name as `OBE.Models.Program`.

### 3.2 OBE-26: unused imports and data
- `Controllers/CourseGoalController.cs`: removed `using Microsoft.Identity.Client;`.
- `Controllers/UserController.cs`: removed `using Microsoft.EntityFrameworkCore;` and `using Microsoft.IdentityModel.Tokens;`. The file uses no type or extension method from either namespace. `Any`, `FirstOrDefault` and `Find` come from `System.Linq` and `DbSet`, and `string.IsNullOrEmpty` is `System`.
- `Controllers/CollegeGoalController.cs`: removed `ViewBag.CollegeGoals = collegeGoals;`. No view reads it; `GetAllCollage.cshtml` uses `Model`. `ViewBag.Programs` and `ViewBag.ProgramGoals` are still used and were kept.

### 3.3 OBE-20: `ObeContext`
`Models/ObeContext.cs` was deleted. Before deleting it, I checked that nothing references it:
- It is not referenced in any `.cs`, `.cshtml` or `.json` file, `Program.cs`, `Migrations/` (all snapshots use `AppDbContext`), or any test harness.
- Its hard-coded credentials had already been removed in Phase 1.

The build is clean without it. As a side effect, `dotnet ef` no longer needs `--context AppDbContext`, because only one context is left. The file can be restored from git if needed.

### 3.4 OBE-27: `.gitignore`
A new `.gitignore` at the repo root ignores:
- `.vs/`, `.idea/` and `.vscode/`
- `*.user`, `*.suo` and the other VS user files
- `[Bb]in/`, `[Oo]bj/`, `[Dd]ebug/` and `[Rr]elease/`
- `TestResults/` and `*.log`
- `appsettings.*.local.json` and `.env`

I checked it with `git ls-files -ci --exclude-standard`. It matches **188 tracked files**, and every one is under `.vs/`, `OBE/bin/` or `OBE/obj/`, or is `OBE.csproj.user`. It matches no source file, view, `wwwroot` asset, migration or report.

A `.gitignore` has no effect on files that are already tracked. **I did not run `git rm --cached`**, because:
- it stages 188 deletions, which changes what your next commit removes from the repository
- you asked for no commits

The Copilot chat sessions in `.vs/OBE/copilot-chat/` would also stay in git **history** even after they are untracked. Removing them from history is a separate decision (§8).

## 4. Files changed

| File | Change |
|---|---|
| `Controllers/CollegeGoalController.cs` | Include path written with `nameof` (OBE-23); unused `ViewBag.CollegeGoals` removed (OBE-26) |
| `Views/CollegeGoal/GetAllCollage.cshtml` | 3 projections changed to null-safe `OfType<T>()` (OBE-23) |
| `Controllers/CourseGoalController.cs` | Unused `using` removed (OBE-26) |
| `Controllers/UserController.cs` | 2 unused `using`s removed (OBE-26). No login, registration or role code changed |
| `Models/ObeContext.cs` | **Deleted** (OBE-20) |
| `/.gitignore` (repo root, **new**) | OBE-27 |
| `/PHASE_7_FINAL_CLEANUP_REPORT.md` (**new**) | This report |

The edited files keep their UTF-8 BOM and LF line endings, as in `HEAD`. Git's "LF will be replaced by CRLF" message comes from the local `core.autocrlf` setting.

**Not mine:** `obj/Debug/net8.0/OBE.AssemblyInfo.cs` and `OBE.AssemblyInfoInputs.cache` show as modified. The only change is the commit-hash stamp, from `b9452b0…` to the current `68c106a…`.
- They were rewritten at 00:45, after the 00:41 commit, while VS Code was running. That points to the IDE's design-time build.
- All of my builds ran in the scratchpad.
- I left them as they are rather than discard a change I did not make. Revert them with `git checkout -- Outcome-Based-Education-OBE-system-main/OBE/obj` if you like. They will stop showing up once `obj/` is untracked (§8).

## 5. Date display review (UTC timestamps): not changed, needs a decision

**Facts measured in this phase:**
- **Serialization:** on real SQL Server, `created_at` (`datetime`) comes back as `DateTimeKind.Unspecified` and is serialized **without `Z`**, for example `"2026-01-02T03:04:05"`. This was measured by the Phase 7 harness.
- **Pages:** the three list pages show only the date:
  - Programs: `formatDate` → `new Date(s).toLocaleDateString()`
  - Courses: `new Date(course.createdAt).toLocaleDateString()`
  - College Goals: `new Date(goal.createdAt).toLocaleDateString()`
- **Browser behaviour:** a string without an offset is parsed as local time. So the page shows the calendar date as stored, and it does not depend on the viewer's time zone. Headless Edge on this machine (UTC+3):

| Stored value | Shown today (no `Z`) | If `Z` were added |
|---|---|---|
| New row, written in UTC by the app: `2026-11-29T22:30` (= 30 Nov 01:30 local) | 11/29/2026 (**one day behind the local date**) | 11/30/2026 (correct) |
| Old row, written in local time before Phase 5 or by `getdate()`: `2026-11-29T23:30` | 11/29/2026 (correct) | 11/30/2026 (**one day ahead, wrong**) |
| Any row stored between 03:00 and 21:00 | same date | same date |

**Why it was not changed:** the table holds a mix of UTC rows (written by the app since Phase 5) and local-time rows (written before that, or by `getdate()` defaults). No column tells them apart.
- Appending `Z` would fix new rows written in the last 3 hours before UTC midnight.
- It would also shift old rows written in the last 3 hours before local midnight.
- Either choice is wrong for one group. The task said not to convert blindly, so the display is unchanged.

The current behaviour is at least stable: every viewer sees the same date. The error is at most one day, and only for records created between 00:00 and 03:00 local time (UTC+3).

**Options for you to decide:**
1. Keep it as is.
2. Convert old rows to UTC once, with a data script. Then render with `Z` (or set `DateTimeKind.Utc` in a value converter) and change the `getdate()` defaults to `getutcdate()`. The default change needs a migration.
3. Show the date in UTC on purpose and label it.

## 6. Tests and results

**Setup:**
- The harnesses are throwaway `WebApplicationFactory` console projects in the session scratchpad. They are **not** added to the repo.
- They run the real pipeline: cookie auth and policies, antiforgery, controllers and Razor views.
- Scratchpad: `C:\Users\User\AppData\Local\Temp\claude\230128e7e2293ec3\43a471b5-7906-4c23-8112-5e0147788447\scratchpad\`
  - `build\` is a copy of the changed sources, checked byte-identical to the repo with `diff -r`. Building there leaves the repo's tracked `bin/obj` untouched.
  - `base\` is `git archive HEAD`, the unchanged code.
  - `p7\` is the new harness. `p7base\` compiles the same `Tests.cs` against `base\`.
  - `prev\p1 p11 p2 p3 p4` and `p5\`, `p6\` are copies of the earlier harnesses, pointed at the new build.
  - Logs are in `logs\`.

| Suite | Database | Result |
|---|---|---|
| **Phase 7** (`p7`) | **EF Core InMemory** | **34/34 passed** |
| **Phase 7** (`p7`, `-- sql`) | **Real SQL Server** 17.0.1000.7, local default instance, Windows auth. Throwaway DB `OBE_P7Test_<guid>`, created with `EnsureCreated` and **dropped afterwards** | **34/34 passed** |
| Phase 7 **baseline** (`p7base`, unchanged `HEAD`) | InMemory / real SQL Server (throwaway, dropped) | **34/34 / 34/34 passed** |
| Phase 1 (re-run) | InMemory | 73/73 |
| Phase 1.1 (re-run) | InMemory | 107/107 |
| Phase 2 (re-run) | InMemory | 50/50 |
| Phase 3 HTTP (re-run) | InMemory | 111/111 |
| Phase 3 **browser** (re-run, headless Microsoft Edge) | page snapshots from the Phase 3 HTTP run (InMemory), `fetch`/`alert`/`confirm` stubbed | 82/82 |
| Phase 4 (re-run) | InMemory | 306/306 |
| Phase 4 (re-run) | **Real SQL Server**, throwaway `OBE_P4Test_<guid>`, dropped | 312/312 |
| Phase 5 (re-run) | InMemory | 167/167 |
| Phase 5 (re-run) | **Real SQL Server**, throwaway `OBE_P5Test_<guid>`, dropped | 176/176 |
| Phase 6 (re-run) | InMemory | 137/137 |
| Phase 6 (re-run) | **Real SQL Server**, throwaway `OBE_P6Test_<guid>`, dropped | 139/139 |

All counts match the Phase 6 report. **No regressions.**

**Harness note:** the first Phase 3 run stopped with `DirectoryNotFoundException`, because its `browser\*.js` helpers had not been copied into this scratchpad. I copied them from the Phase 3 scratchpad and pointed `run-browser.sh` at the new folder, without changing any test logic. The re-run passed.

**The Phase 7 harness** is a behaviour-preservation test. The changes are not meant to change any output, so the baseline is **expected** to pass too. It shows that `HEAD` and the changed code give the same results.
- **Seed:** 2 programs and 3 PLOs (one with `ProgramId = null`). 5 College Goals:
  - one link
  - two links in different programs, plus a link with `ProgramGoalId = null`
  - a link to the PLO with no program
  - only a null link
  - no links
- **Checks, for Admin and for Instructor:**
  - `GET /CollegeGoal/GetAllCollage` returns 200.
  - The `allGoals` JSON is parsed from the page. For every goal, `programNames`, `linkedProgramIds` and `currentProgramGoalId` must equal values computed independently with the **old** code: the lambda `Include` chain plus `Where(!= null).Select(...)`.
  - Explicit expected values, including the null-link cases: `"Physics, Mathematics"` / `[P2,P1]` / first PLO; `""` / `[]` / PLO id; `""` / `[]` / `0`; `"No Programs"`.
  - The department filter still lists both programs (`ViewBag.Programs`), and the PLO dropdown still lists the PLOs (`ViewBag.ProgramGoals`).
  - `createdAt` is serialized exactly as stored.
- The Phase 3 browser checks cover College Goals edit preselecting the linked PLO, which reads `currentProgramGoalId`, and posting `programGoalId`. Both passed.

## 7. Build and warnings

`dotnet build` (SDK 8.0.403) on the scratch copies:

| Code | Result |
|---|---|
| `HEAD` (baseline) | Build succeeded, 0 errors, **6 warnings**, all CS8602: `CollegeGoalController.cs:40` and `GetAllCollage.cshtml:179, 186, 193` |
| Phase 7 | Build succeeded, **0 errors, 0 warnings** |

## 8. Deliberately left untouched

1. **Untracking the artifacts (OBE-27, second half).** When you are ready to commit, run this from the repo root:
   ```sh
   git rm -r --cached --quiet "Outcome-Based-Education-OBE-system-main/.vs" "Outcome-Based-Education-OBE-system-main/OBE/bin" "Outcome-Based-Education-OBE-system-main/OBE/obj" "Outcome-Based-Education-OBE-system-main/OBE/OBE.csproj.user"
   ```
   The files stay on disk. Afterwards, `git ls-files -ci --exclude-standard` should print nothing.
   - **Copilot chat sessions** (`.vs/OBE/copilot-chat/.../sessions/*`) are already on `origin/feature/database-setup` and in history. If they contain anything private, removing them from history needs a history rewrite and a force-push, for example with `git filter-repo`. That is your decision.
2. **UTC date display** (§5). Needs a decision about old local-time rows.
3. **OBE-19 Mark precision and range** (`decimal(18,0)`). Excluded by instruction; it needs a migration.
4. **Delete policy for Programs, Courses and linked records** (OBE-17 business rule). Excluded by instruction. Deletes that the database refuses still return the safe 409 from Phase 5.
5. **DB defaults `getdate()`** and the old local-time rows. Changing them is a schema or data change.
6. **Seen, but not in the audit's OBE-26 list, so not changed:**
   - `_Layout.cshtml` still has `@inject IHttpContextAccessor HttpContextAccessor`, which is no longer used since Phase 1.
   - `CollegeGoalController.GetAllCollage` sets `ViewBag.Programs`, which the College Goals filter still uses. It stays.
7. Remaining items from the Phase 3 and Phase 6 reports that are UI or business decisions:
   - nav highlight
   - placeholder card
   - "Admin Control Panel" subtitle
   - CLO "All" filter
   - developer page opt-in
   - login when the re-hash fails

## 9. Databases

Your `OBE` database was **not modified**. Before and after the test runs I took read-only snapshots: `sys.databases`, the last schema change in `sys.objects`, and the row counts of `users`, `programs`, `courses` and `college_goals`. They are identical:
- the `OBE` create date is 2026-11-22 01:50:55
- the last schema change is 2026-11-22 01:50:56
- every table has 0 rows

All SQL Server tests used throwaway `OBE_P4Test_/P5Test_/P6Test_/P7Test_<guid>` databases created from the EF model, and each one was dropped. Afterwards, `sys.databases` lists only `OBE` among names starting with `OBE`.

## 10. Manual verification still required

1. **College Goals page:** as Admin, open *College Goals*.
   - The Program column shows the same program names as before.
   - The department filter narrows the list correctly.
   - ✏️ preselects the linked PLO.
   - A goal whose PLO has no program shows an empty Program cell. A goal with no links shows "No Programs".
2. **Build in your IDE:** Visual Studio or VS Code should show no CS8602 warnings. `dotnet ef migrations list` should work without `--context`.
3. **Git:** run `git status`. `.gitignore` is new, and `Models/ObeContext.cs` shows as deleted. Run the §8.1 command when you are ready, and check the Copilot sessions before you push.
4. **Decide on §5** (date display) and the other open decisions in §8.
5. **Not tested:** interactive clicking in a real browser, and visual comparison. The browser checks ran in headless Edge with stubbed `fetch`/`alert`/`confirm`.
