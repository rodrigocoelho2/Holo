using TcgStockBot.Library.Enums;

namespace TcgStockBot.Sdk.Models;

/// <summary>Mirror of the WebApi FinderSearchRequest.</summary>
public sealed class FinderSearchRequest
{
    public string StoreName { get; set; } = string.Empty;
    public string Query { get; set; } = string.Empty;
    public TcgGame Game { get; set; } = TcgGame.Pokemon;
    public List<string> SetIds { get; set; } = [];
    public List<string> Kinds { get; set; } = [];
    public TaskLanguage Language { get; set; } = TaskLanguage.English;
}

/// <summary>Mirror of the WebApi FinderReadRequest.</summary>
public sealed class FinderReadRequest
{
    public string Text { get; set; } = string.Empty;
}

/// <summary>Mirror of the WebApi FinderReadDTO.</summary>
public sealed class FinderReadDTO
{
    public TcgGame? Game { get; set; }
    public string? SetId { get; set; }
    public string? Kind { get; set; }
    public TaskLanguage Language { get; set; } = TaskLanguage.English;
}
