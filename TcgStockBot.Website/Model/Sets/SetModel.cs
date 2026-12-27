using TcgStockBot.Sdk;
using TcgStockBot.Sdk.Models;

namespace TcgStockBot.Website.Model.Sets;

/// <summary>
/// The sets of every game, with the ones the app learned.
/// </summary>
/// <param name="apiClient">Sdk client.</param>
public sealed class SetModel(TcgStockBotClient apiClient) : WebsiteBaseModel(apiClient)
{
    /// <summary>Every set.</summary>
    /// <returns>The result, or the errors.</returns>
    public Task<AjaxDataResult<List<SetDTO>>> ListAsync() => CallAsync(() => ApiClient.SetListAsync());

    /// <summary>Says that a learned set is not one, or takes that back.</summary>
    /// <param name="item">The set and the answer.</param>
    /// <returns>The result, or the errors.</returns>
    public Task<AjaxDataResult<bool>> RejectAsync(SetRejectRequest item) => CallAsync(() => ApiClient.SetRejectAsync(item));
}
