using Microsoft.AspNetCore.Mvc;
using Microsoft.CodeAnalysis;
using YScriptEngine.Lsp.Abstractions;
using YScriptEngine.Lsp.Roslyn;
using YStreamUtils.Core.Services.Scripting;

namespace YStreamUtils.Web.Endpoints;

public record LibrarySaveRequest(string Code);

public record LibrarySaveErrorResponse(string[] Errors);

public record LibraryLspRequest(string Code, int Position = 0);

public record LibraryQuickActionRequest(string Code, int StartOffset, int EndOffset);

public record LibraryDiagnosticsResponse(
    IEnumerable<LspDiagnostic> Diagnostics,
    IEnumerable<LspSemanticToken> Tokens);

public static class LibraryEndpoints
{
    public static RouteGroupBuilder AddLibraryEndpoints(this RouteGroupBuilder builder)
    {
        var group = builder.MapGroup("library")
            .WithTags("Library");

        group.MapGet("/", (UserLibraryService libraryService) =>
                TypedResults.Ok(libraryService.SourceCode))
            .WithName("GetLibraryCode")
            .WithSummary("Get user library source code")
            .Produces<string>();

        group.MapPost("/", async (
            [FromBody] LibrarySaveRequest request,
            UserLibraryService libraryService,
            RoslynLspProvider lspProvider) =>
        {
            var result = await libraryService.CompileAndSave(request.Code);

            if (result is null || result.Success)
            {
                lspProvider.InvalidateCache();
                return Results.Ok();
            }

            var errors = result.Diagnostics
                .Where(d => d.Severity == DiagnosticSeverity.Error)
                .Select(d =>
                {
                    var span = d.Location.GetLineSpan();
                    var line = span.StartLinePosition.Line + 1;
                    var col = span.StartLinePosition.Character + 1;
                    return $"Line {line}, Col {col} [{d.Id}]: {d.GetMessage()}";
                })
                .ToArray();

            return Results.BadRequest(new LibrarySaveErrorResponse(errors));
        })
        .WithName("SaveLibraryCode")
        .WithSummary("Compile and save user library code")
        .Produces(StatusCodes.Status200OK)
        .Produces<LibrarySaveErrorResponse>(StatusCodes.Status400BadRequest);

        var lspGroup = group.MapGroup("lsp")
            .WithTags("Library LSP");
        var contextType = typeof(UserLibraryMarker);

        lspGroup.MapPost("/complete", async (
            [FromBody] LibraryLspRequest request,
            RoslynLspProvider lspProvider,
            CancellationToken ct) =>
        {
            var completions = await lspProvider.GetCompletionsAsync(request.Code, request.Position, contextType, ct);
            return TypedResults.Ok(completions);
        })
        .WithName("GetLibraryCompletions")
        .WithSummary("Get C# code completions");

        lspGroup.MapPost("/hover", async (
            [FromBody] LibraryLspRequest request,
            RoslynLspProvider lspProvider,
            CancellationToken ct) =>
        {
            var hoverText = await lspProvider.GetHoverInfoAsync(request.Code, request.Position, contextType, ct);
            return !string.IsNullOrWhiteSpace(hoverText) ? Results.Ok(hoverText) : Results.NoContent();
        })
        .WithName("GetLibraryHover")
        .WithSummary("Get symbol hover documentation")
        .Produces<string>()
        .Produces(StatusCodes.Status204NoContent);

        lspGroup.MapPost("/diagnostics", async (
            [FromBody] LibraryLspRequest request,
            RoslynLspProvider lspProvider,
            CancellationToken ct) =>
        {
            var diagnostics = await lspProvider.GetDiagnosticsAsync(request.Code, contextType, ct);
            var tokens = await lspProvider.GetSemanticTokensAsync(request.Code, contextType, ct);
            return TypedResults.Ok(new LibraryDiagnosticsResponse(diagnostics, tokens));
        })
        .WithName("GetLibraryDiagnostics")
        .WithSummary("Get compiler diagnostics and semantic tokens");

        lspGroup.MapPost("/format", async (
            [FromBody] LibraryLspRequest request,
            RoslynLspProvider lspProvider,
            CancellationToken ct) =>
        {
            var formattedCode = await lspProvider.FormatCodeAsync(request.Code, contextType, ct);
            return TypedResults.Ok(formattedCode);
        })
        .WithName("FormatLibraryCode")
        .WithSummary("Format C# library code");

        lspGroup.MapPost("/quick-actions", async (
            [FromBody] LibraryQuickActionRequest request,
            RoslynLspProvider lspProvider,
            CancellationToken ct) =>
        {
            var actions = await lspProvider.GetQuickActionsAsync(
                request.Code,
                request.StartOffset,
                request.EndOffset,
                contextType,
                ct);
            return TypedResults.Ok(actions);
        })
        .WithName("GetLibraryQuickActions")
        .WithSummary("Get Roslyn code fixes and refactorings");

        return builder;
    }
}
