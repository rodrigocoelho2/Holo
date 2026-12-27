using TcgStockBot.Sdk;
using TcgStockBot.Sdk.Models;

namespace TcgStockBot.Website.Model.Targets;

/// <summary>
/// "Tell me at €X", per product.
/// </summary>
/// <param name="apiClient">Sdk client.</param>
public sealed class TargetModel(TcgStockBotClient apiClient) : WebsiteBaseModel(apiClient)
{
    /// <summary>The prices to wait for.</summary>
    /// <returns>The result, or the errors.</returns>
    public Task<AjaxDataResult<List<PriceTargetDTO>>> ListAsync() => CallAsync(() => ApiClient.TargetListAsync());

    /// <summary>Sets the price of a product, or removes it.</summary>
    /// <param name="item">The product and the price.</param>
    /// <returns>The result, or the errors.</returns>
    public Task<AjaxDataResult<bool>> SaveAsync(PriceTargetSaveRequest item) => CallAsync(() => ApiClient.TargetSaveAsync(item));
}
