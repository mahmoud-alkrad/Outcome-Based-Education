using System.Net;
using System.Text.RegularExpressions;
using OBE.Models;
using OBE.Security;
using OBE.Validation;
using static OBE.Tests.TestApp;

namespace OBE.Tests;

/// <summary>
/// The searchable student and course lists of the section dialogs. These tests cover what the server sends (the texts that
/// are searched, the labels, who is listed) and what it accepts. They do not run JavaScript: filtering, the keyboard and
/// clearing a choice while typing happen in obe-ui.js (searchSelect) and need a browser.
/// </summary>
public sealed class CourseSectionSearchTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    private sealed record Option(string Value, string Search, string Label);

    private int AddProgram(string code) => _app.Db(db =>
    {
        var program = new OBE.Models.Program { Code = code, NameEn = "Program " + code, NameAr = "برنامج" };
        db.Programs.Add(program);
        db.SaveChanges();
        return program.Id;
    });

    private User AddStudent(string nameEn, string nameAr, string email, int? programId = null, bool active = true)
    {
        var id = _app.AddUser(AppRoles.Student, programId).Id;
        return _app.Db(db =>
        {
            var user = db.Users.Single(u => u.Id == id);
            (user.NameEn, user.NameAr, user.Email, user.IsActive) = (nameEn, nameAr, email, active);
            db.SaveChanges();
            return user;
        });
    }

    private int AddCourse(string code, string nameEn, string nameAr) => _app.Db(db =>
    {
        var course = new Course { Code = code, NameEn = nameEn, NameAr = nameAr };
        db.Courses.Add(course);
        db.SaveChanges();
        return course.Id;
    });

    /// <summary>A section, and optionally the program its course belongs to.</summary>
    private int AddSection(int? programId = null)
    {
        var (courseId, _) = _app.AddCourse("Course", _app.AddUser(AppRoles.Instructor));
        return _app.Db(db =>
        {
            if (programId != null)
            {
                db.ProgramCourses.Add(new ProgramCourse { CourseId = courseId, ProgramId = programId.Value });
                db.SaveChanges();
            }
            return db.CourseSections.Single(s => s.CourseId == courseId).Id;
        });
    }

    private async Task<string> Page(string url, bool arabic = false)
    {
        var response = await _app.Browser(_app.AddUser(AppRoles.Admin), arabic).GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadAsStringAsync();
    }

    private static string SelectTag(string page, string id) =>
        WebUtility.HtmlDecode(Regex.Match(page, $"<select[^>]* id=\"{id}\"[^>]*>").Value);

    /// <summary>The choices of a searchable list, without its first, empty option.</summary>
    private static List<Option> Options(string page, string id)
    {
        var body = Regex.Match(page, $"<select[^>]* id=\"{id}\"[^>]*>(.*?)</select>", RegexOptions.Singleline).Groups[1].Value;
        return Regex.Matches(body, "<option value=\"([^\"]+)\"[^>]*? data-search=\"([^\"]*)\">([^<]*)</option>")
            .Select(m => new Option(m.Groups[1].Value, WebUtility.HtmlDecode(m.Groups[2].Value), WebUtility.HtmlDecode(m.Groups[3].Value))).ToList();
    }

    private string Records() => _app.Db(db =>
        string.Join(",", db.CourseEnrollments.OrderBy(e => e.Id).Select(e => $"{e.StudentId}:{e.CourseSectionId}:{e.OutOfProgram}").ToList())
        + "|" + string.Join(",", db.CourseSections.OrderBy(s => s.Id).Select(s => $"{s.CourseId}:{s.SectionNumber}").ToList()));

    [Theory]
    [InlineData(false, "Search by name or email", "No matching students", "Ahmad Ali — a.ali@example.test")]
    [InlineData(true, "ابحث بالاسم أو البريد الإلكتروني", "لا يوجد طلاب مطابقون", "أحمد علي — a.ali@example.test")]
    public async Task Student_is_searchable_by_both_names_and_email(bool arabic, string placeholder, string empty, string label)
    {
        var student = AddStudent("Ahmad Ali", "أحمد علي", "a.ali@example.test");
        var page = await Page($"/CourseSection/Details/{AddSection()}", arabic);

        var select = SelectTag(page, "enrollStudent");
        Assert.Contains($"data-ui-search=\"{placeholder}\"", select);
        Assert.Contains($"data-ui-search-empty=\"{empty}\"", select);
        // Both languages and the email are searched whatever the interface language; the label follows it.
        Assert.Equal(new Option(student.Id.ToString(), "Ahmad Ali أحمد علي a.ali@example.test", label), Assert.Single(Options(page, "enrollStudent")));
    }

    [Theory]
    [InlineData(false, "Search by course code or name", "No matching courses", "SE101 — Programming")]
    [InlineData(true, "ابحث برمز المقرر أو اسمه", "لا توجد مقررات مطابقة", "SE101 — البرمجة")]
    public async Task Course_is_searchable_by_code_and_both_names(bool arabic, string placeholder, string empty, string label)
    {
        var courseId = AddCourse("SE101", "Programming", "البرمجة");
        var page = await Page("/CourseSection/Index", arabic);

        var select = SelectTag(page, "sectionCourse");
        Assert.Contains($"data-ui-search=\"{placeholder}\"", select);
        Assert.Contains($"data-ui-search-empty=\"{empty}\"", select);
        Assert.Equal(new Option(courseId.ToString(), "SE101 Programming البرمجة", label), Assert.Single(Options(page, "sectionCourse")));
    }

    [Fact]
    public async Task Courses_keep_their_order_by_code()
    {
        foreach (var code in new[] { "SE300", "CS100", "SE101" }) AddCourse(code, "Course " + code, "مقرر");
        var labels = Options(await Page("/CourseSection/Index"), "sectionCourse").Select(o => o.Label.Split(' ')[0]);
        Assert.Equal(new[] { "CS100", "SE101", "SE300" }, labels);
    }

    [Fact]
    public async Task Text_in_a_name_cannot_break_out_of_the_page()
    {
        AddStudent("\"><script>alert(1)</script>", "اسم", "x@example.test");
        var page = await Page($"/CourseSection/Details/{AddSection()}");
        Assert.DoesNotContain("<script>alert(1)", page);
        Assert.Equal("\"><script>alert(1)</script> اسم x@example.test", Assert.Single(Options(page, "enrollStudent")).Search);
    }

    [Fact]
    public async Task Only_active_students_outside_the_section_are_listed()
    {
        var sectionId = AddSection();
        var listed = AddStudent("Listed", "ظاهر", "listed@example.test");
        AddStudent("Inactive", "معطل", "inactive@example.test", active: false);
        foreach (var role in new[] { AppRoles.Admin, AppRoles.Instructor, AppRoles.ProgramCoordinator }) _app.AddUser(role);
        // A record in the section counts whatever its status is.
        var withdrawn = AddStudent("Withdrawn", "منسحب", "withdrawn@example.test");
        _app.Db(db =>
        {
            var s = db.CourseSections.Single(x => x.Id == sectionId);
            db.CourseEnrollments.Add(new CourseEnrollment { StudentId = withdrawn.Id, CourseSectionId = s.Id, CourseId = s.CourseId, AcademicYear = s.AcademicYear, Semester = s.Semester, Status = EnrollmentStatuses.Withdrawn });
            return db.SaveChanges();
        });
        Assert.Equal(listed.Id.ToString(), Assert.Single(Options(await Page($"/CourseSection/Details/{sectionId}"), "enrollStudent")).Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("Ahmad Ali")]
    [InlineData("أحمد علي")]
    [InlineData("a.ali@example.test")]
    [InlineData("999999")]
    public async Task Typed_text_never_enrolls_a_student(string studentId)
    {
        AddStudent("Ahmad Ali", "أحمد علي", "a.ali@example.test");
        var sectionId = AddSection();
        var before = Records();
        var (client, _) = await _app.SignInAsync(_app.AddUser(AppRoles.Admin));
        var response = await client.PostAsync("/CourseSection/EnrollStudent", Form(("sectionId", sectionId), ("studentId", studentId)));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(before, Records());
    }

    [Theory]
    [InlineData("")]
    [InlineData("SE101")]
    [InlineData("البرمجة")]
    [InlineData("999999")]
    public async Task Typed_text_never_creates_a_section(string courseId)
    {
        AddCourse("SE101", "Programming", "البرمجة");
        var before = Records();
        var (client, _) = await _app.SignInAsync(_app.AddUser(AppRoles.Admin));
        var response = await client.PostAsync("/CourseSection/CreateSection", NewSection(courseId, _app.AddUser(AppRoles.Instructor).Id));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(before, Records());
    }

    [Fact]
    public async Task Listed_values_enroll_that_student_and_create_a_section_of_that_course()
    {
        var programId = AddProgram("SE");
        AddStudent("Ahmad Ali", "أحمد علي", "first@example.test", programId);
        var second = AddStudent("Ahmad Ali", "أحمد علي", "second@example.test", programId);
        var sectionId = AddSection(programId);
        var courseId = AddCourse("SE101", "Programming", "البرمجة");
        var (client, _) = await _app.SignInAsync(_app.AddUser(AppRoles.Admin));

        // Two students with the same name: the email tells them apart, and the value belongs to the right one.
        var student = Options(await Page($"/CourseSection/Details/{sectionId}"), "enrollStudent").Single(o => o.Label.Contains("second@example.test"));
        var enrolled = await client.PostAsync("/CourseSection/EnrollStudent", Form(("sectionId", sectionId), ("studentId", student.Value)));
        Assert.Equal(HttpStatusCode.OK, enrolled.StatusCode);
        Assert.Equal(second.Id, _app.Db(db => db.CourseEnrollments.Single().StudentId));

        var course = Options(await Page("/CourseSection/Index"), "sectionCourse").Single(o => o.Label.StartsWith("SE101"));
        var created = await client.PostAsync("/CourseSection/CreateSection", NewSection(course.Value, _app.AddUser(AppRoles.Instructor).Id));
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        Assert.Equal(1, _app.Db(db => db.CourseSections.Count(s => s.CourseId == courseId)));
    }

    [Fact]
    public async Task Student_outside_the_program_still_needs_the_exception()
    {
        var student = AddStudent("Ahmad Ali", "أحمد علي", "a.ali@example.test", AddProgram("CS"));
        var sectionId = AddSection(AddProgram("SE"));
        Assert.Matches($"<option value=\"{student.Id}\" data-in-program=\"0\"", await Page($"/CourseSection/Details/{sectionId}"));
        var (client, _) = await _app.SignInAsync(_app.AddUser(AppRoles.Admin));
        var response = await client.PostAsync("/CourseSection/EnrollStudent", Form(("sectionId", sectionId), ("studentId", student.Id)));
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(0, _app.Db(db => db.CourseEnrollments.Count()));
    }

    [Theory]
    [InlineData(AppRoles.Instructor)]
    [InlineData(AppRoles.Student)]
    [InlineData(AppRoles.ProgramCoordinator)]
    public async Task Other_roles_get_no_lists_and_cannot_save(string role)
    {
        var student = AddStudent("Ahmad Ali", "أحمد علي", "a.ali@example.test");
        var courseId = AddCourse("SE101", "Programming", "البرمجة");
        var sectionId = AddSection();
        var before = Records();
        var (client, _) = await _app.SignInAsync(_app.AddUser(role));
        foreach (var response in new[]
        {
            await client.GetAsync("/CourseSection/Index"),
            await client.GetAsync($"/CourseSection/Details/{sectionId}"),
            await client.PostAsync("/CourseSection/EnrollStudent", Form(("sectionId", sectionId), ("studentId", student.Id))),
            await client.PostAsync("/CourseSection/CreateSection", NewSection(courseId.ToString(), _app.AddUser(AppRoles.Instructor).Id))
        })
        {
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.DoesNotContain("a.ali@example.test", await response.Content.ReadAsStringAsync());
        }
        Assert.Equal(before, Records());
    }

    private static MultipartFormDataContent NewSection(string courseId, int instructorId) => Form(
        ("courseId", courseId), ("academicYear", "2026/2027"), ("semester", "First"), ("sectionNumber", "7"), ("instructorId", instructorId));
}
