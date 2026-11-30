using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using YStreamUtils.Core.Services;
using YStreamUtils.SDK.Plugin;

namespace YStreamUtils.Web.Endpoints;

public record PluginSettingsErrorResponse(string Error);

public static class PluginsEndpoints
{
    public static RouteGroupBuilder AddPluginService(this RouteGroupBuilder groupBuilder)
    {
        var pluginsGroup = groupBuilder.MapGroup("plugins")
            .WithTags("Plugins");

        pluginsGroup.MapGet("/registry", async ([FromServices] PluginService pluginService) =>
            {
                var marketplace = await pluginService.FetchAllRegistryPluginsAsync();
                return TypedResults.Ok(marketplace);
            })
            .WithName("GetPluginRegistry")
            .WithSummary("Fetch all available plugins from the marketplace registry");

        pluginsGroup.MapPost("/install", async (PluginManifest manifest, [FromServices] PluginService pluginService) =>
            {
                await pluginService.DownloadAndInstallPluginAsync(manifest);
                return Results.Ok();
            })
            .WithName("InstallPlugin")
            .WithSummary("Download and install a plugin from its manifest")
            .Produces(StatusCodes.Status200OK);

        pluginsGroup.MapGet("/installed", ([FromServices] PluginService pluginService) =>
            {
                var installed = pluginService.GetActivePlugins().Select(s => s.Value.Manifest);
                return TypedResults.Ok(installed);
            })
            .WithName("GetInstalledPlugins")
            .WithSummary("List manifests of all currently active plugins");

        pluginsGroup.MapGet("/settings",
            ([FromServices] PluginService pluginService, [FromQuery] string pluginName) =>
            {
                try
                {
                    var json = pluginService.GetSettingsForPlugin(pluginName);
                    return Results.Content(json, "application/json");
                }
                catch (KeyNotFoundException)
                {
                    return Results.NotFound();
                }
            })
            .WithName("GetPluginSettings")
            .WithSummary("Get current JSON settings for a plugin")
            .Produces<JsonElement>()
            .Produces(StatusCodes.Status404NotFound);

        pluginsGroup.MapGet("/settings/schema",
            ([FromServices] PluginService pluginService, [FromQuery] string pluginName) =>
            {
                try
                {
                    var schemaJson = pluginService.GetSettingsSchemaForPlugin(pluginName);
                    return Results.Content(schemaJson, "application/json");
                }
                catch (KeyNotFoundException)
                {
                    return Results.NotFound();
                }
            })
            .WithName("GetPluginSettingsSchema")
            .WithSummary("Get JSON schema for a plugin's settings form")
            .Produces<JsonElement>()
            .Produces(StatusCodes.Status404NotFound);

        pluginsGroup.MapPost("/settings",
            ([FromServices] PluginService pluginService, [FromQuery] string pluginName, [FromBody] JsonElement body) =>
            {
                try
                {
                    pluginService.SetSettingsForPlugin(pluginName, body.GetRawText());
                    return Results.Ok();
                }
                catch (KeyNotFoundException)
                {
                    return Results.NotFound();
                }
                catch (ArgumentException ex)
                {
                    return Results.BadRequest(new PluginSettingsErrorResponse(ex.Message));
                }
            })
            .WithName("SavePluginSettings")
            .WithSummary("Validate and save JSON settings for a plugin")
            .Produces(StatusCodes.Status200OK)
            .Produces<PluginSettingsErrorResponse>(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status404NotFound);

        return groupBuilder;
    }
}
