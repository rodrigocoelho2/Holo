using Microsoft.AspNetCore.Mvc;
using TcgStockBot.Sdk;
using TcgStockBot.Sdk.Models;
using TcgStockBot.Website.Model.Lessons;

namespace TcgStockBot.Website.Controllers;

/// <summary>
/// What the owner taught about the search results.
/// </summary>
/// <param name="apiClient">Sdk client.</param>
public class LessonController(TcgStockBotClient apiClient) : WebsiteBaseController(apiClient)
{
    /// <summary>What was taught, newest first.</summary>
    /// <returns>JSON <c>AjaxDataResult</c>.</returns>
    [HttpGet]
    public async Task<IActionResult> ListAsync()
    {
        var model = new LessonModel(ApiClient);
        return Json(await model.ListAsync());
    }

    /// <summary>Teaches a lesson.</summary>
    /// <param name="item">The listing and the answer.</param>
    /// <returns>JSON <c>AjaxDataResult</c>.</returns>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveAsync([FromBody] LessonSaveRequest item)
    {
        var model = new LessonModel(ApiClient);
        return Json(await model.SaveAsync(item));
    }

    /// <summary>Undoes a lesson, or brings it back.</summary>
    /// <param name="item">The lesson.</param>
    /// <returns>JSON <c>AjaxDataResult</c>.</returns>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UndoAsync([FromBody] LessonUndoRequest item)
    {
        var model = new LessonModel(ApiClient);
        return Json(await model.UndoAsync(item));
    }
}
