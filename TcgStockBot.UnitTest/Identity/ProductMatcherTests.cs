using TcgStockBot.Library.Enums;
using TcgStockBot.WebApi.Features.Lessons.Models.Entities;
using TcgStockBot.WebApi.Features.StockTasks.Models.Entities;
using Xunit.Abstractions;

namespace TcgStockBot.UnitTest.Identity;

/// <summary>
/// The product identity on real titles, labelled by hand, and the rules that need care one by one.
/// </summary>
public sealed class ProductMatcherTests(ITestOutputHelper output)
{
    private static MatchOutcome? Hidden(string task, string title, decimal? price = 100m, LocalSetNamePolicy policy = LocalSetNamePolicy.Ask) =>
        IdentityTestData.Matcher(policy).Judge(IdentityTestData.Tasks[task], "Shop", title, "https://shop.example/p", price).Hidden;

    [Fact]
    public void LabelledTitles_NothingWrongIsShown_AndAlmostNothingRightIsHidden()
    {
        var matcher = IdentityTestData.Matcher();
        var results = IdentityTestData.Labelled
            .Select(row => (Row: row, Judgement: matcher.Judge(row.Task, "Shop", row.Title, row.Url, row.Price))).ToList();

        var wrong = results.Where(static item => !item.Row.Wanted && item.Judgement.Hidden is null).ToList();
        var missed = results.Where(static item => item.Row.Wanted && item.Judgement.Hidden is not (null or MatchOutcome.Review)).ToList();
        var asked = results.Count(static item => item.Judgement.Hidden is MatchOutcome.Review);
        output.WriteLine($"{results.Count} titles, {results.Count(static item => item.Row.Wanted)} wanted: {wrong.Count} wrong shown, {missed.Count} right hidden, {asked} to decide");
        foreach (var (row, judgement) in wrong.Concat(missed))
        {
            output.WriteLine($"  {row.Task.Id} | {row.Title} | {judgement.Hidden?.ToString() ?? "shown"} | {string.Join("; ", judgement.Reasons)}");
        }

        Assert.Empty(wrong);
        Assert.InRange(missed.Count, 0, 6);
        Assert.InRange(asked, 1, 40);
    }

    [Fact]
    public void OldTitles_NeverUsedToTuneTheRules_GiveTheSameResult()
    {
        var matcher = IdentityTestData.Matcher();
        var results = IdentityTestData.Old.Select(row => (Row: row, Judgement: matcher.Judge(row.Task, "Shop", row.Title, "https://shop.example/p", row.Price))).ToList();

        var missed = results.Where(static item => item.Row.Wanted && item.Judgement.Hidden is not (null or MatchOutcome.Review)).ToList();
        output.WriteLine($"{results.Count} titles: {missed.Count} right hidden");
        foreach (var (row, judgement) in missed)
        {
            output.WriteLine($"  {row.Title} | {judgement.Hidden} | {string.Join("; ", judgement.Reasons)}");
        }

        Assert.DoesNotContain(results, static item => !item.Row.Wanted && item.Judgement.Hidden is null);
        Assert.InRange(missed.Count, 0, 4);
    }

    [Theory]
    [InlineData("pkm-booster-display", "Booster Box Oscuridad Absoluta 36 sobres - Inglés", null)]                  // Spanish name, English product
    [InlineData("pkm-booster-display", "Booster Box Oscuridad Absoluta 36 sobres", MatchOutcome.Review)]            // no language: the owner decides
    [InlineData("pkm-booster-display", "Booster Box Oscuridad Absoluta 36 sobres [ESP]", MatchOutcome.NotEnglish)]
    [InlineData("pkm-booster-display", "Booster Box Pitch Black 36 sobres - Español", MatchOutcome.NotEnglish)]
    [InlineData("pkm-booster-display", "Booster Box Pitch Black Castellano", MatchOutcome.NotEnglish)]
    [InlineData("pkm-collections", "Pokémon 30th Celebration Binder Collection", null)]                             // "binder" is not excluded here
    [InlineData("pkm-collections", "Pokémon 9-Pocket Binder Eevee", MatchOutcome.NotAProduct)]
    [InlineData("pkm-etb", "Pitch Black Elite Trainer Box + Booster Bundle", MatchOutcome.Review)]
    [InlineData("pkm-etb", "Pitch Black Elite Trainer Box Acrylic Case", MatchOutcome.NotAProduct)]
    [InlineData("pkm-booster-display", "Digimon Card Game Booster Box", MatchOutcome.OtherGame)]
    [InlineData("pkm-booster-display", "Radiance Booster Display (24 packs) - EN", MatchOutcome.OtherGame)]
    [InlineData("rb-booster-display", "Radiance Booster Display (24 packs) - EN", null)]
    [InlineData("mtg-collector-box", "MTG Reality Fracture Collector's Booster Box", null)]
    [InlineData("mtg-play-box", "MTG Reality Fracture Collector's Booster Box", MatchOutcome.OtherKind)]
    [InlineData("rb-champion-deck", "Lee Sin Champion Deck Set One: Origins - Riftbound", null)]
    [InlineData("pkm-booster-bundle", "Pokémon 30º Aniversario Booster Bundle", MatchOutcome.Review)]
    [InlineData("op-booster-box", "One Piece Card Game OP-15 Booster Box JP", MatchOutcome.NotEnglish)]
    public void Rules(string task, string title, MatchOutcome? expected) => Assert.Equal(expected, Hidden(task, title));

    [Theory]
    [InlineData(LocalSetNamePolicy.Ask, MatchOutcome.Review)]
    [InlineData(LocalSetNamePolicy.Show, null)]
    [InlineData(LocalSetNamePolicy.Hide, MatchOutcome.NotEnglish)]
    public void SpanishSetName_WithNoLanguage_IsOneSetting(LocalSetNamePolicy policy, MatchOutcome? expected)
    {
        Assert.Equal(expected, Hidden("pkm-booster-display", "Booster Box Oscuridad Absoluta 36 sobres", 180m, policy));
        Assert.Null(Hidden("pkm-booster-display", "Booster Box Oscuridad Absoluta 36 sobres - Inglés", 210m, policy));
        Assert.Equal(MatchOutcome.NotEnglish, Hidden("pkm-booster-display", "Booster Box Oscuridad Absoluta - Español", 180m, policy));
    }

    [Fact]
    public void AbsurdPrice_IsForTheOwnerToDecide()
    {
        Assert.Equal(MatchOutcome.Review, Hidden("pkm-booster-display", "Pokémon - Booster Box Perfect Order - Inglés", 6.5m));
        Assert.Null(Hidden("pkm-booster-display", "Pokémon - Booster Box Perfect Order - Inglés", 179m));
    }

    [Fact]
    public void SetsWanted_LeaveTheOtherSetsOut()
    {
        var task = new StockTask { Id = "w", Game = TcgGame.Pokemon, SetIds = ["pkm-me05"], Kinds = ["etb"], MaxPrice = 100m };
        var matcher = IdentityTestData.Matcher();

        Assert.Equal(MatchOutcome.Match, matcher.Evaluate(task, IdentityTestData.Listing("Pitch Black Elite Trainer Box (EN)", 60m), UnmarkedLanguagePolicy.Unknown).Outcome);
        Assert.Equal(MatchOutcome.Match, matcher.Evaluate(task, IdentityTestData.Listing("Caja ETB Oscuridad Absoluta (Inglés)", 60m), UnmarkedLanguagePolicy.Unknown).Outcome);
        Assert.Equal(MatchOutcome.OtherSet, matcher.Evaluate(task, IdentityTestData.Listing("Chaos Rising Elite Trainer Box (EN)", 60m), UnmarkedLanguagePolicy.Unknown).Outcome);
        Assert.Equal(MatchOutcome.AboveMaxPrice, matcher.Evaluate(task, IdentityTestData.Listing("Pitch Black ETB (EN)", 160m), UnmarkedLanguagePolicy.Unknown).Outcome);
        Assert.Equal(MatchOutcome.OutOfStock, matcher.Evaluate(task, IdentityTestData.Listing("Pitch Black ETB (EN)", 60m, inStock: false), UnmarkedLanguagePolicy.Unknown).Outcome);
    }

    [Fact]
    public void KeywordOfASet_AcceptsItsSpanishName()
    {
        var task = new StockTask { Id = "w", Game = TcgGame.Pokemon, RequiredKeywords = ["pitch black"], MaxPrice = 100m };

        Assert.Null(IdentityTestData.Matcher().Judge(task, "Shop", "Oscuridad Absoluta Elite Trainer Box (Inglés)", "https://shop.example/p", 60m).Hidden);
        Assert.Equal(MatchOutcome.MissingKeyword, IdentityTestData.Matcher().Judge(task, "Shop", "Chaos Rising Elite Trainer Box (EN)", "https://shop.example/p", 60m).Hidden);
    }

    [Fact]
    public void UnmarkedLanguage_FollowsTheStore()
    {
        var task = new StockTask { Id = "w", Game = TcgGame.Pokemon, Kinds = ["etb"], MaxPrice = 100m };
        MatchOutcome Outcome(UnmarkedLanguagePolicy policy) => IdentityTestData.Matcher().Evaluate(task, IdentityTestData.Listing("Pitch Black Elite Trainer Box", 60m), policy).Outcome;

        Assert.Equal(MatchOutcome.Match, Outcome(UnmarkedLanguagePolicy.English));
        Assert.Equal(MatchOutcome.MatchLanguageToConfirm, Outcome(UnmarkedLanguagePolicy.Confirm));
        Assert.Equal(MatchOutcome.LanguageUnknown, Outcome(UnmarkedLanguagePolicy.Unknown));
    }

    [Fact]
    public void SeveralLanguages_AreStillToBeChecked()
    {
        var task = new StockTask { Id = "w", Game = TcgGame.Pokemon, Kinds = ["booster-display"], MaxPrice = 200m };
        Assert.Equal(MatchOutcome.MatchLanguageToConfirm,
            IdentityTestData.Matcher().Evaluate(task, IdentityTestData.Listing("Booster Box Pitch Black (Inglés y Español)", 185m), UnmarkedLanguagePolicy.Unknown).Outcome);
    }

    [Fact]
    public void CutTitle_IsReadFromTheAddress()
    {
        var url = "https://shop.example/pokemon/123-pokemon-sv-paldean-fates-booster-bundle-6-820650856174.html";
        Assert.Null(IdentityTestData.Matcher().Judge(IdentityTestData.Tasks["pkm-booster-bundle"], "Shop", "Pokemon S&V Paldean Fates...", url, 35m).Hidden);
    }

    [Fact]
    public void Shown_SaysWhy()
    {
        var reasons = IdentityTestData.Matcher().Judge(IdentityTestData.Tasks["pkm-etb"], "Shop", "Pitch Black Elite Trainer Box", "https://shop.example/p", 60m).Reasons;
        Assert.Equal([MatchReasonCode.Game, MatchReasonCode.Set, MatchReasonCode.Format, MatchReasonCode.LanguageNotSaid], reasons.Select(static reason => reason.Code));
    }

    [Fact]
    public void Lessons_WinOverEveryRule_AndCanBeUndone()
    {
        const string title = "Booster Box Oscuridad Absoluta 36 sobres";
        var right = new Lesson { Id = "1", Answer = LessonAnswer.Right, StoreName = "Shop", Title = title, Url = "https://shop.example/p" };
        var words = new Lesson { Id = "2", Answer = LessonAnswer.NotThis, Scope = LessonScope.Words, StockTaskId = "pkm-etb", StoreName = "Shop", Title = "Pitch Black ETB Mystery", Url = "https://shop.example/m", Words = "mystery" };
        MatchOutcome? Judge(string task, string store, string text, string url, params Lesson[] lessons) =>
            IdentityTestData.Matcher(LocalSetNamePolicy.Ask, lessons).Judge(IdentityTestData.Tasks[task], store, text, url, 180m).Hidden;

        Assert.Equal(MatchOutcome.Review, Judge("pkm-booster-display", "Shop", title, "https://shop.example/p"));
        Assert.Null(Judge("pkm-booster-display", "Shop", title, "https://shop.example/p?variant=2", right));
        Assert.Null(Judge("pkm-booster-display", "Other", title, "https://other.example/x", right));                       // the same title in another store
        Assert.Equal(MatchOutcome.NotThis, Judge("pkm-etb", "Other", "Chaos Rising ETB Mystery (EN)", "https://other.example/x", words));
        Assert.Equal(MatchOutcome.OtherKind, Judge("pkm-booster-display", "Other", "Chaos Rising ETB Mystery (EN)", "https://other.example/x", words));   // only for its watch

        Assert.Equal(MatchOutcome.OtherKind, Judge("pkm-etb", "Shop", title, "https://shop.example/p", right));               // right, but not an ETB

        right.UndoneAt = DateTimeOffset.UtcNow;
        Assert.Equal(MatchOutcome.Review, Judge("pkm-booster-display", "Shop", title, "https://shop.example/p", right));
    }
}
