using TcgStockBot.Library.Enums;
using TcgStockBot.WebApi.Features.Lessons.Models.Entities;

namespace TcgStockBot.WebApi.Features.Lessons.Models.DTOs;

/// <summary>
/// One lesson, as shown in the list of what was taught.
/// </summary>
public sealed class LessonDTO
{
    /// <summary>
    /// Initializes a new instance of the <see cref="LessonDTO"/> class.
    /// </summary>
    public LessonDTO()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="LessonDTO"/> class from a lesson.
    /// </summary>
    /// <param name="entity">The lesson.</param>
    public LessonDTO(Lesson entity)
    {
        Id = entity.Id;
        At = entity.At;
        Answer = entity.Answer;
        Scope = entity.Scope;
        StockTaskId = entity.StockTaskId;
        StoreName = entity.StoreName;
        Title = entity.Title;
        Url = entity.Url;
        ImageUrl = entity.ImageUrl;
        Words = entity.Words;
        UndoneAt = entity.UndoneAt;
    }

    /// <summary>Gets or sets the identifier.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets when it was taught.</summary>
    public DateTimeOffset At { get; set; }

    /// <summary>Gets or sets what the owner said.</summary>
    public LessonAnswer Answer { get; set; }

    /// <summary>Gets or sets how far it goes.</summary>
    public LessonScope Scope { get; set; }

    /// <summary>Gets or sets the task it is for, or null for every task.</summary>
    public string? StockTaskId { get; set; }

    /// <summary>Gets or sets the store of the listing.</summary>
    public string StoreName { get; set; } = string.Empty;

    /// <summary>Gets or sets the title of the listing.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Gets or sets the product page.</summary>
    public string Url { get; set; } = string.Empty;

    /// <summary>Gets or sets the product photo, when there was one.</summary>
    public string? ImageUrl { get; set; }

    /// <summary>Gets or sets the words that hide a title.</summary>
    public string Words { get; set; } = string.Empty;

    /// <summary>Gets or sets when it was undone; null while it counts.</summary>
    public DateTimeOffset? UndoneAt { get; set; }
}

/// <summary>
/// Teaches one lesson.
/// </summary>
public sealed class LessonSaveRequest
{
    /// <summary>Gets or sets what the owner said.</summary>
    public LessonAnswer Answer { get; set; }

    /// <summary>Gets or sets how far it goes.</summary>
    public LessonScope Scope { get; set; }

    /// <summary>Gets or sets the task it is for, or null for every task.</summary>
    public string? StockTaskId { get; set; }

    /// <summary>Gets or sets the store of the listing.</summary>
    public string StoreName { get; set; } = string.Empty;

    /// <summary>Gets or sets the title of the listing.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Gets or sets the product page.</summary>
    public string Url { get; set; } = string.Empty;

    /// <summary>Gets or sets the product photo.</summary>
    public string? ImageUrl { get; set; }

    /// <summary>Gets or sets the words that hide a title; they must be in the title of the listing.</summary>
    public string Words { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether the listing is in stock now.</summary>
    public bool InStock { get; set; }
}

/// <summary>
/// Undoes a lesson, or brings it back.
/// </summary>
public sealed class LessonUndoRequest
{
    /// <summary>Gets or sets the lesson.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether it stops counting; false brings it back.</summary>
    public bool Undone { get; set; } = true;
}
