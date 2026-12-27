using System.Globalization;
using TcgStockBot.Library.Enums;
using TcgStockBot.WebApi.Features.Lessons.Models.Entities;
using TcgStockBot.WebApi.Features.Lessons.Services;
using TcgStockBot.WebApi.Features.Msrps.Services;
using TcgStockBot.WebApi.Features.Sets.Repositories;
using TcgStockBot.WebApi.Features.Sets.Services;
using TcgStockBot.WebApi.Features.StockTasks.Models.Entities;
using TcgStockBot.WebApi.Features.StockTasks.Services;
using TcgStockBot.WebApi.Features.Stores.Services.Adapters;

namespace TcgStockBot.UnitTest.Identity;

/// <summary>
/// Real store titles of one check (27 Dec 2026) and the watches they were found by.
/// </summary>
internal static class IdentityTestData
{
    private static readonly List<string> Excluded =
        ["sleeves", "binder", "portfolio", "proxy", "vazia", "vacia", "empty", "acrylic", "acrilico", "protector", "protetor", "break", "case"];

    /// <summary>The fifteen watches, with the rules they had.</summary>
    public static readonly Dictionary<string, StockTask> Tasks = new[]
    {
        Task("pkm-etb", TcgGame.Pokemon, "elite trainer box|etb", "etb", "pokemon-center-etb"),
        Task("pkm-booster-bundle", TcgGame.Pokemon, "booster bundle|bundle", "booster-bundle"),
        Task("pkm-booster-display", TcgGame.Pokemon, "booster box|booster display|display", "booster-display", "half-display"),
        Task("pkm-premium", TcgGame.Pokemon, "premium collection|upc|spc", "ultra-premium", "super-premium", "premium-collection"),
        Task("pkm-collections", TcgGame.Pokemon, "collection|ex box|tin", "collection", "ex-box", "binder-collection", "poster-collection", "tin", "mini-tin"),
        Task("pkm-blisters", TcgGame.Pokemon, "blister|checklane|3 pack|2 pack", "checklane-blister", "blister-3", "blister-2"),
        Task("op-booster-box", TcgGame.OnePiece, "booster box|booster display|display", "booster-display"),
        Task("op-starter-deck", TcgGame.OnePiece, "starter deck|st*", "deck"),
        Task("rb-booster-display", TcgGame.Riftbound, "booster box|booster display|display", "booster-display"),
        Task("rb-champion-deck", TcgGame.Riftbound, "champion deck|deck", "deck"),
        Task("cp-all", TcgGame.Cyberpunk, "cyberpunk"),
        Task("mtg-play-box", TcgGame.Magic, "booster box|booster display|display", "booster-display"),
        Task("mtg-collector-box", TcgGame.Magic, "collector", "collector-booster-display"),
        Task("mtg-bundle", TcgGame.Magic, "bundle", "bundle", "gift-bundle"),
        Task("mtg-commander", TcgGame.Magic, "commander", "commander-deck"),
    }.ToDictionary(static task => task.Id);

    /// <summary>Every store and title of the check.</summary>
    public static IReadOnlyList<(string Store, string Title)> CycleTitles { get; } = [.. Lines("cycle-titles.tsv").Select(static cells => (cells[0], cells[1]))];

    /// <summary>The titles labelled by hand: the watch, whether it wants the product, the price, the page and the title.</summary>
    public static IReadOnlyList<(StockTask Task, bool Wanted, decimal? Price, string Url, string Title)> Labelled { get; } =
        [.. Lines("labelled-titles.tsv").Select(static cells => (Tasks[cells[0]], cells[1] == "y", Price(cells[2]), $"https://shop.example/{cells[3]}", cells[4]))];

    /// <summary>Titles of the price history, labelled by hand and never used to tune the rules.</summary>
    public static IReadOnlyList<(StockTask Task, bool Wanted, decimal? Price, string Title)> Old { get; } =
        [.. Lines("old-titles.tsv").Select(static cells => (
            new StockTask { Id = "old", Game = Enum.Parse<TcgGame>(cells[0]), Kinds = [.. cells[1].Split(',')], MaxPrice = 10000m }, cells[2] == "y", Price(cells[3]), cells[4]))];

    /// <summary>The built-in sets with what the check taught.</summary>
    public static SetLookup Sets { get; } = LearnedSets();

    public static ProductMatcher Matcher(LocalSetNamePolicy policy = LocalSetNamePolicy.Ask, params Lesson[] lessons) =>
        new(Sets, MsrpLookup.Empty, new LessonBook(lessons), policy);

    public static StoreListing Listing(string title, decimal? price = 100m, string url = "https://shop.example/p", bool inStock = true) =>
        new("Shop", title, new Uri(url), price, inStock);

    private static StockTask Task(string id, TcgGame game, string keyword, params string[] kinds) => new()
    {
        Id = id, Name = id, Game = game, RequiredKeywords = [keyword], ExcludedKeywords = [.. Excluded], Kinds = [.. kinds], MaxPrice = 10000m,
    };

    private static SetLookup LearnedSets()
    {
        var sets = new SetRepository().ListAsync().GetAwaiter().GetResult();
        var learned = TcgStockBot.Library.Identity.SetNameLearner.Learn(CycleTitles, new SetLookup(sets).Catalog);
        return new SetLookup(sets, null, learned.Names);
    }

    private static decimal? Price(string text) => text.Length == 0 ? null : decimal.Parse(text, CultureInfo.InvariantCulture);

    private static IEnumerable<string[]> Lines(string name)
    {
        using var stream = typeof(IdentityTestData).Assembly.GetManifestResourceStream(name) ?? throw new InvalidOperationException($"{name} not found.");
        using var reader = new StreamReader(stream);
        return [.. reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(static line => line.TrimEnd('\r').Split('\t'))];
    }
}
