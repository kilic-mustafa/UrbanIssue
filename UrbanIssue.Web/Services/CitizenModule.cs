namespace UrbanIssue.Web.Services;

/// <summary>
/// Registers the services of the citizen side. Owner: Mustafa.
/// Add new citizen-side services here, not in Program.cs.
/// </summary>
public static class CitizenModule
{
    public static IServiceCollection AddCitizenModule(this IServiceCollection services)
    {
        services.AddScoped<RoutingService>();
        services.AddScoped<IncidentReportService>();
        services.AddScoped<IncidentMessageService>();
        services.AddScoped<IncidentCommentService>();
        return services;
    }
}
