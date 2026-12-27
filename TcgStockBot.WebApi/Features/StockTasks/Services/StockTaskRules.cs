using TcgStockBot.Library.Enums;
using TcgStockBot.Library.Text;
using TcgStockBot.WebApi.Features.Msrps.Models.Entities;
using TcgStockBot.WebApi.Features.Msrps.Services;
using TcgStockBot.WebApi.Features.StockTasks.Models.Entities;
using TcgStockBot.WebApi.Features.Stores.Services.Adapters;

namespace TcgStockBot.WebApi.Features.StockTasks.Services;

/// <summary>
/// The price a listing is judged against: its product kind, the MSRP of that kind (when known) and the limit that
/// applies — the MSRP plus the task's tolerance, or the task's fixed maximum.
/// </summary>
/// <param name="Kind">The product kind of the title.</param>
/// <param name="Msrp">The MSRP entry of that kind, or null.</param>
/// <param name="Limit">The highest price that alerts, or null when there is none (MSRP rule, no MSRP, no fixed maximum).</param>
internal sealed record PriceCheck(ProductKind Kind, MsrpEntry? Msrp, decimal? Limit);

/// <summary>
/// The parts of a task that are plain rules: its words, its price limit and how its game is written. What the product is
/// and whether the task wants it is decided by <see cref="ProductMatcher"/>.
/// </summary>
internal static class StockTaskRules
{
    /// <summary>
    /// The MSRP and price limit of a product whose kind is known.
    /// </summary>
    /// <param name="task">The task.</param>
    /// <param name="kind">The product kind.</param>
    /// <param name="title">The listing title.</param>
    /// <param name="msrp">The MSRP table.</param>
    /// <returns>The price check.</returns>
    public static PriceCheck PriceFor(StockTask task, ProductKind kind, string title, MsrpLookup? msrp)
    {
        var reference = (msrp ?? MsrpLookup.Empty).Find(kind, title, $"{task.Name} {GameWords(task.Game)}");
        decimal? fixedMax = task.MaxPrice > 0 ? task.MaxPrice : null;
        var limit = task.PriceRule == PriceRule.Msrp && reference is not null
            ? Math.Round(reference.Price * (100 + task.MsrpTolerancePercent) / 100m, 2, MidpointRounding.AwayFromZero)
            : fixedMax;
        return new PriceCheck(kind, reference, limit);
    }

    /// <summary>The words of a game as the MSRP table names it ("Pokémon"), so the lookup finds the right game.</summary>
    internal static string GameWords(TcgGame game) => game switch
    {
        TcgGame.Pokemon => "Pokémon",
        TcgGame.OnePiece => "One Piece",
        TcgGame.Lorcana => "Lorcana",
        TcgGame.Magic => "Magic",
        TcgGame.Riftbound => "Riftbound",
        TcgGame.Cyberpunk => "Cyberpunk",
        _ => string.Empty,
    };

    /// <summary>
    /// The outcome of the right product: its stock, its price and the task's limit.
    /// </summary>
    /// <param name="listing">The listing.</param>
    /// <param name="limit">The highest price that alerts, or null when there is none.</param>
    /// <param name="confirmLanguage">Whether the language is still to be checked on the page.</param>
    /// <returns>The outcome.</returns>
    internal static MatchOutcome PriceOutcome(StoreListing listing, decimal? limit, bool confirmLanguage)
    {
        if (!listing.InStock)
        {
            return MatchOutcome.OutOfStock;
        }

        // 0,00 € is a placeholder some stores show before a release; other currencies can't be compared with a EUR maximum.
        if (listing.Price is null or <= 0 || !string.Equals(listing.Currency, "EUR", StringComparison.OrdinalIgnoreCase))
        {
            return MatchOutcome.NoPrice;
        }

        if (limit is null)
        {
            return MatchOutcome.NoMsrp;
        }

        if (listing.Price > limit)
        {
            return MatchOutcome.AboveMaxPrice;
        }

        return confirmLanguage ? MatchOutcome.MatchLanguageToConfirm : MatchOutcome.Match;
    }

    /// <summary>How titles name a game.</summary>
    internal static string[] GameNames(TcgGame game) => game switch
    {
        TcgGame.Pokemon => ["pokemon", "pkm"],
        TcgGame.OnePiece => ["one piece"],
        TcgGame.Riftbound => ["riftbound"],
        TcgGame.Cyberpunk => ["cyberpunk"],
        TcgGame.Lorcana => ["lorcana"],
        TcgGame.Magic => ["magic", "mtg"],
        _ => [],
    };

    /// <summary>
    /// Whole-word phrase match, so "box" does not match "boxes". A keyword can list alternatives separated by "|"
    /// ("booster box|booster display" = either one), and an alternative ending in "*" matches the start of a word
    /// ("op*" matches "OP-15" and "OP10").
    /// </summary>
    internal static bool ContainsPhrase(string normalizedTitle, string keyword)
    {
        var paddedTitle = $" {normalizedTitle} ";
        var alternatives = keyword.Split('|')
            .Select(static alternative => alternative.Trim())
            .Select(static alternative => (IsPrefix: alternative.EndsWith('*'), Phrase: string.Join(' ', TextNormalizer.Words(alternative.TrimEnd('*')))))
            .Where(static alternative => alternative.Phrase.Length > 0)
            .ToList();

        return alternatives.Count == 0 || alternatives.Any(alternative => alternative.IsPrefix
            ? paddedTitle.Contains($" {alternative.Phrase}", StringComparison.Ordinal)
            : paddedTitle.Contains($" {alternative.Phrase} ", StringComparison.Ordinal));
    }
}
