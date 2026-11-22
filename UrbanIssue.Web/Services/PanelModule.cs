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
        services.AddScoped<InstitutionAdminService>();
        services.AddScoped<InstitutionUserAdminService>();
        services.AddScoped<CategoryAdminService>();
        services.AddScoped<RoutingRuleAdminService>();
        services.AddScoped<IncidentAdminService>();
        services.AddScoped<CitizenAdminService>();
        return services;
    }
}
