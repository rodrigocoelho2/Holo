using TcgStockBot.Library.Services;
using TcgStockBot.WebApi.Features.Alerts.Models;
using TcgStockBot.WebApi.Features.Alerts.Models.DTOs;

namespace TcgStockBot.WebApi.Features.Alerts.Services;

/// <summary>
/// Business logic for alerts.
/// </summary>
internal interface IAlertService
{
    /// <summary>
    /// Lists the alert history, newest first.
    /// </summary>
    /// <returns>The alerts.</returns>
    Task<ServiceApiResponse<List<AlertDTO>>> ListAsync();

    /// <summary>
    /// Forgets every alerted product, so everything currently in stock alerts again.
    /// </summary>
    /// <returns>Success.</returns>
    Task<ServiceApiResponse<string>> ResetAsync();

    /// <summary>
    /// Empties the alert list. The "already alerted" memory is kept, so products still in stock are not alerted again.
    /// </summary>
    /// <returns>Success.</returns>
    Task<ServiceApiResponse<string>> ClearAsync();

    /// <summary>
    /// Given what currently matches in the searches that succeeded this cycle, returns only the matches
    /// not alerted yet, and forgets matches that disappeared (sold out / removed) so a restock alerts again.
    /// A search that failed keeps its memory, so a network error never causes a duplicate alert.
    /// </summary>
    /// <param name="currentMatches">Every match found this cycle.</param>
    /// <param name="completedSearches">The <see cref="StockAlert.SearchKey"/> of each search that succeeded.</param>
    /// <param name="quiet">The <see cref="StockAlert.Key"/> of matches to remember without an alert: the owner already knows them.</param>
    /// <param name="beforeRemembering">Runs with the new alerts before they are remembered as alerted: if it fails, they alert again.</param>
    /// <param name="knownOnly">Whether offers not seen before are only remembered: the matching rules changed, not the store.</param>
    /// <returns>The new alerts: one per product, for the cheapest store.</returns>
    Task<IReadOnlyList<StockAlert>> SelectNewAlertsAsync(IReadOnlyList<StockAlert> currentMatches, IReadOnlySet<string> completedSearches,
        IReadOnlySet<string>? quiet = null, Func<IReadOnlyList<StockAlert>, Task>? beforeRemembering = null, bool knownOnly = false);

    /// <summary>
    /// Whether a store already followed has not been checked yet with the matching rules of this version: what it shows for
    /// the first time may have been there all along.
    /// </summary>
    /// <param name="storeName">The store.</param>
    /// <returns>True until <see cref="RulesAppliedAsync"/>.</returns>
    Task<bool> RulesChangedAsync(string storeName);

    /// <summary>
    /// Remembers that a store was checked with the matching rules of this version.
    /// </summary>
    /// <param name="storeName">The store.</param>
    /// <returns>A task that completes when saved.</returns>
    Task RulesAppliedAsync(string storeName);

    /// <summary>
    /// Adds sent alerts to the history.
    /// </summary>
    /// <param name="alerts">The alerts.</param>
    /// <returns>A task that completes when saved.</returns>
    Task RecordAsync(IReadOnlyList<StockAlert> alerts);
}
