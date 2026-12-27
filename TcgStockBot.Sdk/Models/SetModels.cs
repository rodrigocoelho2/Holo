using TcgStockBot.Library.Enums;

namespace TcgStockBot.Sdk.Models;

/// <summary>Mirror of the WebApi SetDTO.</summary>
public sealed class SetDTO
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public TcgGame Game { get; set; }
    public string? Code { get; set; }
    public DateOnly? ReleaseDate { get; set; }
    public bool Learned { get; set; }
    public int? Stores { get; set; }
    public DateTimeOffset? LearnedAt { get; set; }
    public bool Rejected { get; set; }
}

/// <summary>Mirror of the WebApi SetRejectRequest.</summary>
public sealed class SetRejectRequest
{
    public string Id { get; set; } = string.Empty;
    public bool Rejected { get; set; }
}
