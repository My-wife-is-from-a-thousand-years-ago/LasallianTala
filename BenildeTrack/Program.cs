using BenildeTrack.Data;
using BenildeTrack.Models;
using BenildeTrack.Services;
using BenildeTrack.Services.Tala;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// Database: SQLite file. The connection string comes from appsettings.json.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
builder.Services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(connectionString));

// Login system (Identity). AddRoles lets us use Student / Professor / Admin roles.
builder.Services.AddDefaultIdentity<ApplicationUser>(options => options.SignIn.RequireConfirmedAccount = false)
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>();

    // FIX: log users out right away when an admin changes or deletes their account
builder.Services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.Zero);

// FIX: send relative login redirects, so logout/Back don't go to http://localhost:5246 (unreachable in Codespaces)
builder.Services.ConfigureApplicationCookie(options =>
{
    static string Relative(string uri) =>
        Uri.TryCreate(uri, UriKind.Absolute, out var absolute) ? absolute.PathAndQuery : uri;

    options.Events.OnRedirectToLogin = context =>
    {
        context.Response.Redirect(Relative(context.RedirectUri));
        return Task.CompletedTask;
    };
    options.Events.OnRedirectToAccessDenied = context =>
    {
        context.Response.Redirect(Relative(context.RedirectUri));
        return Task.CompletedTask;
    };
});

// FIX: trust the address headers Codespaces adds, so the app knows the real URL
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

// MVC. The filter makes every POST need an anti-forgery token (protects forms from forged requests).
builder.Services.AddControllersWithViews(options =>
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));

// The built-in "Delete personal data" page skips our delete rules (a professor's subjects, a student's records).
// Only admins may open it; everyone else asks an admin, who deletes accounts from the dashboard.
builder.Services.AddAuthorization(options => options.AddPolicy("AdminOnly", policy => policy.RequireRole(AppRoles.Admin)));
// Sign-up is closed too: only admins create accounts (Accounts page).
builder.Services.AddRazorPages(options =>
{
    options.Conventions.AuthorizeAreaPage("Identity", "/Account/Manage/DeletePersonalData", "AdminOnly");
    options.Conventions.AuthorizeAreaPage("Identity", "/Account/Register", "AdminOnly");
    options.Conventions.AuthorizeAreaPage("Identity", "/Account/RegisterConfirmation", "AdminOnly");
    options.Conventions.AuthorizeAreaPage("Identity", "/Account/ExternalLogin", "AdminOnly");

    // Slows down password guessing: at most 10 login requests per minute from one address.
    options.Conventions.AddAreaPageApplicationModelConvention("Identity", "/Account/Login",
        page => page.EndpointMetadata.Add(new EnableRateLimitingAttribute("login")));
});

// Every Tala question costs Gemini quota, so each user gets 10 questions per minute.
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("tala", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.Identity?.Name ?? "anonymous",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));
    // Photos are heavier (more quota, more data sent to Google), so they get a tighter limit: 5 per minute per user.
    options.AddPolicy("tala-image", context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.Identity?.Name ?? "anonymous",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1) }));
    options.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));
});

// Our own classes. Controllers receive them through their constructors.
builder.Services.AddScoped<StandingService>();
builder.Services.AddScoped<HandbookService>();
builder.Services.AddScoped<ExcuseService>();
builder.Services.AddScoped<FileStorage>();
builder.Services.AddScoped<TalaService>();
builder.Services.AddHttpClient<GeminiClient>(client => client.Timeout = TimeSpan.FromSeconds(30));

var app = builder.Build();

// FIX: read the Codespaces address headers (development only)
if (app.Environment.IsDevelopment())
{
    app.UseForwardedHeaders();
}

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

// Security headers on every response. Razor already HTML-encodes everything it prints and EF Core sends
// every query with parameters (no SQL is built from text), so these are a second line of defense:
//   - Content-Security-Policy: the browser only runs scripts, styles and images from this site,
//     so injected <script src="https://evil..."> or <iframe> tags do nothing.
//   - nosniff: an uploaded file can never be run as a script.
var connectSources = app.Environment.IsDevelopment() ? "'self' ws: wss:" : "'self'"; // ws: = hot reload while developing
app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers["Content-Security-Policy"] =
        "default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; " +
        "img-src 'self' data:; connect-src " + connectSources + "; object-src 'none'; base-uri 'self'; " +
        "form-action 'self'; frame-ancestors 'none'";
    headers["X-Content-Type-Options"] = "nosniff";
    headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    await next();
});

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

// The front door is the dashboard. Visitors who are not logged in are sent to the login page.
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Dashboard}/{action=Index}/{id?}");
app.MapRazorPages(); // the login/register pages that come with --auth Individual

// Apply migrations, create the roles and the first admin (see Data/SeedData.cs).
using (var scope = app.Services.CreateScope())
{
    await SeedData.InitializeAsync(scope.ServiceProvider);
}

app.Run();
