# PHASE 2 — Business Logic & Data Integrity Report

Date: 2026-11-28 · Scope: **OBE-07** and **OBE-08** only. This report does not modify `PROJECT_AUDIT.md` or the Phase 1/1.1 reports.
Paths are relative to `Outcome-Based-Education-OBE-system-main/OBE/`.

## 1. Issues fixed and root causes

### OBE-07 — Editing a Program Goal wiped both descriptions
- **Root cause (confirmed):** `ProgramGoalController.EditProgramGoal` declared its parameters as `DescrptionAr` / `DescrptionEn`, missing the "i". The view's `savePLO()` posts `DescriptionAr` / `DescriptionEn`. MVC binds by name, so both parameters were always `null`, and the action assigned `null` to `DescriptionAr`/`DescriptionEn` on every edit.
  The test harness reproduced this on the original code: after an edit, both descriptions read back as `<null>`.
- Also, the edit action had no input validation (create has some). Any missing field, such as a code or title, was written to the row as `null`.
- **Fix:**
  - The parameters are renamed to `DescriptionAr` / `DescriptionEn`.
  - Edit now uses the same required-field rule as `CreateProgramGoal` (code, both titles, both descriptions; whitespace-only also counts as missing). It returns the same `400 "Invalid input"`, so an incomplete request cannot clear stored data.
  - `ProgramId`, `CreatedAt` and the links are not touched by edit, as before.
- **Small related view fix:** the Edit modal never preselected the goal's program, but `savePLO()` requires one, so the user had to pick a program again on every edit. The program edit sends is ignored by the server (unchanged behaviour, see §6). The modal now preselects the goal's current program.

### OBE-08 — College Goal stored a Program ID in the ProgramGoal foreign key
- **Relationship (confirmed in `Models/AppDbContext.cs` and `Migrations/20261121224914_InitialCreate.cs`):**
  - `college_goals` ↔ `program_goals` is many-to-many through the join table `college_goal_program_goal` (`CollegeGoalProgramGoal`).
  - Its columns are `college_goal_id` → `college_goals.id` (FK `FK__college_g__colle__5812160E`, cascade) and `program_goal_id` → `program_goals.id` (FK `FK__college_g__progr__59063A47`, cascade).
  - There is **no** column that links a College Goal to a Program.
- **Root cause (confirmed):**
  - The modal's `<select id="programId">` was filled from `ViewBag.Programs`, so its values were `Program.Id`.
  - `saveGoal()` posted that value as `programId`.
  - `CreateCollage(CollegeGoal college, int programId)` wrote it to `CollegeGoalProgramGoal.ProgramGoalId`.
  - The result: on SQL Server the goal was linked to whichever Program Goal happened to have that number, or the insert failed with an FK error.
  - `UpdateCollage` ignored the dropdown completely, so a wrong link could never be corrected.
  - The edit preselect (`currentProgramId`) used the Program id, which matched the Program-based dropdown, so the mismatch was consistent end to end.
- **Fix (no schema change):** the modal now selects a **Program Goal** and posts `programGoalId`. The server validates it against `program_goals`:
  - **Create:** `programGoalId` is required. It must be > 0 and must exist in `ProgramGoals`, otherwise the response is `400 "Invalid Program Goal ID."` and nothing is saved.
  - **Update:** `programGoalId` is optional.
    - If it is omitted, the links are unchanged. This is the old behaviour for any other caller.
    - If it is sent, it must be a valid ProgramGoal id, or the response is 400 and nothing is saved (not even the text fields).
    - If the goal already links to it, the link row is left as is.
    - Otherwise, the goal's single existing link is replaced. A goal with no link gets one.
    - If the goal has **more than one** link (the UI cannot create this, but it can exist in the DB), changing the link is refused with 400, so links the single-select form cannot show are never silently deleted.
  - **Page:**
    - The table's Program column and the "Select Department" filter still work by Program. They read it through `ProgramGoal.Program`, which is now correct.
    - The edit preselect now uses the linked ProgramGoal id (`currentProgramGoalId`).

## 2. Files changed

| File | Change |
|---|---|
| `Controllers/ProgramGoalController.cs` | `EditProgramGoal`: the parameters are renamed `DescrptionAr/En` → `DescriptionAr/En`. A required-field check (`IsNullOrWhiteSpace` on code, TitleEn, TitleAr, DescriptionEn, DescriptionAr → `400 "Invalid input"`) runs before the lookup. The assignments use the corrected names. Nothing else changed (authorization, `NotFound`, `UpdatedAt`, the response) |
| `Views/ProgramGoal/GetProgramGoals.cshtml` | `openModal('edit')` sets `selectProgramId` to the goal's `programId` (1 line + comment) |
| `Controllers/CollegeGoalController.cs` | `GetAllCollage`: adds `ViewBag.ProgramGoals` (ProgramGoals including Program, ordered by program and code). `ViewBag.Programs` is kept for the filter. `CreateCollage`: parameter `programId` → `programGoalId`, with an existence check against `ProgramGoals`, and the link uses `programGoalId`. `UpdateCollage`: new optional `int? programGoalId`, validated, with the single-link replace logic above. It loads the goal with `Include(CollegeGoalProgramGoals)` instead of `Find`. The text-field update and the response are unchanged |
| `Views/CollegeGoal/GetAllCollage.cshtml` | Modal dropdown: `id="programId"` → `id="programGoalId"`, filled from `ViewBag.ProgramGoals`. Options are labelled "Program — PLO code: title" (Razor-encoded) and the label is now "Program Goal (PLO)". The JS data field `currentProgramId` (Program id) → `currentProgramGoalId` (ProgramGoal id). `openModal`/`saveGoal` use the new id and post `programGoalId`. Layout and styles are unchanged |

The Edit tool also removed trailing spaces on a few blank lines in `CollegeGoalController.cs` and `ProgramGoalController.cs` (whitespace only). Line endings are unchanged (LF before and after). No packages, migrations, models or `AppDbContext` changes. Auth/roles are untouched. The `[Authorize]` policies on all touched actions are as before.

Two tracked build outputs (`obj/Debug/net8.0/OBE.AssemblyInfo.cs`, `OBE.AssemblyInfoInputs.cache`) were rewritten during the session by a build inside the repo folder. This was not one of my builds; most likely it was the IDE's design-time build. The only change was the commit-hash stamp, and both files were restored with `git checkout`.

## 3. Build
`dotnet build` (SDK 8.0.403) on a scratch copy of the project, so the tracked `bin/obj` are not touched: **succeeded, 0 errors.**
The warnings are the same **8 distinct CS8602 locations** as an untouched build of `HEAD`, which I built for comparison. The total count reported by MSBuild varies between runs (10–11) because Razor warnings are counted more than once. No new warnings.

## 4. Tests executed — **50/50 passed**
**Environment: EF Core InMemory, not SQL Server.** This is a throwaway `WebApplicationFactory` harness running the real middleware pipeline (cookie auth, policies, antiforgery), the controllers and the Razor views. Requests are sent the way the views' `fetch()` sends them: a form body plus the `RequestVerificationToken` header taken from the rendered page. The harness is not added to the repo. It is at `C:\Users\User\AppData\Local\Temp\claude\230128e7e2293ec3\6d7ae3bc-3813-4652-b95f-b45179cfe2ca\scratchpad\ObeTests\Tests.cs`.
In the seed data, Program ids (1, 2) and ProgramGoal ids (10, 11, 12) are deliberately different, so a Program id cannot pass as a ProgramGoal id by accident.

**Baseline check:** the same harness run against the original `HEAD` controllers and views failed 19 checks before stopping: the descriptions came back null, invalid edits returned 200, a valid `programGoalId` was rejected, and `programId=10` created a goal. So these tests do detect both bugs.

**OBE-07 (17 checks):**
- An edit with the view's exact field names → 200. DescriptionEn, DescriptionAr, Code, TitleEn and TitleAr are all persisted. `ProgramId` and `CreatedAt` are unchanged and `UpdatedAt` is bumped. Other Program Goals are untouched. A second edit also persists.
- These are rejected with **400 and the row is byte-for-byte unchanged**: missing descriptions, the old misspelled names `DescrptionEn/Ar`, a whitespace-only title, an empty code.
- An unknown id → 404. An Instructor → 403 and the row is unchanged.
- The rendered view preselects the program and still posts `DescriptionEn/Ar`.

**OBE-08 (33 checks):**
- **View:** the modal select lists exactly the ProgramGoal ids 10/11/12, with labels like "Mathematics — PLO1: Math one". The filter still lists Programs. The save posts `programGoalId`, and `programId` is no longer posted.
- **Create, valid** (`programGoalId=12`) → 200. Exactly one link row is stored, with `ProgramGoalId=12` (not Program id 2) and `CollegeGoalId` = the new goal's id. The link resolves to the program "Mathematics".
- **Create, invalid → 400**, and no College Goal or link rows are added, for:
  - a Program id (2) sent as `programGoalId`
  - 9999
  - 0
  - −5
  - `abc`
  - a missing `programGoalId`
  - the old field `programId=10` only
- An Instructor create → 403.
- **Page data:** the edit preselect is `currentProgramGoalId = 12`, the program column is "Mathematics" and the filter id is 2.
- **Update, link changes:** the same `programGoalId` keeps the same link row. Changing it to 11 leaves exactly one link (to 11), saves the text fields and leaves no stale link to 12. An update without `programGoalId` saves the text and leaves the link unchanged.
- **Update, invalid → 400, with the goal's text and link unchanged**, for:
  - a Program id (2) sent as `programGoalId`
  - 9999
  - 0
  - −1
- **Multi-link goal:** a new id → 400 and both links and fields are kept. An already-linked id → 200 and both links are kept.
- An Instructor update → 403 and the link is unchanged.

## 5. Remaining issues
- **Existing bad data is not repaired.** Rows created before this fix may have `program_goal_id` set to a Program id, so they point to an unrelated PLO. The code cannot tell these apart from correct rows. An admin needs to review them (see §7, step 3) and can fix each one by editing it in the UI and choosing the right Program Goal.
- `EditProgramGoal` still ignores the program sent from the modal: changing a Program Goal's program is not supported. This is unchanged behaviour and out of scope. The modal now at least shows the current program.
- `UpdateCollage` still returns 200 when the College Goal id does not exist. This is pre-existing and out of scope.
- `CreateCollage` and `UpdateCollage` still do not validate the text fields on the server (only the client checks code and titles), and `CreateCollage` still returns exception text on save errors. Both are pre-existing and belong to other audit items.
- A College Goal can only be linked to one Program Goal from the UI. The schema allows several; the form keeps the single-select design (no redesign).

## 6. Not tested
- **Real SQL Server:** none is available on this machine. In particular:
  - FK enforcement by `FK__college_g__progr__59063A47`. InMemory does not enforce FKs, so the "invalid id rejected" results come from the new controller check, not from the database.
  - The behaviour of the remove-and-insert link replace inside one `SaveChanges` on SQL Server.
- A real browser: clicking through the modals, how the long PLO labels look in the dropdown, and the `alert()` messages.
- Other pages that read College Goal ↔ Program Goal data (none were found by searching `CollegeGoalProgramGoal` in controllers and views).

## 7. Manual verification steps
1. **Program Goal edit:** as Admin, open *Program Goals* and click ✏️ on a goal. The program dropdown should already be selected. Change only a title and save. Then run:
   ```sql
   SELECT id, code, title_en, title_ar, description_en, description_ar, program_id, updated_at
   FROM program_goals WHERE id = <id>;
   ```
   The descriptions must still be filled. Edit again and change both descriptions; both must update.
2. **College Goal create/edit:** open *College Goals* → *Add*. The dropdown should list "Program — PLO code: title". Pick a PLO and save. Then run:
   ```sql
   SELECT l.id, l.college_goal_id, l.program_goal_id, pg.code, pg.title_en, p.name_en
   FROM college_goal_program_goal l
   JOIN program_goals pg ON pg.id = l.program_goal_id
   JOIN programs p ON p.id = pg.program_id
   WHERE l.college_goal_id = <new id>;
   ```
   The `program_goal_id` must be the PLO you picked. Edit the goal, choose a different PLO and check that there is still exactly one row, now pointing to the new PLO.
3. **Review links made before the fix:** run the query from step 2 without the `WHERE` and check that each College Goal's linked PLO and program make sense. Fix any wrong ones through the edit modal.
4. **Optional negative check** (browser dev tools, while logged in as Admin): POST to `/CollegeGoal/CreateCollage` with `programGoalId` set to a non-existent id. Expect 400 "Invalid Program Goal ID." and no new row.
