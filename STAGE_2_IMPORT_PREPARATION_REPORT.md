# Stage 2 — Import Implementation Preparation Report (Dataset V1.5 → Program SE)

Date: 2026-12-10 · Branch `feature/openai-chat-integration` · HEAD `cd1f119`

**Result:** the import mechanism is implemented, built and tested. **It has not been run against `OBE`.**
- `OBE` is unchanged, and program SE does not exist in it.
- **Logic tests:** 18/18 pass, with no database.
- **Endpoint tests on `OBE`:** read-only.
- **Full Execute tests** ran on a separate copy (`OBE_Stage2_Test`):
  - commit
  - forced rollback
  - refusal on a hash mismatch
  - refusal of a re-run
- **Build:** 0 errors, 0 warnings. No pending EF model changes, and no new migration.

## 1. IP9 and IP10: decisions (recorded as §2.18 ST2-1–ST2-4, pending your review)

| # | Decision |
|---|---|
| **ST2-1 Mechanism (IP9)** | **Where it runs:** an in-app service, `CurriculumImportService`, with two `POST` actions in `CurriculumImportController`: **`[Authorize(Policy = AdminOnly)]`**, with antiforgery validated by the existing global filter.<br>**`Validate`:** SELECT only; writes the pre-import report and returns `planHash`.<br>**`Execute(planHash)`:** the only path that writes.<br>**Off by default:** unless `CurriculumImport:Enabled=true` is supplied for the run (environment variable), both actions return **404**. Nothing was added to `appsettings.json` |
| **ST2-2 Source / staging (IP9)** | **No staging tables, and no migration.** The original files are read directly: the ZIP entries are read without extracting, plus the names CSV. Their **SHA-256** must equal the Stage 1 values pinned in `CurriculumImportManifest`. The Stage 1 rules are applied again, and the 5 exclusions and the count of 73 are pinned. Any difference blocks the run |
| **ST2-3 Admin approval** | **What approval covers:** the Admin approves the **`planHash`** from `Validate`. It is a SHA-256 over the manifest, both file hashes, the program action, and every row (code, Arabic name, English name, `mark = NULL`).<br>**Transaction:** `Execute` re-reads and re-validates everything inside **one `Serializable` transaction** before writing. It refuses with no write if the plan changed or any conflict exists (IM3, CC3).<br>**Write order:** SE (if absent), then the courses (`ProgramId = SE`, `Mark = NULL`), then one `ProgramCourses` link each (IM5, IP16-D6, MK8).<br>**Check and rollback:** 9 checks run before commit. Any error means a full rollback (IM7).<br>**Never:** an UPDATE or DELETE of an existing row |
| **ST2-4 Reports (IP10, IM8)** | **Format and location:** JSON (complete) and Markdown (summary) in `CurriculumImport:ReportDirectory`. It must be an absolute path and is **refused if it is inside wwwroot**.<br>**No overwrite:** files are created with `FileMode.CreateNew`, so no report is ever overwritten.<br>**Which reports:** a pre-import report on every `Validate`; a post-import report for **every** outcome (Committed, Refused or RolledBack).<br>**Retention:** permanent, with no automatic deletion |

**Program selection (IM4/IP4):** SE for all 73 courses, as stated in the Stage 1 and Stage 2 requests. This is now recorded in §2.18.

## 2. Files changed

| File | Change |
|---|---|
| `OBE/Services/CurriculumImport/CurriculumImportManifest.cs` | **New.** Pinned approvals: file SHA-256s, PG1 program, the 5 excluded codes, counts 78/73, headers |
| `OBE/Services/CurriculumImport/CurriculumImportModels.cs` | **New.** Options, source rows, plan, issues, result |
| `OBE/Services/CurriculumImport/CurriculumImportPlanner.cs` | **New.** Pure logic with no database or file system: parsing from bytes (`TextFieldParser`, `ZipArchive`), the Stage 1 rules, the plan and the plan hash |
| `OBE/Services/CurriculumImport/CurriculumImportService.cs` | **New.** Reads the files and the database (SELECT); `Execute` with the transaction, checks and rollback; writes the reports |
| `OBE/Controllers/CurriculumImportController.cs` | **New.** Admin-only `Validate` and `Execute` |
| `OBE/Program.cs` | +4 lines: options binding and service registration. Authentication, cookie and authorization lines are unchanged |
| `PHASE_12_3_DATABASE_DESIGN_APPROVED.md` | **+28 / −0.** New §2.18, status rows in §13.4 (including IP14 done in 16.7), an item in §14, history and footer |
| `STAGE_2_IMPORT_PREPARATION_REPORT.md` | New (this report) |

Unchanged: models, `AppDbContext`, migrations, the snapshot, Authentication, Security and the other controllers.

## 3. Running it (after separate approval)

1. Take a fresh, verified COPY_ONLY + CHECKSUM backup of `OBE`.
2. Start the app with, **for that run only**:

   | Setting | Value |
   |---|---|
   | `CurriculumImport__Enabled` | `true` |
   | `CurriculumImport__DatasetZipPath` | `C:\Users\User\Downloads\OBE_Software_Engineering_Dataset_v1_5 (1).zip` |
   | `CurriculumImport__EnglishNamesCsvPath` | `C:\Users\User\Downloads\OBE_V1.5_Proposed_English_Course_Names.csv` |
   | `CurriculumImport__ReportDirectory` | an absolute folder outside wwwroot, and preferably outside the repository |

3. As Admin: `POST /CurriculumImport/Validate`, then review the pre-import report.
   - Expected on today's `OBE`: valid, `programAction = Create`, 73 accepted, 5 excluded, 0 errors.
   - Expected `planHash` = `3746B13AD824D572401265598F12729FC363B1770C18BD980EA766A1402191D3`.
4. With approval: `POST /CurriculumImport/Execute planHash=<that hash>`, then read the post-import report.
5. Stop the app and remove the `CurriculumImport__*` variables, so the endpoints are back to 404.
6. Verify independently with SQL: 73 courses with `program_id = SE`, `mark IS NULL`, and 73 links; existing rows unchanged.

**Preconditions:**
- IP16-D5 migration applied ✅ (Phase 16.7).
- Stage 1 PASS ✅.
- Review of ST2-1 to ST2-4 ⏳.
- Separate approval to run on `OBE` ⏳.

## 4. Tests

### 4.1 Logic tests: no database (scratchpad console project `st2/LogicTests`, outside the repository)

| # | Case | Result |
|---|---|---|
| L1 | Approved files, empty DB state: valid; 78 rows / 73 accepted / 5 excluded (exactly the approved codes); action Create; only `W-NOTE` warnings (17 source notes); EN2 names used; file hashes match | ✅ (7 checks) |
| L2 | Plan hash is deterministic (64 hex) | ✅ |
| L3 | Code `185101` already in the DB → `E-DB-CODE-EXISTS`, invalid, hash changes | ✅ |
| L4 | An identical SE exists → `ReuseExisting`, valid, different hash | ✅ |
| L5 / L5b | SE exists with different names / inactive → `E-SE-DIFFERENT` (no overwrite) | ✅ ✅ |
| L6 | Names CSV tampered (trailing space; Arabic in an English name) → `E-FILE-HASH`, `E-WHITESPACE`, `E-ARABIC-IN-EN` | ✅ |
| L8 | An excluded code exists in the DB → warning only | ✅ |
| L9 | ZIP tampered: a review course marked `مؤكد` → `E-FILE-HASH`, `E-STATUS-DIFF`, `E-EXCLUDED-SET` | ✅ |
| L10 | Name longer than the limit → `E-TOO-LONG` | ✅ |
| L11 | Duplicated code in the ZIP → `E-DUP-CODE` | ✅ |
| L12 | Sources parsed from bytes only | ✅ |

**Total: 18 pass, 0 fail.** One first-run failure was my own expectation in L9, not the code: the edited row was refused by `E-STATUS-DIFF` (status differs between the two files) before the count check, which is also correct. The expectation was corrected; the code was not changed.

### 4.2 Endpoints on `OBE`: no writes

| # | Case | Result |
|---|---|---|
| D1/D2 | Import disabled → `Validate` and `Execute` return **404**, no report | ✅ |
| V1/V2 | Instructor → **403** | ✅ |
| V3 | Anonymous POST → **401** | ✅ |
| V4 | Admin `Execute` with a malformed hash → **400** (before any database access) | ✅ |
| V5 | Admin POST without the antiforgery token → **400** | ✅ |
| V6 | Admin `Validate` on `OBE` → **200**: valid, Create, 73/5, hash `3746B13A…`. The report was written to the scratchpad | ✅ |

**Proof that nothing was written:**
- The app log for this run has **0** INSERT, UPDATE, DELETE or MERGE statements (EF logs every command).
- Row counts and `CHECKSUM_AGG` of every `OBE` table are identical before and after.
- **`Execute` was never called on `OBE` with a well-formed hash.**

### 4.3 Execute on a separate copy, `OBE_Stage2_Test`

**The copy:** a new COPY_ONLY + CHECKSUM backup of `OBE` (`…\Backup\OBE_pre_Stage2_TestCopy_20261210_012212.bak`, `RESTORE VERIFYONLY` valid), restored as `OBE_Stage2_Test`.
- It was identical to `OBE` (4 migrations, NO_ACTION).
- The app's only session was on the copy.

| # | Case | Result |
|---|---|---|
| E1 | `Validate` → hash `3746B13A…` (same as `OBE`) | ✅ 200 |
| E2 | `Execute` with a different hash | ✅ **409 Refused**; nothing written |
| E3 | **Forced rollback:** a CHECK constraint was added on the copy only, rejecting code `503499` (the 73rd course). Then `Execute` with the approved hash | ✅ **500 RolledBack**. The log shows the constraint conflict. **Nothing was written:** no SE, counts unchanged. The constraint was then removed |
| E4 | `Execute` with the approved hash | ✅ **200 Committed**: SE id 4 created, 73 courses, 73 links. All 9 checks PASS |
| E5 | `Execute` again with the same hash | ✅ **409 Refused**. No duplicate; counts unchanged |
| E6 | `Validate` after the import | ✅ Invalid: 73 × `E-DB-CODE-EXISTS`, `ReuseExisting` (id 4), 0 accepted |

**Independent SQL checks on the copy after E4:**

| Check | Result |
|---|---|
| SE | `SE / هندسة البرمجيات / Software Engineering / isActive = 1` |
| New courses | 73. `mark IS NULL`: 73. `program_id = SE`: 73 |
| Links to SE | 73. Courses whose `ProgramId` disagrees with their links (IP16-D1): **0** |
| Excluded codes present | 0 |
| Sample rows | 185101, 503499 and 509473 have the correct Arabic and English names |
| CLOs, PLOs | Unchanged (1 / 0) |
| Pre-existing rows | **Unchanged**: all users, courses 1–1004, programs 1–2, the CLO and the 4 links (per-row checksums) |

SE got id 4, not 3: SQL Server doesn't reuse an identity value consumed by the rolled-back run E3. This is normal and harmless.

**Reports:** 12 files in the scratchpad (`st2/reports-test`):
- 2 pre-import reports
- 4 post-import reports: Refused, RolledBack, Committed and Refused

Each report is a JSON file plus a Markdown file. None was overwritten.

## 5. Risks and notes

1. **The plan hash depends on the database state.** If anything relevant changes after `Validate`, `Execute` refuses, and a new `Validate` and approval are needed. Relevant changes are SE being created, or one of the 78 codes appearing.
2. **CC2 (unique index on `courses.code`) still does not exist.** Duplicates are prevented by the re-check inside the serializable transaction, and `programs.code` has a unique index.
3. **Identity gaps** appear after a rolled-back run (see E3).
4. **`ReportDirectory`:** if it is set inside the repository, reports appear as untracked files. A folder outside the repository is recommended.
5. **The scratch databases are kept:** `OBE_Stage2_Test` now contains the test import; `OBE_Phase16_4_Test` and `OBE_Phase10_2_Test` too. Removing them needs your decision.
6. **Excluded from the mechanism:** credit hours, category, type, prerequisites, requirement rules, CLOs, PLOs, students, sections, assessments and marks.

## 6. Restrictions kept

| Restriction | Status |
|---|---|
| INSERT, UPDATE or DELETE on `OBE` | **None.** Checksums are identical, SE is absent, and the log shows no write commands |
| New migration | None. `has-pending-model-changes` is clean |
| Real import | Not run on `OBE` |
| Authentication / Security | Not modified |
| Databases or test records deleted | None |
| Git | No stage, commit, push, reset or clean. New entries in Git status: `CurriculumImportController.cs` and this report. The `Services/` folder was already untracked |
| Source files | SHA-256 values identical to the pinned ones (ZIP `1A85B5F7…`, CSV `1A632CEB…`) |

**Status:** stopped before the first write to `OBE`. Waiting for review of ST2-1 to ST2-4 and separate approval to run Stage 2.
