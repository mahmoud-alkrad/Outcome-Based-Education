using System.Net;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using OBE.Controllers;
using OBE.Models;
using OBE.Security;
using OBE.Validation;
using static OBE.Tests.TestApp;

namespace OBE.Tests;

/// <summary>
/// Account deletion and the name shown in the sidebar. The InMemory database has no foreign keys and ignores
/// transactions, so these tests cover the controller's own checks, not SQL Server's refusal or simultaneous requests.
/// </summary>
public sealed class UserManagementTests : IDisposable
{
    private const string DeleteUrl = "/UserManagement/DeleteUser";
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private bool Exists(User user) => _app.Db(db => db.Users.Any(u => u.Id == user.Id));

    /// <summary>Every academic row with the values that matter, to prove that a request changed none of them.</summary>
    private string AcademicData() => _app.Db(db => string.Join("\n",
        db.Courses.OrderBy(c => c.Id).Select(c => $"course {c.Id} {c.Code}").ToList()
        .Concat(db.CourseGoals.OrderBy(g => g.Id).Select(g => $"clo {g.Id} {g.CourseId} {g.Code}").ToList())
        .Concat(db.CourseInstructors.OrderBy(a => a.Id).Select(a => $"assignment {a.Id} {a.CourseId} {a.InstructorId} {a.EndedAt}").ToList())
        .Concat(db.CourseSections.OrderBy(s => s.Id).Select(s => $"section {s.Id} {s.CourseId} {s.CourseInstructorId}").ToList())
        .Concat(db.CourseEnrollments.OrderBy(e => e.Id).Select(e => $"enrollment {e.Id} {e.StudentId} {e.CourseSectionId} {e.Status} {e.OverrideByUserId}").ToList())));

    private void Enroll(User student, string status, User? overrideBy = null)
    {
        var (courseId, _) = _app.AddCourse("Course", _app.AddUser(AppRoles.Instructor));
        _app.Db(db =>
        {
            var section = db.CourseSections.Single(s => s.CourseId == courseId);
            db.CourseEnrollments.Add(new CourseEnrollment
            {
                StudentId = student.Id, CourseSectionId = section.Id, CourseId = courseId, AcademicYear = section.AcademicYear,
                Semester = section.Semester, Status = status, OutOfProgram = overrideBy != null,
                OverrideByUserId = overrideBy?.Id, OverrideReason = overrideBy == null ? null : "Approved"
            });
            return db.SaveChanges();
        });
    }

    private async Task AssertRefused(User target, HttpStatusCode status, string message, User? admin = null)
    {
        var (client, _) = await _app.SignInAsync(admin ?? _app.AddUser(AppRoles.Admin));
        var before = AcademicData();
        var response = await client.PostAsync(DeleteUrl, Form(("id", target.Id)));
        Assert.Equal(status, response.StatusCode);
        Assert.Equal(message, await response.Content.ReadAsStringAsync());
        Assert.True(Exists(target));
        Assert.Equal(before, AcademicData());
    }

    [Theory]
    [InlineData(AppRoles.Instructor)]
    [InlineData(AppRoles.Student)]
    [InlineData(AppRoles.ProgramCoordinator)]
    [InlineData(AppRoles.Admin)]
    public async Task Admin_deletes_only_the_unlinked_account(string role)
    {
        var admin = _app.AddUser(AppRoles.Admin);
        var target = _app.AddUser(role);
        var teacher = _app.AddUser(AppRoles.Instructor);
        _app.AddCourse("Unrelated", teacher);
        var before = AcademicData();
        var (client, _) = await _app.SignInAsync(admin);

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync(DeleteUrl, Form(("id", target.Id)))).StatusCode);

        Assert.False(Exists(target));
        Assert.True(Exists(admin));
        Assert.True(Exists(teacher));
        Assert.Equal(before, AcademicData());

        var again = await client.PostAsync(DeleteUrl, Form(("id", target.Id)));
        Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
        Assert.Equal(InputValidation.UserNotFoundMessage, await again.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData(AppRoles.Instructor)]
    [InlineData(AppRoles.Student)]
    [InlineData(AppRoles.ProgramCoordinator)]
    public async Task Other_roles_cannot_delete(string role)
    {
        var target = _app.AddUser(AppRoles.Student);
        var (client, _) = await _app.SignInAsync(_app.AddUser(role));
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsync(DeleteUrl, Form(("id", target.Id)))).StatusCode);
        Assert.True(Exists(target));
    }

    [Fact]
    public async Task Anonymous_get_and_missing_token_requests_delete_nothing()
    {
        var target = _app.AddUser(AppRoles.Student);
        var admin = _app.AddUser(AppRoles.Admin);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await _app.Browser().PostAsync(DeleteUrl, Form(("id", target.Id)))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await _app.Browser(admin).PostAsync(DeleteUrl, Form(("id", target.Id)))).StatusCode);
        Assert.False((await _app.Browser(admin).GetAsync($"{DeleteUrl}?id={target.Id}")).IsSuccessStatusCode);
        Assert.True(Exists(target));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("abc")]
    public async Task Invalid_id_is_refused(string id)
    {
        var (client, _) = await _app.SignInAsync(_app.AddUser(AppRoles.Admin));
        var response = await client.PostAsync(DeleteUrl, Form(("id", id)));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(InputValidation.InvalidUserIdMessage, await response.Content.ReadAsStringAsync());
    }

    // messageFor (obe-ui.js) shows one half of a message only when it is "<text without Arabic> / <Arabic text>".
    [Theory]
    [InlineData(InputValidation.InvalidUserIdMessage)]
    [InlineData(InputValidation.UserNotFoundMessage)]
    [InlineData(InputValidation.CannotDeleteOwnAccountMessage)]
    [InlineData(InputValidation.LastActiveAdminMessage)]
    [InlineData(InputValidation.LastActiveAdminRoleMessage)]
    [InlineData(InputValidation.UserHasTeachingRecordsMessage)]
    [InlineData(InputValidation.UserHasEnrollmentRecordsMessage)]
    [InlineData(InputValidation.UserHasEnrollmentOverridesMessage)]
    public void Messages_split_into_the_two_interface_languages(string message)
    {
        var parts = message.Split(" / ");
        Assert.Equal(2, parts.Length);
        Assert.DoesNotMatch("[\\u0600-\\u06FF]", parts[0]);
        Assert.Matches("[\\u0600-\\u06FF]", parts[1]);
        Assert.DoesNotMatch("[A-Za-z]", parts[1]);
    }

    [Fact]
    public async Task Set_role_reports_a_missing_user()
    {
        var (client, _) = await _app.SignInAsync(_app.AddUser(AppRoles.Admin));
        var response = await client.PostAsync("/User/SetRole", Form(("userId", 999999), ("role", AppRoles.Instructor)));
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(InputValidation.UserNotFoundMessage, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Admin_demotes_another_admin_while_one_remains()
    {
        var target = _app.AddUser(AppRoles.Admin);
        var (client, _) = await _app.SignInAsync(_app.AddUser(AppRoles.Admin));
        Assert.Equal(HttpStatusCode.OK,
            (await client.PostAsync("/User/SetRole", Form(("userId", target.Id), ("role", AppRoles.Instructor)))).StatusCode);
        Assert.Equal(AppRoles.Instructor, _app.Db(db => db.Users.Single(u => u.Id == target.Id).Role));
    }

    /// <summary>
    /// Two administrators act against each other. The second request passed authorization before the first one was saved, so
    /// the action is called directly, with the identity it had then. This is the order SQL Server gives the two serializable
    /// transactions; the locking itself does not exist in the InMemory database.
    /// </summary>
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void Last_active_admin_survives_a_simultaneous_request(bool secondDeletes, bool firstDeleted)
    {
        var acting = _app.AddUser(AppRoles.Admin);
        var target = _app.AddUser(AppRoles.Admin);
        var inactive = _app.AddUser(AppRoles.Admin);
        _app.Db(db =>
        {
            db.Users.Single(u => u.Id == inactive.Id).IsActive = false;
            var row = db.Users.Single(u => u.Id == acting.Id);
            if (firstDeleted) db.Users.Remove(row); else row.Role = AppRoles.Instructor;
            return db.SaveChanges();
        });

        using var scope = _app.Services.CreateScope();
        var context = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, acting.Id.ToString()), new Claim(ClaimTypes.Role, AppRoles.Admin)
                }, "Test"))
            }
        };
        IActionResult result;
        if (secondDeletes)
        {
            var controller = ActivatorUtilities.CreateInstance<UserManagementController>(scope.ServiceProvider);
            controller.ControllerContext = context;
            result = controller.DeleteUser(target.Id);
        }
        else
        {
            var controller = ActivatorUtilities.CreateInstance<UserController>(scope.ServiceProvider);
            controller.ControllerContext = context;
            result = controller.SetRole(target.Id, AppRoles.Instructor);
        }

        Assert.Equal(secondDeletes ? InputValidation.LastActiveAdminMessage : InputValidation.LastActiveAdminRoleMessage,
            Assert.IsType<ConflictObjectResult>(result).Value);
        Assert.Equal(AppRoles.Admin, _app.Db(db => db.Users.Single(u => u.Id == target.Id).Role));
    }

    // The only administrator can only be deleted by themselves, so this also protects the last one.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Own_account_cannot_be_deleted(bool anotherAdminExists)
    {
        var admin = _app.AddUser(AppRoles.Admin);
        if (anotherAdminExists) _app.AddUser(AppRoles.Admin);
        await AssertRefused(admin, HttpStatusCode.BadRequest, InputValidation.CannotDeleteOwnAccountMessage, admin);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [InlineData(true, false)]
    public async Task Account_with_current_or_past_teaching_is_kept(bool ended, bool withSection)
    {
        var instructor = _app.AddUser(AppRoles.Instructor);
        _app.AddCourse("Taught", instructor, ended, withSection);
        await AssertRefused(instructor, HttpStatusCode.Conflict, InputValidation.UserHasTeachingRecordsMessage);
    }

    [Fact]
    public async Task Teaching_history_counts_after_a_role_change()
    {
        var user = _app.AddUser(AppRoles.Student);
        _app.AddCourse("Taught before", user, ended: true);
        await AssertRefused(user, HttpStatusCode.Conflict, InputValidation.UserHasTeachingRecordsMessage);
    }

    [Theory]
    [InlineData(EnrollmentStatuses.Active)]
    [InlineData(EnrollmentStatuses.Withdrawn)]
    [InlineData(EnrollmentStatuses.Completed)]
    public async Task Student_with_any_enrollment_is_kept(string status)
    {
        var student = _app.AddUser(AppRoles.Student);
        Enroll(student, status);
        await AssertRefused(student, HttpStatusCode.Conflict, InputValidation.UserHasEnrollmentRecordsMessage);
    }

    [Fact]
    public async Task Admin_who_approved_an_override_is_kept()
    {
        var approver = _app.AddUser(AppRoles.Admin);
        Enroll(_app.AddUser(AppRoles.Student), EnrollmentStatuses.Withdrawn, approver);
        await AssertRefused(approver, HttpStatusCode.Conflict, InputValidation.UserHasEnrollmentOverridesMessage);
    }

    [Fact]
    public async Task Deleted_account_loses_its_open_session()
    {
        var target = _app.AddUser(AppRoles.Instructor);
        var (targetClient, _) = await _app.SignInAsync(target);
        var (client, _) = await _app.SignInAsync(_app.AddUser(AppRoles.Admin));
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync(DeleteUrl, Form(("id", target.Id)))).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await targetClient.GetAsync("/Home/Privacy")).StatusCode);
    }

    [Fact]
    public async Task Users_page_offers_the_delete_action()
    {
        var response = await _app.Browser(_app.AddUser(AppRoles.Admin)).GetAsync("/UserManagement/Index");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        // Comments are removed first: they name the same function and URL.
        var script = Regex.Replace(await response.Content.ReadAsStringAsync(), @"^\s*//.*$", "", RegexOptions.Multiline);

        // The row of another user has the delete button, and its click calls deleteUser; your own row has no such action.
        var row = Regex.Match(script, @"if \(user\.id === currentUserId\) \{(?<own>[^{}]*)\} else \{(?<other>[\s\S]*?)\r?\n        \}\r?\n        return tr;");
        Assert.True(row.Success, "renderRow no longer has the expected two branches.");
        Assert.Matches(@"tr\.append\(rowActions\(\[[\s\S]*\{ icon: 'trash-2',[^\n]*onClick: \(\) => deleteUser\(user\.id\) \}\s*\]\)\);", row.Groups["other"].Value);
        Assert.DoesNotContain("deleteUser", row.Groups["own"].Value);

        // deleteUser asks for confirmation with the name and email, then posts the id (deleteRecord in site.js).
        var function = Regex.Match(script, @"async function deleteUser\(id\) \{(?<body>[\s\S]*?)\r?\n    \}").Groups["body"].Value;
        Assert.Contains("${localName(user.nameEn, user.nameAr)} (${user.email ?? ''})", function);
        Assert.Matches(@"await deleteRecord\(\{\s*url: '/UserManagement/DeleteUser',\s*id,", function);
        Assert.Equal(2, Regex.Matches(function, @"\$\{who\}").Count);
    }

    private static string SidebarName(string page) =>
        WebUtility.HtmlDecode(Regex.Match(page, "class=\"app-user__name\"[^>]*>([^<]*)<").Groups[1].Value);

    /// <summary>Signs in through the real login form, so the cookie has exactly the claims the application issues.</summary>
    private async Task<string> LoginCookieAsync(string role, string nameEn, string nameAr)
    {
        const string password = "Test-Password-1";
        var user = _app.AddUser(role);
        using (var scope = _app.Services.CreateScope())
        {
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();
            _app.Db(db =>
            {
                var row = db.Users.Single(u => u.Id == user.Id);
                (row.NameEn, row.NameAr, row.Password) = (nameEn, nameAr, hasher.HashPassword(row, password));
                return db.SaveChanges();
            });
        }
        var client = _app.Browser();
        var form = await client.GetAsync("/User/Login");
        var token = Regex.Match(await form.Content.ReadAsStringAsync(), "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;
        var request = new HttpRequestMessage(HttpMethod.Post, "/User/Login") { Content = Form(("email", user.Email), ("password", password)) };
        request.Headers.Add("RequestVerificationToken", token);
        client.DefaultRequestHeaders.Remove("Cookie");
        request.Headers.Add("Cookie", form.Headers.GetValues("Set-Cookie").First(c => c.Contains("Antiforgery")).Split(';')[0]);
        var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return response.Headers.GetValues("Set-Cookie").First(c => c.StartsWith("OBE.Auth=")).Split(';')[0];
    }

    [Theory]
    [InlineData(AppRoles.Instructor, "Mahmoud", "محمود")]
    [InlineData(AppRoles.Admin, "Admin", "Admin")]
    public async Task New_session_shows_the_name_in_the_interface_language(string role, string nameEn, string nameAr)
    {
        // One session: switching the language needs no new sign-in.
        var cookie = await LoginCookieAsync(role, nameEn, nameAr);
        foreach (var (language, expected) in new[] { ("ar", nameAr), ("en", nameEn) })
        {
            var client = _app.Browser();
            client.DefaultRequestHeaders.Remove("Cookie");
            client.DefaultRequestHeaders.Add("Cookie", $"obe-ui-lang={language}; {cookie}");
            var response = await client.GetAsync("/Home/Privacy");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(expected, SidebarName(await response.Content.ReadAsStringAsync()));
        }
    }

    // TestApp.SignInCookie has the claims of sessions started before NameArClaimType existed.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Old_session_still_works_and_shows_the_english_name(bool arabic)
    {
        var user = _app.AddUser(AppRoles.Instructor);
        var (_, page) = await _app.SignInAsync(user, arabic);
        Assert.Equal(user.NameEn, SidebarName(page));
    }
}
