using TcgStockBot.Library.Enums;

namespace TcgStockBot.Library.Identity;

/// <summary>
/// The words the stores use, normalized (see <see cref="IdentityText.Normalize"/>).
/// </summary>
internal static class ProductVocabulary
{
    /// <summary>How titles name each game.</summary>
    public static readonly (TcgGame Game, string[] Names)[] Games =
    [
        (TcgGame.Pokemon, ["pokemon", "pkm"]),
        (TcgGame.OnePiece, ["one piece"]),
        (TcgGame.Riftbound, ["riftbound"]),
        (TcgGame.Cyberpunk, ["cyberpunk"]),
        (TcgGame.Lorcana, ["lorcana"]),
        (TcgGame.Magic, ["magic the gathering", "mtg", "magic"]),
    ];

    /// <summary>Games and brands the app doesn't follow.</summary>
    public static readonly string[] OtherGames =
    [
        "flesh and blood", "flesh blood", "naruto", "digimon", "gundam", "yu gi oh", "yugioh", "ygo", "dragon ball", "dragonball", "fusion world",
        "star wars", "weiss schwarz", "weiß schwarz", "battle spirits", "metazoo", "azuki", "union arena", "final fantasy tcg", "sorcery", "palworld",
        "neuroscape", "shadowverse", "hero academia", "nostalgix", "munchkin", "monopoly", "panini", "fifa", "echoes of astra", "warhammer",
        "alpha clash", "vampire the eternal", "cthulhu", "dc comics",
    ];

    /// <summary>One Piece characters and crews that name a starter deck.</summary>
    public static readonly string[] OnePieceCharacters =
    [
        "luffy", "zoro", "yamato", "uta", "katakuri", "doflamingo", "sabo", "kuzan", "captain kid", "worst generation", "three captains", "3d2y",
        "gear 5", "ace", "newgate", "baroque",
    ];

    /// <summary>Names of sets that are only printed in Asian languages.</summary>
    public static readonly string[] AsianSets =
    [
        "storm emerald", "storm emeralda", "abyss eye", "nihil zero", "ninja spinner", "night wanderer", "terastal", "gem pack", "future flash",
        "crimson haze", "stellar miracle", "cyber judge", "wild force", "super electric breaker", "aura seeker", "m6a", "battle partners",
        "mega brave", "mega symphonia", "mega dream", "inferno x", "heat wave arena", "vmax climax", "dream painting", "raging surf",
        "ruler of the black flame", "snow hazard", "clay burst", "ancient roar", "paradise dragona", "glory of team rocket", "violet ex booster",
        "scarlet ex booster", "kumamoto", "blue sky stream",
    ];

    /// <summary>Set names and codes that are ordinary words: on their own they are the last proof of a game.</summary>
    public static readonly HashSet<string> WeakSetNames =
    [
        "151", "30th", "origins", "legacy", "radiance", "vendetta", "unleashed", "foundations", "avatar", "hobbit", "lorwyn", "tarkir", "set one",
        "sos", "rad", "ven", "hob", "dft", "tla", "unl", "fallout", "doctor who", "dr who", "assassins creed", "lord of the rings", "middle earth",
        "phyrexia", "kamigawa", "ixalan", "fantastic four", "masters",
    ];

    /// <summary>Words that mark each language.</summary>
    public static readonly (string Language, string[] Words)[] Languages =
    [
        (ProductIdentifier.English, ["en", "eng", "english", "ingles", "inglesa", "inglese"]),
        (ProductIdentifier.Spanish, ["espanol", "espanola", "espanhol", "espanhola", "castellano", "esp", "es", "lat"]),
        ("Portuguese", ["portugues", "portuguesa", "pt"]),
        ("French", ["frances", "francesa", "francais", "fr"]),
        ("German", ["deutsch", "alemao", "alema", "de"]),
        ("Italian", ["italiano", "italiana", "it"]),
        (ProductIdentifier.Japanese, ["japanese", "japones", "japonesa", "japoneses", "jp", "jpn", "jap"]),
        ("Korean", ["korean", "coreano", "coreana", "kr", "kor"]),
        ("Chinese", ["chinese", "chino", "chines", "chinesa", "cn", "zh", "tw", "ch", "chn", "simplified", "traditional", "tradicional"]),
    ];

    /// <summary>The markers that are also ordinary words or bits of names: only trusted in capitals, brackets or at the end.</summary>
    public static readonly HashSet<string> LanguageCodes = ["en", "es", "fr", "de", "it", "ch", "cn", "zh", "tw", "kr", "lat", "pt", "esp", "eng", "kor", "jp", "jpn"];

    /// <summary>The codes that can also end a title as a word ("Caja de", "¿Qué es?").</summary>
    public static readonly HashSet<string> WordLikeCodes = ["es", "de", "it"];

    /// <summary>Things sold next to the cards.</summary>
    public static readonly string[] Accessories =
    [
        "sleeves", "art sleeves", "deck protector", "protector", "portfolio", "playmat", "tapete", "toploader", "toploaders", "deck box", "deck case",
        "deck holder", "card case", "album", "acrylic", "acrylic box", "acrilico", "acrilyc", "storage box", "coin set", "badge box", "dice", "boulder",
        "sidekick", "bastion", "squire", "flip", "9 pocket", "zippered", "pages", "page for", "dragon shield", "ultra pro", "charm", "pendant", "runes",
        "snap binder",
    ];

    /// <summary>Merchandise.</summary>
    public static readonly string[] Merchandise =
    [
        "funko", "peluche", "plush", "puzzle", "lego", "figura", "figuras", "backpack", "teapot", "blind box", "micro bag", "estojo", "eiichiro oda",
        "playing cards", "stickers", "rpg", "role playing", "film comic", "book", "polygon", "big city", "badge", "mug", "display set gift box", "diecast",
    ];

    /// <summary>Words of a title that are never (part of) a set name.</summary>
    public static readonly HashSet<string> Noise =
    [
        .. ("e de da do tcg jcc card game cards cartas trading league legends pokemon pkm magic gathering mtg riftbound one piece cyberpunk lorcana disney "
            + "booster boosters box boxes display bundle elite trainer etb pack packs sobres sobre blister checklane premium collection collector play draft "
            + "deck decks champion commander starter mazo caja half meia fat gift mini tin tins lata ex set edition edicion envio selado selada max por pessoa "
            + "cliente limitado uds unidades new mega evolution scarlet violet sword shield sv universes beyond ingles english eng en es esp ultra super "
            + "figure tech sticker poster binder illustration showdown vs with con x pre venda reserva preorder standard special "
            + "espanol espanola castellano chino chinese japones japanese korean coreano portugues frances german italiano caixa meio preventa novedad retail "
            + "unit units bundles blisters sets singles collectors commanders case cases sealed brand kit energy starting prerelease lanzamiento "
            + "release wave vol volume").Split(' '),
    ];

    /// <summary>Little words that can be inside a set name ("Outlaws of Thunder Junction") but not at its ends.</summary>
    public static readonly HashSet<string> Links = ["the", "a", "an", "of", "and", "in", "on", "to", "at"];
}
