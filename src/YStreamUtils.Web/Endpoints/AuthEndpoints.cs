using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using YStreamUtils.Core.Data;
using YStreamUtils.Core.Entities;
using YStreamUtils.Core.Models;
using YStreamUtils.Core.Services.Auth;
using YStreamUtils.Core.Services.Profile;

namespace YStreamUtils.Web.Endpoints;

public record OAuthConfigInput(Platform Platform, string ClientId, string ClientSecret);

public static class AuthEndpoints
{
    public static RouteGroupBuilder AddAuthEndpoints(this RouteGroupBuilder builder)
    {
        var authGroup = builder.MapGroup("auth")
            .WithTags("Auth");

        authGroup.MapPost("/config", async (
            [FromBody] OAuthConfigInput input,
            [FromServices] IDbContextFactory<AppDbContext> db,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(input.ClientId) || string.IsNullOrWhiteSpace(input.ClientSecret))
            {
                return Results.BadRequest("Client ID and Client Secret cannot be empty.");
            }

            await using var dbContext = await db.CreateDbContextAsync(ct);

            var config = await dbContext.OAuthConfigs.FirstOrDefaultAsync(x => x.Platform == input.Platform, ct);
            if (config == null)
            {
                config = new OAuthConfig
                {
                    Platform = input.Platform,
                };
                dbContext.OAuthConfigs.Add(config);
            }

            config.ClientId = input.ClientId;
            config.ClientSecret = input.ClientSecret;

            await dbContext.OAuthTokens.Where(x => x.Platform == input.Platform).ExecuteDeleteAsync(ct);

            await dbContext.SaveChangesAsync(ct);
            return Results.Ok($"{Enum.GetName(input.Platform)} OAuth configuration saved successfully.");
        })
        .WithName("SaveOAuthConfig")
        .WithSummary("Save or update OAuth client credentials for a platform")
        .Produces<string>()
        .Produces<string>(StatusCodes.Status400BadRequest);

        authGroup.MapGet("/config", async (
            [FromQuery] string platform,
            [FromServices] IDbContextFactory<AppDbContext> db,
            CancellationToken ct) =>
        {
            if (!TryParsePlatform(platform, out var parsedPlatform))
            {
                return Results.BadRequest($"Invalid platform '{platform}'.");
            }

            await using var dbContext = await db.CreateDbContextAsync(ct);
            if (await dbContext.OAuthConfigs.AsNoTracking().AnyAsync(x => x.Platform == parsedPlatform, ct))
                return Results.Ok();
            return Results.NotFound();
        })
        .WithName("CheckOAuthConfig")
        .WithSummary("Check whether OAuth client credentials are configured for a platform")
        .Produces(StatusCodes.Status200OK)
        .Produces<string>(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status404NotFound);

        authGroup.MapGet("/connect", async (
            [FromQuery] string platform,
            [FromQuery] bool bot,
            [FromServices] IDbContextFactory<AppDbContext> db,
            [FromServices] IServiceProvider serviceProvider,
            CancellationToken ct) =>
        {
            if (!TryParsePlatform(platform, out var parsedPlatform))
            {
                return Results.BadRequest($"Invalid platform '{platform}'.");
            }

            await using var dbContext = await db.CreateDbContextAsync(ct);
            var settings = await dbContext.OAuthConfigs.FirstOrDefaultAsync(x => x.Platform == parsedPlatform, ct);

            if (settings == null || string.IsNullOrEmpty(settings.ClientId))
            {
                return Results.BadRequest($"Please configure {parsedPlatform} client credentials first.");
            }

            var authService = serviceProvider.GetRequiredKeyedService<IPlatformAuthService>(parsedPlatform);

            try
            {
                await authService.AuthenticateAsync(settings, bot, ct);
            }
            catch (Exception e)
            {
                return Results.BadRequest(e.Message);
            }

            return Results.Ok();
        })
        .WithName("ConnectPlatformAuth")
        .WithSummary("Initiate OAuth authentication flow for a platform")
        .Produces(StatusCodes.Status200OK)
        .Produces<string>(StatusCodes.Status400BadRequest);

        authGroup.MapGet("/profile", async (
            [FromServices] IServiceProvider serviceProvider,
            [FromQuery] string platform,
            [FromQuery] bool isBot) =>
        {
            if (!TryParsePlatform(platform, out var parsedPlatform))
            {
                return Results.BadRequest($"Invalid platform '{platform}'.");
            }

            var profileService = serviceProvider.GetRequiredKeyedService<IProfileService>(parsedPlatform);
            var profile = await profileService.GetUserProfile(isBot);

            return profile is not null
                ? Results.Json(profile)
                : Results.NotFound();
        })
        .WithName("GetPlatformProfile")
        .WithSummary("Fetch the authenticated user or bot profile for a platform")
        .Produces<UserProfile>()
        .Produces<string>(StatusCodes.Status400BadRequest)
        .Produces(StatusCodes.Status404NotFound);

        return builder;
    }

    private static bool TryParsePlatform(string? value, out Platform platform) =>
        Enum.TryParse(value, ignoreCase: true, out platform) && Enum.IsDefined(platform);
}
