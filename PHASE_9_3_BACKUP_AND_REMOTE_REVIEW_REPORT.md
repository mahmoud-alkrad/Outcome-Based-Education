# Phase 9.3 — Secure Backup & Remote Repository Review

**Date:** 2026-11-29
**Scope:** Create and verify pre-rewrite backups, plus a read-only review of the GitHub repository.
**Credential handling:** No password (old or new) or server hostname appears in this report or in any command output. Scans held the old value only in an un-echoed variable and reported counts and paths only.

> ⚠️ **SENSITIVE BACKUPS:** All three backups contain the previously exposed SQL Server credential in their Git history (and the working copy contains the full `.git` directory). Treat them as secrets. Do not upload, sync, email or share them. Keep them only until the rewrite has been verified and the retention window has passed, then delete them securely.

---

## 1. Backup location

`C:\Users\User\Backups\OBE-pre-history-rewrite-20261129-013651\`

**Not cloud-synced (verified):**
- OneDrive's root is `C:\Users\User\OneDrive`. Only Desktop, Documents and Pictures are redirected into it.
- `C:\Users\User\Backups` lies outside every redirected or synced folder. No Dropbox, Google Drive, iCloud or Box folders or processes were found.
- **NTFS access** (inherited from the user profile): `DESKTOP-JB6SO1P\User`, `SYSTEM` and `BUILTIN\Administrators` only. No other users or groups.

| Backup | Path (inside backup dir) | Size |
|---|---|---|
| Git mirror of GitHub remote | `OBE-mirror.git\` | 15,835,246 bytes |
| Git bundle of all local refs | `OBE-local-all.bundle` | 15,567,564 bytes |
| Working-directory copy (incl. `.git`, ignored files) | `OBE-working-copy\` | 72,112,732 bytes, 870 files |

## 2. Backup verification results

### 2a. Mirror (`OBE-mirror.git`)
| Check | Result |
|---|---|
| `git clone --mirror` | Completed successfully ✅ |
| `git fsck --full` | Exit 0, no errors ✅ |
| `remote.origin.mirror` | `true` ✅ |
| `refs/heads/main` | `e14abb88234835b11e9da5cb290b2159ed8b9aed` ✅ (matches the expected value) |
| `refs/heads/feature/database-setup` | `d5c69486422d355759a728fd66e79a304810b732` ✅ |
| `refs/pull/1/head` | `7fee85047673c015880cffe7af24243d16a68771` (captured) |
| `refs/pull/2/head` | `d5c69486422d355759a728fd66e79a304810b732` |
| `refs/pull/2/merge` | `6b12388a4fe634476f8637728152436aeda02efd` |
| Commits on branches / on all refs | 10 / 13 ✅ |

| Mirror pack file | Bytes | SHA-256 |
|---|---|---|
| `pack-19fe00ec673db2fb693ad290fac1ad111e51752b.pack` | 15,788,029 | `035ADEE2A4188EA3825183FA7A9C6A7967610A11A672E3CEB9C19A323A33D8E0` |
| `pack-19fe00ec673db2fb693ad290fac1ad111e51752b.idx` | 17,144 | `47B223A5C4BE8B106F67B47A828BB8648DEEFAF77B2F1CBD8090281EEB622381` |
| `pack-19fe00ec673db2fb693ad290fac1ad111e51752b.rev` | 2,348 | `E34ACF47F539309A0D4130B482B943595E83A050EACA9A3B261C27AA7D2E09EA` |

### 2b. Bundle (`OBE-local-all.bundle`)
| Check | Result |
|---|---|
| `git bundle verify` | "is okay", "records a complete history", sha1 ✅ |
| Refs (6) | `refs/heads/main` `e14abb8`, `refs/heads/feature/database-setup` `d5c6948`, `refs/remotes/origin/{HEAD,main}` `e14abb8`, `refs/remotes/origin/feature/database-setup` `d5c6948`, `HEAD` `d5c6948` ✅ |
| SHA-256 | `359EBECF0106BC0612A73CC99F2238251B9732404F41E55CE72F5695128F7818` |

> The bundle has only local refs. It does **not** include `refs/pull/*`, which exist only on GitHub and are captured in the mirror.

### 2c. Working-directory copy (`OBE-working-copy`)
| Check | Result |
|---|---|
| Copy completed (`cp -a`) | ✅ |
| File count source vs copy | 870 = 870 ✅ |
| Byte total source vs copy | 72,112,732 = 72,112,732 ✅ |
| `diff -rq` (excluding `.git`) | 0 differences ✅ |
| `git fsck --full` in copy | OK ✅ |
| Copy HEAD / branch | `d5c6948` / `feature/database-setup` ✅ |

Taking a SHA-256 of every file in the 870-file copy was not practical. Integrity is shown instead by the identical file count and byte total, the zero-difference recursive comparison, and a clean `fsck`.

## 3. GitHub repository review (read-only, unauthenticated public REST API)

| Item | Result |
|---|---|
| **Visibility** | **PUBLIC** (`private: false`) ⚠️ |
| Default branch | `main` |
| Archived / is a fork | No / No |
| **Forks** | **0** (`forks_count: 0`, fork list empty, `network_count: 0`) |
| **PR #1** "test mode" | **Closed, not merged** (closed 2026-11-07). Head branch `test-add-comment` @ `7fee850` (branch since **deleted**, only `refs/pull/1/head` remains). Base `main` @ `e14abb8`. |
| **PR #2** "Add initial database migration and security improvements" | **Open**, not merged. Head `feature/database-setup` @ `d5c6948`, base `main` @ `e14abb8`. |
| Branch protection, `main` | `protected: false` |
| Branch protection, `feature/database-setup` | `protected: false` |
| Rulesets (repo-level, and those applying to either branch) | None (empty lists) |
| **Force push allowed?** | **Yes, on both branches.** No protection or rulesets block it. |
| Protection detail endpoint | 401 (needs auth), which is consistent with `protected: false` |

### 3a. PR #1 content (newly found exposure, masked scan of the mirror)
PR #1 contains two commits that are on **no branch**:

| Commit | Parent | Message | Password-context matches of old credential |
|---|---|---|---|
| `7456bfc` | `e14abb8` | test mode | `AppDbContext.cs` (1), `ObeContext.cs` (1), `appsettings.json` (1), `bin/Debug/net8.0/appsettings.json` (1), plus the old hostname in the same files |
| `7fee850` | `7456bfc` | add new connection string | Same 4 files, and `appsettings.json` now has **2** matches (an added second connection string reuses the **same** old credential) |

- No **different** credential was found in PR #1. The only "other" password-like hit was `UserController.cs` (`Password = password`), which is a C# assignment, not a secret, and is identical to `e14abb8`.
- `refs/pull/2/merge` (`6b12388`, GitHub-generated) contains the two reports in their **pre-redaction** state (`PHASE_1_SECURITY_REPORT.md`, `PROJECT_AUDIT.md`, 1 each). It will be regenerated by GitHub after the next push to PR #2.

**Consequence:** a branch rewrite cannot remove `7456bfc`, `7fee850` or the old commits referenced by `refs/pull/*`. They stay publicly reachable by SHA until **GitHub Support** purges them.

## 4. Local Git verification

| Item | Value |
|---|---|
| Current branch | `feature/database-setup` (unchanged) |
| HEAD | `d5c69486422d355759a728fd66e79a304810b732` (unchanged) |
| Local `main` / `origin/main` / remote `main` | `e14abb8` / `e14abb8` / `e14abb8` ✅ |
| Local / remote `feature/database-setup` | `d5c6948` / `d5c6948` ✅ |
| Remote URL | `https://github.com/mahmoud-alkrad/Outcome-Based-Education.git` (no embedded credentials) |
| Commits (all local refs) | 10 |
| Working tree | `?? PHASE_9_2_HISTORY_CLEANUP_PREPARATION_REPORT.md` (from Phase 9.2, still uncommitted) and `?? PHASE_9_3_BACKUP_AND_REMOTE_REVIEW_REPORT.md` (this report). No tracked file is modified. |
| Staged | 0 |
| **Backup completeness** | Every branch, every remote-tracking ref and every GitHub `refs/pull/*` ref is backed up (mirror plus bundle), and so is the full working directory ✅ |

## 5. Blockers and risks

| # | Item | Severity |
|---|---|---|
| R1 | **The repo is public.** The old credential has been publicly visible in history since 2026-11-02. Assume it was harvested. Rotation (user-reported) is the real fix. | High (mitigated by rotation) |
| R2 | **`refs/pull/1/head` and `refs/pull/2/*` cannot be rewritten** by a push. PR #1 holds two extra commits with the credential. Only GitHub Support can purge them. | High for full cleanup |
| R3 | **PR #2 is open.** Force-pushing both its head and base rewrites its commit list. Review comments on old commits become "outdated". | Medium |
| R4 | No branch protection: force push works, but nothing guards against mistakes either. Use `--force-with-lease` with explicit SHAs. | Medium |
| R5 | Tooling not yet installed (Python, `git-filter-repo`). | Blocker for Phase 9.4 |
| R6 | Backups contain the secret and must stay protected (see the warning above). | Ongoing |
| R7 | The Phase 9.2 and 9.3 reports are untracked. They are not lost (they are also in the working-copy backup), but they should be committed after the rewrite. | Low |

## 6. Manual actions required before Phase 9.4

1. **Approve installing** Python 3 (python.org, "Add to PATH") and `python -m pip install git-filter-repo`. Nothing was installed in this phase.
2. **Decide about PR #2:** keep it open across the rewrite, or close it and reopen it after the rewrite for a clean commit list. Closing is simpler.
3. **Plan the GitHub Support request** (after the rewrite push): ask them to remove cached views and the `refs/pull/1` and `refs/pull/2` refs, and to garbage-collect the unreachable commits `e14abb8`, `7456bfc`, `7fee850`, `6b12388` and `428e88b`…`d5c6948`. Use https://support.github.com/ → "Remove sensitive data".
4. **Choose whether to extend the rewrite** to `refs/pull/1` content. It can't be pushed, so it relies on GitHub Support either way.
5. **Confirm credential rotation** is complete and that the app no longer uses `sa`. This is user-side and not verified here.
6. **Commit plan for the untracked reports:** do it after the rewrite (preferred), so the history being rewritten stays exactly the audited `d5c6948`.

## 7. Recommendation for Phase 9.4

Once Python and `git-filter-repo` are installed (with your approval), run the Phase 9.2 §7 execution plan against a **fresh clone of `OBE-mirror.git`**:
1. Use the anchored-regex rewrite only, with no path removal.
2. Run verification V1–V11, including the **unchanged `feature/database-setup` tree hash `3fe546cc…`**.
3. Push both branches with `--force-with-lease=main:e14abb88…` and `--force-with-lease=feature/database-setup:d5c69486…`.
4. Then file the GitHub Support request for `refs/pull/*` and cached objects.

## 8. Final verification (this phase)

| Item | Result |
|---|---|
| Project working tree altered (other than this new report) | **No.** No tracked file is modified. The only other untracked file is the pre-existing Phase 9.2 report. |
| Files staged | **0** |
| Commits created | **0** (HEAD still `d5c6948`) |
| Pushes / pulls | **0** (the remote branch tips are unchanged) |
| History rewrite / filter-repo / BFG | **0** |
| Branch changes | **0** |
| Remote settings changed | **0** (read-only API GETs only) |
| Software installed | **0** |
| Database touched | **No** |
| Backups verified | **Yes.** Mirror fsck OK, bundle verified, working copy is identical. |

**PHASE 9.3 COMPLETE — BACKUP AND READ-ONLY REVIEW ONLY. NO HISTORY REWRITE, NO FORCE PUSH, NO COMMIT, NO PUSH. PHASE 9.4 NOT STARTED.**
