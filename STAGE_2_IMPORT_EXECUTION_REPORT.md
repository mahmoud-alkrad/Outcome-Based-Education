# Stage 2 — Import Execution Report (Dataset V1.5 → Program SE, database OBE)

Date: 2026-12-10 · Branch `feature/openai-chat-integration` · HEAD `cd1f119`

**Result: COMMITTED. No differences or errors.**
- Program **SE was created once (id 3)**.
- **73 courses** were imported (ids 1005–1077), each with **one `ProgramCourses` link to SE**, `ProgramId = 3` and `Mark = NULL`.
- All 9 in-transaction checks and every independent check passed.
- Pre-existing rows are unchanged.

## 1. Preflight

| Check | Result |
|---|---|
| Server and database | `DESKTOP-JB6SO1P` / `OBE`; 4 migrations; SE absent |
| Connection-string override in the shell | None |
| Source ZIP SHA-256 | `1A85B5F7…0BC7BECC` = pinned ✅ |
| Names CSV SHA-256 | `1A632CEB…E838B9D1` = pinned ✅ |
| `OBE` state vs Final Pre-Import Validation | Identical: all table aggregates and per-row checksums ✅ |
| App's database session during the run | `OBE` only |

## 2. Backup

| Item | Value |
|---|---|
| File | `C:\Program Files\Microsoft SQL Server\MSSQL17.MSSQLSERVER\MSSQL\Backup\OBE_pre_Stage2_Execute_20261210_013335.bak` (new) |
| Type | Full, `COPY_ONLY`, `CHECKSUM`; size 5,885,952 bytes; finished 2026-12-10 01:33:35 |
| `RESTORE VERIFYONLY WITH CHECKSUM` | "The backup set on file 1 is valid." |

## 3. Validate, then Execute

1. **`Validate`** (Admin, user id 2) returned **200**: valid, `planHash = 3746B13AD824D572401265598F12729FC363B1770C18BD980EA766A1402191D3`, identical to the approved hash. 73 accepted, 5 excluded, 0 errors, action Create.
2. The script called `Execute` only if the hash and validity matched. **`Execute` was called once.** It returned **200 Committed**:
   - run `aa4b65310c7a`
   - `programId 3`, `programCreated true`
   - `coursesCreated 73`, `linksCreated 73`

**Checks inside the transaction, before commit (all PASS):**
1. 73 course ids assigned
2. every new course has `ProgramId = SE` (IP16-D1)
3. every new course has `Mark = NULL` (MK8)
4. exactly one link per new course
5. every link points to SE
6. total courses = before + 73
7. total links = before + 73
8. total programs = before + 1
9. exactly one program SE

## 4. Independent read-only verification (SQL after commit)

| Requirement | Result |
|---|---|
| SE created once | 1 row: id 3, `SE / هندسة البرمجيات / Software Engineering / isActive 1` ✅ |
| Exactly 73 courses imported | 73 (ids 1005–1077) ✅ |
| 73 links to SE | 73 links, 73 distinct courses. New courses without exactly one link to SE: 0 ✅ |
| `ProgramId` points to SE | 73 / 73 ✅. Courses whose `ProgramId` disagrees with their links (IP16-D1), whole table: 0 ✅ |
| `Mark = NULL` | 73 / 73 ✅ |
| The 5 excluded courses not imported | 0 present (182108, 501334, 505453, 184113, 185110) ✅ |
| Codes and names equal the approved plan | Imported (code, Arabic, English) for all 73 rows = the plan's accepted list exactly ✅ |
| No duplicate codes | 0 duplicated codes in `courses` ✅ |
| Relationship integrity | 0 orphan links. FKs `courses.program_id` and both `program_courses` FKs are enabled, trusted, and NO_ACTION ✅ |
| Blank or untrimmed values | 0 ✅ |
| Pre-existing rows unchanged | Per-row checksums identical for all 3 users, courses 1–1004, programs 1–2, the CLO and the 4 old links. Only additions appear ✅ |
| Nothing else imported | CLOs 1 (pre-existing), PLOs 0, course instructors 0, users 3, migrations 4 ✅ |

**Table totals, before → after:**

| Table | Before | After |
|---|---|---|
| `programs` | 2 | 3 |
| `courses` | 5 | 78 |
| `program_courses` | 4 | 77 |
| All other tables | unchanged | unchanged |

## 5. Reports (ST2-4) in `C:\Users\User\Downloads\OBE_Import_Reports`

| File | SHA-256 |
|---|---|
| `curriculum-import-20261209T223350Z-pre-import-4c9179f608ba.json` / `.md` | Pre-import report for this run |
| `curriculum-import-20261209T223352Z-post-import-aa4b65310c7a.json` | `da33e9cd…4eb6403c` |
| `curriculum-import-20261209T223352Z-post-import-aa4b65310c7a.md` | `b0dfcbb1…f80db6da` ("Outcome: Committed") |

The earlier pre-import report `…222910Z-pre-import-140e5760e991` from the Final Pre-Import Validation is kept. Nothing was overwritten.

## 6. After the import

| Check | Result |
|---|---|
| Build | 0 errors, 0 warnings |
| `has-pending-model-changes` | none |
| Migrations | the same 4 |
| App | stopped; port 5199 free |
| `CurriculumImport*` variables | 0 in the shell, user and machine scopes, so the endpoints are disabled again |
| App log | no `fail` or `crit` entries |

## 7. Restrictions kept

- No migration was run.
- Not imported: CLOs, PLOs, students, enrollments, sections, assessments or marks.
- No database or backup deleted (`OBE_Stage2_Test`, `OBE_Phase16_4_Test` and `OBE_Phase10_2_Test` are kept).
- No Authentication, Security or code changes.
- No Git operation. Status is unchanged, apart from this new report.
- Source files are unchanged.

## 8. Notes

- **SE's id is 3 on `OBE`; it was 4 on the test copy.** That is expected: `OBE` had no rolled-back run.
- **Rollback, if ever needed** (each option needs approval):
  - restore `OBE_pre_Stage2_Execute_20261210_013335.bak`, or
  - remove the 73 links, the 73 courses and SE through a reviewed procedure.
- **Still open:**
  - CC2, a unique index on `courses.code` (a CC6 plan is needed first).
  - SC2-Q1.
  - Phase 16.5 (UI) and 16.8 (removing `Course.ProgramId`).
  - Cleanup of the Phase 13.5 test accounts and records, and of the scratch databases.
  - Committing the work to Git.
