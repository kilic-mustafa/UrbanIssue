using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using UrbanIssue.Web.Controllers;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.WebEncoders;
using System.Text.Encodings.Web;
using System.Text.Unicode;
using UrbanIssue.Web;
using UrbanIssue.Web.Data;
using UrbanIssue.Web.Helpers;
using UrbanIssue.Web.Models;
using UrbanIssue.Web.Services;

// NOTE: This file is shared and does not change after Phase 0 (PROJECT_PLAN 12.0).
// New services are registered in CitizenModule.cs (Mustafa) or PanelModule.cs (Ertuğrul).

var builder = WebApplication.CreateBuilder(args);

const long MaxRequestBytes = 25 * 1024 * 1024;

// ---------------- Database ----------------
var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException(
        "ConnectionStrings:Default is missing. Copy appsettings.Development.example.json to appsettings.Development.json and fill it in.");
builder.Services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));

// ---------------- Identity ----------------
builder.Services
    .AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        options.User.RequireUniqueEmail = true;

        // At least 8 characters, a letter and a digit (the letter rule is LetterRequiredPasswordValidator)
        options.Password.RequiredLength = 8;
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireNonAlphanumeric = false;

        // 5 wrong attempts lock the account for 5 minutes
        options.Lockout.AllowedForNewUsers = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
    })
    .AddEntityFrameworkStores<AppDbContext>()
    .AddSignInManager<AppSignInManager>()
    .AddClaimsPrincipalFactory<AppUserClaimsPrincipalFactory>()
    .AddErrorDescriber<LocalizedIdentityErrorDescriber>()
    .AddPasswordValidator<LetterRequiredPasswordValidator>();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.Cookie.Name = "UrbanIssue.Auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.ExpireTimeSpan = TimeSpan.FromDays(14);
    options.SlidingExpiration = true;
});

// Deactivated users are signed out of open sessions within one minute
builder.Services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.FromMinutes(1));

// ---------------- Localization (TR default + EN, culture cookie) ----------------
builder.Services.AddLocalization(options => options.ResourcesPath = "Resources");
builder.Services.Configure<RequestLocalizationOptions>(options =>
{
    options.DefaultRequestCulture = new RequestCulture("tr-TR");
    options.SupportedCultures = CultureHelper.SupportedCultures;
    options.SupportedUICultures = CultureHelper.SupportedCultures;
    options.RequestCultureProviders = [new CookieRequestCultureProvider()];
});

// Razor must not turn Turkish letters into &#x15F; style entities (bigger pages, unreadable markup)
builder.Services.Configure<WebEncoderOptions>(options =>
    options.TextEncoderSettings = new TextEncoderSettings(UnicodeRanges.All));

// ---------------- MVC ----------------
builder.Services
    .AddControllersWithViews(options =>
    {
        options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
        options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
    })
    .AddViewLocalization()
    .AddDataAnnotationsLocalization(options =>
        options.DataAnnotationLocalizerProvider = (_, factory) => factory.Create(typeof(SharedResource)));

builder.Services.AddOptions<MvcOptions>()
    .Configure<IStringLocalizerFactory>((options, factory) =>
    {
        var localizer = factory.Create(typeof(SharedResource));
        var provider = options.ModelBindingMessageProvider;
        provider.SetValueMustNotBeNullAccessor(_ => localizer["Validation_Required"]);
        provider.SetValueIsInvalidAccessor(_ => localizer["Validation_Invalid"]);
        provider.SetAttemptedValueIsInvalidAccessor((_, _) => localizer["Validation_Invalid"]);
        provider.SetUnknownValueIsInvalidAccessor(_ => localizer["Validation_Invalid"]);
    });

builder.Services.AddAntiforgery(options => options.HeaderName = "RequestVerificationToken");
builder.Services.Configure<FormOptions>(options => options.MultipartBodyLengthLimit = MaxRequestBytes);
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = MaxRequestBytes);

builder.Services.AddHttpContextAccessor();

// ---------------- Shared services ----------------
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<PhotoStorageService>();
builder.Services.AddScoped<NotificationService>();
builder.Services.AddScoped<IncidentHistoryService>();
builder.Services.AddScoped<IncidentDetailsService>();
builder.Services.AddScoped<ExploreService>();
builder.Services.AddScoped<DbSeeder>();

// ---------------- Modules (each owner registers their own services there) ----------------
builder.Services.AddCitizenModule();
builder.Services.AddPanelModule();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(GuestAssistantController.RateLimit, context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = GuestAssistantController.RequestsPerMinute, Window = TimeSpan.FromMinutes(1) }));
    options.AddPolicy(NearbyController.RateLimit, context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = NearbyController.RequestsPerMinute, Window = TimeSpan.FromMinutes(1) }));
    options.AddPolicy(AssistantController.RateLimit, context => RateLimitPartition.GetFixedWindowLimiter(
        context.User.GetUserId() ?? "anonymous",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = AssistantController.RequestsPerMinute, Window = TimeSpan.FromMinutes(1) }));
});

var app = builder.Build();

if (app.Environment.IsDevelopment() && app.Configuration.GetValue<bool>("Urban:LocalPostgres"))
{
    try
    {
        await LocalPostgres.EnsureReadyAsync(connectionString);
    }
    catch (Exception e) when (e is Npgsql.NpgsqlException or IOException or InvalidOperationException or System.ComponentModel.Win32Exception)
    {
        Console.Error.WriteLine($"PostgreSQL startup failed: {e.Message} ({e.GetBaseException().Message})");
        Environment.ExitCode = 1;
        return;
    }
}

// Create or update the database (Development convenience) and add the start data
await using (var scope = app.Services.CreateAsyncScope())
{
    if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
    {
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
    }
    await scope.ServiceProvider.GetRequiredService<DbSeeder>().SeedAsync();
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseStatusCodePagesWithReExecute("/Home/StatusCode", "?code={0}");
app.UseHttpsRedirection();
app.UseStaticFiles(); // runtime uploads (wwwroot/uploads)
app.UseRouting();
app.UseRequestLocalization();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}");

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

if (app.Environment.IsDevelopment() && app.Configuration.GetValue<bool>("Urban:OpenBrowser"))
{
    app.Lifetime.ApplicationStarted.Register(() =>
    {
        var url = app.Urls.FirstOrDefault(u => u == "http://localhost:5106");
        if (url == null) return;
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (System.ComponentModel.Win32Exception) { app.Logger.LogWarning("Open {Url} in your browser.", url); }
    });
}

app.Run();

/// <summary>Makes the entry point visible to WebApplicationFactory in the test project.</summary>
public partial class Program;
