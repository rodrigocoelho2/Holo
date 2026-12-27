using TcgStockBot.WebApi.Features.Stores.Services.Adapters;

namespace TcgStockBot.WebApi.Features.Alerts.Models;

/// <summary>
/// The same product in another store, known to be in stock.
/// </summary>
/// <param name="StoreName">The store.</param>
/// <param name="Price">Its price.</param>
/// <param name="Shipping">What it charges to ship it, when known.</param>
public sealed record OtherOffer(string StoreName, decimal? Price, decimal? Shipping = null);

/// <summary>
/// A listing that satisfies a stock task right now (in-memory, during a check cycle).
/// </summary>
/// <param name="StockTaskId">The task identifier.</param>
/// <param name="StockTaskName">The task name.</param>
/// <param name="Listing">The matching listing.</param>
/// <param name="LanguageToConfirm">Whether the title had no language marker and must be checked on the page.</param>
/// <param name="PreviousPrice">For a price-drop alert, the price of the previous alert; null for a new product.</param>
/// <param name="Msrp">The MSRP reference price of the product, when known.</param>
/// <param name="Shipping">What the store charges to ship it (0 = free), when the store's shipping is known.</param>
/// <param name="ProductKey">The product, the same in every store; null when the title doesn't tell it for sure.</param>
/// <param name="Target">The price the owner was waiting for, when this offer reached it.</param>
/// <param name="AlsoAt">The other stores that have it, cheapest first.</param>
public sealed record StockAlert(string StockTaskId, string StockTaskName, StoreListing Listing, bool LanguageToConfirm, decimal? PreviousPrice = null, decimal? Msrp = null, decimal? Shipping = null,
    string? ProductKey = null, decimal? Target = null, IReadOnlyList<OtherOffer>? AlsoAt = null)
{
    /// <summary>Gets a value indicating whether this alert is a price drop on a product that was already alerted.</summary>
    public bool IsPriceDrop => PreviousPrice is not null;

    /// <summary>Gets what it costs at home, or without shipping when that is not known.</summary>
    public decimal? Total => Listing.Price + (Shipping ?? 0m);

    /// <summary>Gets the key identifying the same product on the same store for the same task, across cycles.</summary>
    public string Key => $"{SearchKey(Listing.StoreName, StockTaskId)}|{Listing.Url.GetLeftPart(UriPartial.Path)}";

    /// <summary>
    /// Identifies one search: one task on one store.
    /// </summary>
    /// <param name="storeName">The store name.</param>
    /// <param name="stockTaskId">The task identifier.</param>
    /// <returns>"store|task".</returns>
    public static string SearchKey(string storeName, string stockTaskId) => $"{storeName}|{stockTaskId}";
}
