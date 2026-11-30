using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using YStreamUtils.Core.Events;
using YStreamUtils.Core.Models;
using YStreamUtils.Core.Services.Stream.Chat;
using YStreamUtils.Core.Services.Stream.Metrics;

namespace YStreamUtils.Core.Services.Stream;

public record struct StreamInfo(string StreamId, Platform Platform);

public class StreamMonitorService : IDisposable
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<StreamMonitorService> _logger;
    private readonly IEventBus _eventBus;
    private readonly CancellationTokenSource _serviceCts = new();

    public readonly ConcurrentDictionary<StreamInfo, CancellationTokenSource> ActiveSessions = new();

    public StreamMonitorService(
        IServiceProvider serviceProvider,
        ILogger<StreamMonitorService> logger,
        IEventBus eventBus)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
        _eventBus = eventBus;

        _ = Task.Run(() => GlobalMetricsLoopAsync(_serviceCts.Token), _serviceCts.Token);
    }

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
        if (!ActiveSessions.TryAdd(streamInfo, cts))
        {
            cts.Dispose();
            return;
        }

        _logger.LogInformation("Starting chat monitoring for {Platform} stream: {StreamId}", streamInfo.Platform, streamInfo.StreamId);

        var chatService = _serviceProvider.GetRequiredKeyedService<IChatService>(streamInfo.Platform);
        _ = Task.Run(() => chatService.StartChatStream(streamInfo.StreamId, cts.Token), cts.Token);

        _ = _eventBus.PublishAsync(EventKey.StreamDiscovered, new StreamDiscoveredEvent(streamInfo), cts.Token);
    }

    private void StopMonitoring(StreamInfo streamInfo)
    {
        if (!ActiveSessions.TryRemove(streamInfo, out var cts)) return;

        _logger.LogInformation("Stream {StreamId} went offline. Stopping monitoring tasks.", streamInfo.StreamId);
        cts.Cancel();
        cts.Dispose();

        _ = _eventBus.PublishAsync(EventKey.StreamRemoved, new StreamRemovedEvent(streamInfo), CancellationToken.None);
    }

    private async Task GlobalMetricsLoopAsync(CancellationToken ct)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        try
        {
            while (await timer.WaitForNextTickAsync(ct))
            {
                if (ActiveSessions.IsEmpty) continue;

                var streamsByPlatform = ActiveSessions.Keys.GroupBy(s => s.Platform);

                foreach (var group in streamsByPlatform)
                {
                    try
                    {
                        await CollectBatchedMetricsForPlatformAsync(group.Key, group.Select(s => s.StreamId), ct);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error fetching batched metrics for platform {Platform}", group.Key);
                    }
                }
            }
        }
        catch (OperationCanceledException) { }
    }

    public async Task CollectBatchedMetricsForPlatformAsync(
        Platform platform,
        IEnumerable<string> streamIds,
        CancellationToken ct = default)
    {
        var metricsService = _serviceProvider.GetRequiredKeyedService<IMetricsService>(platform);
        var idList = streamIds.ToList();

        var batchResults = await metricsService.GetMetricsBatch(idList, ct);

        foreach (var streamId in idList)
        {
            if (batchResults.TryGetValue(streamId, out var metrics))
            {
                await _eventBus.PublishAsync(
                    EventKey.StreamMetrics,
                    new StreamMetricsEvent(streamId, metrics.ViewerCount),
                    ct);
            }
            else
            {
                // Stream was omitted by GetMetricsBatch because it went offline/finished
                StopMonitoring(new StreamInfo(streamId, platform));
            }
        }
    }

    public void Dispose()
    {
        _serviceCts.Cancel();
        _serviceCts.Dispose();
        foreach (var cts in ActiveSessions.Values)
        {
            cts.Cancel();
            cts.Dispose();
        }
        ActiveSessions.Clear();
    }
}
