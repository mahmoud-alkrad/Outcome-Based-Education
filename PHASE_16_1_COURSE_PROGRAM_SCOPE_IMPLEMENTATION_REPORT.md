# Phase 16.1 — CourseProgramScope Implementation Report

Date: 2026-12-10 · Branch `feature/openai-chat-integration` · HEAD `cd1f119`
Paths are relative to `Outcome-Based-Education-OBE-system-main/OBE/` unless they are repo-root documents.

**Result:**
- A read-only `CourseProgramScope` service was added and registered.
- `GetCourseLinks` now uses it, with an unchanged response contract and authorization.
- The IP16-D6 cross-reference was added to the import specification.
- Build: 0 errors, 0 warnings.

No schema, data, migration, authentication or import change. Not done: the D4 backfill, and the Phase 16.3 and 16.4 work.

---

## 1. Files Created and Modified

| File | Status | Change |
|---|---|---|
| `Services/CourseProgramScope.cs` | **New** (new `Services/` folder) | Enum `CourseProgramClassification`, record `CourseProgramLink`, class `CourseProgramScope` (read-only) |
| `Program.cs` | Modified (+2 lines) | `builder.Services.AddScoped<OBE.Services.CourseProgramScope>();` plus a comment, after the `UserPasswordService` registration. Nothing else changed |
| `Controllers/ProgramCourseController.cs` | Modified | `using OBE.Services;`, constructor takes `CourseProgramScope`, `GetCourseLinks` refactored. `LinkProgram` and `UnlinkProgram` untouched |
| `PHASE_12_3_IMPORT_SPECIFICATION.md` | Modified (+1 line) | IP16-D6 bullet in the Revision 3 notice only |
| `PHASE_16_1_COURSE_PROGRAM_SCOPE_IMPLEMENTATION_REPORT.md` | **New** | This report |

## 2. Service Methods and Behaviour (`Services/CourseProgramScope.cs`)

| Member | Returns | Behaviour | Queries |
|---|---|---|---|
| `enum CourseProgramClassification` | `Unassigned = 0`, `ProgramSpecific = 1`, `Shared = 2` | Explicit values | — |
| `static Classify(int linkCount)` | classification | **The only place** the count→classification rule exists: ≤0 Unassigned, 1 ProgramSpecific, ≥2 Shared | 0 |
| `CourseExists(courseId)` | `bool` | False for id ≤ 0 or a missing course | 1 |
| `GetLinkedProgramIds(courseId)` | `IReadOnlyList<int>?` | Linked program IDs, ascending; **null if the course is missing** | 2 |
| `GetLinks(courseId)` | `IReadOnlyList<CourseProgramLink>?` | Program ID, code, English and Arabic names, link `created_at`, ordered by program code, in **one joined query** (no N+1); **null if the course is missing** | 2 |
| `GetLinkedPrograms(courseId)` | `IReadOnlyList<Program>?` | Untracked linked `Program` entities, ordered by code; **null if the course is missing** | 2 |
| `GetClassification(courseId)` | classification`?` | `Classify(count)`; **null if the course is missing** | 2 |
| `IsLinkedToProgram(courseId, programId)` | `bool` | False for ids ≤ 0, a missing course or a missing link | 1 |
| `IsLinkedToAllPrograms(courseId, programIds)` | `bool` | For the future NEW-03 rule (IP16-D2) | 2 |

`IsLinkedToAllPrograms` in detail:
- A null set throws `ArgumentNullException`.
- Duplicates are ignored.
- False if the course is missing.
- True for an empty set (nothing required).
- False if any ID ≤ 0.
- Otherwise compares the count of matching links with the number of distinct required IDs. This is exact because the primary key `(program_id, course_id)` is unique.

Properties checked by code review:
- **Source:** every query reads only `ProgramCourses`, plus `Courses` for existence and the `Program` navigation for display fields. **`Course.ProgramId` is never read.** Nothing uses name, code, type or category to infer a link.
- **Read-only:** every query uses `AsNoTracking()`. The service has no `Add`, `Remove`, `Update` or `SaveChanges` calls, and no write or sync methods.
- **Missing course:** methods returning lists or a classification return null; yes/no methods return false. This is documented in the class comment.
- **Dependencies:** only `AppDbContext`, scoped like the context. No new framework, interface or abstraction.

## 3. Classification Verification

| Case | How verified | Result |
|---|---|---|
| 0 links → Unassigned | Runtime: courses 1, 2 and 1004 (0 links each) | `"Unassigned"`, `links: []` ✅ |
| 1 link → ProgramSpecific | Runtime: courses 1002 and 1003 (1 link each) | `"ProgramSpecific"` ✅ |
| 2+ links → Shared | **Code review only.** No course has 2 links, and creating one would change data, which this phase forbids. `Classify` maps every count ≥ 2 to `Shared`, exactly as the replaced `_ => "Shared"` arm | Not run at runtime |
| `IsLinkedToProgram` true/false | Code review only (not called by any endpoint yet) | — |
| `IsLinkedToAllPrograms` | Code review only (for 16.4) | — |
| Missing course | Runtime: `courseId=999999` → 404 (from `GetLinks` returning null) | ✅ |

The runtime checks were **GET requests only**, with the existing Phase 13.5 test sessions. Database last-write timestamps afterwards were all still from Phase 13.5, so nothing was written (§8).

## 4. GetCourseLinks Response Compatibility

| Aspect | Before | After |
|---|---|---|
| Route | `GET /ProgramCourse/GetCourseLinks?courseId=` | Unchanged |
| `courseId <= 0` or non-numeric | 400 `InvalidIdsMessage` | 400, same message (tested: 0, -5, `abc`) ✅ |
| Missing course | 404 `CourseNotFoundMessage` | 404, same message (tested: 999999) ✅ |
| Body | `{ courseId, classification, links[] }` | Same names, order and types |
| `links[]` item | `programId` (int), `programCode`, `programNameEn`, `programNameAr` (string?), `createdAt` (DateTime?) | Same names, order and types; `createdAt` = `LinkedAt` = `program_courses.created_at` |
| `classification` | String `"Unassigned"`, `"ProgramSpecific"` or `"Shared"` | `Classify(...).ToString()`: the enum member names are exactly these strings |
| Ordering | `OrderBy(pc => pc.Program.Code)` | Same ordering, now in `GetLinks` |

The runtime response for course 1002 is identical in structure and values to the Phase 13.5 output:

```
{"courseId":1002,"classification":"ProgramSpecific","links":[{"programId":2,"programCode":"TEST-P135","programNameEn":"Phase 13.5 Test Program","programNameAr":"برنامج اختبار 13.5","createdAt":"2026-12-09T21:12:22.340352"}]}
```

This matches the database row `(1002, 2, TEST-P135, …, 2026-12-09T21:12:22.3403520)`.

**One minor difference:** the existence check and the links query are now two separate untracked queries, as before, but against `AsNoTracking()` sets. That makes no difference to the result.

## 5. Authorization Review

- Class-level `[Authorize(Policy = AppPolicies.AdminOnly)]` on `ProgramCourseController` is unchanged. It still applies to `GetCourseLinks`.
- Runtime results:
  - Admin: 200.
  - Instructor: **403** ✅.
  - Anonymous: **302** to `/User/Login` ✅.
- The service has no authorization logic of its own; it is only reachable from authorized actions.
- `LinkProgram` and `UnlinkProgram` are unchanged (the diff shows no lines in them). C1 (legacy mismatch), PC-4 (SC2) and PC-R13 (unlink mapping guard) are unchanged.

## 6. Build and Test Results

| Check | Result |
|---|---|
| `dotnet build` (Dev Kit variables unset for the command only) | **Succeeded, 0 errors, 0 warnings** |
| `dotnet ef migrations has-pending-model-changes` | "No changes have been made to the model since the last migration." |
| Automated tests | **None exist.** The solution has only `OBE.csproj`. As instructed, no test framework was introduced |
| Runtime checks | GET-only compatibility checks in §3 to §5, using existing test accounts, with no writes. No log errors |

**Missing coverage, and a proposed separate phase:** a test project (xUnit), for example `OBE.Tests`. It would use EF Core SQLite in-memory to cover `CourseProgramScope`:
- 0, 1 and 2+ links
- `IsLinkedToProgram`
- `IsLinkedToAllPrograms`: empty set, duplicates, a missing course, non-positive IDs
- the missing-course contract

It should also include `WebApplicationFactory` tests for the `GetCourseLinks` contract and the Admin, Instructor and anonymous responses. It needs separate approval, and is recommended before 16.3.

## 7. Authentication Unchanged

- `git diff` shows **no changes** in `Security/` or `Controllers/UserController.cs`.
- In `Program.cs`, the only diff is the 2 added lines. Every line mentioning authentication, cookie, authorization or rate limiting is identical before and after (same hash).
- No registration, login, `SetRole`, password hashing, cookie validation or policy change.

## 8. Database Schema and Data Unchanged

- **Schema:** no migration was created or applied. History is still 3 entries, the last being `20261209204327_AddProgramCourses`. The EF model has no pending changes.
- **Data:** counts are users 3, courses 5, programs 2, program_courses 2. Every table's latest `updated_at` / `created_at` is from Phase 13.5 (2026-12-09 21:10–21:12 UTC), so nothing was written in this phase.
- **D4:** links (1, 1) and (1, 2) were **not** created.
- **Test records:** the Phase 13.5 test accounts and records are unchanged.
- **Source data:** names CSV MD5 `0D83E5C4…` and dataset ZIP MD5 `007E4EC4…` are unchanged.

## 9. Import Specification Cross-Reference

Added as one bullet in the Revision 3 notice of `PHASE_12_3_IMPORT_SPECIFICATION.md`, before "Still in force". It is the approved text, with code formatting for identifiers:

> - **IP16-D6 (Phase 16.0):** Stage 2 writes `Course.ProgramId` and `ProgramCourses` together in one transaction: one selected program gives `ProgramId` equal to that program plus its link; several give `ProgramId = NULL` plus all links; none rejects the course. See `PHASE_12_3_DATABASE_DESIGN_APPROVED.md` §2.16.

The diff shows exactly 1 added line and no other change. CSV files and import logic were not touched.

## 10. Git Status and Preservation of Prior Work

Compared with the start of this phase:
- **New tracked modification:** `Outcome-Based-Education-OBE-system-main/OBE/Program.cs`.
- **New untracked:**
  - `Outcome-Based-Education-OBE-system-main/OBE/Services/` (`CourseProgramScope.cs`)
  - this report
- **Already untracked, now modified:** `PHASE_12_3_IMPORT_SPECIFICATION.md` (+1 line).
- **Already untracked, now modified:** `OBE/Controllers/ProgramCourseController.cs` (refactor above; its other content is unchanged).

**Everything else is unchanged:**
- the 9 previously modified tracked files
- all earlier untracked files and reports

Tracked diff now: 10 files, +523 / −35. The difference from before is the 2 `Program.cs` lines.

No staging, commit, push, pull, reset, clean, checkout or stash.

## 11. Remaining IP16 Work and Risks

| Next | Content | Gate |
|---|---|---|
| Test project | Automated coverage for the service and endpoints | Separate approval (recommended before 16.3) |
| 16.2 | D4 backfill of (1, 1) and (1, 2) through the Admin endpoint, after a fresh backup | Execution approval |
| 16.3 | D1 synchronisation of `Course.ProgramId` in create, edit, link and unlink | Approval |
| 16.4 | D2 / D3 guards (NEW-03 via `IsLinkedToAllPrograms`, last-link rule) | Approval |
| 16.5 | UI classification and labels; link management panel | Approval |
| 16.7 | D5 migration (`courses.program_id` NO ACTION) | Reviewed migration, backup, approval |
| 16.8 | Remove `Course.ProgramId` | Approval |

**Risks:**
- The `Shared` path and the two yes/no methods are verified by code review only until tests exist or a 2-link test course is approved.
- The UI still labels null-program courses "Shared" (audit X1) until 16.5.
- The controller's header comment still says `Course.ProgramId` "is not read or written here", which has been inaccurate since the Phase 13.3 C1 guard. It is outside this phase's scope and left unchanged.

**Status:** stopped for review. Phase 16.2 not started.
