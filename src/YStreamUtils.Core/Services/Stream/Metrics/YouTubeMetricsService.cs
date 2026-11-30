using Microsoft.Extensions.Logging;
using YStreamUtils.Core.Models;
using YStreamUtils.Core.Services.YouTube;

namespace YStreamUtils.Core.Services.Stream.Metrics;

public class YouTubeMetricsService(
    ILogger<YouTubeMetricsService> logger,
    YouTubeCredentialService credentialService) : IMetricsService
{
    private const Platform CurrentPlatform = Platform.YouTube;

    public async Task<StreamMetrics> GetMetrics(string videoId, CancellationToken token = default)
    {
        return (await GetMetricsBatch([videoId], token))[videoId];
    }
    
    public async Task<Dictionary<string, StreamMetrics>> GetMetricsBatch(
        IEnumerable<string> videoIds, 
        CancellationToken token = default)
    {
        var results = new Dictionary<string, StreamMetrics>();
        var uniqueIds = videoIds.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct().ToList();

        if (uniqueIds.Count == 0)
            return results;

        try
        {
            var client = await credentialService.GetClient(false);

            foreach (var batch in uniqueIds.Chunk(50))
            {
                var request = client.Videos.List("snippet,liveStreamingDetails");
                request.Id = string.Join(",", batch);
                request.Fields = "items(id,snippet/liveBroadcastContent,liveStreamingDetails/concurrentViewers)";

                var response = await request.ExecuteAsync(token);

                if (response.Items == null) continue;

                foreach (var videoItem in response.Items)
                {
                    if (!string.Equals(videoItem.Snippet?.LiveBroadcastContent, "live", StringComparison.OrdinalIgnoreCase))
                        continue;

                    var viewers = videoItem.LiveStreamingDetails?.ConcurrentViewers;
                    if (viewers != null)
                    {
                        results[videoItem.Id] = new StreamMetrics(viewers.Value.ToString());
                    }
                }
            }

            return results;
        }
        catch (Exception ex)
        {
            logger.LogError(ex,
                "Failed to fetch metrics for YouTube videos: {VideoIds}.",
                string.Join(",", uniqueIds));
            throw;
        }
    }

}