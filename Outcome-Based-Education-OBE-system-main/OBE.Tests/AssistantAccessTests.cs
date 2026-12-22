using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OBE.Security;
using static OBE.Tests.TestApp;

namespace OBE.Tests;

public sealed class AssistantAccessTests : IDisposable
{
    private readonly TestApp _app = new();
    public void Dispose() => _app.Dispose();

    [Fact]
    public void Tests_cannot_reach_a_project_database()
    {
        var configuration = _app.Services.GetRequiredService<IConfiguration>();
        Assert.Equal("Microsoft.EntityFrameworkCore.InMemory", _app.Db(db => db.Database.ProviderName));
        Assert.Equal(UnusableConnection, configuration.GetConnectionString("MvcTest"));
        Assert.Equal("test-key", configuration["Gemini:ApiKey"]);
    }

    [Theory]
    [InlineData(AppRoles.Admin)]
    [InlineData(AppRoles.ProgramCoordinator)]
    [InlineData(AppRoles.Instructor)]
    public async Task Allowed_roles_see_the_assistant_and_get_an_answer(string role)
    {
        var (client, page) = await _app.SignInAsync(_app.AddUser(role));
        Assert.Contains("id=\"aiAssistant\"", page);
        Assert.Contains("ai-assistant.js", page);

        var response = await client.PostAsync("/Assistant/Ask", Form(("message", "What is a CLO?")));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Hello", await response.Content.ReadAsStringAsync());
        Assert.Contains("User role (verified by the server): " + role, Assert.Single(_app.Gemini.Requests));
    }

    [Theory]
    [InlineData(AppRoles.Admin, false)]
    [InlineData(AppRoles.ProgramCoordinator, false)]
    [InlineData(AppRoles.Instructor, true)]
    public async Task Only_instructors_get_the_clo_dialog(string role, bool expected)
    {
        var (_, page) = await _app.SignInAsync(_app.AddUser(role));
        Assert.Equal(expected, page.Contains("id=\"cloAssistant\""));
    }

    [Fact]
    public async Task Student_page_has_no_trace_of_the_assistant()
    {
        var (_, page) = await _app.SignInAsync(_app.AddUser(AppRoles.Student));
        Assert.DoesNotContain("aiAssistant", page);
        Assert.DoesNotContain("cloAssistant", page);
        Assert.DoesNotContain("ai-assistant", page);
    }

    [Theory]
    [InlineData("Ask")]
    [InlineData("SuggestClos")]
    [InlineData("ReviewClo")]
    public async Task Student_direct_posts_are_refused(string action)
    {
        var (client, _) = await _app.SignInAsync(_app.AddUser(AppRoles.Student));
        var response = await client.PostAsync("/Assistant/" + action,
            Form(("message", "hi"), ("CourseId", 1), ("Description", "d"), ("Levels", "Apply"), ("CourseGoalId", 1)));
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Empty(_app.Gemini.Requests);
    }

    [Theory]
    [InlineData(AppRoles.Student)]
    [InlineData(AppRoles.Admin)]
    [InlineData(AppRoles.ProgramCoordinator)]
    public async Task Clo_tools_are_refused_to_other_roles(string role)
    {
        var (courseId, cloId) = _app.AddCourse("Databases", _app.AddUser(AppRoles.Instructor));
        var (client, _) = await _app.SignInAsync(_app.AddUser(role));

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/Assistant/CloCourses")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync("/Assistant/SuggestClos",
            Form(("CourseId", courseId), ("Description", "d"), ("Levels", "Apply")))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync("/Assistant/ReviewClo",
            Form(("CourseGoalId", cloId)))).StatusCode);
        Assert.Empty(_app.Gemini.Requests);
    }

    [Theory]
    [InlineData("Ask")]
    [InlineData("SuggestClos")]
    [InlineData("ReviewClo")]
    public async Task Anonymous_posts_are_refused(string action)
    {
        var response = await _app.Browser().PostAsync("/Assistant/" + action, Form(("message", "hi")));
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Empty(_app.Gemini.Requests);
    }

    [Fact]
    public async Task Anonymous_course_list_goes_to_login()
    {
        var response = await _app.Browser().GetAsync("/Assistant/CloCourses");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/User/Login", response.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Missing_antiforgery_token_is_refused()
    {
        var (client, _) = await _app.SignInAsync(_app.AddUser(AppRoles.Instructor));
        client.DefaultRequestHeaders.Remove("RequestVerificationToken");
        foreach (var action in new[] { "Ask", "SuggestClos", "ReviewClo" })
        {
            var response = await client.PostAsync("/Assistant/" + action, Form(("message", "hi")));
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            // The controller's own 400 answers carry an "error"; the antiforgery filter's do not.
            Assert.DoesNotContain("\"error\"", await response.Content.ReadAsStringAsync());
        }
        Assert.Empty(_app.Gemini.Requests);
    }

    [Fact]
    public async Task Instructor_changed_to_student_loses_access_with_the_old_cookie()
    {
        var user = _app.AddUser(AppRoles.Instructor);
        var (client, _) = await _app.SignInAsync(user);
        _app.Db(db => { db.Users.Single(u => u.Id == user.Id).Role = AppRoles.Student; return db.SaveChanges(); });
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.PostAsync("/Assistant/Ask", Form(("message", "hi")))).StatusCode);
        Assert.Empty(_app.Gemini.Requests);
    }

    [Fact]
    public async Task Coordinator_affiliation_gives_no_program_data_or_plo_write()
    {
        var program = _app.Db(db =>
        {
            var p = new OBE.Models.Program { Code = "SE", NameEn = "SECRET-PROGRAM", NameAr = "برنامج" };
            db.Programs.Add(p);
            db.SaveChanges();
            return p.Id;
        });
        var (client, page) = await _app.SignInAsync(_app.AddUser(AppRoles.ProgramCoordinator, program));
        await client.PostAsync("/Assistant/Ask", Form(("message", "Which program am I in?")));
        Assert.DoesNotContain("SECRET-PROGRAM", page);
        Assert.DoesNotContain("SECRET-PROGRAM", Assert.Single(_app.Gemini.Requests));
        Assert.Equal(HttpStatusCode.Forbidden,
            (await client.PostAsync("/ProgramGoal/CreateProgramGoal", Form(("programId", program)))).StatusCode);
    }

    [Fact]
    public async Task Empty_or_too_long_question_is_refused()
    {
        var (client, _) = await _app.SignInAsync(_app.AddUser(AppRoles.ProgramCoordinator));
        foreach (var message in new[] { "", "   ", new string('x', 2001) })
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync("/Assistant/Ask", Form(("message", message)))).StatusCode);
        }
        Assert.Empty(_app.Gemini.Requests);
    }
}
