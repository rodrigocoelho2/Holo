using TcgStockBot.Library.Enums;

namespace TcgStockBot.WebApi.Features.Finders.Models.DTOs;

/// <summary>
/// A guided search on one store: what to look for, not how to write it.
/// </summary>
public sealed class FinderSearchRequest
{
    /// <summary>Gets or sets the store: one of the list, never an address.</summary>
    public string StoreName { get; set; } = string.Empty;

    /// <summary>Gets or sets the text sent to the store.</summary>
    public string Query { get; set; } = string.Empty;

    /// <summary>Gets or sets the game.</summary>
    public TcgGame Game { get; set; } = TcgGame.Pokemon;

    /// <summary>Gets or sets the sets wanted; empty = any set.</summary>
    public List<string> SetIds { get; set; } = [];

    /// <summary>Gets or sets the formats wanted; empty = every sealed product.</summary>
    public List<string> Kinds { get; set; } = [];

    /// <summary>Gets or sets the language.</summary>
    public TaskLanguage Language { get; set; } = TaskLanguage.English;
}

/// <summary>
/// A text to read as a guided search ("30th booster bundle").
/// </summary>
public sealed class FinderReadRequest
{
    /// <summary>Gets or sets the text.</summary>
    public string Text { get; set; } = string.Empty;
}

/// <summary>
/// What a text says: any part can be missing.
/// </summary>
public sealed class FinderReadDTO
{
    /// <summary>Gets or sets the game, or null.</summary>
    public TcgGame? Game { get; set; }

    /// <summary>Gets or sets the set, or null.</summary>
    public string? SetId { get; set; }

    /// <summary>Gets or sets the format code, or null.</summary>
    public string? Kind { get; set; }

    /// <summary>Gets or sets the language.</summary>
    public TaskLanguage Language { get; set; } = TaskLanguage.English;
}
