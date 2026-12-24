# Phase 10.1 — OBE-08 Legacy Data Audit Report

**Project:** OBE (ASP.NET Core MVC, .NET 8, EF Core 8.0.22, SQL Server)
**Branch:** `feature/database-setup` (HEAD `91ba233`)
**Date:** 2026-11-29
**Scope:** OBE-08 legacy data: links between `CollegeGoal` and `ProgramGoal`
**Mode:** Read-only audit. No code, schema, migrations or data were changed (see §11).

---

## 1. Executive Summary

- **The intended model is clear and correct in the current code.** `college_goal_program_goal` is a join table between `college_goals` and `program_goals`. The current controller writes only validated `program_goals.id` values into it.
- **The historical defect is confirmed in git history.** From `e14abb8` (2026-11-02) until `c4582fb` (2026-11-28 22:56 +03:00), `CreateCollage` took a **Program** ID from a Programs dropdown and stored it in `program_goal_id`. Editing could not repair these links, because the old `UpdateCollage` never touched them.
- **The local database contains no legacy data.** The only user database on the local SQL Server, `OBE`, has **0 rows** in all nine application tables. Identity counters and index-usage statistics show that **no row was ever inserted** into any of them since the database was created by the `InitialCreate` migration (2026-11-22 01:50).
- **Number of suspicious records found: 0.** There are none, because there are no records at all.
- **Legacy corruption is therefore neither confirmed nor ruled out.** The buggy code ran for 20 days. Most of that time (2026-11-02 → 2026-11-22) predates the local database. The schema was scaffolded from an earlier database that is not on this server. If that database, or any other deployment that ran the pre-fix code, still exists, it is where wrong links would be. **That database could not be inspected.**
- **The current code cannot reproduce the OBE-08 defect.** Two low-severity schema gaps remain (no unique pair constraint, nullable FK columns). They are not exercised by the current code.

| # | Finding | Severity | Status |
|---|---|---|---|
| F1 | Pre-fix `CreateCollage` stored a Program ID in `program_goal_id` | High (historical) | **Confirmed** (code history) |
| F2 | Pre-fix `UpdateCollage` could not change or correct the link | Medium (historical) | **Confirmed** (code history) |
| F3 | Wrong links may exist in a database that ran the pre-fix code (pre-2026-11-22 source DB or other deployments) | High if present | **Suspected, unverifiable here** |
| F4 | Local `OBE` database: no legacy links, no orphans, no duplicates | — | **Confirmed** (live SELECTs) |
| F5 | No unique constraint on `(college_goal_id, program_goal_id)` | Low | **Confirmed** (schema); no bad data |
| F6 | `college_goal_id` / `program_goal_id` are nullable | Low | **Confirmed** (schema); no bad data |
| F7 | Mixed time bases in `created_at` (local time before the fix, UTC after OBE-24) | Low | **Confirmed** (code); affects remediation cutoffs only |
| F8 | Editing a legacy goal pre-selects and keeps its existing (possibly wrong) link | Low | **Confirmed** (code); preserves, does not create, bad links |

---

## 2. Scope and Methodology

**Static analysis**
- Entities: `Models/CollegeGoal.cs`, `Models/ProgramGoal.cs`, `Models/CollegeGoalProgramGoal.cs`, `Models/Inputs/CollegeGoalInput.cs`.
- Mapping: `Models/AppDbContext.cs:41-89`.
- Migrations: `Migrations/20261121224914_InitialCreate.cs` (the only migration), `AppDbContextModelSnapshot.cs`.
- Controller and view: `Controllers/CollegeGoalController.cs`, `Views/CollegeGoal/GetAllCollage.cshtml`.
- A repo-wide search for every writer of `CollegeGoalProgramGoal`, plus any `HasData`, `EnsureCreated` or `Migrate()` seeding. Only `CollegeGoalController` writes the table. There is no seeding.
- Git history of the controller and view at `e14abb8`, `b9452b0`, `c4582fb`, `a7e2a08`, `2bfba77` and `d1a4b4e`.
- Prior reports: `PROJECT_AUDIT.md` (OBE-08), `PHASE_2_BUSINESS_LOGIC_REPORT.md`, `PHASE_10_0_DATA_INTEGRITY_AUDIT_REPORT.md` §3.2.

**Live database inspection**
- Target: local SQL Server default instance (`MSSQLSERVER`, running), database `OBE`.
- Authentication: **Windows integrated authentication.** The application's connection string (in `appsettings.json`) was **not read**. No credential was used or displayed.
- Statements: `SELECT` only, against application tables, `sys.*` catalog views, `sys.dm_db_index_usage_stats`, `sys.dm_os_sys_info` and `msdb.dbo.backupset`. Before running, the script was checked for write keywords. The script is kept outside the repo, in the session scratchpad.

---

## 3. Expected Relationship Structure

```
programs (id) 1 ──< program_goals (id, program_id)
                         │
                         │ program_goal_id  (FK, ON DELETE CASCADE)
                         ▼
               college_goal_program_goal (id, college_goal_id, program_goal_id, created_at)
                         ▲
                         │ college_goal_id  (FK, ON DELETE CASCADE)
                         │
                   college_goals (id)
```

- College Goal ⇄ Program Goal is **many-to-many** through `college_goal_program_goal`. The application uses it as **one link per College Goal**: create adds one, and update refuses to change a goal that has more than one.
- **No FK goes from a college goal to `programs`.** A College Goal's program is derived as `link → program_goals.program_id → programs`.
- Live schema matches the migration:
  - `FK__college_g__colle__5812160E` → `college_goals`, CASCADE, enabled, trusted.
  - `FK__college_g__progr__59063A47` → `program_goals`, CASCADE, enabled, trusted.
  - The non-unique indexes are on `college_goal_id` and on `program_goal_id`. The PK is on `id`.
  - `__EFMigrationsHistory` contains only `20261121224914_InitialCreate` (EF 8.0.22).

---

## 4. Historical Findings

### F1 — Program ID stored in `program_goal_id` (confirmed)

| Field | Details |
|---|---|
| Severity | High (historical data correctness) |
| Status | **Confirmed**, from code history |
| Evidence | `e14abb8` and `b9452b0` `CollegeGoalController.CreateCollage(CollegeGoal college, int programId)` → `new CollegeGoalProgramGoal { ProgramGoalId = programId }`. The only check was `programId <= 0`. The view's `<select id="programId">` was filled from `ViewBag.Programs` with `value="@prog.Id"` and posted as `programId`. |
| Active window | From `e14abb8` (2026-11-02 23:21 +03:00) to `c4582fb` (2026-11-28 22:56 +03:00), where the dropdown became `programGoalId` (from `ViewBag.ProgramGoals`) and the server validates `_db.ProgramGoals.Any(pg => pg.Id == programGoalId)`. A deployed instance stayed vulnerable until it was redeployed with `c4582fb` or later. |
| Failure modes | (a) If `program_goals` had **no** row with id = the program ID, the FK rejected the insert. The user saw an error and no row was saved, so **no orphans** were created. (b) If a program goal with that id **existed**, the row was saved and links the College Goal to an **unrelated PLO**, often one in another program. The FK cannot detect this case. |
| Affected tables | `college_goal_program_goal.program_goal_id`. Indirectly: the program shown and filtered for `college_goals` in the UI, and any OBE mapping or report built from that chain. |
| Remediation (recommendation only) | Audit any database that ran pre-`c4582fb` code (§10). Do not auto-correct. |

### F2 — Links could not be corrected through the UI (confirmed)

| Field | Details |
|---|---|
| Severity | Medium (historical) |
| Status | **Confirmed**, from code history |
| Evidence | Pre-fix `UpdateCollage(CollegeGoal college)` loaded the goal with `Find` and copied only Code, titles and descriptions. The view posted `programId`, but the action never bound or used it. |
| Impact | A wrong link created under F1 stayed in place even if the user noticed it and "fixed" it in the edit modal. That edit appeared to succeed. |
| Affected tables | `college_goal_program_goal` |
| Remediation | None for code (fixed in `c4582fb`). It does mean legacy wrong links were never self-corrected by users. |

### F3 — Legacy wrong links in a database not available to this audit (suspected)

| Field | Details |
|---|---|
| Severity | High if such a database is still in use; otherwise none |
| Status | **Suspected, unverifiable** in this environment |
| Evidence | (1) The pre-migration code (`e14abb8`, 2026-11-02) already used EF with SQL Server, and the constraint names (`PK__college___3213E83F…`, `FK__college_g__progr__59063A47`) are SQL-Server-generated names. That indicates the model was **scaffolded from an earlier, script-created database**. (2) That database is not on this server, which has only `OBE`, created 2026-11-22 01:50. (3) No backups of `OBE` are recorded in `msdb.dbo.backupset`. (4) 20 of the bug's 26 days fall before the local database existed. |
| Affected tables | `college_goal_program_goal` in that other database |
| Remediation | Find out whether the original or any shared or production database exists and still holds data. If it does, run the §10 queries there, preferably on a restored copy. |

---

## 5. Current Code Findings

| Check | Result | Reference |
|---|---|---|
| Dropdown values are Program Goal ids | Yes. `<option value="@pg.Id">` over `ViewBag.ProgramGoals`, label `Program — Code: Title` | `GetAllCollage.cshtml:110-118`; `CollegeGoalController.cs:50` |
| Create validates a real Program Goal id | Yes. `programGoalId <= 0 \|\| !_db.ProgramGoals.Any(...)` → 400 | `CollegeGoalController.cs:70-73` |
| Create sets `Id`, timestamps and links from client data | No. `CollegeGoalInput` exposes no links or timestamps, and `Id` is ignored on create (OBE-12) | `CollegeGoalController.cs:79-94`; `CollegeGoalInput.cs` |
| Create writes exactly one link | Yes | `CollegeGoalController.cs:90-94` |
| Update validates `programGoalId` when sent | Yes | `CollegeGoalController.cs:121-124` |
| Update writes a duplicate link | No. A new link is added only when no existing link has that id | `CollegeGoalController.cs:132` |
| Update drops links it cannot show | No. More than one link → 400 | `CollegeGoalController.cs:135-138` |
| Update with `programGoalId` omitted | Links unchanged | `CollegeGoalController.cs:120, 132` |
| Other writers of the join table | None. Delete only cascades | repo-wide search |
| Seeding or auto-migration at startup | None | repo-wide search |

**Conclusion:** the current implementation **cannot** create OBE-08-style links (a non-Program-Goal id) through the application.

Residual observations (low):

- **F5. No unique `(college_goal_id, program_goal_id)` constraint** (`InitialCreate.cs:153-177`, live Q3). The code prevents duplicates, but two concurrent creates or updates, or a direct SQL insert, could add one. *Remediation (later phase):* first confirm there are no duplicates, then consider a unique index.
- **F6. Nullable FK columns** (`CollegeGoalProgramGoal.cs:10-12`, `InitialCreate.cs:158-159`). The code never writes NULL, but the schema allows a link that points nowhere. *Remediation:* after confirming there are no NULLs, consider `NOT NULL`. That needs a migration and is out of scope.
- **F7. Mixed time bases.** Pre-OBE-24 code used `DateTime.Now` (local, +03:00). The current code uses `EntityTimestamps.Now()` (UTC). The column default `getdate()` is server-local time. *Impact:* a remediation cutoff based on `created_at` must allow for a 3-hour skew around the fix date.
- **F8. Legacy links are preserved on edit.** The edit modal pre-selects `currentProgramGoalId`, the first linked PLO (`GetAllCollage.cshtml:194-201, 281-282`). Saving without changing it keeps the existing link, even if it is wrong. The label now shows the PLO's program and code, so a reviewer can spot a mismatch. This does not create new bad data.

---

## 6. Database Inspection Results

**Status:** completed on the local `OBE` database. SELECT only.

| Query | Result |
|---|---|
| Q1 `__EFMigrationsHistory` | 1 row: `20261121224914_InitialCreate`, 8.0.22 |
| Q2 FKs on the join table | 2 FKs, both CASCADE, enabled, trusted; they match the model |
| Q3 Indexes | PK(`id`) unique; `IX_…_college_goal_id` and `IX_…_program_goal_id` non-unique |
| Q4 Row counts | `programs` 0, `program_goals` 0, `college_goals` 0, `college_goal_program_goal` 0 |
| Q5 Id ranges | All NULL (no rows) |
| Q6 Link detail and classification (link id equals a program id) | 0 rows |
| Q7 Orphan / NULL-FK links | 0 rows |
| Q8 Duplicate pairs | 0 rows |
| Q9 College goals with 0 or more than 1 links | 0 rows |
| Q10 Program goals without a valid program | 0 rows |
| Identity `last_value` (`sys.identity_columns`), all 9 tables | **NULL**, so no row has ever been inserted |
| `sys.dm_db_index_usage_stats` | `user_updates = 0` for all application tables. The only write is the `__EFMigrationsHistory` insert at 2026-11-22 01:50:56. The server has been up since 2026-11-22 01:02, so these statistics cover the database's whole life. |
| `msdb.dbo.backupset` for `OBE` | No backups recorded |

**Interpretation:** the local `OBE` database is an empty schema created by the migration. It has never held application data, so it cannot contain OBE-08 legacy damage.

**Limits:**
- I did not read the application's configured connection string, to avoid handling a credential. I did not verify that the app points at this server and database, although the creation time matches `InitialCreate` exactly.
- The pre-migration source database (F3) and any shared, staging or production databases were not reachable and were not inspected.

---

## 7. Confirmed Issues

| ID | Issue | Severity | Evidence | Tables |
|---|---|---|---|---|
| F1 | Pre-fix create stored a Program ID as a Program Goal FK | High (historical) | `git show e14abb8:…/CollegeGoalController.cs` (`ProgramGoalId = programId`); view `programId` select from `ViewBag.Programs` | `college_goal_program_goal` |
| F2 | Pre-fix update ignored the link | Medium (historical) | `git show e14abb8:…/CollegeGoalController.cs` `UpdateCollage` | `college_goal_program_goal` |
| F4 | Local DB is clean (empty, never written) | — | §6 | all |
| F5 | No unique pair constraint | Low | live Q3, migration | `college_goal_program_goal` |
| F6 | Nullable FK columns | Low | model and migration | `college_goal_program_goal` |
| F7 | Mixed local/UTC timestamps | Low | `DateTime.Now` before the fix, `EntityTimestamps.Now()` after | `college_goals`, `college_goal_program_goal` |
| F8 | Edit keeps existing link by default | Low | view lines 194-201, 281-282 | `college_goal_program_goal` |

**Confirmed legacy data corruption: none.** None exists in the only database available.

## 8. Suspected Issues

| ID | Issue | Severity | Why it is only suspected |
|---|---|---|---|
| F3 | Wrong College Goal → PLO links in the original pre-2026-11-22 database, or in any deployment that ran pre-`c4582fb` code | High if present | That database was not available. The bug is proven in code, but whether it produced rows depends on real usage and on id overlap between `programs` and `program_goals` |

## 9. Data Integrity Risks

1. **Silent wrong links (F1/F3).** A wrong link passes every FK and type check, because it is a valid `program_goals.id`. **It cannot be reliably detected by a query.** A link whose `program_goal_id` equals some `programs.id` is only a *candidate*. Correct links can have the same number by coincidence, especially at low ids.
2. **Cascade loss.** Deleting a PLO cascades to its links (FK #2). A wrong legacy link disappears when that unrelated PLO is deleted, and the evidence goes with it. Audit before any bulk delete.
3. **Downstream reporting.** College Goal → PLO → Program and PLO → CLO chains inherit any wrong link.
4. **Re-importing old data.** If data from the original database is ever copied into the new `OBE` database, the wrong links come with it.
5. **Low:** duplicates or NULL links if direct SQL or concurrent requests bypass the controller (F5, F6).

## 10. Recommended Next Steps (recommendations only; none executed)

1. **Find the legacy database.** Ask the team whether the original or any shared, staging or production database that ran code before `c4582fb` still exists. If none does, OBE-08 legacy remediation can be closed as "no affected data."
2. **If it exists**, restore a copy and run the same SELECT-only checks used here (Q6–Q10). For each link, show the College Goal code and title, the linked PLO's code, title and program, and whether `program_goal_id` also equals a `programs.id`.
3. **Human review.** A domain owner marks each link correct or wrong and records the intended PLO. Prioritize links created before the fix (with the 3-hour skew from F7 in mind) where the value matches a program id and the PLO's program differs from that program.
4. **Correct the reviewed links only**, in a later approved phase. Use a script that lists explicit link ids, runs inside a transaction, and runs after a backup. Keep a before/after export. **Never auto-correct by rule.**
5. **Optional hardening** (later phase, needs a migration): a unique index on `(college_goal_id, program_goal_id)` and `NOT NULL` on both FK columns, each after a pre-check query shows zero violations.
6. **Before importing** any old data into the new database, run steps 2–4 on it first.

## 11. Safety Confirmation

- **Source code:** not modified.
- **Database:** only `SELECT` statements were run, against application tables, catalog views, DMVs and `msdb.dbo.backupset`. No `INSERT`, `UPDATE`, `DELETE`, `MERGE`, DDL, `TRUNCATE` or `EXEC` was run.
- **Schema and migrations:** none created, applied or changed. No reset, recreation or seeding.
- **Credentials:** the application connection string was not read or displayed. Windows integrated authentication was used. This report contains no connection strings or secrets.
- **No records were fixed.**
- **Git:** during the audit, nothing was staged, committed or pushed, and this report was the only new file in the working tree. The report was later committed locally on `feature/database-setup` in `3b1b9ad`, separately from the Phase 10.2 changes. It had not been pushed when this line was updated.
