using TcgStockBot.Library.Enums;

namespace TcgStockBot.WebApi.Features.Sets.Models.Entities;

/// <summary>
/// What the app learned from the stores' titles (learned-sets.json).
/// </summary>
public sealed class LearnedData
{
    /// <summary>Gets or sets the sets learned so far. Never removed: one the owner rejects is only marked.</summary>
    public List<LearnedSet> Sets { get; set; } = [];

    /// <summary>Gets or sets the names that several stores write next to one game only, with that game.</summary>
    public Dictionary<string, TcgGame> Names { get; set; } = [];
}

/// <summary>
/// One set the app learned by itself.
/// </summary>
public sealed class LearnedSet
{
    /// <summary>Gets or sets the stable identifier ("new-magic-nauctis-the-sunken-realm").</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets the name as the stores write it.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the game.</summary>
    public TcgGame Game { get; set; }

    /// <summary>Gets or sets how many stores write it.</summary>
    public int Stores { get; set; }

    /// <summary>Gets or sets when it was learned.</summary>
    public DateTimeOffset LearnedAt { get; set; }

    /// <summary>Gets or sets a value indicating whether the owner said it is not a set.</summary>
    public bool Rejected { get; set; }
}
