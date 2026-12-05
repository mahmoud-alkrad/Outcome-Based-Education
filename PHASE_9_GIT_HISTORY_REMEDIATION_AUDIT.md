# Phase 9 — Git History Secret Remediation Audit

**Date:** 2026-11-29
**Scope:** Every local and remote-tracking ref in this repository (9 commits, no tags, no stashes).
**Method:** Read-only `git log` / `git grep` / `git fsck` checks. The old credential value was loaded into a shell variable only so its locations could be found. It was never printed, logged or written to disk. All output was limited to commit IDs, file paths and match counts. Any context lines shown during the audit had their values masked.

> No credential value (old or new) appears in this report.

---

## 1. Current branch and HEAD

| Item | Value |
|---|---|
| Current branch | `feature/database-setup` |
| HEAD | `c9b1848d932a855099caaa8101295482889987e0` ("fix ua") |
| Upstream | `origin/feature/database-setup` at `c9b1848` (in sync, pushed) |
| Remote | `origin` → `github.com/mahmoud-alkrad/Outcome-Based-Education` |

## 2. Working tree and staged changes

- `git status`: **clean.** No modified, untracked or staged files.
- `git diff --cached`: **empty.**
- **Note on the "Phase 8 staged changes":** nothing is staged right now. The Phase 8 work appears to be already committed in `c9b1848` (it adds `PHASE_8_GIT_CLEANUP_REPORT.md` and removes the tracked `bin/` and `obj/` artifacts), and that commit is pushed. This audit changed nothing, so whatever state Phase 8 left is intact.
- On-disk (ignored, untracked) build output under `OBE/bin/` and `OBE/obj/` still exists locally. It contains no copy of the credential in a connection-string context (see §5).

## 3. Branches

| Ref | Tip | Contains affected commits? |
|---|---|---|
| `main` | `e14abb8` | **Yes.** `e14abb8` is the original leak. |
| `origin/main` | `e14abb8` | **Yes.** It is public on GitHub. |
| `feature/database-setup` | `c9b1848` | **Yes.** It is built on `e14abb8`, and its HEAD still contains two leaking reports. |
| `origin/feature/database-setup` | `c9b1848` | **Yes.** Same as above, on GitHub. |

Commits only on the feature branch (not in `main`): `b9452b0 428e88b c4582fb a7e2a08 2bfba77 68c106a d1a4b4e c9b1848`.

**Every branch, local and remote, contains the exposed credential.**

## 4. Affected commits

| Commit | Date | Message | Role |
|---|---|---|---|
| `e14abb8` | 2026-11-02 | init project | **Introduced** the SQL Server credential in 4 files (connection string: server hostname, `sa` login, password). |
| `b9452b0` | 2026-11-22 | Add initial database migration and security improvements | **Removed** the credential from source/config. It no longer contains it in a password context. |
| `428e88b` | 2026-11-28 | fix sacurity | **Re-introduced** the old password value, quoted inside two audit/report Markdown files. |
| `c4582fb`, `a7e2a08`, `2bfba77`, `68c106a`, `d1a4b4e`, `c9b1848` | 2026-11-28/29 | fix view / fix ua | **Carry** the two leaking report files forward. They are still present at HEAD. |

## 5. Affected historical files (paths only)

### 5a. Real exposures (credential appears as a password value)

| Path | Category | Commits containing it | In HEAD? |
|---|---|---|---|
| `Outcome-Based-Education-OBE-system-main/OBE/appsettings.json` | appsettings.json | `e14abb8` | No. HEAD version has no password value. |
| `Outcome-Based-Education-OBE-system-main/OBE/Models/AppDbContext.cs` | AppDbContext (hard-coded `OnConfiguring`) | `e14abb8` | No |
| `Outcome-Based-Education-OBE-system-main/OBE/Models/ObeContext.cs` | old ObeContext | `e14abb8` (file deleted later) | No. The file no longer exists. |
| `Outcome-Based-Education-OBE-system-main/OBE/bin/Debug/net8.0/appsettings.json` | tracked build artifact | `e14abb8` | No. `bin/` was untracked in `c9b1848`. |
| `PROJECT_AUDIT.md` | other historical file (report) | `428e88b` → `c9b1848` | **YES, live on GitHub HEAD** (1 line, in a `User Id=…;Password=…` quote) |
| `PHASE_1_SECURITY_REPORT.md` | other historical file (report) | `428e88b` → `c9b1848` | **YES, live on GitHub HEAD** (1 line, in a `Password=…` quote) |

The server hostname from the original connection string appears only in the four `e14abb8` files above. It is not in HEAD.

### 5b. Checked and classified as NOT exposures (false positives)

| Path | Why it matched | Verdict |
|---|---|---|
| `OBE/wwwroot/lib/jquery-validation/dist/additional-methods.js` and `.min.js` | The old value is a short, common string that also appears as an ordinary word in this vendor library. It is not in a password context. | Coincidence. **Must not be altered** by any cleanup. |
| `OBE/bin/Debug/net8.0/OBE.exe`, `OBE/obj/Debug/net8.0/apphost.exe`, `runtimes/*/native/Microsoft.Data.SqlClient.SNI.dll` | A raw substring inside binary data. No whole-word or password-context match. | Coincidence. These files are tracked build artifacts in `e14abb8` through `d1a4b4e`. |
| `PHASE_4_VALIDATION_REPORT.md` | Contains `Server=SECRET-HOST…;Password=…` | A synthetic test-fixture string. It does not match the real value and is not a credential. |
| `.vs/OBE/config/applicationhost.config`, `OBE/Controllers/UserController.cs`, `OBE/Security/UserPasswordService.cs`, `Migrations/*InitialCreate.cs`, other Phase reports | Generic `password` / `user id` keyword matches | No real credential value present. |

### 5c. Other locations

- **Unreachable local objects:** 2 dangling blobs (local only, never pushed). They are removed by `git gc --prune=now` after any cleanup.
- **Reflog:** 31 local entries. These are local only and expire or are cleared during cleanup.
- **Login name:** the reports in HEAD (`PROJECT_AUDIT.md`, `PHASE_1_SECURITY_REPORT.md`, `PHASE_1_1_SECURITY_REPORT.md`, `PHASE_8_GIT_CLEANUP_REPORT.md`) mention the `sa` login. That is a well-known default name and low sensitivity on its own.

## 6. Credential rotation status

**User-reported: the SQL Server password has been rotated.** This audit did not verify the rotation, did not connect to the database and did not inspect the new value.

## 7. Risk assessment

| Risk | Level | Reasoning |
|---|---|---|
| Old password reused to access the DB | **Low, if rotation is complete** | The leaked value no longer authenticates. Any other system or account that reused the same password is still at risk. |
| Old password still visible on GitHub **HEAD** | **High (hygiene/visibility)** | Two Markdown reports at the tip of `feature/database-setup` show it in plain text. Anyone browsing the repo sees it without digging through history. A normal commit fixes this. |
| Old password in history (`e14abb8`, `428e88b`+) | Medium | It is recoverable by anyone who clones, and from both branches. Secret scanners index public history. |
| Server hostname and `sa` login in history | Medium | This reveals the infrastructure and that the app used the sysadmin account. The risk rises if the SQL Server is reachable from the internet. |
| Pattern disclosure (weak password style) | Low–Medium | The leaked value is short and weak. If the new password follows a similar pattern, it may be guessable. |
| Third-party copies (forks, clones, caches, scanners) | Unknown | `gh` is not installed, so repo visibility, forks and PR refs could not be checked. A rewrite cannot remove copies that already exist elsewhere. |

## 8. Proposed cleanup plan (not executed)

### Step A — Redact HEAD with a normal commit (no history rewrite)
1. In `PROJECT_AUDIT.md` and `PHASE_1_SECURITY_REPORT.md`, replace the quoted value with `Password=***REDACTED***`.
2. Commit and push normally. This removes the plain-text value from the live view at once, with no force push.

### Step B — Rewrite history (optional but recommended for a public repo)

**Tooling status on this machine:** `git-filter-repo` is **not installed**, **Python is not installed** (filter-repo requires it), and BFG/Java are **not installed**. One of these must be installed first, e.g. Python 3 + `pip install git-filter-repo`.

1. **Back up first:** `git clone --mirror <origin-url> OBE-backup.git`. Store the backup offline and delete it once the cleanup is confirmed.
2. **Work in a fresh clone** (filter-repo refuses to run on a non-fresh clone without `--force`): `git clone <origin-url> obe-clean`.
3. **Create a replacements file *outside* the repo** (never commit it). Use a **context-anchored regex**, *not* the bare literal, so the vendor jQuery file and the binaries are not corrupted:
   ```
   regex:(?i)(Password|Pwd)\s*=\s*<OLD_VALUE>==>\1=***REMOVED***
   <SERVER_HOSTNAME>==>***REMOVED-HOST***
   ```
   Check that the hostname literal is unique enough before you include it.
4. **Optionally drop build/IDE artifacts from all history**, which also shrinks the repo:
   `git filter-repo --invert-paths --path-glob '*/OBE/bin/*' --path-glob '*/OBE/obj/*' --path-glob '*/.vs/*'`
5. Run `git filter-repo --replace-text ../replacements.txt` (it can be combined with step 4 in one run).
6. **Verify** with the same masked, paths-only checks used in this audit: the old value must have zero password-context matches across `git rev-list --all`, and the jQuery `additional-methods*.js` files must be byte-identical to before.
7. Re-add the remote, then force-push **both** branches: `git push --force-with-lease origin main feature/database-setup`.
8. On GitHub: check for forks and PRs. Old commits referenced by PRs (`refs/pull/*`) or forks cannot be removed by a push. Contact **GitHub Support** to purge cached views and unreachable objects if needed.
9. Delete the replacements file and the mirror backup once verified.

### Step C — Harden (independent of the rewrite)
- Confirm the app uses a least-privilege SQL login, not `sa`, and that `sa` is disabled or strongly protected.
- Keep connection strings in User Secrets or environment variables. The current `appsettings.json` / `appsettings.Development.json` contain no password values. Keep it that way.
- Add a pre-commit secret scanner (e.g. gitleaks) and enable GitHub secret scanning / push protection.
- Check whether the SQL Server is reachable from the internet, and firewall it if so.

## 9. Exact risks and consequences of history rewriting

1. **All commit SHAs change from the root (`e14abb8`) onward**, on *both* `main` and `feature/database-setup`. Every existing clone becomes incompatible.
2. **A force push is required** on both branches. Branch protection on `main` (if any) must be temporarily relaxed.
3. **Open PRs, issue/commit links and comments that reference old SHAs break** or point to orphaned commits.
4. **Forks and other clones keep the old history.** A rewrite cannot reach them.
5. **GitHub may serve old commits by SHA** until its own garbage collection runs or Support purges them. Caches, search indexes and secret-scanner databases may already hold copies.
6. **If a collaborator later pushes from an old clone, the secret comes back** (it is re-merged into history).
7. **Mistakes are hard to undo.** A literal replacement of this short value would silently corrupt `jquery-validation/additional-methods*.js` and binary files. That is why the regex must be anchored to the password context, and why a mirror backup is mandatory.
8. Signed commits (if any) lose their signatures. Local reflogs, stashes and dangling objects still hold the secret until expired and garbage-collected.
9. **A rewrite does not replace rotation.** Its value is hygiene and reduced exposure. The real fix (rotation) is already reported as done.

## 10. Required steps for collaborators after cleanup

1. Do **not** push or merge from any existing clone.
2. Preferred: delete the old local clone and run `git clone` again.
3. Alternative for local unpushed work: `git fetch origin`, then `git rebase --onto origin/<branch> <old-base> <local-branch>`, or cherry-pick their own commits onto the new history. **Never merge** old-history branches.
4. Then run `git reflog expire --expire=now --all && git gc --prune=now` in any clone that is kept.
5. Update any CI caches, deployment mirrors or forks that hold the old history.
6. Make sure the local `appsettings*.json`, User Secrets and environment variables use the **new** credential, and never commit it.

## 11. Recommended next action

1. **Now:** do **Step A**, a normal commit that redacts the old value from `PROJECT_AUDIT.md` and `PHASE_1_SECURITY_REPORT.md`. It is the quickest and safest fix, and it removes the value from the live GitHub view without rewriting anything.
2. **Confirm** the rotation is complete everywhere the old password was used, and that the app no longer uses `sa`.
3. **Then decide on Step B.** The repo is small (9 commits, 2 branches, apparently a single author), so a rewrite is cheap and low-impact if done soon. Install Python + `git-filter-repo`, take a mirror backup, and run the anchored-regex rewrite described above, with explicit approval for the force push.
4. Check the GitHub repository's visibility, forks and PRs (requires the GitHub UI or the `gh` CLI, which is not installed here) before force-pushing.

---

**AUDIT ONLY — NO HISTORY REWRITING OR FORCE PUSH PERFORMED.**

No files were modified other than creating this report. Nothing was committed, staged, rewritten, deleted or force-pushed, and the database was not touched.
