# Phase 10.7 — OBE-08 Legacy Data Status & Closure Assessment

**Project:** OBE (ASP.NET Core MVC, .NET 8, EF Core 8, SQL Server)
**Branch:** `feature/database-setup` (HEAD `dbcb66b`, working tree clean before this phase)
**Date:** 2026-11-29
**Scope:** OBE-08 only: `college_goal_program_goal` rows that may hold a Program ID instead of a ProgramGoal (PLO) ID
**Mode:** Documentation only. Based on existing reports, current source code and Git history. No database access.

Paths are relative to `Outcome-Based-Education-OBE-system-main/OBE/`.

**Evidence labels:**
- **[Confirmed]**: from current code, Git history, or a documented earlier result.
- **[Inferred]**: follows from confirmed facts, under stated conditions.
- **[Unverified]**: needs database inspection or information from the team.

---

## 1. Objective and Scope

Decide the current status of OBE-08 and whether it can be formally closed without inspecting any database.

**In scope:**
- Whether the current code stores correct ProgramGoal IDs.
- When the wrong behaviour existed and when it was fixed.
- Which legacy records could be affected.
- What is still unknown.

**Out of scope:**
- Any other issue (OBE-16, OBE-17, OBE-19 and others).
- Data repair.
- Schema hardening.

**Sources:**
- `PHASE_10_0_DATA_INTEGRITY_AUDIT_REPORT.md` §3.2
- `PHASE_10_1_LEGACY_DATA_AUDIT_REPORT.md`
- `PHASE_10_5_OBE08_REMEDIATION_PLAN_REPORT.md`
- `Controllers/CollegeGoalController.cs`
- `Views/CollegeGoal/GetAllCollage.cshtml`
- `git log` / `git show` on those files

---

## 2. Current Code Status

**The current code stores only validated ProgramGoal (PLO) IDs. [Confirmed]**

| Point | Evidence |
|---|---|
| Create takes a ProgramGoal ID | `CreateCollage(CollegeGoalInput college, int programGoalId)`, `CollegeGoalController.cs:57` |
| Create validates it against `program_goals` | `if (programGoalId <= 0 \|\| !_db.ProgramGoals.Any(pg => pg.Id == programGoalId))` returns 400, `CollegeGoalController.cs:69-73` |
| Create stores it | `ProgramGoalId = programGoalId`, `CollegeGoalController.cs:90-94` |
| Update validates an optional ProgramGoal ID | `CollegeGoalController.cs:120-124` |
| Update replaces the single link with a validated one | It refuses if the goal has more than one link. `CollegeGoalController.cs:131-146` |
| The form offers PLOs, not Programs | `<select id="programGoalId">` is filled from `ViewBag.ProgramGoals`, with labels "Program — Code: Title". `GetAllCollage.cshtml:109-118` |
| No other writer exists | A repo-wide search finds only the two writes in `CollegeGoalController.cs:90, 140`. There is no seed, `HasData` or SQL script that writes this table. |
| No change since the last OBE-08 review | The last commit touching these files is `d1a4b4e`. That commit did not change any ID-mapping line. The working tree was clean when this phase started. |

**The current code cannot reproduce the OBE-08 defect.**

---

## 3. Historical Fix Evidence

From `git log` / `git show` on `Controllers/CollegeGoalController.cs` and `Views/CollegeGoal/GetAllCollage.cshtml` [Confirmed]:

| Commit | Date (+03:00) | Behaviour |
|---|---|---|
| `e14abb8` "init project" | 2026-11-02 23:21 | **Defect introduced.** `CreateCollage(CollegeGoal college, int programId)` stores `ProgramGoalId = programId`. The dropdown is filled from `ViewBag.Programs`. |
| `b9452b0` "Add initial database migration…" | 2026-11-22 01:53 | **Defect still present.** Same signature and the same `ProgramGoalId = programId`. |
| **`c4582fb` "fix view"** | **2026-11-28 22:56** | **Fix.** The signature becomes `int programGoalId`, and `ViewBag.ProgramGoals` is added. The posted value is now a PLO ID. |
| `a7e2a08`, `2bfba77`, `d1a4b4e` | 2026-11-28 23:20 → 2026-11-29 00:54 | Follow-up hardening: validation, UTC timestamps via `EntityTimestamps.Now()`, and edit-link handling. The correct mapping is kept. |

**Defect window in code:** `e14abb8` up to, but not including, `c4582fb`, which is about 26 days.

**Known gaps in this evidence:**
- A commit time is not a deployment time.
- The exact time each environment began running `c4582fb` or later is **[Unverified]**.

**Other confirmed facts about the old code** (from Phase 10.1 and 10.5):
- The old `UpdateCollage` never touched links, so editing could not correct a wrong link.
- The old create added exactly one link per goal.

---

## 4. Legacy Data Risk

**Records that may be affected:** rows in `college_goal_program_goal` created through the UI by pre-`c4582fb` code, in any database that ran that code. [Inferred]

| Type | Description |
|---|---|
| **A1: wrong program** | The stored value X is the ID of the chosen Program, and it happens to match a PLO that belongs to another program. The goal appears under the wrong program. **High** severity. |
| **A2: right program by coincidence** | PLO X belongs to Program X. The program shown is right, but the user never chose that PLO. **Medium** severity. |
| **A3: intended program deleted** | Program X no longer exists, so the user's intent cannot be recovered. **High** severity. |
| **C: kept on later edit** | An old goal was re-saved after the fix without changing its pre-selected PLO. It still holds the old link. |
| **D: boundary** | The link was created near the deployment time of the fix, so it is unclear which code wrote it. |
| **E: lost by cascade** | The wrong link was removed when PLO X was deleted. The goal now has no links. |
| **F: outside the app** | Manual SQL or an import. None exists in the repo; whether it happened is unknown. |

**Key points:**
- Every pre-fix UI link was wrong in intent, whatever its numeric value, because the user picked a **Program**, not a PLO. [Inferred]
- The correct PLO cannot be derived from the data. Any automatic repair is therefore rejected (Phase 10.5 §6.1, R5).
- Where any affected data would be:
  - **Local `OBE` database:** Phase 10.1 found 0 rows in all application tables, and evidence that no row had ever been inserted since it was created by `InitialCreate` (2026-11-22 01:50). That result is documented earlier and was **not re-checked** in this phase.
  - **Possible other databases:**
    - the pre-migration source database the model was scaffolded from;
    - any shared, test or production deployment that ran the old code.

    Whether these exist is **[Unverified]**.

---

## 5. Remediation Plan (summary of Phase 10.5, not repeated)

1. Identify the environments that ran pre-fix code. If none hold data from that period, **close as "no affected data"**.
2. Back up each affected database, and fix the deployment cut-off time of `c4582fb` for each environment.
3. Classify the links with read-only queries on a restored copy (Phase 10.5 §5). Export them with the original stored value, which is the only record of what the user intended.
4. A domain owner reviews each A1, A2, A3 and D link.
5. Correct the links:
   - **R1:** through the current UI. Preferred.
   - **R2:** a reviewed, ID-specific `UPDATE` inside a transaction.
   - **R3:** remove the link.
   - **R4:** keep it and document the decision.

   No automatic rule-based repair.
6. Do no bulk deletes of Programs or PLOs before the review, because the cascade destroys evidence (type E).

---

## 6. What Remains Unverified

| # | Open question | Why it matters |
|---|---|---|
| U1 | Does any database other than the local `OBE` database exist that ran pre-`c4582fb` code, such as the pre-migration source database or a deployment? | **This is the deciding question.** If the answer is "no", OBE-08 closes. |
| U2 | Is the local `OBE` database still empty of legacy rows? | The Phase 10.1 result is documented but was not re-checked here. |
| U3 | When was `c4582fb` or later deployed in each environment? | Needed to separate pre-fix links from post-fix links. |
| U4 | How many links fall into A1, A2, A3, D and E? | Needs read-only queries on each affected database. |
| U5 | Was data entered or imported outside the application? | Type F. Only the team or import logs can answer. |
| U6 | Did the pre-migration database have the FK on `program_goal_id`? | Determines whether orphan values could exist there. The generated constraint names suggest it did, but this is unverified. |
| U7 | Were wrong links lost through the cascade? | Can only be fully answered from older backups. |
| U8 | Which PLO was intended for each affected goal? | Only human review can answer this, never the data. |

**None of these questions can be answered from code, Git history or existing reports alone.**

---

## 7. Closure Decision

**Classification: _Resolved in code; legacy data status unknown / pending data review._**

**Reasons it cannot be fully closed:**
- The fix is confirmed in code (`c4582fb`) and in the current source (§2). [Confirmed]
- The only database ever inspected (local `OBE`, Phase 10.1) had no data, so it holds no affected rows. [Confirmed, earlier phase]
- The defect window (2026-11-02 → 2026-11-28) mostly predates that local database (created 2026-11-22). Pre-fix code may have written data elsewhere. [Confirmed]
- No existing evidence shows that no other affected database exists (U1). Closing the issue fully would therefore assume something that has not been shown.

**Paths to full closure. Either is enough:**
1. **Without database access:** the team states in writing that no database other than the empty local `OBE` database ever ran pre-`c4582fb` code, or that any such database has been discarded. OBE-08 can then close as "resolved in code; no affected data", with that statement recorded as the evidence.
2. **With authorized database access:** the steps in §8 find no A1, A2, A3 or D rows, or every such row has been reviewed and corrected.

**Recorded state until then:**
- **Code:** closed.
- **Data:** open, pending U1.
- **Code change needed:** none.

---

## 8. Future Authorized Verification Steps

Run these only after database access is explicitly authorized. Use a restored backup copy or a read-only login. Run `SELECT` statements only. Never display credentials.

1. **List environments (no DB access).** Ask the team to name every database that ran code older than `c4582fb`, and when each one started running `c4582fb` or later. If no database other than the local one is named, apply closure path 1 in §7 and stop.
2. **Re-confirm the local `OBE` database.** Use Windows integrated authentication, without reading the app connection string. Run:

   ```sql
   SELECT COUNT(*) FROM college_goal_program_goal;
   SELECT COUNT(*) FROM college_goals;
   ```

   If both counts are 0, the local database is clean.
3. **For each affected database:**
   - Take a full backup and confirm it restores.
   - Restore it to an isolated copy.
4. **Identify the copy:** run `DB_NAME()`, read its create date, and read `__EFMigrationsHistory` if the table exists. Check the FKs on `college_goal_program_goal` through `sys.foreign_keys` (U6).
5. **Classify the links.** Run the read-only queries in Phase 10.5 §5:
   - query 1 for the A1, A2, A3, B and D classification, using that environment's real deployment cut-off and a ±3 h margin for the local-time/UTC switch;
   - query 2 for goals with no links (type E);
   - query 3 for nulls, duplicates and goals with more than one link.
6. **Export the evidence:** save the result as CSV, including `stored_value`, before any change. Keep it as the audit record.
7. **Decide:**
   - If there are no A1, A2, A3 or D rows, close OBE-08 as "no affected data".
   - Otherwise, hand the export to a domain owner for per-link review (Phase 10.5 §6.0, step 6).
8. **Correct the data, in a separate approved phase:** R1, R2, R3 or R4 as listed in Phase 10.5 §6.1. Then re-run step 5 to confirm no unreviewed A1, A2 or A3 rows remain, and close OBE-08.

---

## 9. Confirmation of Restrictions

In this phase:
- **No database connection** of any kind.
- **No SQL executed.** The statements above are proposals only.
- **No connection strings, credentials, secrets or environment variables** read.
- **No application source, view, model or configuration** changes.
- **No migrations** created or applied.
- **No tests, runtime checks or builds** run.
- **No Git write operations:** no stage, commit or push. Only read-only `git log`, `git show`, `git ls-files` and `git status` were used.
- **No legacy data** inferred into corrections or repaired.

**Only file created:** `PHASE_10_7_OBE08_LEGACY_DATA_STATUS_REPORT.md` (repository root).
