using TcgStockBot.Library.Enums;

namespace TcgStockBot.Sdk.Models;

/// <summary>Mirror of the WebApi LessonDTO.</summary>
public sealed class LessonDTO
{
    public string Id { get; set; } = string.Empty;
    public DateTimeOffset At { get; set; }
    public LessonAnswer Answer { get; set; }
    public LessonScope Scope { get; set; }
    public string? StockTaskId { get; set; }
    public string StoreName { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string? ImageUrl { get; set; }
    public string Words { get; set; } = string.Empty;
    public DateTimeOffset? UndoneAt { get; set; }
}

/// <summary>Mirror of the WebApi LessonSaveRequest.</summary>
public sealed class LessonSaveRequest
{
    public LessonAnswer Answer { get; set; }
    public LessonScope Scope { get; set; }
    public string? StockTaskId { get; set; }
    public string StoreName { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string? ImageUrl { get; set; }
    public string Words { get; set; } = string.Empty;
    public bool InStock { get; set; }
}

/// <summary>Mirror of the WebApi LessonUndoRequest.</summary>
public sealed class LessonUndoRequest
{
    public string Id { get; set; } = string.Empty;
    public bool Undone { get; set; } = true;
}
