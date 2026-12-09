# PHASE 17.0 — Final Git Pre-Push Audit

Date: 2026-12-10 · Read-only audit. **No Git command that changes state was run** (no add, commit, push, reset, clean, or fetch). No file was deleted or changed, apart from creating this report. The database was not touched.

## 1. Repository state

| Item | Value |
|---|---|
| Repository root | `C:\Users\User\Downloads\Outcome-Based-Education-OBE-system-main` |
| Remote | `origin` → `https://github.com/mahmoud-alkrad/Outcome-Based-Education.git` |
| Current branch | `feature/openai-chat-integration` @ `cd1f119` |
| vs its upstream `origin/feature/openai-chat-integration` | **4 commits ahead, 0 behind** (unpushed docs commits `42fb4d7`, `3eb8a8a`, `f407fd2`, `cd1f119`) |
| vs `origin/main` | 7 ahead, **1 behind** (`0fc68ef`, the merge of PR #2 from `feature/database-setup`) |
| Last `git fetch` | 2026-12-06 00:36. The counts are as of that fetch. No fetch was run, because this phase is read-only |
| Staged (`git diff --cached`) | **Nothing** |
| `.gitattributes` | None. Git warns "LF will be replaced by CRLF" on the 10 changed files. This is harmless, but diffs may show line-ending noise |

## 2. Modified tracked files (11; +732 / −49)

| File | Change | Recommendation |
|---|---|---|
| `OBE/Controllers/CourseController.cs` | +167: code duplicate check, nullable Mark and `ProgramId`, ProgramId synchronisation (IP16-S1), D3 on Edit | **Commit** |
| `OBE/Controllers/CourseGoalController.cs` | NEW-03 via `ProgramCourses` (IP16-S4) | **Commit** |
| `OBE/Controllers/ProgramController.cs` | +6: block program delete while links exist (PC-R12) | **Commit** |
| `OBE/Migrations/AppDbContextModelSnapshot.cs` | ProgramCourses + NO_ACTION | **Commit, together with the 2 migrations** |
| `OBE/Models/AppDbContext.cs` | ProgramCourses config, Course→Program NoAction | **Commit** |
| `OBE/Models/Course.cs` | `ProgramCourses` navigation | **Commit** |
| `OBE/Models/Program.cs` | `ProgramCourses` navigation | **Commit** |
| `OBE/Program.cs` | +6: registers `CourseProgramScope` and the CurriculumImport service. No auth changes | **Commit** |
| `OBE/Validation/InputValidation.cs` | New messages and validation (Mark, ProgramId) | **Commit** |
| `OBE/Views/Course/GetAllCourse.cshtml` | Optional Mark and Program in the UI | **Commit** |
| `PHASE_12_3_DATABASE_DESIGN_APPROVED.md` | +381: §2.10–§2.18 and status updates | **Commit** |

## 3. Untracked files (38)

### 3.1 Recommended to commit

| File | Why |
|---|---|
| `OBE/Models/ProgramCourse.cs` | Entity |
| `OBE/Controllers/ProgramCourseController.cs` | Admin link and unlink |
| `OBE/Controllers/CurriculumImportController.cs` | Admin-only import endpoints, disabled by default |
| `OBE/Services/CourseProgramScope.cs` | Link classification service |
| `OBE/Services/CurriculumImport/*.cs` (4 files) | Import manifest, models, planner and service |
| `OBE/Migrations/20261209204327_AddProgramCourses.cs` + `.Designer.cs` | **Required.** The code depends on this table |
| `OBE/Migrations/20261209220137_CoursesProgramFkNoAction.cs` + `.Designer.cs` | **Required.** Matches the snapshot |
| Design and spec docs: `PHASE_12_3_IMPORT_SPECIFICATION.md`, `PHASE_12_3_DESIGN_PROGRESS_BACKUP.md`, `PHASE_16_0_IP16_DECISIONS_RECORD.md` | Decision record |
| Phase reports: `PHASE_13_1` … `PHASE_13_6` (7 files), `PHASE_16_1` … `PHASE_16_7` (6 files), `STAGE_1_…`, `STAGE_2_…` (3 files), and this report | Audit trail. They contain no secrets (see §4) |

The code files must be committed **together with the migrations and snapshot**. Committing only part of them breaks the build or the database schema for teammates.

### 3.2 Recommended to exclude (do not commit; nothing was deleted)

| File | Reason |
|---|---|
| `ntent .Outcome-Based-Education-OBE-system-mainOBESecurityAppRoles.cs` | **Junk.** It is a `git diff` output of `AppRoles.cs` (with ANSI colour codes), accidentally saved as a file with a garbled name on 2026-12-08. It is not C# code, despite the `.cs` extension. It is outside the project folder, so it does not affect the build. Recommend deleting it after your review |
| `OBE/Controllers.zip`, `OBE/Models.zip`, `OBE/Views.zip` | Manual source snapshots from 2026-12-08 (8, 15 and 25 files). Git history already preserves this. They are binary duplicates |
| `OBE/Views/Course/GetAllCourse - Copy.cshtml` | Manual copy of a view. **Risk:** Razor compiles every `.cshtml` in `Views/`, so the copy is built and could be reached. Should be removed from the project after your review |

### 3.3 Ignored correctly (`!!`)

`.vs/`, `OBE/OBE.csproj.user`, `OBE/bin/`, `OBE/obj/`.

## 4. Secrets and sensitive data

| Check | Result |
|---|---|
| Passwords, API keys, tokens, private keys in changed and new files | **None found.** Patterns searched: `password=`, `pwd=`, `User Id=sa`, `apikey`, `secret=`, `sk-…`, `BEGIN PRIVATE`, `Bearer`. No test account password appears anywhere. Passwords stayed in the session scratchpad, outside the repository |
| User's personal email in any file to be pushed | **None** |
| Emails in reports | Only the test accounts `obe-phase135-admin@test.invalid` and `obe-phase135-instructor@test.invalid` (the reserved `.invalid` domain). Harmless |
| Current `appsettings.json` | `Server=DESKTOP-JB6SO1P;Database=OBE;Trusted_Connection=True;…`. **No password** (Windows authentication) |
| `appsettings.Development.json`, `launchSettings.json` | Logging only, plus `ASPNETCORE_ENVIRONMENT=Development`. No secrets |
| **Git history (pre-existing, already on GitHub)** | ⚠️ Commit `e14abb8` ("init project", 2026-11-02) added a connection string with **`User Id=sa;Password=…`**. Commit `b9452b0` removed it, but it is still in the history of `origin/main` and all branches. **This is not introduced by this work, and pushing does not change it.** Recommendation: **change that SQL Server `sa` password** (or disable `sa`) on every server where it was used. Rewriting public history is optional and needs a separate decision |
| `.bak` / `.mdf` / `.ldf` in the repository | **None.** Backups are in the SQL Server Backup folder; data files are in the SQL Server DATA folder |
| Scratchpad, temp, `bin`, `obj` | Scratchpad is outside the repository; `bin` and `obj` are ignored |
| Import reports (`OBE_Import_Reports`) | Outside the repository (`C:\Users\User\Downloads\OBE_Import_Reports`) |
| Source dataset ZIP and CSV | Outside the repository (`C:\Users\User\Downloads`) |
| Local paths in reports | 13 Markdown reports mention the local machine name, `C:\Users\User\…` paths or backup file names. This is informational only (no credentials). Acceptable for an audit trail; can be generalised if you prefer |

### `.gitignore` gaps (recommendation; not edited)

The current file covers `.vs/`, `bin/`, `obj/`, `*.user`, `*.log`, `.env` and `appsettings.*.local.json`. It does **not** cover:

```
*.bak
*.mdf
*.ldf
*.zip
OBE_Import_Reports/
curriculum-import-*.json
curriculum-import-*.md
* - Copy.*
```

Adding these lines would protect against accidental commits of backups, database files, archives, import reports and editor copies. This needs your approval, since this phase does not modify files.

## 5. CurriculumImport cannot turn itself on

| Check | Result |
|---|---|
| `CurriculumImport` in `appsettings.json`, `appsettings.Development.json`, `launchSettings.json` | **Not present** |
| Default | `CurriculumImportOptions.Enabled = false`, so both endpoints return **404** |
| Paths in code | No machine-specific path in any `.cs` file. Paths come only from runtime configuration. The manifest pins **SHA-256 hashes**, not paths |
| Access | `Validate` and `Execute` require `AdminOnly` and antiforgery. `Execute` also requires the approved `planHash` |
| Re-running on the team's databases | A database that already has the 73 codes is refused (`E-DB-CODE-EXISTS`), so there are no duplicates |

## 6. Can the team run the project?

| Issue | Impact | Recommendation |
|---|---|---|
| **The connection string is hard-coded to `Server=DESKTOP-JB6SO1P`** in the tracked `appsettings.json` (already on origin) | Teammates cannot connect without editing a tracked file | Each developer overrides it **without editing the tracked file**, by either: `dotnet user-secrets set "ConnectionStrings:MvcTest" "Server=.;Database=OBE;Trusted_Connection=True;TrustServerCertificate=True;"` (the project already has a `UserSecretsId`), or the environment variable `ConnectionStrings__MvcTest`. Optionally change the default to `Server=.` or `(localdb)\MSSQLLocalDB` in a separate approved change |
| Two new migrations | A teammate's database lacks `program_courses` and the NO_ACTION key | Run `dotnet ef database update` after pulling (4 migrations in total) |
| Build workaround for `CustomAfterMicrosoftCommonTargets` | Specific to this machine's VS Code C# Dev Kit; not needed elsewhere | None |
| First Admin account | A new database has no Admin. Registration creates only Instructors, and there is no in-app promotion | Use the shared OBE data (§7), or decide an Admin provisioning method separately |
| Branch is 1 behind `origin/main` | A PR to `main` needs the merge of PR #2 | Fetch, then merge or rebase before opening a PR |

## 7. Sharing the imported OBE data safely (without backups in Git)

Recommended, in order:

1. **Re-run the import on each teammate's database (preferred, reproducible).**
   - Share the two source files privately (Teams, Drive or SharePoint), **not** in the public repository. Their SHA-256 values are pinned in the manifest, so any altered copy is rejected.
   - Each developer runs: `dotnet ef database update`, then sets the four `CurriculumImport__*` variables for one run, then `Validate` → `Execute` with the returned hash.
   - Result: the same SE program and the same 73 courses. The IDs may differ.
   - Limitation: it needs an Admin account on that database.
2. **Share a `.bak` through a private channel only.**
   - Send `OBE_pre_…` / a new post-import COPY_ONLY backup privately, with its SHA-256 checksum.
   - **Before sharing:** this database contains the Phase 13.5 test accounts and user id 1's personal details (email and password hash). Share a copy that has been cleaned, or restrict it to trusted teammates.
3. **A generated seed script (`.sql`) of the 3 programs, 78 courses and 77 links only**, with no `users` table. It could be stored in the repository, since it contains no secrets or personal data, but this needs a separate, approved phase.

**Not recommended:** committing `.bak`, `.mdf`, `.ldf`, the dataset ZIP or the import reports to Git.

## 8. Proposed commit and push plan (needs your approval; not executed)

Split into small commits on `feature/openai-chat-integration`, with paths listed explicitly (**no `git add -A` / `git add .`**, so the junk files in §3.2 stay out):

| # | Commit | Files |
|---|---|---|
| 1 | `feat(program-courses): add ProgramCourses entity, migration and Admin link endpoints` | `Models/ProgramCourse.cs`, `Models/Course.cs`, `Models/Program.cs`, `Models/AppDbContext.cs`, `Migrations/20261209204327_AddProgramCourses*.cs`, `Controllers/ProgramCourseController.cs`, `Services/CourseProgramScope.cs` |
| 2 | `feat(courses): code uniqueness, nullable Mark, ProgramId sync and link guards (IP16)` | `Controllers/CourseController.cs`, `Controllers/CourseGoalController.cs`, `Controllers/ProgramController.cs`, `Validation/InputValidation.cs`, `Views/Course/GetAllCourse.cshtml` |
| 3 | `feat(db): courses.program_id ON DELETE NO ACTION (IP16-D5)` | `Migrations/20261209220137_CoursesProgramFkNoAction*.cs`, `Migrations/AppDbContextModelSnapshot.cs` |
| 4 | `feat(import): Admin-only curriculum import, disabled by default (ST2-1..4)` | `Controllers/CurriculumImportController.cs`, `Services/CurriculumImport/*.cs`, `Program.cs` |
| 5 | `docs: Phase 12.3–17.0 design records and reports` | `PHASE_*.md`, `STAGE_*.md` |

**Notes on the plan:**
- Commits 1–3 together form a buildable state. Because `AppDbContext.cs` contains both the ProgramCourses and NoAction configuration, the snapshot and both migrations may be merged into one commit if splitting the hunks is impractical. Confirm the build after each commit.
- Commits end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

**Before pushing:**
1. `git fetch origin`.
2. Run `git diff --cached --stat` and check it before each commit.
3. Build with 0 errors.
4. Push: `git push origin feature/openai-chat-integration`. This also pushes the 4 earlier docs commits.
5. Open a PR into `main`. It must first absorb `0fc68ef` (merge or rebase), then be reviewed.

**Separate decisions needed (not part of the push):**
- Delete the 5 junk files in §3.2.
- Add the `.gitignore` entries in §4.
- Rotate the `sa` password from the old history.
- Change the default connection string.
- How to share data (§7).
- Clean up the Phase 13.5 test accounts and records, and the scratch databases (`OBE_Stage2_Test`, `OBE_Phase16_4_Test`, `OBE_Phase10_2_Test`).

## 9. Confirmation

- No `git add`, `commit`, `push`, `reset`, `clean`, `stash`, `checkout` or `fetch` was run.
- Only read-only commands were used: `status`, `diff`, `log`, `ls-files`, `check-ignore`, `rev-list`, `show`.
- No project file was deleted or changed; only this report was created.
- No database access or change; Authentication and Security untouched.
