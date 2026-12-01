# G-18 — UI Defect Investigation: U-02 & U-03 (Read-Only)

Date: 2026-12-01 · Branch: `feature/database-setup` @ `de529b9` · Project: `Outcome-Based-Education-OBE-system-main/OBE` (ASP.NET Core MVC, .NET 8)

Paths are relative to `Outcome-Based-Education-OBE-system-main/OBE/`.

**Mode: investigation only.**
- **Nothing was implemented.**
- The only file created is this report, which the task requires.

## 1. Executive summary

- **Both defects are in a single file, `Views/Shared/_Layout.cshtml`, and both are static markup left over from a UI template.**
- **U-02:** the PLOs link has `class="nav-item active"` **hard-coded** (line 436). Nothing on the server or in scripts ever computes the active item.
  - A JS helper `setActive()` (lines 483–513) exists but is **never called** anywhere in the project.
  - So every page that uses the layout highlights **PLOs**.
- **U-03:** the placeholder text is a fixed `<div class="content-card">` placed **after `@RenderBody()`** in the layout (lines 473–478). It therefore renders **below the content of every page that uses `_Layout`**.
  - It is not in any view, partial or script.
  - The `.content-card` CSS class is used **only** by this placeholder.
- **Minimal fixes, both confined to `_Layout.cshtml`:**
  - **U-02:** mark the current section active on the server, from the current route's controller name. This means 3 added Razor lines and the class attribute changed on the 5 nav links.
  - **U-03:** delete the 6-line placeholder `<div>`.
  - No view, controller, CSS file, JS file, configuration, database or authorization change is needed.

## 2. Exact files and locations

| File | Lines | What is there |
|---|---|---|
| `Views/Shared/_Layout.cshtml` | 1–5 | Razor code block (`userName`, `RoleUser`). This is where the current-controller variable would go |
| `Views/Shared/_Layout.cshtml` | 96–100 | CSS `.nav-item.active { background-color: #eff6ff; color: #2563eb; border-left-color: #2563eb; }`. This styling is correct and is kept |
| `Views/Shared/_Layout.cshtml` | 415, 419, 424, 429–431, 436 | The 5 sidebar links (anchor tag helpers):<br>• Programs → `Program/GetProgram`<br>• College & Dept Goals → `CollegeGoal/GetAllCollage`<br>• Courses → `Course/GetAllCourse`<br>• CLOs → `CourseGoal/GetCourseGoals`<br>• PLOs → `ProgramGoal/GetProgramGoals`, **with `active` hard-coded** |
| `Views/Shared/_Layout.cshtml` | 217–222 | CSS `.content-card { … }`, used only by the placeholder |
| `Views/Shared/_Layout.cshtml` | 472 | `@RenderBody()` |
| `Views/Shared/_Layout.cshtml` | **473–478** | **The placeholder** `<div class="content-card"><p …>This is the main content area. … active states.</p></div>` |
| `Views/Shared/_Layout.cshtml` | 483–513 | `setActive(event, page)`: an unused template helper. It would have set `.active` on click, but **no element calls it** (`grep` across `Views/` and `wwwroot/` finds only its definition; the bootstrap matches are unrelated `_setActiveIndicatorElement`) |
| `Views/_ViewStart.cshtml` | 2 | `Layout = "_Layout"` (default for all views) |

### Pages that use `_Layout` (impact scope)

- **Explicit `Layout = "~/Views/Shared/_Layout.cshtml"`:**
  - `Program/GetProgram`
  - `ProgramGoal/GetProgramGoals`
  - `CollegeGoal/GetAllCollage`
  - `Course/GetAllCourse`
  - `CourseGoal/GetCourseGoals`
- **Through `_ViewStart`:**
  - `Home/Index`
  - `Home/Privacy`
  - `Shared/Error`
- **Not affected** (`Layout = null`, standalone pages): `User/Login`, `User/Register`.
- `_LoginLayout.cshtml` is not referenced by any view.

**Other checks:**
- No view changes `.nav-item` classes. The `classList.add('active')` calls in the 5 data views target their **modals**, not the sidebar.
- No view uses `.content-card`.

## 3. Root cause: U-02 (wrong sidebar active state)

1. The template's static HTML had one hard-coded `active` item, `class="nav-item active"` on PLOs (`_Layout.cshtml:436`).
2. Its click helper `setActive()` was meant to move the highlight client-side, with `preventDefault()` because it was written for a single-page demo. It was **never wired** to the links.
3. The links became real MVC navigation (`asp-controller` / `asp-action`), so every page is a fresh server render of `_Layout`. With no server logic, that render **always** includes the hard-coded `active` on PLOs.

**Result:** PLOs is highlighted on Programs, College Goals, Courses, CLOs, PLOs, Home and Error, which matches the user's G-17 observation. It is correct only on the PLOs page, by coincidence.

## 4. Root cause: U-03 (placeholder content)

- The template's demo paragraph was left in the **shared layout**, directly **after `@RenderBody()`** (`_Layout.cshtml:473–478`).
- Everything a view renders goes into `@RenderBody()`. The placeholder card is then appended **below every page's own content** on all 8 layout pages listed in §2.
- **It is not generated dynamically.** It is not in a partial or in any view, and no script creates it.

## 5. Proposed minimal fixes (not applied)

### U-02: derive the active item from the current route (server-side)

**(a) Add to the existing code block** at the top of `_Layout.cshtml` (lines 1–5):

```cshtml
@{
    // OBE-01: user name and role come from the authenticated cookie claims.
    var userName = User.Identity?.Name;
    var RoleUser = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;
    // U-02: highlight the sidebar item of the current section (was hard-coded on PLOs).
    var currentController = ViewContext.RouteData.Values["controller"]?.ToString();
    string NavActive(string controller) =>
        string.Equals(currentController, controller, StringComparison.OrdinalIgnoreCase) ? "nav-item active" : "nav-item";
}
```

**(b) Change only the `class` attribute of the 5 links:**

| Line | Before | After |
|---|---|---|
| 415 | `class="nav-item"` (Programs) | `class="@NavActive("Program")"` |
| 419 | `class="nav-item"` (College & Dept Goals) | `class="@NavActive("CollegeGoal")"` |
| 424 | `class="nav-item"` (Courses) | `class="@NavActive("Course")"` |
| 429 | `class="nav-item"` (CLOs) | `class="@NavActive("CourseGoal")"` |
| 436 | `class="nav-item active"` (PLOs) | `class="@NavActive("ProgramGoal")"` |

**Why this approach:**
- It is server-side, so the highlight is correct on first paint, with no JS, flicker or dependency on `setActive()`.
- It uses the same controller names the links already use, so the mapping is one-to-one.
- The comparison ignores case, because conventional routing keeps the URL's casing in `RouteData` (for example `/course/getallcourse` gives `"course"`).

**What each page will highlight:**
- Programs, College Goals, Courses, CLOs and PLOs each highlight their own item.
- `Home/Index`, `Home/Privacy` and `Error` highlight **nothing**. They have no sidebar entry, which is the correct state.

**What it does not touch:**
- The unused `setActive()` helper. Removing it would be cleanup outside U-02.
- The `.nav-item.active` CSS.

### U-03: remove the placeholder card

Delete `_Layout.cshtml` lines **473–478**, exactly this block:

```cshtml
        <div class="content-card">
            <p style="color: #64748b; line-height: 1.8;">
                This is the main content area. You can replace this with your actual content.
                The sidebar navigation is fully functional with hover effects and active states.
            </p>
        </div>
```

`@RenderBody()` (line 472) and `</main>` (line 479) stay. The `.content-card` CSS rule (lines 217–222) becomes unused. **It is left in place** to keep the change minimal and harmless; removing it is optional.

## 6. Files to be modified in the implementation phase

| File | Change | Size |
|---|---|---|
| `Views/Shared/_Layout.cshtml` | U-02: +3 lines in the top code block, and 5 `class` attributes edited. U-03: −6 lines | About 14 lines touched, in one file |

**No other files.** No controllers, views, CSS or JS files, configuration, migrations or database.

## 7. Risks and possible side effects

| Risk | Assessment and mitigation |
|---|---|
| Razor compile error (local function in a code block; `class="@…"` on an anchor tag helper) | Both are supported in ASP.NET Core 8 Razor views. **Mitigation:** `dotnet build` after the change, which compiles views |
| Route value missing or of an unexpected type | `?.ToString()` gives null, so `NavActive` returns `"nav-item"` (nothing highlighted). It cannot throw |
| Casing differences in URLs | Handled by `OrdinalIgnoreCase` |
| Error page (re-executed through `UseExceptionHandler("/Home/Error")`) | The route controller is `Home`, so nothing is highlighted. There is no crash path: the layout already renders on the Error page today |
| Pages with no sidebar entry (Home, Privacy, Error) lose the (wrong) PLOs highlight | Intended. Arguably correct, since they have no corresponding item |
| Layout or spacing after removing the card | The card only added a 32px-padded white box after the content. Removing it shortens pages slightly. `main-content` padding is unchanged. Pages whose content is short (Home, Privacy, Error) look emptier, which is expected |
| Mobile sidebar (`toggleSidebar`, overlay) | Unaffected. No change to those elements or scripts |
| Authorization and business logic | Unaffected. Sidebar links are already shown to every signed-in user, and the change affects only CSS classes |
| Login and Register | Unaffected (`Layout = null`) |
| Line endings and encoding | `_Layout.cshtml` uses UTF-8 with BOM and CRLF. The edit should preserve both, as earlier phases did, to avoid whole-file diffs |

## 8. Recommended implementation order

1. **U-03 first:** a pure deletion of 6 lines with no logic, so it carries the lowest risk.
2. **U-02:** the code-block addition plus the 5 class edits.
3. Run `dotnet build` and expect 0 errors and 0 warnings (the current baseline).
4. Do the manual browser check in §9.
5. Review the diff: one file only, no CRLF or BOM churn. Commit only after your approval, for example as a single commit "fix(ui): sidebar active state (U-02) and remove layout placeholder (U-03)", or as two commits if you prefer.
6. Update the tracker: change U-02 and U-03 from OPEN to FIXED, with the commit hash.

## 9. Manual browser verification checklist

Sign in as the existing Instructor (G-17). For each page, check the highlighted sidebar item and that the placeholder text is **absent**:

| # | Page | Expected highlighted item | Placeholder absent | Other checks |
|---|---|---|---|---|
| 1 | `/Program/GetProgram` | **Programs** only | ✓ | Table renders; the page ends after the table |
| 2 | `/CollegeGoal/GetAllCollage` | **College & Dept Goals** only | ✓ | Filter and table render |
| 3 | `/Course/GetAllCourse` | **Courses** only | ✓ | `TEST-OBE-C1` and `TEST-OBE-C2` listed |
| 4 | `/CourseGoal/GetCourseGoals` | **CLOs** only | ✓ | `TEST-CLO-01` shown; the C2 filter shows "No CLOs Found"; the Add CLO modal still opens and closes |
| 5 | `/ProgramGoal/GetProgramGoals` | **PLOs** only | ✓ | Table renders |
| 6 | `/Home/Index` | **None** | ✓ | "Welcome" content shown |
| 7 | `/Home/Error` (anonymous is fine) | **None** | ✓ | Error text shown |
| 8 | Mixed-case URL, e.g. `/course/getallcourse` | **Courses** | ✓ | Same as row 3 |
| 9 | Mobile width (DevTools device mode, under 768px) | The correct item is highlighted inside the slide-out menu; the menu opens and closes | ✓ | No layout break |
| 10 | Each page | — | — | **Browser console: no errors** |
| 11 | Logout from any page | — | — | It still redirects to Login (the logout form is unchanged) |

## 10. Confirmation

During this investigation:
- **No** application file was modified, renamed or deleted. **Only this report was created.**
- **No** SQL or EF command was run, and **no** database, migration or configuration change was made.
- **No** Git operation was performed.
- **No** package was installed, and no build or app run was performed.
- Only read-only file reads and `grep`/`find` searches were used.

**STOPPED.** Waiting for your review and explicit approval before implementing.
