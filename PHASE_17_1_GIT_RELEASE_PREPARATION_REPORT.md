# PHASE 17.1 — Git Release Preparation Report

Date: 2026-12-10 · Branch `feature/openai-chat-integration` @ `cd1f119`

**Git commands run:**
- **`git fetch origin`:** the only command that changes Git state. It updates only the remote-tracking references, and it brought nothing new.
- **Everything else was read-only:** `status`, `diff`, `log`, `rev-list`, `merge-base`, `ls-files` and `archive`.

**Not done:** no add, commit, push, merge, rebase, reset, clean or stash. No file was deleted or changed, apart from creating this report. The database was not accessed.

**Verdict:** the planned release is buildable and has no conflicts, so it is **ready to commit after your approval**.

## 1. Branch comparison (after `git fetch origin`)

| Comparison | Behind / ahead | Detail |
|---|---|---|
| `HEAD` vs `origin/feature/openai-chat-integration` | **0 / 4** | 4 local docs commits not yet pushed: `42fb4d7`, `3eb8a8a`, `f407fd2`, `cd1f119`. A push is a **fast-forward**, with no conflict |
| `HEAD` vs `origin/main` | **1 / 7** | `origin/main` has one extra commit, `0fc68ef`, "Merge pull request #2 from feature/database-setup" (2026-12-06). Its parents are `e14abb8` and `e171c49` |
| Content of `0fc68ef` | — | `git diff e171c49 0fc68ef` is **empty**. The merge brings **no file changes** relative to our merge-base (`e171c49`) |
| Local `main` | 40 behind `origin/main` | Stale local branch. It doesn't affect this release |

**Conflicts: none possible.** `origin/main` has no file changes that this branch lacks.

**Recommendation on merge or rebase (not executed):**
- **No rebase.** It would rewrite 7 commits for no gain.
- When the PR into `main` is opened, GitHub can merge it directly; it will report no conflicts.
- If an up-to-date branch is required, a later `git merge origin/main` would be a content-free merge commit. Approve that separately if you want it.

## 2. Final file list

### 2.1 Included (33 files)

**Code (19 files)**

| Area | File (under `Outcome-Based-Education-OBE-system-main/OBE/`) | Status |
|---|---|---|
| Models | `Models/ProgramCourse.cs` | new |
| Models | `Models/Course.cs`, `Models/Program.cs`, `Models/AppDbContext.cs` | modified |
| Migrations | `Migrations/20261209204327_AddProgramCourses.cs` + `.Designer.cs` | new |
| Migrations | `Migrations/20261209220137_CoursesProgramFkNoAction.cs` + `.Designer.cs` | new |
| Migrations | `Migrations/AppDbContextModelSnapshot.cs` | modified |
| Services | `Services/CourseProgramScope.cs` | new |
| Services | `Services/CurriculumImport/CurriculumImportManifest.cs`, `CurriculumImportModels.cs`, `CurriculumImportPlanner.cs`, `CurriculumImportService.cs` | new |
| Controllers | `Controllers/ProgramCourseController.cs`, `Controllers/CurriculumImportController.cs` | new |
| Controllers | `Controllers/CourseController.cs`, `Controllers/CourseGoalController.cs`, `Controllers/ProgramController.cs` | modified |
| Validation | `Validation/InputValidation.cs` | modified |
| Views | `Views/Course/GetAllCourse.cshtml` | modified |
| Startup | `Program.cs` | modified (+6: two service registrations; no auth changes) |

**Docs (23 files at the repository root)**
- **Modified (1):** `PHASE_12_3_DATABASE_DESIGN_APPROVED.md`.
- **New (22):**
  - `PHASE_12_3_IMPORT_SPECIFICATION.md`, `PHASE_12_3_DESIGN_PROGRESS_BACKUP.md`
  - `PHASE_13_1_SAFE_IMPORT_PREPARATION_REPORT.md`, `PHASE_13_2_IMPORT_FOUNDATION_IMPLEMENTATION_REPORT.md`, `PHASE_13_3_POST_IMPLEMENTATION_SAFETY_REVIEW.md`, `PHASE_13_4_DATABASE_MIGRATION_VERIFICATION_REPORT.md`, `PHASE_13_5_1_ADMIN_PROVISIONING_AUDIT.md`, `PHASE_13_5_ADMIN_SMOKE_TEST_REPORT.md`, `PHASE_13_6_IP16_READ_ONLY_AUDIT_REPORT.md`
  - `PHASE_16_0_IP16_DECISIONS_RECORD.md`, `PHASE_16_1_COURSE_PROGRAM_SCOPE_IMPLEMENTATION_REPORT.md`, `PHASE_16_2_PROGRAMCOURSES_BACKFILL_REPORT.md`, `PHASE_16_3_PROGRAMID_SYNCHRONIZATION_REPORT.md`, `PHASE_16_4_LINK_AND_MAPPING_GUARDS_REPORT.md`, `PHASE_16_7_DELETE_RESTRICTION_MIGRATION_REPORT.md`, `PHASE_16_7_DELETE_RESTRICTION_MIGRATION_EXECUTION_REPORT.md`
  - `STAGE_1_IMPORT_VALIDATION_REPORT.md`, `STAGE_2_IMPORT_PREPARATION_REPORT.md`, `STAGE_2_FINAL_PRE_IMPORT_VALIDATION_REPORT.md`, `STAGE_2_IMPORT_EXECUTION_REPORT.md`
  - `PHASE_17_0_FINAL_GIT_PRE_PUSH_AUDIT.md`, `PHASE_17_1_GIT_RELEASE_PREPARATION_REPORT.md` (this file)

The code (19 files) and the modified design document make up the 11 modified files. With the 22 new docs, the total is 42 paths, all named explicitly.

### 2.2 Explicitly excluded (5 files; kept on disk, not deleted)

| File | Reason |
|---|---|
| `OBE/Controllers.zip` | Manual backup archive (8 files, 2026-12-08). Duplicates Git history |
| `OBE/Models.zip` | Manual backup archive (15 files) |
| `OBE/Views.zip` | Manual backup archive (25 files) |
| `OBE/Views/Course/GetAllCourse - Copy.cshtml` | Manual copy of a view. Razor compiles it, so it would also be deployed |
| `ntent .Outcome-Based-Education-OBE-system-mainOBESecurityAppRoles.cs` (repository root) | Malformed file: saved `git diff` output of `AppRoles.cs` with ANSI codes. Not C# code |

**Also excluded (not in the repository at all):**

| Item | Location |
|---|---|
| `.bak`, `.mdf`, `.ldf` | SQL Server Backup and DATA folders |
| Import reports | `C:\Users\User\Downloads\OBE_Import_Reports` |
| Dataset ZIP and names CSV | `C:\Users\User\Downloads` |
| Test-account passwords, test harness, logs | The session scratchpad |
| `bin/`, `obj/`, `.vs/`, `*.user` | Ignored by `.gitignore` |

**Because these files stay untracked, use explicit paths, never `git add .` or `-A`.**

## 3. Proposed commits

**Build check:** each cumulative state was built in an isolated copy (`git archive HEAD` plus that commit's files, in the scratchpad, outside the repository). Every state gave **0 errors, 0 warnings**, and `has-pending-model-changes` reported **no changes**.

| # | Message | Files | Build |
|---|---|---|---|
| **1** | `feat(db): add ProgramCourses relationship and courses.program_id NO ACTION` | `Models/ProgramCourse.cs`, `Models/Course.cs`, `Models/Program.cs`, `Models/AppDbContext.cs`, `Migrations/20261209204327_AddProgramCourses.cs`, `Migrations/20261209204327_AddProgramCourses.Designer.cs`, `Migrations/20261209220137_CoursesProgramFkNoAction.cs`, `Migrations/20261209220137_CoursesProgramFkNoAction.Designer.cs`, `Migrations/AppDbContextModelSnapshot.cs` | ✅ 0/0, no pending model changes |
| **2** | `feat(courses): course–program links, code uniqueness, nullable Mark, ProgramId sync and mapping guards (IP16)` | `Services/CourseProgramScope.cs`, `Controllers/ProgramCourseController.cs`, `Controllers/CourseController.cs`, `Controllers/CourseGoalController.cs`, `Controllers/ProgramController.cs`, `Validation/InputValidation.cs`, `Views/Course/GetAllCourse.cshtml` | ✅ 0/0 |
| **3** | `feat(import): Admin-only curriculum import, disabled by default (ST2-1..ST2-4)` | `Controllers/CurriculumImportController.cs`, `Services/CurriculumImport/CurriculumImportManifest.cs`, `Services/CurriculumImport/CurriculumImportModels.cs`, `Services/CurriculumImport/CurriculumImportPlanner.cs`, `Services/CurriculumImport/CurriculumImportService.cs`, `Program.cs` | ✅ 0/0 |
| **4** | `docs: Phase 12.3–17.1 design records, import and release reports` | the 23 Markdown files in §2.1 | n/a |

All commit messages end with `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

**Why the migrations are in one commit.** In the working tree, `AppDbContext.cs` contains both the ProgramCourses configuration and the NoAction change. Splitting the two migrations across commits would leave an intermediate commit whose model differs from its snapshot.

**Known intermediate state.** After commit 2, the app builds. But `Program.cs`, which registers `CourseProgramScope`, arrives in commit 3, so the course pages would fail to resolve that service at runtime. `Program.cs` cannot be split by file because it also registers the import service. **Commits 2 and 3 must be pushed together**, which the plan does. Alternatively, merge 2 and 3 into one commit.

**Commands to run after approval** (paths prefixed with `Outcome-Based-Education-OBE-system-main/OBE/` for code):
1. `git add -- <commit 1 paths>`
2. `git diff --cached --stat`, and check it lists exactly 9 files.
3. `git commit`
4. Repeat steps 1–3 for commits 2 (7 files), 3 (6 files) and 4 (23 files).
5. `git status --short` must then show only the 5 excluded files.
6. Build once more.
7. `git push origin feature/openai-chat-integration`. This is a fast-forward and also publishes the 4 earlier docs commits.
8. Open a PR `feature/openai-chat-integration` → `main`.

## 4. `.gitignore` (proposed additions; not edited)

The file currently covers: `.vs/ .idea/ .vscode/ *.user *.suo bin/ obj/ Debug/ Release/ TestResults/ *.log appsettings.*.local.json .env .claude/worktrees/`.

Proposed:

```gitignore
# SQL Server backups and database files
*.bak
*.mdf
*.ldf
# Archives and editor copies
*.zip
* - Copy.*
# Curriculum import run reports (ST2-4) if ever directed inside the repo
OBE_Import_Reports/
curriculum-import-*.json
curriculum-import-*.md
# Dataset sources (shared privately, never in Git)
OBE_Software_Engineering_Dataset_*.zip
OBE_V1.5_*.csv
```

If you approve it, add this to a fifth commit: `chore: ignore backups, archives and import artefacts`.

## 5. CurriculumImport is off by default

| Check | Result |
|---|---|
| `CurriculumImportOptions.Enabled` | `bool`, default **false** (`CurriculumImportModels.cs:8`) |
| Controller | Returns **404** when not enabled (`CurriculumImportController.cs:27`, `:55`) |
| `appsettings.json`, `appsettings.Development.json`, `launchSettings.json` | **No `CurriculumImport` key** |
| Local paths in `.cs` files | None. Paths come only from runtime variables; the manifest pins SHA-256 values |
| Access | `AdminOnly` + antiforgery + approved `planHash` |

## 6. Migration consistency

| Check | Result |
|---|---|
| Migrations present | `InitialCreate`, `Obe19MarkPrecision` (tracked), `AddProgramCourses`, `CoursesProgramFkNoAction` (new). Each `.cs` has its `.Designer.cs` with a matching `[Migration("…")]` id and `[DbContext(typeof(AppDbContext))]` |
| Latest Designer vs `AppDbContextModelSnapshot` | The model bodies are **identical** (whitespace-insensitive diff) |
| Course→Program delete behaviour | `AddProgramCourses.Designer`: Cascade (the state before 16.7). `CoursesProgramFkNoAction.Designer` and snapshot: **NoAction**. The chain is consistent |
| `program_courses` FKs | Restrict in Designer and snapshot |
| `has-pending-model-changes` | None, in the working tree and in each commit state |
| Applied on the developer's `OBE` | All 4 (Phase 16.7 and the Stage 2 reports) |

## 7. Reports: sensitive data review

| Check | Result |
|---|---|
| Passwords, password hashes, connection strings with credentials, API keys | **None** in any of the 23 Markdown files. The three pattern hits are in `PHASE_17_0` and are only descriptions, with values masked (`Password=***`) |
| User's personal email | **None** |
| Emails | Only `obe-phase135-admin@test.invalid` and `obe-phase135-instructor@test.invalid` (reserved `.invalid` domain; no password anywhere) |
| References to "user id 1" | Only statements that the record was unchanged. No name, email or hash |
| Machine name, local paths, backup file names | Present in 13 reports (`DESKTOP-JB6SO1P`, `C:\Users\User\…`). They are informational and contain no credentials. **Low risk, accepted** for an audit trail. They can be generalised in a later docs change if the repository becomes public |
| Pre-existing history | ⚠️ `e14abb8` (already on GitHub since 2026-11-02) contains an `sa` password in `appsettings.json`. It is unaffected by this push. **Recommendation:** rotate the `sa` password |

## 8. Team connection and database setup

**Current setup:** `Program.cs:18` reads `ConnectionStrings:MvcTest`. The tracked `appsettings.json` has `Server=DESKTOP-JB6SO1P;Database=OBE;Trusted_Connection=True;TrustServerCertificate=True;`, which is **specific to this machine**. There is no automatic migration on startup, and no README.

**Steps for each teammate**, with no tracked file edited:

1. Pull the branch.
2. Set their own connection string using user secrets (the project already has a `UserSecretsId`):

   ```
   cd Outcome-Based-Education-OBE-system-main/OBE
   dotnet user-secrets set "ConnectionStrings:MvcTest" "Server=.;Database=OBE;Trusted_Connection=True;TrustServerCertificate=True;"
   ```

   Or set the environment variable `ConnectionStrings__MvcTest`.
3. `dotnet ef database update`. This creates or upgrades to all 4 migrations.
4. `dotnet run`.

**Risks and recommendations:**
- **Default server name.** Optionally change the tracked default to `Server=.` (separate approval) so a fresh clone works on any default local SQL Server instance.
- **No Admin on a fresh database.** Registration creates Instructors only. Admin provisioning needs a decision; the Phase 13.5 bootstrap was temporary and has been removed.
- **No README.** Adding a short `README` with steps 1–4 is recommended (separate docs commit).

## 9. Sharing SE and the 73 courses without user data

**Option A: rerun the approved import on each database (recommended).**
- The code is already in this release. Share the two source files through a **private** channel, never Git. Their SHA-256 values are pinned, so a modified copy is refused.
- Each teammate runs: `database update`, then `Validate`, then `Execute` with the returned `planHash`.
- The result is identical to `OBE`: SE, 73 courses with `Mark NULL` and `ProgramId = SE`, and 73 links. IDs may differ.
- **No user data is involved.** It needs an Admin account on that database.

**Option B: a curriculum-only seed script (needs a separate approved phase).**
- A generated, idempotent `.sql` file containing only:
  - `programs` WHERE `code = 'SE'`
  - the 73 `courses` (code, Arabic name, English name, `mark NULL`)
  - their `program_courses` links
- Links are resolved by `code`, not by ID. Each insert is guarded by `IF NOT EXISTS`, in one transaction.
- **It never touches `users`**, so it has no passwords, hashes or emails, and it can be stored in the repository.
- Generating it is read-only against `OBE`, but adding it to the repository is a new file, so it needs your approval.

**Not recommended:** sharing a full `.bak` of `OBE`. It contains user id 1's personal details and password hash, and the test accounts. If a backup must be shared, use a private channel, restore it on a scratch database, remove `users` first, then back that up.

## 10. Risks summary

| # | Risk | Severity | Mitigation |
|---|---|---|---|
| R1 | Accidentally committing the 5 excluded files | Medium | Explicit `git add -- <paths>`; check `git diff --cached --stat`; or approve the `.gitignore` additions first |
| R2 | Commit 2 alone is not runnable (the service is registered in commit 3) | Low | Push commits 2 and 3 together, or merge them |
| R3 | `sa` password in the pushed history (`e14abb8`) | High (pre-existing) | Rotate the password; rewriting history needs a separate decision |
| R4 | Machine-specific connection string | Medium | User secrets or an environment variable; optionally change the default |
| R5 | Fresh databases have no Admin | Medium | Decide an Admin provisioning method |
| R6 | CRLF warnings (no `.gitattributes`) | Low | Optional `.gitattributes` with `* text=auto` |
| R7 | Local paths and machine name in reports | Low | Accept, or generalise later |
| R8 | CC2 unique index on `courses.code` not yet implemented | Medium (functional) | Application check plus a serializable import; plan CC6 |

## 11. Decisions requested

1. Approve the 4-commit plan (§3), or merge commits 2 and 3.
2. Approve the `.gitignore` additions (§4) as a fifth commit.
3. What to do with the 5 excluded files (keep locally, or delete).
4. Optional: a README commit, changing the default connection string, the seed-script phase (§9 Option B), `.gitattributes`, and rotating the `sa` password.

Stopped for review.
