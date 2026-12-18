using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using Microsoft.EntityFrameworkCore;
using OBE.Models;
using OBE.Security;

var builder = WebApplication.CreateBuilder(args);

// OBE-03: the connection string comes only from configuration
// (User Secrets in Development, environment variable ConnectionStrings__MvcTest elsewhere).
var connectionString = builder.Configuration.GetConnectionString("MvcTest");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Connection string 'MvcTest' is not configured. Set it with " +
        "'dotnet user-secrets set \"ConnectionStrings:MvcTest\" \"<connection string>\"' " +
        "or the environment variable 'ConnectionStrings__MvcTest'.");
}

// Add services to the container.
builder.Services.AddControllersWithViews(options =>
{
    // OBE-01: every endpoint requires an authenticated user unless marked [AllowAnonymous].
    var requireAuthenticated = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build();
    options.Filters.Add(new AuthorizeFilter(requireAuthenticated));

    // OBE-11: validate antiforgery tokens on all unsafe HTTP methods (POST/PUT/PATCH/DELETE).
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
});

// OBE-11: fetch() calls send the token in this header.
builder.Services.AddAntiforgery(options => options.HeaderName = "RequestVerificationToken");

builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlServer(connectionString));

// OBE-02: password hashing (PBKDF2, ASP.NET Core Identity format).
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddScoped<UserPasswordService>();
// Phase 16.1: read-only course-program scope (program_courses is authoritative, IP16-D1).
builder.Services.AddScoped<OBE.Services.CourseProgramScope>();
// Stage 2: Admin-only curriculum import (Dataset V1.5 -> SE). Off unless CurriculumImport:Enabled is supplied for the run.
builder.Services.Configure<OBE.Services.CurriculumImport.CurriculumImportOptions>(
    builder.Configuration.GetSection(OBE.Services.CurriculumImport.CurriculumImportOptions.Section));
builder.Services.AddScoped<OBE.Services.CurriculumImport.CurriculumImportService>();

// OpenAI Chat Integration
builder.Services.AddHttpClient<OBE.Services.OpenAIChatService>(client =>
{
    client.BaseAddress = new Uri("https://api.openai.com/v1/");
    client.Timeout = TimeSpan.FromSeconds(60);
});

// AI assistant (AssistantController): Google Gemini. The key comes from configuration (Gemini:ApiKey) and is sent
// only in a request header. That header is hidden in the HttpClient logs, and redirects are off so it is never
// forwarded to another address. OpenAIChatService above is kept, but nothing uses it.
builder.Services.AddHttpClient<OBE.Services.GeminiChatService>(client =>
{
    client.BaseAddress = new Uri("https://generativelanguage.googleapis.com/v1beta/");
    client.Timeout = TimeSpan.FromSeconds(60);
    client.MaxResponseContentBufferSize = 1024 * 1024;
})
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false })
    .RedactLoggedHeaders(new[] { OBE.Services.GeminiChatService.ApiKeyHeader });

// OBE-01: cookie authentication with claims.
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/User/Login";
        options.AccessDeniedPath = "/User/Login";
        options.Cookie.Name = "OBE.Auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;
        options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
        options.SlidingExpiration = true;

        // fetch() POSTs must get a real 401/403 instead of a redirect to an HTML page
        // (a followed redirect would look like a successful response to the scripts).
        options.Events.OnRedirectToLogin = context =>
        {
            if (HttpMethods.IsGet(context.Request.Method))
                context.Response.Redirect(context.RedirectUri);
            else
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        };
        options.Events.OnRedirectToAccessDenied = context =>
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        };
        // NEW-01: the role and active state were read only at login and then kept in the (sliding) cookie,
        // so SetRole or is_active = 0 never reached a user who was already signed in. Each request now checks
        // the users row: a deleted or deactivated account, or a changed role, ends the cookie and the user
        // must log in again (and then gets the current role). Same rules as Login (IsActive == false is rejected).
        options.Events.OnValidatePrincipal = async context =>
        {
            var idValue = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
            var cookieRole = context.Principal?.FindFirstValue(ClaimTypes.Role);
            var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
            var account = int.TryParse(idValue, out var userId)
                ? await db.Users.AsNoTracking()
                    .Where(u => u.Id == userId)
                    .Select(u => new { u.IsActive, u.Role })
                    .FirstOrDefaultAsync()
                : null;
            if (account == null || account.IsActive == false || AppRoles.Normalize(account.Role) != cookieRole)
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            }
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(AppPolicies.AdminOnly, p => p.RequireRole(AppRoles.Admin));
    options.AddPolicy(AppPolicies.AdminOrInstructor, p => p.RequireRole(AppRoles.Admin, AppRoles.Instructor));
});

builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromMinutes(30); // مدة بقاء البيانات
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});
// NEW-10: POST /User/Login had no throttling, so a password could be guessed with unlimited requests.
// In-memory fixed window per client IP: 10 login attempts per minute; more are rejected with 429 and Retry-After.
// Only the Login POST opts in ([EnableRateLimiting] in UserController); no other endpoint is limited.
// (NEW-13 adds a second policy for the Register POST below.)
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(OBE.Controllers.UserController.LoginRateLimitPolicy, httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
    // NEW-13: POST /User/Register is anonymous and had no limit: every request runs two lookups and, when valid,
    // a PBKDF2 hash and an insert, so one client could create accounts (or probe registered emails) without bound.
    // Same per-IP fixed window as Login, but registration is rare: 10 attempts per 10 minutes.
    options.AddPolicy(OBE.Controllers.UserController.RegisterRateLimitPolicy, httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(10),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
    options.OnRejected = async (context, cancellationToken) =>
    {
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            context.HttpContext.Response.Headers.RetryAfter =
                ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        context.HttpContext.Response.ContentType = "text/plain; charset=utf-8";
        await context.HttpContext.Response.WriteAsync(
            // NEW-13: shared by the Login and Register policies, so the text names neither; Retry-After has the exact wait.
            "Too many attempts. Please wait a few minutes and try again.", cancellationToken);
    };
});
var app = builder.Build();

// OBE-02 (optional, opt-in): hash all remaining plaintext passwords once at startup.
// Enable with configuration key Security:MigrateLegacyPasswordsOnStartup=true.
if (app.Configuration.GetValue<bool>("Security:MigrateLegacyPasswordsOnStartup"))
{
    using var scope = app.Services.CreateScope();
    var migrated = scope.ServiceProvider.GetRequiredService<UserPasswordService>().MigrateAllLegacyPasswords();
    app.Logger.LogInformation("Legacy password migration: {Count} account(s) re-hashed.", migrated);
}

// Configure the HTTP request pipeline.
// Phase 6: unexpected exceptions are logged server-side by the exception handler middleware, and the user only gets
// the generic /Home/Error page (status 500) in every environment. The developer exception page (stack trace, SQL
// text, request and configuration details) used to be shown in Development, which every launch profile uses.
// It is now shown only when explicitly enabled for local debugging:
//   dotnet user-secrets set "ErrorHandling:ShowDeveloperExceptionPage" "true"   (Development environment only)
if (app.Environment.IsDevelopment() && app.Configuration.GetValue<bool>("ErrorHandling:ShowDeveloperExceptionPage"))
{
    app.UseDeveloperExceptionPage();
}
else
{
    app.UseExceptionHandler("/Home/Error");
}
if (!app.Environment.IsDevelopment())
{
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
// NEW-10: after UseRouting so the endpoint's [EnableRateLimiting] policy is visible.
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseSession();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=User}/{action=Login}/{id?}");

app.Run();
