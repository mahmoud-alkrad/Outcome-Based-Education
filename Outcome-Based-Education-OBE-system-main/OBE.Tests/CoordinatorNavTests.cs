using System.Net;
using System.Text.RegularExpressions;
using OBE.Models;
using OBE.Security;
using OBE.ViewComponents;

namespace OBE.Tests;

/// <summary>The coordinator's program groups in the sidebar. Runs on EF Core InMemory, through the real pages and layout.</summary>
public sealed class CoordinatorNavTests : IDisposable
{
    private const string HomeUrl = "/Home/Coordinator";
    private const string AccountUrl = "/CoordinatorAccount/Index";
    // The layout has its own stylesheet (_Layout.cshtml.css), so ASP.NET Core adds an attribute such as b-ujtsvpfeka to its elements.
    private const string Scope = "(?: b-[a-z0-9]+)?";
    private static int _next;
    private readonly TestApp _app = new();
    private readonly User _admin;

    public CoordinatorNavTests() => _admin = _app.AddUser(AppRoles.Admin);

    public void Dispose() => _app.Dispose();

    private static string CoursesUrl(int programId) => $"/CoordinatorProgram/Details/{programId}";
    private static string PlosUrl(int programId) => $"/CoordinatorPlo/Index/{programId}";

    // Seven digits, so no code is part of another one.
    private int AddProgram(string name = "Mine", bool? active = true) => _app.Db(db =>
    {
        var program = new OBE.Models.Program { Code = $"NV{Interlocked.Increment(ref _next):D7}", NameEn = name, NameAr = "برنامج " + name, IsActive = active };
        db.Programs.Add(program);
        db.SaveChanges();
        return program.Id;
    });

    private string Code(int programId) => _app.Db(db => db.Programs.Single(p => p.Id == programId).Code!);

    private void Assign(User user, int programId, bool ended = false) => _app.Db(db =>
    {
        db.ProgramCoordinators.Add(new ProgramCoordinator
        {
            UserId = user.Id, ProgramId = programId, CreatedByUserId = _admin.Id, CreatedAt = new DateTime(2026, 10, 1),
            EndedAt = ended ? new DateTime(2026, 11, 1) : null, EndedByUserId = ended ? _admin.Id : null
        });
        return db.SaveChanges();
    });

    private User Coordinator(params int[] programIds)
    {
        var user = _app.AddUser(AppRoles.ProgramCoordinator);
        foreach (var id in programIds) Assign(user, id);
        return user;
    }

    /// <summary>The navigation part of the sidebar of a page, as HTML.</summary>
    private static async Task<string> Nav(HttpClient client, string url, bool decode = true)
    {
        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        var nav = Regex.Match(html, "<nav" + Scope + " class=\"app-nav\"[\\s\\S]*?</nav>").Value;
        Assert.NotEmpty(nav);
        return decode ? WebUtility.HtmlDecode(nav) : nav;
    }

    private static IEnumerable<string> Links(string nav) =>
        Regex.Matches(nav, "<a [^>]*href=\"([^\"]+)\"").Select(m => m.Groups[1].Value);

    /// <summary>The item with this address has this label, inside the same link.</summary>
    private static void AssertItem(string nav, string url, string label) =>
        Assert.Matches($"<a [^>]*href=\"{Regex.Escape(url)}\"[^>]*>(?:(?!</a>)[\\s\\S])*<span{Scope}>{Regex.Escape(label)}</span>\\s*</a>", nav);

    /// <summary>The addresses of the items marked as the current page.</summary>
    private static IEnumerable<string> Current(string nav) =>
        Regex.Matches(nav, "<a [^>]*>").Select(m => m.Value).Where(a => a.Contains("aria-current=\"page\""))
            .Select(a => Regex.Match(a, "href=\"([^\"]+)\"").Groups[1].Value);

    private static string[] Expected(params int[] programIds) =>
        programIds.SelectMany(p => new[] { CoursesUrl(p), PlosUrl(p) }).Prepend(HomeUrl).Append(AccountUrl).ToArray();

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    public async Task Every_assigned_program_has_a_group_with_its_two_pages(int count)
    {
        var programs = Enumerable.Range(0, count).Select(_ => AddProgram()).ToArray();
        var client = _app.Browser(Coordinator(programs));
        foreach (var url in programs.Select(PlosUrl).Prepend(HomeUrl))
        {
            Assert.Equal(Expected(programs), Links(await Nav(client, url)));
        }
    }

    [Fact]
    public async Task With_more_than_three_programs_only_the_open_one_has_a_group()
    {
        var programs = Enumerable.Range(0, CoordinatorNavViewComponent.MaxGroups + 1).Select(_ => AddProgram()).ToArray();
        var client = _app.Browser(Coordinator(programs));

        Assert.Equal(new[] { HomeUrl, AccountUrl }, Links(await Nav(client, HomeUrl)));
        // The dashboard still leads to every program.
        var home = await (await client.GetAsync(HomeUrl)).Content.ReadAsStringAsync();
        Assert.All(programs, p => Assert.Contains($"href=\"{CoursesUrl(p)}\"", home));

        foreach (var open in new[] { programs[0], programs[^1] })
        {
            Assert.Equal(Expected(open), Links(await Nav(client, CoursesUrl(open))));
            Assert.Equal(Expected(open), Links(await Nav(client, PlosUrl(open))));
        }
    }

    [Fact]
    public async Task Exactly_one_item_is_current_and_it_belongs_to_the_open_program()
    {
        var (first, second) = (AddProgram(), AddProgram());
        var course = _app.AddCourse("Course").CourseId;
        _app.Db(db => { db.ProgramCourses.Add(new ProgramCourse { ProgramId = second, CourseId = course }); return db.SaveChanges(); });
        var client = _app.Browser(Coordinator(first, second));
        foreach (var (url, current) in new[]
        {
            (HomeUrl, HomeUrl),
            (CoursesUrl(first), CoursesUrl(first)),
            (CoursesUrl(second), CoursesUrl(second)),
            ($"/CoordinatorProgram/Course/{second}?courseId={course}", CoursesUrl(second)),
            (PlosUrl(second), PlosUrl(second))
        })
        {
            Assert.Equal(current, Assert.Single(Current(await Nav(client, url))));
        }
    }

    [Fact]
    public async Task Only_current_assignments_are_listed_and_an_ended_one_disappears_in_the_same_session()
    {
        var (mine, past, foreign, affiliation) = (AddProgram("Mine"), AddProgram("SECRET-PAST"), AddProgram("SECRET-FOREIGN"), AddProgram("SECRET-AFFILIATION"));
        var user = _app.AddUser(AppRoles.ProgramCoordinator, affiliation); // users.program_id gives nothing
        Assign(user, mine);
        Assign(user, past, ended: true);
        Coordinator(foreign);
        var client = _app.Browser(user);

        var nav = await Nav(client, CoursesUrl(mine));
        Assert.Equal(Expected(mine), Links(nav));
        Assert.DoesNotContain("SECRET", nav);
        foreach (var other in new[] { past, foreign, affiliation }) Assert.DoesNotContain(Code(other), nav);

        _app.Db(db =>
        {
            var row = db.ProgramCoordinators.Single(a => a.UserId == user.Id && a.ProgramId == mine);
            (row.EndedAt, row.EndedByUserId) = (DateTime.UtcNow, _admin.Id);
            return db.SaveChanges();
        });
        nav = await Nav(client, HomeUrl);
        Assert.Equal(new[] { HomeUrl, AccountUrl }, Links(nav));
        Assert.DoesNotContain(Code(mine), nav);
        // The links were never the protection: the pages refuse too.
        foreach (var url in new[] { CoursesUrl(mine), PlosUrl(mine) }) Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(url)).StatusCode);
    }

    [Theory]
    [InlineData(false, "Dashboard", "Courses and CLOs", "Program outcomes (PLOs)", "Active", "Inactive", "inactive, view only")]
    [InlineData(true, "لوحة المعلومات", "المقررات ومخرجاتها (CLOs)", "مخرجات البرنامج (PLOs)", "نشط", "غير نشط", "غير نشط، للعرض فقط")]
    public async Task Group_shows_code_and_status_and_each_link_names_its_program(
        bool arabic, string dashboard, string courses, string plos, string active, string inactive, string viewOnly)
    {
        var (open, closed, unknown) = (AddProgram("Open program"), AddProgram("Closed program", false), AddProgram("Unknown program", null));
        var nav = await Nav(_app.Browser(Coordinator(open, closed, unknown), arabic), HomeUrl);
        AssertItem(nav, HomeUrl, dashboard);
        foreach (var (program, name, isActive) in new[] { (open, "Open program", true), (closed, "Closed program", false), (unknown, "Unknown program", false) })
        {
            var code = Code(program);
            var group = Regex.Match(nav, $"<div class=\"app-nav__program\" role=\"group\" aria-labelledby=\"nav-program-{program}\">[\\s\\S]*?</a>[\\s\\S]*?</a>").Value;
            // The heading names the group, so it must be there and must not be hidden from screen readers.
            var heading = Regex.Match(group, $"<div [^>]*id=\"nav-program-{program}\"[^>]*>").Value;
            Assert.NotEmpty(heading);
            Assert.DoesNotContain("aria-hidden", heading);
            var localName = (arabic ? "برنامج " : "") + name;
            Assert.Contains($"<span class=\"app-nav__program-name\">{localName}</span>", group);
            Assert.Contains($"<span class=\"app-nav__program-code\" dir=\"ltr\">{code}</span>", group);
            Assert.Contains($"data-rail-tip=\"{code} — {localName} · {(isActive ? active : inactive)}\"", heading);
            Assert.Contains($"<span>{(isActive ? active : inactive)}</span>", group);
            Assert.Equal(!isActive, group.Contains("#i-lock"));
            foreach (var label in new[] { courses, plos })
            {
                Assert.Contains($"<span>{label}<span class=\"ui-visually-hidden\"> · {code}</span></span>", group);
                Assert.Contains($"data-rail-tip=\"{(isActive ? code : $"{code} ({viewOnly})")} · {label}\"", group);
            }
        }
    }

    [Fact]
    public async Task Program_text_is_encoded()
    {
        const string attack = "<img src=x onerror=alert(1)>\"'";
        var program = AddProgram(attack);
        var nav = await Nav(_app.Browser(Coordinator(program)), HomeUrl, decode: false);
        Assert.Contains("&lt;img src=x", nav);
        Assert.DoesNotContain("<img", nav);
        Assert.DoesNotContain("alert(1)>", nav);
    }

    [Theory]
    [InlineData(AppRoles.Admin, "/Home/Index", "Dashboard")]
    [InlineData(AppRoles.Instructor, "/Home/Index", "Dashboard")]
    [InlineData(AppRoles.Student, "/Home/Student", "Home")]
    public async Task Other_roles_see_no_coordinator_item(string role, string home, string label)
    {
        var program = AddProgram("SECRET");
        var user = _app.AddUser(role, program);
        Assign(user, program); // even with an assignment row
        var nav = await Nav(_app.Browser(user), home);
        AssertItem(nav, home, label);
        foreach (var text in new[] { "app-nav__program", "/CoordinatorProgram/", "/CoordinatorPlo/", "SECRET" }) Assert.DoesNotContain(text, nav);
    }

    [Fact]
    public async Task Error_page_does_not_read_the_programs()
    {
        var program = AddProgram();
        Assert.Equal(new[] { HomeUrl, AccountUrl }, Links(await Nav(_app.Browser(Coordinator(program)), "/Home/Error")));
    }
}
