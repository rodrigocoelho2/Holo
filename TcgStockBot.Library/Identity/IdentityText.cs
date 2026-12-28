using System.Text.RegularExpressions;
using TcgStockBot.Library.Text;

namespace TcgStockBot.Library.Identity;

/// <summary>
/// A store title ready to be read: normalized words, plus the words of the product address when the store cut the title
/// short ("Pokemon S&amp;V Paldean Fates..." → "pokemon-sv-paldean-fates-booster-bundle").
/// </summary>
internal sealed partial class IdentityText
{
    /// <summary>Phrases accepted when the store also cut the address in the middle of them ("…-premium-collecti").</summary>
    private static readonly string[] OftenCut = ["elite trainer box", "premium collection", "commander deck"];

    private readonly string _slugEnd;

    /// <summary>
    /// Initializes a new instance of the <see cref="IdentityText"/> class.
    /// </summary>
    /// <param name="title">The title as the store shows it.</param>
    /// <param name="url">The product page, read only when the title is cut short.</param>
    public IdentityText(string title, string? url = null)
    {
        Raw = title;
        Title = $" {Normalize(title)} ";
        IsCut = title.TrimEnd() is { } trimmed && (trimmed.EndsWith("...", StringComparison.Ordinal) || trimmed.EndsWith('…'));
        var slug = IsCut ? SlugWords(url) : string.Empty;
        Slug = slug.Length > 0 ? $" {slug} " : string.Empty;
        _slugEnd = Slug.TrimEnd();
    }

    /// <summary>Gets the title as the store shows it.</summary>
    public string Raw { get; }

    /// <summary>Gets the normalized title, padded with spaces.</summary>
    public string Title { get; }

    /// <summary>Gets the normalized words of the address, padded with spaces; empty when the title is whole.</summary>
    public string Slug { get; }

    /// <summary>Gets a value indicating whether the store cut the title short ("…").</summary>
    public bool IsCut { get; }

    /// <summary>Gets a value indicating whether a phrase was only found by completing an address that ends in the middle of it.</summary>
    public bool IsGuess { get; private set; }

    /// <summary>Gets the most complete name there is: the address words of a cut title, else the title.</summary>
    public string FullName => Slug.Length > Title.Length ? Slug.Trim() : Raw;

    /// <summary>
    /// Lower case, no accents, "&amp;" as "and", "'s" joined ("Marvel's" → "marvels"), words separated by one space.
    /// </summary>
    /// <param name="text">Any text.</param>
    /// <returns>The normalized words.</returns>
    public static string Normalize(string text)
    {
        var plain = TextNormalizer.Normalize(text.Replace('’', '\'').Replace("º", string.Empty, StringComparison.Ordinal).Replace("ª", string.Empty, StringComparison.Ordinal));
        plain = PossessiveS().Replace(plain, "s").Replace("&", " and ", StringComparison.Ordinal);
        return string.Join(' ', Word().Matches(plain).Select(static match => match.Value));
    }

    /// <summary>Whether the title or the address has one of the phrases, as whole words.</summary>
    /// <param name="phrases">Normalized phrases.</param>
    /// <returns>True when one is there.</returns>
    public bool Has(params string[] phrases) => Find(phrases) is not null;

    /// <summary>The first of the phrases that the title or the address has, as whole words.</summary>
    /// <param name="phrases">Normalized phrases.</param>
    /// <returns>The phrase, or null.</returns>
    public string? Find(IEnumerable<string> phrases) => phrases.FirstOrDefault(phrase =>
    {
        var padded = $" {phrase} ";
        if (Title.Contains(padded, StringComparison.Ordinal) || Slug.Contains(padded, StringComparison.Ordinal))
        {
            return true;
        }

        var completed = Slug.Length > 0 && SlugEndsInside(phrase);
        IsGuess |= completed;
        return completed;
    });

    /// <summary>Whether the title has the word (the address counts for a cut title).</summary>
    /// <param name="word">A normalized word.</param>
    /// <returns>True when it is there.</returns>
    public bool HasWord(string word) =>
        Title.Contains($" {word} ", StringComparison.Ordinal) || Slug.Contains($" {word} ", StringComparison.Ordinal);

    /// <summary>
    /// The store cut its own address in the middle of the phrase. One whole word is not enough when the phrase has more:
    /// "…-18-boosters" is not the start of "boosters box".
    /// </summary>
    private bool SlugEndsInside(string phrase)
    {
        if (phrase.Length <= 6)
        {
            return false;
        }

        var firstWord = phrase.Split(' ')[0].Length;
        for (var length = phrase.Length - 1; length > 2; length--)
        {
            var start = phrase[..length];
            if (start.EndsWith(' ') || !_slugEnd.EndsWith($" {start}", StringComparison.Ordinal))
            {
                continue;
            }

            if (length <= firstWord ? OftenCut.Contains(phrase) || (length >= 7 && firstWord == phrase.Length) : length >= 7)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The words of the last part of an address, without the store's numbers.</summary>
    private static string SlugWords(string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var address))
        {
            return string.Empty;
        }

        var last = Uri.UnescapeDataString(address.AbsolutePath).TrimEnd('/').Split('/')[^1];
        var words = Normalize(last.Replace(".html", string.Empty, StringComparison.OrdinalIgnoreCase)).Split(' ')
            .SkipWhile(static (word, index) => index == 0 && word.Length > 2 && word.All(char.IsDigit))   // the store's id, not the 18 of "18 boosters"
            .Where(static word => !(word.Length is >= 8 and <= 14 && word.All(char.IsDigit)));
        return string.Join(' ', words);
    }

    [GeneratedRegex(@"'s\b")]
    private static partial Regex PossessiveS();

    [GeneratedRegex(@"[\p{L}\p{N}]+")]
    private static partial Regex Word();
}
