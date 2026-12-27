using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using UrbanIssue.Web.Data;

namespace UrbanIssue.Tests.Infrastructure;

/// <summary>
/// The real application on the real test database. The app migrates and seeds the database at startup
/// (including the demo data and photos), exactly like in Development.
/// </summary>
public class AppFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AdminEmail = "admin@urbanissue.io";
    public const string AdminPassword = "Admin-test1";
    public const string DemoPassword = "Demo-test1";

    public const string CitizenEmail = "elif@example.com";
    public const string InstitutionEmail = "ahmet@mbb.urbanissue.io";

    /// <summary>Uploaded files of the tests go here instead of the real wwwroot.</summary>
    public string UploadsRoot { get; } = Path.Combine(Path.GetTempPath(), "urbanissue-tests-" + Guid.NewGuid().ToString("N"));

    public async ValueTask InitializeAsync() => await TestDatabase.ResetOnceAsync();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        Directory.CreateDirectory(UploadsRoot);

        builder.UseEnvironment("Development");
        builder.UseWebRoot(UploadsRoot);

        builder.UseSetting("ConnectionStrings:Default", TestDatabase.ConnectionString);
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("Seed:AdminEmail", AdminEmail);
        builder.UseSetting("Seed:AdminPassword", AdminPassword);
        builder.UseSetting("Seed:DemoData", "true");
        builder.UseSetting("Seed:DemoPassword", DemoPassword);
        // tests never call the AI service, whatever key the developer has configured
        builder.UseSetting("Ai:ApiKey", "");
        builder.UseSetting("GEMINI_API_KEY", "");
        builder.UseSetting("Seed:DemoPhotosPath", Path.Combine(TestDatabase.RepoRoot, "docs", "ui-demo", "img", "photos"));

        builder.ConfigureServices(services =>
        {
            // Open sessions are re-validated on every request in tests (production: once a minute)
            services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.Zero);
        });
    }

    /// <summary>A client that keeps cookies and does not follow redirects (so tests can see them).</summary>
    public HttpClient CreateBrowser()
        => CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

    /// <summary>Runs a block with a scoped database context.</summary>
    public async Task WithDbAsync(Func<AppDbContext, Task> action)
    {
        using var scope = Services.CreateScope();
        await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    public async Task<T> WithDbAsync<T>(Func<AppDbContext, Task<T>> action)
    {
        using var scope = Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    async ValueTask IAsyncDisposable.DisposeAsync()
    {
        await base.DisposeAsync();
        try { Directory.Delete(UploadsRoot, recursive: true); } catch (IOException) { /* temp folder, best effort */ }
    }
}

[CollectionDefinition(Name)]
public class IntegrationCollection : ICollectionFixture<AppFactory>
{
    public const string Name = "integration";
}
