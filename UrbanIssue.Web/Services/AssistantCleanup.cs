using Microsoft.EntityFrameworkCore;
using UrbanIssue.Web.Data;

namespace UrbanIssue.Web.Services;

/// <summary>Once a day, deletes assistant conversations older than <see cref="Days"/> days (privacy notice).</summary>
public class AssistantCleanup(IServiceScopeFactory scopes, TimeProvider time, ILogger<AssistantCleanup> logger) : BackgroundService
{
    public const int Days = 90;

    public static Task<int> DeleteOldAsync(AppDbContext db, DateTime now, CancellationToken ct)
    {
        var limit = now.AddDays(-Days);
        return db.AssistantTurns.Where(t => t.CreatedAt < limit).ExecuteDeleteAsync(ct);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken); // let the start-up finish first
            while (true)
            {
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    await DeleteOldAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(), time.GetUtcNow().UtcDateTime, stoppingToken);
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    logger.LogWarning(e, "Old assistant conversations could not be deleted; trying again tomorrow.");
                }
                await Task.Delay(TimeSpan.FromDays(1), stoppingToken);
            }
        }
        catch (OperationCanceledException)
        {
            // the application is stopping
        }
    }
}
