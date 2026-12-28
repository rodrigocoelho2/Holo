using TcgStockBot.Library.Enums;
using TcgStockBot.WebApi.Features.StockTasks.Services;
using TcgStockBot.WebApi.Features.Stores.Services;

namespace TcgStockBot.UnitTest.Identity;

/// <summary>
/// Titles that a store cuts short, sets of another game and products without a set (found on 28 Dec 2026).
/// </summary>
public sealed class SettledIdentityTests
{
    private const string HalfBoxUrl = "https://arenaporto.pt/14-pokemon/20074-18-boosters-196214126213.html";

    private static ProductJudgement Judge(string task, string title, string url = "https://shop.example/p", decimal price = 100m) =>
        IdentityTestData.Matcher().Judge(IdentityTestData.Tasks[task], "Shop", title, url, price);

    private static string Key(string task, string title) =>
        ProductKeys.For(IdentityTestData.Tasks[task], IdentityTestData.Sets.Identifier.Identify(title), IdentityTestData.Sets);

    [Fact]
    public void EighteenBoosters_IsAHalfDisplay_AndIsNotSettledWithoutItsSet()
    {
        var judgement = Judge("pkm-booster-display", "Pokemon ME Phantasmal...", HalfBoxUrl, 120m);

        Assert.Equal("half-display", judgement.Identity.Kind.Code);
        Assert.Equal((MatchOutcome.Review, MatchReasonCode.TitleCut), (judgement.Hidden, judgement.Reasons[0].Code));
    }

    [Fact]
    public void FullTitleOfThePage_SettlesIt()
    {
        var judgement = Judge("pkm-booster-display", "Pokemon ME Phantasmal Flames (18) Booster Box", HalfBoxUrl, 120m);

        Assert.Null(judgement.Hidden);
        Assert.Equal(("half-display", "pkm-me02"), (judgement.Identity.Kind.Code, judgement.Identity.Set?.SetId));
    }

    [Fact]
    public void PageTitle_IsTheHeading_NotTheShortNameForSearchEngines()
    {
        const string page = """
            <html><head><title>18 boosters</title><meta property="og:title" content="18 boosters"></head>
            <body><h1>Shop</h1><h1 class="h1"> Pokemon ME Phantasmal Flames (18)
              Booster Box </h1></body></html>
            """;

        Assert.Equal("Pokemon ME Phantasmal Flames (18) Booster Box", PageTitleService.FullTitle(page, "Pokemon ME Phantasmal..."));
        Assert.Null(PageTitleService.FullTitle(page, "Pokemon ME Perfect..."));
        Assert.Null(PageTitleService.FullTitle("<h1>Pokemon ME Phantasmal...</h1>", "Pokemon ME Phantasmal..."));
    }

    [Theory]
    [InlineData("pkm-booster-bundle", "Streets of New Capenna The Obscura (White-Blue-Black)...", "https://s.example/9456-streets-of-new-capenna-the-obscura-white-blue-black-theme-booster.html", MatchOutcome.OtherGame)]
    [InlineData("pkm-booster-bundle", "Pokemon: 2024 Trick or...", "https://s.example/17359-pokemon--2024-trick-or-trade-booster-bundle-35-mini-packs-820650858338.html", MatchOutcome.OtherKind)]
    [InlineData("pkm-premium", "Pokemon Fusion Strike...", "https://s.example/11713-pokemon-fusion-strike-pre-820650809248.html", MatchOutcome.Review)]   // "pre" is a guess
    [InlineData("pkm-collections", "Pokemon Knock Out...", "https://s.example/20221-pokemon-knock-out-collection-1-820650131394.html", MatchOutcome.Review)]
    [InlineData("pkm-collections", "Pokemon Knock Out Collection (1)", "https://s.example/p", null)]                                             // whole title, a product without a set
    [InlineData("pkm-booster-display", "Pokémon Celestial Dawn Booster Box (EN)", "https://s.example/p", MatchOutcome.Review)]                  // a set nobody knows yet
    [InlineData("mtg-bundle", "Magic March of the Machine...", "https://s.example/14576-magic-march-of-the-machine-the-aftermath-bundle-195166213873.html", null)]
    public void CutOrUnknown_IsNeverShownAsADeal(string task, string title, string url, MatchOutcome? expected) =>
        Assert.Equal(expected, Judge(task, title, url).Hidden);

    [Theory]
    [InlineData("Magic 2019 Bundle", "mtg-m19")]
    [InlineData("Magic Adventure in the Forgotten Realms Bundle", "mtg-afr")]
    [InlineData("MTG - Edge of Eternity Play Booster Display", "mtg-eoe")]
    [InlineData("Magic March of the Machine: The Aftermath Bundle", "mtg-mat")]
    [InlineData("Magic March of the Machine Bundle", "mtg-mom")]
    [InlineData("MTG - Modern Horizons 3 - Commander Deck", "mtg-mh3")]
    [InlineData("Magic Murders at Karlov Manor Bundle", "mtg-mkm")]
    [InlineData("Doctor Who Commander Deck - MTG", "mtg-who")]
    [InlineData("Magic The Gathering - Commander Deck Warhammer 40,000 (Inglés)", "mtg-40k")]
    [InlineData("Magic - Tortugas Ninjas Bundle", "mtg-tmt")]
    [InlineData("Secrets of Strixhaven Bundle - MTG", "mtg-sos")]
    [InlineData("Magic: The Gathering - WAKANDA FOREVER - COMMANDER DECK", "mtg-msh")]
    [InlineData("Riftbound: Vi Champion Deck (EN)", "rb-unl")]
    [InlineData("Pokemon Go Elite Trainer Box", "pkm-swsh105")]
    public void SetsOfRecentYears_AreKnown(string title, string set) =>
        Assert.Equal(set, IdentityTestData.Sets.Identifier.Identify(title).Set?.SetId);

    [Fact]
    public void ProductsThatTellTheSet_StayTheirOwnProduct() =>
        Assert.NotEqual(Key("mtg-commander", "Magic: AVENGERS ASSEMBLE - COMMANDER DECK"), Key("mtg-commander", "Magic: WAKANDA FOREVER - COMMANDER DECK"));

    [Fact]
    public void SeriesNumber_TellsTwoCollectionsApart()
    {
        var second = Key("pkm-collections", "Pokémon First Partner Illustration Collection: Series 2");

        Assert.NotEqual(second, Key("pkm-collections", "Pokémon TCG: First Partner Illustration Collection Series 3"));
        Assert.Equal(second, Key("pkm-collections", "First Partner Illustration Collection Serie 2 - Inglés"));
    }

    [Fact]
    public void StarterDeckWithoutItsCode_IsTheSameDeck() =>
        Assert.Equal(Key("op-starter-deck", "One Piece - Starter Deck ST14 3D2Y"), Key("op-starter-deck", "Starter Deck: 3D2Y"));
}
