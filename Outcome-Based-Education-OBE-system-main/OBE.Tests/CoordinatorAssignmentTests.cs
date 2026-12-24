using System.Net;
using System.Reflection;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using OBE.Controllers;
using OBE.Models;
using OBE.Security;
using OBE.Services;
using OBE.Validation;
using static OBE.Tests.TestApp;

namespace OBE.Tests;

/// <summary>
/// Program coordinator assignments (A11, D1–D17). The InMemory database has no foreign keys, filtered indexes, CHECK
/// constraints, transactions or locks. These tests cover the application's own rules and messages; they say nothing about
/// simultaneous requests or about what SQL Server refuses.
/// </summary>
public sealed class CoordinatorAssignmentTests : IDisposable
{
    private const string AssignUrl = "/CoordinatorAssignments/Assign";
    private const string EndUrl = "/CoordinatorAssignments/End";
    private const string PageUrl = "/CoordinatorAssignments/Index";
    private readonly TestApp _app = new();
    private static int _next;

    public void Dispose() => _app.Dispose();

    private int AddProgram(bool? active = true, string? nameEn = null) => _app.Db(db =>
    {
        var code = "PR" + Interlocked.Increment(ref _next);
        var program = new OBE.Models.Program { Code = code, NameEn = nameEn ?? "Program " + code, NameAr = "برنامج " + code, IsActive = active };
        db.Programs.Add(program);
        db.SaveChanges();
        return program.Id;
    });

    private string Code(int programId) => _app.Db(db => db.Programs.Single(p => p.Id == programId).Code!);

    private User Coordinator(int? affiliation = null) => _app.AddUser(AppRoles.ProgramCoordinator, affiliation);

    /// <summary>An assignment written directly to the database.</summary>
    private int AddAssignment(User user, int programId, User by, User? endedBy = null) => _app.Db(db =>
    {
        var row = new ProgramCoordinator
        {
            UserId = user.Id, ProgramId = programId, CreatedByUserId = by.Id, CreatedAt = new DateTime(2026, 10, 1),
            EndedAt = endedBy == null ? null : new DateTime(2026, 11, 1), EndedByUserId = endedBy?.Id
        };
        db.ProgramCoordinators.Add(row);
        db.SaveChanges();
        return row.Id;
    });

    private List<ProgramCoordinator> Rows() => _app.Db(db => db.ProgramCoordinators.AsNoTracking().OrderBy(a => a.Id).ToList());

    private string Snapshot() => string.Join("\n", Rows().Select(a =>
        $"{a.Id} {a.UserId} {a.ProgramId} {a.CreatedAt:O} {a.CreatedByUserId} {a.EndedAt:O} {a.EndedByUserId}"));

    private static async Task AssertAnswer(HttpResponseMessage response, HttpStatusCode status, string? message = null)
    {
        Assert.Equal(status, response.StatusCode);
        if (message != null) Assert.Equal(message, await response.Content.ReadAsStringAsync());
    }

    private static Task<HttpResponseMessage> Assign(HttpClient client, int programId, int userId) =>
        client.PostAsync(AssignUrl, Form(("programId", programId), ("userId", userId)));

    private static Task<HttpResponseMessage> End(HttpClient client, int id) => client.PostAsync(EndUrl, Form(("id", id)));

    // ---- Assign and end

    [Fact]
    public async Task Assignment_records_who_and_when()
    {
        var admin = _app.AddUser(AppRoles.Admin);
        var (user, program) = (Coordinator(), AddProgram());
        var (client, _) = await _app.SignInAsync(admin);
        // The acting administrator comes from the session; a posted value is ignored.
        var response = await client.PostAsync(AssignUrl, Form(("programId", program), ("userId", user.Id), ("createdByUserId", 1)));
        await AssertAnswer(response, HttpStatusCode.OK);
        var row = Assert.Single(Rows());
        Assert.Equal((user.Id, program, admin.Id), (row.UserId, row.ProgramId, row.CreatedByUserId));
        Assert.Null(row.EndedAt);
        Assert.Null(row.EndedByUserId);
        Assert.InRange(row.CreatedAt, DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow);
    }

    [Fact]
    public async Task Several_programs_per_coordinator_and_several_coordinators_per_program()
    {
        var (a, b) = (Coordinator(), Coordinator());
        var (p, q) = (AddProgram(), AddProgram());
        var (client, _) = await _app.SignInAsync(_app.AddUser(AppRoles.Admin));
        foreach (var (user, program) in new[] { (a, p), (a, q), (b, p) })
        {
            await AssertAnswer(await Assign(client, program, user.Id), HttpStatusCode.OK);
        }
        Assert.Equal(3, Rows().Count(r => r.EndedAt == null));
    }

    [Fact]
    public async Task Duplicate_active_assignment_is_refused_and_allowed_again_after_the_end()
    {
        var (user, program) = (Coordinator(), AddProgram());
        var (client, _) = await _app.SignInAsync(_app.AddUser(AppRoles.Admin));
        await AssertAnswer(await Assign(client, program, user.Id), HttpStatusCode.OK);
        await AssertAnswer(await Assign(client, program, user.Id), HttpStatusCode.Conflict, CoordinatorAssignmentsController.AlreadyAssignedMessage);
        var first = Assert.Single(Rows());

        await AssertAnswer(await End(client, first.Id), HttpStatusCode.OK);
        await AssertAnswer(await Assign(client, program, user.Id), HttpStatusCode.OK);
        var rows = Rows();
        Assert.Equal(2, rows.Count);
        Assert.Equal(first.CreatedAt, rows[0].CreatedAt);
        Assert.NotNull(rows[0].EndedAt);
        Assert.Null(rows[1].EndedAt);
    }

    [Theory]
    [InlineData(AppRoles.Admin)]
    [InlineData(AppRoles.Instructor)]
    [InlineData(AppRoles.Student)]
    public async Task Only_a_coordinator_account_can_be_assigned(string role)
    {
        var (client, _) = await _app.SignInAsync(_app.AddUser(AppRoles.Admin));
        await AssertAnswer(await Assign(client, AddProgram(), _app.AddUser(role).Id), HttpStatusCode.BadRequest, CoordinatorAssignmentsController.InvalidCoordinatorMessage);
        Assert.Empty(Rows());
    }

    [Fact]
    public async Task Inactive_unknown_or_missing_accounts_and_programs_are_refused()
    {
        var (client, _) = await _app.SignInAsync(_app.AddUser(AppRoles.Admin));
        var (user, inactive, program) = (Coordinator(), Coordinator(), AddProgram());
        _app.Db(db => { db.Users.Single(u => u.Id == inactive.Id).IsActive = false; return db.SaveChanges(); });
        await AssertAnswer(await Assign(client, program, inactive.Id), HttpStatusCode.BadRequest, CoordinatorAssignmentsController.InvalidCoordinatorMessage);
        await AssertAnswer(await Assign(client, program, 999999), HttpStatusCode.BadRequest, CoordinatorAssignmentsController.InvalidCoordinatorMessage);
        await AssertAnswer(await Assign(client, 999999, user.Id), HttpStatusCode.BadRequest, CoordinatorAssignmentsController.InvalidProgramMessage);
        await AssertAnswer(await client.PostAsync(AssignUrl, Form(("programId", "x"))), HttpStatusCode.BadRequest);
        await AssertAnswer(await End(client, 999999), HttpStatusCode.NotFound, CoordinatorAssignmentsController.AssignmentNotFoundMessage);
        Assert.Empty(Rows());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(null)]
    public async Task Inactive_program_gets_no_new_coordinator_but_can_lose_one(bool? active)
    {
        var admin = _app.AddUser(AppRoles.Admin);
        var program = AddProgram(active);
        var existing = AddAssignment(Coordinator(), program, admin);
        var (client, _) = await _app.SignInAsync(admin);
        await AssertAnswer(await Assign(client, program, Coordinator().Id), HttpStatusCode.Conflict, CoordinatorAssignmentsController.InactiveProgramMessage);
        Assert.Single(Rows());
        await AssertAnswer(await End(client, existing), HttpStatusCode.OK);
        Assert.NotNull(Rows().Single().EndedAt);
    }

    [Fact]
    public async Task Ending_twice_keeps_the_first_date_and_administrator()
    {
        var (first, second) = (_app.AddUser(AppRoles.Admin), _app.AddUser(AppRoles.Admin));
        var id = AddAssignment(Coordinator(), AddProgram(), first);
        await AssertAnswer(await End((await _app.SignInAsync(first)).Client, id), HttpStatusCode.OK);
        var before = Snapshot();
        Assert.Equal(first.Id, Rows().Single().EndedByUserId);
        await AssertAnswer(await End((await _app.SignInAsync(second)).Client, id), HttpStatusCode.OK);
        Assert.Equal(before, Snapshot());
    }

    // ---- Access

    [Theory]
    [InlineData(AppRoles.Instructor)]
    [InlineData(AppRoles.Student)]
    [InlineData(AppRoles.ProgramCoordinator)]
    public async Task Other_roles_cannot_see_or_change_assignments(string role)
    {
        var admin = _app.AddUser(AppRoles.Admin);
        var (user, program) = (Coordinator(), AddProgram());
        var id = AddAssignment(user, program, admin);
        var before = Snapshot();
        var (client, _) = await _app.SignInAsync(_app.AddUser(role));
        await AssertAnswer(await client.GetAsync(PageUrl), HttpStatusCode.Forbidden);
        await AssertAnswer(await Assign(client, AddProgram(), user.Id), HttpStatusCode.Forbidden);
        await AssertAnswer(await End(client, id), HttpStatusCode.Forbidden);
        Assert.Equal(before, Snapshot());
    }

    [Fact]
    public async Task Anonymous_missing_token_and_get_requests_change_nothing()
    {
        var admin = _app.AddUser(AppRoles.Admin);
        var (user, program) = (Coordinator(), AddProgram());
        var id = AddAssignment(user, program, admin);
        var before = Snapshot();
        await AssertAnswer(await End(_app.Browser(), id), HttpStatusCode.Unauthorized);
        await AssertAnswer(await End(_app.Browser(admin), id), HttpStatusCode.BadRequest);
        await AssertAnswer(await Assign(_app.Browser(admin), AddProgram(), user.Id), HttpStatusCode.BadRequest);
        Assert.False((await _app.Browser(admin).GetAsync($"{EndUrl}?id={id}")).IsSuccessStatusCode);
        Assert.Equal(before, Snapshot());
    }

    [Theory]
    [InlineData(false, "Active", "Inactive", "No programs assigned to you yet")]
    [InlineData(true, "نشط", "غير نشط", "لم يُعيَّن لك أي برنامج بعد")]
    public async Task Coordinator_page_lists_only_current_assignments_and_follows_the_end_in_the_same_session(bool arabic, string active, string inactive, string none)
    {
        var admin = _app.AddUser(AppRoles.Admin);
        var (mine, paused, past, foreign, affiliation) = (AddProgram(), AddProgram(false), AddProgram(), AddProgram(), AddProgram());
        var user = Coordinator(affiliation);
        var current = AddAssignment(user, mine, admin);
        AddAssignment(user, paused, admin);
        AddAssignment(user, past, admin, endedBy: admin);
        AddAssignment(Coordinator(), foreign, admin);

        var session = _app.Browser(user, arabic);
        async Task<string> Page() => WebUtility.HtmlDecode(await (await session.GetAsync("/Home/Coordinator")).Content.ReadAsStringAsync());
        string Badge(string page, int program) => Regex.Match(page, $"<bdi>{Code(program)}</bdi></div>[\\s\\S]*?ui-badge[^>]*>([^<]*)<").Groups[1].Value;

        var page = await Page();
        Assert.Equal(active, Badge(page, mine));
        Assert.Equal(inactive, Badge(page, paused));
        foreach (var other in new[] { past, foreign, affiliation }) Assert.DoesNotContain($"<bdi>{Code(other)}</bdi>", page);

        await AssertAnswer(await End((await _app.SignInAsync(admin)).Client, current), HttpStatusCode.OK);
        page = await Page();
        Assert.DoesNotContain($"<bdi>{Code(mine)}</bdi>", page);
        Assert.Contains($"<bdi>{Code(paused)}</bdi>", page);

        // users.program_id gives nothing: an unassigned coordinator with an affiliation sees the empty state.
        var unassigned = await _app.Browser(Coordinator(affiliation), arabic).GetAsync("/Home/Coordinator");
        page = WebUtility.HtmlDecode(await unassigned.Content.ReadAsStringAsync());
        Assert.Contains(none, page);
        Assert.DoesNotContain(Code(affiliation), page);
    }

    [Fact]
    public void Scope_allows_changes_only_in_active_programs_and_only_to_coordinators()
    {
        var admin = _app.AddUser(AppRoles.Admin);
        var user = Coordinator();
        var (open, closed, unknown, ended) = (AddProgram(), AddProgram(false), AddProgram(null), AddProgram());
        foreach (var program in new[] { open, closed, unknown }) AddAssignment(user, program, admin);
        AddAssignment(user, ended, admin, endedBy: admin);

        static ClaimsPrincipal Principal(string id, string role) => new(new ClaimsIdentity(new[]
            { new Claim(ClaimTypes.NameIdentifier, id), new Claim(ClaimTypes.Role, role) }, "Test"));
        List<int> Ids(Func<AppDbContext, IQueryable<OBE.Models.Program>> query) => _app.Db(db => query(db).Select(p => p.Id).OrderBy(i => i).ToList());

        var me = Principal(user.Id.ToString(), AppRoles.ProgramCoordinator);
        Assert.Equal(new[] { open, closed, unknown }, Ids(db => ProgramCoordinatorScope.ProgramsFor(db, me)));
        Assert.Equal(new[] { open }, Ids(db => ProgramCoordinatorScope.EditableProgramsFor(db, me)));
        foreach (var other in new[] { Principal(user.Id.ToString(), AppRoles.Instructor), Principal("x", AppRoles.ProgramCoordinator), new ClaimsPrincipal() })
        {
            Assert.Empty(Ids(db => ProgramCoordinatorScope.ProgramsFor(db, other)));
        }
    }

    // ---- Role change, account deletion, program deletion

    [Fact]
    public async Task Role_changes_only_after_every_active_assignment_is_ended()
    {
        var admin = _app.AddUser(AppRoles.Admin);
        var user = Coordinator();
        var ids = new[] { AddAssignment(user, AddProgram(), admin), AddAssignment(user, AddProgram(false), admin) };
        var (client, _) = await _app.SignInAsync(admin);
        Task<HttpResponseMessage> SetRole(string role) => client.PostAsync("/User/SetRole", Form(("userId", user.Id), ("role", role)));
        string? Role() => _app.Db(db => db.Users.Single(u => u.Id == user.Id).Role);

        foreach (var id in ids)
        {
            var before = Snapshot();
            foreach (var role in new[] { AppRoles.Instructor, AppRoles.Student, AppRoles.Admin })
            {
                await AssertAnswer(await SetRole(role), HttpStatusCode.Conflict, InputValidation.UserHasActiveCoordinatorAssignmentsMessage);
            }
            Assert.Equal(before, Snapshot()); // never ended automatically (D14)
            Assert.Equal(AppRoles.ProgramCoordinator, Role());
            await AssertAnswer(await End(client, id), HttpStatusCode.OK);
        }
        await AssertAnswer(await SetRole(AppRoles.Instructor), HttpStatusCode.OK);
        Assert.Equal(AppRoles.Instructor, Role());
        Assert.Equal(2, Rows().Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Accounts_and_programs_on_record_are_never_deleted(bool ended)
    {
        var (creator, ender, other) = (_app.AddUser(AppRoles.Admin), _app.AddUser(AppRoles.Admin), _app.AddUser(AppRoles.Admin));
        var (user, program) = (Coordinator(), AddProgram());
        AddAssignment(user, program, creator, ended ? ender : null);
        var before = Snapshot();
        var (client, _) = await _app.SignInAsync(other);
        Task<HttpResponseMessage> DeleteUser(User target) => client.PostAsync("/UserManagement/DeleteUser", Form(("id", target.Id)));

        await AssertAnswer(await DeleteUser(user), HttpStatusCode.Conflict, InputValidation.UserHasCoordinatorRecordsMessage);
        await AssertAnswer(await DeleteUser(creator), HttpStatusCode.Conflict, InputValidation.UserMadeCoordinatorRecordsMessage);
        await AssertAnswer(await client.PostAsync("/Program/DeleteProgram", Form(("id", program))), HttpStatusCode.Conflict, InputValidation.ProgramHasCoordinatorRecordsMessage);
        // The other administrator is on record only when they ended the assignment.
        await AssertAnswer(await DeleteUser(ender), ended ? HttpStatusCode.Conflict : HttpStatusCode.OK, ended ? InputValidation.UserMadeCoordinatorRecordsMessage : null);

        Assert.Equal(before, Snapshot());
        Assert.True(_app.Db(db => db.Users.Any(u => u.Id == user.Id) && db.Users.Any(u => u.Id == creator.Id) && db.Programs.Any(p => p.Id == program)));
    }

    /// <summary>D17. InMemory cascades only to loaded rows, so this proves the refusal, not what SQL Server's cascade would do.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Program_with_plos_is_not_deleted_and_keeps_its_college_goal_links(bool active)
    {
        var program = AddProgram(active);
        _app.Db(db =>
        {
            var plo = new ProgramGoal { ProgramId = program, Code = "PLO1", TitleEn = "Outcome", TitleAr = "مخرج" };
            var goal = new CollegeGoal { Code = "G1", TitleEn = "Goal", TitleAr = "هدف" };
            db.ProgramGoals.AddRange(plo, new ProgramGoal { ProgramId = program, Code = "PLO2", TitleEn = "Outcome", TitleAr = "مخرج" });
            db.CollegeGoalProgramGoals.Add(new CollegeGoalProgramGoal { CollegeGoal = goal, ProgramGoal = plo });
            return db.SaveChanges();
        });
        string Outcomes() => _app.Db(db => string.Join("|",
            db.Programs.OrderBy(p => p.Id).Select(p => $"{p.Id} {p.Code} {p.IsActive}").ToList()
            .Concat(db.ProgramGoals.OrderBy(g => g.Id).Select(g => $"{g.Id} {g.ProgramId} {g.Code}").ToList())
            .Concat(db.CollegeGoals.OrderBy(g => g.Id).Select(g => $"{g.Id} {g.Code}").ToList())
            .Concat(db.CollegeGoalProgramGoals.OrderBy(l => l.Id).Select(l => $"{l.Id} {l.CollegeGoalId} {l.ProgramGoalId}").ToList())));
        var before = Outcomes();
        Assert.Equal(5, before.Split('|').Length);

        var (client, _) = await _app.SignInAsync(_app.AddUser(AppRoles.Admin));
        await AssertAnswer(await client.PostAsync("/Program/DeleteProgram", Form(("id", program))), HttpStatusCode.Conflict, InputValidation.ProgramHasPlosMessage);
        Assert.Equal(before, Outcomes());
    }

    [Fact]
    public async Task Unused_program_is_still_deleted_and_the_earlier_refusals_keep_their_messages()
    {
        var (empty, withUser, withCourse) = (AddProgram(), AddProgram(), AddProgram());
        _app.AddUser(AppRoles.Student, withUser);
        var (courseId, _) = _app.AddCourse("Course");
        _app.Db(db =>
        {
            db.ProgramCourses.Add(new ProgramCourse { ProgramId = withCourse, CourseId = courseId });
            foreach (var id in new[] { withUser, withCourse }) db.ProgramGoals.Add(new ProgramGoal { ProgramId = id, Code = "PLO1" });
            return db.SaveChanges();
        });
        var (client, _) = await _app.SignInAsync(_app.AddUser(AppRoles.Admin));
        Task<HttpResponseMessage> Delete(int id) => client.PostAsync("/Program/DeleteProgram", Form(("id", id)));
        await AssertAnswer(await Delete(withUser), HttpStatusCode.Conflict, InputValidation.ProgramHasUsersMessage);
        await AssertAnswer(await Delete(withCourse), HttpStatusCode.Conflict, InputValidation.ProgramHasCourseLinksMessage);
        await AssertAnswer(await Delete(empty), HttpStatusCode.OK);
        await AssertAnswer(await Delete(empty), HttpStatusCode.NotFound);
        Assert.Equal(2, _app.Db(db => db.Programs.Count()));
    }

    // ---- The administrator's page

    [Theory]
    [InlineData(false, "Program coordinators", "Past assignments", "Account inactive")]
    [InlineData(true, "منسقو البرامج", "التعيينات السابقة", "حساب غير نشط")]
    public async Task Admin_page_shows_current_and_past_assignments(bool arabic, string title, string history, string inactiveAccount)
    {
        var admin = _app.AddUser(AppRoles.Admin);
        var (open, closed) = (AddProgram(), AddProgram(false));
        var (current, blocked, past) = (Coordinator(), Coordinator(), Coordinator());
        var id = AddAssignment(current, open, admin);
        AddAssignment(blocked, closed, admin);
        var pastId = AddAssignment(past, open, admin, endedBy: admin);
        _app.Db(db => { db.Users.Single(u => u.Id == blocked.Id).IsActive = false; return db.SaveChanges(); });

        var page = WebUtility.HtmlDecode(await (await _app.Browser(admin, arabic).GetAsync(PageUrl)).Content.ReadAsStringAsync());
        Assert.Contains($"<h1", page);
        Assert.Contains(title, page);
        Assert.Contains($"dir=\"{(arabic ? "rtl" : "ltr")}\"", page);
        Assert.Contains($"data-end=\"{id}\"", page);
        Assert.DoesNotContain($"data-end=\"{pastId}\"", page);
        Assert.Contains(inactiveAccount, page);
        var table = Regex.Match(page, "<table class=\"ui-table\" id=\"historyTable\">[\\s\\S]*?</table>").Value;
        Assert.Contains(history, table);
        Assert.Contains(past.Email, table);
        Assert.Contains("2026-10-01", table);
        Assert.Contains("2026-11-01", table);
        Assert.DoesNotContain(current.Email, table);

        // Only active programs and active coordinator accounts are offered.
        string Options(string select) => Regex.Match(page, $"<select[^>]* id=\"{select}\"[\\s\\S]*?</select>").Value;
        Assert.Contains($"value=\"{open}\"", Options("assignProgram"));
        Assert.DoesNotContain($"value=\"{closed}\"", Options("assignProgram"));
        Assert.Contains($"value=\"{current.Id}\"", Options("assignUser"));
        Assert.DoesNotContain($"value=\"{blocked.Id}\"", Options("assignUser"));
        Assert.DoesNotContain($"value=\"{admin.Id}\"", Options("assignUser"));
    }

    [Fact]
    public async Task Names_are_encoded()
    {
        const string attack = "<img src=x onerror=alert(1)>\"'";
        var admin = _app.AddUser(AppRoles.Admin);
        var user = Coordinator();
        var program = AddProgram(nameEn: attack);
        _app.Db(db => { db.Users.Single(u => u.Id == user.Id).NameEn = attack; return db.SaveChanges(); });
        AddAssignment(user, program, admin);
        foreach (var (who, url) in new[] { (admin, PageUrl), (user, "/Home/Coordinator") })
        {
            var page = await (await _app.Browser(who).GetAsync(url)).Content.ReadAsStringAsync();
            Assert.Contains("&lt;img src=x", page);
            Assert.DoesNotContain("<img src=x", page);
        }
    }

    [Theory]
    [InlineData(AppRoles.Admin, true)]
    [InlineData(AppRoles.Instructor, false)]
    [InlineData(AppRoles.Student, false)]
    [InlineData(AppRoles.ProgramCoordinator, false)]
    public async Task Only_administrators_see_the_menu_item(string role, bool shown)
    {
        var (_, page) = await _app.SignInAsync(_app.AddUser(role));
        Assert.Equal(shown, page.Contains("href=\"/CoordinatorAssignments/Index\""));
    }

    // ---- Failures

    /// <summary>
    /// SqlException has no public constructor. This checks only how an error with a given number is answered. It is not
    /// evidence of a real deadlock, of the rollback, or of how the driver reports it.
    /// </summary>
    private static SqlException SqlError(params int[] numbers)
    {
        const BindingFlags hidden = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        var errors = (SqlErrorCollection)Activator.CreateInstance(typeof(SqlErrorCollection), nonPublic: true)!;
        foreach (var number in numbers)
        {
            var constructor = typeof(SqlError).GetConstructors(hidden).OrderBy(c => c.GetParameters().Length).First();
            var arguments = constructor.GetParameters().Select((p, i) => i == 0 ? number
                : p.ParameterType == typeof(string) ? "test"
                : p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null).ToArray();
            typeof(SqlErrorCollection).GetMethod("Add", hidden)!.Invoke(errors, new[] { constructor.Invoke(arguments) });
        }
        return (SqlException)typeof(SqlException).GetMethod("CreateException", hidden, new[] { typeof(SqlErrorCollection), typeof(string) })!
            .Invoke(null, new object[] { errors, "test" })!;
    }

    private static IActionResult? Filter(Exception exception)
    {
        var http = new DefaultHttpContext { RequestServices = new ServiceCollection().AddLogging().BuildServiceProvider() };
        var context = new ExceptionContext(new ActionContext(http, new RouteData(), new ActionDescriptor()), new List<IFilterMetadata>()) { Exception = exception };
        new DeadlockConflictAttribute(InputValidation.DeadlockMessage).OnException(context);
        return context.Result;
    }

    [Fact]
    public void Deadlock_is_a_conflict_however_deep_it_is_wrapped()
    {
        var deadlock = SqlError(1205);
        foreach (var exception in new Exception[]
        {
            deadlock, SqlError(3621, 1205), new InvalidOperationException("query", deadlock), new DbUpdateException("save", deadlock),
            new InvalidOperationException("transient", new DbUpdateException("save", deadlock))
        })
        {
            Assert.Equal(InputValidation.DeadlockMessage, Assert.IsType<ConflictObjectResult>(Filter(exception)).Value);
        }
    }

    /// <summary>-2: timeout. 10054, 0: lost connection. 2601, 547: constraint. None of them proves a rollback by deadlock.</summary>
    [Fact]
    public void Any_other_failure_is_not_turned_into_a_conflict()
    {
        foreach (var number in new[] { -2, 0, 10054, 2601, 547, 1222 })
        {
            Assert.Null(Filter(SqlError(number)));
            Assert.Null(Filter(new InvalidOperationException("commit", SqlError(number))));
        }
        Assert.Null(Filter(new TimeoutException("1205")));
    }

    private sealed class FailingSave(Exception failure) : SaveChangesInterceptor
    {
        public override InterceptionResult<int> SavingChanges(DbContextEventData data, InterceptionResult<int> result) => throw failure;
    }

    [Fact]
    public void Save_passes_a_deadlock_on_only_when_the_action_asks_for_it()
    {
        bool Save(Exception failure, bool rethrow)
        {
            using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString()).AddInterceptors(new FailingSave(failure)).Options);
            return InputValidation.TrySaveChanges(db, NullLogger.Instance, "Test", rethrow);
        }
        var deadlock = new DbUpdateException("save", SqlError(1205));
        Assert.Same(deadlock, Assert.Throws<DbUpdateException>(() => Save(deadlock, rethrow: true)));
        Assert.False(Save(deadlock, rethrow: false)); // the other controllers: unchanged
        Assert.False(Save(new DbUpdateException("save", SqlError(2601)), rethrow: true));
        var lost = new InvalidOperationException("connection lost");
        Assert.Same(lost, Assert.Throws<InvalidOperationException>(() => Save(lost, rethrow: true)));
    }

    [Fact]
    public void Exactly_these_operations_answer_a_deadlock()
    {
        var marked = typeof(CoordinatorAssignmentsController).Assembly.GetTypes().SelectMany(t => t.GetMethods())
            .Where(m => m.IsDefined(typeof(DeadlockConflictAttribute), false)).Select(m => m.Name).OrderBy(n => n, StringComparer.Ordinal);
        Assert.Equal(new[] { "Assign", "Create", "CreateProgramGoal", "Delete", "DeleteProgram", "DeleteProgramGoal", "DeleteUser", "Edit", "EditProgramGoal", "End", "SetRole" }, marked);
    }

    // ---- The SQL Server model and the generated lock statements, without a connection

    private static AppDbContext SqlServerModel() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(UnusableConnection).Options);

    [Fact]
    public void Model_restricts_every_link_and_allows_one_open_assignment()
    {
        using var db = SqlServerModel();
        var model = db.GetService<IDesignTimeModel>().Model;
        var entity = model.FindEntityType(typeof(ProgramCoordinator))!;
        Assert.Equal(new[] { "CreatedByUserId", "EndedByUserId", "ProgramId", "UserId" },
            entity.GetForeignKeys().Select(f => f.Properties.Single().Name).OrderBy(n => n, StringComparer.Ordinal));
        Assert.All(entity.GetForeignKeys(), f => Assert.Equal(DeleteBehavior.Restrict, f.DeleteBehavior));
        var unique = Assert.Single(entity.GetIndexes(), i => i.IsUnique);
        Assert.Equal(new[] { "UserId", "ProgramId" }, unique.Properties.Select(p => p.Name));
        Assert.Equal("[ended_at] IS NULL", unique.GetFilter());
        Assert.Single(entity.GetCheckConstraints());
        // The migrations and the model agree.
        Assert.False(db.GetService<IMigrationsModelDiffer>().HasDifferences(
            db.GetService<IModelRuntimeInitializer>().Initialize(db.GetService<IMigrationsAssembly>().ModelSnapshot!.Model).GetRelationalModel(),
            model.GetRelationalModel()));
    }

    [Fact]
    public void Locks_need_an_open_transaction()
    {
        using var db = SqlServerModel();
        Assert.Throws<InvalidOperationException>(() => AssignmentLocks.Users(db, 1, 2));
        Assert.Throws<InvalidOperationException>(() => AssignmentLocks.Program(db, 1));
        Assert.Throws<InvalidOperationException>(() => AssignmentLocks.Assignment(db, 1));
    }

    // ---- Messages and site.js

    [Theory]
    [InlineData(InputValidation.UserHasActiveCoordinatorAssignmentsMessage)]
    [InlineData(InputValidation.UserHasCoordinatorRecordsMessage)]
    [InlineData(InputValidation.UserMadeCoordinatorRecordsMessage)]
    [InlineData(InputValidation.ProgramHasCoordinatorRecordsMessage)]
    [InlineData(InputValidation.ProgramHasPlosMessage)]
    [InlineData(InputValidation.ProgramGoalHasCollegeGoalsMessage)]
    [InlineData(InputValidation.DuplicateProgramGoalCodeMessage)]
    [InlineData(InputValidation.InactiveProgramPlosMessage)]
    [InlineData(InputValidation.DeadlockMessage)]
    [InlineData(CoordinatorAssignmentsController.InvalidProgramMessage)]
    [InlineData(CoordinatorAssignmentsController.InactiveProgramMessage)]
    [InlineData(CoordinatorAssignmentsController.InvalidCoordinatorMessage)]
    [InlineData(CoordinatorAssignmentsController.AlreadyAssignedMessage)]
    [InlineData(CoordinatorAssignmentsController.AssignmentNotFoundMessage)]
    [InlineData(CoordinatorAssignmentsController.AssignmentChangedMessage)]
    [InlineData(CoordinatorAssignmentsController.EndDeadlockMessage)]
    public void Messages_have_an_english_and_an_arabic_half(string message)
    {
        var parts = message.Split(" / ");
        Assert.Equal(2, parts.Length);
        Assert.DoesNotMatch("[\\u0600-\\u06FF]", parts[0]);
        Assert.Matches("[\\u0600-\\u06FF]", parts[1]);
    }

    /// <summary>The texts only; what a page shows for each status is checked in a browser.</summary>
    [Fact]
    public async Task Only_status_500_has_the_unconfirmed_text()
    {
        var script = await (await _app.Browser().GetAsync("/js/site.js")).Content.ReadAsStringAsync();
        Assert.Matches(@"response\.status === 500\) \{[^}]*could not be confirmed\. Reload the page and verify its status before trying again\.[^}]*تعذر تأكيد نتيجة الطلب\. أعد تحميل الصفحة وتحقق من الحالة قبل المحاولة مجدداً\.[^}]*\} else if \(response\.status >= 500\) \{\s*message = `The server could not complete the request \(HTTP \$\{response\.status\}\)\. Please try again\.`;", script);
    }
}
