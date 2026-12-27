using System.Diagnostics;
using System.Net.Sockets;
using Npgsql;

namespace UrbanIssue.Web.Data;

/// <summary>Development launcher only. Never initialize a cluster or stop a running server.</summary>
public static class LocalPostgres
{
    public static bool IsLocalDefault(NpgsqlConnectionStringBuilder settings) =>
        settings.Port == 5432 && settings.Database == "urbanissue" &&
        (string.Equals(settings.Host, "localhost", StringComparison.OrdinalIgnoreCase) || settings.Host == "127.0.0.1");

    public static async Task EnsureReadyAsync(string connectionString)
    {
        var settings = new NpgsqlConnectionStringBuilder(connectionString);
        if (!IsLocalDefault(settings)) return;

        settings.Pooling = false;
        settings.Timeout = 5;
        var data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "pgdata");
        try
        {
            await VerifyAsync(settings);
        }
        catch (NpgsqlException ex) when (ex.GetBaseException() is SocketException { SocketErrorCode: SocketError.ConnectionRefused })
        {
            var versionFile = Path.Combine(data, "PG_VERSION");
            if (!File.Exists(versionFile) || File.ReadAllText(versionFile).Trim() != "18")
                throw new InvalidOperationException($"Expected an existing PostgreSQL 18 cluster at {data}. No database was created.");

            var executable = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                "PostgreSQL", "18", "bin", "pg_ctl.exe");
            if (!File.Exists(executable)) throw new FileNotFoundException($"Missing {executable}");
            var log = Path.Combine(data, "server.log");
            Console.WriteLine($"Starting PostgreSQL 18 from {data} ...");
            var start = new ProcessStartInfo(executable)
            {
                UseShellExecute = false, CreateNoWindow = true,
                ArgumentList = { "start", "-D", data, "-l", log, "-w", "-t", "60" }
            };
            using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start pg_ctl.");
            await process.WaitForExitAsync();
            if (process.ExitCode != 0)
                throw new InvalidOperationException($"PostgreSQL did not start. Check {log} and port 5432.");
            await VerifyAsync(settings);
        }
        Console.WriteLine("PostgreSQL is ready. UrbanIssue schema verified.");
    }

    private static async Task VerifyAsync(NpgsqlConnectionStringBuilder settings)
    {
        await using var db = new NpgsqlConnection(settings.ConnectionString);
        await db.OpenAsync();
        await using var query = new NpgsqlCommand("""
            SELECT to_regclass('public."Incidents"') IS NOT NULL
               AND to_regclass('public."Institutions"') IS NOT NULL
               AND to_regclass('public."Organizations"') IS NULL
               AND to_regclass('public."RequestTransfers"') IS NULL
            """, db);
        if (await query.ExecuteScalarAsync() is not true)
            throw new InvalidOperationException("Unexpected database on port 5432. Expected UrbanIssue with Incidents and Institutions. Migration cancelled.");
    }
}
