using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.EntityFrameworkCore;
using OBE.Controllers;
using OBE.Models;
using OBE.Security;
using OBE.UI;
using static OBE.Tests.TestApp;

namespace OBE.Tests;

/// <summary>
/// The coordinator's workspace for one program (D-1). Runs on EF Core InMemory; only the last test looks at the SQL Server
/// statements, without a connection.
/// </summary>
public sealed class CoordinatorProgramTests : IDisposable
{
    private readonly TestApp _app = new();
    private readonly User _admin;
    private static int _next;

    public CoordinatorProgramTests() => _admin = _app.AddUser(AppRoles.Admin);

    public void Dispose() => _app.Dispose();

    private static string ProgramUrl(int programId) => $"/CoordinatorProgram/Details/{programId}";
    private static string CourseUrl(int programId, int courseId) => $"/CoordinatorProgram/Course/{programId}?courseId={courseId}";

    private int AddProgram(string name, bool? active = true) => _app.Db(db =>
    {
        var program = new OBE.Models.Program { Code = "WP" + Interlocked.Increment(ref _next), NameEn = name, NameAr = "برنامج " + name, IsActive = active };
        db.Programs.Add(program);
        db.SaveChanges();
        return program.Id;
    });

    private User Coordinator(params int[] programIds)
    {
        var user = _app.AddUser(AppRoles.ProgramCoordinator);
        foreach (var id in programIds) Assign(user, id);
        return user;
    }

    private void Assign(User user, int programId, bool ended = false) => _app.Db(db =>
    {
        db.ProgramCoordinators.Add(new ProgramCoordinator
        {
            UserId = user.Id, ProgramId = programId, CreatedByUserId = _admin.Id, CreatedAt = new DateTime(2026, 10, 1),
            EndedAt = ended ? new DateTime(2026, 11, 1) : null, EndedByUserId = ended ? _admin.Id : null
        });
        return db.SaveChanges();
    });

    /// <summary>A course with one CLO ("Existing outcome of ..."), linked to the given programs.</summary>
    private int AddCourse(string name, params int[] programIds)
    {
        var id = _app.AddCourse(name).CourseId;
        _app.Db(db =>
        {
            db.ProgramCourses.AddRange(programIds.Select(p => new ProgramCourse { ProgramId = p, CourseId = id }));
            return db.SaveChanges();
        });
        return id;
    }

    private static async Task<string> Page(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
    }

    private static async Task AssertRefused(HttpClient client, string url, params string[] secrets)
    {
        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.All(secrets, s => Assert.DoesNotContain(s, body));
    }

    [Fact]
    public async Task Card_opens_the_program()
    {
        var program = AddProgram("Mine");
        var client = _app.Browser(Coordinator(program));
        var card = Regex.Match(await Page(client, "/Home/Coordinator"), "<article[^>]*>[\\s\\S]*?</article>").Value;
        Assert.Contains("Mine", card);
        var links = Regex.Matches(card, "<a [^>]*href=\"([^\"]+)\"").Select(m => m.Groups[1].Value).ToArray();
        Assert.Equal(new[] { $"/CoordinatorPlo/Index/{program}", ProgramUrl(program) }, links);
        foreach (var link in links) await Page(client, link);
    }

    [Theory]
    [InlineData(false, true, "Mine", "Active", "Program courses (2)", "ltr")]
    [InlineData(false, false, "Mine", "Inactive", "Program courses (2)", "ltr")]
    [InlineData(true, true, "برنامج Mine", "نشط", "مقررات البرنامج (2)", "rtl")]
    [InlineData(true, null, "برنامج Mine", "غير نشط", "مقررات البرنامج (2)", "rtl")]
    public async Task Program_page_shows_name_code_status_and_its_own_courses(bool arabic, bool? active, string name, string status, string title, string dir)
    {
        var (mine, other) = (AddProgram("Mine", active), AddProgram("OTHER-PROGRAM"));
        AddCourse("Own course", mine);
        AddCourse("Second course", mine);
        AddCourse("FOREIGN-COURSE", other);
        AddCourse("UNLINKED-COURSE");

        var page = await Page(_app.Browser(Coordinator(mine), arabic), ProgramUrl(mine));
        Assert.Contains($"dir=\"{dir}\"", page);
        Assert.Contains($"<bdi>{name}</bdi>", page);
        Assert.Contains($">{_app.Db(db => db.Programs.Single(p => p.Id == mine).Code)}<", page);
        Assert.Equal(status, Regex.Match(page, "ui-badge[^>]*>([^<]*)<").Groups[1].Value);
        Assert.Contains(title, page);
        Assert.Equal(2, Regex.Matches(page, "href=\"/CoordinatorProgram/Course/").Count);
        Assert.DoesNotContain("OTHER-PROGRAM", page);
        Assert.DoesNotContain("FOREIGN-COURSE", page);
        Assert.DoesNotContain("UNLINKED-COURSE", page);
    }

    [Fact]
    public async Task Shared_course_appears_once_in_each_linked_program_and_names_no_other_program()
    {
        var (first, second) = (AddProgram("FIRST-PROGRAM"), AddProgram("SECOND-PROGRAM"));
        var shared = AddCourse("Shared course", first, second);
        // The old column must neither add the course a second time nor give access to it (IP16-D1).
        var legacy = AddCourse("Legacy course", first);
        var legacyOnly = AddCourse("LEGACY-ONLY-COURSE");
        _app.Db(db =>
        {
            db.Courses.Single(c => c.Id == legacy).ProgramId = first;
            db.Courses.Single(c => c.Id == legacyOnly).ProgramId = first;
            var plo = new ProgramGoal { ProgramId = second, Code = "SECRET-PLO", TitleEn = "SECRET-PLO", TitleAr = "سري" };
            db.ProgramGoalCourseGoals.Add(new ProgramGoalCourseGoal { ProgramGoal = plo, CourseGoalId = db.CourseGoals.Single(g => g.CourseId == shared).Id, CorrelationLevel = "H" });
            return db.SaveChanges();
        });

        foreach (var (mine, other, count) in new[] { (first, "SECOND-PROGRAM", 2), (second, "FIRST-PROGRAM", 1) })
        {
            var client = _app.Browser(Coordinator(mine));
            var list = await Page(client, ProgramUrl(mine));
            Assert.Single(Regex.Matches(list, $"href=\"{Regex.Escape(CourseUrl(mine, shared))}\""));
            Assert.Equal(count, Regex.Matches(list, "href=\"/CoordinatorProgram/Course/").Count);
            var course = await Page(client, CourseUrl(mine, shared));
            Assert.Contains("Existing outcome of Shared course", course);
            foreach (var page in new[] { list, course })
            {
                Assert.DoesNotContain(other, page);
                Assert.DoesNotContain("SECRET-PLO", page);
                Assert.DoesNotContain("LEGACY-ONLY-COURSE", page);
            }
        }
        await AssertRefused(_app.Browser(Coordinator(first)), CourseUrl(first, legacyOnly), "LEGACY-ONLY-COURSE");
    }

    [Fact]
    public async Task Changing_the_program_or_the_course_in_the_address_reaches_nothing()
    {
        var (mine, foreign, past, affiliation) = (AddProgram("Mine"), AddProgram("SECRET-A"), AddProgram("SECRET-B"), AddProgram("SECRET-C"));
        var own = AddCourse("Own course", mine);
        var courses = new[] { foreign, past, affiliation }.ToDictionary(p => p, p => AddCourse("SECRET-COURSE", p));
        var user = _app.AddUser(AppRoles.ProgramCoordinator, affiliation);
        Assign(user, mine);
        Assign(user, past, ended: true);
        Coordinator(foreign);
        var client = _app.Browser(user);

        foreach (var (program, course) in courses)
        {
            await AssertRefused(client, ProgramUrl(program), "SECRET");
            await AssertRefused(client, CourseUrl(program, course), "SECRET");
            await AssertRefused(client, CourseUrl(mine, course), "SECRET");   // own program, foreign course
            await AssertRefused(client, CourseUrl(program, own), "SECRET");   // foreign program, own course
            await AssertRefused(client, ProgramUrl(program) + $"?id={mine}&programId={mine}", "SECRET"); // the query does not replace the route
        }
        // A program or course that does not exist gets the same answer.
        foreach (var url in new[] { ProgramUrl(999999), ProgramUrl(0), ProgramUrl(-1), "/CoordinatorProgram/Details", "/CoordinatorProgram/Details/x", CourseUrl(mine, 999999), $"/CoordinatorProgram/Course/{mine}" })
        {
            await AssertRefused(client, url);
        }
        await Page(client, CourseUrl(mine, own));
    }

    [Fact]
    public async Task Two_coordinators_see_only_their_own_program()
    {
        var (a, b) = (AddProgram("ALPHA"), AddProgram("BETA"));
        AddCourse("ALPHA-COURSE", a);
        AddCourse("BETA-COURSE", b);
        foreach (var (mine, other, name, secret) in new[] { (a, b, "ALPHA", "BETA"), (b, a, "BETA", "ALPHA") })
        {
            var client = _app.Browser(Coordinator(mine));
            var page = await Page(client, ProgramUrl(mine));
            Assert.Contains(name + "-COURSE", page);
            Assert.DoesNotContain(secret, page);
            await AssertRefused(client, ProgramUrl(other), secret);
        }
    }

    [Fact]
    public async Task Ending_the_assignment_closes_the_program_in_the_same_session()
    {
        var program = AddProgram("Mine");
        var course = AddCourse("Own course", program);
        var user = Coordinator(program);
        var client = _app.Browser(user);
        await Page(client, ProgramUrl(program));
        await Page(client, CourseUrl(program, course));

        _app.Db(db =>
        {
            var row = db.ProgramCoordinators.Single(x => x.UserId == user.Id);
            (row.EndedAt, row.EndedByUserId) = (DateTime.UtcNow, _admin.Id);
            return db.SaveChanges();
        });
        await AssertRefused(client, ProgramUrl(program), "Own course");
        await AssertRefused(client, CourseUrl(program, course), "Own course");
        await Page(client, "/Home/Coordinator"); // still signed in
    }

    [Theory]
    [InlineData(AppRoles.Admin)]
    [InlineData(AppRoles.Instructor)]
    [InlineData(AppRoles.Student)]
    public async Task Other_roles_are_refused(string role)
    {
        var program = AddProgram("SECRET");
        var course = AddCourse("SECRET", program);
        var user = _app.AddUser(role, program);
        Assign(user, program); // even with an assignment row
        var client = _app.Browser(user);
        await AssertRefused(client, ProgramUrl(program), "SECRET");
        await AssertRefused(client, CourseUrl(program, course), "SECRET");
    }

    [Fact]
    public async Task Anonymous_visitor_is_sent_to_sign_in()
    {
        var program = AddProgram("SECRET");
        foreach (var url in new[] { ProgramUrl(program), CourseUrl(program, 1) })
        {
            var response = await _app.Browser().GetAsync(url);
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Contains("/User/Login", response.Headers.Location!.ToString());
        }
    }

    [Theory]
    [InlineData(false, "No courses are linked to this program yet", "No learning outcomes have been added to this course yet", "Back to the program")]
    [InlineData(true, "لا توجد مقررات مرتبطة بهذا البرنامج بعد", "لم تُضَف مخرجات تعلم لهذا المقرر بعد", "العودة إلى البرنامج")]
    public async Task Empty_program_and_course_without_clos_say_so(bool arabic, string noCourses, string noClos, string back)
    {
        var (empty, program) = (AddProgram("Empty"), AddProgram("Mine"));
        var course = AddCourse("Own course", program);
        _app.Db(db => { db.CourseGoals.RemoveRange(db.CourseGoals.Where(g => g.CourseId == course)); return db.SaveChanges(); });
        var client = _app.Browser(Coordinator(empty, program), arabic);
        Assert.Contains(noCourses, await Page(client, ProgramUrl(empty)));
        var page = await Page(client, CourseUrl(program, course));
        Assert.Contains(noClos, page);
        Assert.Contains(back, page);
    }

    [Fact]
    public async Task Course_page_shows_every_clo_encoded_and_offers_no_change()
    {
        var program = AddProgram("Mine");
        var course = AddCourse("Own course", program);
        _app.Db(db =>
        {
            db.CourseGoals.Add(new CourseGoal { CourseId = course, Code = "CLO2", DescriptionEn = "<script>alert(1)</script>", DescriptionAr = "وصف ثانٍ" });
            return db.SaveChanges();
        });
        var client = _app.Browser(Coordinator(program));
        var raw = await (await client.GetAsync(CourseUrl(program, course))).Content.ReadAsStringAsync();
        Assert.DoesNotContain("<script>alert(1)", raw);
        var page = WebUtility.HtmlDecode(raw);
        foreach (var text in new[] { "CLO1", "Existing outcome of Own course", "CLO2", "وصف ثانٍ" }) Assert.Contains(text, page);
        foreach (var content in new[] { page, await Page(client, ProgramUrl(program)) })
        {
            Assert.DoesNotContain("/CourseGoal/", content);
            Assert.DoesNotContain("/Course/", content.Replace("/CoordinatorProgram/Course/", ""));
        }
    }

    [Fact]
    public async Task Controller_has_only_get_actions_and_the_change_endpoints_stay_closed()
    {
        var actions = typeof(CoordinatorProgramController).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
        Assert.Equal(new[] { "Course", "Details" }, actions.Select(a => a.Name).OrderBy(n => n));
        Assert.All(actions, a => Assert.Equal(new[] { "GET" }, a.GetCustomAttributes<HttpMethodAttribute>().SelectMany(h => h.HttpMethods)));

        var program = AddProgram("Mine");
        var course = AddCourse("Own course", program);
        var clo = _app.Db(db => db.CourseGoals.Single(g => g.CourseId == course).Id);
        var (client, _) = await _app.SignInAsync(Coordinator(program));
        foreach (var url in new[] { "/CourseGoal/DeleteCourseGoal", "/CourseGoal/UpdateCourseGoal", "/Course/DeleteCourse", "/ProgramGoal/CreateProgramGoal" })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync(url, Form(("id", clo)))).StatusCode);
        }
        foreach (var url in new[] { "/Program/GetProgram", "/Course/GetAllCourse", "/CourseGoal/GetCourseGoals", "/ProgramGoal/GetProgramGoals", "/OutcomeMap/Index" })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(url)).StatusCode);
        }
        Assert.Equal(1, _app.Db(db => db.CourseGoals.Count(g => g.CourseId == course)));
    }

    /// <summary>InMemory runs queries that SQL Server cannot, so the statements are generated for SQL Server (nothing is sent).</summary>
    [Fact]
    public void Queries_translate_to_sql_server_and_read_no_plo_or_mapping_table()
    {
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(UnusableConnection).Options);
        var program = db.Programs.Where(p => p.Id == 1);
        foreach (var sql in new[] { CoordinatorQueries.Workspace(program).ToQueryString(), CoordinatorQueries.CourseOutcomes(program, 1).ToQueryString() })
        {
            Assert.Contains("[program_courses]", sql);
            Assert.Contains("[course_goals]", sql);
            Assert.DoesNotContain("program_goal", sql);
        }
    }
}
