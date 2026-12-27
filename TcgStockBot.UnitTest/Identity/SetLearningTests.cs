using TcgStockBot.Library.Enums;
using TcgStockBot.Library.Identity;
using TcgStockBot.WebApi.Extensions.Globalization;
using TcgStockBot.WebApi.Features.Releases.Repositories;
using TcgStockBot.WebApi.Features.Sets.Models.DTOs;
using TcgStockBot.WebApi.Features.Sets.Repositories;
using TcgStockBot.WebApi.Features.Sets.Services;

namespace TcgStockBot.UnitTest.Identity;

/// <summary>
/// New sets are learned from the stores, never from one store alone, and can be rejected.
/// </summary>
public sealed class SetLearningTests : IDisposable
{
    private static readonly (string, string)[] Seen =
    [
        ("A", "Magic: The Gathering - Nauctis: The Sunken Realm Play Booster Box (30 packs) - EN"),
        ("B", "MTG - Nauctis: The Sunken Realm Bundle - EN"),
        ("C", "Nauctis: The Sunken Realm Collector Booster Box"),
        ("A", "Pokémon Pitch Black Checklane Blister Luxray"),
        ("B", "Pokémon Pitch Black Checklane Blister Luxray"),
        ("A", "Magic: The Gathering - Only Here Play Booster Box"),
        ("A", "Magic: The Gathering - Only Here Bundle"),
    ];

    private readonly TestDataContext _data = new();
    private readonly SetService _service;

    public SetLearningTests() => _service = new SetService(new SetRepository(), new ReleaseRepository(_data.Context), new LearnedSetRepository(_data.Context), new GlobalizationHelper(), TimeProvider.System);

    public void Dispose() => _data.Dispose();

    [Fact]
    public void RealTitles_TeachTheSetsTheAppDoesNotKnow()
    {
        var all = new SetRepository().ListAsync().GetAwaiter().GetResult();
        var known = new SetLookup(all.Where(static set => set.Name is not ("Delta Reign" or "Flowing Fists")));
        var learned = SetNameLearner.Learn(IdentityTestData.CycleTitles, known.Catalog).Sets.Select(static set => set.Name).ToList();

        Assert.Contains("delta reign", learned);
        Assert.Contains("flowing fists", learned);
        Assert.Contains("nauctis the sunken realm", learned);
        Assert.DoesNotContain("pitch black", learned);
        Assert.DoesNotContain("teenager mutant ninja turtle", learned);   // a slip, not a set
        Assert.InRange(learned.Count, 3, 8);   // sets, not characters and decks
    }

    [Fact]
    public async Task Learned_IsUsedByTheMatcher_AndRejectingItStops()
    {
        Assert.Equal(["Nauctis: The Sunken Realm"], await _service.LearnAsync(Seen));
        Assert.Empty(await _service.LearnAsync(Seen));   // only new ones are news

        var set = (await _service.CatalogAsync()).Result!.Single(static set => set.Learned);
        Assert.Equal((TcgGame.Magic, false), (set.Game, set.Rejected));
        Assert.Equal(set.Id, (await _service.LookupAsync()).Identifier.Identify("Nauctis: The Sunken Realm Commander Deck").Set?.SetId);

        await _service.RejectAsync(new SetRejectRequest { Id = set.Id, Rejected = true });
        Assert.Null((await _service.LookupAsync()).Identifier.Identify("Nauctis: The Sunken Realm Commander Deck").Set);
        Assert.True((await _service.CatalogAsync()).Result!.Single(static set => set.Learned).Rejected);

        await _service.RejectAsync(new SetRejectRequest { Id = set.Id, Rejected = false });
        Assert.NotNull((await _service.LookupAsync()).Get(set.Id));
    }
}
