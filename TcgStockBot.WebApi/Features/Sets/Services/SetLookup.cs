using TcgStockBot.Library.Enums;
using TcgStockBot.Library.Identity;
using TcgStockBot.Library.Text;
using TcgStockBot.WebApi.Features.Sets.Models.Entities;
using TcgStockBot.WebApi.Features.StockTasks.Models.Entities;

namespace TcgStockBot.WebApi.Features.Sets.Services;

/// <summary>
/// Finds the set a product title names: its name, code ("OP-13", "op13") or an alias, as whole words. When several
/// sets are named the longest name wins ("Mega Evolution 5 - Pitch Black" is Pitch Black), and a series name
/// ("Mega Evolution") only counts when nothing else is named.
/// </summary>
internal sealed class SetLookup
{
    private readonly Dictionary<string, TcgSet> _byId;
    private readonly ILookup<TcgGame, (TcgSet Set, string Phrase)> _phrases;
    private readonly IReadOnlyDictionary<string, TcgSet> _byTask;

    /// <summary>
    /// Initializes a new instance of the <see cref="SetLookup"/> class.
    /// </summary>
    /// <param name="sets">The sets.</param>
    /// <param name="byTask">The set each task watches (from the releases), by task id.</param>
    /// <param name="learnedNames">Names the stores write next to one game only.</param>
    public SetLookup(IEnumerable<TcgSet> sets, IReadOnlyDictionary<string, TcgSet>? byTask = null, IReadOnlyDictionary<string, TcgGame>? learnedNames = null)
    {
        var list = sets.Where(static set => set.Id.Length > 0).ToList();
        _byId = list.DistinctBy(static set => set.Id, StringComparer.OrdinalIgnoreCase).ToDictionary(static set => set.Id, StringComparer.OrdinalIgnoreCase);
        foreach (var set in list)
        {
            foreach (var oldId in set.OldIds)
            {
                _byId.TryAdd(oldId, set);
            }
        }

        _phrases = list.SelectMany(static set => Phrases(set).Select(phrase => (set, phrase))).ToLookup(static item => item.set.Game);
        _byTask = byTask ?? new Dictionary<string, TcgSet>();
        Catalog = new IdentityCatalog(list.SelectMany(IdentityPhrases), learnedNames);
        Identifier = new ProductIdentifier(Catalog);
    }

    /// <summary>Gets how these sets are written, for the identifier.</summary>
    public IdentityCatalog Catalog { get; }

    /// <summary>Gets the identifier that knows these sets.</summary>
    public ProductIdentifier Identifier { get; }

    /// <summary>Gets an empty lookup.</summary>
    public static SetLookup Empty { get; } = new([]);

    /// <summary>
    /// Gets a set by id.
    /// </summary>
    /// <param name="id">The set id.</param>
    /// <returns>The set, or null.</returns>
    public TcgSet? Get(string id) => _byId.GetValueOrDefault(id);

    /// <summary>
    /// Whether any set of a game is known.
    /// </summary>
    /// <param name="game">The game.</param>
    /// <returns>True when the game has sets.</returns>
    public bool HasSets(TcgGame game) => _phrases.Contains(game);

    /// <summary>
    /// Whether a game has more than one known set, so that a title without a set leaves a doubt.
    /// </summary>
    /// <param name="game">The game.</param>
    /// <returns>True when it has at least two.</returns>
    public bool HasSeveralSets(TcgGame game) => _phrases[game].Select(static item => item.Set.Id).Distinct().Take(2).Count() == 2;

    /// <summary>
    /// The set a title names.
    /// </summary>
    /// <param name="game">The game of the product.</param>
    /// <param name="title">The product title.</param>
    /// <returns>The set, or null when the title names none.</returns>
    public TcgSet? Find(TcgGame game, string title)
    {
        var padded = $" {string.Join(' ', TextNormalizer.Words(title))} ";
        return _phrases[game]
            .Where(item => padded.Contains($" {item.Phrase} ", StringComparison.Ordinal))
            .OrderBy(static item => item.Set.Series)
            .ThenByDescending(static item => item.Phrase.Length)
            .ThenByDescending(static item => item.Set.ReleaseDate)
            .Select(static item => item.Set)
            .FirstOrDefault();
    }

    /// <summary>
    /// The set a task is about: the one a release links to it, else the one its name names.
    /// </summary>
    /// <param name="task">The task.</param>
    /// <returns>The set, or null for a task that is not about one set ("Pokémon Elite Trainer Box").</returns>
    public TcgSet? ForTask(StockTask task) =>
        _byTask.GetValueOrDefault(task.Id) ?? Find(task.Game, task.Name);

    /// <summary>
    /// The normalized phrases a set is recognised by: name, code (with and without the space: "op 13", "op13") and aliases.
    /// </summary>
    /// <param name="set">The set.</param>
    /// <returns>The phrases.</returns>
    internal static IEnumerable<string> Phrases(TcgSet set)
    {
        var phrases = new List<string> { Words(set.Name) };
        if (!string.IsNullOrWhiteSpace(set.Code))
        {
            var code = Words(set.Code);
            phrases.Add(code);
            phrases.Add(code.Replace(" ", string.Empty, StringComparison.Ordinal));
        }

        phrases.AddRange(set.Aliases.Concat(set.LocalNames).Select(Words));
        return phrases.Where(static phrase => phrase.Length > 0).Distinct();
    }

    /// <summary>How the identifier recognises a set: the same phrases, telling the translated names apart.</summary>
    private static IEnumerable<SetPhrase> IdentityPhrases(TcgSet set)
    {
        var code = ProductIdentifier.Normalize(set.Code ?? string.Empty);
        var own = set.Aliases.Prepend(set.Name).Concat(set.Products).Select(ProductIdentifier.Normalize).Concat([code, code.Replace(" ", string.Empty, StringComparison.Ordinal)])
            .Where(static phrase => phrase.Length > 0).Distinct().ToList();
        return own.Select(phrase => new SetPhrase(phrase, set.Id, set.Name, set.Game, set.Series))
            .Concat(set.LocalNames.Select(ProductIdentifier.Normalize).Except(own)
                .Select(phrase => new SetPhrase(phrase, set.Id, set.Name, set.Game, set.Series, Local: true)));
    }

    /// <summary>
    /// The words of a set to leave out of a variant name: its name, code and aliases.
    /// </summary>
    /// <param name="set">The set.</param>
    /// <returns>The words.</returns>
    internal static IEnumerable<string> SetWords(TcgSet set) => Phrases(set);

    private static string Words(string text) => string.Join(' ', TextNormalizer.Words(text));
}
