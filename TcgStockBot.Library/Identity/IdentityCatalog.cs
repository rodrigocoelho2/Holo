using TcgStockBot.Library.Enums;

namespace TcgStockBot.Library.Identity;

/// <summary>
/// What the identifier knows about the games: how every set is written, and the names learned from the stores.
/// </summary>
public sealed class IdentityCatalog
{
    /// <summary>
    /// Initializes a new instance of the <see cref="IdentityCatalog"/> class.
    /// </summary>
    /// <param name="phrases">How every known set is written.</param>
    /// <param name="learnedNames">Names that stores write next to one game only ("wakanda" → Magic).</param>
    public IdentityCatalog(IEnumerable<SetPhrase> phrases, IReadOnlyDictionary<string, TcgGame>? learnedNames = null)
    {
        Phrases = [.. phrases.OrderBy(static phrase => phrase.Series).ThenByDescending(static phrase => phrase.Phrase.Length)];
        LearnedNames = [.. (learnedNames ?? new Dictionary<string, TcgGame>()).Where(static name => name.Key.Length > 6)
            .OrderByDescending(static name => name.Key.Length).ThenBy(static name => name.Key, StringComparer.Ordinal)
            .Select(static name => (name.Key, name.Value))];
    }

    /// <summary>Gets a catalog that knows no set.</summary>
    public static IdentityCatalog Empty { get; } = new([]);

    /// <summary>Gets how the sets are written, best first: a set before a series, the longest phrase first.</summary>
    public IReadOnlyList<SetPhrase> Phrases { get; }

    /// <summary>Gets the learned names, longest first.</summary>
    public IReadOnlyList<(string Name, TcgGame Game)> LearnedNames { get; }
}
