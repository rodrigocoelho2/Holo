using TcgStockBot.Library.Enums;
using TcgStockBot.WebApi.Features.Sets.Models.Entities;

namespace TcgStockBot.WebApi.Features.Sets.Models.DTOs;

/// <summary>
/// One set, as the guided search shows it.
/// </summary>
public sealed class SetDTO
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SetDTO"/> class.
    /// </summary>
    public SetDTO()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SetDTO"/> class from a set.
    /// </summary>
    /// <param name="set">The set.</param>
    /// <param name="learned">What was learned about it, for a learned set.</param>
    public SetDTO(TcgSet set, LearnedSet? learned = null)
    {
        Id = set.Id;
        Name = set.Name;
        Game = set.Game;
        Code = set.Code;
        ReleaseDate = set.ReleaseDate;
        Learned = set.Learned;
        Stores = learned?.Stores;
        LearnedAt = learned?.LearnedAt;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="SetDTO"/> class from a learned set the owner rejected.
    /// </summary>
    /// <param name="set">The learned set.</param>
    public SetDTO(LearnedSet set)
    {
        Id = set.Id;
        Name = set.Name;
        Game = set.Game;
        Learned = true;
        Stores = set.Stores;
        LearnedAt = set.LearnedAt;
        Rejected = set.Rejected;
    }

    /// <summary>Gets or sets the identifier.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets the name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Gets or sets the game.</summary>
    public TcgGame Game { get; set; }

    /// <summary>Gets or sets the set code, when the game has one.</summary>
    public string? Code { get; set; }

    /// <summary>Gets or sets the release date, when known.</summary>
    public DateOnly? ReleaseDate { get; set; }

    /// <summary>Gets or sets a value indicating whether the app learned it from the stores.</summary>
    public bool Learned { get; set; }

    /// <summary>Gets or sets how many stores write a learned set.</summary>
    public int? Stores { get; set; }

    /// <summary>Gets or sets when it was learned.</summary>
    public DateTimeOffset? LearnedAt { get; set; }

    /// <summary>Gets or sets a value indicating whether the owner said it is not a set.</summary>
    public bool Rejected { get; set; }
}

/// <summary>
/// Says whether a learned set is wrong.
/// </summary>
public sealed class SetRejectRequest
{
    /// <summary>Gets or sets the learned set.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets a value indicating whether it is not a set; false takes that back.</summary>
    public bool Rejected { get; set; }
}
