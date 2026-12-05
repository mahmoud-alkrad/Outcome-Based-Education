# Phase G-07 — Archive Unique Draft and Safely Remove Worktree

Date: 2026-11-30 · Repository: `C:\Users\User\Downloads\Outcome-Based-Education-OBE-system-main` · Branch: `feature/database-setup` @ `6daf2f2` (unchanged)

**What this phase did not do:**
- No application code, existing report, database, migration or secret was touched.
- Nothing was staged, committed or pushed, and no history was rewritten.
- No other branch or worktree was removed.

## 1. Archive path

**`PHASE_11_17_NEXT_ISSUE_FIX_REPORT.WORKTREE_DRAFT.md`** is at the repository root. It is untracked, because committing was not requested.

- It was copied with `cp -p` from `.claude/worktrees/phase-11-17/PHASE_11_17_NEXT_ISSUE_FIX_REPORT.md`.
- Before copying, I checked that the target did not exist. Nothing was overwritten.
- The committed `PHASE_11_17_NEXT_ISSUE_FIX_REPORT.md` was **not** modified. Its SHA-256 was recorded before the copy and re-checked after (`sha256sum -c` gave OK).

## 2. Verification method and result

| Check | Result |
|---|---|
| `cmp` original draft against the archive | **Byte-identical** (checked once after copying and again immediately before the worktree removal) |
| SHA-256, original and archive | Both `8799dba5dc966a2ec152dd15a2badebb217fe5138f4a985b1b9153a7311eb33c` |
| Size | 8,956 bytes each |
| Archive still matches after the worktree removal | Same SHA-256 |

**Each unique passage from G-06 §2.3 was found in the archive** (one match each):
- **D1 (provenance):**
  - "uncommitted, unreported draft"
  - "adopted, not discarded"
  - "session harness requires background jobs"
  - "main checkout was not modified"
- **D2:** "only change this phase made to the draft"
- **D3:** "never reaches antiforgery"
- **D4:** "lines 112–154"
- **D5:** "failed validations also count"

## 3. Unique content preserved

| Content | Where it is preserved |
|---|---|
| Alternative Phase 11.17 report (D1 to D5) | Repo root `PHASE_11_17_NEXT_ISSUE_FIX_REPORT.WORKTREE_DRAFT.md`, plus a second copy in `C:\Users\User\Backups\OBE-consolidation-20261130-213424\` (same SHA-256) |
| **Exact `Program.cs` comment wording** | See the correction below. Preserved in `C:\Users\User\Backups\OBE-consolidation-20261130-213424\phase-11-17-worktree-uncommitted.patch` (SHA-256 `671b19d6…e8d3816`) and quoted below |
| Worktree's complete uncommitted diff (both files) | The same patch file. `git apply --check --reverse` against the worktree confirmed that it reproduces the worktree's changes relative to `4445f17` exactly |

**Correction to the G-06 review.**
- G-06 §4 said the archived draft "still records the better wording". The re-check showed that the draft *describes* the comment fix but does **not quote** the new wording: `grep` found 0 matches.
- To avoid losing it, the worktree diff was saved as a patch in the existing backup folder. That folder is outside the repository, so no application code was changed or adopted.
- The exact text is:

```
HEAD (committed):
// Only the Login POST opts in ([EnableRateLimiting] in UserController); no other endpoint is limited.
// (NEW-13 adds a second policy for the Register POST below.)

Worktree draft (not adopted):
// Only the Login POST and (NEW-13) the Register POST opt in ([EnableRateLimiting] in UserController);
// no other endpoint is limited.
```

## 4. Pre-removal re-check (step 3)

| Requirement | Result |
|---|---|
| `UserController.cs` holds only the outdated compile-error version | ✅ The only differences from HEAD are lines 80, 82 and 83: `nameof(User.Email/NameAr/NameEn)` (broken) against HEAD's `nameof(OBE.Models.User.…)` |
| `Program.cs` holds only the comment difference | ✅ `diff` shows only lines 114–115 (§3) |
| The alternative report is archived and verified | ✅ §2 |
| `obj/` can be regenerated | ✅ It contains only `Debug/net8.0`, `project.assets.json`, `project.nuget.cache` and `OBE.csproj.nuget.*` (restore and build output) |
| No other unique files | ✅ `git status --porcelain` lists only these 3 paths, and `--ignored` lists only `obj/` |
| No unique commits or refs | ✅ HEAD is `4445f17` (detached), contained in `feature/database-setup`. No branch or tag points at it. `log feature/database-setup..HEAD` lists 0 commits |

## 5. Worktree removal confirmation

```
git worktree remove --force .claude/worktrees/phase-11-17   →  REMOVED
```

- `--force` is required because the worktree had uncommitted changes. All of them were archived and verified first.
- The command ran only after a final `cmp` of draft against archive succeeded.
- `git worktree prune --dry-run -v` reports nothing stale.
- `.claude/worktrees/` is now empty.
- No other worktree or branch was removed.

## 6. Final worktree list

```
C:/Users/User/Downloads/Outcome-Based-Education-OBE-system-main  6daf2f2 [feature/database-setup]
```

Branches: `feature/database-setup` @ `6daf2f2` (ahead 5 of origin) and `main` @ `e14abb8`. Both are **unchanged**.

## 7. Final Git status

```
## feature/database-setup...origin/feature/database-setup [ahead 5]
?? GIT_WORKTREE_CLEANUP_REPORT.md
?? PHASE_11_17_NEXT_ISSUE_FIX_REPORT.WORKTREE_DRAFT.md
?? PHASE_G06_WORKTREE_CONTENT_REVIEW.md
?? PHASE_G07_ARCHIVE_AND_WORKTREE_REMOVAL_REPORT.md   (this report)
```

- HEAD is `6daf2f2`, as before.
- `git diff HEAD -- Outcome-Based-Education-OBE-system-main` is empty, so **no application source changed**.
- `origin/feature/database-setup` is still at `1f557b5`, so **nothing was pushed**.

## 8. Remaining issues

1. **Four untracked reports** are listed in §7. Commit them if you want them in the repository. They are not committed, because that was not requested.
2. **5 local commits are not pushed.** A normal push needs your approval.
3. **The `Program.cs` comment wording was not adopted, by instruction.** It is kept in the backup patch and in §3 if you ever want it.
4. **The backup folder `C:\Users\User\Backups\OBE-consolidation-20261130-213424\`** now holds 3 files:
   - the 11.22 report copy
   - the 11.17 draft copy
   - the worktree patch

   None of them contains secrets.
5. **Carried over:**
   - the signed-in runtime checks (`RUNTIME_BROWSER_VERIFICATION_REPORT.md` §8)
   - the Phase 11.22 blocked and open items: OBE-03 history rewrite (do it after pushing), OBE-08, OBE-24, U-01 to U-05

Phase G-07 is complete.
