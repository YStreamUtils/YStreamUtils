using System.IO.Compression;
using System.Net.Http.Json;
using System.Reflection;
using System.Runtime.Loader;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using Json.Schema;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using YScriptEngine.Lsp.Roslyn;
using YStreamUtils.Core.Data;
using YStreamUtils.Core.Events;
using YStreamUtils.Core.Models;
using YStreamUtils.SDK.Plugin;
using YStreamUtils.SDK.Registry;
using PluginSettings = YStreamUtils.Core.Entities.PluginSettings;

namespace YStreamUtils.Core.Services;

public class PluginService(
    ILogger<PluginService> logger,
    HttpClient httpClient,
    IDbContextFactory<AppDbContext> contextFactory,
    SettingsService settingsService,
    IEventBus eventBus,
    IServiceProvider hostProvider)
{
    private const string ActiveVersionFileName = "active.txt";

    private readonly string _pluginDir = Path.Combine(Consts.ApplicationDataFolder, "plugins");
    private readonly SemaphoreSlim _lock = new(1, 1);

    private ServiceProvider _activePlugins = new ServiceCollection().BuildServiceProvider();
    private readonly Dictionary<string, Plugin> _loadedPlugins = new();
    private readonly List<AssemblyLoadContext> _pluginContexts = [];

    public async Task DownloadAndInstallPluginAsync(PluginManifest manifest, CancellationToken ct = default)
    {
        var version = manifest.Version.StartsWith('v') ? manifest.Version : "v" + manifest.Version;
        var downloadUrl =
            $"https://github.com/{manifest.Source.Owner}/{manifest.Source.Repository}/releases/download/{version}/{manifest.Name}.zip";

        logger.LogInformation("Streaming plugin binary file: {Url}", downloadUrl);

        using var response = await httpClient.GetAsync(downloadUrl, HttpCompletionOption.ResponseHeadersRead, ct);
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"HTTP bundle asset download failed status: {response.StatusCode}");
        }

        var pluginRootDir = Path.Combine(_pluginDir, manifest.Name);
        Directory.CreateDirectory(pluginRootDir);

        var slotName = Directory.Exists(Path.Combine(pluginRootDir, version))
            ? $"{version}-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}"
            : version;

        var versionDir = Path.Combine(pluginRootDir, slotName);
        Directory.CreateDirectory(versionDir);

        await using (var zipStream = await response.Content.ReadAsStreamAsync(ct))
        {
            await ZipFile.ExtractToDirectoryAsync(zipStream, versionDir, overwriteFiles: true, ct);
        }

        var manifestPath = Path.Combine(versionDir, "manifest.json");
        var jsonText = JsonSerializer.Serialize(manifest, Consts.IndentedSerializerOptions);
        await File.WriteAllTextAsync(manifestPath, jsonText, Encoding.UTF8, ct);

        await File.WriteAllTextAsync(Path.Combine(pluginRootDir, ActiveVersionFileName), slotName, Encoding.UTF8, ct);

        await ReloadLocalPluginsAsync(ct);
    }

    public async Task ReloadLocalPluginsAsync(CancellationToken ct = default)
    {
        await _lock.WaitAsync(ct);
        try
        {
            await _activePlugins.DisposeAsync();
            _activePlugins = new ServiceCollection().BuildServiceProvider();

            foreach (var oldContext in _pluginContexts)
            {
                oldContext.Unload();
            }

            _pluginContexts.Clear();
            _loadedPlugins.Clear();

            Directory.CreateDirectory(_pluginDir);
            var directories = Directory.GetDirectories(_pluginDir);
            var pluginServiceCollection = new ServiceCollection();
            var sharedDllFileName = Path.GetFileName(typeof(PluginManifestAttribute).Assembly.Location);

            foreach (var pluginRootPath in directories)
            {
                var pluginFolderName = Path.GetFileName(pluginRootPath);
                var activeFolderPath = ResolveActivePluginFolder(pluginRootPath);

                CleanupOldVersionFolders(pluginRootPath, activeFolderPath);

                var dllFiles = Directory.GetFiles(activeFolderPath, "*.dll")
                    .Where(f =>
                    {
                        var fileName = Path.GetFileName(f);
                        return !fileName.Equals(sharedDllFileName, StringComparison.OrdinalIgnoreCase)
                               && !fileName.StartsWith("Microsoft.", StringComparison.OrdinalIgnoreCase)
                               && !fileName.StartsWith("System.", StringComparison.OrdinalIgnoreCase);
                    })
                    .ToArray();

                if (dllFiles.Length == 0)
                {
                    logger.LogError("No files found for folder: {FolderPath}", activeFolderPath);
                    continue;
                }

                var expectedDll = Path.Combine(activeFolderPath, $"{pluginFolderName}.dll");
                var orderedDlls = File.Exists(expectedDll)
                    ? dllFiles.OrderByDescending(f => f.Equals(expectedDll, StringComparison.OrdinalIgnoreCase)).ToArray()
                    : dllFiles;

                PluginLoadContext? loadContext = null;

                try
                {
                    var primaryDll = orderedDlls[0];
                    logger.LogInformation("Loading primary assembly for: {Name}", primaryDll);
                    loadContext = new PluginLoadContext(pluginFolderName, primaryDll);

                    Assembly? pluginAssembly = null;
                    PluginManifestAttribute? attr = null;

                    foreach (var dll in orderedDlls)
                    {
                        var candidate = loadContext.LoadFromAssemblyPath(Path.GetFullPath(dll));
                        var candidateAttr = candidate.GetCustomAttribute<PluginManifestAttribute>();

                        if (candidateAttr == null) continue;
                        pluginAssembly = candidate;
                        attr = candidateAttr;
                        break;
                    }

                    if (pluginAssembly == null || attr == null)
                        throw new UnauthorizedAccessException(
                            $"No assembly in '{pluginFolderName}' has [assembly: PluginManifestAttribute].");

                    var manifest = attr.ToManifest();

                    var schemaNode = attr.SettingsType is not null
                        ? Consts.IndentedSerializerOptions.GetJsonSchemaAsNode(attr.SettingsType)
                        : new JsonObject();

                    var entrypointType = pluginAssembly.GetTypes()
                        .FirstOrDefault(t =>
                            typeof(IPlugin).IsAssignableFrom(t) && t is { IsInterface: false, IsAbstract: false });

                    if (entrypointType == null)
                        throw new InvalidDataException(
                            $"Entrypoint class implementing IPlugin missing inside {manifest.Name}.dll");

                    var pluginInstance =
                        (IPlugin)ActivatorUtilities.CreateInstance(hostProvider, entrypointType);

                    logger.LogInformation("Plugin {Plugin} instantiated, Initializing...", manifest.Name);
                    await pluginInstance.InitializeAsync();

                    await using var dbContext = await contextFactory.CreateDbContextAsync(ct);
                    var existingSettings = await dbContext.PluginSettings.FirstOrDefaultAsync(
                        ps => ps.PluginName == manifest.Name, ct);

                    if (existingSettings is not null)
                    {
                        logger.LogInformation("Existing settings found for {Plugin}, applying.", manifest.Name);
                        await pluginInstance.SettingsUpdatedAsync(existingSettings.SettingsJson);
                    }
                    else if (attr.SettingsType is not null)
                    {
                        logger.LogInformation("No settings found for {Plugin}, creating from default", manifest.Name);
                        var defaultSettings = Activator.CreateInstance(attr.SettingsType);
                        var serialized = JsonSerializer.Serialize(defaultSettings, Consts.IndentedSerializerOptions);
                        await pluginInstance.SettingsUpdatedAsync(serialized);

                        dbContext.PluginSettings.Add(new PluginSettings
                        {
                            PluginName = manifest.Name,
                            SettingsJson = serialized
                        });
                        await dbContext.SaveChangesAsync(ct);
                    }

                    pluginServiceCollection.AddSingleton(entrypointType, pluginInstance);
                    _loadedPlugins.Add(manifest.Name, new Plugin(entrypointType, manifest, schemaNode));
                    _pluginContexts.Add(loadContext);

                    logger.LogInformation("Successfully instantiated Plugin: {Name}", manifest.Name);
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Failed execution configuration for folder: {Dir}", pluginFolderName);
                    loadContext?.Unload();
                }
            }

            _activePlugins = pluginServiceCollection.BuildServiceProvider();
        }
        finally
        {
            _lock.Release();
            var lsp = hostProvider.GetRequiredService<RoslynLspProvider>();
            lsp.InvalidateCache();
            await eventBus.PublishAsync(EventKey.PluginsChanged, new EmptyStruct(), ct);
        }
    }

    private static string ResolveActivePluginFolder(string pluginRootPath)
    {
        var activeFilePath = Path.Combine(pluginRootPath, ActiveVersionFileName);
        if (!File.Exists(activeFilePath)) return pluginRootPath;
        var activeSlot = File.ReadAllText(activeFilePath, Encoding.UTF8).Trim();
        if (string.IsNullOrWhiteSpace(activeSlot)) return pluginRootPath;
        var candidatePath = Path.Combine(pluginRootPath, activeSlot);
        return Directory.Exists(candidatePath) ? candidatePath :
            // Fallback for legacy flat plugin folders without active.txt
            pluginRootPath;
    }

    private void CleanupOldVersionFolders(string pluginRootPath, string activeFolderPath)
    {
        if (string.Equals(pluginRootPath, activeFolderPath, StringComparison.OrdinalIgnoreCase))
            return;

        foreach (var subDir in Directory.GetDirectories(pluginRootPath))
        {
            if (string.Equals(subDir, activeFolderPath, StringComparison.OrdinalIgnoreCase))
                continue;

            try
            {
                Directory.Delete(subDir, recursive: true);
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
            {
                // Still locked by an unloading AssemblyLoadContext; will be cleaned up on next reload/startup
                logger.LogDebug("Deferring cleanup of old plugin version folder {Dir}: {Message}", subDir, ex.Message);
            }
        }
    }

    public IServiceProvider GetPluginServiceProvider() => _activePlugins;

    public Dictionary<string, Plugin> GetActivePlugins()
    {
        _lock.Wait();
        try
        {
            return new Dictionary<string, Plugin>(_loadedPlugins);
        }
        finally
        {
            _lock.Release();
        }
    }

    public string GetSettingsForPlugin(string name)
    {
        _loadedPlugins.TryGetValue(name, out var plugin);
        if (plugin is null)
        {
            throw new KeyNotFoundException($"Plugin {name} not found");
        }

        using var dbContext = contextFactory.CreateDbContext();

        var pluginSettings = dbContext.PluginSettings.FirstOrDefault(x => x.PluginName == plugin.Manifest.Name);
        return pluginSettings?.SettingsJson ?? "{}";
    }

    public string GetSettingsSchemaForPlugin(string name)
    {
        _loadedPlugins.TryGetValue(name, out var plugin);
        return plugin is null
            ? throw new KeyNotFoundException($"Plugin {name} not found")
            : plugin.PluginSettingsSchema.ToJsonString();
    }

    public void SetSettingsForPlugin(string name, string newSettings)
    {
        _loadedPlugins.TryGetValue(name, out var plugin);
        if (plugin is null)
        {
            throw new KeyNotFoundException($"Plugin {name} not found");
        }

        var schema = JsonSchema.FromText(plugin.PluginSettingsSchema.ToJsonString());

        using var jsonDocument = JsonDocument.Parse(newSettings);

        var result = schema.Evaluate(jsonDocument.RootElement);
        if (!result.IsValid)
        {
            var errors = string.Join("; ", result.Errors?.Select(e => $"{e.Key}: {e.Value}") ?? []);
            throw new ArgumentException($"Invalid plugin settings configuration. Errors: {errors}");
        }

        using var dbContext = contextFactory.CreateDbContext();

        var pluginSettings = dbContext.PluginSettings.First(x => x.PluginName == plugin.Manifest.Name);
        pluginSettings.SettingsJson = newSettings;
        dbContext.SaveChanges();
    }

    public async Task<List<PluginManifest>> FetchAllRegistryPluginsAsync()
    {
        var registryUrls = settingsService.GetSettings().PluginSettings.Repositories;
        if (registryUrls == null || registryUrls.Count == 0)
        {
            throw new InvalidOperationException("No plugin registry repository endpoints are configured in settings.");
        }

        var unifiedPlugins = new List<PluginManifest>();
        var seenPlugins = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var url in registryUrls.Where(url => !string.IsNullOrWhiteSpace(url)))
        {
            logger.LogInformation("Querying plugin registry workspace source: {Url}", url);
            try
            {
                var plugins = await FetchSingleRegistryAsync(url);
                unifiedPlugins.AddRange(plugins.Where(plugin => seenPlugins.Add(plugin.Name)));
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Skipping failed registry destination pipeline context: {Url}", url);
            }
        }

        return unifiedPlugins;
    }

    private async Task<List<PluginManifest>> FetchSingleRegistryAsync(string url)
    {
        var distribution = await httpClient.GetFromJsonAsync<RegistryDistribution>(url);
        return distribution?.Plugins ?? [];
    }
}
