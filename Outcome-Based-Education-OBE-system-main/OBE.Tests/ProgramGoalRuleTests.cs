using System.Net;
using Microsoft.EntityFrameworkCore;
using OBE.Models;
using OBE.Security;
using OBE.Services;
using static OBE.Tests.TestApp;

namespace OBE.Tests;

/// <summary>
/// The PLO rules added by D-2: no deletion while a college goal is linked, no repeated code in a program, and no spaces around
/// a code. Runs on EF Core InMemory, which compares codes exactly and has no foreign keys, unique indexes or locks. So letter
/// case and other collation rules, the cascade and simultaneous requests are not covered here; they need SQL Server.
/// </summary>
public sealed class ProgramGoalRuleTests : IDisposable
{
    private const string CreateUrl = "/ProgramGoal/CreateProgramGoal";
    private const string EditUrl = "/ProgramGoal/EditProgramGoal";
    private const string DeleteUrl = "/ProgramGoal/DeleteProgramGoal";
    private const string LinkedMessage =
        "This program goal (PLO) cannot be deleted because it is linked to one or more college goals. Nothing was deleted. / " +
        "لا يمكن حذف هدف البرنامج هذا (PLO) لأنه مرتبط بهدف كلية واحد أو أكثر. لم يُحذف أي شيء.";
    private const string DuplicateMessage =
        "A program goal (PLO) with this code already exists in this program. Use a different code. / " +
        "يوجد هدف برنامج (PLO) بهذا الرمز في هذا البرنامج مسبقًا. استخدم رمزًا مختلفًا.";
    private const string MappedMessage =
        "This program goal (PLO) cannot be deleted because it is still mapped to one or more course goals (CLOs). Remove those mappings first. / " +
        "لا يمكن حذف هدف البرنامج هذا (PLO) لأنه ما زال مرتبطاً بهدف مقرر (CLO) واحد أو أكثر. يرجى إزالة هذه الارتباطات أولاً.";
    private static int _next;
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private int AddProgram() => _app.Db(db =>
    {
        var code = "PR" + Interlocked.Increment(ref _next);
        var program = new OBE.Models.Program { Code = code, NameEn = code, NameAr = code, IsActive = true };
        db.Programs.Add(program);
        db.SaveChanges();
        return program.Id;
    });

    private int AddPlo(int? programId, string code = "PLO1") => _app.Db(db =>
    {
        var plo = new ProgramGoal { ProgramId = programId, Code = code, TitleEn = "Title", TitleAr = "عنوان", DescriptionEn = "Text", DescriptionAr = "وصف" };
        db.ProgramGoals.Add(plo);
        db.SaveChanges();
        return plo.Id;
    });

    private void LinkCollegeGoals(int plo, int count) => _app.Db(db =>
    {
        for (var i = 1; i <= count; i++)
        {
            db.CollegeGoalProgramGoals.Add(new CollegeGoalProgramGoal
            {
                ProgramGoalId = plo, CollegeGoal = new CollegeGoal { Code = "G" + i, TitleEn = "Goal", TitleAr = "هدف" }
            });
        }
        return db.SaveChanges();
    });

    private void MapClo(int plo)
    {
        var (_, clo) = _app.AddCourse("Course");
        _app.Db(db =>
        {
            db.ProgramGoalCourseGoals.Add(new ProgramGoalCourseGoal { ProgramGoalId = plo, CourseGoalId = clo, CorrelationLevel = "H" });
            return db.SaveChanges();
        });
    }

    /// <summary>Every PLO, college goal, link and mapping, to prove that a refusal changed none of them.</summary>
    private string Snapshot() => _app.Db(db => string.Join("\n",
        db.ProgramGoals.AsNoTracking().OrderBy(g => g.Id).ToList().Select(g => $"plo {g.Id} {g.ProgramId} [{g.Code}] {g.TitleEn} {g.UpdatedAt:O}")
        .Concat(db.CollegeGoals.AsNoTracking().OrderBy(g => g.Id).ToList().Select(g => $"goal {g.Id} {g.Code} {g.UpdatedAt:O}"))
        .Concat(db.CollegeGoalProgramGoals.AsNoTracking().OrderBy(l => l.Id).ToList().Select(l => $"link {l.Id} {l.CollegeGoalId} {l.ProgramGoalId}"))
        .Concat(db.ProgramGoalCourseGoals.AsNoTracking().OrderBy(m => m.Id).ToList().Select(m => $"map {m.Id} {m.ProgramGoalId} {m.CourseGoalId} {m.CorrelationLevel}"))));

    private ProgramGoal Plo(int id) => _app.Db(db => db.ProgramGoals.AsNoTracking().Single(g => g.Id == id));

    private async Task<HttpClient> Admin() => (await _app.SignInAsync(_app.AddUser(AppRoles.Admin))).Client;

    private static MultipartFormDataContent PloForm(string code, string idName, int id, string titleEn = "New title") => Form(
        (idName, id), ("code", code), ("TitleEn", titleEn), ("TitleAr", "عنوان جديد"), ("DescriptionEn", "New text"), ("DescriptionAr", "وصف جديد"));

    private static Task<HttpResponseMessage> Create(HttpClient client, int programId, string code) =>
        client.PostAsync(CreateUrl, PloForm(code, "ProgramId", programId));

    private static Task<HttpResponseMessage> Edit(HttpClient client, int id, string code) => client.PostAsync(EditUrl, PloForm(code, "id", id));

    private static Task<HttpResponseMessage> Delete(HttpClient client, int id) => client.PostAsync(DeleteUrl, Form(("id", id)));

    private static async Task AssertAnswer(HttpResponseMessage response, HttpStatusCode status, string body)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal(body, await response.Content.ReadAsStringAsync());
    }

    // ---- Delete

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(1, true)]
    public async Task Plo_linked_to_a_college_goal_is_not_deleted_and_nothing_is_lost(int goals, bool mapped)
    {
        var plo = AddPlo(AddProgram());
        LinkCollegeGoals(plo, goals);
        if (mapped) MapClo(plo);
        var before = Snapshot();
        Assert.Equal(1 + 2 * goals + (mapped ? 1 : 0), before.Split('\n').Length);
        await AssertAnswer(await Delete(await Admin(), plo), HttpStatusCode.Conflict, LinkedMessage);
        Assert.Equal(before, Snapshot());
    }

    [Fact]
    public async Task Plo_mapped_only_to_a_clo_keeps_its_own_message()
    {
        var plo = AddPlo(AddProgram());
        MapClo(plo);
        var before = Snapshot();
        await AssertAnswer(await Delete(await Admin(), plo), HttpStatusCode.Conflict, MappedMessage);
        Assert.Equal(before, Snapshot());
    }

    /// <summary>The links of another PLO, even one of the same program, do not matter.</summary>
    [Fact]
    public async Task Plo_without_links_is_deleted_and_the_others_keep_theirs()
    {
        var program = AddProgram();
        var (linked, mapped) = (AddPlo(program, "PLO1"), AddPlo(program, "PLO2"));
        LinkCollegeGoals(linked, 1);
        MapClo(mapped);
        var before = Snapshot();
        var free = AddPlo(program, "PLO3");
        await AssertAnswer(await Delete(await Admin(), free), HttpStatusCode.OK, "Program Goal deleted successfully");
        Assert.Equal(before, Snapshot());
    }

    [Fact]
    public async Task Editing_a_linked_plo_keeps_the_link()
    {
        var plo = AddPlo(AddProgram());
        LinkCollegeGoals(plo, 1);
        Assert.Equal(HttpStatusCode.OK, (await Edit(await Admin(), plo, "PLO9")).StatusCode);
        Assert.Equal("PLO9", Plo(plo).Code);
        Assert.Equal(plo, _app.Db(db => db.CollegeGoalProgramGoals.Single().ProgramGoalId));
    }

    // ---- Repeated codes

    [Theory]
    [InlineData("PLO1")]
    [InlineData("  PLO1\t")]
    public async Task Code_used_in_the_program_is_refused_on_create_and_edit(string code)
    {
        var program = AddProgram();
        AddPlo(program, "PLO1");
        var second = AddPlo(program, "PLO2");
        var before = Snapshot();
        var client = await Admin();
        await AssertAnswer(await Create(client, program, code), HttpStatusCode.Conflict, DuplicateMessage);
        await AssertAnswer(await Edit(client, second, code), HttpStatusCode.Conflict, DuplicateMessage);
        Assert.Equal(before, Snapshot());
    }

    [Fact]
    public async Task Same_code_is_allowed_in_another_program()
    {
        var (first, second) = (AddProgram(), AddProgram());
        AddPlo(first, "PLO1");
        AddPlo(first, "PLO2");
        var client = await Admin();
        await AssertAnswer(await Create(client, second, "PLO1"), HttpStatusCode.OK, "");
        Assert.Equal(HttpStatusCode.OK, (await Edit(client, AddPlo(second, "PLO3"), "PLO2")).StatusCode);
        Assert.Equal(new[] { "PLO1", "PLO2" }, _app.Db(db => db.ProgramGoals.Where(g => g.ProgramId == second).Select(g => g.Code!).OrderBy(c => c).ToList()));
    }

    [Fact]
    public async Task Plo_is_not_a_duplicate_of_itself()
    {
        var program = AddProgram();
        AddPlo(program, "PLO1");
        var plo = AddPlo(program, "PLO2");
        Assert.Equal(HttpStatusCode.OK, (await Edit(await Admin(), plo, " PLO2 ")).StatusCode);
        Assert.Equal(("PLO2", "New title"), (Plo(plo).Code, Plo(plo).TitleEn));
    }

    [Fact]
    public async Task Code_is_free_again_after_its_plo_is_deleted()
    {
        var program = AddProgram();
        var plo = AddPlo(program, "PLO1");
        var client = await Admin();
        Assert.Equal(HttpStatusCode.OK, (await Delete(client, plo)).StatusCode);
        await AssertAnswer(await Create(client, program, "PLO1"), HttpStatusCode.OK, "");
    }

    /// <summary>The column is nullable. "No program" is not a program, so such PLOs do not block one another.</summary>
    [Fact]
    public async Task Plos_without_a_program_can_be_edited_and_deleted_and_are_not_compared()
    {
        var (first, second) = (AddPlo(null, "PLO1"), AddPlo(null, "PLO2"));
        var client = await Admin();
        Assert.Equal(HttpStatusCode.OK, (await Edit(client, second, "PLO1")).StatusCode);
        Assert.Equal("PLO1", Plo(second).Code);
        Assert.Equal(HttpStatusCode.OK, (await Delete(client, first)).StatusCode);
    }

    /// <summary>
    /// The statement is generated for SQL Server without a connection. It leaves the comparison to the column's collation:
    /// nothing is converted, and no collation is named. What that collation treats as equal is not shown here.
    /// </summary>
    [Fact]
    public void Codes_are_compared_by_sql_server_with_the_collation_of_the_column()
    {
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(UnusableConnection).Options);
        var sql = ProgramGoalService.WithCode(db, 1, "PLO1").ToQueryString();
        Assert.Matches(@"WHERE \[(\w+)\]\.\[program_id\] = @\w+ AND \[\1\]\.\[code\] = @\w+\s*$", sql);
        Assert.Contains("FROM [program_goals] WITH (READCOMMITTEDLOCK)", sql);
        Assert.Contains("nvarchar(50) = N'PLO1'", sql);
        Assert.DoesNotContain("COLLATE", sql);
    }

    // ---- Spaces around a code

    [Fact]
    public async Task Spaces_around_the_code_are_removed_and_nothing_else_is_changed()
    {
        var program = AddProgram();
        var plo = AddPlo(program, "PLO1");
        var client = await Admin();
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync(EditUrl, PloForm("  PLO 5 ", "id", plo, " Spaced title "))).StatusCode);
        Assert.Equal(("PLO 5", " Spaced title "), (Plo(plo).Code, Plo(plo).TitleEn));

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync(CreateUrl, PloForm("\t PLO 6  ", "ProgramId", program, " Spaced title "))).StatusCode);
        var created = _app.Db(db => db.ProgramGoals.AsNoTracking().Single(g => g.Id != plo));
        Assert.Equal(("PLO 6", " Spaced title "), (created.Code, created.TitleEn));
    }

    [Fact]
    public async Task Only_the_trimmed_code_counts_for_blank_and_length()
    {
        var program = AddProgram();
        var plo = AddPlo(program, "PLO1");
        var before = Snapshot();
        var client = await Admin();
        foreach (var (code, message) in new[] { (" \t ", "Invalid input"), (" " + new string('x', 51) + " ", "One or more fields are too long.") })
        {
            await AssertAnswer(await Create(client, program, code), HttpStatusCode.BadRequest, message);
            await AssertAnswer(await Edit(client, plo, code), HttpStatusCode.BadRequest, message);
        }
        Assert.Equal(before, Snapshot());

        var longest = new string('x', 50);
        Assert.Equal(HttpStatusCode.OK, (await Edit(client, plo, "  " + longest + "  ")).StatusCode);
        Assert.Equal(longest, Plo(plo).Code);
    }
}
