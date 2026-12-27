using System.Text.RegularExpressions;
using TcgStockBot.Library.Enums;
using TcgStockBot.Library.Text;

namespace TcgStockBot.Library.Identity;

/// <summary>
/// A set name read from the stores' titles.
/// </summary>
/// <param name="Name">The normalized name ("nauctis the sunken realm").</param>
/// <param name="Title">The name as a store writes it ("Nauctis: The Sunken Realm").</param>
/// <param name="Game">Its game.</param>
/// <param name="Stores">How many stores write it.</param>
public sealed record LearnedSetName(string Name, string Title, TcgGame Game, int Stores);

/// <summary>
/// What the learner found.
/// </summary>
/// <param name="Names">Every name that at least two stores write next to one game only, with that game: a proof of the game.</param>
/// <param name="Sets">The names that are sets the app doesn't know yet.</param>
public sealed record LearnedNames(IReadOnlyDictionary<string, TcgGame> Names, IReadOnlyList<LearnedSetName> Sets);

/// <summary>
/// Learns new sets by itself: what is left of a title without the game, format and shop words, when several stores write
/// it next to the same game's name and none next to another game's. It is a set (and not a character or a deck) when they
/// use it for at least two of the formats every set has: booster box, Elite Trainer Box, bundle.
/// </summary>
public static partial class SetNameLearner
{
    private const int MinimumStores = 2;
    private const int MinimumFormats = 2;
    private const int MinimumLength = 5;
    private const int MaximumWords = 5;
    private const int MaximumSlips = 2;
    private const string Break = "xbreakx";

    private static readonly HashSet<string> SetFormats =
        ["etb", "booster-display", "half-display", "booster-bundle", "collector-booster-display", "bundle", "gift-bundle", "draft-booster-display"];

    /// <summary>
    /// Learns from what the stores are selling.
    /// </summary>
    /// <param name="listings">Store and title of every result.</param>
    /// <param name="catalog">What is already known.</param>
    /// <returns>The names and the new sets.</returns>
    public static LearnedNames Learn(IEnumerable<(string Store, string Title)> listings, IdentityCatalog catalog)
    {
        var identifier = new ProductIdentifier(IdentityCatalog.Empty);
        var candidates = new Dictionary<string, Candidate>(StringComparer.Ordinal);

        foreach (var (store, title) in listings.Distinct())
        {
            var identity = identifier.Identify(title);
            var text = new IdentityText(title);
            var games = ProductVocabulary.Games.Where(game => game.Names.Any(text.HasWord)).Select(static game => game.Game).ToList();
            var isOther = text.Has(ProductVocabulary.OtherGames);
            if (!isOther && games.Count != 1)
            {
                continue;
            }

            foreach (var name in Names(title))
            {
                if (!candidates.TryGetValue(name, out var candidate))
                {
                    candidates[name] = candidate = new Candidate();
                }

                if (isOther)
                {
                    candidate.IsOtherGame = true;
                    continue;
                }

                candidate.Stores.Add((games[0], store));
                if (SetFormats.Contains(identity.Kind.Code) && identity.Language is ProductLanguage.English or ProductLanguage.Unknown)
                {
                    candidate.Formats.Add((identity.Kind.Code, store));
                    candidate.Titles.Add(title);
                }
            }
        }

        var names = candidates
            .Where(static pair => pair.Key.Length >= MinimumLength && !pair.Value.IsOtherGame
                && pair.Value.Stores.Select(static seen => seen.Game).Distinct().Count() == 1 && pair.Value.Stores.Count >= MinimumStores)
            .ToDictionary(static pair => pair.Key, static pair => pair.Value.Stores.First().Game, StringComparer.Ordinal);

        var sets = names
            .Select(name => (name.Key, Game: name.Value, Found: candidates[name.Key]))
            .Where(static item => item.Found.Formats.Select(static format => format.Kind).Distinct().Count() >= MinimumFormats
                && item.Found.Formats.Select(static format => format.Store).Distinct().Count() >= MinimumStores)
            .Where(item => !catalog.Phrases.Any(phrase => phrase.Game == item.Game && (Inside(phrase.Phrase, item.Key) || Inside(item.Key, phrase.Phrase) || IsMisspelling(item.Key, phrase.Phrase))))
            .ToList();

        // "Nauctis" and "Nauctis: The Sunken Realm": the fullest name is the set.
        return new LearnedNames(names,
            [.. sets.Where(item => !sets.Any(longer => longer.Key != item.Key && Inside(item.Key, longer.Key)))
                .Select(static item => new LearnedSetName(item.Key, AsWritten(item.Key, item.Found.Titles), item.Game,
                    item.Found.Formats.Select(static format => format.Store).Distinct().Count()))
                .OrderByDescending(static set => set.Stores).ThenBy(static set => set.Name, StringComparer.Ordinal)]);
    }

    /// <summary>The runs of words of a title that could be a name.</summary>
    /// <param name="title">The title.</param>
    /// <returns>The names, normalized.</returns>
    internal static IReadOnlyList<string> Names(string title)
    {
        var words = IdentityText.Normalize(PreOrder().Replace(title, $" {Break} ").Replace("|", $" {Break} ", StringComparison.Ordinal)).Split(' ');
        var names = new List<string>();
        var run = new List<string>();

        void Close()
        {
            while (run.Count > 0 && ProductVocabulary.Links.Contains(run[^1]))
            {
                run.RemoveAt(run.Count - 1);
            }

            if (run.Count is > 0 and <= MaximumWords)
            {
                names.Add(string.Join(' ', run));
            }

            run.Clear();
        }

        foreach (var word in words)
        {
            if (ProductVocabulary.Links.Contains(word))
            {
                if (run.Count > 0)
                {
                    run.Add(word);
                }
            }
            else if (word == Break || ProductVocabulary.Noise.Contains(word) || word.All(char.IsDigit) || SeriesCode().IsMatch(word))
            {
                Close();
            }
            else
            {
                run.Add(word);
            }
        }

        Close();
        return names;
    }

    /// <summary>The name with the capitals and punctuation of the first title that has it.</summary>
    private static string AsWritten(string name, IEnumerable<string> titles)
    {
        var pattern = new Regex(string.Join(@"[^\p{L}\p{N}]+", name.Split(' ').Select(Regex.Escape)), RegexOptions.IgnoreCase);
        var written = titles.Order(StringComparer.Ordinal).Select(title => pattern.Match(title).Value)
            .FirstOrDefault(static found => found.Any(char.IsLower) && found.Any(char.IsUpper));
        return written ?? System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(name);
    }

    /// <summary>"Teenager Mutant Ninja Turtle" is a known set written with a slip, not a new one.</summary>
    private static bool IsMisspelling(string name, string known)
    {
        if (known.Length < 10 || Math.Abs(name.Length - known.Length) > MaximumSlips)
        {
            return false;
        }

        var previous = Enumerable.Range(0, known.Length + 1).ToArray();
        for (var row = 1; row <= name.Length; row++)
        {
            var current = new int[known.Length + 1];
            current[0] = row;
            for (var column = 1; column <= known.Length; column++)
            {
                current[column] = Math.Min(Math.Min(current[column - 1], previous[column]) + 1, previous[column - 1] + (name[row - 1] == known[column - 1] ? 0 : 1));
            }

            previous = current;
        }

        return previous[^1] <= MaximumSlips;
    }

    private static bool Inside(string words, string longer) => $" {longer} ".Contains($" {words} ", StringComparison.Ordinal);

    [GeneratedRegex(@"(?i)\bpr[eé][\s-]?(order|venda|venta|sale|reserva)\b")]
    private static partial Regex PreOrder();

    [GeneratedRegex(@"^(me|sv|op|eb|st|prb)\d*$")]
    private static partial Regex SeriesCode();

    private sealed class Candidate
    {
        public HashSet<(TcgGame Game, string Store)> Stores { get; } = [];

        public HashSet<(string Kind, string Store)> Formats { get; } = [];

        public HashSet<string> Titles { get; } = [];

        public bool IsOtherGame { get; set; }
    }
}
