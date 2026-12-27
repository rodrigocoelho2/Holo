using Microsoft.AspNetCore.Mvc;
using TcgStockBot.Sdk;
using TcgStockBot.Sdk.Models;
using TcgStockBot.Website.Model.Targets;

namespace TcgStockBot.Website.Controllers;

/// <summary>
/// "Tell me at €X", per product.
/// </summary>
/// <param name="apiClient">Sdk client.</param>
public class TargetController(TcgStockBotClient apiClient) : WebsiteBaseController(apiClient)
{
    /// <summary>The prices to wait for.</summary>
    /// <returns>JSON <c>AjaxDataResult</c>.</returns>
    [HttpGet]
    public async Task<IActionResult> ListAsync()
    {
        var model = new TargetModel(ApiClient);
        return Json(await model.ListAsync());
    }

    /// <summary>Sets the price of a product, or removes it.</summary>
    /// <param name="item">The product and the price.</param>
    /// <returns>JSON <c>AjaxDataResult</c>.</returns>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveAsync([FromBody] PriceTargetSaveRequest item)
    {
        var model = new TargetModel(ApiClient);
        return Json(await model.SaveAsync(item));
    }
}
