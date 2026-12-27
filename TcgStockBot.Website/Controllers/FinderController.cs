using Microsoft.AspNetCore.Mvc;
using TcgStockBot.Sdk;
using TcgStockBot.Sdk.Models;
using TcgStockBot.Website.Model.Finders;

namespace TcgStockBot.Website.Controllers;

/// <summary>
/// The guided search: game, set, format and language, on the stores of the list.
/// </summary>
/// <param name="apiClient">Sdk client.</param>
public class FinderController(TcgStockBotClient apiClient) : WebsiteBaseController(apiClient)
{
    /// <summary>Searches one store.</summary>
    /// <param name="item">The store and what to look for.</param>
    /// <returns>JSON <c>AjaxDataResult</c>.</returns>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SearchAsync([FromBody] FinderSearchRequest item)
    {
        var model = new FinderModel(ApiClient);
        return Json(await model.SearchAsync(item));
    }

    /// <summary>Reads a free text as a guided search.</summary>
    /// <param name="item">The text.</param>
    /// <returns>JSON <c>AjaxDataResult</c>.</returns>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReadAsync([FromBody] FinderReadRequest item)
    {
        var model = new FinderModel(ApiClient);
        return Json(await model.ReadAsync(item));
    }
}
