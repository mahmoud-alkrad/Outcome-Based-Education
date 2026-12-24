# Phase G-05 — Git Worktree Cleanup & Consolidation Report

Date: 2026-11-30 · Repository: `C:\Users\User\Downloads\Outcome-Based-Education-OBE-system-main`

**Scope:** Git index and worktree housekeeping only.

**What this phase did not do:**
- no application source, schema or migration change
- no tests and no app run
- no push, force-push or history rewrite

## 1. Initial Git status

**Main checkout:** `feature/database-setup` @ `d2b3aa2`, 4 ahead of `origin/feature/database-setup` (`1f557b5`).

```
## feature/database-setup...origin/feature/database-setup [ahead 4]
 m .claude/worktrees/phase-11-17
 M .claude/worktrees/phase-11-18
```

## 2. Worktrees and branches inspected

| Worktree / branch | HEAD | State | Contents preserved elsewhere? |
|---|---|---|---|
| Main checkout, `feature/database-setup` | `d2b3aa2` | Only the 2 gitlink lines | — (target branch) |
| `.claude/worktrees/phase-11-18`, branch `phase-11-18` | `fd34825` | **Clean** (`status --porcelain --ignored` empty) | **Yes.** `git merge-base --is-ancestor phase-11-18 feature/database-setup` is true, and `6a2b799` and `fd34825` are both contained in `feature/database-setup` (merged in `9d440f9`) |
| `.claude/worktrees/phase-11-17`, detached | `4445f17` | `M UserController.cs`, `M Program.cs`, `?? PHASE_11_17_NEXT_ISSUE_FIX_REPORT.md`, ignored `obj/` | **Partly.** `4445f17` is on the branch, but the uncommitted **alternative 11.17 report draft** (147 lines, different text) and a **2-line `Program.cs` comment variant** exist only here (G-01 §4) |
| `main` / `origin/main` | `e14abb8` | Untouched | — |

**Phase 11.18–11.22 preservation, verified on `feature/database-setup`:**
- `git diff phase-11-18 HEAD -- 'PHASE_*.md' Outcome-Based-Education-OBE-system-main/OBE/Views` is empty.
- All 22 `PHASE_11_*.md` reports are present (11.1 to 11.22).

## 3. R-01: definition and resolution

**Definition** (`PHASE_11_22_FINAL_ISSUE_RECONCILIATION.md` §2.3, `GIT_CONSOLIDATION_INVENTORY_REPORT.md` §6):
- Commits `e47d77b` and `1f557b5` recorded two worktree folders as mode-`160000` gitlinks:
  - `.claude/worktrees/phase-11-17` → `4445f17`
  - `.claude/worktrees/phase-11-18` → `e47d77b`
- There is no `.gitmodules` file.
- Effects:
  - clones get empty "submodule" folders
  - `git status` permanently showed the folders as modified
  - a root `git add -A` could re-record them

**Exactly what was needed:**
1. Remove the 2 index entries **without touching the folders** (`git rm --cached`).
2. Add an ignore rule so they cannot be re-added.
3. Commit those two changes on their own.

**Resolution: commit `6daf2f2` "chore: untrack accidental worktree gitlinks (R-01)"**

```
D  .claude/worktrees/phase-11-17
D  .claude/worktrees/phase-11-18
M  .gitignore   (+3 lines: blank, comment, ".claude/worktrees/")
```

**Verification:**
- `git ls-files -s .claude` now prints nothing.
- `git check-ignore -v .claude/worktrees/phase-11-17` gives `.gitignore:30:.claude/worktrees/`.
- The main checkout's `git status` is clean.
- Both worktree folders were still intact immediately after the commit:
  - `phase-11-17` still had its 3 changes
  - `phase-11-18` was still at `fd34825`
- The gitlinks remain in older commits' history. That is harmless, and removing them would need a history rewrite, which is out of scope. It can ride along with the planned OBE-03 rewrite.

## 4. Actions performed (in order)

| # | Command | Result |
|---|---|---|
| 1 | Read-only inspection: `status`, `worktree list`, `branch -vv`, `ls-files -s .claude`, `merge-base --is-ancestor`, `branch --contains`, `diff`, `status` in each worktree | §1 and §2 |
| 2 | `git rm --cached --quiet -- .claude/worktrees/phase-11-17 .claude/worktrees/phase-11-18` | Index entries removed; folders untouched |
| 3 | Appended `.claude/worktrees/` (with a comment) to `.gitignore`; `git add -- .gitignore` | Staged |
| 4 | `git commit` | **`6daf2f2`** (3 files: 2 deletions + `.gitignore`) |
| 5 | Re-checked `phase-11-18` was clean and an ancestor of `feature/database-setup`, then ran `git worktree remove .claude/worktrees/phase-11-18` (**no `--force`**) | Worktree removed |
| 6 | `git branch -d phase-11-18` (lowercase `-d`, which refuses unmerged branches) | "Deleted branch phase-11-18 (was fd34825)". The commit is still reachable from `feature/database-setup` |

## 5. Preserved or removed

| Item | Outcome |
|---|---|
| All Phase 11.18–11.22 code and reports | **Preserved** on `feature/database-setup` (`6a2b799`, `fd34825`, merge `9d440f9`) |
| All other reports (G-01, consolidation, compile fix, runtime) | **Preserved** (committed in `d2b3aa2`) |
| Worktree `.claude/worktrees/phase-11-18` | **Removed.** It was clean and fully merged |
| Branch `phase-11-18` | **Deleted.** Fully merged; `fd34825` is on `feature/database-setup` |
| Worktree `.claude/worktrees/phase-11-17` (detached @ `4445f17`) | **Preserved, not removed.** It holds the only copy of the alternative 11.17 report draft and the `Program.cs` comment variant. Removing it would lose that content, so per the rules it was kept |
| Backup `C:\Users\User\Backups\OBE-consolidation-20261130-213424\` | Preserved (untouched) |
| Branches `main`, `feature/database-setup` | Preserved |

## 6. Final Git status

```
## feature/database-setup...origin/feature/database-setup [ahead 5]
?? GIT_WORKTREE_CLEANUP_REPORT.md        (this report, left untracked)
```

```
6daf2f2 chore: untrack accidental worktree gitlinks (R-01)
d2b3aa2 fix compile errors and save verification reports
9d440f9 Merge branch 'phase-11-18' into feature/database-setup
fd34825 fix: NEW-17 CLO fallback label; add Phase 11.21-11.22 reports
6a2b799 fix: improve CLO course selection and empty state
1f557b5 fix ua                            ← origin/feature/database-setup (nothing pushed)
```

**Worktrees now:**
- the main checkout (`feature/database-setup` @ `6daf2f2`)
- `.claude/worktrees/phase-11-17` (detached @ `4445f17`, 3 uncommitted changes, unchanged)

**Other state:** there are no stashes. `.claude/worktrees/` is now ignored.

## 7. Remaining risks and blockers

1. **The `phase-11-17` worktree needs your decision.** Either:
   - keep its alternative 11.17 draft and comment wording, by copying the draft into the repo under a distinct name and committing it, or
   - discard them.

   After that, it can be removed with `git worktree remove --force .claude/worktrees/phase-11-17`. `--force` is required because it is dirty. Until then, do not delete `.claude/`.
2. **5 local commits are not pushed.** A normal `git push origin feature/database-setup` needs your approval. A clone of `origin` still contains the R-01 gitlinks until then.
3. **The old gitlinks are still in history** (`e47d77b`, `1f557b5`). This is harmless. They can be removed only with a history rewrite, which should be combined with the OBE-03 credential rewrite. Push before that rewrite.
4. **This report is untracked.** Commit it if you want it in the repository.
5. **Carried over:**
   - the signed-in runtime checks are still unverified (`RUNTIME_BROWSER_VERIFICATION_REPORT.md` §8)
   - the Phase 11.22 open and blocked items (OBE-03, OBE-08, OBE-24, U-01 to U-05)

Phase G-05 is complete. No push was made and no further phase was started.
