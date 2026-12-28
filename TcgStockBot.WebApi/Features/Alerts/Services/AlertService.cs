using TcgStockBot.Library.Services;
using TcgStockBot.WebApi.Features.Alerts.Models;
using TcgStockBot.WebApi.Features.Alerts.Models.DTOs;
using TcgStockBot.WebApi.Features.Alerts.Models.Entities;
using TcgStockBot.WebApi.Features.Alerts.Repositories;

namespace TcgStockBot.WebApi.Features.Alerts.Services;

/// <summary>
/// Decides which matches are new alerts and keeps the history.
/// </summary>
/// <param name="alertRepository">Alert data access.</param>
/// <param name="timeProvider">Clock.</param>
internal sealed class AlertService(IAlertRepository alertRepository, TimeProvider timeProvider) : IAlertService
{
    private const int MaxHistoryEntries = 500;

    /// <summary>
    /// The version of the matching rules. Raise it when a change makes listings match that didn't before: each store then has
    /// one check in which they are remembered without an alert.
    /// </summary>
    private const int MatchingRules = 3;

    /// <summary>A drop alerts only when it is at least this share of the last alerted price…</summary>
    private const decimal MinimumDropPercent = 0.01m;

    /// <summary>…and at least this amount, so 5,49 € → 5,29 € or 129,99 € → 129,90 € stay quiet.</summary>
    private const decimal MinimumDropAmount = 0.50m;

    /// <summary>An offer in another store counts as known while it was seen in stock this recently.</summary>
    private static readonly TimeSpan StillCounts = TimeSpan.FromDays(1);

    /// <summary>Alerts this close together come from the same check.</summary>
    private static readonly TimeSpan SameCheck = TimeSpan.FromMinutes(30);

    /// <summary>5% less than the best known price.</summary>
    private const decimal ClearlyBetter = 0.95m;

    private readonly IAlertRepository _alertRepository = alertRepository;
    private readonly TimeProvider _timeProvider = timeProvider;
    private readonly SemaphoreSlim _stateLock = new(1, 1);

    /// <inheritdoc />
    public async Task<ServiceApiResponse<List<AlertDTO>>> ListAsync()
    {
        var history = await _alertRepository.ListHistoryAsync();
        return ServiceApiResponse<List<AlertDTO>>.Success(history.Select(static entry => new AlertDTO(entry)).ToList());
    }

    /// <inheritdoc />
    public async Task<ServiceApiResponse<string>> ResetAsync()
    {
        await _stateLock.WaitAsync();
        try
        {
            await _alertRepository.SaveStateAsync([]);
        }
        finally
        {
            _stateLock.Release();
        }

        return ServiceApiResponse<string>.Success();
    }

    /// <inheritdoc />
    public async Task<ServiceApiResponse<string>> ClearAsync()
    {
        await _alertRepository.ClearHistoryAsync();
        return ServiceApiResponse<string>.Success();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<StockAlert>> SelectNewAlertsAsync(IReadOnlyList<StockAlert> currentMatches, IReadOnlySet<string> completedSearches,
        IReadOnlySet<string>? quiet = null, Func<IReadOnlyList<StockAlert>, Task>? beforeRemembering = null, bool knownOnly = false)
    {
        await _stateLock.WaitAsync();
        try
        {
            var state = await _alertRepository.GetStateAsync();
            var currentKeys = currentMatches.Select(static match => match.Key).ToHashSet();

            foreach (var key in state.Keys.ToList())
            {
                var searchKey = key[..key.IndexOf('|', key.IndexOf('|') + 1)];
                if (completedSearches.Contains(searchKey) && !currentKeys.Contains(key))
                {
                    state.Remove(key);
                }
            }

            var newAlerts = new List<StockAlert>();
            var now = _timeProvider.GetUtcNow();

            // Cheapest first: of the same product in several stores, that one alerts and the others stay quiet.
            foreach (var match in currentMatches.DistinctBy(static match => match.Key).OrderBy(static match => match.Total ?? decimal.MaxValue))
            {
                var others = match.ProductKey is null ? [] : state
                    .Where(pair => pair.Key != match.Key && pair.Value.ProductKey == match.ProductKey && now - pair.Value.SeenAt <= StillCounts)
                    .Select(static pair => (Offer: new OtherOffer(pair.Key[..pair.Key.IndexOf('|')], pair.Value.Price, pair.Value.Shipping), pair.Value.Total, pair.Value.AlertedAt))
                    .OrderBy(static other => other.Total ?? decimal.MaxValue)
                    .ToList();
                var bestElsewhere = others.Count > 0 ? others[0].Total : null;
                var alert = match with
                {
                    AlsoAt = [.. others.Where(other => other.Offer.StoreName != match.Listing.StoreName).Select(static other => other.Offer).DistinctBy(static offer => offer.StoreName)],
                };

                if (!state.TryGetValue(match.Key, out var memory))
                {
                    if ((!knownOnly || match.Target is not null) && quiet?.Contains(match.Key) != true && (others.Count == 0 || IsBetterNews(bestElsewhere, match.Total, now - others.Max(static other => other.AlertedAt))))
                    {
                        newAlerts.Add(alert);
                    }

                    state[match.Key] = memory = new AlertMemory { AlertedAt = now, Price = match.Listing.Price };
                }
                else if (IsPriceDrop(memory.Price, match.Listing.Price))
                {
                    // A drop that still leaves it dearer than another store is no news.
                    if (quiet?.Contains(match.Key) != true && (bestElsewhere is null || match.Total <= bestElsewhere))
                    {
                        newAlerts.Add(alert with { PreviousPrice = memory.Price });
                    }

                    memory.Price = match.Listing.Price;
                }
                else if (memory.Price is null)
                {
                    memory.Price = match.Listing.Price;   // entry from before prices were remembered: start tracking now
                }

                memory.ProductKey = match.ProductKey;
                memory.Shipping = match.Shipping;
                memory.SeenAt = now;
            }

            if (newAlerts.Count > 0 && beforeRemembering is not null)
            {
                await beforeRemembering(newAlerts);
            }

            await _alertRepository.SaveStateAsync(state);
            return newAlerts;
        }
        finally
        {
            _stateLock.Release();
        }
    }

    /// <inheritdoc />
    public async Task<bool> RulesChangedAsync(string storeName)
    {
        await _stateLock.WaitAsync();
        try
        {
            return (await _alertRepository.GetRulesAsync()).GetValueOrDefault(storeName) != MatchingRules
                && (await _alertRepository.GetStateAsync()).Keys.Any(key => key.StartsWith($"{storeName}|", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            _stateLock.Release();
        }
    }

    /// <inheritdoc />
    public async Task RulesAppliedAsync(string storeName)
    {
        await _stateLock.WaitAsync();
        try
        {
            var rules = await _alertRepository.GetRulesAsync();
            if (rules.GetValueOrDefault(storeName) != MatchingRules)
            {
                rules[storeName] = MatchingRules;
                await _alertRepository.SaveRulesAsync(rules);
            }
        }
        finally
        {
            _stateLock.Release();
        }
    }

    /// <inheritdoc />
    public Task RecordAsync(IReadOnlyList<StockAlert> alerts)
    {
        var now = _timeProvider.GetUtcNow();
        var entries = alerts.Select(alert => new AlertHistory
        {
            At = now,
            WishlistItemId = alert.StockTaskId,
            WishlistItemName = alert.StockTaskName,
            StoreName = alert.Listing.StoreName,
            Title = alert.Listing.Title,
            Url = alert.Listing.Url.AbsoluteUri,
            Price = alert.Listing.Price,
            LanguageToConfirm = alert.LanguageToConfirm,
            ImageUrl = alert.Listing.ImageUrl,
            PreviousPrice = alert.PreviousPrice,
            Msrp = alert.Msrp,
            PreOrder = alert.Listing.PreOrder,
        }).ToList();

        return _alertRepository.AddHistoryAsync(entries, MaxHistoryEntries);
    }

    /// <summary>
    /// Whether a product already announced in another store is worth a second alert. The stores answer at different moments of
    /// the same check, so right after an alert only a clearly better price counts.
    /// </summary>
    private static bool IsBetterNews(decimal? best, decimal? total, TimeSpan sinceTheLast) =>
        IsPriceDrop(best, total) && (sinceTheLast > SameCheck || total <= best * ClearlyBetter);

    /// <summary>
    /// Whether the current price is low enough below the last alerted one to alert again. Only the last alerted price
    /// counts: a price that goes up and back down to where it was does not alert twice.
    /// </summary>
    /// <param name="lastAlertedPrice">The price of the last alert.</param>
    /// <param name="currentPrice">The price now.</param>
    /// <returns>True when it is a drop worth an alert.</returns>
    internal static bool IsPriceDrop(decimal? lastAlertedPrice, decimal? currentPrice) =>
        lastAlertedPrice is > 0 && currentPrice is > 0
        && lastAlertedPrice.Value - currentPrice.Value >= MinimumDropAmount
        && lastAlertedPrice.Value - currentPrice.Value >= lastAlertedPrice.Value * MinimumDropPercent;
}
