# Phase 9.2 — Git History Cleanup Preparation & Backup Audit

**Date:** 2026-11-29
**Type:** Audit and preparation only. Every check in this phase was read-only (`git log`, `git grep`, `git ls-tree`, `git rev-parse`, `git ls-remote`, `git fetch --dry-run`).
**Credential handling:** The old value was held only in an un-echoed shell variable, for counting matches. No value (old or new) appears in any output or in this report. The server hostname is also withheld.
**Credential status:** Rotated (user-reported; not verified here).

---

## 1. Current repository state

| Item | Value |
|---|---|
| Current branch | `feature/database-setup` |
| HEAD | `d5c69486422d355759a728fd66e79a304810b732` ("docs: redact rotated SQL credential from reports") |
| `d5c6948` exists on `feature/database-setup`? | **Yes.** On the local branch and on `origin/feature/database-setup`. Parent: `c9b1848`. |
| `d5c6948` contents | Modifies `PHASE_1_SECURITY_REPORT.md` and `PROJECT_AUDIT.md`. Adds `PHASE_9_GIT_HISTORY_REMEDIATION_AUDIT.md` and `PHASE_9_1_REDACTION_REPORT.md`. |
| Local branches | `main` @ `e14abb8`, `feature/database-setup` @ `d5c6948` |
| Remote branches | `origin/main` @ `e14abb8`, `origin/feature/database-setup` @ `d5c6948`, `origin/HEAD → origin/main` |
| Tags | **0** |
| Stashes | **0** |
| Working tree | Clean before this report was created. Nothing staged. |
| Local vs remote sync | `main` 0 ahead / 0 behind. `feature/database-setup` 0 / 0. `git fetch --dry-run` reports nothing new, and `git ls-remote` matches the local branch tips exactly. |
| Total commits (all refs) | 10 |

### Live remote refs (`git ls-remote origin`)

| Ref | SHA | Note |
|---|---|---|
| `refs/heads/main` | `e14abb88234835b11e9da5cb290b2159ed8b9aed` | Contains the leak |
| `refs/heads/feature/database-setup` | `d5c69486422d355759a728fd66e79a304810b732` | History contains the leak |
| `refs/pull/1/head` | `7fee850…` | ⚠️ **Not present locally.** Contents unknown. It may contain or descend from the leaking commits. |
| `refs/pull/2/head` | `d5c6948…` | Points at current history |
| `refs/pull/2/merge` | `6b12388…` | A GitHub-generated merge commit |

> **Important:** `refs/pull/*` refs are **read-only on GitHub**. A force push cannot rewrite or delete them, so they keep the old commits reachable on GitHub even after the branches are rewritten. Only **GitHub Support** can purge them (see §7).

## 2. History exposure (paths and commit IDs only)

Method: for every commit in `git rev-list --all`, count matches of the old value **only when it directly follows `Password=` or `Pwd=` as a whole token**. The server hostname was checked the same way, excluding `.exe`/`.dll` files.

| Commit | Password-context matches (path, count) | Hostname matches |
|---|---|---|
| `d5c6948` (HEAD) | **none** ✅ | none |
| `c9b1848` | `PHASE_1_SECURITY_REPORT.md` (1), `PROJECT_AUDIT.md` (1) | none |
| `d1a4b4e` | same two reports | none |
| `68c106a` | same two reports | none |
| `2bfba77` | same two reports | none |
| `a7e2a08` | same two reports | none |
| `c4582fb` | same two reports | none |
| `428e88b` | same two reports (introduced here) | none |
| `b9452b0` | **none** | none |
| `e14abb8` (`main`) | `OBE/Models/AppDbContext.cs` (1), `OBE/Models/ObeContext.cs` (1), `OBE/appsettings.json` (1), `OBE/bin/Debug/net8.0/appsettings.json` (1) | the same 4 files |

(All `OBE/...` paths are under `Outcome-Based-Education-OBE-system-main/`.)

**Branches containing affected commits:** `main`, `origin/main`, `feature/database-setup`, `origin/feature/database-setup`, and GitHub's `refs/pull/2/*` (and possibly `refs/pull/1/head`).

**Distinct blobs to transform:** 6 paths, each with exactly one affected blob version.
- `PHASE_1_SECURITY_REPORT.md` and `PROJECT_AUDIT.md`: 2 versions each, 1 affected.
- `appsettings.json` and `AppDbContext.cs`: 2 versions each, 1 affected.
- `ObeContext.cs` and `bin/.../appsettings.json`: 1 version each, affected.

**Not affected (verified):**
- Commit messages contain the value **0** times.
- `jquery-validation/dist/additional-methods.js` and `.min.js` contain the same short string as an ordinary word, but **not** in a password context. They must not be modified.
- `OBE.exe`, `apphost.exe` and `Microsoft.Data.SqlClient.SNI.dll` contain only a raw byte substring, with no password context. They must not be modified.
- `PHASE_4_VALIDATION_REPORT.md` contains a synthetic `SECRET-HOST` fixture, not the credential.

**Why bare-string replacement is dangerous here:** the old value is short and common. A global literal replace would corrupt the jQuery vendor files and several binaries. The rewrite **must** use the context-anchored regex in §4.

## 3. Backup readiness plan (do NOT run in this phase)

Store backups **outside** the project folder, on a local disk that is **not cloud-synced** (no OneDrive, Google Drive or Dropbox). The backups contain the old credential. Encrypt them if possible (BitLocker drive or an encrypted 7-Zip archive). Delete them once the rewrite has been verified and a retention window has passed (e.g. 30 days).

```bash
# 3.1 Create backup folder (outside the repo, not synced)
mkdir -p /c/Users/User/Backups/OBE-pre-rewrite-YYYYMMDD
cd /c/Users/User/Backups/OBE-pre-rewrite-YYYYMMDD

# 3.2 Mirror backup of the GitHub repo (all branches + refs)
git clone --mirror https://github.com/mahmoud-alkrad/Outcome-Based-Education.git OBE-mirror.git

# 3.3 Second, single-file backup from the local clone (includes local-only refs/reflog-reachable branches)
git -C "/c/Users/User/Downloads/Outcome-Based-Education-OBE-system-main" bundle create \
    /c/Users/User/Backups/OBE-pre-rewrite-YYYYMMDD/OBE-local-all.bundle --all

# 3.4 Integrity checks
git -C OBE-mirror.git fsck --full                       # expect no errors
git bundle verify OBE-local-all.bundle                  # expect "is okay"
git -C OBE-mirror.git rev-parse refs/heads/main refs/heads/feature/database-setup
#   expect: e14abb88234835b11e9da5cb290b2159ed8b9aed
#           d5c69486422d355759a728fd66e79a304810b732
git -C OBE-mirror.git rev-list --all --count            # expect >= 10
git -C OBE-mirror.git for-each-ref refs/pull            # record PR refs (incl. refs/pull/1/head)

# 3.5 (Optional) Copy of the whole working folder incl. ignored files, as a zip, same location
```

## 4. History rewrite plan

### 4.1 Tool and prerequisites
- **Recommended tool:** `git-filter-repo`. It is the tool Git officially recommends, it is fast, it supports regex replacement on blob contents, and it records an old→new commit map.
- **Not currently available** on this machine: Python, `git-filter-repo`, BFG and Java are all absent.
- **Install:** Python 3.8+ from python.org (tick "Add to PATH"), then `python -m pip install git-filter-repo`. Check it with `git filter-repo --version`.
- BFG is **not** recommended. Its literal or regex replacement is harder to anchor, and it deliberately skips the HEAD commit's content.

### 4.2 What is transformed
- **Only blob contents** that match the anchored patterns: the 6 affected blobs listed in §2.
- **No `--invert-paths`** (no path removal). `main` currently tracks `bin/`/`obj/` (167 files) and `.vs/` (18 files). Deleting them from history would change `main`'s latest content, which conflicts with the goal of preserving project state. If wanted, path removal can be a separate, later decision.
- Commit messages, authors, dates and branch structure are preserved. Commit SHAs **will** change from `e14abb8` onward.

### 4.3 Anchored replacement expressions (generated without displaying the value)
Save this helper **outside** the repo, as `C:\Users\User\Backups\make_replacements.py`. It reads the old value from the backup mirror, escapes it and writes the expressions file. It prints nothing sensitive.

```python
# make_replacements.py  — usage: python make_replacements.py <mirror.git> <out.txt>
import re, subprocess, sys
mirror, out = sys.argv[1], sys.argv[2]
src = subprocess.run(
    ["git", "--git-dir", mirror, "show",
     "e14abb8:Outcome-Based-Education-OBE-system-main/OBE/appsettings.json"],
    capture_output=True, check=True).stdout.decode("utf-8")
pwd  = re.search(r'(?i)(?:password|pwd)\s*=\s*([^;"]+)', src).group(1).strip()
host = re.search(r'(?i)(?:server|data source)\s*=\s*([^;"]+)', src).group(1).strip()
with open(out, "w", newline="\n", encoding="utf-8") as f:
    f.write(r"regex:(?i)((?:password|pwd)\s*=\s*)" + re.escape(pwd)  + r"(?![A-Za-z0-9])==>\1***REMOVED***" + "\n")
    f.write(r"regex:(?i)((?:server|data source)\s*=\s*)" + re.escape(host) + r"==>\1***REMOVED-HOST***" + "\n")
print("expressions written:", out)
```

Both patterns only match when the value **directly follows** `Password=` / `Pwd=` / `Server=` / `Data Source=`. That is why the jQuery files and the binaries cannot match.

### 4.4 Preserving current branch content
- `feature/database-setup`'s latest tree (`3fe546cc3499454b55f2a373bfd265fa70fc30a4`) has **zero matches**, so after the rewrite **its tree hash must be byte-identical**. This is the strongest proof that the current project state is preserved.
- `main`'s tree (`6bfee96d55506519ab997bb9b9441126c3ec312d`) **will** change, but in exactly 4 files, each only in the connection-string value.

### 4.5 Why `--force-with-lease` (with an explicit SHA) instead of `--force`
- `--force` overwrites the remote branch unconditionally. If anyone pushed in the meantime, their commits are silently destroyed.
- `--force-with-lease=<branch>:<expected-sha>` only overwrites when the remote still points at the SHA you audited. Otherwise it refuses.
- **The explicit SHA is required here.** `git filter-repo` removes the `origin` remote and its remote-tracking refs, so a bare `--force-with-lease` would have nothing to compare against.

### 4.6 Risks
| Area | Risk |
|---|---|
| Collaborators / old clones | Every SHA changes. Pushing or merging from an old clone **re-introduces the secret**. |
| Pull requests | `refs/pull/1/head`, `refs/pull/2/head` and `refs/pull/2/merge` are **not rewritable** by push and keep old commits reachable. PR #2's diff and comments will refer to orphaned commits. PR #1's head (`7fee850`) is not in the local clone and has not been inspected. |
| GitHub cached objects | Old commits stay viewable by SHA URL and through PR refs until GitHub Support runs a purge/GC. |
| Forks | Unknown (`gh` is not installed). Forks keep the full old history and cannot be cleaned from this side. |
| Branch protection | If `main` is protected against force pushes, the push will be rejected until protection is temporarily relaxed, and it must be restored afterwards. |
| Third parties | Clones, CI caches, search engines and secret-scanner datasets may already hold copies. **Rotation is the real fix**, and rewriting is hygiene. |
| Operator error | A wrong expression could corrupt files. This is mitigated by the backup, the blob-level comparison (§5) and the tree-hash check. |

## 5. Verification checklist (to run in the future execution phase, BEFORE pushing)

Run these inside the rewritten clone (`obe-clean`). `$M` is the mirror backup path. **Do not fetch the mirror into the clean clone**, because that would re-import the old objects. The comparisons use `--git-dir` text output only.

| # | Check | Pass condition |
|---|---|---|
| V1 | Secret absent: masked password-context scan of every commit | 0 matches in all 10 commits |
| V2 | Hostname absent (anchored) | 0 matches |
| V3 | `feature/database-setup^{tree}` | **== `3fe546cc3499454b55f2a373bfd265fa70fc30a4`** (current content preserved exactly) |
| V4 | `main` tree diff vs backup | Exactly 4 paths differ: `OBE/appsettings.json`, `OBE/Models/AppDbContext.cs`, `OBE/Models/ObeContext.cs`, `OBE/bin/Debug/net8.0/appsettings.json` |
| V5 | All-history (path, blob) union vs backup | Differs **only** for the 6 affected paths. All vendor files and binaries are identical. |
| V6 | jQuery vendor blobs | `additional-methods.js` = `c6a7229185ab52a4fa89941727b0078d805b6fc0`, `additional-methods.min.js` = `80f14b58c2e1a8ff2e2e79260953476be8795fcc` |
| V7 | Commit count / metadata | `rev-list --all --count` = 10. Author, date and subject list identical to the backup. |
| V8 | Phase 8 intact | 0 tracked files under `OBE/bin/`, `OBE/obj/`, `.vs/` on `feature/database-setup`. `.gitignore` unchanged. |
| V9 | Phase 9.1 intact | Both reports contain `***REDACTED***` (1 each) at the branch tip |
| V10 | Database untouched | No DB commands were run. `Migrations/`, `appsettings*.json` and `*DbContext.cs` are unchanged at the feature tip (implied by V3). |
| V11 | Build sanity (optional) | `dotnet build` on the clean clone succeeds |

## 6. Collaborator recovery plan (after the rewrite is pushed)

1. **Stop.** Do not `push`, `pull` or `merge` from any clone made before the rewrite.
2. **Preferred: fresh clone.**
   ```bash
   git clone https://github.com/mahmoud-alkrad/Outcome-Based-Education.git OBE-fresh
   ```
   Copy over only untracked local files you need (never `.git`). User Secrets live in `%APPDATA%\Microsoft\UserSecrets` and are unaffected.
3. **If you have unpushed commits** in an old clone:
   ```bash
   # in the OLD clone: export your own commits as patches
   git log --oneline origin/feature/database-setup..HEAD      # identify your commits
   git format-patch origin/feature/database-setup..HEAD -o ../my-patches
   # in the FRESH clone:
   git switch -c my-work origin/feature/database-setup
   git am ../my-patches/*.patch
   ```
   Then run the masked secret scan on your patches before pushing.
4. **Prohibited:** merging, rebasing onto, or pushing any branch based on old SHAs (`e14abb8`, `b9452b0`, …, `d5c6948`) into the rewritten repository.
5. Delete the old clone once the work has been recovered. If you keep it, run `git reflog expire --expire=now --all && git gc --prune=now`.

## 7. Exact commands for a future execution phase (NOT executed)

```bash
# ---- 0. Prerequisites ----
python --version && python -m pip install git-filter-repo && git filter-repo --version
B=/c/Users/User/Backups/OBE-pre-rewrite-YYYYMMDD ; M=$B/OBE-mirror.git

# ---- 1. Backup (§3) + verify ----
#      (run all §3 commands; confirm both SHAs match the values below)

# ---- 2. Pre-flight: remote unchanged since this audit ----
git ls-remote https://github.com/mahmoud-alkrad/Outcome-Based-Education.git refs/heads/*
#   main                   must be e14abb88234835b11e9da5cb290b2159ed8b9aed
#   feature/database-setup must be d5c69486422d355759a728fd66e79a304810b732

# ---- 3. Fresh working clone (outside the project folder) ----
cd $B && git clone --no-local $M obe-clean && cd obe-clean
git branch feature/database-setup origin/feature/database-setup   # main already exists (checked out)
git branch -a                                                     # expect: main, feature/database-setup

# ---- 4. Generate anchored expressions (outside repo; prints no secret) ----
python $B/make_replacements.py $M $B/replacements.txt

# ---- 5. Rewrite (blob contents only, no path removal; rewrites all refs of this fresh clone) ----
git filter-repo --replace-text $B/replacements.txt

# ---- 6. Verify V1–V11 (§5). Do not continue unless ALL pass. ----
git rev-parse feature/database-setup^{tree}     # == 3fe546cc3499454b55f2a373bfd265fa70fc30a4
diff <(git --git-dir=$M ls-tree -r main | awk '{print $4,$3}') \
     <(git ls-tree -r main | awk '{print $4,$3}') | awk '/^[<>]/{print $2}' | sort -u   # 4 paths
#   (--branches on the mirror side: the mirror also holds refs/pull/*, which are not rewritten)
diff <(for c in $(git --git-dir=$M rev-list --branches); do git --git-dir=$M ls-tree -r $c; done | awk '{print $4,$3}' | sort -u) \
     <(for c in $(git rev-list --branches); do git ls-tree -r $c; done | awk '{print $4,$3}' | sort -u) \
     | awk '/^[<>]/{print $2}' | sort -u                                              # 6 paths only
#   + masked V1/V2 scan (same perl counting method as Phase 9.2, S loaded from $M, never echoed)

# ---- 7. Push with lease (explicit expected SHAs) ----
git remote add origin https://github.com/mahmoud-alkrad/Outcome-Based-Education.git
git push origin \
  --force-with-lease=main:e14abb88234835b11e9da5cb290b2159ed8b9aed \
  --force-with-lease=feature/database-setup:d5c69486422d355759a728fd66e79a304810b732 \
  main feature/database-setup

# ---- 8. Post-push ----
git ls-remote origin                     # branches show NEW SHAs; refs/pull/* still old
#   -> Contact GitHub Support: request removal of cached views + refs/pull/1, refs/pull/2
#      and garbage collection of unreachable objects (give them the old SHAs).
#   -> Replace the local project folder with a fresh clone (§6).
#   -> Securely delete $B/replacements.txt; keep the mirror encrypted for the retention window, then delete.
```

## 8. Recommended next action

1. **Look at PR #1 on GitHub** (`refs/pull/1/head` → `7fee850`). Find out whether it is open, what it contains, and whether it descends from `e14abb8`. In the browser, also check whether the repo is public or private, whether it has forks, and whether `main` is branch-protected.
2. **Install Python 3 and `git-filter-repo`.**
3. **Run the backup (§3)** and confirm its integrity.
4. Then approve a dedicated **execution phase** that runs §7 steps 2–8, stopping at step 6 if any verification fails.
5. Afterwards, contact GitHub Support about the PR refs and cached objects. Also confirm the app uses a least-privilege SQL login rather than `sa`.

## 9. Final safety check (this phase)

| Item | Count |
|---|---|
| Existing file modifications | **0** (`git status` was clean, and only this new report file was created) |
| Staged changes | **0** |
| Commits | **0** |
| Pushes | **0** (`git fetch --dry-run` and `git ls-remote` are read-only) |
| History rewrites | **0** |
| Backups / filter-repo / BFG runs | **0** |
| Database changes | **0** |

**PHASE 9.2 PREPARATION COMPLETE — AUDIT ONLY. NO CLEAR, NO HISTORY REWRITE, NO FORCE PUSH, NO COMMIT, NO PUSH.**
