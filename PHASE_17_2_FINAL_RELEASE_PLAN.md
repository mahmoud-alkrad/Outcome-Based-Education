# PHASE 17.2 — Final Release Plan

Date: 2026-12-10 · Branch `feature/openai-chat-integration` @ `cd1f119` (unchanged)

**Approved in this request:**
- merge commits 2 and 3
- the proposed `.gitignore` additions
- keep the 5 excluded files locally
- no database, backup or secrets in Git
- keep the shared connection string unchanged
- no history rewrite

**Done in this phase:**
- **`.gitignore` edited** (the only project file changed; +15 lines, the approved additions).
- **This report created.**

**Not done:** no `git add`, commit, push, merge or rebase. Nothing is staged. No database access.

## 1. Actual file count (`git status --porcelain --untracked-files=all`)

| | Before `.gitignore` edit | After `.gitignore` edit | After this report |
|---|---|---|---|
| Modified tracked (` M`) | 11 | **12** (+ `.gitignore`) | 12 |
| Untracked (`??`) | 39 | **35** (the 3 `.zip` and `GetAllCourse - Copy.cshtml` are now ignored) | **36** |
| **Total lines** | 50 | 47 | **48** |

**Breakdown of the final 48:**

| Group | Modified | New | Total |
|---|---|---|---|
| Code (`.cs`, `.cshtml`) | 10 | 12 | **22** |
| Docs (`.md`) | 1 | 23 | **24** |
| `.gitignore` | 1 | 0 | **1** |
| **To commit** | 12 | 35 | **47** |
| Stays local, still visible as untracked: `ntent .Outcome-Based-Education-OBE-system-mainOBESecurityAppRoles.cs` | — | 1 | 1 |

## 2. Corrections to the Phase 17.1 report

| Statement in 17.1 | Correct |
|---|---|
| "Code (19 files)" | **22 code files** (10 modified + 12 new). The commit tables in 17.1 listed 9 + 7 + 6 = 22 correctly; only the heading total was wrong |
| "The code (19 files) and the modified design document make up the 11 modified files" | The 11 modified files then were **10 code files + 1 doc**. The 12 new code files are untracked, not modified |
| "the total is 42 paths" | At 17.1 time: 22 code + 23 docs = **45 paths**. Now: 22 code + 24 docs + `.gitignore` = **47** |
| "38 untracked" (17.0 / 17.1 summaries) | When counted per file: **37** at 17.0, **38** after the 17.1 report, **39** before this phase's `.gitignore` edit. Each report added one. `git status --short` shows fewer lines because it collapses the `Services/` folder into one line |

All other findings of 17.1 stand: no conflicts, migrations consistent, CurriculumImport off by default, no secrets.

## 3. Final commits, with explicit paths

Prefix for code paths: `P = Outcome-Based-Education-OBE-system-main/OBE`.

### Commit 1: `chore: ignore backups, archives and import artefacts` (1 file)

```
.gitignore
```

### Commit 2: `feat(db): add ProgramCourses relationship and courses.program_id NO ACTION` (9 files)

```
P/Models/ProgramCourse.cs
P/Models/Course.cs
P/Models/Program.cs
P/Models/AppDbContext.cs
P/Migrations/20261209204327_AddProgramCourses.cs
P/Migrations/20261209204327_AddProgramCourses.Designer.cs
P/Migrations/20261209220137_CoursesProgramFkNoAction.cs
P/Migrations/20261209220137_CoursesProgramFkNoAction.Designer.cs
P/Migrations/AppDbContextModelSnapshot.cs
```

### Commit 3: `feat(courses): course-program links, IP16 guards and Admin-only curriculum import` (13 files; the former commits 2 and 3)

```
P/Services/CourseProgramScope.cs
P/Controllers/ProgramCourseController.cs
P/Controllers/CourseController.cs
P/Controllers/CourseGoalController.cs
P/Controllers/ProgramController.cs
P/Validation/InputValidation.cs
P/Views/Course/GetAllCourse.cshtml
P/Controllers/CurriculumImportController.cs
P/Services/CurriculumImport/CurriculumImportManifest.cs
P/Services/CurriculumImport/CurriculumImportModels.cs
P/Services/CurriculumImport/CurriculumImportPlanner.cs
P/Services/CurriculumImport/CurriculumImportService.cs
P/Program.cs
```

Merging the two commits removes the runtime gap noted in 17.1: `Program.cs` registers `CourseProgramScope` in the same commit that uses it.

### Commit 4: `docs: Phase 12.3–17.2 design records, import and release reports` (24 files)

```
PHASE_12_3_DATABASE_DESIGN_APPROVED.md        (modified)
PHASE_12_3_DESIGN_PROGRESS_BACKUP.md
PHASE_12_3_IMPORT_SPECIFICATION.md
PHASE_13_1_SAFE_IMPORT_PREPARATION_REPORT.md
PHASE_13_2_IMPORT_FOUNDATION_IMPLEMENTATION_REPORT.md
PHASE_13_3_POST_IMPLEMENTATION_SAFETY_REVIEW.md
PHASE_13_4_DATABASE_MIGRATION_VERIFICATION_REPORT.md
PHASE_13_5_1_ADMIN_PROVISIONING_AUDIT.md
PHASE_13_5_ADMIN_SMOKE_TEST_REPORT.md
PHASE_13_6_IP16_READ_ONLY_AUDIT_REPORT.md
PHASE_16_0_IP16_DECISIONS_RECORD.md
PHASE_16_1_COURSE_PROGRAM_SCOPE_IMPLEMENTATION_REPORT.md
PHASE_16_2_PROGRAMCOURSES_BACKFILL_REPORT.md
PHASE_16_3_PROGRAMID_SYNCHRONIZATION_REPORT.md
PHASE_16_4_LINK_AND_MAPPING_GUARDS_REPORT.md
PHASE_16_7_DELETE_RESTRICTION_MIGRATION_REPORT.md
PHASE_16_7_DELETE_RESTRICTION_MIGRATION_EXECUTION_REPORT.md
PHASE_17_0_FINAL_GIT_PRE_PUSH_AUDIT.md
PHASE_17_1_GIT_RELEASE_PREPARATION_REPORT.md
PHASE_17_2_FINAL_RELEASE_PLAN.md
STAGE_1_IMPORT_VALIDATION_REPORT.md
STAGE_2_IMPORT_PREPARATION_REPORT.md
STAGE_2_FINAL_PRE_IMPORT_VALIDATION_REPORT.md
STAGE_2_IMPORT_EXECUTION_REPORT.md
```

### Totals check

1 + 9 + 13 + 24 = **47**, which equals the 47 actual files to commit (§1). No path is listed twice, and every path in `git status` except the junk file is covered.

## 4. Migration, Designer and snapshot compatibility

| Check | Result |
|---|---|
| All migration and snapshot files in the **same commit** (2) | ✅ `AddProgramCourses` (+Designer), `CoursesProgramFkNoAction` (+Designer), `AppDbContextModelSnapshot` |
| Model files they describe in the same commit | ✅ `ProgramCourse.cs`, `Course.cs`, `Program.cs`, `AppDbContext.cs` |
| Designer `[Migration]` ids | ✅ match the file names; `[DbContext(typeof(AppDbContext))]` |
| Latest Designer vs snapshot | ✅ identical model bodies (17.1) |
| Build and `has-pending-model-changes` per state (isolated copies in 17.1) | ✅ after the schema commit: 0/0, no pending changes. After the code: 0/0, no pending changes. The merged commit 3 equals the 17.1 "after commit 3" state, which was verified |
| Code files unchanged since that verification | ✅ only `.gitignore` and Markdown files changed in 17.1–17.2 |

## 5. `.gitignore`: applied additions and what stays local

**Added (lines 30–44):** `*.bak`, `*.mdf`, `*.ldf`, `*.zip`, `* - Copy.*`, `OBE_Import_Reports/`, `curriculum-import-*.json`, `curriculum-import-*.md`, `OBE_Software_Engineering_Dataset_*.zip`, `OBE_V1.5_*.csv`.

**Safety:** `git ls-files -ci --exclude-standard` returns **nothing**, so no tracked file is affected by the new patterns. `git check-ignore` confirms each pattern works.

**Stays local (kept on disk, not deleted, not committed):**

| File | How it stays out |
|---|---|
| `OBE/Controllers.zip` (15,963 B), `OBE/Models.zip` (6,773 B), `OBE/Views.zip` (43,009 B) | Now **ignored** (`*.zip`) |
| `OBE/Views/Course/GetAllCourse - Copy.cshtml` (18,127 B) | Now **ignored** (`* - Copy.*`). It is still compiled by Razor locally; it is just not committed |
| `ntent .Outcome-Based-Education-OBE-system-mainOBESecurityAppRoles.cs` (1,023 B) | **Not** matched by any pattern, so it stays visible as untracked. Excluded by staging only explicit paths. A dedicated ignore line was not added because it is not in the approved list |
| Backups, database files, import reports, dataset sources, scratchpad, `bin/`, `obj/`, `.vs/` | Outside the repository or already ignored |

## 6. Secrets and user data in the 47 selected files

| Check | Result |
|---|---|
| Passwords, connection strings with credentials, API keys, private keys, password hashes | **None.** The only pattern hits are two lines of `PHASE_17_0_FINAL_GIT_PRE_PUSH_AUDIT.md` that describe the search and the old history finding, with the values masked (`Password=…`) |
| Personal emails | **None** |
| Emails present | `obe-phase135-admin@test.invalid` (10), `obe-phase135-instructor@test.invalid` (6), `noreply@anthropic.com` (2, the co-author line quoted in reports) |
| User records or data | None. Reports mention "user id 1" only as unchanged; no name, email or hash |
| Connection string | `appsettings.json` is not part of this release (unchanged, as approved) |
| Old `sa` password in history (`e14abb8`) | Pre-existing on GitHub; not rewritten, as decided. Rotating that password is still recommended |

## 7. Execution steps (after separate approval)

```
git add -- .gitignore
git diff --cached --name-only            # expect exactly 1 path
git commit -m "chore: ..."               # trailer: Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
git add -- <9 paths of commit 2>
git diff --cached --name-only            # expect exactly 9
git commit
git add -- <13 paths of commit 3>
git diff --cached --name-only            # expect exactly 13
git commit
git add -- <24 paths of commit 4>
git diff --cached --name-only            # expect exactly 24
git commit
git status --porcelain                   # expect only the junk ntent file
dotnet build                             # expect 0 errors
git push origin feature/openai-chat-integration   # fast-forward, 4 + 4 = 8 commits
```

After the push, open a PR into `main`. `origin/main`'s extra commit `0fc68ef` adds no content, so no conflicts are expected.

**Stopped.** Waiting for separate approval to commit and push.
