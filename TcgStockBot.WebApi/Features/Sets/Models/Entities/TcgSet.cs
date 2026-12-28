using TcgStockBot.Library.Enums;

namespace TcgStockBot.WebApi.Features.Sets.Models.Entities;

/// <summary>
/// One set (expansion) of a game: what a product belongs to, so the same set is one product family whatever task
/// found it. The built-in list lives in Features/Sets/Data/set-defaults.json; the releases (releases.json) add theirs.
/// </summary>
public sealed class TcgSet
{
    /// <summary>Gets or sets the stable identifier ("pkm-me05").</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets the name as the stores write it ("Pitch Black").</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the game.</summary>
    public TcgGame Game { get; set; } = TcgGame.Pokemon;

    /// <summary>Gets or sets the set code ("ME05", "OP-13"), when the game has one.</summary>
    public string? Code { get; set; }

    /// <summary>Gets or sets the English release date, when known.</summary>
    public DateOnly? ReleaseDate { get; set; }

    /// <summary>Gets or sets other ways stores write the set ("mega evolution 5").</summary>
    public List<string> Aliases { get; set; } = [];

    /// <summary>Gets or sets the names of its translated editions ("oscuridad absoluta"): the same set, but maybe not in English.</summary>
    public List<string> LocalNames { get; set; } = [];

    /// <summary>
    /// Gets or sets the products whose name alone tells the set ("wakanda forever"). Unlike an alias, the words stay part of
    /// the product: they tell one deck of the set from another.
    /// </summary>
    public List<string> Products { get; set; } = [];

    /// <summary>
    /// Gets or sets a value indicating whether the name is also the name of the series ("Mega Evolution",
    /// "Scarlet &amp; Violet"): it only counts when no other set of the game is named in the title.
    /// </summary>
    public bool Series { get; set; }

    /// <summary>Gets or sets the release (releases.json) merged into this set, or null for a set only the app knows.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public string? ReleaseId { get; set; }

    /// <summary>Gets or sets a value indicating whether the app learned it from the stores (learned-sets.json).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool Learned { get; set; }

    /// <summary>Gets or sets the earlier identifiers of the set, so product pages and corrections made under them keep working.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public List<string> OldIds { get; set; } = [];
}
