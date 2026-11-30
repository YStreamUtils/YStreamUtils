using System.Reflection;
using System.Text.Json.Serialization;
using JetBrains.Annotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using YScriptEngine.Lsp.Abstractions;
using YScriptEngine.Lsp.Roslyn;
using YStreamUtils.Core.Data;
using YStreamUtils.Core.Entities;
using YStreamUtils.Core.Events;
using YStreamUtils.Core.Models;
using YStreamUtils.Core.Services.Scripting;

namespace YStreamUtils.Web.Endpoints;

[UsedImplicitly]
public readonly record struct RegisterScriptRequest(string EventKey, string ScriptId, string RawJsString);

[UsedImplicitly]
public readonly record struct ScriptMetadataResponse(
    [property: JsonPropertyName("definitions")]
    string Definitions);

[UsedImplicitly]
public readonly record struct ScriptLspRequest(string EventKey, string Code, int Position);

[UsedImplicitly]
public readonly record struct ScriptQuickActionRequest(
    string EventKey,
    string Code,
    int StartOffset,
    int EndOffset);

[UsedImplicitly]
public record ScriptDiagnosticsResponse(
    IEnumerable<LspDiagnostic> Diagnostics,
    IEnumerable<LspSemanticToken> Tokens);

public static class ScriptsEndpoints
{
    public static RouteGroupBuilder AddScriptsEndpoints(this RouteGroupBuilder groupBuilder)
    {
        var scriptsEndpointGroup = groupBuilder.MapGroup("scripts")
            .WithTags("Scripts");

        scriptsEndpointGroup.MapGet("/{scriptId}",
            async (string scriptId, [FromServices] IDbContextFactory<AppDbContext> contextFactory) =>
            {
                await using var dbContext = await contextFactory.CreateDbContextAsync();
                var script = await dbContext.UserScripts.AsNoTracking()
                    .FirstOrDefaultAsync(s => s.ScriptId == scriptId);
                return script != null ? Results.Ok(script) : Results.NotFound();
            })
            .WithName("GetScriptById")
            .WithSummary("Get a user script by its ID")
            .Produces<UserScript>()
            .Produces(StatusCodes.Status404NotFound);

        scriptsEndpointGroup.MapDelete("/{scriptId}",
            async (string scriptId, [FromServices] IDbContextFactory<AppDbContext> contextFactory) =>
            {
                await using var dbContext = await contextFactory.CreateDbContextAsync();
                var rowsAffected = await dbContext.UserScripts
                    .Where(s => s.ScriptId == scriptId)
                    .ExecuteDeleteAsync();

                return rowsAffected == 0 ? Results.NotFound() : Results.NoContent();
            })
            .WithName("DeleteScript")
            .WithSummary("Delete a user script by its ID")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status404NotFound);

        scriptsEndpointGroup.MapGet("/", async ([FromServices] IDbContextFactory<AppDbContext> contextFactory) =>
        {
            await using var dbContext = await contextFactory.CreateDbContextAsync();
            var scripts = await dbContext.UserScripts.AsNoTracking()
                .Where(s => s.EventKey != "UserLibrary")
                .ToListAsync();
            return TypedResults.Ok(scripts);
        })
        .WithName("GetAllScripts")
        .WithSummary("List all user scripts excluding UserLibrary");

        scriptsEndpointGroup.MapPost("/save",
            async (UserScript incoming, [FromServices] IDbContextFactory<AppDbContext> contextFactory,
                [FromServices] ScriptsService scriptsService) =>
            {
                await using var dbContext = await contextFactory.CreateDbContextAsync();
                var existing = await dbContext.UserScripts.FindAsync(incoming.ScriptId);
                if (existing != null)
                {
                    existing.EventKey = incoming.EventKey;
                    existing.Source = incoming.Source;
                    existing.IsEnabled = incoming.IsEnabled;
                }
                else
                {
                    await dbContext.UserScripts.AddAsync(incoming);
                }

                await dbContext.SaveChangesAsync();

                if (incoming.IsEnabled)
                {
                    await scriptsService.RegisterScriptAndBindToBusAsync(incoming.EventKey, incoming.ScriptId,
                        incoming.Source);
                }

                return Results.Ok();
            })
            .WithName("SaveScript")
            .WithSummary("Create or update a user script and bind it to the event bus if enabled")
            .Produces(StatusCodes.Status200OK);

        scriptsEndpointGroup.MapGet("/test/invoke", async ([FromServices] IEventBus bus) =>
        {
            await bus.PublishAsync(EventKey.ManualInvoke, null);
            return Results.Ok();
        })
        .WithName("TestInvokeScripts")
        .WithSummary("Publish a test manual invoke event onto the bus")
        .Produces(StatusCodes.Status200OK);

        var lspGroup = groupBuilder.MapGroup("lsp")
            .WithTags("Script LSP");

        lspGroup.MapPost("/complete", async (
            [FromBody] ScriptLspRequest request,
            RoslynLspProvider lspProvider,
            CancellationToken ct) =>
        {
            if (!Events.KnownTypeRegistry.TryGetValue(request.EventKey, out var eventType))
                return Results.NotFound($"Event {request.EventKey} not bound to a known type");

            var completions = await lspProvider.GetCompletionsAsync(
                request.Code,
                request.Position,
                Consts.CreateScriptWrapperType(eventType),
                ct);
            return Results.Ok(completions);
        })
        .WithName("GetScriptCompletions")
        .WithSummary("Get C# code completions for a script event context")
        .Produces<IEnumerable<LspCompletionItem>>()
        .Produces<string>(StatusCodes.Status404NotFound);

        lspGroup.MapPost("/hover", async (
            [FromBody] ScriptLspRequest request,
            RoslynLspProvider lspProvider,
            CancellationToken ct) =>
        {
            if (!Events.KnownTypeRegistry.TryGetValue(request.EventKey, out var eventType))
                return Results.NotFound($"Event {request.EventKey} not bound to a known type");

            var hoverText = await lspProvider.GetHoverInfoAsync(
                request.Code,
                request.Position,
                Consts.CreateScriptWrapperType(eventType),
                ct);
            return !string.IsNullOrWhiteSpace(hoverText) ? Results.Ok(hoverText) : Results.NoContent();
        })
        .WithName("GetScriptHover")
        .WithSummary("Get symbol hover documentation for a script")
        .Produces<string>()
        .Produces(StatusCodes.Status204NoContent)
        .Produces<string>(StatusCodes.Status404NotFound);

        lspGroup.MapPost("/diagnostics", async (
            [FromBody] ScriptLspRequest request,
            RoslynLspProvider lspProvider,
            CancellationToken ct) =>
        {
            if (!Events.KnownTypeRegistry.TryGetValue(request.EventKey, out var eventType))
                return Results.NotFound($"Event {request.EventKey} not bound to a known type");

            var wrapperType = Consts.CreateScriptWrapperType(eventType);

            var diagnostics = await lspProvider.GetDiagnosticsAsync(request.Code, wrapperType, ct);
            var tokens = await lspProvider.GetSemanticTokensAsync(request.Code, wrapperType, ct);

            return Results.Ok(new ScriptDiagnosticsResponse(diagnostics, tokens));
        })
        .WithName("GetScriptDiagnostics")
        .WithSummary("Get compiler diagnostics and semantic tokens for a script")
        .Produces<ScriptDiagnosticsResponse>()
        .Produces<string>(StatusCodes.Status404NotFound);

        lspGroup.MapPost("/format", async (
            [FromBody] ScriptLspRequest request,
            RoslynLspProvider lspProvider,
            CancellationToken ct) =>
        {
            if (!Events.KnownTypeRegistry.TryGetValue(request.EventKey, out var eventType))
                return Results.NotFound($"Event {request.EventKey} not bound to a known type");

            var formattedCode = await lspProvider.FormatCodeAsync(
                request.Code,
                Consts.CreateScriptWrapperType(eventType),
                ct);

            return Results.Ok(formattedCode);
        })
        .WithName("FormatScriptCode")
        .WithSummary("Format C# script code")
        .Produces<string>()
        .Produces<string>(StatusCodes.Status404NotFound);

        lspGroup.MapPost("/quick-actions", async (
            [FromBody] ScriptQuickActionRequest request,
            RoslynLspProvider lspProvider,
            CancellationToken ct) =>
        {
            if (!Events.KnownTypeRegistry.TryGetValue(request.EventKey, out var eventType))
                return Results.NotFound($"Event {request.EventKey} not bound to a known type");

            var actions = await lspProvider.GetQuickActionsAsync(
                request.Code,
                request.StartOffset,
                request.EndOffset,
                Consts.CreateScriptWrapperType(eventType),
                ct);

            return Results.Ok(actions);
        })
        .WithName("GetScriptQuickActions")
        .WithSummary("Get Roslyn code fixes and refactorings for a script")
        .Produces<IEnumerable<LspQuickAction>>()
        .Produces<string>(StatusCodes.Status404NotFound);

        lspGroup.MapGet("/default-text", ([FromQuery] string eventKey) =>
        {
            if (!Events.KnownTypeRegistry.ContainsKey(eventKey))
                return Results.NotFound($"Event {eventKey} not bound to a known type");

            var innerEventType = typeof(EmptyStruct);
            if (Events.KnownTypeRegistry.TryGetValue(eventKey, out var eventType))
            {
                innerEventType = eventType;
            }

            var contextType = typeof(ScriptContext<>).MakeGenericType(innerEventType);
            var properties = contextType.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Select(info => info.Name);

            List<string> defaultText =
            [
                $"// The globals are: {string.Join(", ", properties)}",
                "// You can also use GetPlugin<TPlugin>() or GetPlugin(Type type)",
                "List<string> test = [\"Hello\", \"World!\"];",
                "Logger.LogInformation(string.Join(\" \", test));"
            ];

            return Results.Ok(string.Join("\n", defaultText));
        })
        .WithName("GetScriptDefaultText")
        .WithSummary("Generate starter C# template code with available globals for an event key")
        .Produces<string>()
        .Produces<string>(StatusCodes.Status404NotFound);

        return groupBuilder;
    }
}
