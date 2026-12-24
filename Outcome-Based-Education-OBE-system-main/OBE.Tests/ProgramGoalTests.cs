using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using OBE.Models;
using OBE.Security;
using static OBE.Tests.TestApp;

namespace OBE.Tests;

/// <summary>
/// The administrator's PLO pages as they behave before D-2 (baseline). Messages are written out here on purpose, so a changed
/// text is noticed. Runs on EF Core InMemory: no foreign keys, unique indexes, collation or locks, so nothing here is evidence
/// about SQL Server. Not covered, because D-2 changes it: duplicate codes, spaces around a code, and deleting a PLO that is
/// linked to a college goal.
/// </summary>
public sealed class ProgramGoalTests : IDisposable
{
    private const string PageUrl = "/ProgramGoal/GetProgramGoals";
    private const string CreateUrl = "/ProgramGoal/CreateProgramGoal";
    private const string EditUrl = "/ProgramGoal/EditProgramGoal";
    private const string DeleteUrl = "/ProgramGoal/DeleteProgramGoal";
    private static readonly DateTime Seeded = new(2026, 10, 1, 8, 0, 0, DateTimeKind.Utc);
    private static int _next;
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private int AddProgram(bool? active = true) => _app.Db(db =>
    {
        var code = "PG" + Interlocked.Increment(ref _next);
        var program = new OBE.Models.Program { Code = code, NameEn = "Program " + code, NameAr = "برنامج " + code, IsActive = active };
        db.Programs.Add(program);
        db.SaveChanges();
        return program.Id;
    });

    private int AddPlo(int programId, string? code = null, string titleEn = "Old title") => _app.Db(db =>
    {
        var plo = new ProgramGoal
        {
            ProgramId = programId, Code = code ?? "PLO" + Interlocked.Increment(ref _next), TitleEn = titleEn, TitleAr = "عنوان قديم",
            DescriptionEn = "Old description", DescriptionAr = "وصف قديم", CreatedAt = Seeded, UpdatedAt = Seeded
        };
        db.ProgramGoals.Add(plo);
        db.SaveChanges();
        return plo.Id;
    });

    private ProgramGoal? Plo(int id) => _app.Db(db => db.ProgramGoals.AsNoTracking().SingleOrDefault(g => g.Id == id));

    /// <summary>Every stored PLO with all its values, to prove that a refused request changed nothing.</summary>
    private string Snapshot() => _app.Db(db => string.Join("\n", db.ProgramGoals.AsNoTracking().OrderBy(g => g.Id).ToList().Select(g =>
        $"{g.Id}|{g.ProgramId}|{g.Code}|{g.TitleEn}|{g.TitleAr}|{g.DescriptionEn}|{g.DescriptionAr}|{g.CreatedAt:O}|{g.UpdatedAt:O}")));

    /// <summary>The fields the page posts, with valid values. A null value leaves the field out.</summary>
    private static MultipartFormDataContent PloForm(params (string Name, object? Value)[] changes)
    {
        var fields = new Dictionary<string, object?>
        {
            ["code"] = "PLO-NEW", ["TitleEn"] = "New title", ["TitleAr"] = "عنوان جديد",
            ["DescriptionEn"] = "New description", ["DescriptionAr"] = "وصف جديد"
        };
        foreach (var (name, value) in changes) fields[name] = value;
        return Form(fields.Where(f => f.Value != null).Select(f => (f.Key, f.Value!)).ToArray());
    }

    private async Task<HttpClient> Client(string role) => (await _app.SignInAsync(_app.AddUser(role))).Client;

    private static async Task AssertAnswer(HttpResponseMessage response, HttpStatusCode status, string body)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal(body, await response.Content.ReadAsStringAsync());
    }

    private static async Task<string> Page(HttpClient client)
    {
        var response = await client.GetAsync(PageUrl);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadAsStringAsync();
    }

    /// <summary>The PLOs the page hands to its table script.</summary>
    private static List<JsonElement> PagePlos(string page) =>
        JsonDocument.Parse(Regex.Match(page, @"const plos = (\[.*\]);").Groups[1].Value).RootElement.EnumerateArray().ToList();

    // ---- Display

    [Theory]
    [InlineData(false, "ltr", "Program outcomes (PLOs)")]
    [InlineData(true, "rtl", "مخرجات البرامج (PLOs)")]
    public async Task Admin_sees_the_plos_of_every_program(bool arabic, string dir, string title)
    {
        var (active, inactive, unknown) = (AddProgram(), AddProgram(false), AddProgram(null));
        var ids = new[] { AddPlo(active), AddPlo(active), AddPlo(inactive), AddPlo(unknown) };

        var page = await Page(_app.Browser(_app.AddUser(AppRoles.Admin), arabic));
        Assert.Contains($"dir=\"{dir}\"", page);
        Assert.Contains(title, WebUtility.HtmlDecode(page));

        var plos = PagePlos(page);
        Assert.Equal(ids, plos.Select(p => p.GetProperty("id").GetInt32()).OrderBy(i => i));
        var shown = plos.Single(p => p.GetProperty("id").GetInt32() == ids[2]);
        Assert.Equal(inactive, shown.GetProperty("programId").GetInt32());
        Assert.Equal(Plo(ids[2])!.Code, shown.GetProperty("code").GetString());
        Assert.Equal("Old title", shown.GetProperty("titleEn").GetString());
        Assert.Equal("عنوان قديم", shown.GetProperty("titleAr").GetString());
        Assert.Equal("Old description", shown.GetProperty("descriptionEn").GetString());
        Assert.Equal("وصف قديم", shown.GetProperty("descriptionAr").GetString());

        // Every program is offered in the dialog, whatever its state.
        var select = Regex.Match(page, "<select[^>]* id=\"selectProgramId\"[\\s\\S]*?</select>").Value;
        foreach (var program in new[] { active, inactive, unknown }) Assert.Contains($"value=\"{program}\"", select);
    }

    [Fact]
    public async Task Page_without_plos_opens()
    {
        Assert.Empty(PagePlos(await Page(_app.Browser(_app.AddUser(AppRoles.Admin)))));
    }

    [Fact]
    public async Task Page_does_not_output_stored_text_as_html()
    {
        const string attack = "</script><script>alert(1)</script>";
        AddPlo(AddProgram(), titleEn: attack);
        var page = await Page(_app.Browser(_app.AddUser(AppRoles.Admin)));
        Assert.DoesNotContain("<script>alert(1)", page);
        Assert.Equal(attack, Assert.Single(PagePlos(page)).GetProperty("titleEn").GetString());
    }

    // ---- Create

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [InlineData(null)]
    public async Task Admin_creates_a_plo_whatever_the_state_of_the_program(bool? active)
    {
        var program = AddProgram(active);
        var response = await (await Client(AppRoles.Admin)).PostAsync(CreateUrl, PloForm(("ProgramId", program)));
        await AssertAnswer(response, HttpStatusCode.OK, "");

        var plo = Assert.Single(_app.Db(db => db.ProgramGoals.AsNoTracking().ToList()));
        Assert.Equal((program, "PLO-NEW", "New title", "عنوان جديد", "New description", "وصف جديد"),
            (plo.ProgramId!.Value, plo.Code, plo.TitleEn, plo.TitleAr, plo.DescriptionEn, plo.DescriptionAr));
        Assert.InRange(plo.CreatedAt!.Value, DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow);
        Assert.Equal(plo.CreatedAt, plo.UpdatedAt);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("999999")]
    [InlineData("x")]
    [InlineData(null)]
    public async Task Create_needs_an_existing_program(string? programId)
    {
        AddProgram();
        var response = await (await Client(AppRoles.Admin)).PostAsync(CreateUrl, PloForm(("ProgramId", programId)));
        await AssertAnswer(response, HttpStatusCode.BadRequest, "Invalid Program ID.");
        Assert.Empty(Snapshot());
    }

    // ---- Validation, the same for create and edit

    [Theory]
    [InlineData("code")]
    [InlineData("TitleEn")]
    [InlineData("TitleAr")]
    [InlineData("DescriptionEn")]
    [InlineData("DescriptionAr")]
    public async Task Every_text_field_is_required(string field)
    {
        var program = AddProgram();
        var id = AddPlo(program);
        var before = Snapshot();
        var client = await Client(AppRoles.Admin);
        foreach (var value in new[] { null, "", "   " })
        {
            await AssertAnswer(await client.PostAsync(CreateUrl, PloForm(("ProgramId", program), (field, value))), HttpStatusCode.BadRequest, "Invalid input");
            await AssertAnswer(await client.PostAsync(EditUrl, PloForm(("id", id), (field, value))), HttpStatusCode.BadRequest, "Invalid input");
        }
        Assert.Equal(before, Snapshot());
    }

    [Theory]
    [InlineData("code", 50)]
    [InlineData("TitleEn", 255)]
    [InlineData("TitleAr", 255)]
    public async Task Code_and_titles_have_a_maximum_length(string field, int max)
    {
        var program = AddProgram();
        var id = AddPlo(program);
        var before = Snapshot();
        var client = await Client(AppRoles.Admin);
        var (longest, tooLong) = (new string('x', max), new string('x', max + 1));
        await AssertAnswer(await client.PostAsync(CreateUrl, PloForm(("ProgramId", program), (field, tooLong))), HttpStatusCode.BadRequest, "One or more fields are too long.");
        await AssertAnswer(await client.PostAsync(EditUrl, PloForm(("id", id), (field, tooLong))), HttpStatusCode.BadRequest, "One or more fields are too long.");
        Assert.Equal(before, Snapshot());

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync(EditUrl, PloForm(("id", id), (field, longest)))).StatusCode);
        var plo = Plo(id)!;
        Assert.Equal(longest, field switch { "code" => plo.Code, "TitleEn" => plo.TitleEn, _ => plo.TitleAr });
    }

    // ---- Edit

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [InlineData(null)]
    public async Task Admin_edits_a_plo_and_gets_it_back(bool? active)
    {
        var program = AddProgram(active);
        var (id, other) = (AddPlo(program), AddPlo(program));
        var otherCode = Plo(other)!.Code;
        var response = await (await Client(AppRoles.Admin)).PostAsync(EditUrl, PloForm(("id", id)));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType!.MediaType);

        var plo = Plo(id)!;
        Assert.Equal((program, "PLO-NEW", "New title", "عنوان جديد", "New description", "وصف جديد"),
            (plo.ProgramId!.Value, plo.Code, plo.TitleEn, plo.TitleAr, plo.DescriptionEn, plo.DescriptionAr));
        Assert.Equal(Seeded, plo.CreatedAt);
        Assert.InRange(plo.UpdatedAt!.Value, DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow);
        Assert.Equal((otherCode, "Old title", (DateTime?)Seeded), (Plo(other)!.Code, Plo(other)!.TitleEn, Plo(other)!.UpdatedAt));

        var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(id, json.GetProperty("id").GetInt32());
        Assert.Equal(program, json.GetProperty("programId").GetInt32());
        Assert.Equal("PLO-NEW", json.GetProperty("code").GetString());
        Assert.Equal("New title", json.GetProperty("titleEn").GetString());
        Assert.Equal("عنوان جديد", json.GetProperty("titleAr").GetString());
        Assert.Equal("New description", json.GetProperty("descriptionEn").GetString());
        Assert.Equal("وصف جديد", json.GetProperty("descriptionAr").GetString());
    }

    [Fact]
    public async Task Edit_without_a_change_keeps_the_update_time()
    {
        var id = AddPlo(AddProgram());
        var before = Snapshot();
        var plo = Plo(id)!;
        var response = await (await Client(AppRoles.Admin)).PostAsync(EditUrl, Form(("id", id), ("code", plo.Code!), ("TitleEn", plo.TitleEn!),
            ("TitleAr", plo.TitleAr!), ("DescriptionEn", plo.DescriptionEn!), ("DescriptionAr", plo.DescriptionAr!)));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(before, Snapshot());
    }

    [Fact]
    public async Task Edit_accepts_the_same_program_and_refuses_another()
    {
        var (program, other) = (AddProgram(), AddProgram());
        var id = AddPlo(program);
        var before = Snapshot();
        var client = await Client(AppRoles.Admin);
        await AssertAnswer(await client.PostAsync(EditUrl, PloForm(("id", id), ("programId", other))), HttpStatusCode.BadRequest,
            "The program of a program goal (PLO) cannot be changed. Create the PLO in the other program instead. / " +
            "لا يمكن تغيير برنامج هدف البرنامج (PLO). أنشئ هدف البرنامج في البرنامج الآخر بدلاً من ذلك.");
        Assert.Equal(before, Snapshot());

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync(EditUrl, PloForm(("id", id), ("programId", program)))).StatusCode);
        Assert.Equal((program, "New title"), (Plo(id)!.ProgramId!.Value, Plo(id)!.TitleEn));
    }

    // ---- Ids, the same for edit and delete

    [Theory]
    [InlineData("0", HttpStatusCode.BadRequest, "Invalid ID.")]
    [InlineData("-1", HttpStatusCode.BadRequest, "Invalid ID.")]
    [InlineData("x", HttpStatusCode.BadRequest, "Invalid ID.")]
    [InlineData(null, HttpStatusCode.BadRequest, "Invalid ID.")]
    [InlineData("999999", HttpStatusCode.NotFound, "Program Goal not found")]
    public async Task Invalid_and_unknown_ids_are_refused(string? id, HttpStatusCode status, string message)
    {
        AddPlo(AddProgram());
        var before = Snapshot();
        var client = await Client(AppRoles.Admin);
        foreach (var url in new[] { EditUrl, DeleteUrl })
        {
            await AssertAnswer(await client.PostAsync(url, PloForm(("id", id))), status, message);
        }
        Assert.Equal(before, Snapshot());
    }

    // ---- Delete

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [InlineData(null)]
    public async Task Admin_deletes_an_unlinked_plo_and_no_other(bool? active)
    {
        var program = AddProgram(active);
        var (id, other) = (AddPlo(program), AddPlo(program));
        var client = await Client(AppRoles.Admin);
        await AssertAnswer(await client.PostAsync(DeleteUrl, Form(("id", id))), HttpStatusCode.OK, "Program Goal deleted successfully");
        Assert.Null(Plo(id));
        Assert.NotNull(Plo(other));
        await AssertAnswer(await client.PostAsync(DeleteUrl, Form(("id", id))), HttpStatusCode.NotFound, "Program Goal not found");
    }

    [Fact]
    public async Task Plo_mapped_to_a_clo_is_not_deleted()
    {
        var id = AddPlo(AddProgram());
        var (_, clo) = _app.AddCourse("Course");
        _app.Db(db =>
        {
            db.ProgramGoalCourseGoals.Add(new ProgramGoalCourseGoal { ProgramGoalId = id, CourseGoalId = clo, CorrelationLevel = "H" });
            return db.SaveChanges();
        });
        var before = Snapshot();
        await AssertAnswer(await (await Client(AppRoles.Admin)).PostAsync(DeleteUrl, Form(("id", id))), HttpStatusCode.Conflict,
            "This program goal (PLO) cannot be deleted because it is still mapped to one or more course goals (CLOs). Remove those mappings first. / " +
            "لا يمكن حذف هدف البرنامج هذا (PLO) لأنه ما زال مرتبطاً بهدف مقرر (CLO) واحد أو أكثر. يرجى إزالة هذه الارتباطات أولاً.");
        Assert.Equal(before, Snapshot());
        var mapping = _app.Db(db => db.ProgramGoalCourseGoals.AsNoTracking().Single());
        Assert.Equal((id, clo, "H"), (mapping.ProgramGoalId!.Value, mapping.CourseGoalId!.Value, mapping.CorrelationLevel));
    }

    [Fact]
    public async Task Program_is_deleted_only_after_its_plos_are_gone()
    {
        var program = AddProgram();
        var id = AddPlo(program);
        var client = await Client(AppRoles.Admin);
        Task<HttpResponseMessage> DeleteProgram() => client.PostAsync("/Program/DeleteProgram", Form(("id", program)));
        bool Exists() => _app.Db(db => db.Programs.Any(p => p.Id == program));

        await AssertAnswer(await DeleteProgram(), HttpStatusCode.Conflict,
            "This program cannot be deleted because it has program learning outcomes (PLOs). Review them, or make the program inactive instead of deleting it. / " +
            "لا يمكن حذف هذا البرنامج لأنه يحتوي على مخرجات تعلم (PLOs). راجعها، أو اجعل البرنامج غير نشط بدلًا من حذفه.");
        Assert.True(Exists());
        Assert.NotNull(Plo(id));

        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync(DeleteUrl, Form(("id", id)))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await DeleteProgram()).StatusCode);
        Assert.False(Exists());
    }

    // ---- Access

    [Theory]
    [InlineData(AppRoles.Admin, true)]
    [InlineData(AppRoles.Instructor, false)]
    public async Task Admin_and_instructor_view_but_only_admin_gets_the_controls(string role, bool canManage)
    {
        var id = AddPlo(AddProgram());
        var page = await Page(_app.Browser(_app.AddUser(role)));
        Assert.Equal(id, Assert.Single(PagePlos(page)).GetProperty("id").GetInt32());
        Assert.Contains($"const canManage = {(canManage ? "true" : "false")};", page);
        Assert.Equal(canManage, page.Contains("id=\"ploForm\""));
    }

    [Theory]
    [InlineData(AppRoles.Student)]
    [InlineData(AppRoles.ProgramCoordinator)]
    public async Task Other_roles_cannot_view(string role)
    {
        Assert.Equal(HttpStatusCode.Forbidden, (await _app.Browser(_app.AddUser(role)).GetAsync(PageUrl)).StatusCode);
    }

    /// <summary>The requests are valid, so only the role, the sign-in, the token or the method can be the reason for the refusal.</summary>
    private async Task AssertNoWrite(HttpClient client, HttpStatusCode expected)
    {
        var program = AddProgram();
        var id = AddPlo(program);
        var before = Snapshot();
        Assert.Equal(expected, (await client.PostAsync(CreateUrl, PloForm(("ProgramId", program)))).StatusCode);
        Assert.Equal(expected, (await client.PostAsync(EditUrl, PloForm(("id", id)))).StatusCode);
        Assert.Equal(expected, (await client.PostAsync(DeleteUrl, Form(("id", id)))).StatusCode);
        Assert.Equal(before, Snapshot());
    }

    [Theory]
    [InlineData(AppRoles.Instructor)]
    [InlineData(AppRoles.Student)]
    [InlineData(AppRoles.ProgramCoordinator)]
    public async Task Only_admin_can_write(string role) => await AssertNoWrite(await Client(role), HttpStatusCode.Forbidden);

    [Fact]
    public async Task Anonymous_visitor_is_sent_to_sign_in_and_cannot_write()
    {
        var response = await _app.Browser().GetAsync(PageUrl);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/User/Login", response.Headers.Location!.ToString());
        await AssertNoWrite(_app.Browser(), HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Admin_without_the_antiforgery_token_cannot_write() =>
        await AssertNoWrite(_app.Browser(_app.AddUser(AppRoles.Admin)), HttpStatusCode.BadRequest);

    [Fact]
    public async Task Get_requests_do_not_write()
    {
        var program = AddProgram();
        var id = AddPlo(program);
        var before = Snapshot();
        var client = await Client(AppRoles.Admin);
        const string fields = "code=X&TitleEn=X&TitleAr=X&DescriptionEn=X&DescriptionAr=X";
        foreach (var url in new[] { $"{CreateUrl}?programId={program}&{fields}", $"{EditUrl}?id={id}&{fields}", $"{DeleteUrl}?id={id}" })
        {
            Assert.False((await client.GetAsync(url)).IsSuccessStatusCode);
        }
        Assert.Equal(before, Snapshot());
    }
}
