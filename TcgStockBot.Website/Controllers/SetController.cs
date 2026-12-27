using Microsoft.AspNetCore.Mvc;
using TcgStockBot.Sdk;
using TcgStockBot.Sdk.Models;
using TcgStockBot.Website.Model.Sets;

namespace TcgStockBot.Website.Controllers;

/// <summary>
/// The sets of every game, with the ones the app learned.
/// </summary>
/// <param name="apiClient">Sdk client.</param>
public class SetController(TcgStockBotClient apiClient) : WebsiteBaseController(apiClient)
{
    /// <summary>Every set.</summary>
    /// <returns>JSON <c>AjaxDataResult</c>.</returns>
    [HttpGet]
    public async Task<IActionResult> ListAsync()
    {
        var model = new SetModel(ApiClient);
        return Json(await model.ListAsync());
    }

    /// <summary>Says that a learned set is not one, or takes that back.</summary>
    /// <param name="item">The set and the answer.</param>
    /// <returns>JSON <c>AjaxDataResult</c>.</returns>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RejectAsync([FromBody] SetRejectRequest item)
    {
        var model = new SetModel(ApiClient);
        return Json(await model.RejectAsync(item));
    }
}
