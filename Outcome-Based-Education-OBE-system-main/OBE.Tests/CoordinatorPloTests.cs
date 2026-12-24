using System.Net;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.EntityFrameworkCore;
using OBE.Controllers;
using OBE.Models;
using OBE.Security;
using OBE.UI;
using OBE.Validation;
using static OBE.Tests.TestApp;

namespace OBE.Tests;

/// <summary>
/// The coordinator's PLO page (D-2): who reaches which PLOs, and that the shared rules apply. Runs on EF Core InMemory, which
/// has no locks, foreign keys, unique indexes or collation, so nothing here is evidence about those.
/// </summary>
public sealed class CoordinatorPloTests : IDisposable
{
    private const string InactiveMessage =
        "This program is inactive, so its program goals (PLOs) cannot be changed. Nothing was saved. / " +
        "هذا البرنامج غير نشط، فلا يمكن تغيير أهدافه (PLOs). لم يُحفظ أي شيء.";
    private static readonly DateTime Seeded = new(2026, 10, 1, 8, 0, 0, DateTimeKind.Utc);
    private static int _next;
    private readonly TestApp _app = new();
    private readonly User _admin;

    public CoordinatorPloTests() => _admin = _app.AddUser(AppRoles.Admin);

    public void Dispose() => _app.Dispose();

    private static string PageUrl(int programId) => $"/CoordinatorPlo/Index/{programId}";
    private static string CreateUrl(int programId) => $"/CoordinatorPlo/Create/{programId}";
    private const string EditUrl = "/CoordinatorPlo/Edit";
    private const string DeleteUrl = "/CoordinatorPlo/Delete";

    private int AddProgram(string name = "Mine", bool? active = true) => _app.Db(db =>
    {
        var program = new OBE.Models.Program { Code = "CP" + Interlocked.Increment(ref _next), NameEn = name, NameAr = "برنامج " + name, IsActive = active };
        db.Programs.Add(program);
        db.SaveChanges();
        return program.Id;
    });

    private int AddPlo(int? programId, string code = "PLO1", string title = "Old title") => _app.Db(db =>
    {
        var plo = new ProgramGoal
        {
            ProgramId = programId, Code = code, TitleEn = title, TitleAr = "عنوان " + title, DescriptionEn = "Text", DescriptionAr = "وصف",
            CreatedAt = Seeded, UpdatedAt = Seeded
        };
        db.ProgramGoals.Add(plo);
        db.SaveChanges();
        return plo.Id;
    });

    private void Assign(User user, int programId, bool ended = false) => _app.Db(db =>
    {
        db.ProgramCoordinators.Add(new ProgramCoordinator
        {
            UserId = user.Id, ProgramId = programId, CreatedByUserId = _admin.Id, CreatedAt = Seeded,
            EndedAt = ended ? Seeded.AddDays(1) : null, EndedByUserId = ended ? _admin.Id : null
        });
        return db.SaveChanges();
    });

    private User Coordinator(params int[] programIds)
    {
        var user = _app.AddUser(AppRoles.ProgramCoordinator);
        foreach (var id in programIds) Assign(user, id);
        return user;
    }

    private async Task<HttpClient> SignIn(User user, bool arabic = false) => (await _app.SignInAsync(user, arabic)).Client;

    private ProgramGoal Plo(int id) => _app.Db(db => db.ProgramGoals.AsNoTracking().Single(g => g.Id == id));

    /// <summary>Every PLO with all its values, and every link and mapping.</summary>
    private string Snapshot() => _app.Db(db => string.Join("\n",
        db.ProgramGoals.AsNoTracking().OrderBy(g => g.Id).ToList()
            .Select(g => $"{g.Id}|{g.ProgramId}|{g.Code}|{g.TitleEn}|{g.TitleAr}|{g.DescriptionEn}|{g.DescriptionAr}|{g.CreatedAt:O}|{g.UpdatedAt:O}")
        .Concat(db.CollegeGoals.AsNoTracking().OrderBy(g => g.Id).ToList().Select(g => $"goal {g.Id} {g.Code}"))
        .Concat(db.CollegeGoalProgramGoals.AsNoTracking().OrderBy(l => l.Id).ToList().Select(l => $"link {l.Id} {l.CollegeGoalId} {l.ProgramGoalId}"))
        .Concat(db.ProgramGoalCourseGoals.AsNoTracking().OrderBy(m => m.Id).ToList().Select(m => $"map {m.Id} {m.ProgramGoalId} {m.CourseGoalId}"))));

    /// <summary>The fields the page posts, with valid values, then any extra ones.</summary>
    private static MultipartFormDataContent PloForm(string code = "PLO-NEW", params (string Name, object Value)[] extra) => Form(new (string, object)[]
    {
        ("code", code), ("titleEn", "New title"), ("titleAr", "عنوان جديد"), ("descriptionEn", "New text"), ("descriptionAr", "وصف جديد")
    }.Concat(extra).ToArray());

    private static async Task AssertAnswer(HttpResponseMessage response, HttpStatusCode status, string body = "")
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal(body, await response.Content.ReadAsStringAsync());
    }

    private static async Task<string> Page(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
    }

    // ---- The page

    [Theory]
    [InlineData(false, "Program outcomes (PLOs) (2)", "Own title", "Add PLO", "ltr")]
    [InlineData(true, "مخرجات البرنامج (PLOs) (2)", "عنوان Own title", "إضافة مخرج", "rtl")]
    public async Task Page_shows_the_plos_of_the_assigned_program_only(bool arabic, string heading, string title, string add, string dir)
    {
        var (mine, other) = (AddProgram(), AddProgram("SECRET-PROGRAM"));
        var (first, second) = (AddPlo(mine, "PLO1", "Own title"), AddPlo(mine, "PLO2"));
        AddPlo(other, "SECRET-CODE", "SECRET-TITLE");
        AddPlo(null, "SECRET-CODE", "SECRET-TITLE");
        var client = await SignIn(Coordinator(mine), arabic);

        // The way in: the program page links to it.
        Assert.Contains($"href=\"{PageUrl(mine)}\"", await Page(client, $"/CoordinatorProgram/Details/{mine}"));
        var page = await Page(client, PageUrl(mine));
        foreach (var text in new[] { $"dir=\"{dir}\"", heading, title, add, $"data-edit-plo=\"{first}\"", $"data-delete-plo=\"{second}\"" }) Assert.Contains(text, page);
        Assert.Equal(2, Regex.Matches(page, "data-edit-plo=\"").Count);
        Assert.DoesNotContain("SECRET", page);
        // Nothing of the administrator's pages, and no way to unlink a college goal.
        foreach (var text in new[] { "/ProgramGoal/", "/CollegeGoal/", "unlink" }) Assert.DoesNotContain(text, page.Replace("i-unlink-2", ""), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The dialog is filled from this data by field id, so the names must match the ids and the posted names.</summary>
    [Fact]
    public async Task Edit_dialog_has_a_field_for_every_value_and_text_is_encoded()
    {
        var program = AddProgram();
        AddPlo(program, "PLO1", "</script><script>alert(1)</script>");
        var raw = await (await (await SignIn(Coordinator(program))).GetAsync(PageUrl(program))).Content.ReadAsStringAsync();
        Assert.DoesNotContain("<script>alert(1)", raw);
        var data = JsonDocument.Parse(Regex.Match(raw, @"const plos = (\[.*?\]);").Groups[1].Value).RootElement[0];
        Assert.Equal("</script><script>alert(1)</script>", data.GetProperty("titleEn").GetString());
        var names = Regex.Matches(Regex.Match(raw, @"const fieldNames = \[(.*?)\]").Groups[1].Value, "'(.*?)'").Select(m => m.Groups[1].Value).ToList();
        Assert.Equal(5, names.Count);
        Assert.All(names, n =>
        {
            Assert.NotEmpty(data.GetProperty(n).GetString()!);
            Assert.Matches($"<(input|textarea)[^>]* id=\"{n}\"", raw);
            Assert.Contains($"id=\"{n}-error\"", raw);
        });
    }

    [Theory]
    [InlineData(false, false, "This program is inactive, so its PLOs can only be viewed.")]
    [InlineData(true, null, "هذا البرنامج غير نشط، لذلك يمكن عرض مخرجاته فقط.")]
    public async Task Inactive_program_is_shown_without_any_action(bool arabic, bool? active, string notice)
    {
        var program = AddProgram(active: active);
        AddPlo(program, "PLO1", "Own title");
        var page = await Page(await SignIn(Coordinator(program), arabic), PageUrl(program));
        Assert.Contains("Own title", page);
        Assert.Contains(notice, page);
        foreach (var text in new[] { "data-edit-plo", "data-delete-plo", "addPloBtn", "ploForm", "/CoordinatorPlo/Create" }) Assert.DoesNotContain(text, page);
    }

    [Theory]
    [InlineData(false, "No PLOs have been added to this program yet")]
    [InlineData(true, "لم تُضَف مخرجات لهذا البرنامج بعد")]
    public async Task Empty_program_says_so(bool arabic, string text)
    {
        var program = AddProgram();
        Assert.Contains(text, await Page(await SignIn(Coordinator(program), arabic), PageUrl(program)));
    }

    // ---- Writes in an assigned, active program

    [Fact]
    public async Task Coordinator_creates_edits_and_deletes_in_the_assigned_program()
    {
        var program = AddProgram();
        var client = await SignIn(Coordinator(program));
        await AssertAnswer(await client.PostAsync(CreateUrl(program), PloForm("  PLO1 ")), HttpStatusCode.OK);
        var created = _app.Db(db => db.ProgramGoals.AsNoTracking().Single());
        Assert.Equal((program, "PLO1", "New title", "عنوان جديد", "New text", "وصف جديد"),
            (created.ProgramId!.Value, created.Code, created.TitleEn, created.TitleAr, created.DescriptionEn, created.DescriptionAr));
        Assert.Equal(created.CreatedAt, created.UpdatedAt);

        var old = AddPlo(program, "PLO2");
        await AssertAnswer(await client.PostAsync(EditUrl, PloForm(" PLO3 ", ("id", old))), HttpStatusCode.OK);
        var edited = Plo(old);
        Assert.Equal((program, "PLO3", "New title", Seeded), (edited.ProgramId!.Value, edited.Code, edited.TitleEn, edited.CreatedAt));
        Assert.True(edited.UpdatedAt > Seeded);

        await AssertAnswer(await client.PostAsync(DeleteUrl, Form(("id", old))), HttpStatusCode.OK);
        Assert.Equal(created.Id, _app.Db(db => db.ProgramGoals.Single().Id));
    }

    [Fact]
    public async Task Coordinator_of_two_programs_works_in_each_without_mixing_them()
    {
        var (a, b, foreign) = (AddProgram("ALPHA"), AddProgram("BETA"), AddProgram("SECRET"));
        AddPlo(a, "PLO1", "ALPHA-PLO");
        var second = AddPlo(b, "PLO1", "BETA-PLO");
        var client = await SignIn(Coordinator(a, b));
        foreach (var (mine, own, other) in new[] { (a, "ALPHA-PLO", "BETA-PLO"), (b, "BETA-PLO", "ALPHA-PLO") })
        {
            var page = await Page(client, PageUrl(mine));
            Assert.Contains(own, page);
            Assert.DoesNotContain(other, page);
            Assert.DoesNotContain("SECRET", page);
            Assert.DoesNotContain(PageUrl(foreign) + "\"", page);
            // Both programs are offered above the PLOs, and the open one is marked. The sidebar has the same links (CoordinatorNavTests).
            var switcher = Regex.Match(page, "<nav aria-label=\"Choose a program\"[\\s\\S]*?</nav>").Value;
            Assert.Equal(new[] { a, b }.Select(PageUrl), Regex.Matches(switcher, "href=\"(/CoordinatorPlo/Index/\\d+)\"").Select(m => m.Groups[1].Value));
            Assert.Equal(PageUrl(mine), Regex.Match(switcher, "<a [^>]*aria-current=\"page\"[^>]*href=\"(/CoordinatorPlo/Index/\\d+)\"|<a [^>]*href=\"(/CoordinatorPlo/Index/\\d+)\"[^>]*aria-current=\"page\"").Groups.Values.Skip(1).Single(g => g.Success).Value);
        }
        // The code is taken in ALPHA only by ALPHA's own PLO; the new PLO goes to the program in the address.
        await AssertAnswer(await client.PostAsync(CreateUrl(b), PloForm("PLO2")), HttpStatusCode.OK);
        await AssertAnswer(await client.PostAsync(CreateUrl(a), PloForm("PLO2")), HttpStatusCode.OK);
        await AssertAnswer(await client.PostAsync(EditUrl, PloForm("PLO9", ("id", second))), HttpStatusCode.OK);
        Assert.Equal(new[] { "PLO1", "PLO2" }, _app.Db(db => db.ProgramGoals.Where(g => g.ProgramId == a).Select(g => g.Code!).OrderBy(c => c).ToList()));
        Assert.Equal(new[] { "PLO2", "PLO9" }, _app.Db(db => db.ProgramGoals.Where(g => g.ProgramId == b).Select(g => g.Code!).OrderBy(c => c).ToList()));
    }

    // ---- Isolation

    /// <summary>
    /// Another coordinator's program, one whose assignment ended, the one of users.program_id, and one that does not exist all
    /// get the same empty 403, for reading and for every write.
    /// </summary>
    [Fact]
    public async Task Programs_and_plos_outside_the_scope_are_refused_like_missing_ones()
    {
        var (mine, foreign, past, affiliation) = (AddProgram(), AddProgram("SECRET-A"), AddProgram("SECRET-B"), AddProgram("SECRET-C"));
        var inactiveForeign = AddProgram("SECRET-D", active: false);
        var user = _app.AddUser(AppRoles.ProgramCoordinator, affiliation);
        Assign(user, mine);
        Assign(user, past, ended: true);
        Coordinator(foreign, inactiveForeign);
        var programs = new[] { foreign, past, affiliation, inactiveForeign, 999999 };
        var plos = new[] { foreign, past, affiliation, inactiveForeign }.Select(p => AddPlo(p, "SECRET", "SECRET")).Append(AddPlo(null, "SECRET", "SECRET")).Append(999999).ToList();
        var before = Snapshot();
        var client = await SignIn(user);

        foreach (var program in programs)
        {
            await AssertAnswer(await client.GetAsync(PageUrl(program)), HttpStatusCode.Forbidden);
            await AssertAnswer(await client.GetAsync(PageUrl(program) + $"?id={mine}&programId={mine}"), HttpStatusCode.Forbidden);
            await AssertAnswer(await client.PostAsync(CreateUrl(program), PloForm()), HttpStatusCode.Forbidden);
        }
        foreach (var plo in plos)
        {
            await AssertAnswer(await client.PostAsync(EditUrl, PloForm(extra: ("id", plo))), HttpStatusCode.Forbidden);
            await AssertAnswer(await client.PostAsync(DeleteUrl, Form(("id", plo))), HttpStatusCode.Forbidden);
        }
        foreach (var url in new[] { "/CoordinatorPlo/Index", "/CoordinatorPlo/Index/x", PageUrl(0), PageUrl(-1) })
        {
            await AssertAnswer(await client.GetAsync(url), HttpStatusCode.Forbidden);
        }
        Assert.Equal(before, Snapshot());
    }

    [Fact]
    public async Task Forged_ids_do_not_move_a_write_to_another_program()
    {
        var (mine, foreign) = (AddProgram(), AddProgram("SECRET"));
        var (own, secret) = (AddPlo(mine, "PLO1"), AddPlo(foreign, "SECRET"));
        var client = await SignIn(Coordinator(mine));

        // A foreign program in the address is refused, whatever the form and the query say.
        var before = Snapshot();
        await AssertAnswer(await client.PostAsync(CreateUrl(foreign) + $"?id={mine}&programId={mine}", PloForm("X", ("id", mine), ("programId", mine))), HttpStatusCode.Forbidden);
        // A foreign PLO in the form is refused, whatever the address and the program fields say.
        var forged = $"/{own}?id={own}&programId={mine}";
        await AssertAnswer(await client.PostAsync(EditUrl + forged, PloForm("X", ("id", secret), ("programId", mine))), HttpStatusCode.Forbidden);
        await AssertAnswer(await client.PostAsync(DeleteUrl + forged, Form(("id", secret), ("programId", mine))), HttpStatusCode.Forbidden);
        // An id that is only in the address is not used at all.
        await AssertAnswer(await client.PostAsync(DeleteUrl + forged, Form(("programId", mine))), HttpStatusCode.BadRequest, "Invalid ID.");
        Assert.Equal(before, Snapshot());

        // In the coordinator's own program, a forged program is ignored.
        await AssertAnswer(await client.PostAsync(CreateUrl(mine) + $"?programId={foreign}", PloForm("PLO2", ("id", foreign), ("programId", foreign))), HttpStatusCode.OK);
        await AssertAnswer(await client.PostAsync(EditUrl + $"?programId={foreign}", PloForm("PLO3", ("id", own), ("programId", foreign))), HttpStatusCode.OK);
        Assert.Equal((mine, "PLO3"), (Plo(own).ProgramId!.Value, Plo(own).Code));
        Assert.Equal(new[] { secret }, _app.Db(db => db.ProgramGoals.Where(g => g.ProgramId == foreign).Select(g => g.Id).ToList()));
        Assert.Equal(2, _app.Db(db => db.ProgramGoals.Count(g => g.ProgramId == mine)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(null)]
    public async Task Inactive_assigned_program_refuses_every_write_with_the_reason(bool? active)
    {
        var program = AddProgram(active: active);
        var plo = AddPlo(program);
        var before = Snapshot();
        var client = await SignIn(Coordinator(program));
        await AssertAnswer(await client.PostAsync(CreateUrl(program), PloForm()), HttpStatusCode.Conflict, InactiveMessage);
        await AssertAnswer(await client.PostAsync(EditUrl, PloForm(extra: ("id", plo))), HttpStatusCode.Conflict, InactiveMessage);
        await AssertAnswer(await client.PostAsync(DeleteUrl, Form(("id", plo))), HttpStatusCode.Conflict, InactiveMessage);
        Assert.Equal(before, Snapshot());
    }

    [Fact]
    public async Task Ending_the_assignment_stops_reads_and_writes_in_the_same_session()
    {
        var program = AddProgram();
        var plo = AddPlo(program);
        var user = Coordinator(program);
        var client = await SignIn(user);
        await Page(client, PageUrl(program));
        _app.Db(db =>
        {
            var row = db.ProgramCoordinators.Single(a => a.UserId == user.Id);
            (row.EndedAt, row.EndedByUserId) = (DateTime.UtcNow, _admin.Id);
            return db.SaveChanges();
        });
        var before = Snapshot();
        await AssertAnswer(await client.GetAsync(PageUrl(program)), HttpStatusCode.Forbidden);
        await AssertAnswer(await client.PostAsync(CreateUrl(program), PloForm()), HttpStatusCode.Forbidden);
        await AssertAnswer(await client.PostAsync(EditUrl, PloForm(extra: ("id", plo))), HttpStatusCode.Forbidden);
        await AssertAnswer(await client.PostAsync(DeleteUrl, Form(("id", plo))), HttpStatusCode.Forbidden);
        Assert.Equal(before, Snapshot());
        await Page(client, "/Home/Coordinator"); // still signed in
    }

    [Fact]
    public async Task Other_roles_anonymous_visitors_and_requests_without_a_token_change_nothing()
    {
        var program = AddProgram("SECRET");
        var plo = AddPlo(program);
        var before = Snapshot();
        async Task AssertWrites(HttpClient client, HttpStatusCode status)
        {
            Assert.Equal(status, (await client.PostAsync(CreateUrl(program), PloForm())).StatusCode);
            Assert.Equal(status, (await client.PostAsync(EditUrl, PloForm(extra: ("id", plo)))).StatusCode);
            Assert.Equal(status, (await client.PostAsync(DeleteUrl, Form(("id", plo)))).StatusCode);
        }
        foreach (var role in new[] { AppRoles.Admin, AppRoles.Instructor, AppRoles.Student })
        {
            var user = _app.AddUser(role, program);
            Assign(user, program); // even with an assignment row
            var client = await SignIn(user);
            await AssertAnswer(await client.GetAsync(PageUrl(program)), HttpStatusCode.Forbidden);
            await AssertWrites(client, HttpStatusCode.Forbidden);
        }
        var anonymous = _app.Browser();
        var page = await anonymous.GetAsync(PageUrl(program));
        Assert.Equal(HttpStatusCode.Redirect, page.StatusCode);
        Assert.Contains("/User/Login", page.Headers.Location!.ToString());
        await AssertWrites(anonymous, HttpStatusCode.Unauthorized);
        await AssertWrites(_app.Browser(Coordinator(program)), HttpStatusCode.BadRequest); // signed in, no antiforgery token
        Assert.Equal(before, Snapshot());
    }

    [Fact]
    public async Task Administrator_pages_stay_closed_to_coordinators_and_unlimited_for_the_administrator()
    {
        var program = AddProgram(active: false);
        var plo = AddPlo(program);
        var before = Snapshot();
        var coordinator = await SignIn(Coordinator(program));
        Assert.Equal(HttpStatusCode.Forbidden, (await coordinator.GetAsync("/ProgramGoal/GetProgramGoals")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await coordinator.PostAsync("/ProgramGoal/CreateProgramGoal", PloForm(extra: ("programId", program)))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await coordinator.PostAsync("/ProgramGoal/EditProgramGoal", PloForm(extra: ("id", plo)))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await coordinator.PostAsync("/ProgramGoal/DeleteProgramGoal", Form(("id", plo)))).StatusCode);
        Assert.Equal(before, Snapshot());

        // The same service without a scope: an unassigned, inactive program is no limit.
        var admin = await SignIn(_admin);
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync("/ProgramGoal/CreateProgramGoal", PloForm(extra: ("programId", program)))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync("/ProgramGoal/EditProgramGoal", PloForm("PLO5", ("id", plo)))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync("/ProgramGoal/DeleteProgramGoal", Form(("id", plo)))).StatusCode);
    }

    // ---- The shared rules, for the coordinator

    [Fact]
    public async Task Linked_or_mapped_plo_is_not_deleted_and_nothing_is_lost()
    {
        var program = AddProgram();
        var (linked, mapped) = (AddPlo(program, "PLO1"), AddPlo(program, "PLO2"));
        var clo = _app.AddCourse("Course").CloId;
        _app.Db(db =>
        {
            db.CollegeGoalProgramGoals.Add(new CollegeGoalProgramGoal { ProgramGoalId = linked, CollegeGoal = new CollegeGoal { Code = "G1", TitleEn = "Goal", TitleAr = "هدف" } });
            db.ProgramGoalCourseGoals.Add(new ProgramGoalCourseGoal { ProgramGoalId = mapped, CourseGoalId = clo, CorrelationLevel = "H" });
            return db.SaveChanges();
        });
        var before = Snapshot();
        var client = await SignIn(Coordinator(program));
        await AssertAnswer(await client.PostAsync(DeleteUrl, Form(("id", linked))), HttpStatusCode.Conflict, InputValidation.ProgramGoalHasCollegeGoalsMessage);
        await AssertAnswer(await client.PostAsync(DeleteUrl, Form(("id", mapped))), HttpStatusCode.Conflict, InputValidation.ProgramGoalHasMappingsMessage);
        Assert.Equal(before, Snapshot());

        await AssertAnswer(await client.PostAsync(EditUrl, PloForm("PLO9", ("id", linked))), HttpStatusCode.OK);
        Assert.Equal(linked, _app.Db(db => db.CollegeGoalProgramGoals.Single().ProgramGoalId));
    }

    [Fact]
    public async Task Repeated_blank_and_long_codes_are_refused()
    {
        var (program, other) = (AddProgram(), AddProgram("Other"));
        AddPlo(program, "PLO1");
        var second = AddPlo(program, "PLO2");
        AddPlo(other, "PLO3");
        var before = Snapshot();
        var client = await SignIn(Coordinator(program));
        foreach (var (code, status, message) in new[]
        {
            (" PLO1 ", HttpStatusCode.Conflict, InputValidation.DuplicateProgramGoalCodeMessage),
            ("  ", HttpStatusCode.BadRequest, "Invalid input"),
            (new string('x', 51), HttpStatusCode.BadRequest, "One or more fields are too long.")
        })
        {
            await AssertAnswer(await client.PostAsync(CreateUrl(program), PloForm(code)), status, message);
            await AssertAnswer(await client.PostAsync(EditUrl, PloForm(code, ("id", second))), status, message);
        }
        await AssertAnswer(await client.PostAsync(CreateUrl(program), Form(("code", "PLO8"))), HttpStatusCode.BadRequest, "Invalid input");
        Assert.Equal(before, Snapshot());

        await AssertAnswer(await client.PostAsync(EditUrl, PloForm(" PLO2 ", ("id", second))), HttpStatusCode.OK); // its own code
        await AssertAnswer(await client.PostAsync(CreateUrl(program), PloForm("PLO3")), HttpStatusCode.OK);        // used in another program
    }

    // ---- Structure

    [Fact]
    public void Controller_has_one_page_and_three_deadlock_safe_posts()
    {
        var actions = typeof(CoordinatorPloController).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
        Assert.Equal(new[] { "Create POST True", "Delete POST True", "Edit POST True", "Index GET False" }, actions.Select(a =>
            $"{a.Name} {a.GetCustomAttribute<HttpMethodAttribute>()!.HttpMethods.Single()} {a.IsDefined(typeof(DeadlockConflictAttribute))}").OrderBy(n => n, StringComparer.Ordinal));
    }

    /// <summary>The statement is generated for SQL Server; nothing is sent.</summary>
    [Fact]
    public void Page_query_translates_to_sql_server()
    {
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(UnusableConnection).Options);
        var sql = CoordinatorQueries.Plos(db.Programs.Where(p => p.Id == 1)).ToQueryString();
        Assert.Contains("[program_goals]", sql);
        Assert.DoesNotContain("[users]", sql);
    }
}
