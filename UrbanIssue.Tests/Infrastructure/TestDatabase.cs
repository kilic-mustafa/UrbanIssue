using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using UrbanIssue.Web.Data;

namespace UrbanIssue.Tests.Infrastructure;

/// <summary>
/// The integration tests run against a real PostgreSQL database that is dropped and recreated at the start of every run.
/// The connection comes from URBANISSUE_TEST_CONNECTION or is derived from UrbanIssue.Web/appsettings.Development.json
/// (same server, database "urbanissue_test"). The database name must end with "_test".
/// </summary>
public static class TestDatabase
{
    public const string DefaultName = "urbanissue_test";

    private static readonly Lazy<string> ConnectionStringLazy = new(Resolve);
    private static readonly SemaphoreSlim ResetLock = new(1, 1);
    private static bool _reset;

    public static string ConnectionString => ConnectionStringLazy.Value;

    /// <summary>Repository root (the folder that contains UrbanIssue.slnx).</summary>
    public static string RepoRoot { get; } = FindRepoRoot();

    /// <summary>Drops and recreates the test database once per test run (the app then migrates and seeds it on startup).</summary>
    public static async Task ResetOnceAsync()
    {
        await ResetLock.WaitAsync();
        try
        {
            if (_reset) return;
            var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(ConnectionString).Options;
            await using var db = new AppDbContext(options);
            await db.Database.EnsureDeletedAsync();
            _reset = true;
        }
        finally
        {
            ResetLock.Release();
        }
    }

    private static string Resolve()
    {
        var fromEnvironment = Environment.GetEnvironmentVariable("URBANISSUE_TEST_CONNECTION");
        NpgsqlConnectionStringBuilder builder;

        if (!string.IsNullOrWhiteSpace(fromEnvironment))
        {
            builder = new NpgsqlConnectionStringBuilder(fromEnvironment);
        }
        else
        {
            var settingsPath = Path.Combine(RepoRoot, "UrbanIssue.Web", "appsettings.Development.json");
            if (!File.Exists(settingsPath))
            {
                throw new InvalidOperationException("appsettings.Development.json was not found. Create it from appsettings.Development.example.json or set URBANISSUE_TEST_CONNECTION.");
            }

            using var json = JsonDocument.Parse(File.ReadAllText(settingsPath), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip });
            if (!json.RootElement.TryGetProperty("ConnectionStrings", out var strings) || !strings.TryGetProperty("Default", out var value))
            {
                throw new InvalidOperationException("ConnectionStrings:Default is missing in appsettings.Development.json (or set URBANISSUE_TEST_CONNECTION).");
            }
            builder = new NpgsqlConnectionStringBuilder(value.GetString());
            builder.Database = DefaultName;
        }

        if (string.IsNullOrEmpty(builder.Database) || !builder.Database.EndsWith("_test", StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"The test database name must end with \"_test\" (found \"{builder.Database}\"). Tests drop this database.");
        }
        return builder.ConnectionString;
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "UrbanIssue.slnx"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("UrbanIssue.slnx was not found above the test output folder.");
    }
}
