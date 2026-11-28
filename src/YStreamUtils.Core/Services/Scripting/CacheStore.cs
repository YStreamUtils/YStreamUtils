using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using YStreamUtils.Core.Data;
using YStreamUtils.Core.Entities;

namespace YStreamUtils.Core.Services.Scripting;

public class CacheStore(IMemoryCache memory, IDbContextFactory<AppDbContext> dbFactory)
{
    public async Task<TValue?> GetAsync<TValue>(string fullKey, CancellationToken ct = default)
    {
        if (memory.TryGetValue(fullKey, out TValue? val))
            return val;

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var entry = await db.Caches
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Key == fullKey, ct);

        if (entry is null)
            return default;

        if (entry.ExpiresAtUtc <= DateTime.UtcNow)
        {
            await RemoveAsync(fullKey, ct);
            return default;
        }

        val = JsonSerializer.Deserialize<TValue>(entry.Value);
        if (entry.ExpiresAtUtc.HasValue)
            memory.Set(fullKey, val, entry.ExpiresAtUtc.Value);
        else
            memory.Set(fullKey, val);

        return val;
    }

    public async Task SetAsync<TValue>(string fullKey, TValue value, TimeSpan? expiry = null, CancellationToken ct = default)
    {
        var exp = expiry.HasValue ? DateTime.UtcNow.Add(expiry.Value) : (DateTime?)null;
        var serialized = JsonSerializer.Serialize(value);

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var existing = await db.Caches.FindAsync([fullKey], ct);

        if (existing is null)
        {
            db.Caches.Add(new Cache
            {
                Key = fullKey,
                Value = serialized,
                ExpiresAtUtc = exp
            });
        }
        else
        {
            existing.Value = serialized;
            existing.ExpiresAtUtc = exp;
        }

        await db.SaveChangesAsync(ct);

        if (exp.HasValue)
            memory.Set(fullKey, value, exp.Value);
        else
            memory.Set(fullKey, value);
    }

    public async Task RemoveAsync(string fullKey, CancellationToken ct = default)
    {
        memory.Remove(fullKey);

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await db.Caches
            .Where(x => x.Key == fullKey)
            .ExecuteDeleteAsync(ct);
    }
}