using System.Runtime.Loader;
using Google.Apis.Util.Store;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Scripting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Console;
using MudBlazor.Services;
using YScriptEngine.Lsp.Roslyn;
using YScriptEngine.Roslyn;
using YStreamUtils.Core.Data;
using YStreamUtils.Core.Events;
using YStreamUtils.Core.Logging;
using YStreamUtils.Core.Models;
using YStreamUtils.Core.Services;
using YStreamUtils.Core.Services.Auth;
using YStreamUtils.Core.Services.Profile;
using YStreamUtils.Core.Services.Scripting;
using YStreamUtils.Core.Services.Stream;
using YStreamUtils.Core.Services.Stream.Chat;
using YStreamUtils.Core.Services.Stream.Metrics;
using YStreamUtils.Core.Services.YouTube;
using YStreamUtils.SDK.Plugin;
using Platform = YStreamUtils.Core.Models.Platform;

namespace YStreamUtils.Web.Extensions;

public static class ServiceExtensions
{
    public static WebApplicationBuilder AddYStreamUtils(this WebApplicationBuilder builder)
    {
        builder.Logging.ClearProviders();
        builder.Logging.AddConsole(options => { options.FormatterName = "HumanReadable"; });

        builder.Logging.AddConsoleFormatter<CustomConsoleFormatter, ConsoleFormatterOptions>();

        var serviceCollection = builder.Services;
        serviceCollection.AddHttpClient();

        serviceCollection.AddDataProtection();
        serviceCollection.AddSingleton<SqliteWalInterceptor>();
        serviceCollection.AddSingleton<DataProtectionInterceptor>();

        serviceCollection.AddDbContextFactory<AppDbContext>((serviceProvider, options) =>
        {
            var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
            var dbPath = Path.Combine(Consts.ApplicationDataFolder, "ystreamutils.db");
            Directory.CreateDirectory(Path.GetDirectoryName(dbPath)!);

            options.UseSqlite(
                connectionString ?? $"Data Source={dbPath}",
                x => x.MigrationsAssembly("YStreamUtils.Core")
            );


            options.AddInterceptors(
                serviceProvider.GetRequiredService<SqliteWalInterceptor>(),
                serviceProvider.GetRequiredService<DataProtectionInterceptor>());
        });

        serviceCollection.AddSingleton<IEventBus, EventBus>();
        serviceCollection.AddSingleton<PluginService>();
        serviceCollection.AddSingleton<ScriptsService>();
        serviceCollection.AddSingleton<SettingsService>();

        serviceCollection.AddSingleton<StreamPollingService>();
        serviceCollection.AddSingleton<StreamMonitorService>();
        serviceCollection.AddKeyedSingleton<IMetricsService, YouTubeMetricsService>(Platform.YouTube);

        serviceCollection.AddKeyedSingleton<IChatService, YouTubeChatService>(Platform.YouTube);

        serviceCollection.AddKeyedSingleton<IProfileService, YouTubeProfileService>(Platform.YouTube);

        serviceCollection.AddKeyedSingleton<IStreamFinderService, YouTubeStreamService>(Platform.YouTube);

        serviceCollection.AddSingleton<AuthService>();
        serviceCollection.AddKeyedSingleton<IPlatformAuthService, YouTubeAuthService>(Platform.YouTube);

        serviceCollection.AddSingleton<IDataStore, DbDataStore>();
        serviceCollection.AddSingleton<YouTubeCredentialService>();

        builder.Services.AddMudServices();
        builder.Services.AddMemoryCache();

        builder.Services.AddRazorComponents()
            .AddInteractiveServerComponents(options => { options.DetailedErrors = true; });

        builder.Services.AddSingleton<CacheStore>();
        builder.Services.AddSingleton(typeof(ICacheProvider<>), typeof(CacheProvider<>));

        builder.Services.AddSingleton<RoslynLspProvider>();
        builder.Services.AddSingleton<RoslynScriptCompiler>();

        builder.Services.AddSingleton<AudioPlaybackService>();
        builder.Services.AddHostedService<AudioPlaybackService>(sp => sp.GetRequiredService<AudioPlaybackService>());

        builder.Services.AddSingleton<UserLibraryService>();

        builder.Services.AddTransient<ScriptOptions>(sp =>
        {
            var options = Consts.DefaultScriptOptions.Value;

            var pluginService = sp.GetRequiredService<PluginService>();
            var activePlugins = pluginService.GetActivePlugins();
            if (activePlugins.Count > 0)
            {
                var pluginAssemblies = activePlugins.Values
                    .Select(p => p.PluginType.Assembly)
                    .Distinct()
                    .ToArray();

                var allPluginContextAssemblies = pluginAssemblies
                    .Select(AssemblyLoadContext.GetLoadContext)
                    .Where(alc => alc != null && alc != AssemblyLoadContext.Default)
                    .Distinct()
                    .SelectMany(alc => alc!.Assemblies)
                    .Concat(pluginAssemblies)
                    .Where(ass => !ass.IsDynamic && !string.IsNullOrEmpty(ass.Location))
                    .DistinctBy(ass => ass.Location)
                    .ToArray();

                var pluginReferences = allPluginContextAssemblies
                    .Select(ass => MetadataReference.CreateFromFile(ass.Location));

                var pluginImports = allPluginContextAssemblies
                    .SelectMany(ass => ass.ExportedTypes)
                    .Select(t => t.Namespace)
                    .Where(ns => !string.IsNullOrEmpty(ns))
                    .Distinct();

                options = options
                    .AddReferences(pluginReferences)
                    .AddImports(pluginImports!);
            }

            var userLibrary = sp.GetRequiredService<UserLibraryService>();
            if (userLibrary.CurrentReference is not null)
                options = options
                    .AddReferences(userLibrary.CurrentReference)
                    .AddImports("UserLibrary");

            return options;
        });
        return builder;
    }
}