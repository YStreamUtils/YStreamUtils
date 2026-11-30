using System.Reflection;
using YStreamUtils.Web.Endpoints;

namespace YStreamUtils.Web.Extensions;

public static class EndpointExtensions
{
    public static WebApplication UseDefaultEndpoints(this WebApplication app)
    {
        
        var apiGroup = app.MapGroup("/api");
        apiGroup.AddSettingsService();
        apiGroup.AddPluginService();
        apiGroup.AddScriptsEndpoints();
        apiGroup.AddLibraryEndpoints();
        apiGroup.AddEventBusEndpoints();
        apiGroup.AddAuthEndpoints();
        apiGroup.AddEnvironmentEndpoints();

        apiGroup.MapGet("/health", () => Results.Ok(new { Status = "Healthy" }));
        apiGroup.MapGet("/version", () => Results.Ok(new { Assembly.GetExecutingAssembly().GetName().Version }));
        return app;
    }
}