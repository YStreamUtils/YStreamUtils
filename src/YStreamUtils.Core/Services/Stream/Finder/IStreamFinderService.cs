namespace YStreamUtils.Core.Services.Stream.Finder;

public interface IStreamFinderService
{
    public Task<List<StreamInfo>> GetActiveBroadcastAsync(CancellationToken token = default);
}