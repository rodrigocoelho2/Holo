using TcgStockBot.WebApi.Features.Alerts.Models;
using TcgStockBot.WebApi.Features.Alerts.Repositories;
using TcgStockBot.WebApi.Features.Alerts.Services;
using TcgStockBot.WebApi.Features.Stores.Services.Adapters;

namespace TcgStockBot.UnitTest.Alerts;

public sealed class AlertServiceTests : IDisposable
{
    private readonly TestDataContext _data = new();
    private readonly AlertService _service;

    public AlertServiceTests() =>
        _service = new AlertService(new AlertRepository(_data.Context), TimeProvider.System);

    public void Dispose() => _data.Dispose();

    private static StockAlert Alert(string store = "Shop", string task = "etb", bool languageToConfirm = false) =>
        new(task, task, new StoreListing(store, "Elite Trainer Box (EN)", new Uri($"https://{store.ToLowerInvariant()}.example/products/etb"), 54.99m, true), languageToConfirm);

    private static HashSet<string> Searched(params (string Store, string Task)[] searches) =>
        searches.Select(static search => StockAlert.SearchKey(search.Store, search.Task)).ToHashSet();

    [Fact]
    public async Task QuietMatch_IsRemembered_WithoutAnAlert()
    {
        var searched = Searched(("Shop", "etb"));

        Assert.Empty(await _service.SelectNewAlertsAsync([Alert()], searched, new HashSet<string> { Alert().Key }));
        Assert.Empty(await _service.SelectNewAlertsAsync([Alert()], searched));   // already known
    }

    private static StockAlert Offer(string store, decimal price, decimal? shipping = null) =>
        Alert(store) with { Listing = Alert(store).Listing with { Price = price }, Shipping = shipping, ProductKey = "set:pkm-me05|etb|" };

    [Fact]
    public async Task SameProductInAnotherStore_AlertsOnlyWhenItIsCheaper_WithShipping()
    {
        Assert.Single(await _service.SelectNewAlertsAsync([Offer("A", 70m, 5m)], Searched(("A", "etb"))));
        Assert.Empty(await _service.SelectNewAlertsAsync([Offer("B", 80m)], Searched(("B", "etb"))));
        Assert.Empty(await _service.SelectNewAlertsAsync([Offer("C", 72m, 6m)], Searched(("C", "etb"))));       // 78 at home

        Assert.Empty(await _service.SelectNewAlertsAsync([Offer("E", 74m, 0m)], Searched(("E", "etb"))));       // a euro less, minutes later: no news
        await _service.SelectNewAlertsAsync([], Searched(("E", "etb")));

        var cheaper = Assert.Single(await _service.SelectNewAlertsAsync([Offer("D", 70m, 0m)], Searched(("D", "etb"))));   // 70 at home, well under 75
        Assert.Equal(["A", "C", "B"], cheaper.AlsoAt!.Select(static offer => offer.StoreName));

        // Sold out everywhere, and back in one store: news again.
        await _service.SelectNewAlertsAsync([], Searched(("A", "etb"), ("B", "etb"), ("C", "etb"), ("D", "etb")));
        Assert.Single(await _service.SelectNewAlertsAsync([Offer("B", 80m)], Searched(("B", "etb"))));
    }

    [Fact]
    public async Task AlertThatCouldNotBeWrittenDown_AlertsAgain()
    {
        await Assert.ThrowsAsync<IOException>(() => _service.SelectNewAlertsAsync([Alert()], Searched(("Shop", "etb")), null, static _ => throw new IOException("disk full")));

        Assert.Single(await _service.SelectNewAlertsAsync([Alert()], Searched(("Shop", "etb"))));
    }

    [Fact]
    public async Task SameMatchTwice_AlertsOnlyOnce()
    {
        var searched = Searched(("Shop", "etb"));

        Assert.Single(await _service.SelectNewAlertsAsync([Alert()], searched));
        Assert.Empty(await _service.SelectNewAlertsAsync([Alert()], searched));
    }

    [Fact]
    public async Task SoldOutThenRestocked_AlertsAgain()
    {
        var searched = Searched(("Shop", "etb"));

        await _service.SelectNewAlertsAsync([Alert()], searched);
        await _service.SelectNewAlertsAsync([], searched);

        Assert.Single(await _service.SelectNewAlertsAsync([Alert()], searched));
    }

    [Fact]
    public async Task FailedSearch_KeepsItsMemory()
    {
        await _service.SelectNewAlertsAsync([Alert()], Searched(("Shop", "etb")));
        await _service.SelectNewAlertsAsync([], Searched(("Other", "etb")));

        Assert.Empty(await _service.SelectNewAlertsAsync([Alert()], Searched(("Shop", "etb"))));
    }

    [Fact]
    public async Task Reset_AlertsEverythingAgain()
    {
        var searched = Searched(("Shop", "etb"));
        await _service.SelectNewAlertsAsync([Alert()], searched);

        await _service.ResetAsync();

        Assert.Single(await _service.SelectNewAlertsAsync([Alert()], searched));
    }

    [Fact]
    public async Task Clear_EmptiesTheList_ButKeepsTheMemory()
    {
        var searched = Searched(("Shop", "etb"));
        var alerts = await _service.SelectNewAlertsAsync([Alert()], searched);
        await _service.RecordAsync(alerts);

        await _service.ClearAsync();

        Assert.Empty((await _service.ListAsync()).Result!);
        Assert.Empty(await _service.SelectNewAlertsAsync([Alert()], searched));   // still in stock → not alerted again
    }

    [Fact]
    public async Task Record_KeepsTheLanguageFlagInTheHistory()
    {
        await _service.RecordAsync([Alert(languageToConfirm: true)]);

        var alert = Assert.Single((await _service.ListAsync()).Result!);
        Assert.True(alert.LanguageToConfirm);
        Assert.Equal("etb", alert.StockTaskId);
    }
}
