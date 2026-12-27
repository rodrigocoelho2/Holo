using Microsoft.Extensions.Options;
using TcgStockBot.WebApi.Features.Monitors.Models.DTOs;
using TcgStockBot.WebApi.Features.StockTasks.Repositories;
using TcgStockBot.WebApi.Features.StockTasks.Services;
using TcgStockBot.WebApi.Features.Stores.Repositories;
using TcgStockBot.WebApi.Features.Stores.Services.Adapters;

namespace TcgStockBot.WebApi.Features.Monitors.Services;

/// <summary>
/// Judges the results of the last cycle again after the owner teaches something, without asking the stores.
/// </summary>
internal interface IVerdictRefresher
{
    /// <summary>
    /// Applies the current lessons, sets and settings to the results on the dashboard.
    /// </summary>
    /// <returns>The task.</returns>
    Task RefreshAsync();
}

/// <summary>
/// Default <see cref="IVerdictRefresher"/>.
/// </summary>
/// <param name="activity">The results of the last searches.</param>
/// <param name="stockTaskRepository">Tasks.</param>
/// <param name="storeRepository">Stores.</param>
/// <param name="matcherFactory">Builds the matcher.</param>
/// <param name="options">Module options.</param>
internal sealed class VerdictRefresher(
    BotActivity activity,
    IStockTaskRepository stockTaskRepository,
    IStoreRepository storeRepository,
    IProductMatcherFactory matcherFactory,
    IOptions<TcgStockBotOptions> options) : IVerdictRefresher
{
    /// <inheritdoc />
    public async Task RefreshAsync()
    {
        if (options.Value.CompareMatchers)
        {
            return;
        }

        var tasks = (await stockTaskRepository.ListAsync()).ToDictionary(static task => task.Id, StringComparer.OrdinalIgnoreCase);
        var stores = (await storeRepository.ListAsync()).ToDictionary(static store => store.Name, StringComparer.OrdinalIgnoreCase);
        var matcher = await matcherFactory.CreateAsync();

        foreach (var report in activity.Searches().Where(static report => report.Succeeded))
        {
            if (!tasks.TryGetValue(report.StockTaskId, out var task) || !stores.TryGetValue(report.StoreName, out var store))
            {
                continue;
            }

            activity.Replace(report, report.WithListings([.. report.Listings.Select(listing => listing.WithVerdict(matcher.Evaluate(task,
                new StoreListing(store.Name, listing.Title, new Uri(listing.Url), listing.Price, listing.InStock, listing.ProductId, listing.Currency, listing.Seller, listing.PreOrder, listing.ImageUrl),
                store.UnmarkedLanguage)))]));
        }
    }
}
