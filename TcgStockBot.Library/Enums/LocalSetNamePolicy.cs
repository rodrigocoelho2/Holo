namespace TcgStockBot.Library.Enums;

/// <summary>
/// What to do with a title that has the translated name of a set ("Oscuridad Absoluta") and says no language.
/// </summary>
public enum LocalSetNamePolicy
{
    /// <summary>Leave it for the owner to decide; no alert meanwhile.</summary>
    Ask,

    /// <summary>Take it as an English product.</summary>
    Show,

    /// <summary>Take it as the translated edition: hidden.</summary>
    Hide,
}
