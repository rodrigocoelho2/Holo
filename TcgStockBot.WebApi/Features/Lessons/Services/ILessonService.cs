using TcgStockBot.Library.Services;
using TcgStockBot.WebApi.Features.Lessons.Models.DTOs;

namespace TcgStockBot.WebApi.Features.Lessons.Services;

/// <summary>
/// What the owner taught: "Not this" and "This is right".
/// </summary>
internal interface ILessonService
{
    /// <summary>
    /// Lists what was taught, newest first, undone lessons included.
    /// </summary>
    /// <returns>The lessons.</returns>
    Task<ServiceApiResponse<List<LessonDTO>>> ListAsync();

    /// <summary>
    /// Teaches a lesson.
    /// </summary>
    /// <param name="item">The listing and the answer.</param>
    /// <returns>The lesson, or the validation problems.</returns>
    Task<ServiceApiResponse<LessonDTO>> SaveAsync(LessonSaveRequest item);

    /// <summary>
    /// Undoes a lesson, or brings it back.
    /// </summary>
    /// <param name="item">The lesson.</param>
    /// <returns>Success, or not found.</returns>
    Task<ServiceApiResponse<string>> UndoAsync(LessonUndoRequest item);

    /// <summary>
    /// The lessons that count now.
    /// </summary>
    /// <returns>The book.</returns>
    Task<LessonBook> BookAsync();
}
