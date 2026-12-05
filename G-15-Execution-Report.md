# G-15 — Execution Report: Approved Minimal Test Data Setup

Date: 2026-11-30 · Target: SQL Server `DESKTOP-JB6SO1P` (local default instance), database **`OBE`**

## Final outcome (after the approved retry): **COMPLETED and VERIFIED.**

- **Committed rows:** 1 program and 2 courses, and nothing else (§8).
- **First attempt:** it failed and rolled back.
- **Retry:** it ran the **identical** script (same SHA-256) with `sqlcmd -I`, as you approved, and committed.
- Sections 1–7 below record the first attempt unchanged. **§8 records the retry.**

## First attempt outcome: **NOT COMPLETED. BLOCKED by a SET-option error. Nothing was inserted.**

- The approved script was executed once.
- SQL Server rejected the **first** `INSERT` with error **1934**, which requires `QUOTED_IDENTIFIER` ON.
- The transaction was **rolled back**, as the database verification proves: 0 rows, identities unused, no open transactions.
- Per the phase rules (stop on unexpected conditions; do not assume), the script was **not** re-run, modified or worked around.

---

## 1. Planned actions

1. Verify the target is exactly `OBE`.
2. Verify the backup.
3. Confirm all tables are empty and the schema is as expected.
4. Extract the approved G-14 script verbatim and compare it with the draft.
5. Execute it once, inside a transaction with `XACT_ABORT`.
6. Verify the 3 new rows (`TEST-OBE-P1`, `TEST-OBE-C1`, `TEST-OBE-C2`) and the before/after counts of every table.

## 2. Actions actually executed

| # | Action | Result |
|---|---|---|
| 1 | Read-only check (`sqlcmd -S . -E -C -d OBE`): `DB_NAME()`, `@@SERVERNAME` | `OBE`, `DESKTOP-JB6SO1P` ✅ |
| 2 | Backup check in `msdb.dbo.backupset` | Latest **full** backup (`type = D`) of `OBE`: started and finished 2026-11-30 23:02:02, `is_copy_only = 0`, `is_damaged = 0`, 4.77 MB, file `C:\Program Files\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSQL\Backup\OBE.bak` ✅ |
| 3 | `RESTORE VERIFYONLY FROM DISK = N'…\OBE.bak'` (read-only integrity check; restores nothing) | "The backup set on file 1 is valid." ✅ |
| 4 | Pre-execution state (counts, identity, migrations, schema, triggers) | See §3 "Before". All application tables 0 rows; identities never used; both migrations present; `dbo.programs` and `dbo.courses` exist; 0 triggers ✅. **No existing records**, so no stop condition |
| 5 | Script extraction | The single ```sql block of `PHASE_G14_SAFE_TEST_DATA_PLAN.md` was extracted **byte-for-byte, with no edits** to the scratchpad file `g15_bootstrap.sql`: 77 lines, UTF-8, SHA-256 prefix `b0dbbf26cec11b4c` |
| 6 | Comparison with the approved draft | **Identical**: the file *is* the draft block. Statement inventory: exactly 3 write statements, `INSERT INTO dbo.programs` ×1 and `INSERT INTO dbo.courses` ×2. **0** `UPDATE` / `DELETE` / `TRUNCATE` / `DROP` / `ALTER` / `MERGE` / `EXEC` / `CREATE` / `GRANT`; no `users` rows; codes limited to `TEST-OBE-P1/C1/C2` ✅ |
| 7 | **Execution:** `sqlcmd -S . -E -C -l 10 -b -f 65001 -W -s "\|" -i g15_bootstrap.sql` | ❌ **Failed** (exit code 1). Output below |
| 8 | Post-failure verification (read-only) | Rollback confirmed (§3 "After") |

**Deviation from the preferred method:** SSMS was not available to this session, so the script was run with `sqlcmd`. This was the run command written in the approved draft's header.

### Execution output (complete)

```
Changed database context to 'OBE'.
Msg 1934, Level 16, State 1, Server DESKTOP-JB6SO1P, Line 33
INSERT failed because the following SET options have incorrect settings: 'QUOTED_IDENTIFIER'.
Verify that SET options are correct for use with indexed views and/or indexes on computed columns
and/or filtered indexes and/or query notifications and/or XML data type methods and/or spatial index operations.
```

Line 33 of the second batch is the first `INSERT INTO dbo.programs`. All four precondition checks (database, tables, columns, migration) had passed before it.

## 3. Verification results

### Before and after record counts (all tables in `OBE`)

| Table | Before | After the failed run |
|---|---|---|
| `programs` | 0 | **0** |
| `courses` | 0 | **0** |
| `program_goals` | 0 | 0 |
| `course_goals` | 0 | 0 |
| `users` | 0 | 0 |
| `course_instructors` | 0 | 0 |
| `program_goal_course_goal` | 0 | 0 |
| `college_goals` | 0 | 0 |
| `college_goal_program_goal` | 0 | 0 |
| `__EFMigrationsHistory` | 2 | 2 |

### Other checks after the failed run

| Check | Result |
|---|---|
| Rows with code `TEST-OBE-%` in `programs` / `courses` | **0 / 0** |
| Identity `last_value` for `programs` / `courses` | **NULL / NULL** (unchanged, so no identity value was consumed) |
| Open transactions from other sessions on `OBE` | **0** |
| Transaction state | **Rolled back.** `XACT_ABORT ON` aborted it, and there is no committed or pending data |
| Other tables modified | **None.** Every count is identical |

### Requested record details

| Record | ID | Code |
|---|---|---|
| Program | — (not created) | `TEST-OBE-P1` not present |
| Course C1 | — (not created) | `TEST-OBE-C1` not present |
| Course C2 | — (not created) | `TEST-OBE-C2` not present |

## 4. Root cause

| | |
|---|---|
| Cause | `dbo.programs` has the **filtered** unique index `UQ__programs__357D4CF9C9C8BE4E` with filter `([code] IS NOT NULL)`. This was confirmed from `sys.indexes` and matches the `filter:` in `InitialCreate`. SQL Server requires `QUOTED_IDENTIFIER ON` for any insert into a table with a filtered index |
| Why it was off | `sqlcmd` connects with **`QUOTED_IDENTIFIER OFF` by default**. Its `-I` switch turns it on. **SSMS, ADO.NET and EF Core use `ON`**, which is why the application itself never hits this |
| Review gap | The G-14 review checked columns, FKs, identity and the unique index, but **missed this SET-option requirement of filtered indexes**, and its suggested `sqlcmd` command lacks `-I`. This is my error in the G-14 draft |
| Impact | None. The failure happened before any row was written, and the transaction protection worked as designed |

## 5. Deviations and blockers

1. **Blocker:** the approved script cannot run as-is under `sqlcmd`'s default session settings.
2. **Deviation:** `sqlcmd` was used instead of SSMS, as stated in §2.
3. No other deviation. Only the approved script was executed, exactly once, and no other statement wrote to the database.

## 6. Options to proceed (each needs your approval; none was done)

| Option | Change | Script text changed? | Notes |
|---|---|---|---|
| **A (recommended)** | Run the **identical** script with `sqlcmd -I` (`QUOTED_IDENTIFIER ON`): `sqlcmd -S . -E -C -b -I -f 65001 -i g15_bootstrap.sql` | **No** (same file, SHA-256 `b0dbbf26…`) | Matches the session settings SSMS and the app use |
| B | Run the identical script in **SSMS** (QUOTED_IDENTIFIER is ON by default), with the database context explicitly `OBE` | No | Your preferred tool. Run it manually |
| C | Add `SET QUOTED_IDENTIFIER ON;` after `SET XACT_ABORT ON;` in the script | Yes (one line) | Makes the script tool-independent, but needs re-approval of the edited text |

All three options are idempotent and keep every safeguard: `DB_NAME()` guard, schema and migration checks, a single transaction, and existence checks.

## 7. State after this phase

- **Database `OBE`:** unchanged. 0 rows in all application tables, verified.
- **Backup:** unchanged and verified valid.
- **Not done:**
  - no source, configuration or Git change
  - no migrations
  - no `UPDATE`, `DELETE`, `DROP` or `ALTER`
  - no users or credentials created
- **Scratchpad artifacts (outside the repository):**
  - `g15/g15_bootstrap.sql` (the extracted script)
  - `before.txt`, `exec_output.txt`, `after_failed_run.txt`

Stopped. No registration, authentication, CLO testing or next phase was started.

---

## 8. Retry (approved): same script, `QUOTED_IDENTIFIER` ON

### 8.1 Planned
- Re-run the **unchanged** `g15_bootstrap.sql` with `sqlcmd … -I`.
- Stop if the file, its hash, the database or the "no TEST rows yet" check fails.

### 8.2 Pre-retry checks (all passed)

| Check | Result |
|---|---|
| File | `scratchpad/g15/g15_bootstrap.sql` (3,714 bytes, from 23:08 today); the same file as the first attempt |
| SHA-256 | `b0dbbf26cec11b4c4a39878eb87fb29973e1cd3e5a172d98ce24b6a62127d183`, which **matches** the approved prefix `b0dbbf26cec11b4c` ✅ |
| Still identical to the G-14 draft | `cmp` of the re-extracted G-14 block against the file shows **identical** ✅. The file was not edited or regenerated |
| Database | `DB_NAME()` = `OBE` ✅ |
| TEST records already present? | `TEST-OBE-P1`: 0; `TEST-OBE-C1/C2`: 0 ✅ |
| Table counts | All application tables 0; `__EFMigrationsHistory` 2; identities `programs` and `courses` NULL ✅ |

### 8.3 Executed

```
sqlcmd -S . -E -C -b -I -f 65001 -i g15_bootstrap.sql      (working directory: scratchpad/g15)
```

The **output** was "Changed database context to 'OBE'.", then the script's own read-only result sets:
- `program_id` 1, `TEST-OBE-P1`, "TEST Program (verification only)", `isActive` 1
- `course_id` 1, `program_id` 1, `TEST-OBE-C1`, "TEST Course 1 (verification only)", mark 75.00
- `course_id` 2, `program_id` 1, `TEST-OBE-C2`, "TEST Course 2 (verification only)", mark 75.00

The **exit code** was **0**. There was no error message, so the **transaction committed**.

### 8.4 Independent post-execution verification (separate read-only session)

**Record details**

| Record | ID | Code | Details |
|---|---|---|---|
| Program | **1** | **`TEST-OBE-P1`** | `name_en` "TEST Program (verification only)"; `isActive` = 1; `name_ar` 26 characters, first code point U+0628 (ب), so Arabic is stored correctly; `created_at` = `updated_at` = 2026-11-30 20:12:55.107 (**UTC**: the server's local time was 23:13, UTC 20:13) |
| Course C1 | **1** | **`TEST-OBE-C1`** | `program_id` 1; mark 75.00; `name_ar` 26 characters, first code point U+0645 (م); same UTC timestamps |
| Course C2 | **2** | **`TEST-OBE-C2`** | `program_id` 1; mark 75.00; `name_ar` 26 characters, first code point U+0645 (م); same UTC timestamps |

**Record counts (exact)**

| Table | Before retry | After retry |
|---|---|---|
| `programs` | 0 | **1** |
| `courses` | 0 | **2** |
| `program_goals` | 0 | 0 |
| `course_goals` | 0 | 0 |
| `users` | 0 | **0** |
| `course_instructors` | 0 | 0 |
| `program_goal_course_goal` | 0 | 0 |
| `college_goals` | 0 | 0 |
| `college_goal_program_goal` | 0 | 0 |
| `__EFMigrationsHistory` | 2 | 2 |

**Other checks**

| Check | Result |
|---|---|
| Migration history | Unchanged: `20261121224914_InitialCreate`, `20261129194000_Obe19MarkPrecision` |
| Identity `last_value` | `programs` 1, `courses` 2; `users`, `course_goals`, `program_goals` still NULL |
| Transaction status | Committed. **0** open transactions from other sessions on `OBE` |
| Other tables modified | **None.** Only `programs` (+1) and `courses` (+2) changed |
| Users, credentials | **None created** |
| Warnings / unexpected results | **None** |

### 8.5 Deviations
- **Same as the first attempt:** `sqlcmd` was used instead of SSMS.
- **The only change from the first attempt:** the `-I` switch, as you approved.
- No edit to the SQL. No other statement wrote to the database. No `UPDATE`, `DELETE`, `DROP` or `ALTER`. No migrations. No source, configuration or Git change.

### 8.6 Values for the next phase (not started)
- **Program ID for `/User/Register`:** **1** (`TEST-OBE-P1`).
- **Course for CLO testing:** **1** (`TEST-OBE-C1`). **Empty-state course:** **2** (`TEST-OBE-C2`).

**Scratchpad artifacts:** `retry_before.txt`, `retry_exec_output.txt`, `retry_after.txt`.

Stopped. No registration, authentication, CLO testing or next phase was started.
