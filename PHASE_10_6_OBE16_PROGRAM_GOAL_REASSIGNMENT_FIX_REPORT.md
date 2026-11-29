# Phase 10.6 — OBE-16: Program Goal Reassignment Fix

**Project:** OBE (ASP.NET Core MVC, .NET 8, EF Core 8.0.22, SQL Server)
**Branch:** `feature/database-setup` (based on HEAD `0dc7052`; the working tree also holds the uncommitted Phase 10.4 changes, which are unrelated)
**Date:** 2026-11-29
**Scope:** OBE-16, the Program Goal (PLO) → Program relationship on edit, only

Paths are relative to `Outcome-Based-Education-OBE-system-main/OBE/`.

---

## 1. Original Problem

`PROJECT_AUDIT.md` (OBE-16) and `PHASE_10_0_DATA_INTEGRITY_AUDIT_REPORT.md` §3.3 found that editing a PLO cannot change its program:
- The edit form sent `ProgramId`, but `EditProgramGoal` had **no parameter** for it.
- A program sent by the client, including a crafted or different one, was **silently ignored**, and the request still returned **200 OK**.

Phase 3 had already disabled the program dropdown in the edit modal and added a bilingual note. That fixed the UI, but the server contract stayed "accept and ignore".

## 2. Existing Behavior (before this phase)

| Layer | Behavior | Reference (before) |
|---|---|---|
| Create | `CreateProgramGoal(..., int programId)` validates that the program exists (400 otherwise) and stores it | `Controllers/ProgramGoalController.cs:37-74` |
| Edit, server | `EditProgramGoal(int id, code, TitleEn, TitleAr, DescriptionAr, DescriptionEn)` has no `programId`, so `ProgramId` is never read or changed | `Controllers/ProgramGoalController.cs:77-117` |
| Edit, UI | Dropdown `disabled` in edit mode; note "The program cannot be changed when editing a PLO." | `Views/ProgramGoal/GetProgramGoals.cshtml:518-519, 579-580` |
| Edit, request | `savePLO()` still appended `ProgramId` in **both** modes. On edit this was the current program read from the disabled dropdown | `GetProgramGoals.cshtml:636` |
| Crafted request with a different `ProgramId` | **200 OK**, program unchanged, no indication that the value was dropped | — |

**Classification:** reassignment was **ignored**, not blocked and not partially implemented. The UI and the server were consistent in effect (the program never changed) but not in contract (no error).

## 3. Relationship Impact Analysis

What a PLO's `program_id` affects (from `Models/AppDbContext.cs` and the Phase 10.2 foreign-key analysis):

| Relationship | FK and delete rule | Effect of moving PLO X from program P1 to P2 |
|---|---|---|
| `program_goals.program_id` → `programs` | CASCADE | X is no longer deleted with P1, and is deleted with P2 instead |
| `program_goal_course_goal.program_goal_id` → `program_goals` (PLO↔CLO mappings) | **NO ACTION** | Each mapping X↔CLO, where the CLO belongs to a course of P1, becomes a **cross-program mapping**: a P2 PLO assessed by P1 course outcomes. That is invalid in the OBE model, because a CLO contributes to its own program's PLOs. Also, **`DeleteProgram(P2)` would then be blocked** by the Phase 10.2 cross-program check, and the user has no in-app way to remove those mappings |
| `program_goal_course_goal.course_goal_id` → `course_goals` | CASCADE | Deleting P1 (→ courses → CLOs) removes the mappings, so they don't stay dangling; but until then they are cross-program |
| `college_goal_program_goal.program_goal_id` → `program_goals` | CASCADE | College Goals linked to X would show under P2 in the College Goal list and filter (`Views/CollegeGoal/GetAllCollage.cshtml:177-191`). Not invalid, because College Goals are college-wide, but it changes reports |
| OBE-08 legacy review (Phase 10.5) | — | The A1/A2/A3 classification compares each PLO's **current** `program_id` with the stored link value. Moving PLOs before that review is closed would change its evidence |

**Who writes PLO↔CLO mappings:** **no code in the application.** A search found no `ProgramGoalCourseGoals.Add/Remove` and no `new ProgramGoalCourseGoal` anywhere. Mappings can therefore only come from outside the application, and the application can neither create nor repair them.

## 4. Decision and Reasoning

**Decision: keep the restriction, and make it explicit and consistent.** A PLO's program is fixed after creation. An edit that asks for a different program is **refused with 400 and a clear bilingual message**, instead of being silently ignored. The UI no longer sends the program on edit.

| Option | Outcome | Why chosen / not chosen |
|---|---|---|
| **A. Explicit restriction** (chosen) | Consistent contract; no data change possible | Safest. Matches the existing domain model (a PLO belongs to one program) and the existing UI decision. Recommended as "Option A (smallest, recommended)" in Phase 10.0 §3.3 |
| B. Allow reassignment only when the PLO has no CLO mappings | Reassignment possible for unmapped PLOs | Could be made safe with respect to mappings (an `Any(m => m.ProgramGoalId == id)` guard → 409). But it is a **new business capability** that Phase 10.0 said needs a product-owner decision. It also moves linked College Goals to another program in the UI, and changes the evidence the OBE-08 legacy review relies on. Deferred; see §6 |
| C. Allow reassignment unconditionally | — | **Rejected:** creates cross-program CLO mappings that the application cannot repair, and that block `DeleteProgram` |

**Resulting contract for `POST /ProgramGoal/EditProgramGoal`:**

| `programId` in request | Result |
|---|---|
| Omitted (the normal UI from now on) | Program unchanged; other fields updated (as before) |
| Same as the stored program | Program unchanged; other fields updated (as before) |
| **Different** from the stored program (including a value when the stored one is NULL) | **400** with `ProgramChangeNotAllowedMessage`; **nothing saved** |
| Non-numeric | Binds to `null`, so it is treated as omitted (unchanged; same as before) |

The check runs **after** the 404 lookup, so an unknown `id` still returns 404 first. Validation order otherwise unchanged:
- 400 for an invalid id;
- 400 for blank fields;
- 400 for values that are too long;
- 404 when the PLO doesn't exist;
- then the program check;
- then the save.

## 5. Exact Code Changes

### 5.1 `Controllers/ProgramGoalController.cs` (+14 / −1)

```diff
+        // OBE-16: returned when an edit asks to move a PLO to another program.
+        private const string ProgramChangeNotAllowedMessage =
+            "The program of a program goal (PLO) cannot be changed. Create the PLO in the other program instead. / " +
+            "لا يمكن تغيير برنامج هدف البرنامج (PLO). أنشئ هدف البرنامج في البرنامج الآخر بدلاً من ذلك.";
+
         [HttpPost]
         [Authorize(Policy = AppPolicies.AdminOnly)]
-        public IActionResult EditProgramGoal(int id, string code,string TitleEn,string TitleAr, string DescriptionAr, string DescriptionEn)
+        public IActionResult EditProgramGoal(int id, string code,string TitleEn,string TitleAr, string DescriptionAr, string DescriptionEn, int? programId)
 ...
                 return NotFound("Program Goal not found");
             }
+            // OBE-16: a PLO's program is fixed after creation. Moving it would turn its CLO mappings
+            // (program_goal_course_goal) into cross-program mappings that the application cannot create or repair.
+            // A program id that differs from the stored one used to be ignored silently (200 OK); it is now refused.
+            // Omitted (or the same program) = unchanged, as before.
+            if (programId.HasValue && programId.Value != existingProgramGoal.ProgramId)
+            {
+                return BadRequest(ProgramChangeNotAllowedMessage);
+            }
```

Current lines:
- message constant: 75-78;
- signature: 82;
- check: 106-113.

The message is a `private const` in this controller and not in `Validation/InputValidation.cs`. That file already has uncommitted Phase 10.4 (OBE-19) changes, and keeping the phases in separate files lets each be committed separately. `[Authorize(AdminOnly)]` is unchanged.

### 5.2 `Views/ProgramGoal/GetProgramGoals.cshtml` (+7 / −3)

```diff
-                        @* OBE-16 (UI): EditProgramGoal does not change the program, so the dropdown is read-only when editing. *@
+                        @* OBE-16: a PLO's program cannot be changed (EditProgramGoal refuses a different program), so the dropdown is read-only when editing. *@
 ...
-            // OBE-16 (UI): the program can be chosen on create only; the server ignores it on edit.
+            // OBE-16 (UI): the program can be chosen on create only; on edit the server refuses a different program.
 ...
-            formData.append('ProgramId', programId); // إرسال رقم البرنامج
+            // OBE-16: the program is sent only when creating. On edit it is fixed (dropdown disabled), and the
+            // server refuses a different program instead of ignoring it.
+            if (modalMode === 'add') {
+                formData.append('ProgramId', programId); // إرسال رقم البرنامج
+            }
```

Current lines: 518, 578, 636-640.
- The disabled dropdown and the visible note (lines 519, 579-580) are unchanged.
- Create still sends `ProgramId`, and its client check (`modalMode === 'add' && !programId`) is unchanged.
- **Why the edit request no longer sends `ProgramId`:** the UI never needs the server to check it. Sending the disabled dropdown's value could also cause a false 400 if the dropdown cannot show the stored program, for example a PLO whose program is NULL, where the modal sets `''`.
- A 400 from the server is shown to the user by the existing `showRequestError` (`Views/Shared/_Layout.cshtml`), which displays plain-text bodies.

### 5.3 Files

| File | Change |
|---|---|
| `Controllers/ProgramGoalController.cs` | Modified (+14 / −1) |
| `Views/ProgramGoal/GetProgramGoals.cshtml` | Modified (+7 / −3) |
| `PHASE_10_6_OBE16_PROGRAM_GOAL_REASSIGNMENT_FIX_REPORT.md` (repo root) | **New** (this report) |

Not changed:
- models, `AppDbContext`, migrations and snapshot (**no migration needed**: no schema change);
- `CreateProgramGoal`;
- every other controller and view;
- `Validation/InputValidation.cs`.

## 6. Remaining Risks and Limitations

1. **Reassignment is still not possible.** To move a PLO, users must create it in the other program and delete the old one. Deleting is blocked while the PLO has CLO mappings (Phase 10.2), and the old PLO's College Goal links are lost with it. That is the existing behavior, now stated explicitly.
2. **If the business needs reassignment (option B), the safeguards would be:**
   - validate the target program (as `CreateProgramGoal` does);
   - refuse with 409 while `_db.ProgramGoalCourseGoals.Any(m => m.ProgramGoalId == id)`;
   - decide how linked College Goals should behave;
   - enable the dropdown on edit;
   - do it only after OBE-08 legacy review is closed (Phase 10.5).

   This needs a product decision.
3. **The behavior change is visible only to non-UI clients.** A script or integration that posts a different `ProgramId` to `EditProgramGoal` used to get 200 with the program unchanged. It now gets 400 and **no fields are saved**, including titles and descriptions. No such client exists in the repository.
4. **A non-numeric `programId` is treated as omitted**, the same as before. Rejecting it would require checking `ModelState`; that is left out to keep the change minimal.
5. **A PLO with a NULL program** (possible in the schema, not created by the current UI) cannot be given a program by editing: any value is refused. This is consistent with the restriction. Fixing such rows is a data task.
6. **Not verified at runtime** (§7). Scenarios for the final verification phase:
   - T16-6: a crafted POST with a different `ProgramId` returns 400 and the PLO is unchanged, all fields included.
   - T16-6b: the same `ProgramId`, or none, returns 200 and the other fields update.
   - T16-7: the edit modal shows the PLO's program, disabled.
   - Normal UI edit: the request carries no `ProgramId`, returns 200 and the fields update.
   - Create still requires and stores the program.
   - Unknown `id` with a different `ProgramId` returns 404, not 400.
   - The 400 message appears in the browser alert in English and Arabic.

## 7. Safety Confirmation

- **No database connection** was made, and **no SQL** was executed.
- **No tests, runtime scenarios or build** were run.
- **No migrations** were created or applied (none needed).
- No credentials or connection strings were read or shown.
- Nothing was staged, committed or pushed. No other issue was changed.

## 8. Git

- **Phase 10.6 changes:**
  - `M Outcome-Based-Education-OBE-system-main/OBE/Controllers/ProgramGoalController.cs`
  - `M Outcome-Based-Education-OBE-system-main/OBE/Views/ProgramGoal/GetProgramGoals.cshtml`
  - `?? PHASE_10_6_OBE16_PROGRAM_GOAL_REASSIGNMENT_FIX_REPORT.md`
- **Already present from earlier phases (untouched in 10.6):**
  - the Phase 10.4 changes (4 modified files, 2 new migration files);
  - the untracked reports for Phases 10.3, 10.4 and 10.5.
