namespace YStreamUtils.Core.Services.Stream.Metrics;

public record struct StreamMetrics(string ViewerCount);
public interface IMetricsService
{
    public Task<StreamMetrics> GetMetrics(string videoId, CancellationToken token = default);

    public Task<Dictionary<string, StreamMetrics>> GetMetricsBatch(IEnumerable<string> videoIds,
        CancellationToken token = default);
}