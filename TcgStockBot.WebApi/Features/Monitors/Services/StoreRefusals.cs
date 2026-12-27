using System.Collections.Concurrent;
using System.Net;

namespace TcgStockBot.WebApi.Features.Monitors.Services;

/// <summary>
/// Stores that refuse the bot (HTTP 403, 429, 468...) are left alone, longer each time. It never tries to get around them.
/// </summary>
/// <param name="timeProvider">Clock.</param>
internal sealed class StoreRefusals(TimeProvider timeProvider)
{
    /// <summary>After this many refusals in a row, the rest of the store's searches wait for another cycle.</summary>
    public const int EnoughInACycle = 2;

    private static readonly TimeSpan First = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan Longest = TimeSpan.FromHours(12);

    private readonly ConcurrentDictionary<string, (int Times, DateTimeOffset Until)> _stores = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Whether an error means that the store doesn't want the bot now.
    /// </summary>
    /// <param name="exception">Why the search failed.</param>
    /// <returns>True for a refusal; false for a store that is down or slow.</returns>
    public static bool IsRefusal(Exception exception) =>
        exception is HttpRequestException { StatusCode: HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests or (HttpStatusCode)468 };

    /// <summary>
    /// Until when a store is left alone.
    /// </summary>
    /// <param name="storeName">The store.</param>
    /// <returns>The time, or null when it can be searched.</returns>
    public DateTimeOffset? WaitUntil(string storeName) =>
        _stores.TryGetValue(storeName, out var refusal) && refusal.Until > timeProvider.GetUtcNow() ? refusal.Until : null;

    /// <summary>
    /// Records how a store took one cycle.
    /// </summary>
    /// <param name="storeName">The store.</param>
    /// <param name="refusedEverything">Whether it refused and answered nothing.</param>
    /// <returns>Until when it is left alone, or null.</returns>
    public DateTimeOffset? Record(string storeName, bool refusedEverything)
    {
        if (!refusedEverything)
        {
            _stores.TryRemove(storeName, out _);
            return null;
        }

        var times = _stores.TryGetValue(storeName, out var refusal) ? refusal.Times + 1 : 1;
        var wait = TimeSpan.FromTicks(Math.Min(First.Ticks << Math.Min(times - 1, 10), Longest.Ticks));
        var until = timeProvider.GetUtcNow() + wait;
        _stores[storeName] = (times, until);
        return until;
    }
}
