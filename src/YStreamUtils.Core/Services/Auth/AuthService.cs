using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using YStreamUtils.Core.Data;
using YStreamUtils.Core.Entities;
using YStreamUtils.Core.Models;
using YStreamUtils.Core.Services.Profile;

namespace YStreamUtils.Core.Services.Auth;

public class AuthService(IServiceProvider provider, IDbContextFactory<AppDbContext> contextFactory, ILogger<AuthService> logger)
{
    public async Task<bool> IsLoggedIn(Platform platform, bool isBot)
    {
        var profileService = provider.GetRequiredKeyedService<IProfileService>(platform);
        var profile = await profileService.GetUserProfile(isBot);

        return profile is not null;
    }

    public async Task Login(Platform platform, bool isBot)
    {
        await using var dbContext = await contextFactory.CreateDbContextAsync();
        var settings = await dbContext.OAuthConfigs.FirstOrDefaultAsync(x => x.Platform == platform);

        if (settings == null || string.IsNullOrEmpty(settings.ClientId))
        {
            throw new InvalidOperationException($"Please configure {platform} client credentials first.");
        }

        var authService = provider.GetRequiredKeyedService<IPlatformAuthService>(platform);

        try
        {
            await authService.AuthenticateAsync(settings, isBot);
        }
        catch (Exception ex)
        {
            logger.LogError("An error occured while logging in: " + ex.Message);
        }
    }

    public async Task SaveConfigAsync(Platform platform, string clientId, string clientSecret)
    {
        await using var dbContext = await contextFactory.CreateDbContextAsync();
        var config = await dbContext.OAuthConfigs.FirstOrDefaultAsync(x => x.Platform == platform);
        if (config == null)
        {
            config = new OAuthConfig
            {
                Platform = platform,
            };
            dbContext.OAuthConfigs.Add(config);
        }

        config.ClientId = clientId;
        config.ClientSecret = clientSecret;

        await dbContext.OAuthTokens.Where(x => x.Platform == platform).ExecuteDeleteAsync();

        await dbContext.SaveChangesAsync();
    }
}