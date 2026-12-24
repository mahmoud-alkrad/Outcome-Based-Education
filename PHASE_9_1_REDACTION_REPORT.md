# Phase 9.1 — Redaction of Live Credential Exposure

**Date:** 2026-11-29
**Branch / HEAD:** `feature/database-setup` @ `c9b1848` (in sync with `origin/feature/database-setup`)
**Credential status:** The user reports the SQL Server password has been rotated. This was not verified here, and the database was not touched.

> No credential value (old or new) appears in this report or in any command output produced during this phase.

---

## 1. What was done

The two files named in the Phase 9 audit each had one line quoting the old SQL Server password. In each, the value was replaced with `***REDACTED***`.

| File | Line | Before (masked) | After |
|---|---|---|---|
| `PHASE_1_SECURITY_REPORT.md` | 96 | `` `Password=****MASKED****` `` | `` `Password=***REDACTED***` `` |
| `PROJECT_AUDIT.md` | 59 | `` `User Id=sa;Password=****MASKED****` `` | `` `User Id=sa;Password=***REDACTED***` `` |

**Method (safe by construction):**
- The old value was loaded into an environment variable that was never echoed, logged or written to disk.
- The replacement ran **only on the two named files**. It was anchored to the password context (`Password=` / `Pwd=` followed by the exact value, as a whole token) and used literal (`\Q…\E`) matching.
- **No repository-wide or bare-string replacement** was performed. Vendor files (e.g. `jquery-validation/additional-methods*.js`), binaries, source code and configuration were not touched.
- The surrounding text and Markdown formatting are unchanged. Only the value inside each code span changed.

## 2. Verification results

| Check | Result |
|---|---|
| Password-context matches of old value, `PHASE_1_SECURITY_REPORT.md` | before **1** → after **0** ✅ |
| Password-context matches of old value, `PROJECT_AUDIT.md` | before **1** → after **0** ✅ |
| Whole-word occurrences of old value anywhere in either file | **0** in both ✅ |
| `***REDACTED***` markers inserted | 1 per file ✅ |
| `git diff --numstat` | `1 1` per file, two files only ✅ |
| `git diff --numstat --ignore-all-space --ignore-cr-at-eol` | Identical (`1 1` per file), so there are no whitespace or line-ending side effects ✅ |
| Old value in **added** (`+`) diff lines | **0** ✅ |
| Sanitized diff reviewed | Only the two intended lines changed. The removed lines were viewed with the value masked. ✅ |
| Staged changes | None (nothing staged) ✅ |
| Files encoding | Still UTF-8 text ✅ |

**`git status --short` after redaction:**
```
 M PHASE_1_SECURITY_REPORT.md
 M PROJECT_AUDIT.md
?? PHASE_9_GIT_HISTORY_REMEDIATION_AUDIT.md   (Phase 9 report, created earlier)
?? PHASE_9_1_REDACTION_REPORT.md              (this report)
```
Only the two intended tracked files were modified. The two untracked files are the Phase 9 and Phase 9.1 reports.

> Note: Git prints `LF will be replaced by CRLF` warnings for both files. This is the existing `core.autocrlf` behavior for LF files. It is not a content change, as the whitespace-insensitive numstat shows.

> Note: the raw `git diff` still shows the old value on its **removed** (`-`) lines, because that is what was in HEAD. Review it only through a masked view, or do not paste it anywhere.

## 3. Phase 8 cleanup state

| Check | Result |
|---|---|
| Tracked files under `OBE/bin/` or `OBE/obj/` | **0** ✅ |
| `OBE/bin/` and `OBE/obj/` ignored by `.gitignore` | Yes ✅ |
| Tracked files under `.vs/` | **0** ✅ |
| HEAD unchanged | `c9b1848` ✅ |

## 4. What this does and does not fix

- ✅ Once committed and pushed, the old value is no longer visible at **GitHub HEAD**.
- ❌ The value is **still in Git history**: `e14abb8` (original config/source files), and `428e88b` through `c9b1848` (these two reports). Removing it from history requires the Phase 9 Step B rewrite, which is not done here.

## 5. Recommended next steps

1. Review the masked diff, then commit these two files plus the reports yourself, e.g.:
   `git add PHASE_1_SECURITY_REPORT.md PROJECT_AUDIT.md PHASE_9_GIT_HISTORY_REMEDIATION_AUDIT.md PHASE_9_1_REDACTION_REPORT.md`
   `git commit -m "docs: redact rotated SQL credential from reports"`
2. Push normally (no force): `git push origin feature/database-setup`.
3. Then decide on the Phase 9 history rewrite plan.

---

Files changed in this phase: `PHASE_1_SECURITY_REPORT.md`, `PROJECT_AUDIT.md` (modified); `PHASE_9_1_REDACTION_REPORT.md` (created).

**REDACTION COMPLETE — NO COMMIT OR PUSH PERFORMED.**
