using TcgStockBot.Library.Enums;
using TcgStockBot.WebApi.Extensions.Data;
using TcgStockBot.WebApi.Features.Monitors.Models.DTOs;

namespace TcgStockBot.WebApi.Features.Monitors.Services;

/// <summary>
/// The keyword matcher and the product identity side by side for one cycle, saved to matcher-comparison.json.
/// </summary>
internal sealed class MatcherComparison
{
    private readonly List<Line> _lines = [];
    private int _listings;

    /// <summary>
    /// Adds the results of one search.
    /// </summary>
    /// <param name="report">The search, with both outcomes.</param>
    public void Add(SearchReportDTO report)
    {
        _listings += report.Listings.Count;
        _lines.AddRange(report.Listings.Where(static listing => listing.OtherOutcome is not null).Select(listing => new Line(
            report.StockTaskId, report.StoreName, listing.Title, listing.Url, listing.Price, listing.InStock, listing.Outcome, listing.OtherOutcome!.Value,
            string.Join("; ", listing.Reasons.Select(static reason => $"{reason.Code} {reason.Detail}".Trim())))));
    }

    /// <summary>
    /// Saves the totals and every listing the two disagree on.
    /// </summary>
    /// <param name="dataContext">Data files.</param>
    /// <param name="at">When the cycle ended.</param>
    /// <returns>The task.</returns>
    public Task SaveAsync(BotDataContext dataContext, DateTimeOffset at)
    {
        static Dictionary<string, int> Count(IEnumerable<MatchOutcome> outcomes) =>
            outcomes.CountBy(static outcome => outcome.ToString()).OrderByDescending(static pair => pair.Value).ToDictionary();

        return JsonFile.WriteAsync(Path.Combine(dataContext.DataDirectory, "matcher-comparison.json"), new
        {
            At = at,
            Listings = _listings,
            Before = Count(_lines.Select(static line => line.Before)),
            After = Count(_lines.Select(static line => line.After)),
            Changed = _lines.Where(static line => line.Before.IsRelevant() != line.After.IsRelevant() || line.Before.IsMatch() != line.After.IsMatch()
                || line.After == MatchOutcome.Review),
        }, CancellationToken.None);
    }

    private sealed record Line(string Task, string Store, string Title, string Url, decimal? Price, bool InStock, MatchOutcome Before, MatchOutcome After, string Why);
}
