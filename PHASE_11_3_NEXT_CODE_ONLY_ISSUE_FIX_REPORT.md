# PHASE 11.3 — Next Code-Only Audit Issue

Date: 2026-11-29 · Branch: `feature/database-setup` (HEAD `3a45ba4`, working tree clean before this phase)
Paths are relative to `Outcome-Based-Education-OBE-system-main/OBE/` unless they start at the repo root.

## 1. Result

**No audit issue was selected.** None of the 27 issues in `PROJECT_AUDIT.md` is both unresolved and fixable through code changes alone. Following Selection Rule 6, this phase did not invent a fix.

**Addendum: user-approved cleanup.** After the first version of this report, the user explicitly approved one narrow OBE-23 residual cleanup: removing the unused `AddHttpContextAccessor()` registration from `Program.cs`. See §5a. That one line is the only source change in this phase.

## 2. How the selection was made

Each issue was checked against the phase reports and the **current** source code, in the order Critical → High → Medium → Low. The source checks used read-only file reads and grep. The `bin/`, `obj/` and `Migrations/` folders were excluded from grep.

| ID | Sev. | Current status | Evidence in the current source |
|---|---|---|---|
| OBE-01 | Critical | Fixed (Phase 1) | `Program.cs`: global `AuthorizeFilter(RequireAuthenticatedUser)`, cookie auth, `UseAuthentication()`; `[Authorize(Policy=…)]` on the controllers |
| OBE-02 | Critical | Fixed (Phase 1) | `IPasswordHasher<User>` / `UserPasswordService`; `UserController.Login` looks the user up by email, then calls `Verify` |
| OBE-03 | Critical | **Code fixed; the remainder is blocked** | No `#warning` and no `OnConfiguring` in `*.cs`. The connection string comes only from configuration (`Program.cs`). The old credential is still in Git history, and removing it needs a history rewrite and force-push (Phases 9–9.3), which are **excluded** |
| OBE-04 | High | Fixed | `Login`: null and `IsActive` check before any use of `user` |
| OBE-05 | High | Fixed | `Register`: `Role = AppRoles.Instructor`; `SetRole` is AdminOnly |
| OBE-06 | High | Fixed | All four list views build rows with DOM/`textContent` (`// OBE-06` comments). `innerHTML` is used only to clear the table or to show a static "No … Found" row |
| OBE-07 | High | Fixed | `EditProgramGoal(..., DescriptionAr, DescriptionEn, ...)` names match the form |
| OBE-08 | High | **Code fixed; the remainder is blocked** | The view posts `programGoalId`, and the controller validates it against `ProgramGoals`. Phase 10.7: legacy rows still need a **database inspection**, which is excluded |
| OBE-09 | High | Fixed | No `OnConfiguring` override remains |
| OBE-10 | High | Fixed (Phase 11.1) | `Register` checks null and whitespace before reading `password.Length` |
| OBE-11 | Medium | Fixed | `AutoValidateAntiforgeryTokenAttribute` is global; the header is `RequestVerificationToken` |
| OBE-12 | Medium | Fixed | `CourseGoalInput` and `CollegeGoalInput` DTOs |
| OBE-13 | Medium | Fixed | `InputValidation.TrySaveChanges`, plus existence and uniqueness checks |
| OBE-14 | Medium | Fixed | No `InnerException` or `ex.Message` is returned in `Controllers/` |
| OBE-15 | Medium | Fixed | Shared create/edit validators; unknown IDs return 404 |
| OBE-16 | Medium | Fixed (Phase 10.6) | `EditProgramGoal(..., int? programId)` refuses a program change. `UpdateCollage(..., int? programGoalId)` stores the new link |
| OBE-17 | Medium | Fixed (Phases 5 / 10.2) | Delete guards plus `DeleteFailedMessage` |
| OBE-18 | Medium | Fixed (Phase 1.1) | POST `Logout` with `SignOutAsync` and `Session.Clear()` |
| OBE-19 | Medium | Fixed (Phase 10.4) | `decimal? Mark` plus `IsValidMark`; migration `20261129194000_Obe19MarkPrecision` already exists |
| OBE-20 | Low | Fixed (Phase 7) | `Models/ObeContext.cs` no longer exists |
| OBE-21 / 22 | Low | Fixed (Phase 3) | Fixed in the layout and view markup |
| OBE-23 | Low | Fixed (Phases 7 / 11.2) | No `HttpContextAccessor` use in any view. The CS8602 sites were rewritten |
| OBE-24 | Low | **Code fixed; the remainder is blocked** | No `DateTime.Now` in the code (only in comments); all writes go through `EntityTimestamps.Now()` (UTC). `Models/AppDbContext.cs` still has 15 `getdate()` defaults. Changing them needs a **migration**, which is excluded |
| OBE-25 | Low | Fixed | Only explanatory comments mention `ModelState.IsValid` |
| OBE-26 | Low | Fixed (Phase 7) | No `Microsoft.Identity.Client` or `IdentityModel` imports; `ViewBag.CollegeGoals` was removed |
| OBE-27 | Low | Fixed (Phases 7 / 8) | `git ls-files` lists no `.vs/`, `bin/`, `obj/` or `*.csproj.user` |

### Leftover considered and rejected

`builder.Services.AddHttpContextAccessor();` (`Program.cs:87`) has no consumer left; a repo-wide grep finds no `IHttpContextAccessor`. It is **not** an audit finding: neither OBE-23 nor OBE-26 lists `Program.cs` as a location. Phase 11.2 §7 already judged it harmless and outside any issue's scope. Removing it would be an unlisted cleanup, not a fix for an audit issue, so selecting it would break Rule 6 ("do not invent work"). It was therefore not selected on its own. The user later approved it explicitly as an OBE-23 residual cleanup (§5a).

## 3. Required fields for a selected issue

These fields do not apply, because no issue was selected:

| Field | Value |
|---|---|
| Issue ID / title / severity | — (none eligible) |
| Evidence that it was unresolved | — |
| Root cause | — |
| Files changed (source) | None for audit-issue selection. One user-approved cleanup in `Program.cs` (§5a) |
| Implementation / before-after behavior | See §5a. No change in application behavior is expected |

## 4. Files inspected

- **Repo root:** `PROJECT_AUDIT.md`, `PHASE_11_2_NEXT_ISSUE_FIX_REPORT.md`, which holds the per-issue status table for Phases 1–11.1. The other `PHASE_*` reports are known through that table.
- **Read in full:** `Program.cs`, `Controllers/UserController.cs`, `Controllers/CollegeGoalController.cs`, `Controllers/ProgramGoalController.cs`, `Models/Inputs/CollegeGoalInput.cs`, `Models/Inputs/CourseGoalInput.cs`.
- **Grep only:**
  - `Controllers/CourseController.cs`, `CourseGoalController.cs`, `ProgramController.cs`.
  - `Views/**/*.cshtml`, searched for `innerHTML`, `Html.Raw`, inline `onclick`, `programGoalId` and the description fields.
  - `Models/AppDbContext.cs`: only the number of `getdate()` occurrences.
  - `Security/`, `Validation/`.
- **Git, read-only:** `git status`, `git log --stat`, `git ls-files`.
- **Not inspected (prohibited):** `appsettings*.json` contents, connection strings, User Secrets, environment variables.

## 5. Files changed

| File | Change |
|---|---|
| `Outcome-Based-Education-OBE-system-main/OBE/Program.cs` | Removed 1 line: the unused `AddHttpContextAccessor()` registration (§5a) |
| `PHASE_11_3_NEXT_CODE_ONLY_ISSUE_FIX_REPORT.md` (new, repo root) | This report |

No other source, view, configuration or migration file was modified.

## 5a. Approved cleanup: unused `IHttpContextAccessor` registration (OBE-23 residual)

**Exact change** in `Program.cs`, near former line 87:

```diff
@@ -84,7 +84,6 @@ builder.Services.AddSession(options =>
     options.Cookie.HttpOnly = true;
     options.Cookie.IsEssential = true;
 });
-builder.Services.AddHttpContextAccessor();
 var app = builder.Build();
```

The file's UTF-8 BOM and LF line endings were kept. No other line changed.

**Why it was unused:**
- Before the edit, a repo-wide grep for `IHttpContextAccessor`, `HttpContextAccessor` and `AddHttpContextAccessor` in `*.cs`, `*.cshtml` and `*.razor` (excluding `bin/` and `obj/`) found only this registration.
- Its last consumer was the `@inject IHttpContextAccessor` in `Views/Shared/_Layout.cshtml`, which Phase 11.2 removed. The layout reads `User` claims instead (OBE-01).
- The project references only EF Core packages (`OBE.csproj`). None of them resolves `IHttpContextAccessor` from DI.
- The framework services this app uses do not need the registration: MVC, Razor `Context`, cookie authentication, authorization, antiforgery and Session.

**Before / after:**

| | Before | After |
|---|---|---|
| DI container | `IHttpContextAccessor` registered as a singleton but never resolved | Not registered |
| Requests, authentication, session, views | — | Unchanged. No code path resolved the service |

**Behavior and limits:**
- This is a code-only change, with no database, configuration or migration impact. No change in application behavior is expected.
- The change was **not compiled or run**, because build and run are prohibited. It was verified by grep and by reviewing the diff.
- **Risk:** if a future change injects `IHttpContextAccessor`, startup or activation would fail with a DI error until the registration is restored.

## 6. Remaining open items (all outside code-only scope)

- **OBE-03:** purge the old credential from Git history. This needs a history rewrite and a coordinated force-push, then credential rotation.
- **OBE-08:** review the legacy `college_goal_program_goal` rows (Phase 10.7). This needs database inspection.
- **OBE-24:** change the `getdate()` defaults to `getutcdate()`. This needs a migration and the UTC display decision (Phase 7 §5).

## 7. Prohibited operations: confirmation

In this phase **none** of the following were done:

- no database connection
- no SQL executed
- no migrations created or applied
- no tests run
- no `dotnet build`
- no application run or launch
- no connection strings, credentials, secrets, User Secrets or credential-related environment variables inspected
- nothing staged, committed or pushed
- no history rewrite or force-push

Only read-only Git commands were used.

## 8. Final review

- `git diff`: one hunk in `Outcome-Based-Education-OBE-system-main/OBE/Program.cs` (−1 line), exactly as shown in §5a. There are no other changes to tracked files.
- `git status`:
  - `M Outcome-Based-Education-OBE-system-main/OBE/Program.cs`
  - `?? PHASE_11_3_NEXT_CODE_ONLY_ISSUE_FIX_REPORT.md`
- No audit issue was selected. The only code change is the user-approved OBE-23 residual cleanup.
