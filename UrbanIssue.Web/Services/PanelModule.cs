namespace UrbanIssue.Web.Services;

/// <summary>
/// Registers the services of the institution and admin panels. Owner: Ertuğrul.
/// Add new panel services here, not in Program.cs.
/// </summary>
public static class PanelModule
{
    public static IServiceCollection AddPanelModule(this IServiceCollection services)
    {
        services.AddScoped<IncidentManagementService>();
        services.AddScoped<StatsService>();
        return services;
    }
}
