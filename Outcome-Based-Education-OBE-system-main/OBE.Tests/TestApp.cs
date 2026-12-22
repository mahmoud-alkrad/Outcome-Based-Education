using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using OBE.Controllers;
using OBE.Models;
using OBE.Services;

namespace OBE.Tests;

/// <summary>
/// The real application (routing, cookies, policies, antiforgery, views) with two parts replaced:
/// the database is EF Core InMemory, and Gemini is <see cref="FakeGemini"/>. The environment is "Testing", so user
/// secrets are not loaded, and the connection string points to a host name that can never exist.
/// </summary>
public sealed class TestApp : WebApplicationFactory<AssistantController>
{
    public const string UnusableConnection = "Server=obe-tests.invalid;Database=none;Connect Timeout=1";
    private readonly string _databaseName = "obe-tests-" + Guid.NewGuid();
    private static int _next;

    public FakeGemini Gemini { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:MvcTest", UnusableConnection);
        builder.UseSetting("Gemini:ApiKey", "test-key");
        // Empty = the defaults in the code, whatever the environment of this computer sets.
        builder.UseSetting("Gemini:Model", "");
        builder.UseSetting("Gemini:CloModel", "");
        builder.UseSetting("Security:MigrateLegacyPasswordsOnStartup", "false");
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<DbContextOptions>();
            services.AddDbContext<AppDbContext>(options => options
                .UseInMemoryDatabase(_databaseName)
                .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning)));
            services.AddHttpClient<GeminiChatService>().ConfigurePrimaryHttpMessageHandler(() => Gemini);
        });
    }

    public T Db<T>(Func<AppDbContext, T> work)
    {
        using var scope = Services.CreateScope();
        return work(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    /// <summary>A new account, so each test has its own rate limit (the limiter is static and keyed by user id).</summary>
    public User AddUser(string role, int? programId = null) => Db(db =>
    {
        var id = 1000 + Interlocked.Increment(ref _next);
        var user = new User { Id = id, Email = $"user{id}@example.test", NameEn = "User " + id, NameAr = "مستخدم", Password = "x", Role = role, IsActive = true, ProgramId = programId };
        db.Users.Add(user);
        db.SaveChanges();
        return user;
    });

    /// <summary>A course with one CLO. When an instructor is given, they teach a section of it.</summary>
    public (int CourseId, int CloId) AddCourse(string name, User? instructor = null, bool ended = false, bool withSection = true) => Db(db =>
    {
        var course = new Course { Code = "C" + Interlocked.Increment(ref _next), NameEn = name, NameAr = "مقرر" };
        var clo = new CourseGoal { Course = course, Code = "CLO1", DescriptionEn = "Existing outcome of " + name, DescriptionAr = "مخرج موجود" };
        db.CourseGoals.Add(clo);
        db.SaveChanges();
        if (instructor != null)
        {
            var assignment = new CourseInstructor { CourseId = course.Id, InstructorId = instructor.Id, EndedAt = ended ? DateTime.UtcNow : null };
            db.CourseInstructors.Add(assignment);
            db.SaveChanges();
            if (withSection)
            {
                db.CourseSections.Add(new CourseSection { CourseId = course.Id, AcademicYear = "2026/2027", Semester = "First", SectionNumber = "1", CourseInstructorId = assignment.Id });
                db.SaveChanges();
            }
        }
        return (course.Id, clo.Id);
    });

    /// <summary>The sign-in cookie, issued by the application's own cookie handler.</summary>
    public string SignInCookie(User user)
    {
        var options = Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(CookieAuthenticationDefaults.AuthenticationScheme);
        var identity = new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()), new Claim(ClaimTypes.Name, user.NameEn),
            new Claim(ClaimTypes.Email, user.Email), new Claim(ClaimTypes.Role, user.Role!)
        }, CookieAuthenticationDefaults.AuthenticationScheme);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity),
            new AuthenticationProperties { IssuedUtc = DateTimeOffset.UtcNow, ExpiresUtc = DateTimeOffset.UtcNow.AddMinutes(30) },
            CookieAuthenticationDefaults.AuthenticationScheme);
        return $"{options.Cookie.Name}={options.TicketDataFormat.Protect(ticket)}";
    }

    public HttpClient Browser(User? user = null, bool arabic = false)
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false, HandleCookies = false
        });
        client.DefaultRequestHeaders.Add("Cookie",
            "obe-ui-lang=" + (arabic ? "ar" : "en") + (user == null ? "" : "; " + SignInCookie(user)));
        return client;
    }

    /// <summary>Loads a page every signed-in role may open, and keeps its antiforgery cookie and token.</summary>
    public async Task<(HttpClient Client, string Page)> SignInAsync(User user, bool arabic = false)
    {
        var client = Browser(user, arabic);
        var response = await client.GetAsync("/Home/Privacy");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var page = await response.Content.ReadAsStringAsync();

        var token = Regex.Match(page, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;
        Assert.NotEmpty(token);
        var antiforgeryCookie = response.Headers.GetValues("Set-Cookie").First(c => c.Contains("Antiforgery")).Split(';')[0];
        var cookies = client.DefaultRequestHeaders.GetValues("Cookie").Single();
        client.DefaultRequestHeaders.Remove("Cookie");
        client.DefaultRequestHeaders.Add("Cookie", cookies + "; " + antiforgeryCookie);
        client.DefaultRequestHeaders.Add("RequestVerificationToken", token);
        return (client, page);
    }

    public static MultipartFormDataContent Form(params (string Name, object Value)[] fields)
    {
        var form = new MultipartFormDataContent();
        foreach (var (name, value) in fields)
        {
            form.Add(new StringContent(value.ToString()!), name);
        }
        return form;
    }
}

/// <summary>Stands in for Google: records each request's model and body, and returns the prepared answer. Nothing leaves the process.</summary>
public sealed class FakeGemini : HttpMessageHandler
{
    private readonly object _lock = new();
    private readonly List<string> _requests = new();
    private readonly List<string> _models = new();

    public Func<HttpResponseMessage> Respond { get; set; } = () => Reply("Hello");

    public IReadOnlyList<string> Requests { get { lock (_lock) { return _requests.ToList(); } } }

    /// <summary>The model named in the URL of each request, in order.</summary>
    public IReadOnlyList<string> Models { get { lock (_lock) { return _models.ToList(); } } }

    // The client factory disposes the handlers it creates; this one is shared by the whole test.
    protected override void Dispose(bool disposing) { }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = await request.Content!.ReadAsStringAsync(cancellationToken);
        var model = Regex.Match(request.RequestUri!.AbsolutePath, "^/v1beta/models/([^/:]+):generateContent$").Groups[1].Value;
        lock (_lock) { _requests.Add(body); _models.Add(model); }
        return Respond();
    }

    public static HttpResponseMessage Reply(string text, string finishReason = "STOP") => new(HttpStatusCode.OK)
    {
        Content = new StringContent(JsonSerializer.Serialize(new
        {
            candidates = new[] { new { content = new { parts = new[] { new { text } } }, finishReason } }
        }), Encoding.UTF8, "application/json")
    };

    public static HttpResponseMessage Clos(params object[] clos) => Reply(JsonSerializer.Serialize(new { clos }));

    public static object Clo(string english, string category = "Skills", string level = "Apply", string arabic = "يطبق المفهوم") =>
        new { category, bloomLevel = level, descriptionEn = english, descriptionAr = arabic };
}
