using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using YStreamUtils.Core.Events;
using YStreamUtils.Core.Models;
using YStreamUtils.Core.Services.Stream.Chat;
using YStreamUtils.Core.Services.Stream.Metrics;

namespace YStreamUtils.Core.Services.Stream;

public record struct StreamInfo(string StreamId, Platform Platform);
public class StreamMonitorService(IServiceProvider serviceProvider, ILogger<StreamMonitorService> logger, IEventBus eventBus)
{
    
    public readonly ConcurrentDictionary<StreamInfo, CancellationTokenSource> ActiveSessions = new();
    public readonly ConcurrentDictionary<StreamInfo, string> ActiveSessionMetrics = new();
    
    public void UpdateActiveStreams(List<StreamInfo> currentLiveStreams)
    {
        var incomingStreamIds = currentLiveStreams.ToHashSet();

        foreach (var activeId in ActiveSessions.Keys)
        {
            if (!incomingStreamIds.Contains(activeId))
            {
                StopMonitoring(activeId);
            }
        }

        foreach (var stream in currentLiveStreams.Where(stream => !ActiveSessions.ContainsKey(stream)))
        {
            StartMonitoring(stream);
        }
    }

    private void StartMonitoring(StreamInfo streamInfo)
    {
        var cts = new CancellationTokenSource();
        if (!ActiveSessions.TryAdd(streamInfo, cts)) return;

        logger.LogInformation("Starting chat and metrics monitoring for {Platform} stream: {StreamId}", streamInfo.Platform, streamInfo.StreamId);

        var chatService = serviceProvider.GetRequiredKeyedService<IChatService>(streamInfo.Platform);
        

        Task.Run(() => chatService.StartChatStream(streamInfo.StreamId, cts.Token), cts.Token);
        Task.Run(() => StartMetricsLoopAsync(streamInfo, cts.Token), cts.Token);

        eventBus.PublishAsync(EventKey.StreamDiscovered, new StreamDiscoveredEvent(streamInfo), cts.Token);
    }
    
    private void StopMonitoring(StreamInfo streamInfo)
    {
        if (!ActiveSessions.TryRemove(streamInfo, out var cts)) return;
        
        logger.LogInformation("Stream {StreamId} went offline. Stopping monitoring tasks.", streamInfo.StreamId);
        cts.Cancel();
        cts.Dispose();
        
        eventBus.PublishAsync(EventKey.StreamDiscovered, new StreamRemovedEvent(streamInfo), cts.Token);
    }

    private async Task StartMetricsLoopAsync(StreamInfo stream, CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(5));
        try
        {
            while (await timer.WaitForNextTickAsync(ct))
            {
                try
                {
                    await CollectMetricsForStream(stream, ct);
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Error fetching metrics for stream {StreamId}", stream.StreamId);
                }
            }
        }
        catch (OperationCanceledException) { }
    }

    public async Task CollectMetricsForStream(StreamInfo stream, CancellationToken ct = default)
    {
        var metricsService = serviceProvider.GetRequiredKeyedService<IMetricsService>(stream.Platform);

        var metrics = await metricsService.GetMetrics(stream.StreamId, ct);
        ActiveSessionMetrics[stream] = metrics.ViewerCount;
        await eventBus.PublishAsync(EventKey.StreamMetrics, new StreamMetricsEvent(stream.StreamId, metrics.ViewerCount), ct);
    }

    
}
