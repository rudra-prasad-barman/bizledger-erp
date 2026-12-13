using Microsoft.Extensions.Caching.Memory;

namespace BizLedger.Web.Services;

/// <summary>
/// Keeps the public website's content (texts, cars, feed cards, logo) in memory so a visitor does not cost
/// database queries. Cleared when Admin > Portfolio or Branding is saved; also refreshed every 5 minutes.
/// </summary>
public static class PublicPortfolioCache
{
    private const string Key = "public-portfolio-content";
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    public static Task<object?> GetOrCreateAsync(IMemoryCache cache, Func<Task<object>> load) =>
        cache.GetOrCreateAsync<object?>(Key, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = Lifetime;
            return await load();
        });

    /// <summary>Call after saving anything the public website shows (portfolio content, logo).</summary>
    public static void Clear(HttpContext? httpContext) =>
        (httpContext?.RequestServices.GetService(typeof(IMemoryCache)) as IMemoryCache)?.Remove(Key);
}
