# Phase 16.7 — IP16-D5 Delete Restriction Migration Preparation Report

Date: 2026-12-10 · Branch `feature/openai-chat-integration` · HEAD `cd1f119`

**Result:** one migration, **`20261209220137_CoursesProgramFkNoAction`**, was prepared.
- It changes `courses.program_id → programs.id` from `ON DELETE CASCADE` to `ON DELETE NO ACTION`.
- It touches no data, and no other model change was included.
- **Checks:** build 0 errors, 0 warnings; no pending model changes after the migration.
- **The migration was NOT applied to any database.**

## 1. Current relationship

| Where | Value |
|---|---|
| `Models/AppDbContext.cs` (Course → Program) | `.OnDelete(DeleteBehavior.Cascade)`, constraint `FK__courses__program__4F7CD00D` |
| `Migrations/AppDbContextModelSnapshot.cs` | `DeleteBehavior.Cascade` |
| SQL Server `OBE` (`sys.foreign_keys`) | `FK__courses__program__4F7CD00D`: **CASCADE**, trusted, enabled |
| Data (read-only) | 4 courses with a program; **0** `program_id` values without a matching program |

**Other foreign keys that point to `programs`:**

| Foreign key | Delete rule |
|---|---|
| `program_courses.program_id` | NO ACTION |
| `users.program_id` | NO ACTION |
| `program_goals.program_id` | **CASCADE**, not part of IP16-D5 (see §5) |

## 2. Delete paths reviewed

| Path | Effect of the change |
|---|---|
| `ProgramController.DeleteProgram` | **The only path affected.** Today a program's courses, and through them their CLOs, mappings and course instructors, are deleted by cascade. After the change, a program that still has courses is **refused by SQL Server** (error 547 → `DbUpdateException` → `TrySaveChanges` → 409 `DeleteFailedMessage`). No data is lost. The links guard (PC-R12) runs first and refuses any program that has links or whose courses have links. Under IP16-D1 every course with `ProgramId = P` has a link to P, so in practice the user sees the clear links message. The database refusal is a safety net for unsynchronised data |
| `CourseController.DeleteCourse` | Not affected: it deletes the child row. Its own cascades (`course_goals`, `course_instructors`) and the `program_courses` Restrict check are unchanged |
| `ProgramCourseController`, `CourseController.EditCourse` (link removal) | Not affected: they delete `program_courses` rows only |
| `CourseGoalController`, `ProgramGoalController`, `CollegeGoalController` deletes | Not affected: no relationship to `courses.program_id` |
| Raw SQL deletes or `ExecuteDelete` | None in `Controllers`, `Services`, `Security` or `Models` (grep) |

**Nothing depends on this cascade on purpose.** The only place that mentions it is a comment in `DeleteProgram`. It describes the Phase 10.2 test M-3, in which a program and its course, CLO, PLO and mapping were all deleted together. After this migration that case is refused, which is exactly what IP16-D5 requires.

## 3. Changes

| File | Change |
|---|---|
| `OBE/Models/AppDbContext.cs` | Course → Program: `DeleteBehavior.Cascade` → **`DeleteBehavior.NoAction`**, plus a comment. The constraint name is unchanged |
| `OBE/Migrations/20261209220137_CoursesProgramFkNoAction.cs` | **New** |
| `OBE/Migrations/20261209220137_CoursesProgramFkNoAction.Designer.cs` | **New** (generated). Its model is identical to the updated snapshot |
| `OBE/Migrations/AppDbContextModelSnapshot.cs` | **One line**: `.OnDelete(DeleteBehavior.Cascade)` → `.OnDelete(DeleteBehavior.NoAction)` |
| `PHASE_16_7_DELETE_RESTRICTION_MIGRATION_REPORT.md` | New (this report) |

No other model, controller, Authentication or Security file was changed.

## 4. Migration review

**Up:**
```sql
ALTER TABLE [courses] DROP CONSTRAINT [FK__courses__program__4F7CD00D];
ALTER TABLE [courses] ADD CONSTRAINT [FK__courses__program__4F7CD00D]
  FOREIGN KEY ([program_id]) REFERENCES [programs] ([id]);   -- default = ON DELETE NO ACTION
INSERT INTO [__EFMigrationsHistory] ... (N'20261209220137_CoursesProgramFkNoAction', N'8.0.22');
```

**Down:** the same, but restores `... REFERENCES [programs] ([id]) ON DELETE CASCADE;` and removes its own row from `__EFMigrationsHistory`.

| Check | Result |
|---|---|
| Data statements | **None** on application tables. The only INSERT and DELETE are EF's own row in `__EFMigrationsHistory` |
| Columns, indexes, other foreign keys | Unchanged. `IX_courses_program_id`, the nullability of `program_id`, and all other foreign keys are untouched |
| Existing rows | `ADD CONSTRAINT` validates them (`WITH CHECK` is the default), so the key stays trusted. A read-only check found **0** orphan `program_id` values, so it will succeed |
| Atomicity | EF runs the script in a single transaction (`BEGIN TRANSACTION … COMMIT`). If the add fails, the drop is rolled back too |
| Constraint name | Kept, so later scripts and the Down migration find it |
| Other model changes | **None**. The snapshot changed by exactly one line, and `has-pending-model-changes` is clean after the migration |

The SQL was generated offline (`dotnet ef migrations script`), without connecting to the database. Copies are in the session scratchpad: `C:\Users\User\AppData\Local\Temp\claude\s\885055917501\scratchpad\p167\up.sql` and `down.sql`.

## 5. Risks and notes

1. **Brief window without the key:** between DROP and ADD inside the transaction, the table has no foreign key. The transaction holds a schema lock, so nothing can write in between. The migration takes a moment on 5 rows.
2. **EF behaviour for tracked courses:** with `NoAction` on an optional relationship, if a future code path loads a program's courses and then deletes the program, EF would set their `program_id` to `NULL` in memory instead of the database refusing.
   - No current path does this: `DeleteProgram` loads only the program.
   - The `program_courses` links (Restrict) and the PC-R12 guard would still refuse such a delete.
   - `Restrict` would behave the same way in EF for an optional relationship. `NoAction` was used as requested.
3. **Message:** if the database refuses (only possible for unsynchronised data), the user gets the generic `DeleteFailedMessage`. A dedicated "program has courses" message and an update to the outdated cascade comment in `DeleteProgram` are optional follow-ups. They were not made, to keep this phase to the migration only.
4. **`program_goals.program_id` is still CASCADE:** deleting a program still deletes its PLOs. IP16-D5 covers only `courses.program_id`, so this was not changed. Deleting a program whose PLOs are mapped is already refused, because `program_goal_course_goal.program_goal_id` is NO ACTION and there is an application guard. Whether PLOs should also be protected is a separate decision.
5. **`OBE_Phase16_4_Test`** (from Phase 16.4) still has the old cascade. It is not a target of this migration.

## 6. Applying it later (needs separate approval)

1. Take a fresh COPY_ONLY + CHECKSUM backup and run `RESTORE VERIFYONLY`.
2. Run `dotnet ef database update 20261209220137_CoursesProgramFkNoAction` against `OBE` only.
3. Verify: `sys.foreign_keys` shows `NO_ACTION` and trusted; 4 migrations; table checksums identical.
4. Smoke-test `DeleteProgram` on a test program that has courses: expect 409, with no rows removed.

**Rollback:** `dotnet ef database update 20261209204327_AddProgramCourses` (the Down migration), or restore the backup.

## 7. Restrictions kept

| Restriction | Status |
|---|---|
| Migration applied | **No.** `OBE` still has CASCADE and 3 migrations (read-only check) |
| INSERT, UPDATE or DELETE | None. Read-only SELECTs only |
| Test databases or records deleted | None |
| Import / Phase 16.8 | Not done |
| Authentication / Security | Not modified |
| Git | No stage, commit, push, reset or clean. New entries in Git status: the 2 migration files and this report. `AppDbContext.cs` and the snapshot were already modified before this phase |
| Source files | CSV `0d83e5c4…` and ZIP `007e4ec4…`, unchanged |

**Status:** prepared and reviewed. Waiting for separate approval before applying it.
