using JetBrains.Annotations;
using YStreamUtils.Core.Models;

namespace YStreamUtils.Web.Endpoints;

[UsedImplicitly]
public record EnvironmentPlatformResponse(ApplicationPlatform Platform);

public static class EnvironmentEndpoints
{
    public static RouteGroupBuilder AddEnvironmentEndpoints(this RouteGroupBuilder builder)
    {
        var envGroup = builder.MapGroup("environment")
            .WithTags("Environment");

        envGroup.MapGet("/platform", () =>
            {
                var platformInfo = new EnvironmentPlatformResponse(ApplicationEnvironment.CurrentPlatform);

                return Results.Ok(platformInfo);
            })
            .WithName("GetEnvironmentPlatform")
            .WithSummary("Get current application platform")
            .WithDescription("Returns the operating system / runtime platform the YStreamUtils host is running on.")
            .Produces<EnvironmentPlatformResponse>();

        return builder;
    }
}