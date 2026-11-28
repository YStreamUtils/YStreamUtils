using System.Runtime.Loader;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Scripting;
using Microsoft.EntityFrameworkCore;
using MudBlazor;
using MudBlazor.Services;
using YScriptEngine.Lsp.Roslyn;
using YScriptEngine.Roslyn;
using YStreamUtils.Core.Data;
using YStreamUtils.Core.Events;
using YStreamUtils.Core.Models;
using YStreamUtils.Core.Services;
using YStreamUtils.Core.Services.Scripting;
using YStreamUtils.SDK.Plugin;
using YStreamUtils.Web.Components;
using YStreamUtils.Web.Extensions;

var builder = WebApplication.CreateBuilder();

builder.AddYStreamUtils();


var app = builder.Build();

app.RunDatabaseMigrations();
app.UseDefaultEndpoints();
app.UseAntiforgery();
app.MapRazorComponents<App>().AddInteractiveServerRenderMode();

app.UseStaticFiles();

var eventBus = app.Services.GetRequiredService<IEventBus>();

var pluginService = app.Services.GetRequiredService<PluginService>();
await pluginService.ReloadLocalPluginsAsync();

var userLibrary = app.Services.GetRequiredService<UserLibraryService>();
var scriptService = app.Services.GetRequiredService<ScriptsService>();
var dbContextFactory = app.Services.GetRequiredService<IDbContextFactory<AppDbContext>>();

async Task RegisterLibrary()
{
    await using var dbContext = await dbContextFactory.CreateDbContextAsync();
    var library = await dbContext.UserScripts.AsNoTracking().FirstOrDefaultAsync(s => s.ScriptId == "UserLibrary");
    if (library is not null)
    {
        await userLibrary.CompileAndSave(library.Source);
    }
}

async Task RegisterScripts()
{
    await using var dbContext = await dbContextFactory.CreateDbContextAsync();
    var scripts = await dbContext.UserScripts.AsNoTracking().Where(s => s.ScriptId != "UserLibrary").ToListAsync();
    var tasks = scripts.Select(s => scriptService.RegisterScriptAndBindToBusAsync(s.Topic, s.ScriptId, s.Source));
    await Task.WhenAll(tasks);
}

await RegisterLibrary();
await RegisterScripts();

eventBus.Subscribe<EmptyStruct>(EventKey.LibraryChanged, async (_, _) => await RegisterScripts());
eventBus.Subscribe<EmptyStruct>(EventKey.PluginsChanged, async (_, _) =>
{
    await RegisterLibrary();
    await RegisterScripts();
});

app.MapFallbackToFile("index.html");

await app.RunAsync();