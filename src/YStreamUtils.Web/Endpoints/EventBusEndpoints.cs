using System.Threading.Channels;
using Microsoft.AspNetCore.Mvc;
using YStreamUtils.Core.Events;

namespace YStreamUtils.Web.Endpoints;

public sealed record InvokeResponse(string Status);

public static class EventBusEndpoints
{
    public static RouteGroupBuilder AddEventBusEndpoints(this RouteGroupBuilder groupBuilder)
    {
        var eventsGroup = groupBuilder.MapGroup("events")
            .WithTags("EventBus");

        eventsGroup.MapGet("/known", () =>
            Results.Ok(Events.KnownTypeRegistry.Keys
                .Where(e => e != "UserLibrary")
                .Order(StringComparer.OrdinalIgnoreCase)))
            .WithName("GetKnownEvents")
            .WithSummary("List known event keys")
            .WithDescription("Returns all registered event bus keys sorted alphabetically, excluding UserLibrary.")
            .Produces<IEnumerable<string>>();

        eventsGroup.MapGet("/invoke", async ([FromServices] IEventBus eventBus, [FromQuery] string scriptId) =>
            {
                await eventBus.PublishAsync(EventKey.ManualInvoke, new ManualInvokePayload(scriptId));
                return Results.Ok(new InvokeResponse("Manual trigger successfully dispatched."));
            })
            .WithName("InvokeManualTrigger")
            .WithSummary("Dispatch manual trigger")
            .WithDescription("Publishes an app:manual_invoke event onto the event bus.")
            .Produces<InvokeResponse>();

        eventsGroup.MapGet("/listen", async (
                [FromQuery] string[]? eventKey,
                HttpContext context,
                [FromServices] IEventBus eventBus,
                CancellationToken cancellationToken) =>
            {
                context.Response.ContentType = "text/event-stream";
                context.Response.Headers.Append("Cache-Control", "no-cache");
                context.Response.Headers.Append("Connection", "keep-alive");

                var channel = Channel.CreateUnbounded<object>(new UnboundedChannelOptions
                {
                    SingleReader = true
                });

                var events = eventKey ?? [EventKey.All];
                var unsub = events.Select(key => eventBus.Subscribe(key, async (payload, cbToken) =>
                    {
                        await channel.Writer.WriteAsync(payload, cbToken);
                    }))
                    .ToList();
                try
                {
                    while (await channel.Reader.WaitToReadAsync(cancellationToken))
                    {
                        while (channel.Reader.TryRead(out var payload))
                        {
                            var runtimeType = payload.GetType();
                            var eventKeyToken = Events.KnownTypeRegistry
                                .FirstOrDefault(x => x.Value == runtimeType).Key;

                            var eventName = eventKeyToken ?? "app:unknown";

                            await context.Response.WriteAsync($"event: {eventName}\n", cancellationToken);

                            await context.Response.WriteAsync("data: ", cancellationToken);
                            await context.Response.WriteAsJsonAsync(payload, payload.GetType(), cancellationToken: cancellationToken);

                            await context.Response.WriteAsync("\n\n", cancellationToken);
                            await context.Response.Body.FlushAsync(cancellationToken);
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                }
                finally
                {
                    channel.Writer.Complete();
                    foreach (var unsubAction in unsub) unsubAction();
                }
            })
            .WithName("ListenToEvents")
            .WithSummary("Subscribe to live events (SSE)")
            .WithDescription("Opens a Server-Sent Events (text/event-stream) connection streaming matching event bus payloads.")
            .Produces<string>(contentType: "text/event-stream");

        return groupBuilder;
    }
}
