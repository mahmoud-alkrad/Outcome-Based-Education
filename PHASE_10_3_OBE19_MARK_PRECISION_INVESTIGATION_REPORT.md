# Phase 10.3 — OBE-19 Mark Precision: Read-Only Investigation

**Project:** OBE (ASP.NET Core MVC, .NET 8, EF Core 8.0.22, Microsoft.Data.SqlClient 5.1.6, SQL Server)
**Branch:** `feature/database-setup` (based on HEAD `0dc7052`)
**Date:** 2026-11-29
**Scope:** OBE-19, decimal precision of the course mark
**Mode:** **Read-only investigation.**
- No database was connected.
- No migrations were created or applied.
- No source or configuration files were modified.
- No tests or scenarios were run.
- The only file created is this report.

Paths are relative to `Outcome-Based-Education-OBE-system-main/OBE/` unless stated otherwise. Line numbers are from HEAD `0dc7052`.

Labels used:
- **[Confirmed]**: established from code, schema or package metadata.
- **[Potential]**: plausible from the code but not observed at runtime.
- **[Recommendation]**: proposed, not implemented.

---

## 1. Executive Summary

- **The app has one mark field:** `Course.Mark`, `decimal?` (`Models/Course.cs:22`). It is stored in `courses.mark`, which is `decimal(18, 0)` in all three places that define it: the model (`Models/AppDbContext.cs:104-106`), the migration (`Migrations/20261121224914_InitialCreate.cs:63`) and the model snapshot (`Migrations/AppDbContextModelSnapshot.cs:128-130`). **[Confirmed]**
- **Fractional marks are accepted all the way to the database and then lost there.** **[Confirmed]**
  - The input (`Views/Course/GetAllCourse.cshtml:138`) has no `step`, but the browser's form validation never runs, because the Save button (line 147) sits outside `<form id="courseForm">` (lines 107-143).
  - The client check (line 295) only rejects empty or non-numeric values.
  - Model binding (`decimal?`) and server validation (`Validation/InputValidation.cs:50`) both accept `87.5`.
  - The column has **scale 0**, so it cannot hold a fraction.
- **Whether a fraction is rounded or truncated is not verified.** It depends on how SqlClient 5.1.6 and SQL Server convert a scaled value into a scale-0 parameter or column. **[Potential]**: needs a runtime characterization test.
- **Most important risk: pass/fail can flip at the 50 boundary.** The view colors a mark below 50 as fail and 50 or above as pass (`GetAllCourse.cshtml:217-222`). If storage **rounds**, a mark of 49.5 is stored as 50 and shown as a **pass**. That is a silent change to the outcome, not just to the displayed value. **[Potential]**
- **Existing data:** the Phase 10.1 audit (2026-11-29) found **0 rows** in every table of the local `OBE` database, `courses` included, so nothing was lost there at that time. This phase did not connect to any database, so that evidence was not re-checked. Other deployments are unknown. A lost fraction **cannot be recovered** from the database; only a source record or backup taken before the save would have it.
- **[Recommendation]** Target **`decimal(5,2)`**, together with server validation for a 0–100 range and at most 2 decimal places, and `step="0.01" min="0" max="100"` on the input. This needs two things first: a business decision that marks are out of 100, and a read-only check that no stored value is 1000 or more. If either fails, use **`decimal(20,2)`**, which keeps all 18 integer digits and is always lossless. **Changing the column type requires a migration, which belongs in a separate, approved implementation phase.**

## 2. Scope and Files Inspected

| File | What was checked |
|---|---|
| `Models/Course.cs` | `Mark` property type |
| `Models/AppDbContext.cs` | `Course` mapping, `HasColumnType` for `Mark` |
| `Migrations/20261121224914_InitialCreate.cs` | `courses.mark` column definition |
| `Migrations/20261121224914_InitialCreate.Designer.cs` | Migration target model for `Mark` |
| `Migrations/AppDbContextModelSnapshot.cs` | Current snapshot for `Mark` |
| `Controllers/CourseController.cs` | `ValidateCourse`, `CreateCourse`, `EditCourse`, `GetAllCourse` |
| `Validation/InputValidation.cs` | `IsValidMark`, `MarkColumnLimit`, `InvalidMarkMessage`, `TrySaveChanges` |
| `Views/Course/GetAllCourse.cshtml` | Input control, client validation, submit, serialization, display, pass/fail coloring |
| `Views/Shared/_Layout.cshtml` | `safeCell` (how the value is rendered) |
| `Program.cs`, `OBE.csproj`, `appsettings*.json`, `Properties/launchSettings.json` | Culture / localization configuration; package versions |
| `obj/project.assets.json` | Resolved SqlClient version (5.1.6) |
| Git history (`e14abb8`, `b9452b0`, `2bfba77`, `d1a4b4e`, `91ba233`) | When `decimal(18, 0)` and the mark validation appeared |
| `PHASE_10_0_DATA_INTEGRITY_AUDIT_REPORT.md` §3, `PHASE_10_1_LEGACY_DATA_AUDIT_REPORT.md` §6 | Prior findings and data evidence (repo root) |

The search covered every `.cs`, `.cshtml` and `.js` file outside `bin/`, `obj/` and `wwwroot/lib/` for `Mark`, `mark` and `decimal`. **`Course.Mark` is the only mark, grade or score value in the application.** `ProgramGoalCourseGoal.CorrelationLevel` is a `string`, not a number, and is out of scope.

## 3. End-to-End Mark Data Flow

| # | Stage | Code | Behavior with `87.5` |
|---|---|---|---|
| 1 | Input control | `GetAllCourse.cshtml:138` `<input type="number" id="Mark" required>` | Accepts `87.5`. With no `step`, the default step is 1, so the browser flags a *step mismatch*. But `.value` still returns `"87.5"`, and the mismatch is never enforced (row 3). **[Confirmed by code]** |
| 2 | Client check | `GetAllCourse.cshtml:288, 295-298` | Rejects only `''` or `NaN`, so `"87.5"` passes. **[Confirmed]** |
| 3 | Native constraint validation | Button `:147` is outside `<form>` `:107-143`; `saveCourse()` (`:282`) builds the request itself; no `checkValidity` / `reportValidity` anywhere | Never runs. `required`, `step`, `min` and `max` are not enforced by the browser. **[Confirmed]** |
| 4 | Request | `GetAllCourse.cshtml:303` `formData.append('Mark', mark)`, `fetch` POST `:315-319` | Sends the raw string `"87.5"`. A `type="number"` input always gives a `.` separator, whatever the browser locale. **[Confirmed]** |
| 5 | Model binding | `CourseController.cs:54` / `:85` parameter `decimal? Mark` | Parsed with the server's **current culture**. No localization or culture setup exists (searched `Program.cs`, the csproj, appsettings and launchSettings). On the inspected machine the culture is `en-US`, so `.` is the decimal separator and the result is `87.5m`. Empty or non-numeric input becomes `null`. **[Confirmed for en-US; other cultures: see §7, P-3]** |
| 6 | Server validation | `CourseController.cs:35` → `InputValidation.cs:50` `IsValidMark`: `mark.HasValue && Math.Abs(mark.Value) < MarkColumnLimit` (`:37`, 10¹⁸) | Passes. There is **no** range check and **no** scale check. **[Confirmed]** |
| 7 | Entity | `CourseController.cs:70` (create) / `:106` (edit) | `Course.Mark = 87.5m` in memory. **[Confirmed]** |
| 8 | EF mapping | `AppDbContext.cs:104-106` `HasColumnType("decimal(18, 0)")` | The parameter is typed with scale 0. **[Confirmed]** |
| 9 | Database column | `InitialCreate.cs:63` `type: "decimal(18,0)"` | **Scale 0: the fraction cannot be stored.** Whether the value becomes 87 or 88 is **not verified** (§7, P-1). **[Confirmed: fraction lost]** |
| 10 | Edit response | `CourseController.cs:116` `return Ok(course)` | Returns the in-memory `87.5`, not what the database stored. The client ignores the body and reloads (`GetAllCourse.cshtml:324`), so **this has no visible effect today**. **[Confirmed]** |
| 11 | Retrieval | `CourseController.cs:48` `_db.Courses...ToList()` | Reads the stored integer value. **[Confirmed]** |
| 12 | Serialization | `GetAllCourse.cshtml:161-170` `Json.Serialize(...)`, `mark = x.Mark` | A JSON number, unchanged. **[Confirmed]** |
| 13 | Display | `GetAllCourse.cshtml:234` `safeCell(course.mark, …)` → `_Layout.cshtml:329` `String(value)` | Shown as is, with no formatting, rounding or fixed decimals. **[Confirmed]** |
| 14 | Pass/fail color | `GetAllCourse.cshtml:213-222` `parseFloat`; `< 50` → `mark-fail`, otherwise `mark-success` | Uses the **stored** value. **[Confirmed]** |
| 15 | Edit modal pre-fill | `GetAllCourse.cshtml:269` | Shows the stored integer. Re-saving sends the integer. **[Confirmed]** |

## 4. Current Data Types and Precision/Scale

| Location | Definition | Reference |
|---|---|---|
| Entity | `public decimal? Mark { get; set; }` | `Models/Course.cs:22` |
| EF model | `.HasColumnType("decimal(18, 0)")`, `.HasColumnName("mark")` | `Models/AppDbContext.cs:104-106` |
| Migration | `mark = table.Column<decimal>(type: "decimal(18,0)", nullable: true)` | `Migrations/20261121224914_InitialCreate.cs:63` |
| Migration designer | `HasColumnType("decimal(18, 0)")` | `Migrations/20261121224914_InitialCreate.Designer.cs:131-133` |
| Model snapshot | `HasColumnType("decimal(18, 0)")` | `Migrations/AppDbContextModelSnapshot.cs:128-130` |
| `HasPrecision` | **Not used anywhere** | repo-wide search |
| Server-side limit | `MarkColumnLimit = 1_000_000_000_000_000_000m` (10¹⁸), "at most 18 integer digits" | `Validation/InputValidation.cs:36-37` |
| Live database | **Not inspected in this phase** | — |

**What the app allows vs what it stores [Confirmed]**
- **Allowed:** any number `x` with `|x| < 10¹⁸`, with any number of decimal places, including negatives and values above 100.
- **Stored:** integers only, 18 digits, range ±999,999,999,999,999,999.

**History [Confirmed]:**
- `decimal(18, 0)` has been there since the first commit (`e14abb8`, 2026-11-02, scaffolded from the database). It was carried into `InitialCreate` (`b9452b0`).
- Originally the parameter was a non-nullable `decimal Mark`, so an empty value bound as 0. Later commits (`2bfba77`, `91ba233`) changed it to `decimal?` and added `IsValidMark`. That fixed the "empty becomes 0" problem but left the precision unchanged. This matches `PHASE_10_0_DATA_INTEGRITY_AUDIT_REPORT.md` §3.4.

## 5. Input and Validation Findings

| ID | Finding | Status |
|---|---|---|
| V-1 | No `step` on the mark input (`GetAllCourse.cshtml:138`). The default step is 1, but it is not enforced (V-2) | Confirmed |
| V-2 | The browser's constraint validation never runs: the Save button is outside the form, and nothing calls `checkValidity()` (`:107-147, 282`). `required` is effectively replaced by the manual check at `:295` | Confirmed |
| V-3 | No `min` / `max` on the input, and no range rule on the server. `IsValidMark` checks only for null and the 10¹⁸ limit. The code comment says no range rule exists in the project (`InputValidation.cs:48-49`) | Confirmed |
| V-4 | No scale check on the server. Values with any number of decimals pass validation and are then reduced by the database | Confirmed |
| V-5 | Edge case: a value just under the limit with a fraction, for example `999999999999999999.6`, passes `IsValidMark`. If storage rounds, it becomes 10¹⁸, which needs 19 digits. SQL Server would then raise an overflow, `TrySaveChanges` would catch the `DbUpdateException`, and the user would get a 409 with the generic save message | Potential (unrealistic input; not run) |
| V-6 | The client and server checks agree on empty or non-numeric input: both reject it, the server with 400 and `InvalidMarkMessage` | Confirmed |

## 6. Calculations and Display Findings

| ID | Finding | Status |
|---|---|---|
| C-1 | **No arithmetic** is done on marks anywhere: no sums, averages, weights or conversions. The only use is the pass/fail comparison `< 50` | Confirmed |
| C-2 | `parseFloat(course.mark)` (`:213`) turns the JSON number into a JS double. For decimals in the recommended ranges this is exact enough. It is not a source of loss | Confirmed |
| C-3 | Display uses `String(value)` with no `toFixed`, so `87.5` would show as `87.5`, and `87.50` (from `decimal(5,2)`) would serialize as `87.5`. No display change is needed for scaled values | Confirmed (code); runtime display not tested |
| C-4 | The **pass threshold of 50** lives only in the view (`:218`). The server has no pass/fail logic | Confirmed |
| C-5 | The `EditCourse` response body (`:116`) holds the unsaved in-memory value. It is harmless today because the page reloads. It would mislead any future client that reads the body | Confirmed (latent) |

## 7. Confirmed Issues vs Potential Risks

### Confirmed issues

| ID | Issue | Severity | Evidence |
|---|---|---|---|
| I-1 | `courses.mark` has scale 0, so fractional marks cannot be stored | **High** (correctness of academic data) | §4: model, migration, snapshot |
| I-2 | The app accepts fractional marks without warning and reports success (`200`, "Saved Successfully!") while the database keeps a different value | **High** | §3 rows 1-9; `GetAllCourse.cshtml:322` |
| I-3 | No range or scale validation exists on either the client or the server | Medium | V-3, V-4 |
| I-4 | A lost fraction cannot be recovered from the database | Medium (data recovery) | Scale 0 keeps no residue |

### Potential risks (not observed at runtime)

| ID | Risk | Why it is only potential | How to confirm |
|---|---|---|---|
| P-1 | **Rounding vs truncation.** `87.5` may be stored as 88 (rounded) or 87 (truncated). EF sets parameter facets from the column type, and the result depends on SqlClient 5.1.6 and SQL Server conversion behavior | Not run; behavior not verified in this phase | Characterization test R-0 on a test database |
| P-2 | **Pass/fail flip at 50.** If P-1 is rounding, 49.5 is stored as 50 and shown as a pass (C-4). If it is truncation, 50.5 stays a pass and 49.9 stays a fail, so the classification is preserved but the value is still wrong | Depends on P-1 | R-0, R-6 |
| P-3 | **Culture-dependent parsing.** The binder uses the server's current culture (§3 row 5), and no culture is set. On a host whose decimal separator is `,`, the `.` from the browser could fail to bind (giving 400) or be read as a thousands separator. In the worst case `87.5` could become `875` | Inspected host is `en-US`; the deployment host's culture is unknown | R-11 with the server culture set to, e.g., `de-DE` / `fr-FR` / `ar-SA` |
| P-4 | **Existing rows in other databases** may already have lost fractions | The only local evidence is the 0-row result from Phase 10.1; other databases are unknown | Read-only inspection (§9 step 2) on each environment |
| P-5 | **Overflow at the limit** (V-5) | Unrealistic input | Not needed beyond R-10 |

**Not assumed:** this report does not claim that any stored value has actually been rounded or truncated. No data was inspected in this phase.

## 8. Recommended Precision

**[Recommendation] Target: `decimal(5,2)`, together with validation.**

| Option | Integer digits | Scale | Fits | Lossless widening from `(18,0)`? | Notes |
|---|---|---|---|---|---|
| **`decimal(5,2)`** (preferred) | 3 | 2 | −999.99 … 999.99 | **Only if every stored value has \|mark\| < 1000** | 5 bytes. Matches a 0–100 mark with two decimals. Needs a business decision on the scale and a data pre-check |
| `decimal(20,2)` (fallback) | 18 | 2 | Same integer range as today | **Always** | 13 bytes. No business decision needed. Keeps the current (unrealistic) integer limit |
| `decimal(18,2)` | 16 | 2 | ±10¹⁶ | Only if \|mark\| < 10¹⁶ | Not recommended: narrows the integer digits without tightening them to a meaningful range |
| `float` / `real` | — | — | — | — | **Not recommended:** binary floating point cannot represent values like 0.1 exactly |

**Why scale 2:** two decimals cover the usual partial marks (`.5`, `.25`, `.75`) and percentages. **Validation must reject more than 2 decimals.** Otherwise the column would silently round the third decimal and recreate this issue at a smaller scale.

**Code changes that would go with the column change (not implemented):**
1. `AppDbContext.cs:105`: `HasColumnType("decimal(5, 2)")` or `HasPrecision(5, 2)`, then a new migration.
2. `InputValidation.cs:36-50`:
   - Replace `MarkColumnLimit` with a range check, 0 ≤ mark ≤ 100 if that is confirmed.
   - Add a scale check (`decimal.Round(m, 2) == m`).
   - Update the comment and `InvalidMarkMessage`.
3. `GetAllCourse.cshtml:138`: `step="0.01" min="0" max="100"`, mirrored in the client check at `:295`.
4. Optionally, configure a request culture explicitly, or bind the mark with invariant culture, to remove P-3.

**Decision needed first:** confirm with the product owner that a mark is out of 100 and what precision is wanted. The pass threshold of 50 suggests a 0–100 scale, but nothing in the code says so.

## 9. Migration and Data-Safety Plan (proposed, not executed)

**Risks**

| Risk | Detail |
|---|---|
| Overflow on narrowing | `ALTER COLUMN mark decimal(5,2)` fails (arithmetic overflow) if any row has \|mark\| ≥ 1000. The statement is atomic, so it fails as a whole and no data changes, but the deployment stops |
| Lossy rollback | A `Down` migration back to `decimal(18,0)` would round away every fraction saved after the upgrade. The rollback is **not** lossless |
| Locking | Changing the column type is a size-of-data operation on `courses` and needs a schema-modification lock. It is quick at current sizes but should run in a quiet window |
| Migration history drift | The target database must already have `20261121224914_InitialCreate` in `__EFMigrationsHistory`. Otherwise `database update` tries to recreate the tables |
| Lost fractions stay lost | The migration does **not** restore fractions already lost; those need source records |
| Code and schema mismatch | Deploying code that accepts 2 decimals before the column changes would keep losing data. Deploy schema and code together, schema first |

**Pre-migration checklist**
1. **Back up** each target database (full backup) and confirm it can be restored.
2. **Inspect the data, read-only**, in each environment:
   - Row count and how many marks are NULL.
   - `MIN(mark)` and `MAX(mark)`.
   - Rows with `ABS(mark) >= 1000`; these block `(5,2)`.
   - Rows outside 0–100; these would fail the new validation on their next edit.
3. **Confirm the migration history:** `SELECT MigrationId FROM __EFMigrationsHistory` lists `InitialCreate`.
4. **Generate the migration and its SQL script without applying it:** `dotnet ef migrations add …`, then `dotnet ef migrations script`. Review that the script contains only the `ALTER COLUMN` for `courses.mark` (plus the history insert).
5. **Rehearse on a separate test database** (for example a new `OBE_Phase10_3_Test`, created the same way as in Phase 10.2 M-3):
   - Apply the script.
   - Check the column with `INFORMATION_SCHEMA.COLUMNS` (`NUMERIC_PRECISION`, `NUMERIC_SCALE`).
   - Run §10.
6. **Run R-0 before the change** to record the current rounding/truncation behavior (P-1).
7. **Apply to the real database** in a maintenance window, with the backup at hand. Deploy the matching code and validation together.
8. **Verify afterwards:** check the column type, compare integer values before and after (identical), and run R-1…R-8 against the real app.

## 10. Regression Test Plan (proposed, not run)

Run these on a test database first. A row marked "after" depends on the recommended changes.

| ID | Scenario | Expected |
|---|---|---|
| R-0 | **Before the change:** create a course with mark `87.5`, then read it from the database | Records today's behavior: 87 or 88 (answers P-1) |
| R-1 | Create with `87.5` | Stored `87.50`; shown as `87.5`; edit modal pre-fills `87.5` |
| R-2 | Create with `87.25` and `0.01` | Stored exactly |
| R-3 | Create with `0` and `100` | Accepted (boundaries) |
| R-4 | Create with `87.555` (3 decimals) | **400** with the mark message (after the scale check); nothing saved |
| R-5 | Create with `-1` and `100.01` | **400** (after the range check) |
| R-6 | Pass/fail boundary: `49.99`, `49.5`, `50`, `50.01` | Red, red, green, green; no flip |
| R-7 | Edit an existing course without changing the mark | No change; `UpdatedAt` not bumped |
| R-8 | Edit only the mark, from `87.5` to `87.75` | Stored `87.75`; `UpdatedAt` bumped |
| R-9 | Empty mark and `abc` | Client alert; a direct POST returns 400 (existing behavior kept) |
| R-10 | Very large value (`1000`, `1e18`) | 400 (after the range check); no 409 or 500 |
| R-11 | Server culture set to `de-DE` (or `fr-FR` / `ar-SA`), post `87.5` | Bound as `87.5`, not `875` or a 400 (answers P-3) |
| R-12 | Migration rehearsal: integer marks that existed before the migration | Identical afterwards (`87` → `87.00`) |
| R-13 | Browser: the input accepts `87.5` with no step warning | `step="0.01"` present; no browser validation message |

## 11. Files Changed

| File | Change |
|---|---|
| `PHASE_10_3_OBE19_MARK_PRECISION_INVESTIGATION_REPORT.md` (repo root) | **New.** This report |

**No source code, views, models, `AppDbContext`, migrations, snapshot, configuration or other reports were modified.**

## 12. Git Status

- **Before this phase:** branch `feature/database-setup`, HEAD `0dc7052`, in sync with `origin/feature/database-setup`, working tree clean.
- **After this phase:** only this report is new, untracked (`?? PHASE_10_3_OBE19_MARK_PRECISION_INVESTIGATION_REPORT.md`). Nothing is modified, nothing is staged, and no commit, push, checkout or reset was done.

**Safety confirmation**
- Read-only investigation.
- No database connected.
- No migrations created or applied.
- No source or configuration files modified.
- No tests or scenarios run.
- No credentials or connection strings read or included. Culture was checked through `Get-Culture` only.
