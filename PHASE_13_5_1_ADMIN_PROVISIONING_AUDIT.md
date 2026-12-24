# Phase 13.5.1 — Admin Provisioning Audit

Date: 2026-12-10 · Branch `feature/openai-chat-integration` · HEAD `cd1f119`
Paths are relative to `Outcome-Based-Education-OBE-system-main/OBE/`.

**Read-only.** No account was created. No code, configuration, authentication data or database row was changed.

**Conclusion:** no existing safe path creates an Admin. The recommended fix is a minimal development-only mechanism (§3), which waits for your approval.

---

## 1. Audit Findings

### 1.1 How Admin accounts are created

**Nothing in the application creates an Admin account.**

| Path | Evidence | Can it give Admin? |
|---|---|---|
| Public registration | `Controllers/UserController.cs:38–138`. Line 123: `Role = AppRoles.Instructor` ("public registration always gets the least-privileged role", OBE-05) | **No.** Always Instructor |
| Role change | `UserController.SetRole`, `:222–251`, `[Authorize(Policy = AppPolicies.AdminOnly)]`. Blocks self-change (`:232`). No view calls it | **Only for an existing Admin.** None exists, so this is a chicken-and-egg problem |
| Startup tasks | `Program.cs:157–164`: the only startup task is the opt-in legacy-password re-hash. No seeder, no admin bootstrap | No |
| Database default | `Models/AppDbContext.cs:322`, `users.role` default `"Instructor"` | No |
| Migrations | `InitialCreate`, `Obe19MarkPrecision`, `AddProgramCourses`: no data seeding (`HasData`) for users | No |

Earlier reviews reached the same conclusion: `G-16-Registration-and-Authorization-Review.md` R6 ("Admin is reachable only through direct SQL") and `PHASE_G14_SAFE_TEST_DATA_PLAN.md` §3.

Current database (read in Phase 13.4): 1 user, role `Instructor`, **0 Admins**.

### 1.2 How roles are assigned and validated

- **Allowed values:** `Security/AppRoles.cs:11`, `AppRoles.All = { Admin, Instructor }`. `Student` and `ProgramCoordinator` are defined but not assignable.
- **Normalisation:** `AppRoles.Normalize` (`:17–21`) maps unknown or empty values to `Instructor`.
- **Sign-in:** `UserController.Login` (`:168–208`) looks the user up by email, rejects inactive accounts, and verifies the PBKDF2 hash through `UserPasswordService.Verify`. It then issues a cookie with the claims `NameIdentifier`, `Name`, `Email` and the normalised `Role`.
- **Every request:** `Program.cs:81–97` (`OnValidatePrincipal`, NEW-01) re-reads `is_active` and `role`. A deleted or deactivated account, or a changed role, ends the session.
- **Policies:** `Program.cs:100–104`. `AdminOnly` requires role `Admin`; `AdminOrInstructor` allows either.
- **Other protections:**
  - global authenticated-user filter and antiforgery filter
  - rate limits: login 10 per minute, registration 10 per 10 minutes, per IP (`:116–154`)
  - an anonymous POST gets 401 and a denied one gets 403 (`:64–76`)

### 1.3 Is there a documented or existing safe development-only Admin path?

**No.** No code path, configuration key, script or document provides one. Earlier phases deliberately left Admin creation to a separate decision (G-16 R6, G-14 §3).

### 1.4 Would an existing path keep password hashing and security controls?

- **Registration** keeps everything: field validation, email format, unique email, rate limit, PBKDF2 hash (`:126`), no plaintext stored. But it only gives Instructor.
- **Direct SQL** (insert, or `UPDATE users SET role='Admin'`) is **forbidden by this phase**. An insert would also have to produce a hash outside the application.

### 1.5 Can a temporary Admin be created without changing existing users or weakening authentication?

**Yes, but only with a small new development-only mechanism** (§3).

- It would change no existing user and no authentication rule.
- It needs your approval, because it adds code and changes authentication **data**: one new `users` row whose role becomes Admin.

---

## 2. Options Considered

| Option | Verdict |
|---|---|
| A. Register through the app, then `UPDATE users SET role='Admin'` with SQL | **Excluded.** This phase forbids direct SQL elevation |
| B. Insert an Admin row with SQL, with a hash generated elsewhere | **Excluded.** Direct SQL insert; the hash would come from outside the application |
| C. Development-only startup step that **creates** an Admin from a configured email and password | Possible, but new code would handle a password |
| **D. Register through the app, then a development-only startup step that promotes that one new account** | **Recommended.** Smallest change; the new code never handles a password |
| E. Change `Register` to allow choosing a role, or relax `SetRole` | **Rejected.** Weakens authentication |

---

## 3. Recommended Approach (D): not implemented

### 3.1 Code change (one block, about 25 lines, in `Program.cs` after the legacy-password block at line 164)

A development-only, opt-in, one-time promotion:

```csharp
// Phase 13.5 (development only, opt-in): promote ONE account created through normal registration to Admin,
// only when no Admin exists yet. Reads an email, never a password. Remove after use.
var bootstrapEmail = app.Configuration["DevBootstrap:PromoteToAdminEmail"];
if (app.Environment.IsDevelopment() && !string.IsNullOrWhiteSpace(bootstrapEmail))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (db.Users.Any(u => u.Role == AppRoles.Admin))
        app.Logger.LogWarning("DevBootstrap skipped: an Admin already exists.");
    else
    {
        var user = db.Users.SingleOrDefault(u => u.Email == bootstrapEmail);
        if (user == null || user.IsActive == false)
            app.Logger.LogWarning("DevBootstrap skipped: account not found or inactive.");
        else
        {
            user.Role = AppRoles.Admin;
            user.UpdatedAt = EntityTimestamps.Now();
            db.SaveChanges();
            app.Logger.LogInformation("DevBootstrap: user {UserId} promoted to Admin.", user.Id);
        }
    }
}
```

**Safeguards:**
- Runs only when **both** hold: the environment is Development, and `DevBootstrap:PromoteToAdminEmail` is set. It is set **only for one run**, through a command-line argument or environment variable, never in `appsettings.json`.
- Refuses if **any** Admin already exists, so it can't be reused to escalate later.
- Promotes only the one named, active account. It doesn't create users and never reads, writes or logs a password.
- Leaves untouched: `Register`, `Login`, `SetRole`, `UserPasswordService`, `AppRoles`, policies, cookie validation.
- A Development-environment check is not a security boundary for production. So the block should be **removed after the test**, or kept only with your explicit approval.

### 3.2 Steps after approval

1. **Generate a strong random password** (24+ characters) into a file in the session scratchpad. It is never printed, logged or committed.
2. **Register the test account through the normal app** (`POST /User/Register`, with antiforgery token):
   - email `obe-phase135-admin@test.invalid` (`.invalid` is a reserved domain that can never receive mail)
   - names `Phase 13.5 Test Admin` / `مسؤول اختبار 13.5`
   - `programId = 1` (`TEST-OBE-P1`, which registration requires)
   - The app hashes the password and stores the role `Instructor`.
3. **Optional, for the Instructor-denial test:** register a second account, `obe-phase135-instructor@test.invalid`, the same way. It stays Instructor.
4. **Add the §3.1 block**, build, and start once with `--DevBootstrap:PromoteToAdminEmail=obe-phase135-admin@test.invalid`. Confirm the log line, then stop and start again **without** the argument.
5. **Verify:**
   - Login succeeds.
   - The account has role `Admin` (read-only query).
   - The existing user's row is unchanged (checksum).
   - Exactly 1 Admin exists.
6. **Remove the §3.1 block** (or keep it, per your decision) and rebuild.
7. Run the Phase 13.5 smoke tests (§4) with that login.

### 3.3 Expected changes

| Item | Change |
|---|---|
| `users` | +1 row (test Admin), +1 more if step 3 is approved. Existing user: **unchanged** |
| `programs` / `courses` | Dedicated test records only (§4). `TEST-OBE-P1/C1/C2` unchanged |
| Code | `Program.cs` +25 lines, temporary; removed in step 6 unless you decide otherwise |
| Schema, migrations, configuration files, secrets | None |
| Scratchpad | Password file, deleted at cleanup |

Note: the test users reference `TEST-OBE-P1` through `users.program_id` (NO ACTION). While they exist, `TEST-OBE-P1` can't be deleted. Nothing in this phase deletes it.

---

## 4. Planned Smoke Tests (after approval)

Dedicated records, created through the Admin UI endpoints:
- Program `TEST-P135`
- Course `TEST-C135-A`: no program, `Mark` empty
- Course `TEST-C135-B`: program `TEST-P135`, `Mark` empty
- Course `TEST-C135-D`: for delete tests only

**Tests:**
- Admin course list and pages; create, save and re-edit with `Mark = NULL`.
- Link listing; link `TEST-C135-A` to `TEST-P135`; duplicate link returns 409.
- Invalid IDs return 400; missing records return 404.
- C1: linking `TEST-C135-B` to a different program returns 409.
- C2: changing a linked course's program to an unlinked program returns 409.
- C3: would need a CLO on a test course. CLOs are excluded from this phase, so C3 is **skipped**; it is code-reviewed in Phase 13.3.
- Deleting or unlinking dedicated records: a linked course or program can't be deleted (409); unlinking leaves the course.
- Instructor gets 403, if step 3 is approved.

Existing records and links are never touched. **Cleanup needs separate approval.**

---

## 5. Approval Needed

Please approve or change:

1. **Approach D** (§3.1 code block, temporary) as the provisioning mechanism.
2. The test Admin account `obe-phase135-admin@test.invalid` (role Admin after promotion).
3. Optional: the test Instructor account `obe-phase135-instructor@test.invalid`.
4. Whether to **remove** the §3.1 block after use (recommended) or keep it.
5. The dedicated test records in §4.

**Status:** stopped. Nothing created.
