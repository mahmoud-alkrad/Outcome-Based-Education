using System.Net;
using System.Text.RegularExpressions;
using OBE.Models;
using OBE.Security;
using OBE.ViewComponents;

namespace OBE.Tests;

/// <summary>The coordinator's own account page: its data, program isolation, access and sidebar link. Runs on EF Core InMemory.</summary>
public sealed class CoordinatorAccountTests : IDisposable
{
    private const string Url = "/CoordinatorAccount/Index";
    private static int _next;
    private readonly TestApp _app = new();
    private readonly User _admin;

    public CoordinatorAccountTests() => _admin = _app.AddUser(AppRoles.Admin);

    public void Dispose() => _app.Dispose();

    // Seven digits, so no code is part of another one.
    private int AddProgram(string name = "Mine", bool? active = true) => _app.Db(db =>
    {
        var program = new OBE.Models.Program { Code = $"AC{Interlocked.Increment(ref _next):D7}", NameEn = name, NameAr = "برنامج " + name, IsActive = active };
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

    private void Change(User user, Action<User> change) => _app.Db(db =>
    {
        change(db.Users.Single(u => u.Id == user.Id));
        return db.SaveChanges();
    });

    private static async Task<string> Page(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadAsStringAsync();
    }

    /// <summary>The page below its title, without the sidebar.</summary>
    private static async Task<string> Content(HttpClient client, string url = Url, bool decode = true)
    {
        var content = Regex.Match(await Page(client, url), "</h1>[\\s\\S]*?</main>").Value;
        Assert.NotEmpty(content);
        return decode ? WebUtility.HtmlDecode(content) : content;
    }

    private static string Text(string html) => Regex.Replace(Regex.Replace(html, "<[^>]*>", " "), "\\s+", " ").Trim();

    /// <summary>The value shown beside a label of the account data.</summary>
    private static string Field(string content, string label) =>
        Text(Assert.Single(Regex.Matches(content, $"<dt>{Regex.Escape(label)}</dt>\\s*<dd[^>]*>([\\s\\S]*?)</dd>")).Groups[1].Value);

    /// <summary>Each assigned program as "name code status".</summary>
    private static string[] Programs(string content) =>
        Regex.Matches(content, "<li>([\\s\\S]*?)</li>").Select(m => Text(m.Groups[1].Value)).ToArray();

    [Theory]
    [InlineData(false, "ltr", "My account", "Name (Arabic)", "Name (English)", "Email", "Role", "Program coordinator", "Active", "Inactive")]
    [InlineData(true, "rtl", "حسابي", "الاسم (بالعربية)", "الاسم (بالإنجليزية)", "البريد الإلكتروني", "الدور", "منسق برنامج", "نشط", "غير نشط")]
    public async Task Page_shows_the_account_and_every_assigned_program(bool arabic, string direction, string title,
        string nameAr, string nameEn, string email, string role, string roleName, string active, string inactive)
    {
        // Only IsActive == true is active, so an unknown status is inactive too.
        var (open, closed, unknown) = (AddProgram("Open"), AddProgram("Closed", false), AddProgram("Unknown", null));
        var user = Coordinator(unknown, closed, open);
        Change(user, u => (u.NameEn, u.NameAr) = ("Demo Coordinator", "منسق تجريبي"));
        var client = _app.Browser(user, arabic);

        var html = WebUtility.HtmlDecode(await Page(client, Url));
        Assert.Matches($"<html[^>]*dir=\"{direction}\"", html);
        Assert.Matches($"<h1[^>]*>{title}</h1>", html);

        var content = await Content(client);
        Assert.Equal("منسق تجريبي", Field(content, nameAr));
        Assert.Equal("Demo Coordinator", Field(content, nameEn));
        Assert.Equal(user.Email, Field(content, email));
        Assert.Equal(roleName, Field(content, role));
        var prefix = arabic ? "برنامج " : "";
        Assert.Equal(new[]
        {
            $"{prefix}Open {Code(open)} {active}", $"{prefix}Closed {Code(closed)} {inactive}", $"{prefix}Unknown {Code(unknown)} {inactive}"
        }, Programs(content));
    }

    [Fact]
    public async Task Only_programs_with_an_assignment_in_force_appear()
    {
        var (mine, past, foreign, affiliation) = (AddProgram(), AddProgram("SECRET-PAST"), AddProgram("SECRET-FOREIGN"), AddProgram("SECRET-AFFILIATION"));
        var user = _app.AddUser(AppRoles.ProgramCoordinator, affiliation); // users.program_id gives nothing
        Assign(user, mine);
        Assign(user, past, ended: true);
        Coordinator(foreign);

        var content = await Content(_app.Browser(user));
        Assert.Contains(Code(mine), Assert.Single(Programs(content)));
        Assert.DoesNotContain("SECRET", content);
        foreach (var other in new[] { past, foreign, affiliation }) Assert.DoesNotContain(Code(other), content);
    }

    [Fact]
    public async Task An_ended_assignment_disappears_in_the_same_session()
    {
        var (kept, ended) = (AddProgram(), AddProgram());
        var user = Coordinator(kept, ended);
        var client = _app.Browser(user);
        Assert.Equal(2, Programs(await Content(client)).Length);

        _app.Db(db =>
        {
            var row = db.ProgramCoordinators.Single(a => a.UserId == user.Id && a.ProgramId == ended);
            (row.EndedAt, row.EndedByUserId) = (DateTime.UtcNow, _admin.Id);
            return db.SaveChanges();
        });
        Assert.Contains(Code(kept), Assert.Single(Programs(await Content(client))));
    }

    [Fact]
    public async Task Ids_in_the_address_change_nothing()
    {
        var (mine, foreign) = (AddProgram(), AddProgram("SECRET"));
        var (user, other) = (Coordinator(mine), Coordinator(foreign));
        var client = _app.Browser(user);
        foreach (var url in new[] { $"{Url}/{other.Id}", $"{Url}?id={other.Id}&userId={other.Id}&accountId={other.Id}&programId={foreign}" })
        {
            var content = await Content(client, url);
            Assert.Equal(user.Email, Field(content, "Email"));
            Assert.Contains(Code(mine), Assert.Single(Programs(content)));
            Assert.DoesNotContain(other.Email, content);
            Assert.DoesNotContain("SECRET", content);
        }
    }

    [Theory]
    [InlineData(false, "No programs assigned to you yet")]
    [InlineData(true, "لم يُعيَّن لك أي برنامج بعد")]
    public async Task Without_an_assignment_the_page_says_so(bool arabic, string message)
    {
        var content = await Content(_app.Browser(Coordinator(), arabic));
        Assert.Contains(message, content);
        Assert.Empty(Programs(content));

        content = await Content(_app.Browser(Coordinator(AddProgram()), arabic));
        Assert.DoesNotContain(message, content);
    }

    [Fact]
    public async Task Empty_names_show_a_dash()
    {
        var program = AddProgram();
        _app.Db(db => { var p = db.Programs.Single(x => x.Id == program); (p.NameEn, p.NameAr) = ("", " "); return db.SaveChanges(); });
        var user = Coordinator(program);
        Change(user, u => (u.NameEn, u.NameAr) = ("", " "));

        var content = await Content(_app.Browser(user));
        Assert.Equal("—", Field(content, "Name (Arabic)"));
        Assert.Equal("—", Field(content, "Name (English)"));
        Assert.Equal($"— {Code(program)} Active", Assert.Single(Programs(content)));
    }

    [Fact]
    public async Task Names_and_codes_are_encoded()
    {
        const string attack = "<img src=x onerror=alert(1)>\"'";
        var program = AddProgram(attack);
        _app.Db(db => { db.Programs.Single(p => p.Id == program).Code = attack; return db.SaveChanges(); });
        var user = Coordinator(program);
        Change(user, u => (u.NameEn, u.NameAr) = (attack, attack));

        var content = await Content(_app.Browser(user), decode: false);
        Assert.DoesNotContain("<img", content);
        // Both names of the account, and the name and code of the program.
        Assert.Equal(4, Regex.Matches(content, "&lt;img src=x onerror=alert\\(1\\)&gt;&quot;&#x27;").Count);
    }

    [Fact]
    public async Task Page_is_read_only_and_shows_no_password()
    {
        var user = Coordinator(AddProgram());
        Change(user, u => u.Password = "STORED-PASSWORD");
        var (client, _) = await _app.SignInAsync(user);

        Assert.DoesNotContain("STORED-PASSWORD", await Page(client, Url));
        var content = await Content(client);
        foreach (var control in new[] { "<form", "<input", "<button", "<select", "<textarea", "<a " }) Assert.DoesNotContain(control, content);

        // With a valid antiforgery token, so only the missing action can be the reason.
        var response = await client.PostAsync(Url, TestApp.Form(("NameEn", "Changed")));
        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
        Assert.Equal(user.NameEn, _app.Db(db => db.Users.Single(u => u.Id == user.Id).NameEn));
    }

    [Theory]
    [InlineData(AppRoles.Admin, "/Home/Index")]
    [InlineData(AppRoles.Instructor, "/Home/Index")]
    [InlineData(AppRoles.Student, "/Home/Student")]
    public async Task Other_roles_are_refused_and_see_no_link(string role, string home)
    {
        var program = AddProgram("SECRET");
        var user = _app.AddUser(role, program);
        Assign(user, program); // even with an assignment row
        var client = _app.Browser(user);

        var response = await client.GetAsync(Url);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.DoesNotContain("SECRET", await response.Content.ReadAsStringAsync());
        Assert.DoesNotContain("/CoordinatorAccount", await Page(client, home));
    }

    [Fact]
    public async Task Anonymous_visitors_are_sent_to_sign_in()
    {
        var response = await _app.Browser().GetAsync(Url);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/User/Login", response.Headers.Location!.ToString());
    }

    [Theory]
    [InlineData(false, 0, "My account")]
    [InlineData(true, 1, "حسابي")]
    [InlineData(false, CoordinatorNavViewComponent.MaxGroups + 1, "My account")]
    public async Task Sidebar_has_one_link_that_is_current_only_on_this_page(bool arabic, int programs, string label)
    {
        var user = Coordinator(Enumerable.Range(0, programs).Select(_ => AddProgram()).ToArray());
        var client = _app.Browser(user, arabic);

        string[] LinkTags(string html) => Regex.Matches(html, $"<a [^>]*href=\"{Regex.Escape(Url)}\"[^>]*>[\\s\\S]*?</a>").Select(m => m.Value).ToArray();
        var link = Assert.Single(LinkTags(WebUtility.HtmlDecode(await Page(client, "/Home/Coordinator"))));
        Assert.Equal(label, Text(link));
        Assert.DoesNotContain("aria-current", link);

        var page = WebUtility.HtmlDecode(await Page(client, Url));
        Assert.Contains("aria-current=\"page\"", Assert.Single(LinkTags(page)));
        Assert.Single(Regex.Matches(page, "<a [^>]*aria-current=\"page\""));
    }
}
