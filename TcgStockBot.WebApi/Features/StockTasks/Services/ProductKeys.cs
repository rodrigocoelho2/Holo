using TcgStockBot.Library.Identity;
using TcgStockBot.Library.Text;
using TcgStockBot.WebApi.Features.PriceHistories.Models.Entities;
using TcgStockBot.WebApi.Features.Sets.Models.Entities;
using TcgStockBot.WebApi.Features.Sets.Services;
using TcgStockBot.WebApi.Features.StockTasks.Models.Entities;

namespace TcgStockBot.WebApi.Features.StockTasks.Services;

/// <summary>
/// The key that says two listings of different stores are the same product: "set:{set}|{kind}|{variant}" when the set is
/// known (the variant only for kinds with variants), else "{task}|{kind}|{variant}". The catalogue, the alerts and the
/// prices to wait for all use it.
/// </summary>
internal static class ProductKeys
{
    /// <summary>Start of the key of a product whose set is known.</summary>
    internal const string SetPrefix = "set:";

    /// <summary>
    /// Kinds where one set has several different products (a blister per Pokémon, a deck per leader): the leftover words
    /// of the title tell them apart. For every other kind the set alone is the product, so store wording never splits it.
    /// </summary>
    private static readonly HashSet<string> KindsWithVariants = new(StringComparer.OrdinalIgnoreCase)
    {
        "checklane-blister", "blister", "blister-2", "blister-3", "tin", "ex-box", "premium-collection", "collection", "deck", "commander-deck", "other",
    };

    /// <summary>
    /// The key of a product a task recognises.
    /// </summary>
    /// <param name="task">The task.</param>
    /// <param name="identity">What the product is.</param>
    /// <param name="sets">The sets.</param>
    /// <returns>The key.</returns>
    public static string For(StockTask task, ProductIdentity identity, SetLookup sets)
    {
        var kind = identity.Kind;
        var set = sets.Get(identity.Set?.SetId ?? string.Empty) ?? sets.ForTask(task);
        if (set is null)
        {
            return $"{task.Id}|{kind.Code}|{ProductKindClassifier.Variant(identity.FullName, kind, SetWords(task))}".ToLowerInvariant();
        }

        var variant = KindsWithVariants.Contains(kind.Code) ? ProductKindClassifier.Variant(identity.FullName, kind, SetWords(set, task)) : string.Empty;
        return $"{SetPrefix}{set.Id}|{kind.Code}|{variant}".ToLowerInvariant();
    }

    /// <summary>
    /// The key of a listing of the price history, for its first task that would show it today.
    /// </summary>
    /// <param name="entry">The listing's price history.</param>
    /// <param name="tasks">The tasks by id.</param>
    /// <param name="matcher">The matcher.</param>
    /// <returns>The key and why the listing is that product, or null when no task shows it.</returns>
    public static (string Key, IReadOnlyList<MatchReason> Reasons)? ForEntry(PriceHistoryEntry entry, IReadOnlyDictionary<string, StockTask> tasks, ProductMatcher matcher)
    {
        var price = entry.Points.Count > 0 ? entry.Points[^1].Price : (decimal?)null;
        foreach (var task in entry.StockTaskIds.Select(id => tasks.GetValueOrDefault(id)).OfType<StockTask>())
        {
            var judgement = matcher.Judge(task, entry.StoreName, entry.Title, entry.Url, price);
            if (judgement.Hidden is null)
            {
                return (For(task, judgement.Identity, matcher.Sets), judgement.Reasons);
            }
        }

        return null;
    }

    /// <summary>
    /// Whether the key names one product for sure. Two decks whose titles only say "Commander Deck" have the same key and are
    /// not the same product.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <returns>False when a word that would tell variants apart is missing.</returns>
    public static bool IsExact(string key) =>
        key.Split('|') is { Length: 3 } parts
        && (parts[2].Length > 0 || (parts[0].StartsWith(SetPrefix, StringComparison.OrdinalIgnoreCase) && !KindsWithVariants.Contains(parts[1])));

    /// <summary>"Pokémon Pitch Black (EN)" → "Pitch Black"; the language is kept only when it is not English.</summary>
    /// <param name="task">The task.</param>
    /// <returns>The name.</returns>
    internal static string SetName(StockTask task)
    {
        var name = task.Name.Trim();
        foreach (var prefix in new[] { "Pokémon ", "Pokemon " })
        {
            if (name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                name = name[prefix.Length..];
            }
        }

        return name.Replace("(EN)", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace("— tudo", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Trim(' ', '—', '-');
    }

    /// <summary>The words of the set, to drop from variant names: the task's required keywords and its set name.</summary>
    /// <param name="task">The task.</param>
    /// <returns>The words.</returns>
    internal static IEnumerable<string> SetWords(StockTask task) =>
        task.RequiredKeywords
            .SelectMany(static keyword => keyword.Split('|'))
            .Select(static alternative => alternative.Trim().TrimEnd('*'))
            .Append(SetName(task));

    /// <summary>The words to drop from the variant of a known set: its name, code and aliases, and the task's words.</summary>
    /// <param name="set">The set.</param>
    /// <param name="task">The task.</param>
    /// <returns>The words.</returns>
    internal static IEnumerable<string> SetWords(TcgSet set, StockTask task) => SetLookup.SetWords(set).Concat(SetWords(task));
}
