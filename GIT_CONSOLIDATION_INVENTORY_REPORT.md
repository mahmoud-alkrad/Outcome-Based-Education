# Phase G-01 — Git Consolidation Inventory & Safety Check

Date: 2026-11-30 · Mode: **inventory and planning only**

**What this phase did not do:**
- No file was modified. This report is the only file created.
- Nothing was staged, committed, merged, cherry-picked, pushed, reset, rebased or deleted.
- No build, test, run or database access was performed. No secrets or connection strings were opened.
- The only Git commands used were read-only: `worktree list`, `status`, `log`, `diff`, `ls-tree`, `ls-files`, `merge-base`, `reflog`, `branch -vv`, `cat-file`, and the trivial (read-only, prints-only) form of `merge-tree`.

Paths are relative to the main repository root `C:\Users\User\Downloads\Outcome-Based-Education-OBE-system-main` unless stated otherwise. `OBE/` is short for `Outcome-Based-Education-OBE-system-main/OBE/`.

> **Correction to the task text:** Phase 11.21 is **NEW-17** (the "Unknown Course" label), not NEW-13. **NEW-13** (rate limit on Register) is **Phase 11.17**. Both are inventoried below.

---

## 1. Worktree inventory

| # | Path | Branch | HEAD | Upstream |
|---|---|---|---|---|
| W0 (main) | `C:\Users\User\Downloads\Outcome-Based-Education-OBE-system-main` | `feature/database-setup` | `1f557b5` ("fix ua") | `origin/feature/database-setup` @ `1f557b5`: **in sync** (0 ahead, 0 behind) |
| W1 | `.claude\worktrees\phase-11-17` | **detached HEAD** | `4445f17` ("fix ua") | — |
| W2 | `.claude\worktrees\phase-11-18` | `phase-11-18` | `6a2b799` ("fix: improve CLO course selection and empty state") | none (local only) |

**Other refs:**
- `main` and `origin/main` are both at `e14abb8 init project`.
- `origin/HEAD` points to `origin/main`.
- There are no tags and no stashes.

## 2. Branch and commit inventory

```
* 6a2b799  (phase-11-18)                 NEW-14/15/16 + reports 11.18–11.20
| * 1f557b5 (feature/database-setup, origin/feature/database-setup)  gitlink .claude/worktrees/phase-11-18 only
|/
* e47d77b  NEW-13 + report 11.17 + gitlink .claude/worktrees/phase-11-17   ← merge-base
* 4445f17  NEW-12 + report 11.16                                          ← W1 HEAD
* … (earlier phases, all on feature/database-setup and pushed)
* e14abb8  init project (main, origin/main)
```

| Commit | Contents (files) | On `feature/database-setup`? | Pushed? |
|---|---|---|---|
| `4445f17` | `OBE/Controllers/UserController.cs`, `PHASE_11_16_NEW12_REGISTER_VALIDATION_ERRORS_REPORT.md` | Yes | Yes |
| `e47d77b` | `OBE/Controllers/UserController.cs`, `OBE/Program.cs`, `PHASE_11_17_NEXT_ISSUE_FIX_REPORT.md`, **gitlink** `.claude/worktrees/phase-11-17` | Yes | Yes |
| `1f557b5` | **gitlink** `.claude/worktrees/phase-11-18` only (`A`) | Yes (tip) | Yes |
| `6a2b799` | `M OBE/Views/CourseGoal/GetCourseGoals.cshtml`; `A PHASE_11_18_NEXT_ISSUE_FIX_REPORT.md`, `A PHASE_11_19_…`, `A PHASE_11_20_…` | **No** | **No** |

- **Reachability:** `4445f17` is contained in both `feature/database-setup` and `phase-11-18`, so W1's detached HEAD is not at risk.
- **Reflog** for `phase-11-18`: created from `e47d77b`, then one commit `6a2b799`.

## 3. Git status for every worktree

**W0: main (`feature/database-setup`)**
```
## feature/database-setup...origin/feature/database-setup
 m .claude/worktrees/phase-11-17          ← gitlink, worktree is dirty
 M .claude/worktrees/phase-11-18          ← gitlink, recorded e47d77b, now 6a2b799
?? PHASE_11_22_FINAL_ISSUE_RECONCILIATION.md
```
- The application source is clean against HEAD.
- The only ignored files are `Outcome-Based-Education-OBE-system-main/.vs/` and `OBE/OBE.csproj.user`. These are IDE files, not work.

**W1: `phase-11-17` (detached @ `4445f17`)**
```
 M Outcome-Based-Education-OBE-system-main/OBE/Controllers/UserController.cs   (+3)
 M Outcome-Based-Education-OBE-system-main/OBE/Program.cs                      (+17/−2)
?? PHASE_11_17_NEXT_ISSUE_FIX_REPORT.md
```

**W2: `phase-11-18` (@ `6a2b799`)**
```
 M Outcome-Based-Education-OBE-system-main/OBE/Views/CourseGoal/GetCourseGoals.cshtml   (1 line: NEW-17)
?? PHASE_11_21_NEXT_ISSUE_FIX_REPORT.md
?? PHASE_11_22_FINAL_ISSUE_RECONCILIATION.md
```

## 4. Complete list of pending (not on `feature/database-setup`) changes

| # | Item | Location | State | Already in `feature/database-setup`? |
|---|---|---|---|---|
| P1 | NEW-14, NEW-15, NEW-16 (`GetCourseGoals.cshtml`, +7/−1, 3 hunks) | W2 | Committed `6a2b799` | **No.** W0's file still has no "All Courses" option and no placeholder, `colspan="5"` and `'Unknown Program'` |
| P2 | Reports 11.18, 11.19, 11.20 | W2 | Committed `6a2b799` | **No** |
| P3 | NEW-17 (`GetCourseGoals.cshtml:625`, `'Unknown Program'` → `'Unknown Course'`) | W2 | **Uncommitted** | **No** |
| P4 | Report 11.21 | W2 | **Untracked** | **No** |
| P5 | Report 11.22 | W2 **and** W0 | **Untracked in both.** The two copies are byte-identical (`cmp` and SHA-256 `48da9f3f…af72b8da8`) | **No** (untracked in W0) |
| P6 | Alternative NEW-13 comment wording in `OBE/Program.cs` lines 114–115 | W1 | Uncommitted | Functionally **yes**. Only the two-line comment differs (see below) |
| P7 | Alternative draft of report 11.17 (147 lines) | W1 | Untracked | **No.** The committed version (`e47d77b`, 136 lines) is a **different text** (see below) |
| P8 | This report (`GIT_CONSOLIDATION_INVENTORY_REPORT.md`) | W0 | Untracked | No |

**W1 compared with `feature/database-setup` HEAD:**
- `UserController.cs`: **identical** to HEAD.
- `Program.cs` differs only in this comment:
  - HEAD: `// Only the Login POST opts in (…); no other endpoint is limited.` / `// (NEW-13 adds a second policy for the Register POST below.)`
  - W1: `// Only the Login POST and (NEW-13) the Register POST opt in (…);` / `// no other endpoint is limited.`
- `PHASE_11_17_NEXT_ISSUE_FIX_REPORT.md` is an earlier or alternative draft. It has a different title ("No Rate Limiting on the Register Endpoint"), different wording, and is 11 lines longer. The **code fix itself is fully committed**. Only this prose and the comment wording are unique to W1.

## 5. Phase/fix-to-worktree mapping

| Phase | Fix | Worktree(s) | State | Commit | Files |
|---|---|---|---|---|---|
| 11.1–11.16 | OBE-10 refinement, OBE-23 residual, NEW-01 to NEW-12 | W0, W1, W2 (history) | Committed, pushed | up to `4445f17` | various |
| 11.17 | NEW-13 | W0, W2 (committed); W1 (uncommitted duplicate and alternative draft) | Committed, pushed | `e47d77b` | `UserController.cs`, `Program.cs`, report 11.17 |
| 11.18 | NEW-14 | W2 | Committed, **local only** | `6a2b799` | `GetCourseGoals.cshtml`, report 11.18 |
| 11.19 | NEW-15 | W2 | Committed, **local only** | `6a2b799` | `GetCourseGoals.cshtml`, report 11.19 |
| 11.20 | NEW-16 | W2 | Committed, **local only** | `6a2b799` | `GetCourseGoals.cshtml`, report 11.20 |
| 11.21 | NEW-17 | W2 | **Uncommitted / untracked** | — | `GetCourseGoals.cshtml`, report 11.21 |
| 11.22 | Reconciliation report | W2 and W0 (identical copies) | **Untracked** | — | `PHASE_11_22_FINAL_ISSUE_RECONCILIATION.md` |
| G-01 | This report | W0 | Untracked | — | `GIT_CONSOLIDATION_INVENTORY_REPORT.md` |

## 6. Gitlink / R-01 findings

| Path | Index entry on `feature/database-setup` | Introduced by | Points to |
|---|---|---|---|
| `.claude/worktrees/phase-11-17` | mode `160000` (gitlink), **tracked** | `e47d77b` | `4445f17` |
| `.claude/worktrees/phase-11-18` | mode `160000` (gitlink), **tracked** | `1f557b5` | `e47d77b` |

- **What they are:**
  - There is no `.gitmodules` and no `submodule.*` config, and nothing in `.gitignore` covers `.claude/`.
  - These are accidental "submodule" pointers. They were created because a `git add` at the repo root picked up the worktree folders, each of which contains a `.git` file.
  - They are on `origin/feature/database-setup`.
  - The `phase-11-17` gitlink is also inside `6a2b799`'s tree, because it was inherited from `e47d77b`.
- **Effect:**
  - Clones get empty, unresolvable folders.
  - W0's `git status` permanently shows ` m` / ` M` whenever a worktree changes or moves.
  - A future `git add -A` or `git commit -a` in W0 would record a new gitlink SHA, which is how `1f557b5` was created.
- **Would removing them affect real work? No, if done with `--cached` only.**
  - A gitlink holds just a commit ID. The worktrees' real files and history live in their own folders and in the shared `.git` object store.
  - `git rm --cached <path>` removes only the index entry. The folders and their contents stay untouched.
- **Dangers to avoid:**
  1. `git rm` **without** `--cached`, or `git rm -r`, can delete the worktree directory from disk.
  2. `git clean -fdx`, or deleting `.claude/` by hand, would destroy W1 and W2. W2 holds the uncommitted P3, P4 and P5.
  3. `git submodule …` commands: these are not submodules.
- **Safest cleanup (to run later, not now):**
  - `git rm --cached .claude/worktrees/phase-11-17 .claude/worktrees/phase-11-18`
  - add `.claude/worktrees/` to the root `.gitignore`
  - commit those two changes alone, in W0, **after** the merge in §7
  - The gitlinks stay in older commits' history. That is harmless, and removing them from history is not worth a rewrite on its own, but it can ride along with the later OBE-03 history rewrite.

## 7. Consolidation plan (ordered; nothing executed)

**Step 0: safety snapshot (no repository changes)**
- Record the current refs: `git rev-parse feature/database-setup phase-11-18 origin/feature/database-setup` should give `1f557b5`, `6a2b799`, `1f557b5`.
- Optionally make a filesystem copy of W1's three changed or untracked files and W2's three, for example in `C:\Users\User\Backups\`.
- Optionally create a safety tag: `git tag pre-consolidation-g01 phase-11-18`.

**Step 1: save the uncommitted work in W2 (on `phase-11-18`)**
- In W2: `git add OBE/Views/CourseGoal/GetCourseGoals.cshtml PHASE_11_21_NEXT_ISSUE_FIX_REPORT.md PHASE_11_22_FINAL_ISSUE_RECONCILIATION.md`, then commit, for example "fix: NEW-17 CLO fallback label; add Phase 11.21–11.22 reports".
- Stage **by explicit path only**. Never use `git add -A` or `.` at the root, which would re-add gitlinks.

**Step 2: decide what happens to W1's unique content (P6, P7)**
- **Recommended:** keep the committed `e47d77b` versions as canonical, because they are already pushed.
- To keep the alternative 11.17 draft, copy it into W2 or W0 under a distinct name, for example `PHASE_11_17_NEXT_ISSUE_FIX_REPORT.ALT_DRAFT.md`, and commit it.
- Adopt the W1 `Program.cs` comment wording only if you prefer it. It is comment-only.
- **Never** commit from W1 directly. It is on a detached HEAD at an older commit, so a commit there would fork NEW-13 a second time.

**Step 3: clear the path for the merge in W0**
- W0 has an **untracked** `PHASE_11_22_FINAL_ISSUE_RECONCILIATION.md`. After Step 1 the same path is tracked on `phase-11-18`.
- A merge will **abort** with "untracked working tree file would be overwritten", even though the content is identical.
- Before merging:
  1. Verify that it is still identical (`cmp` with W2's copy).
  2. Move the W0 copy aside, for example to `C:\Users\User\Backups\`, or delete it, since it is a verified duplicate.
- `GIT_CONSOLIDATION_INVENTORY_REPORT.md` has no counterpart on `phase-11-18`, so it does not block the merge. Commit it to `feature/database-setup` afterwards, in Step 5.

**Step 4: merge into `feature/database-setup` (in W0)**
- Run `git merge --no-ff phase-11-18` in W0. Alternatives:
  - `git cherry-pick 6a2b799 <step-1 commit>`
  - a fast-forward is **not** possible, because `1f557b5` is on the target only

  A merge keeps the commit IDs, which makes the step 8 checks simpler.
- **Predicted result:** a clean merge with no conflicts. The read-only `git merge-tree e47d77b 1f557b5 6a2b799` shows no overlapping paths:
  - `1f557b5` adds only `.claude/worktrees/phase-11-18`.
  - `6a2b799` touches only `GetCourseGoals.cshtml` and adds three new report files.
  - The Step 1 commit adds the 11.21 and 11.22 reports and modifies the same view file that only `phase-11-18` touches.

**Step 5: fix R-01 (in W0, in its own commit)**
- `git rm --cached .claude/worktrees/phase-11-17 .claude/worktrees/phase-11-18`. Use `--cached` only, as §6 explains.
- Append `.claude/worktrees/` to `.gitignore`.
- Optionally add `GIT_CONSOLIDATION_INVENTORY_REPORT.md`.
- Commit, for example "chore: untrack accidental worktree gitlinks (R-01)".

**Step 6: push**
- `git push origin feature/database-setup`. This is a normal push, not a force-push.

**Step 7: retire the worktrees (only after Step 8 passes)**
- **W1:**
  1. Copy out anything kept from Step 2.
  2. `git worktree remove --force .claude/worktrees/phase-11-17`. `--force` is needed because W1 is dirty, so confirm its content was preserved or rejected first.
- **W2:** run `git worktree remove .claude/worktrees/phase-11-18`. This should need no force once it is clean.
- Optionally delete branch `phase-11-18` with `git branch -d`. Lowercase `-d` refuses if the branch is not merged, which is a safety check.

**Step 8: verification that nothing was lost (before Step 7)**
1. `git branch --contains 6a2b799` and `git branch --contains <step-1 commit>` should both list `feature/database-setup`.
2. `git diff phase-11-18 feature/database-setup -- Outcome-Based-Education-OBE-system-main/ 'PHASE_*.md'` should be empty.
3. In W0, `grep` `GetCourseGoals.cshtml` should show:
   - `All Courses`
   - `-- Select Course --`
   - `colspan="6"`
   - `'Unknown Course'`
4. `ls PHASE_11_*.md` in W0 should list 11.1 to 11.22, which is 22 files.
5. `git ls-files -s .claude` should print nothing, and `git status` should show no ` m`/` M` gitlink lines.
6. `git status` in W0 should be clean. `git log origin/feature/database-setup -1` should equal the local tip.
7. `GetCourseGoals.cshtml` should still be UTF-8 with BOM and CRLF (`file …`). Then `git diff --ignore-cr-at-eol --stat` should equal `git diff --stat` for the merged range.
8. After all of that, run the build, test and runtime verification from Phase 11.22 §6 step 2. It is outside this Git plan.

## 8. Risks and conflict predictions

| Risk | Likelihood | Impact | Mitigation |
|---|---|---|---|
| Merge aborts on the untracked W0 copy of report 11.22 | **Certain** if not handled | Merge does not start (no damage) | Step 3 |
| Content conflict between `phase-11-18` and `feature/database-setup` | Very low (no shared paths, per `merge-tree`) | — | Step 4 prediction; resolve by hand if it ever happens |
| `git add -A` re-creates the gitlinks (as in `1f557b5`) | Medium | R-01 returns | Stage by explicit path; Step 5 `.gitignore` |
| `git rm` without `--cached` on a gitlink path | Low | **Deletes worktree files**, including uncommitted NEW-17 | Use `--cached` only; complete Step 1 first |
| `git clean -fdx` / manual delete of `.claude/` | Low | Loses W1/W2 uncommitted work | Never run before Steps 1–2 and 8 |
| Committing from W1 (detached, old base) | Low | Second, diverging NEW-13 | Step 2: never commit in W1 |
| Losing the W1 alternative 11.17 draft or comment | Medium (it is easy to overlook) | Loss of non-canonical prose only (the code is already committed) | Step 2 decision |
| Removing branch/worktree `phase-11-18` before merge | Low | `6a2b799` only in reflog; NEW-17 lost | Step 7 only after Step 8 |
| Future OBE-03 history rewrite changes all commit IDs | Planned later | Unmerged work would be stranded | Finish this consolidation **before** any rewrite |
| CRLF/BOM churn on `GetCourseGoals.cshtml` | Low | Noisy diffs | Step 8.7 |
| No build since Phase 10.2 | — | The merged branch may not compile | Phase 11.22 §6 step 2 |

## 9. Accuracy review

Every hash, path, status line and count above was taken from the read-only commands run in this phase. They were cross-checked as follows:
- `git worktree list --porcelain` matches §1.
- `git diff --name-status e47d77b 1f557b5` / `e47d77b 6a2b799` match §2.
- `git ls-files -s .claude` matches §6.
- W1 vs HEAD was compared file by file, and the 11.22 copies were compared with `cmp`.

No statement here depends on a build, test or runtime check.

Phase G-01 is complete. The consolidation has **not** been executed.
