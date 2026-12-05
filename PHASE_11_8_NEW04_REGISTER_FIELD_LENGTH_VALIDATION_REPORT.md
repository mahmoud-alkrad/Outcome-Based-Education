# PHASE 11.8 — NEW-04 Registration Field Length Validation

Date: 2026-11-29 · Branch: `feature/database-setup`
Paths are relative to `Outcome-Based-Education-OBE-system-main/OBE/` unless they are repo-root reports.

## 1. Issue

| | |
|---|---|
| **ID** | **NEW-04** (found in Phase 11.5 §2 as the lower-impact candidate; not in `PROJECT_AUDIT.md`) |
| **Title** | Registration has no server-side maximum-length check for Email, Arabic name and English name |
| **Severity** | **Low**: input validation / UX. There is no crash and no data corruption, because `TrySaveChanges` (OBE-13) already turns the database failure into a safe message. The problem is that the message is generic and misleading. |

## 2. Evidence that the validation was missing

- `PHASE_11_5_NEXT_ISSUE_FIX_REPORT.md` line 24: *"Register has no length check on `email`, `name_ar` and `name_en` (255 chars). An over-long value is already caught by `TrySaveChanges`, so there is no 500, only a misleading generic message. It was **not** changed (one issue per phase)."*
- The `POST Register` action in `Controllers/UserController.cs` (before this phase) ran these checks in order: required fields (OBE-10) → password minimum length (OBE-10) → duplicate email → programId exists (OBE-13) → create user → `TrySaveChanges`. None of them compared `email`, `name_ar` or `name_en` with a maximum length.
- The other create/edit actions already have this check through `InputValidation.TooLong<TEntity>` (Phase 4: `CollegeGoalController`, `CourseController`, `CourseGoalController`, `ProgramController`). `UserController` did not use it.
- `Views/User/Register.cshtml` has no `maxlength` attributes on these inputs (Phase 4 §6 notes that the forms have none), so browsers do not limit the length either.
- Result: a value over 255 characters went to the duplicate-email query, then to `SaveChanges`. SQL Server rejected the truncation, and the user saw `InputValidation.SaveFailedMessage` ("…conflict with existing data. Please reload the page…"). That message does not name the field or the cause.

## 3. Actual field limits in the source

| Field (form → property → column) | `Models/AppDbContext.cs` | `Migrations/AppDbContextModelSnapshot.cs` | `Migrations/20261121224914_InitialCreate.cs` |
|---|---|---|---|
| `email` → `User.Email` → `users.email` | `HasMaxLength(255)` | `nvarchar(255)` | `nvarchar(255)`, `maxLength: 255` |
| `name_ar` → `User.NameAr` → `users.name_ar` | `HasMaxLength(255)` | `nvarchar(255)` | `nvarchar(255)`, `maxLength: 255` |
| `name_en` → `User.NameEn` → `users.name_en` | `HasMaxLength(255)` | `nvarchar(255)` | `nvarchar(255)`, `maxLength: 255` |

`Models/User.cs` has no data annotations. The limits exist only in the EF model configuration. No new limit was invented. The code reads 255 from the EF model at runtime, which is the convention `InputValidation.TooLong` set in Phase 4.

## 4. Root cause

The Register action binds primitive parameters on purpose (Phase 5: this prevents overposting of `Role`, `IsActive`, `CreatedAt`, `Id`). As a result no model attributes or EF limits are applied at binding time. Phase 4 added explicit `TooLong` checks to the other controllers, and Phase 11.1 added the required and password checks to Register. No phase added a maximum-length check to Register. The only enforcement left was the database column, reached at save time.

## 5. Files inspected and changed

**Inspected:**
- `PROJECT_AUDIT.md`
- `PHASE_4_VALIDATION_REPORT.md`, `PHASE_5_DATA_PROTECTION_REPORT.md`, `PHASE_11_1_OBE10_REGISTER_VALIDATION_FIX_REPORT.md`, `PHASE_11_5_NEXT_ISSUE_FIX_REPORT.md`
- `Controllers/UserController.cs`
- `Views/User/Register.cshtml`
- `Models/User.cs`, `Models/AppDbContext.cs` (the `User` entity configuration)
- `Migrations/AppDbContextModelSnapshot.cs`, `Migrations/20261121224914_InitialCreate.cs`
- `Validation/InputValidation.cs`
- `Controllers/ProgramController.cs` (for the existing `TooLong` convention)
- `OBE.csproj` (EF Core 8.0.22, net8.0, implicit usings)

**Changed:**

| File | Change |
|---|---|
| `Controllers/UserController.cs` | Max-length checks in `POST Register` and a new private helper `AddTooLongError` |
| `PHASE_11_8_NEW04_REGISTER_FIELD_LENGTH_VALIDATION_REPORT.md` (new, repo root) | This report |

The view, the model, `AppDbContext`, `InputValidation` and the migrations were **not** changed.

## 6. Exact implementation

In `POST Register`, after the password minimum-length check and **before** the duplicate-email query:

```csharp
// NEW-04: reject values longer than the users columns (HasMaxLength in AppDbContext) before any query or save,
// so an over-long value gets its own field message instead of the generic save-failed message.
var tooLongField = AddTooLongError("email", nameof(User.Email), "Email", email);
tooLongField |= AddTooLongError("name_ar", nameof(User.NameAr), "Arabic name", name_ar);
tooLongField |= AddTooLongError("name_en", nameof(User.NameEn), "English name", name_en);
if (tooLongField)
{
    return View();
}
```

New private helper in `UserController`:

```csharp
// NEW-04: adds a field-specific error when value exceeds the User property's max length declared in
// AppDbContext (HasMaxLength), the same source InputValidation.TooLong uses, so the limit is not duplicated.
private bool AddTooLongError(string key, string property, string label, string? value)
{
    var max = _db.Model.FindEntityType(typeof(User))?.FindProperty(property)?.GetMaxLength();
    if (!max.HasValue || value == null || value.Length <= max.Value)
    {
        return false;
    }
    ModelState.AddModelError(key, $"{label} must be at most {max.Value} characters long.");
    return true;
}
```

Design notes:
- **Limit source.** The limit is read from the EF model, the same source and rule as `InputValidation.TooLong` (`value.Length > GetMaxLength()`). The helper does not call `TooLong` itself because it also needs the limit value for the message. `InputValidation` was left unchanged so the other controllers are not affected.
- **Field-specific messages.** Errors use the form field names (`email`, `name_ar`, `name_en`) as keys, like the OBE-10 required-field errors. The existing `ValidationSummary(false, …)` in the view already shows them. Messages: "Email must be at most 255 characters long.", "Arabic name must be at most 255 characters long.", "English name must be at most 255 characters long."
- **All errors at once.** `|=` (non-short-circuit) makes all three checks run, so several over-long fields are reported together.
- **Order.** The checks run after the required checks, so the values are not null or blank, and before the duplicate-email query, the programId query, user creation and `SaveChanges`. An over-long value now causes no database round-trip.
- **Raw length.** The raw length is checked, not a trimmed one, because the value is stored as-is.
- **Messages are English only.** This matches every other message in the Register action (OBE-10) and the Phase 4 length messages. Only the shared `InputValidation` save, delete and mark messages are EN/AR. Adding Arabic text to one Register message would make the form's messages inconsistent.

**Preserved:**
- The 8-character password minimum (`MinPasswordLength`) and its check are unchanged.
- Password hashing (`_passwords.Hash`, OBE-02) is unchanged.
- The hard-coded `Role = AppRoles.Instructor` (OBE-05) is unchanged, and so is primitive binding (no overposting).
- `[AllowAnonymous]` and the global antiforgery validation (OBE-11) are unchanged. Login, Logout and SetRole are untouched.
- The duplicate-email check, the programId check (OBE-13), `TrySaveChanges` and UTC timestamps (OBE-24) are unchanged.

## 7. Before / after behavior

| Input (other fields valid) | Before | After |
|---|---|---|
| `email` with ≤ 255 characters | continues | continues (unchanged) |
| `email` with > 255 characters | duplicate-email query runs; `SaveChanges` fails; generic `SaveFailedMessage` | Register view with "Email must be at most 255 characters long."; no query, no save |
| `name_ar` with > 255 characters | `SaveChanges` fails; generic `SaveFailedMessage` (DB error logged) | "Arabic name must be at most 255 characters long."; no save |
| `name_en` with > 255 characters | same as above | "English name must be at most 255 characters long."; no save |
| several fields over-long | one generic message | one message per over-long field |
| blank required field | per-field required message (OBE-10) | unchanged: the required checks run first |
| password 1–7 characters | "Password must be at least 8 characters long." | unchanged: this check runs before the length checks |

## 8. Remaining limitations

- **No client-side limit.** The Register form still has no `maxlength` attributes, so the browser does not stop over-long input. The server now rejects it with a clear message. Adding `maxlength="255"` would be a separate UI change.
- **Error ordering.** If both the password is too short and a field is too long, only the password message is shown first (the password check returns early, as before). The length message appears on the next submit.
- **Password length.** The password column is also `nvarchar(255)`, but it stores the hash, not the input, so no input maximum was added. That is out of scope.
- **Not addressed (pre-existing, out of scope):** email format is only checked client-side; "Email is already registered." allows email enumeration; entered values are not kept after a validation error; a successful registration returns a plain-text `200`.
- The messages are English only (see §6).
- **Not checked by compilation.** The change was reviewed in the source only and has not been compiled. `IModel.FindEntityType`, `IEntityType.FindProperty` and `IReadOnlyProperty.GetMaxLength()` are the same EF Core 8 APIs `InputValidation.TooLong` already uses. They are interface members, so no new `using` is needed.

## 9. Not performed

Explicit confirmation: in this phase **no** database connection, **no** SQL, **no** migrations, **no** tests, **no** `dotnet build` and **no** application launch or runtime checks were performed. No connection strings, secrets, credentials, User Secrets or credential environment variables were inspected. Nothing was staged, committed or pushed. No Git history was rewritten and nothing was force-pushed. No other issue was fixed: only NEW-04 was addressed.

## 10. Final state

`git status` after the change:
- ` M Outcome-Based-Education-OBE-system-main/OBE/Controllers/UserController.cs` (modified, unstaged; +21 lines)
- `?? PHASE_11_8_NEW04_REGISTER_FIELD_LENGTH_VALIDATION_REPORT.md` (new)

The diff has two hunks, both for NEW-04: the length checks in `POST Register` and the `AddTooLongError` helper.
