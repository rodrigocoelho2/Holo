using System.Collections.Concurrent;
using System.Globalization;
using TcgStockBot.Library.Enums;
using TcgStockBot.Library.Identity;
using TcgStockBot.Library.Text;
using TcgStockBot.WebApi.Features.Lessons.Models.Entities;
using TcgStockBot.WebApi.Features.Lessons.Services;
using TcgStockBot.WebApi.Features.Msrps.Services;
using TcgStockBot.WebApi.Features.Sets.Services;
using TcgStockBot.WebApi.Features.StockTasks.Models.Entities;
using TcgStockBot.WebApi.Features.Stores.Services.Adapters;

namespace TcgStockBot.WebApi.Features.StockTasks.Services;

/// <summary>
/// The verdict on one listing for one task.
/// </summary>
/// <param name="Outcome">The outcome; <see cref="MatchOutcomeExtensions.IsMatch"/> tells whether it alerts.</param>
/// <param name="Identity">What the product is.</param>
/// <param name="Price">The price limit that applies.</param>
/// <param name="Reasons">Why: every proof of a shown listing, the first problem of a hidden one, every doubt of one to decide.</param>
/// <param name="Lesson">The lesson that decided, or null.</param>
internal sealed record MatchVerdict(MatchOutcome Outcome, ProductIdentity Identity, PriceCheck Price, IReadOnlyList<MatchReason> Reasons, Lesson? Lesson = null);

/// <summary>
/// Whether a product is the one a task asks for, before looking at stock and price.
/// </summary>
/// <param name="Hidden">Why it is not (or not yet) shown; null when it is the product.</param>
/// <param name="Identity">What the product is.</param>
/// <param name="Reasons">Why.</param>
/// <param name="Lesson">The lesson that decided, or null.</param>
internal sealed record ProductJudgement(MatchOutcome? Hidden, ProductIdentity Identity, IReadOnlyList<MatchReason> Reasons, Lesson? Lesson = null);

/// <summary>
/// Decides by product identity (game + set + format + language) whether a listing is what a task wants, and says why.
/// The words of the task only count for what the identity doesn't cover. What is odd (a lot, a translated set name with no
/// language, an absurd price) is neither shown nor hidden: the owner decides, and what they teach wins over every rule.
/// </summary>
/// <param name="sets">The known sets.</param>
/// <param name="msrp">The MSRP table.</param>
/// <param name="lessons">What the owner taught.</param>
/// <param name="localSetNames">What to do with a translated set name and no language.</param>
/// <param name="usualPrices">What each product usually costs, by product key.</param>
internal sealed class ProductMatcher(
    SetLookup sets,
    MsrpLookup msrp,
    LessonBook lessons,
    LocalSetNamePolicy localSetNames,
    IReadOnlyDictionary<string, decimal>? usualPrices = null)
{
    /// <summary>Below this price a listing can't be that format: usually the price of one booster, or an option of the page.</summary>
    private static readonly Dictionary<string, decimal> LowestCredible = new(StringComparer.OrdinalIgnoreCase)
    {
        ["etb"] = 25m, ["pokemon-center-etb"] = 25m, ["booster-display"] = 45m, ["draft-booster-display"] = 45m, ["half-display"] = 30m,
        ["collector-booster-display"] = 90m, ["commander-deck"] = 15m, ["ultra-premium"] = 50m, ["super-premium"] = 40m, ["premium-collection"] = 18m,
        ["booster-bundle"] = 15m, ["bundle"] = 20m, ["gift-bundle"] = 30m, ["deck"] = 6m, ["collection"] = 8m, ["poster-collection"] = 9m,
        ["binder-collection"] = 15m, ["tin"] = 9m, ["mini-tin"] = 5m, ["ex-box"] = 10m,
    };

    /// <summary>Below this part of the usual price (or the MSRP) nobody sells the product.</summary>
    private const decimal CrediblePart = 0.4m;

    /// <summary>Blisters whose title doesn't say how many boosters they have fit any task that wants blisters.</summary>
    private static readonly string[] BlisterKinds = ["checklane-blister", "blister-2", "blister-3"];

    /// <summary>Formats that always belong to a set: without it, nobody can say what the product is worth.</summary>
    private static readonly HashSet<string> SetKinds =
    [
        "etb", "pokemon-center-etb", "booster-display", "half-display", "draft-booster-display", "collector-booster-display", "collector-booster",
        "booster-bundle", "bundle", "gift-bundle", "booster-pack", "sleeved-booster",
    ];

    /// <summary>
    /// Excluded words the identity already covers, and better: "binder" would hide a Binder Collection, "es" a title marked
    /// "[ES/EN]".
    /// </summary>
    private static readonly HashSet<string> CoveredWords =
    [
        "sleeves", "binder", "portfolio", "proxy", "vazia", "vacia", "vazio", "empty", "acrylic", "acrilico", "protector", "protetor", "break", "case",
        "code", "codigo", "single", "jp", "japanese", "japones", "korean", "coreano", "chinese", "chines", "es", "espanol", "espanhol", "francais",
        "deutsch", "italiano",
    ];

    /// <summary>Gets a matcher that knows no set, MSRP or lesson.</summary>
    public static ProductMatcher Basic { get; } = new(SetLookup.Empty, MsrpLookup.Empty, LessonBook.Empty, LocalSetNamePolicy.Ask);

    /// <summary>Gets the known sets.</summary>
    public SetLookup Sets => sets;

    /// <summary>Gets the MSRP table.</summary>
    public MsrpLookup Msrp => msrp;

    private readonly ConcurrentDictionary<string, string> _kindOfWords = new(StringComparer.Ordinal);

    /// <summary>
    /// Evaluates one listing against one task.
    /// </summary>
    /// <param name="task">The task.</param>
    /// <param name="listing">The listing as the store returned it.</param>
    /// <param name="unmarkedLanguage">The store's policy for titles without a language marker.</param>
    /// <returns>The verdict.</returns>
    public MatchVerdict Evaluate(StockTask task, StoreListing listing, UnmarkedLanguagePolicy unmarkedLanguage)
    {
        var judgement = Judge(task, listing.StoreName, listing.Title, listing.Url.AbsoluteUri, listing.Price);
        var identity = judgement.Identity;
        var price = StockTaskRules.PriceFor(task, identity.Kind, listing.Title, msrp);
        MatchVerdict Verdict(MatchOutcome outcome) => new(outcome, identity, price, judgement.Reasons, judgement.Lesson);

        if (judgement.Hidden is { } hidden)
        {
            return Verdict(hidden);
        }

        var noLanguage = task.Language == TaskLanguage.English && identity.Languages.Count == 0 && judgement.Lesson is null;
        if (noLanguage && unmarkedLanguage == UnmarkedLanguagePolicy.Unknown)
        {
            return Verdict(MatchOutcome.LanguageUnknown);
        }

        // "Inglés y Español": one page sells both, so the language is still to be picked there.
        var severalLanguages = task.Language == TaskLanguage.English && identity.Languages.Count > 1 && judgement.Lesson is null;
        return Verdict(StockTaskRules.PriceOutcome(listing, price.Limit, severalLanguages || (noLanguage && unmarkedLanguage == UnmarkedLanguagePolicy.Confirm)));
    }

    /// <summary>
    /// Whether a product is the one a task asks for, whatever its stock and price limit.
    /// </summary>
    /// <param name="task">The task.</param>
    /// <param name="storeName">The store.</param>
    /// <param name="title">The title.</param>
    /// <param name="url">The product page.</param>
    /// <param name="price">The price, to notice absurd ones.</param>
    /// <returns>The judgement.</returns>
    public ProductJudgement Judge(StockTask task, string storeName, string title, string url, decimal? price)
    {
        var identity = sets.Identifier.Identify(title, url, price);
        var lesson = lessons.Find(task.Id, storeName, title, url);
        if (lesson is { Answer: LessonAnswer.NotThis })
        {
            return new ProductJudgement(MatchOutcome.NotThis, identity, [new MatchReason(MatchReasonCode.Taught, lesson.Words)], lesson);
        }

        // "This is right" said about one task settles everything. Said about every task it settles the doubts and the language:
        // it doesn't turn a bundle into an Elite Trainer Box for the task that wants those.
        if (lesson is not null && (lesson.StockTaskId is not null || Problem(task, identity, title) is null))
        {
            return new ProductJudgement(null, identity, [new MatchReason(MatchReasonCode.Approved), .. Proofs(identity)], lesson);
        }

        if ((Problem(task, identity, title) ?? LanguageProblem(task, identity)) is (var outcome, var reason))
        {
            return new ProductJudgement(outcome, identity, [reason]);
        }

        var doubts = Doubts(task, identity, price);
        return doubts.Count > 0
            ? new ProductJudgement(MatchOutcome.Review, identity, doubts)
            : new ProductJudgement(null, identity, Proofs(identity));
    }

    /// <summary>Why the product is certainly not the one the task wants, language aside, or null.</summary>
    private (MatchOutcome Outcome, MatchReason Reason)? Problem(StockTask task, ProductIdentity identity, string title)
    {
        if (identity.Flags.Count > 0)
        {
            return (MatchOutcome.NotAProduct, new MatchReason(MatchReasonCode.NotAProduct, identity.Flags[0].Words));
        }

        if (identity.Game != task.Game && task.Game != TcgGame.Other)
        {
            if (identity.Proof == GameProof.OtherGame)
            {
                return (MatchOutcome.OtherGame, new MatchReason(MatchReasonCode.OtherGame, identity.ProofWords));
            }

            if (identity.Game is { } game)
            {
                return (MatchOutcome.OtherGame, new MatchReason(MatchReasonCode.OtherGame, StockTaskRules.GameWords(game)));
            }

            if (sets.HasSets(task.Game))
            {
                return (MatchOutcome.OtherGame, new MatchReason(MatchReasonCode.NoGame));
            }
        }

        if (!WantsKind(task, identity.Kind.Code))
        {
            return (MatchOutcome.OtherKind, new MatchReason(MatchReasonCode.OtherFormat, identity.Kind.Label));
        }

        if (task.SetIds.Count > 0 && !task.SetIds.Any(id => sets.Get(id) is { } set && set.Id == identity.Set?.SetId))
        {
            return (MatchOutcome.OtherSet, new MatchReason(MatchReasonCode.OtherSet, identity.Set?.SetName ?? string.Empty));
        }

        if (task.RequiredKeywords.FirstOrDefault(keyword => !HasKeyword(task, keyword, identity, title)) is { } missing)
        {
            return (MatchOutcome.MissingKeyword, new MatchReason(MatchReasonCode.MissingWord, missing.Split('|')[0].Trim().TrimEnd('*')));
        }

        var words = string.Join(' ', TextNormalizer.Words(title));
        if (task.ExcludedKeywords.FirstOrDefault(keyword => !CoveredWords.Contains(TextNormalizer.Normalize(keyword.Trim())) && StockTaskRules.ContainsPhrase(words, keyword)) is { } excluded)
        {
            return (MatchOutcome.ExcludedKeyword, new MatchReason(MatchReasonCode.ExcludedWord, excluded));
        }

        // "Everything of this game": what is left without a format is an accessory nobody listed yet.
        if (task.Kinds.Count == 0 && identity.Kind == ProductKindClassifier.Other && task.RequiredKeywords.All(NamesAGame))
        {
            return (MatchOutcome.NotAProduct, new MatchReason(MatchReasonCode.NotAProduct));
        }

        return null;
    }

    private (MatchOutcome Outcome, MatchReason Reason)? LanguageProblem(StockTask task, ProductIdentity identity)
    {
        var said = identity.Languages.Count > 0 ? string.Join(", ", identity.Languages) : identity.AsianSet ? "Asian print" : string.Empty;
        if (task.Language == TaskLanguage.Japanese)
        {
            // Stores always mark the Japanese print run, so an unmarked title is not Japanese.
            return identity.Languages.Contains(ProductIdentifier.Japanese) || (identity.AsianSet && identity.Languages.Count == 0)
                ? null
                : (MatchOutcome.NotJapanese, new MatchReason(MatchReasonCode.OtherLanguage, said));
        }

        if (!identity.IsEnglish && said.Length > 0)
        {
            return (MatchOutcome.NotEnglish, new MatchReason(MatchReasonCode.OtherLanguage, said));
        }

        return localSetNames == LocalSetNamePolicy.Hide && HasOnlyLocalName(identity)
            ? (MatchOutcome.NotEnglish, new MatchReason(MatchReasonCode.OtherLanguage, identity.LocalSetName!))
            : null;
    }

    private List<MatchReason> Doubts(StockTask task, ProductIdentity identity, decimal? price)
    {
        var doubts = new List<MatchReason>();
        if (task.Language == TaskLanguage.English && localSetNames == LocalSetNamePolicy.Ask && HasOnlyLocalName(identity))
        {
            doubts.Add(new MatchReason(MatchReasonCode.LocalSetName, identity.LocalSetName!));
        }

        if (identity.NeedsPage)
        {
            doubts.Add(new MatchReason(MatchReasonCode.TitleCut));
        }
        else if (identity.Set is null && SetKinds.Contains(identity.Kind.Code) && sets.HasSeveralSets(task.Game) && sets.ForTask(task) is null)
        {
            doubts.Add(new MatchReason(MatchReasonCode.SetUnknown, identity.Kind.Label));
        }

        if (identity.IsLot)
        {
            doubts.Add(new MatchReason(MatchReasonCode.Lot));
        }

        if (identity.IsDraft)
        {
            doubts.Add(new MatchReason(MatchReasonCode.Draft));
        }

        if (identity.IsDamaged)
        {
            doubts.Add(new MatchReason(MatchReasonCode.Damaged));
        }

        if (price is > 0 && price < LowestCredible.GetValueOrDefault(identity.Kind.Code))
        {
            doubts.Add(new MatchReason(MatchReasonCode.PriceTooLow, identity.Kind.Label));
        }
        else if (price is > 0 && UsualPrice(task, identity) is { } usual && price < usual * CrediblePart)
        {
            doubts.Add(new MatchReason(MatchReasonCode.PriceFarBelow, usual.ToString("0.00", CultureInfo.InvariantCulture)));
        }

        return doubts;
    }

    /// <summary>What the product usually costs in the other stores, else its MSRP; null when neither is known.</summary>
    private decimal? UsualPrice(StockTask task, ProductIdentity identity) =>
        usualPrices is { Count: > 0 } && ProductKeys.For(task, identity, sets) is var key && ProductKeys.IsExact(key) && usualPrices.TryGetValue(key, out var usual)
            ? usual
            : msrp.Find(identity.Kind, identity.FullName, StockTaskRules.GameWords(task.Game))?.Price;

    private static bool HasOnlyLocalName(ProductIdentity identity) => identity.LocalSetName is not null && identity.Languages.Count == 0;

    private static List<MatchReason> Proofs(ProductIdentity identity)
    {
        var proofs = new List<MatchReason>();
        if (identity.Game is { } game)
        {
            proofs.Add(new MatchReason(MatchReasonCode.Game, identity.Proof == GameProof.Named ? StockTaskRules.GameWords(game) : identity.ProofWords, identity.Proof));
        }

        if (identity.Set is { } set)
        {
            proofs.Add(new MatchReason(MatchReasonCode.Set, set.SetName));
        }

        proofs.Add(new MatchReason(MatchReasonCode.Format, identity.Kind.Label));
        proofs.Add(identity.Languages.Count > 0
            ? new MatchReason(MatchReasonCode.Language, string.Join(", ", identity.Languages))
            : new MatchReason(MatchReasonCode.LanguageNotSaid));
        return proofs;
    }

    private static bool WantsKind(StockTask task, string kind) =>
        task.Kinds.Count == 0
        || task.Kinds.Contains(kind, StringComparer.OrdinalIgnoreCase)
        || (kind == "blister" && task.Kinds.Any(static wanted => BlisterKinds.Contains(wanted, StringComparer.OrdinalIgnoreCase)));

    /// <summary>
    /// Whether a required keyword is met: by the title (or the address of a cut title), or by the identity when the word is
    /// about the set, the game or the format ("pitch black" for "Oscuridad Absoluta", "etb" for "Elite Trainer Box").
    /// </summary>
    private bool HasKeyword(StockTask task, string keyword, ProductIdentity identity, string title)
    {
        var words = $"{string.Join(' ', TextNormalizer.Words(title))} {string.Join(' ', TextNormalizer.Words(identity.FullName))}";
        if (StockTaskRules.ContainsPhrase(words, keyword))
        {
            return true;
        }

        return keyword.Split('|').Select(static alternative => alternative.Trim().TrimEnd('*')).Any(alternative =>
            (identity.Set is { } set && sets.Identifier.Identify(alternative).Set?.SetId == set.SetId)
            || (identity.Game is { } game && NamesGame(game, alternative))
            || (KindOf(alternative) is var kind && kind != ProductKindClassifier.Other.Code && (task.Kinds.Count > 0 || kind == identity.Kind.Code)));
    }

    private string KindOf(string words) => _kindOfWords.GetOrAdd(words, text => sets.Identifier.Identify(text).Kind.Code);

    private static bool NamesGame(TcgGame game, string words) =>
        StockTaskRules.GameNames(game).Contains(string.Join(' ', TextNormalizer.Words(words)));

    private static bool NamesAGame(string keyword) => keyword.Split('|').All(static alternative => Enum.GetValues<TcgGame>().Any(game => NamesGame(game, alternative.Trim().TrimEnd('*'))));
}
