namespace TcgStockBot.Library.Enums;

/// <summary>
/// What the owner said about a listing.
/// </summary>
public enum LessonAnswer
{
    /// <summary>"Not this": hide it.</summary>
    NotThis,

    /// <summary>"This is right": show it.</summary>
    Right,
}

/// <summary>
/// How far a lesson goes.
/// </summary>
public enum LessonScope
{
    /// <summary>That product page, and the same title in any other store.</summary>
    Listing,

    /// <summary>Every title that has the words of the lesson.</summary>
    Words,
}
