using System.Net;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using OBE.Models;
using OBE.Security;
using OBE.Services;
using OBE.UI;

namespace OBE.Tests;

/// <summary>
/// The coordinator's dashboard: counts, links, "Needs attention" and program isolation. Runs on EF Core InMemory; only the
/// last test looks at the SQL Server statement, without a connection.
/// </summary>
public sealed class CoordinatorDashboardTests : IDisposable
{
    private const string Url = "/Home/Coordinator";
    private const string NoGaps = "No gaps were found in the associated outcomes or courses.";
    private const string NoGapsAr = "لم يُعثر على نقص في المخرجات أو المقررات المرتبطة.";
    private const string ViewOnly = "This program is inactive. View only.";
    private const string ViewOnlyAr = "هذا البرنامج غير نشط. للعرض فقط.";
    private static int _next;
    private readonly TestApp _app = new();
    private readonly User _admin;

    public CoordinatorDashboardTests() => _admin = _app.AddUser(AppRoles.Admin);

    public void Dispose() => _app.Dispose();

    private static string CoursesUrl(int programId) => $"/CoordinatorProgram/Details/{programId}";
    private static string PlosUrl(int programId) => $"/CoordinatorPlo/Index/{programId}";

    // Seven digits, so no code is part of another one.
    private int AddProgram(string name = "Mine", bool? active = true, int plos = 0) => _app.Db(db =>
    {
        var program = new OBE.Models.Program { Code = $"DB{Interlocked.Increment(ref _next):D7}", NameEn = name, NameAr = "برنامج " + name, IsActive = active };
        for (var i = 1; i <= plos; i++) program.ProgramGoals.Add(new ProgramGoal { Code = "PLO" + i, TitleEn = "Outcome", TitleAr = "مخرج" });
        db.Programs.Add(program);
        db.SaveChanges();
        return program.Id;
    });

    private string Code(int programId) => _app.Db(db => db.Programs.Single(p => p.Id == programId).Code!);

    /// <summary>A course with this many CLOs, linked to the given programs.</summary>
    private int AddCourse(int clos, params int[] programIds) => _app.Db(db =>
    {
        var course = new Course { Code = "DC" + Interlocked.Increment(ref _next), NameEn = "Course", NameAr = "مقرر" };
        for (var i = 1; i <= clos; i++) course.CourseGoals.Add(new CourseGoal { Code = "CLO" + i, DescriptionEn = "Outcome", DescriptionAr = "مخرج" });
        db.Courses.Add(course);
        db.SaveChanges();
        db.ProgramCourses.AddRange(programIds.Select(p => new ProgramCourse { ProgramId = p, CourseId = course.Id }));
        db.SaveChanges();
        return course.Id;
    });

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

    /// <summary>The page below its title, without the sidebar.</summary>
    private static async Task<string> Content(HttpClient client, string url = Url, bool decode = true)
    {
        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var content = Regex.Match(await response.Content.ReadAsStringAsync(), "</h1>[\\s\\S]*?</main>").Value;
        Assert.NotEmpty(content);
        return decode ? WebUtility.HtmlDecode(content) : content;
    }

    private static string[] Cards(string content) =>
        Regex.Matches(content, "<article[^>]*>[\\s\\S]*?</article>").Select(m => m.Value).ToArray();

    private static string Card(string content, int programId) =>
        Assert.Single(Cards(content), c => c.Contains($"id=\"program-{programId}\""));

    /// <summary>The three figures of a card: PLOs, courses, courses with CLOs.</summary>
    private static string[] Figures(string card) =>
        Regex.Matches(card, "<dd>([^<]*)</dd>").Select(m => m.Groups[1].Value).ToArray();

    private static string[] Links(string html) =>
        Regex.Matches(html, "<a [^>]*href=\"([^\"]+)\"").Select(m => m.Groups[1].Value).ToArray();

    private static string Attention(string content) =>
        Regex.Match(content, "<section[^>]*aria-labelledby=\"attention-title\"[\\s\\S]*?</section>").Value;

    /// <summary>Each item of "Needs attention": its text and its links.</summary>
    private static (string Text, string[] Links)[] Items(string content) =>
        Regex.Matches(Attention(content), "<li>[\\s\\S]*?</li>")
            .Select(m => (Regex.Replace(Regex.Match(m.Value, "ui-stack-list__main\">([\\s\\S]*?)</div>").Groups[1].Value, "<[^>]*>", ""), Links(m.Value)))
            .ToArray();

    [Fact]
    public async Task Cards_show_the_current_counts_of_each_program()
    {
        var (full, empty) = (AddProgram(plos: 3), AddProgram());
        AddCourse(4, full);
        AddCourse(1, full);
        AddCourse(0, full);
        var client = _app.Browser(Coordinator(full, empty));

        var content = await Content(client);
        Assert.Equal(new[] { "3", "3", "2 of 3" }, Figures(Card(content, full)));
        Assert.Equal(new[] { "0", "0", "0 of 0" }, Figures(Card(content, empty)));

        // Nothing is stored: a new CLO and PLO show on the next request.
        AddCourse(1, empty);
        _app.Db(db => { db.ProgramGoals.Add(new ProgramGoal { ProgramId = empty, Code = "PLO1", TitleEn = "New" }); return db.SaveChanges(); });
        Assert.Equal(new[] { "1", "1", "1 of 1" }, Figures(Card(await Content(client), empty)));
    }

    [Fact]
    public async Task A_shared_course_counts_once_in_each_program_and_names_no_other_program()
    {
        var (first, second, foreign) = (AddProgram(), AddProgram(), AddProgram("Secret"));
        AddCourse(2, first, second, foreign);
        var content = await Content(_app.Browser(Coordinator(first, second)));

        Assert.Equal(new[] { "0", "1", "1 of 1" }, Figures(Card(content, first)));
        Assert.Equal(new[] { "0", "1", "1 of 1" }, Figures(Card(content, second)));
        Assert.DoesNotContain("Secret", content);
        Assert.DoesNotContain(Code(foreign), content);
    }

    [Fact]
    public async Task Course_program_field_alone_does_not_link_a_course()
    {
        var program = AddProgram();
        var course = AddCourse(1);
        _app.Db(db => { db.Courses.Single(c => c.Id == course).ProgramId = program; return db.SaveChanges(); });
        Assert.Equal(new[] { "0", "0", "0 of 0" }, Figures(Card(await Content(_app.Browser(Coordinator(program))), program)));
    }

    [Fact]
    public async Task Only_programs_with_an_assignment_in_force_appear()
    {
        var (mine, past, foreign, affiliation) = (AddProgram(), AddProgram("Past"), AddProgram("Foreign"), AddProgram("Affiliation"));
        foreach (var p in new[] { past, foreign, affiliation }) AddCourse(0, p);
        var user = _app.AddUser(AppRoles.ProgramCoordinator, affiliation);
        Assign(user, mine);
        Assign(user, past, ended: true);
        Assign(Coordinator(), foreign);
        var client = _app.Browser(user);

        // Ids in the address change nothing.
        foreach (var url in new[] { Url, $"{Url}/{foreign}", $"{Url}?id={foreign}&programId={foreign}&userId={_admin.Id}" })
        {
            var content = await Content(client, url);
            Card(content, mine);
            Assert.Single(Cards(content));
            Assert.Equal(2, Items(content).Length); // no PLOs and no courses, both of the assigned program
            foreach (var other in new[] { past, foreign, affiliation })
            {
                Assert.DoesNotContain(Code(other), content);
                Assert.DoesNotContain(CoursesUrl(other) + "\"", content);
                Assert.DoesNotContain(PlosUrl(other) + "\"", content);
            }
        }
    }

    [Fact]
    public async Task An_ended_assignment_disappears_in_the_same_session()
    {
        var (kept, ended) = (AddProgram(plos: 1), AddProgram());
        AddCourse(1, kept);
        var user = Coordinator(kept, ended);
        var client = _app.Browser(user);
        Assert.Contains(Code(ended), Attention(await Content(client)));

        _app.Db(db =>
        {
            var row = db.ProgramCoordinators.Single(x => x.UserId == user.Id && x.ProgramId == ended);
            (row.EndedAt, row.EndedByUserId) = (DateTime.UtcNow, _admin.Id);
            return db.SaveChanges();
        });
        var content = await Content(client);
        Card(content, kept);
        Assert.DoesNotContain(Code(ended), content);
        Assert.Contains(NoGaps, Attention(content));
    }

    [Theory]
    [InlineData(false, "Manage PLOs", "View PLOs", ViewOnly)]
    [InlineData(true, "إدارة مخرجات البرنامج", "عرض مخرجات البرنامج", ViewOnlyAr)]
    public async Task Inactive_programs_are_view_only_and_ask_for_nothing(bool arabic, string manage, string view, string note)
    {
        // Only IsActive == true is active, so an unknown status is inactive too.
        var (open, closed, unknown) = (AddProgram(), AddProgram(active: false), AddProgram(active: null));
        AddCourse(0, closed);
        var content = await Content(_app.Browser(Coordinator(open, closed, unknown), arabic));

        var card = Card(content, open);
        Assert.Contains($"<span>{manage}</span>", card);
        Assert.DoesNotContain(note, card);
        foreach (var program in new[] { closed, unknown })
        {
            card = Card(content, program);
            Assert.Contains($"<span>{view}</span>", card);
            Assert.DoesNotContain(manage, card);
            Assert.Contains(note, card);
            Assert.Equal(new[] { PlosUrl(program), CoursesUrl(program) }, Links(card));
            Assert.DoesNotContain(Code(program), Attention(content));
        }
        Assert.Contains(Code(open), Attention(content));
    }

    [Fact]
    public async Task With_only_inactive_programs_there_is_no_attention_section()
    {
        var program = AddProgram(active: false);
        var content = await Content(_app.Browser(Coordinator(program)));
        Card(content, program);
        Assert.Empty(Attention(content));
        Assert.DoesNotContain(NoGaps, content);
    }

    [Theory]
    [InlineData(false, "no PLOs have been added yet.", "courses without CLOs: 2.", "no courses are linked yet.", NoGaps)]
    [InlineData(true, "لم تُضَف مخرجات للبرنامج بعد.", "مقررات بلا مخرجات (CLOs): 2.", "لا توجد مقررات مرتبطة بعد.", NoGapsAr)]
    public async Task Attention_lists_each_gap_and_nothing_else(bool arabic, string noPlos, string noClos, string noCourses, string none)
    {
        // Every program has exactly one gap, except the last, which has none.
        var (a, b, c, ok) = (AddProgram(), AddProgram(plos: 1), AddProgram(plos: 1), AddProgram(plos: 1));
        AddCourse(1, a, ok);
        AddCourse(0, b);
        AddCourse(0, b);
        AddCourse(1, b);

        var content = await Content(_app.Browser(Coordinator(a, b, c, ok), arabic));
        var items = Items(content);
        Assert.Equal(3, items.Length);
        Assert.StartsWith($"{Code(a)}: {noPlos}", items[0].Text);
        Assert.Equal(new[] { PlosUrl(a) }, items[0].Links);
        Assert.StartsWith($"{Code(b)}: {noClos}", items[1].Text);
        Assert.Equal(new[] { CoursesUrl(b) }, items[1].Links);
        Assert.StartsWith($"{Code(c)}: {noCourses}", items[2].Text);
        Assert.Empty(items[2].Links);
        Assert.DoesNotContain(none, content);

        content = await Content(_app.Browser(Coordinator(ok), arabic));
        Assert.Empty(Items(content));
        Assert.Contains(none, Attention(content));
    }

    [Theory]
    [InlineData(false, "Dashboard", "My programs", "Needs attention", "ltr")]
    [InlineData(true, "لوحة المعلومات", "برامجي", "ما يحتاج إلى انتباه", "rtl")]
    public async Task Page_follows_the_language_and_every_link_opens(bool arabic, string title, string programs, string attention, string direction)
    {
        var ids = new[] { AddProgram(), AddProgram(active: false), AddProgram(), AddProgram() };
        AddCourse(0, ids);
        var client = _app.Browser(Coordinator(ids), arabic);
        var html = WebUtility.HtmlDecode(await (await client.GetAsync(Url)).Content.ReadAsStringAsync());
        Assert.Matches($"<html[^>]*dir=\"{direction}\"", html);
        Assert.Matches($"<h1[^>]*>{title}</h1>", html);

        var content = await Content(client);
        Assert.Contains($">{programs}</h2>", content);
        Assert.Contains($">{attention}</h2>", content);
        Assert.Equal(ids.Length, Cards(content).Length);
        // Counts only: no percentage or progress bar.
        Assert.All(Cards(content).Append(Attention(content)), part =>
        {
            Assert.DoesNotContain("%", part);
            Assert.DoesNotContain("progress", part);
            Assert.DoesNotContain("meter", part);
        });
        foreach (var link in Cards(content).Append(Attention(content)).SelectMany(Links).Distinct())
        {
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(link)).StatusCode);
        }
    }

    [Fact]
    public async Task Names_and_codes_are_encoded()
    {
        const string attack = "<img src=x onerror=alert(1)>\"'";
        var program = AddProgram(attack);
        _app.Db(db => { db.Programs.Single(p => p.Id == program).Code = attack; return db.SaveChanges(); });
        var content = await Content(_app.Browser(Coordinator(program)), decode: false);
        Assert.DoesNotContain("<img", content);
        // Card: name, code and two button labels. Attention: two items, one of them with a button label.
        Assert.Equal(7, Regex.Matches(content, "&lt;img src=x onerror=alert\\(1\\)&gt;&quot;&#x27;").Count);
    }

    [Theory]
    [InlineData(AppRoles.Admin)]
    [InlineData(AppRoles.Instructor)]
    [InlineData(AppRoles.Student)]
    public async Task Other_roles_are_refused_even_with_an_assignment_on_record(string role)
    {
        var program = AddProgram("Secret");
        var user = _app.AddUser(role, program);
        Assign(user, program);
        var response = await _app.Browser(user).GetAsync(Url);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.DoesNotContain("Secret", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Anonymous_visitors_are_sent_to_sign_in()
    {
        var response = await _app.Browser().GetAsync(Url);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/User/Login", response.Headers.Location!.ToString());
    }

    /// <summary>InMemory runs queries that SQL Server cannot, so the statement is generated for SQL Server (nothing is sent).</summary>
    [Fact]
    public void Query_translates_to_sql_server_within_the_assignments()
    {
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(TestApp.UnusableConnection).Options);
        var user = new ClaimsPrincipal(new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, "1"), new Claim(ClaimTypes.Role, AppRoles.ProgramCoordinator)
        }, "test"));
        var sql = CoordinatorQueries.Dashboard(ProgramCoordinatorScope.ProgramsFor(db, user)).ToQueryString();
        foreach (var table in new[] { "[program_coordinators]", "[program_goals]", "[program_courses]", "[course_goals]" }) Assert.Contains(table, sql);
        foreach (var table in new[] { "[users]", "[program_goal_course_goal]" }) Assert.DoesNotContain(table, sql);
    }
}
