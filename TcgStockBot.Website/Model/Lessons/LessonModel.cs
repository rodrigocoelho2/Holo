using TcgStockBot.Sdk;
using TcgStockBot.Sdk.Models;

namespace TcgStockBot.Website.Model.Lessons;

/// <summary>
/// What the owner taught about the search results.
/// </summary>
/// <param name="apiClient">Sdk client.</param>
public sealed class LessonModel(TcgStockBotClient apiClient) : WebsiteBaseModel(apiClient)
{
    /// <summary>What was taught, newest first.</summary>
    /// <returns>The result, or the errors.</returns>
    public Task<AjaxDataResult<List<LessonDTO>>> ListAsync() => CallAsync(() => ApiClient.LessonListAsync());

    /// <summary>Teaches a lesson.</summary>
    /// <param name="item">The listing and the answer.</param>
    /// <returns>The result, or the errors.</returns>
    public Task<AjaxDataResult<LessonDTO>> SaveAsync(LessonSaveRequest item) => CallAsync(() => ApiClient.LessonSaveAsync(item));

    /// <summary>Undoes a lesson, or brings it back.</summary>
    /// <param name="item">The lesson.</param>
    /// <returns>The result, or the errors.</returns>
    public Task<AjaxDataResult<bool>> UndoAsync(LessonUndoRequest item) => CallAsync(() => ApiClient.LessonUndoAsync(item));
}
