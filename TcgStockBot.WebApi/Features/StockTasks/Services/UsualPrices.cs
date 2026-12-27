using TcgStockBot.WebApi.Features.PriceHistories.Models.Entities;
using TcgStockBot.WebApi.Features.StockTasks.Models.Entities;

namespace TcgStockBot.WebApi.Features.StockTasks.Services;

/// <summary>
/// What each product usually costs: the middle price of the stores that had it lately. A price far below it is more likely
/// a loose booster, or a page with several options, than a bargain.
/// </summary>
internal static class UsualPrices
{
    /// <summary>With fewer stores there is no "usual".</summary>
    private const int MinimumStores = 3;

    private static readonly TimeSpan Lately = TimeSpan.FromDays(45);

    /// <summary>
    /// Works out the usual prices.
    /// </summary>
    /// <param name="entries">The price histories.</param>
    /// <param name="tasks">The tasks by id.</param>
    /// <param name="matcher">The matcher, still without usual prices.</param>
    /// <param name="now">The current time.</param>
    /// <returns>The usual price of each product, by product key.</returns>
    public static Dictionary<string, decimal> Find(
        IEnumerable<PriceHistoryEntry> entries, IReadOnlyDictionary<string, StockTask> tasks, ProductMatcher matcher, DateTimeOffset now) =>
        entries
            .Where(entry => entry.Points.Count > 0 && now - entry.LastSeen <= Lately)
            .Select(entry => (ProductKeys.ForEntry(entry, tasks, matcher)?.Key, entry.StoreName, entry.Points[^1].Price))
            .Where(static item => item.Key is not null && ProductKeys.IsExact(item.Key))
            .GroupBy(static item => item.Key!, StringComparer.OrdinalIgnoreCase)
            .Select(static product => (product.Key, Prices: product.GroupBy(static item => item.StoreName, StringComparer.OrdinalIgnoreCase)
                .Select(static store => store.Min(static item => item.Price)).Order().ToList()))
            .Where(static product => product.Prices.Count >= MinimumStores)
            .ToDictionary(static product => product.Key, static product => Middle(product.Prices), StringComparer.OrdinalIgnoreCase);

    private static decimal Middle(List<decimal> sorted) =>
        sorted.Count % 2 == 1 ? sorted[sorted.Count / 2] : (sorted[(sorted.Count / 2) - 1] + sorted[sorted.Count / 2]) / 2;
}
