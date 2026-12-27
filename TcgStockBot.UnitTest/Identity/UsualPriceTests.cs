using TcgStockBot.Library.Enums;
using TcgStockBot.WebApi.Features.Lessons.Services;
using TcgStockBot.WebApi.Features.Msrps.Services;
using TcgStockBot.WebApi.Features.PriceHistories.Models.Entities;
using TcgStockBot.WebApi.Features.StockTasks.Models.Entities;
using TcgStockBot.WebApi.Features.StockTasks.Services;

namespace TcgStockBot.UnitTest.Identity;

/// <summary>
/// A price far below what the other stores ask is for the owner to decide, not an alert.
/// </summary>
public sealed class UsualPriceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 0, 0, 0, TimeSpan.Zero);
    private static readonly StockTask Box = new() { Id = "box", Name = "Pokémon Booster Display", Game = TcgGame.Pokemon, Kinds = ["booster-display"], MaxPrice = 300m };

    private static PriceHistoryEntry Entry(string store, decimal price, int daysAgo = 1) => new()
    {
        StoreName = store, Title = "Pokémon Pitch Black Booster Box (EN)", Url = $"https://{store}.example/p", StockTaskIds = ["box"], LastSeen = Now.AddDays(-daysAgo),
        Points = [new PricePoint { At = Now.AddDays(-daysAgo), Price = price, InStock = true }],
    };

    private static Dictionary<string, decimal> Usual(params PriceHistoryEntry[] entries) =>
        UsualPrices.Find(entries, new Dictionary<string, StockTask> { ["box"] = Box }, IdentityTestData.Matcher(), Now);

    [Fact]
    public void Usual_IsTheMiddlePrice_OfAtLeastThreeStoresSeenLately()
    {
        Assert.Equal(210m, Usual(Entry("a", 200m), Entry("b", 210m), Entry("c", 280m), Entry("d", 20m, daysAgo: 90))["set:pkm-me05|booster-display|"]);
        Assert.Empty(Usual(Entry("a", 200m), Entry("b", 210m)));
    }

    [Fact]
    public void FarBelowTheUsual_IsForTheOwnerToDecide()
    {
        var matcher = new ProductMatcher(IdentityTestData.Sets, MsrpLookup.Empty, LessonBook.Empty, LocalSetNamePolicy.Ask, Usual(Entry("a", 200m), Entry("b", 210m), Entry("c", 280m)));
        ProductJudgement Judge(decimal price) => matcher.Judge(Box, "x", "Pokémon Pitch Black Booster Box (EN)", "https://x.example/p", price);

        Assert.Null(Judge(150m).Hidden);
        Assert.Equal(MatchOutcome.Review, Judge(70m).Hidden);
        Assert.Equal((MatchReasonCode.PriceFarBelow, "210.00"), (Judge(70m).Reasons[0].Code, Judge(70m).Reasons[0].Detail));
    }

    [Theory]
    [InlineData("set:pkm-me05|etb|", true)]
    [InlineData("set:pkm-me05|checklane-blister|luxray", true)]
    [InlineData("set:pkm-me05|checklane-blister|", false)]   // which one?
    [InlineData("pkm-etb|etb|", false)]                      // which set?
    [InlineData("pkm-etb|etb|aurora skies", true)]
    public void IsExact_NeedsWhatTellsVariantsApart(string key, bool expected) => Assert.Equal(expected, ProductKeys.IsExact(key));
}
