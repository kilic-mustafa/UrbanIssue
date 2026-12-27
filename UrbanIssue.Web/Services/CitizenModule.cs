namespace UrbanIssue.Web.Services;

/// <summary>
/// Registers the services of the citizen side. Owner: Mustafa.
/// Add new citizen-side services here, not in Program.cs.
/// </summary>
public static class CitizenModule
{
    public static IServiceCollection AddCitizenModule(this IServiceCollection services)
    {
        services.AddHttpClient("UrbanAssistant", client => client.Timeout = TimeSpan.FromSeconds(9));
        services.AddScoped<UrbanAssistant>();
        services.AddScoped<AssistantChat>();
        services.AddHostedService<AssistantCleanup>();
        services.AddScoped<CityService>();
        services.AddScoped<RoutingService>();
        services.AddScoped<IncidentReportService>();
        services.AddScoped<IncidentMessageService>();
        services.AddScoped<IncidentCommentService>();
        return services;
    }
}
