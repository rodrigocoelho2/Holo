using System.Text.RegularExpressions;
using TcgStockBot.Library.Enums;
using TcgStockBot.Library.Text;

namespace TcgStockBot.Library.Identity;

/// <summary>
/// Reads a store title as a product: game + set + format + language, plus what is odd about it (accessory, single card,
/// lot, damaged box...). It says what the product <em>is</em>; whether somebody wants it is decided elsewhere.
/// </summary>
/// <param name="catalog">The known sets and the learned names.</param>
public sealed partial class ProductIdentifier(IdentityCatalog catalog)
{
    /// <summary>The English language, as in <see cref="ProductIdentity.Languages"/>.</summary>
    public const string English = "English";

    /// <summary>The Spanish language.</summary>
    public const string Spanish = "Spanish";

    /// <summary>The Japanese language.</summary>
    public const string Japanese = "Japanese";

    /// <summary>
    /// A box with "collector" in the title and no "display" or "box" is still a box above this price: a single Collector
    /// Booster never costs that much.
    /// </summary>
    private const decimal CollectorBoxFrom = 90m;

    /// <summary>First deck number of One Piece that no other game's "ST-xx" collides with.</summary>
    private const int FirstOnePieceOnlyDeck = 13;

    /// <summary>Formats that only Pokémon has: when the title names no game, they do.</summary>
    private static readonly HashSet<string> PokemonOnlyKinds =
    [
        "ultra-premium", "super-premium", "premium-collection", "build-battle", "binder-collection", "poster-collection", "ex-box", "mini-tin",
        "checklane-blister",
    ];

    /// <summary>
    /// The words of a text as the identifier compares them: lower case, no accents or punctuation.
    /// </summary>
    /// <param name="text">Any text.</param>
    /// <returns>The words, separated by one space.</returns>
    public static string Normalize(string text) => IdentityText.Normalize(text);

    /// <summary>
    /// Identifies one listing.
    /// </summary>
    /// <param name="title">The title as the store shows it.</param>
    /// <param name="url">The product page: read when the title is cut short.</param>
    /// <param name="price">The price, when known (a Collector Booster and its box can have the same title).</param>
    /// <returns>What the product is.</returns>
    public ProductIdentity Identify(string title, string? url = null, decimal? price = null)
    {
        var text = new IdentityText(title, url);
        var kind = KindOf(text, price);
        var named = ProductVocabulary.Games.Where(game => game.Names.Any(text.HasWord)).ToList();
        var other = OtherGameIn(text, title, named.Any(static game => game.Game == TcgGame.Magic));
        var local = catalog.Phrases.FirstOrDefault(phrase => phrase.Local && text.Has(phrase.Phrase));

        TcgGame? game = null;
        var (proof, words) = (GameProof.None, string.Empty);
        if (other is not null)
        {
            (proof, words) = (GameProof.OtherGame, other);
        }
        else if (named.Count > 0)
        {
            // "Magic" is also an ordinary word: with another game in the title, the other one is the game.
            var first = named.Count > 1 && named[0].Game == TcgGame.Magic ? named[1] : named[0];
            (game, proof, words) = (first.Game, GameProof.Named, first.Names.First(text.HasWord));
        }
        else
        {
            (game, proof, words) = GameWithoutName(text, title, kind, local);
        }

        var set = proof == GameProof.OtherGame ? null : SetIn(text, game);
        var languages = LanguagesOf(text);
        return new ProductIdentity
        {
            Game = game,
            Proof = proof,
            ProofWords = words,
            Set = set,
            LocalSetName = game is null || local?.Game == game ? local?.Phrase : null,
            Kind = kind,
            Languages = languages,
            AsianSet = text.Has(ProductVocabulary.AsianSets),
            Flags = FlagsOf(text),
            IsLot = LooksLikeALot(text),
            IsDraft = text.Title.StartsWith(" copy of ", StringComparison.Ordinal),
            IsDamaged = text.Has("embalagem danificada", "selo rasgado", "danificada", "danado", "embalaje danado", "damaged"),
            FullName = text.FullName,
            NeedsPage = text.IsCut && (text.IsGuess || set is null or { Series: true } || kind == ProductKindClassifier.Other),
        };
    }

    /// <summary>The game of a title that names none, from the strongest proof to the weakest.</summary>
    private (TcgGame? Game, GameProof Proof, string Words) GameWithoutName(IdentityText text, string title, ProductKind kind, SetPhrase? local)
    {
        if (OnePieceSetCode().Match(title) is { Success: true } setCode)
        {
            return (TcgGame.OnePiece, GameProof.Code, setCode.Value);
        }

        var character = text.Find(ProductVocabulary.OnePieceCharacters);
        if (DeckCode().Match(title) is { Success: true } deckCode && (int.Parse(deckCode.Groups[1].Value) >= FirstOnePieceOnlyDeck || character is not null))
        {
            return (TcgGame.OnePiece, GameProof.Code, deckCode.Value);
        }

        if (character is not null && text.Has("starter deck"))
        {
            return (TcgGame.OnePiece, GameProof.Character, character);
        }

        // A known set says more than a format: a Magic set never becomes Pokémon because of the word next to it.
        var set = SetIn(text, null);
        if (set is { Local: false } && !ProductVocabulary.WeakSetNames.Contains(set.Phrase))
        {
            return (set.Game, GameProof.Set, set.SetName);
        }

        if (text.Find(["elite trainer box", "booster bundle", "checklane", "pokemon center"]) is { } pokemonFormat)
        {
            return (TcgGame.Pokemon, GameProof.Format, pokemonFormat);
        }

        if (local is not null)
        {
            return (local.Game, GameProof.Set, local.Phrase);
        }

        if (catalog.LearnedNames.FirstOrDefault(name => text.Has(name.Name)) is { Name: not null } learned)
        {
            return (learned.Game, GameProof.Learned, learned.Name);
        }

        if (set is not null)
        {
            return (set.Game, GameProof.Set, set.SetName);
        }

        if (PokemonOnlyKinds.Contains(kind.Code) || text.Has("first partner", "mega forces", "team rocket", "enhanced 2 pack") || PokemonExBox().IsMatch(text.Title))
        {
            return (TcgGame.Pokemon, GameProof.Format, kind.Label);
        }

        if (text.Find(["commander deck", "play booster", "collector booster"]) is { } magicFormat)
        {
            return (TcgGame.Magic, GameProof.Format, magicFormat);
        }

        return text.Find(["champion deck", "showdown deck", "showdown decks"]) is { } riftboundFormat
            ? (TcgGame.Riftbound, GameProof.Format, riftboundFormat)
            : (null, GameProof.None, string.Empty);
    }

    /// <summary>The best set phrase of the title: a set before a series, the longest first.</summary>
    private SetPhrase? SetIn(IdentityText text, TcgGame? game) =>
        catalog.Phrases.FirstOrDefault(phrase => (game is null || phrase.Game == game) && !phrase.Local && text.Has(phrase.Phrase))
        ?? catalog.Phrases.FirstOrDefault(phrase => (game is null || phrase.Game == game) && phrase.Local && text.Has(phrase.Phrase));

    private static string? OtherGameIn(IdentityText text, string title, bool namesMagic)
    {
        if (StarWarsCode().Match(title) is { Success: true } code)
        {
            return code.Groups[1].Value;
        }

        var other = text.Find(ProductVocabulary.OtherGames);
        return other == "warhammer" && namesMagic ? null : other;   // Magic has a Warhammer 40,000 set
    }

    private static List<(ProductFlag Flag, string Words)> FlagsOf(IdentityText text)
    {
        var flags = new List<(ProductFlag, string)>();
        void Add(ProductFlag flag, string? words)
        {
            if (words is not null)
            {
                flags.Add((flag, words));
            }
        }

        Add(ProductFlag.CodeCard, text.Find(["code card", "live code", "online code", "codigo online"]));
        Add(ProductFlag.SingleCard, SingleCard().Match(text.Raw) is { Success: true } single ? single.Value : null);

        var accessory = text.Find(ProductVocabulary.Accessories);
        Add(ProductFlag.Accessory, accessory ?? (text.Has("binder") && !text.Has("binder collection") ? "binder" : null));
        Add(ProductFlag.NotCards, text.Find(ProductVocabulary.Merchandise));
        Add(ProductFlag.Event, text.Has("prerelease pack", "pre release pack") ? null
            : text.Find(["inscricao", "torneio", "pre rift event", "release event", "pre release", "prerelease event"]));
        Add(ProductFlag.EmptyOrProxy, text.Find(["vazia", "vacia", "empty", "proxy", "break"]));
        return flags;
    }

    private static bool LooksLikeALot(IdentityText text)
    {
        var words = IdentityText.Normalize(text.Raw);
        return LotWords().IsMatch(words) || text.Raw.Contains(" + ", StringComparison.Ordinal) || text.Has("case", "collector commander deck set");
    }

    /// <summary>The languages the title marks. Short codes only count in capitals, in brackets or at the end.</summary>
    private static List<string> LanguagesOf(IdentityText text)
    {
        var capitals = text.Raw.Any(char.IsLower)
            ? CapitalCode().Matches(text.Raw).Select(static match => match.Value.ToLowerInvariant()).ToHashSet()
            : [];
        var bracketed = Bracketed().Matches(text.Raw)
            .SelectMany(static match => LatinWord().Matches(match.Groups[1].Value))
            .Select(static match => match.Value.ToLowerInvariant())
            .ToHashSet();
        var lastWord = text.Title.Trim().Split(' ')[^1];
        var slugWords = text.Slug.Trim().Split(' ');

        bool Marks(string word) => ProductVocabulary.LanguageCodes.Contains(word)
            ? capitals.Contains(word) || bracketed.Contains(word) || (lastWord == word && !ProductVocabulary.WordLikeCodes.Contains(word)) || slugWords.TakeLast(2).Contains(word)
            : text.HasWord(word);

        var languages = ProductVocabulary.Languages.Where(language => language.Words.Any(Marks)).Select(static language => language.Language).ToList();
        if (!languages.Contains(Japanese) && JapaneseScript().IsMatch(text.Raw))
        {
            languages.Add(Japanese);
        }

        return languages;
    }

    private static ProductKind KindOf(IdentityText text, decimal? price) => ProductKindClassifier.Get(KindCode(text, price));

    /// <summary>The format, from the most specific to the most generic.</summary>
    private static string KindCode(IdentityText text, decimal? price)
    {
        bool Has(params string[] phrases) => text.Has(phrases);
        const string other = "other";

        // Halloween mini packs of three cards, sold as "BOOster Bundle".
        if (Has("trick or trade"))
        {
            return other;
        }

        if (Has("scene box", "beginner box", "draft night", "illustration box", "storage box", "gift box", "secret lair", "jumpstart", "starter collection",
                "collector chest", "collectors chest", "event box"))
        {
            return other;
        }

        if (Has("prerelease pack", "pre release pack"))
        {
            return "prerelease-pack";
        }

        if (Has("commander") && Has("deck", "decks", "mazo", "precon"))
        {
            return "commander-deck";
        }

        if (Has("booster box", "booster display") && Has("elite trainer box", "etb"))
        {
            return "etb-booster-box-combo";
        }

        if (Has("elite trainer box", "etb", "caja de entrenador elite", "trainer box"))
        {
            return Has("pokemon center") ? "pokemon-center-etb" : "etb";
        }

        var isDisplay = Has("booster box", "booster display", "boosters box", "boosterbox", "display", "caja de sobres", "booster boxes", "half box",
                "meia booster box", "retail booster box")
            || (FullBoxCount().IsMatch(text.Title + text.Slug) && Has("caja", "box"));

        if (Has("collector booster", "collectors booster", "collector boosters", "collectors boosters", "collector", "sobres de coleccionista")
            && !Has("collector edition", "collectors edition", "collectors commander"))
        {
            return Has("commander") ? "commander-deck"
                : isDisplay || Has("box", "12 packs", "12 boosters") || price > CollectorBoxFrom ? "collector-booster-display"
                : "collector-booster";
        }

        if (Has("deck display", "deck set display"))
        {
            return "deck";
        }

        if (Has("booster bundle"))
        {
            return "booster-bundle";
        }

        if (Has("bundle"))
        {
            return Has("gift") ? "gift-bundle" : Has("pokemon", "pkm") ? "booster-bundle" : "bundle";
        }

        if (Has("blister", "blisters", "emblistado", "checklane", "ckecklane"))
        {
            return Has("checklane", "ckecklane") ? "checklane-blister"
                : Has("3 pack", "3 packs", "3 sobres", "triple", "tripack", "pack 3", "3 booster") ? "blister-3"
                : Has("2 pack", "2 packs", "2 sobres", "doble", "pack 2", "2 booster", "enhanced") ? "blister-2"
                : "blister";
        }

        var isHalf = HalfBoxCount().IsMatch(text.Title) || HalfBoxCount().IsMatch(text.Slug);
        if (isDisplay || isHalf)
        {
            return isHalf || Has("half", "meia") ? "half-display"
                : Has("draft booster", "draft boosters", "set booster", "set boosters") && !Has("play") ? "draft-booster-display"
                : "booster-display";
        }

        return Has("ultra premium", "ultrapremium", "upc") ? "ultra-premium"
            : Has("super premium", "spc") ? "super-premium"
            : Has("build battle", "build and battle") ? "build-battle"
            : Has("binder collection") ? "binder-collection"
            : Has("poster collection") ? "poster-collection"
            : Has("mini tin", "mini tins", "mini lata") ? "mini-tin"
            : Has("tin", "lata") ? "tin"
            : Has("ex box") ? "ex-box"
            : Has("premium collection", "premium tournament", "premium card collection", "coleccion premium") ? "premium-collection"
            : Has("collection", "coleccao", "colecao", "coleccion", "collections", "collection box") ? "collection"
            : Has("starter deck", "champion deck", "showdown deck", "showdown decks", "deck", "decks", "mazo", "starter kit", "theme deck") ? "deck"
            : Has("sleeved booster", "sleeved") ? "sleeved-booster"
            : Has("play booster", "booster pack", "booster", "boosters", "sobre") ? "booster-pack"
            : DeckCodeWord().IsMatch(text.Title) && Has("one piece") ? "deck"
            : other;
    }

    [GeneratedRegex(@"(?<!\w)(op|eb|prb)[ -]?\d{2}(?!\w)", RegexOptions.IgnoreCase)]
    private static partial Regex OnePieceSetCode();

    [GeneratedRegex(@"(?<!\w)st[ -]?(\d{1,2})(?!\w)", RegexOptions.IgnoreCase)]
    private static partial Regex DeckCode();

    [GeneratedRegex(@"\bst ?\d{1,2}\b")]
    private static partial Regex DeckCodeWord();

    [GeneratedRegex(@"\b(mega )?\w+ ex (tin|box|premium)\b")]
    private static partial Regex PokemonExBox();

    [GeneratedRegex(@"\[(WAR|SWU)\]")]
    private static partial Regex StarWarsCode();

    [GeneratedRegex(@"\((common|uncommon|rare|double rare|ultra rare|super rare|secret rare|illustration rare|promo|special[^)]*rare|leader)\b|\[[A-Za-z0-9]{2,6}[- ][^\]]*\d{3}\]|\([A-Z]{3} \d{3}\)|\((?:[A-Z]{2,4}\d{0,2}[- ]\d{3})\)|\b[A-Z]{2,3}\d{2}-\d{3}\b", RegexOptions.IgnoreCase)]
    private static partial Regex SingleCard();

    [GeneratedRegex(@"\bx\s?([2-9]|\d{2})\b(?!\s*(packs?|boosters?|sobres?|cards?|cartas?|uds)\b)|\bcase\b|\bcombo\b|\bduo\b|colecao completa|deck set\b(?! one)")]
    private static partial Regex LotWords();

    [GeneratedRegex(@"\b(24|30|36) (sobres|packs|boosters|uds)\b")]
    private static partial Regex FullBoxCount();

    [GeneratedRegex(@"\b18 (sobres|packs|boosters|booster|pack)\b")]
    private static partial Regex HalfBoxCount();

    [GeneratedRegex(@"(?<!\w)[A-Z]{2,4}(?!\w)")]
    private static partial Regex CapitalCode();

    [GeneratedRegex(@"[\(\[]([^\)\]]{2,24})[\)\]]")]
    private static partial Regex Bracketed();

    [GeneratedRegex(@"[A-Za-z]+")]
    private static partial Regex LatinWord();

    [GeneratedRegex(@"[\p{IsHiragana}\p{IsKatakana}\p{IsCJKUnifiedIdeographs}]")]
    private static partial Regex JapaneseScript();
}
