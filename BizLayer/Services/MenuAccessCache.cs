using System.Collections.Concurrent;

namespace BizLayer.Services;

/// <summary>
/// Remembers each user's side menu and menu permissions for a short time. Every ERP page needs them two or three
/// times (access check, side menu, quick actions), and they rarely change.
/// <see cref="Clear"/> is called after anything that changes them is saved (users, user-type permissions,
/// shop mode). Entries also expire after one minute, so a change made straight in the database (a migration
/// script) is seen within a minute. Registered once per app (singleton).
/// </summary>
public sealed class MenuAccessCache
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(1);
    private const int MaxEntries = 5000;

    private readonly ConcurrentDictionary<(string Kind, int CompanyId, int UserId), Entry> _entries = new();
    private long _generation;

    private sealed record Entry(long Generation, DateTime ExpiresUtc, object Value);

    public async Task<T> GetOrLoadAsync<T>(string kind, int companyId, int userId, Func<Task<T>> load)
        where T : class
    {
        var key = (kind, companyId, userId);
        var generation = Interlocked.Read(ref _generation);
        if (_entries.TryGetValue(key, out var entry) &&
            entry.Generation == generation &&
            entry.ExpiresUtc > DateTime.UtcNow &&
            entry.Value is T cached)
        {
            return cached;
        }

        var value = await load();
        if (_entries.Count >= MaxEntries)
        {
            _entries.Clear();
        }

        // Stored with the generation read before loading: if Clear ran meanwhile, this entry is already stale.
        _entries[key] = new Entry(generation, DateTime.UtcNow.Add(Lifetime), value);
        return value;
    }

    /// <summary>Forget everything; the next request reads fresh data from the database.</summary>
    public void Clear()
    {
        Interlocked.Increment(ref _generation);
        _entries.Clear();
    }
}
