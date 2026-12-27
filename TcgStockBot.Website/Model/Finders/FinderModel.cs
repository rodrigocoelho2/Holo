using TcgStockBot.Sdk;
using TcgStockBot.Sdk.Models;

namespace TcgStockBot.Website.Model.Finders;

/// <summary>
/// The guided search: game, set, format and language, on the stores of the list.
/// </summary>
/// <param name="apiClient">Sdk client.</param>
public sealed class FinderModel(TcgStockBotClient apiClient) : WebsiteBaseModel(apiClient)
{
    /// <summary>Searches one store.</summary>
    /// <param name="item">The store and what to look for.</param>
    /// <returns>The result, or the errors.</returns>
    public Task<AjaxDataResult<List<ListingReportDTO>>> SearchAsync(FinderSearchRequest item) => CallAsync(() => ApiClient.FinderSearchAsync(item));

    /// <summary>Reads a free text as a guided search.</summary>
    /// <param name="item">The text.</param>
    /// <returns>The result, or the errors.</returns>
    public Task<AjaxDataResult<FinderReadDTO>> ReadAsync(FinderReadRequest item) => CallAsync(() => ApiClient.FinderReadAsync(item));
}
