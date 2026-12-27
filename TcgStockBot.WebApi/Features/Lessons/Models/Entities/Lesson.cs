using TcgStockBot.Library.Enums;

namespace TcgStockBot.WebApi.Features.Lessons.Models.Entities;

/// <summary>
/// Something the owner taught about a listing (lessons.json). Never deleted: undoing one only stops it.
/// </summary>
public sealed class Lesson
{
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

    /// <summary>Gets or sets the words that hide a title (<see cref="LessonScope.Words"/>).</summary>
    public string Words { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether it was in stock when the owner answered: no alert for what they just saw.</summary>
    public bool InStock { get; set; }

    /// <summary>Gets or sets when it was undone; null while it counts.</summary>
    public DateTimeOffset? UndoneAt { get; set; }
}
