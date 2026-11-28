using YStreamUtils.SDK.Plugin;

namespace YStreamUtils.Core.Services.Scripting;

public sealed class CacheProvider<T>(CacheStore store) : ICacheProvider<T>
{
    private readonly string _prefix = $"{typeof(T).FullName ?? typeof(T).Name}:";

    public Task<TValue?> GetAsync<TValue>(string key, CancellationToken ct = default) 
        => store.GetAsync<TValue>(_prefix + key, ct);

    public Task SetAsync<TValue>(string key, TValue value, TimeSpan? expiry = null, CancellationToken ct = default) 
        => store.SetAsync(_prefix + key, value, expiry, ct);

    public Task RemoveAsync(string key, CancellationToken ct = default) 
        => store.RemoveAsync(_prefix + key, ct);
}