# Stage 2 — Final Pre-Import Validation Report (OBE)

Date: 2026-12-10 · Branch `feature/openai-chat-integration` · HEAD `cd1f119`

**Result: PASS.** `POST /CurriculumImport/Validate` on `OBE` returned a valid plan with the expected `planHash`. **`Execute` was not called.** `OBE` is unchanged.

ST2-1 to ST2-4 were approved by the project owner in this request.

## 1. Target identity

| Item | Value |
|---|---|
| Server | `DESKTOP-JB6SO1P` (Standard Developer Edition) |
| Database | `OBE` (4 migrations, latest `20261209220137_CoursesProgramFkNoAction`) |
| App's database session during the run | `OBE` only (1 session, `sys.dm_exec_sessions`) |
| Connection-string override | None (`ConnectionStrings__MvcTest` not set) |

## 2. Backup

| Item | Value |
|---|---|
| File | `C:\Program Files\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSQL\Backup\OBE_pre_Stage2_FinalValidation_20261210_012853.bak` (new; did not exist before) |
| Type | Full, `COPY_ONLY`, `CHECKSUM` |
| `RESTORE VERIFYONLY WITH CHECKSUM` | "The backup set on file 1 is valid." |
| Size | 5,885,952 bytes on disk (backup set 5,857,280) |
| msdb | 1 entry, `is_copy_only = 1`, `has_backup_checksums = 1`, finished 2026-12-10 01:28:54 |

## 3. Session configuration (this run only)

Set only in the app process started for this run; none in this shell, nor at the user or machine level, before or after.

| Setting | Value |
|---|---|
| `CurriculumImport__Enabled` | `true` |
| `CurriculumImport__DatasetZipPath` | `C:\Users\User\Downloads\OBE_Software_Engineering_Dataset_v1_5 (1).zip` |
| `CurriculumImport__EnglishNamesCsvPath` | `C:\Users\User\Downloads\OBE_V1.5_Proposed_English_Course_Names.csv` |
| `CurriculumImport__ReportDirectory` | `C:\Users\User\Downloads\OBE_Import_Reports` (absolute; new; outside `wwwroot` and outside the repository) |

## 4. Validate result

Admin test account (user id 2), with antiforgery: **HTTP 200**.

| Check | Expected | Actual | |
|---|---|---|---|
| valid | true | true | ✅ |
| planHash | `3746B13AD824D572401265598F12729FC363B1770C18BD980EA766A1402191D3` | identical | ✅ |
| Source rows | 78 | 78 | ✅ |
| Accepted | 73 | 73 | ✅ |
| Excluded | 5: 182108, 501334, 505453, 184113, 185110 | exactly these, each `X-REVIEW: status مراجعة (excluded by decision)` | ✅ |
| Errors | 0 | 0 | ✅ |
| Warnings | — | 17, all `W-NOTE` (notes copied from the source file, informational) | ✅ |
| programAction | Create | Create (SE / هندسة البرمجيات / Software Engineering / isActive true) | ✅ |
| Existing code conflicts | 0 | 0 | ✅ |
| File hashes | pinned Stage 1 values | ZIP `1A85B5F7…`, CSV `1A632CEB…` match | ✅ |
| Course.Mark = NULL | all 73 | The plan hash covers each row as `code|ar|en|mark=NULL`, and `Execute` writes `Mark = null` (`CurriculumImportService.cs:134`). The hash match confirms this plan | ✅ |
| All courses linked to SE | all 73 | `Execute` sets `Program = se` and adds one `ProgramCourse` to SE for each accepted course (`CurriculumImportService.cs:135`, `:139`) and checks it before commit. The plan's only program action is SE | ✅ |

The last two rows are properties of the approved plan and the code. They will be visible in the database only after `Execute`. On the test copy (`OBE_Stage2_Test`) this same hash produced 73 × `Mark NULL`, 73 × `ProgramId = SE`, and 73 links to SE (`STAGE_2_IMPORT_PREPARATION_REPORT.md` §4.3).

**Database state seen by the plan:** 5 courses, 2 programs, 4 links.

**Reports (pre-import, ST2-4):**

| File in `C:\Users\User\Downloads\OBE_Import_Reports` | SHA-256 |
|---|---|
| `curriculum-import-20261209T222910Z-pre-import-140e5760e991.json` | `c0073eff…c951970d3177ba64b065919c7acf888701` |
| `curriculum-import-20261209T222910Z-pre-import-140e5760e991.md` | `fb49f2ea…a238a36a8f126b9d04d2b389adff4142` |

## 5. OBE unchanged

| Check | Result |
|---|---|
| Row counts and `CHECKSUM_AGG` of all 11 tables, before and after | **Identical** |
| Per-row checksums (users, programs, courses, CLO, links) | **Identical** |
| Program SE in `OBE` | 0 rows |
| App log: INSERT, UPDATE, DELETE or MERGE commands | **0** (EF logs every command) |
| App log: errors, or calls to `Execute` | 0 |

Baseline: `__EFMigrationsHistory` 4, `courses` 5, `programs` 2, `program_courses` 4, `course_goals` 1, `users` 3; the other tables 0.

## 6. Shutdown

- App stopped; port 5199 no longer listening.
- `CurriculumImport*` variables: 0 in this shell, 0 at user level, 0 at machine level. The endpoints return 404 again on any normal start.

## 7. Restrictions kept

- No `Execute`, and no INSERT, UPDATE or DELETE.
- No migration; no code, Authentication or Security changes.
- No Git operation. Git status is the same as before, apart from this new report.
- No database or backup deleted (`OBE_Stage2_Test`, `OBE_Phase16_4_Test` and `OBE_Phase10_2_Test` are kept).
- Source files unchanged (SHA-256 matches the pinned values).

## 8. Next step (needs separate approval)

Execute with `planHash = 3746B13AD824D572401265598F12729FC363B1770C18BD980EA766A1402191D3`, same configuration, against `OBE`. The plan stays valid only while `OBE` and the source files are unchanged. If anything changes, `Execute` refuses without writing, and `Validate` must be run again.

Backup to restore from if needed: `OBE_pre_Stage2_FinalValidation_20261210_012853.bak` (a fresh backup immediately before `Execute` is still recommended).
