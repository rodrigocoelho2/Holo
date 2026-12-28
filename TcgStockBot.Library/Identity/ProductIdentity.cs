using TcgStockBot.Library.Enums;
using TcgStockBot.Library.Text;

namespace TcgStockBot.Library.Identity;

/// <summary>
/// One way a set is written in titles.
/// </summary>
/// <param name="Phrase">The normalized words ("pitch black", "me05", "oscuridad absoluta").</param>
/// <param name="SetId">The set.</param>
/// <param name="SetName">The English name of the set.</param>
/// <param name="Game">The game of the set.</param>
/// <param name="Series">Whether the name is also the name of the series: any other set in the title wins.</param>
/// <param name="Local">Whether it is the name of a translated edition ("Oscuridad Absoluta").</param>
public sealed record SetPhrase(string Phrase, string SetId, string SetName, TcgGame Game, bool Series = false, bool Local = false);

/// <summary>
/// How the game of a title was told.
/// </summary>
public enum GameProof
{
    /// <summary>Nothing in the title tells the game.</summary>
    None,

    /// <summary>The title names the game.</summary>
    Named,

    /// <summary>The title names a set of the game.</summary>
    Set,

    /// <summary>The title has a set or deck code of the game ("OP-13", "ST-21").</summary>
    Code,

    /// <summary>The title names a character that only that game sells products of.</summary>
    Character,

    /// <summary>The title has a name that several stores write next to the game's name.</summary>
    Learned,

    /// <summary>The format is one that only that game has (Elite Trainer Box).</summary>
    Format,

    /// <summary>The title names a game the app doesn't follow.</summary>
    OtherGame,
}

/// <summary>
/// Something in the title that makes it not a sealed product.
/// </summary>
public enum ProductFlag
{
    /// <summary>A code card for the online game.</summary>
    CodeCard,

    /// <summary>A single card.</summary>
    SingleCard,

    /// <summary>Sleeves, binders, acrylic boxes and the like.</summary>
    Accessory,

    /// <summary>Merchandise with no cards (plush, puzzle, figure).</summary>
    NotCards,

    /// <summary>A tournament or prerelease entry.</summary>
    Event,

    /// <summary>An empty box, a proxy or a live break.</summary>
    EmptyOrProxy,
}

/// <summary>
/// What a title says the product is: game + set + format + language, and what is odd about it.
/// </summary>
public sealed record ProductIdentity
{
    /// <summary>Gets the game, or null when the title doesn't tell or names a game the app doesn't follow.</summary>
    public TcgGame? Game { get; init; }

    /// <summary>Gets how the game was told.</summary>
    public GameProof Proof { get; init; }

    /// <summary>Gets the words that told the game ("one piece", "digimon", "pitch black").</summary>
    public string ProofWords { get; init; } = string.Empty;

    /// <summary>Gets the set, or null when the title names none that is known.</summary>
    public SetPhrase? Set { get; init; }

    /// <summary>Gets the translated set name the title uses ("oscuridad absoluta"), or null.</summary>
    public string? LocalSetName { get; init; }

    /// <summary>Gets the format.</summary>
    public ProductKind Kind { get; init; } = ProductKindClassifier.Other;

    /// <summary>Gets the languages the title marks, in English ("English", "Spanish"); empty when it marks none.</summary>
    public IReadOnlyList<string> Languages { get; init; } = [];

    /// <summary>Gets a value indicating whether the title has the name of a set only sold in Asia.</summary>
    public bool AsianSet { get; init; }

    /// <summary>Gets what makes it not a sealed product, with the words that say so.</summary>
    public IReadOnlyList<(ProductFlag Flag, string Words)> Flags { get; init; } = [];

    /// <summary>Gets a value indicating whether it looks like several products sold together.</summary>
    public bool IsLot { get; init; }

    /// <summary>Gets a value indicating whether it is an unfinished store page ("Copy of …").</summary>
    public bool IsDraft { get; init; }

    /// <summary>Gets a value indicating whether the title says the box is damaged.</summary>
    public bool IsDamaged { get; init; }

    /// <summary>Gets the most complete name there is (the address words when the store cut the title short).</summary>
    public string FullName { get; init; } = string.Empty;

    /// <summary>
    /// Gets a value indicating whether the store cut the title short and what is left, with the address, doesn't settle the
    /// set and the format: only the product page does.
    /// </summary>
    public bool NeedsPage { get; init; }

    /// <summary>Gets a value indicating whether the title marks English.</summary>
    public bool IsEnglish => Languages.Contains(ProductIdentifier.English);

    /// <summary>Gets the language as the rest of the app knows it.</summary>
    public ProductLanguage Language => (IsEnglish, Languages.Count > 0) switch
    {
        (true, _) => ProductLanguage.English,
        (false, true) when Languages.Contains(ProductIdentifier.Japanese) => ProductLanguage.Japanese,
        (false, true) => ProductLanguage.NonEnglish,
        _ => AsianSet ? ProductLanguage.NonEnglish : ProductLanguage.Unknown,
    };
}
