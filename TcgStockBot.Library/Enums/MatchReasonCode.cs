namespace TcgStockBot.Library.Enums;

/// <summary>
/// One reason a listing is shown, hidden or left for the owner to decide.
/// </summary>
public enum MatchReasonCode
{
    /// <summary>Shown: the game, and how it was told.</summary>
    Game,

    /// <summary>Shown: the set.</summary>
    Set,

    /// <summary>Shown: the format.</summary>
    Format,

    /// <summary>Shown: the language the title says.</summary>
    Language,

    /// <summary>Shown: the title says no language.</summary>
    LanguageNotSaid,

    /// <summary>Shown: the owner said it is right.</summary>
    Approved,

    /// <summary>Hidden: another game, named in the title.</summary>
    OtherGame,

    /// <summary>Hidden: nothing in the title tells the game.</summary>
    NoGame,

    /// <summary>Hidden: another format.</summary>
    OtherFormat,

    /// <summary>Hidden: another set.</summary>
    OtherSet,

    /// <summary>Hidden: another language.</summary>
    OtherLanguage,

    /// <summary>Hidden: something that is not a sealed product.</summary>
    NotAProduct,

    /// <summary>Hidden: a word the task needs is missing.</summary>
    MissingWord,

    /// <summary>Hidden: a word the task excludes.</summary>
    ExcludedWord,

    /// <summary>Hidden: the owner said "Not this".</summary>
    Taught,

    /// <summary>To decide: a translated set name and no language.</summary>
    LocalSetName,

    /// <summary>To decide: looks like several products together.</summary>
    Lot,

    /// <summary>To decide: an unfinished store page.</summary>
    Draft,

    /// <summary>To decide: the box is damaged.</summary>
    Damaged,

    /// <summary>To decide: the price is too low to be this format.</summary>
    PriceTooLow,

    /// <summary>To decide: the price is far below what the product usually costs (the detail, in euros).</summary>
    PriceFarBelow,

    /// <summary>To decide: the store cuts the title short and its page didn't settle the set and the format.</summary>
    TitleCut,

    /// <summary>To decide: a format that always belongs to a set, and a set that isn't known (the detail is the format).</summary>
    SetUnknown,
}
