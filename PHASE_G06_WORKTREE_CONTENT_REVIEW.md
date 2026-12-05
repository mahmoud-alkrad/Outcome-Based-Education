# Phase G-06 — Phase 11.17 Worktree Content Review

Date: 2026-11-30 · Mode: **review only.** Nothing was deleted, staged, committed or pushed, and no code was modified.

| | |
|---|---|
| Worktree | `.claude\worktrees\phase-11-17` (detached HEAD `4445f17`, ignored by `.gitignore` since R-01) |
| Compared with | `feature/database-setup` @ `6daf2f2`, the main checkout |

## 1. Content in the worktree

`git status --short --ignored` lists:

| Path | State | Unique? |
|---|---|---|
| `OBE/Controllers/UserController.cs` | Modified | **No** (§2.1) |
| `OBE/Program.cs` | Modified | **Only the 2-line comment** (§2.2) |
| `PHASE_11_17_NEXT_ISSUE_FIX_REPORT.md` | Untracked | **Yes.** This is an alternative text of the committed report, 147 lines against 136 (§2.3) |
| `OBE/obj/` | Ignored | No: NuGet restore and build output only, so it can be regenerated |

There is nothing else. There are no stashes, and the worktree has no branch or commits of its own.

## 2. Differences from what is in the repository

### 2.1 `UserController.cs`: nothing unique

- The worktree copy differs from HEAD only at lines 80, 82 and 83.
- It still has the **broken** `nameof(User.Email/NameAr/NameEn)`, the three CS1061 errors.
- HEAD has the fix from `d2b3aa2`.
- The NEW-13 lines in the worktree (`RegisterRateLimitPolicy` and `[EnableRateLimiting]`) are already in HEAD, byte for byte.
- The worktree copy is an **older and worse** version. Nothing would be lost.

### 2.2 `Program.cs`: one comment variant (lines 114–115)

| | Text |
|---|---|
| **HEAD (committed in `e47d77b`)** | `// Only the Login POST opts in ([EnableRateLimiting] in UserController); no other endpoint is limited.`<br>`// (NEW-13 adds a second policy for the Register POST below.)` |
| **Worktree draft** | `// Only the Login POST and (NEW-13) the Register POST opt in ([EnableRateLimiting] in UserController);`<br>`// no other endpoint is limited.` |

- **This is a comment only.** Everything else in `Program.cs` is identical to HEAD, including:
  - the `register` policy (10 per 10 minutes)
  - the neutral rejection text
- **Behavior is identical.** The difference has no effect at runtime.
- **The draft wording is more accurate.** The committed comment first states that *only* the Login POST is limited and *no other* endpoint is, then corrects itself in a parenthetical. The draft states the true scope in one sentence. The draft report's §5 calls this "the only change this phase made to the draft".

### 2.3 `PHASE_11_17_NEXT_ISSUE_FIX_REPORT.md`: draft compared with the committed report

Both have the same 9 sections, the same issue (NEW-13), the same fix code, and the same limits (10 per 10 minutes). The draft is an earlier, independently written version of the same phase.

**Only in the draft** (would be lost if the worktree were deleted):

| # | Content | Value |
|---|---|---|
| D1 | **Provenance note** (§3, §9):<br>• an uncommitted, unreported draft of NEW-13 was already in the main checkout when Phase 11.17 began<br>• it was reviewed and adopted, not rewritten<br>• the phase ran in this detached worktree because the session harness required it<br>• the main checkout was left holding the draft without the comment fix | **Medium (audit trail).** This is the only record of *why* two versions of Phase 11.17 exist, and of why the committed comment is the uncorrected one |
| D2 | The comment-wording fix (§2.2 above) and the reason for it | Low. The code comment's clarity only |
| D3 | The statement that a rejected Register request never reaches **antiforgery**, the database or the hash, because `UseRateLimiter()` runs before MVC | Low. It matches what was observed at runtime: in `CONSOLIDATION_AND_VERIFICATION_REPORT.md` §2.5 R8, a token-less POST used up a permit |
| D4 | Inspected-file list with line ranges (`Program.cs` lines 112–154; `UserController.cs` lines 1–45) and reference to Phase 11.14 §5–§6 | Low |
| D5 | The note that 10 per 10 minutes also counts *failed validations*, so a classroom on one shared IP may need a higher limit | Low. The committed report gives the same advice in its "campus NAT" bullet |

**Only in the committed report** (the draft lacks these):
- the "Considered and rejected" note: Instructors having CLO create, edit and delete is intentional according to the Phase 1 role matrix
- why antiforgery does not prevent the abuse (the token is public on the GET page)
- the note that the Login 429 wording changed
- per-file line-ending details
- an explicit "Only NEW-13 was addressed"

The committed report is the more complete technical record. The draft adds **provenance (D1)** and **one comment correction (D2)**. Everything else in the draft is redundant.

## 3. Would deleting the worktree lose anything?

**Yes, a small amount:**
1. The **D1 provenance note**, which exists only in the draft report.
2. The **corrected comment wording** (D2), which exists only in the worktree's `Program.cs`.

**Nothing of functional value would be lost:**
- The NEW-13 code is fully committed and pushed (`e47d77b`).
- The worktree's `UserController.cs` is older than HEAD and does not compile.
- `obj/` can be regenerated.

## 4. Recommendation

**Keep the draft as a separate archived report, and optionally adopt the comment wording in its own small commit.**

1. **Archive the draft without editing it.** Copy it to the repository root as `PHASE_11_17_NEXT_ISSUE_FIX_REPORT.WORKTREE_DRAFT.md`, then commit it.
   - This preserves D1 to D5 exactly.
   - It avoids rewriting the committed Phase 11.17 report. Earlier phases' rules forbade modifying existing reports.
   - It keeps both documents' integrity: neither is edited.
   - Merging the content into the existing report was considered and not chosen, because it edits a report that has been committed and pushed.
2. **Optional:** replace the 2-line `Program.cs` comment with the draft's wording, in a separate commit labelled as comment-only.
   - This is a change to application source, even though it is only a comment, so it needs your explicit approval.
   - It has no runtime effect. If declined, the archive in step 1 still records the better wording.
3. **Then remove the worktree.** Run `git worktree remove --force .claude/worktrees/phase-11-17`.
   - `--force` is needed because the worktree is dirty.
   - After step 1, the only things discarded would be the outdated `UserController.cs`, the comment (already captured in step 1, or adopted in step 2), and the `obj/` build output.

Deleting the draft outright is **not** recommended, because it is not fully redundant (D1).

Nothing in this recommendation has been executed.

## 5. State after this review

- **Main checkout:** `feature/database-setup` @ `6daf2f2`, 5 ahead of `origin` (not pushed). The untracked files are `GIT_WORKTREE_CLEANUP_REPORT.md` and this report.
- **Worktree `phase-11-17`:** unchanged (`M UserController.cs`, `M Program.cs`, `?? PHASE_11_17_NEXT_ISSUE_FIX_REPORT.md`, ignored `obj/`).
- **Backups:** `C:\Users\User\Backups\OBE-consolidation-20261130-213424\` is untouched.

Stopped after reporting.
