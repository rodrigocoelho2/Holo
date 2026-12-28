using System.Collections.Concurrent;
using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TcgStockBot.Library.Enums;
using TcgStockBot.WebApi;
using TcgStockBot.WebApi.Features.Alerts.Models;
using TcgStockBot.WebApi.Features.Monitors.Services;
using TcgStockBot.WebApi.Features.Notifications.Services;
using TcgStockBot.WebApi.Features.Settings.Models.Entities;
using TcgStockBot.WebApi.Features.Settings.Repositories;
using TcgStockBot.WebApi.Features.StockTasks.Models.Entities;
using TcgStockBot.WebApi.Features.StockTasks.Repositories;
using TcgStockBot.WebApi.Features.Stores.Models.Entities;
using TcgStockBot.WebApi.Features.Stores.Repositories;
using TcgStockBot.WebApi.Features.Stores.Services.Adapters;
using TcgStockBot.WebApi.Features.Targets.Models.DTOs;
using TcgStockBot.WebApi.Features.Targets.Services;

namespace TcgStockBot.UnitTest.Monitors;

/// <summary>
/// A whole check with the app as it is wired, and stores and channels that only pretend.
/// </summary>
public sealed class StockCycleTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), $"tcg-cycle-{Guid.NewGuid():N}");
    private readonly FakeStores _stores = new();
    private readonly FakeChannel _channel = new();
    private readonly FakePages _pages = new();
    private readonly ServiceProvider _provider;

    public StockCycleTests()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Configuration["TcgStockBot:ApiKey"] = "test";
        builder.Configuration["TcgStockBot:DataDirectory"] = _directory;
        builder.Services.AddTcgStockBot(builder.Configuration, builder.Environment);
        builder.Services.RemoveAll<IStoreAdapterResolver>();
        builder.Services.AddSingleton<IStoreAdapterResolver>(_stores);
        builder.Services.RemoveAll<INotifier>();
        builder.Services.AddSingleton<INotifier>(_channel);
        builder.Services.RemoveAll<IHttpClientFactory>();
        builder.Services.AddSingleton<IHttpClientFactory>(_pages);
        _provider = builder.Services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = false });
    }

    public void Dispose()
    {
        _provider.Dispose();
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }

    private T Get<T>() where T : notnull => _provider.GetRequiredService<T>();

    private async Task SetUpAsync(int stores, params StockTask[] tasks)
    {
        await Get<ISettingRepository>().SaveAsync(new Setting { UserAgent = "test", DelayBetweenRequests = TimeSpan.Zero, PollInterval = TimeSpan.FromMinutes(10) });
        foreach (var store in await Get<IStoreRepository>().ListAsync())
        {
            await Get<IStoreRepository>().DeleteAsync(store.Name);
        }

        foreach (var task in await Get<IStockTaskRepository>().ListAsync())
        {
            await Get<IStockTaskRepository>().DeleteAsync(task.Id);
        }

        for (var index = 1; index <= stores; index++)
        {
            await Get<IStoreRepository>().SaveAsync(
                new Store { Name = $"S{index}", Platform = StorePlatform.Shopify, BaseUrl = $"https://s{index}.example", UnmarkedLanguage = UnmarkedLanguagePolicy.English }, null);
        }

        foreach (var task in tasks)
        {
            await Get<IStockTaskRepository>().SaveAsync(task);
        }
    }

    private static StockTask Wish(string id, decimal maxPrice, params string[] kinds) =>
        new() { Id = id, Name = id, SearchQuery = id, Game = TcgGame.Pokemon, Kinds = [.. kinds], MaxPrice = maxPrice };

    [Fact]
    public async Task Stores_AreCheckedTogether_ButEachOneRequestAtATime()
    {
        await SetUpAsync(8, Wish("etb", 100m, "etb"), Wish("box", 300m, "booster-display"), Wish("bundle", 50m, "booster-bundle"));
        _stores.Answer = async (_, _) =>
        {
            await System.Threading.Tasks.Task.Delay(40);
            return [];
        };

        await Get<IStockCheckService>().RunCycleAsync(CancellationToken.None);

        Assert.Equal(24, _stores.Requests);
        Assert.Equal(1, _stores.MostAtOnceInAStore);
        Assert.InRange(_stores.MostAtOnce, 2, 6);
    }

    [Fact]
    public async Task SameProductInThreeStores_IsOneAlert_ForTheCheapest()
    {
        await SetUpAsync(3, Wish("etb", 100m, "etb"));
        var prices = new Dictionary<string, decimal> { ["S1"] = 80m, ["S2"] = 70m, ["S3"] = 90m };
        _stores.Answer = (store, _) => Results(new StoreListing(store, store == "S2" ? "ETB Oscuridad Absoluta (Inglés)" : "Pitch Black Elite Trainer Box", new Uri($"https://{store}.example/etb"), prices[store], true));

        var service = Get<IStockCheckService>();
        await service.RunCycleAsync(CancellationToken.None);
        var first = await service.RunCycleAsync(CancellationToken.None);   // nothing changed

        Assert.Empty(first);
        await Get<IOutboxService>().DeliverAsync(CancellationToken.None);
        var alert = Assert.Single(_channel.Sent);   // whichever store answered first
        Assert.Equal(70m, alert.Listing.Price);
        Assert.Equal("set:pkm-me05|etb|", alert.ProductKey);
    }

    [Fact]
    public async Task ReachedTarget_AlertsAboveThePriceRule()
    {
        await SetUpAsync(1, Wish("etb", 50m, "etb"));
        _stores.Answer = static (store, _) => Results(new StoreListing(store, "Pitch Black Elite Trainer Box", new Uri("https://s1.example/etb"), 74m, true));
        var service = Get<IStockCheckService>();
        Assert.Empty(await service.RunCycleAsync(CancellationToken.None));

        await Get<ITargetService>().SaveAsync(new PriceTargetSaveRequest { ProductKey = "set:pkm-me05|etb|", Title = "Pitch Black", Price = 75m });

        Assert.Equal(75m, Assert.Single(await service.RunCycleAsync(CancellationToken.None)).Target);
        Assert.Empty(await service.RunCycleAsync(CancellationToken.None));
    }

    [Fact]
    public async Task CutTitle_IsCompletedFromItsPage_OnceAndBeforeAnyAlert()
    {
        await SetUpAsync(1, Wish("box", 125m, "booster-display", "half-display"));
        _stores.Answer = static (store, _) => Results(new StoreListing(store, "Pokemon ME Phantasmal...", new Uri("https://s1.example/20074-18-boosters-196214126213.html"), 120m, true));

        var service = Get<IStockCheckService>();
        var alert = Assert.Single(await service.RunCycleAsync(CancellationToken.None));
        await service.RunCycleAsync(CancellationToken.None);

        Assert.Equal("set:pkm-me02|half-display|", alert.ProductKey);
        Assert.Equal(1, _pages.Requests);
    }

    [Fact]
    public async Task CutTitle_WhosePageDoesNotAnswer_NeverAlerts()
    {
        await SetUpAsync(1, Wish("box", 125m, "booster-display", "half-display"));
        _pages.Html = static _ => null;
        _stores.Answer = static (store, _) => Results(new StoreListing(store, "Pokemon ME Phantasmal...", new Uri("https://s1.example/20074-18-boosters-196214126213.html"), 120m, true));

        Assert.Empty(await Get<IStockCheckService>().RunCycleAsync(CancellationToken.None));
    }

    [Fact]
    public async Task ChangedRules_AreNoNews()
    {
        await SetUpAsync(1, Wish("etb", 100m, "etb"));
        var titles = new List<string> { "Pitch Black Elite Trainer Box" };
        _stores.Answer = (store, _) => Results([.. titles.Select((title, index) => new StoreListing(store, title, new Uri($"https://s1.example/{index}"), 70m, true))]);
        var service = Get<IStockCheckService>();
        Assert.Single(await service.RunCycleAsync(CancellationToken.None));

        File.Delete(Path.Combine(_directory, "alert-rules.json"));   // as if the last check had been made by an earlier version
        titles.Add("Chaos Rising Elite Trainer Box");
        Assert.Empty(await service.RunCycleAsync(CancellationToken.None));

        titles.Add("Perfect Order Elite Trainer Box");
        Assert.Equal("set:pkm-me03|etb|", Assert.Single(await service.RunCycleAsync(CancellationToken.None)).ProductKey);
    }

    [Fact]
    public async Task ChangedRules_WithMorePagesThanACheckReads_StayQuietUntilTheLastOne()
    {
        static string Name(int index) => $"{(char)('a' + (index / 26))}{(char)('a' + (index % 26))}dino";
        await SetUpAsync(1, Wish("tin", 100m, "tin"));
        var listings = new List<StoreListing> { new("S1", "Pokémon Mega Zygarde ex Tin", new Uri("https://s1.example/first"), 30m, true) };
        _stores.Answer = (_, _) => Results([.. listings]);
        _pages.Html = static url => $"<h1>Pokemon Mega {url.Segments[^1].Replace('-', ' ')}</h1>";
        var service = Get<IStockCheckService>();
        Assert.Single(await service.RunCycleAsync(CancellationToken.None));

        File.Delete(Path.Combine(_directory, "alert-rules.json"));
        listings.AddRange(Enumerable.Range(0, 50).Select(static index => new StoreListing("S1", "Pokemon Mega...", new Uri($"https://s1.example/{Name(index)}-ex-tin"), 30m, true)));
        Assert.Empty(await service.RunCycleAsync(CancellationToken.None));   // reads 40 pages
        Assert.Empty(await service.RunCycleAsync(CancellationToken.None));   // reads the other 10
        Assert.Equal(50, _pages.Requests);

        listings.Add(new StoreListing("S1", "Pokémon Mega Greninja ex Tin", new Uri("https://s1.example/new"), 30m, true));
        Assert.Single(await service.RunCycleAsync(CancellationToken.None));
    }

    [Fact]
    public async Task StoreThatRefuses_IsAskedTwice_AndThenLeftAlone()
    {
        await SetUpAsync(1, Wish("etb", 100m, "etb"), Wish("box", 300m, "booster-display"), Wish("bundle", 50m, "booster-bundle"), Wish("tin", 50m, "tin"));
        _stores.Answer = static (_, _) => throw new HttpRequestException("refused", null, (HttpStatusCode)468);

        await Get<IStockCheckService>().RunCycleAsync(CancellationToken.None);
        await Get<IStockCheckService>().RunCycleAsync(CancellationToken.None);

        Assert.Equal(2, _stores.Requests);
        Assert.NotNull(Get<StoreRefusals>().WaitUntil("S1"));
    }

    [Fact]
    public async Task FailedChannel_KeepsTheAlertForLater()
    {
        await SetUpAsync(1, Wish("etb", 100m, "etb"));
        _stores.Answer = static (store, _) => Results(new StoreListing(store, "Pitch Black Elite Trainer Box", new Uri("https://s1.example/etb"), 74m, true));
        _channel.Fails = true;

        Assert.Single(await Get<IStockCheckService>().RunCycleAsync(CancellationToken.None));
        Assert.Equal(0, await Get<IOutboxService>().DeliverAsync(CancellationToken.None));

        Assert.Contains("Pitch Black Elite Trainer Box", await File.ReadAllTextAsync(Path.Combine(_directory, "outbox.json")));
        Assert.Contains(Get<BotActivity>().Snapshot(false).Events!, static item => item.Message.Contains("tried again"));
    }

    private static Task<IReadOnlyList<StoreListing>> Results(params StoreListing[] listings) => System.Threading.Tasks.Task.FromResult<IReadOnlyList<StoreListing>>(listings);

    /// <summary>Product pages: always the same one, or a refusal.</summary>
    private sealed class FakePages : HttpMessageHandler, IHttpClientFactory
    {
        public Func<Uri, string?> Html { get; set; } = static _ => "<title>18 boosters</title><h1>Pokemon ME Phantasmal Flames (18) Booster Box</h1>";

        public int Requests { get; private set; }

        public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            return System.Threading.Tasks.Task.FromResult(Html(request.RequestUri!) is { } html
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(html) }
                : new HttpResponseMessage(HttpStatusCode.Forbidden));
        }
    }

    private sealed class FakeStores : IStoreAdapterResolver, IStoreAdapter
    {
        private readonly ConcurrentDictionary<string, int> _running = new();
        private readonly Lock _lock = new();
        private int _now;

        public Func<string, string, Task<IReadOnlyList<StoreListing>>> Answer { get; set; } = static (_, _) => Results();

        public int Requests { get; private set; }

        public int MostAtOnce { get; private set; }

        public int MostAtOnceInAStore { get; private set; }

        public StorePlatform Platform => StorePlatform.Shopify;

        public IStoreAdapter Resolve(Store store) => this;

        public async Task<IReadOnlyList<StoreListing>> SearchAsync(Store store, string query, CancellationToken cancellationToken)
        {
            lock (_lock)
            {
                Requests++;
                MostAtOnce = Math.Max(MostAtOnce, ++_now);
                MostAtOnceInAStore = Math.Max(MostAtOnceInAStore, _running.AddOrUpdate(store.Name, 1, static (_, count) => count + 1));
            }

            try
            {
                return await Answer(store.Name, query);
            }
            finally
            {
                lock (_lock)
                {
                    _now--;
                    _running[store.Name]--;
                }
            }
        }
    }

    private sealed class FakeChannel : INotifier
    {
        public bool Fails { get; set; }

        public List<StockAlert> Sent { get; } = [];

        public NotificationChannel? Channel => NotificationChannel.Telegram;

        public bool IsEnabled => true;

        public Task SendAsync(IReadOnlyList<StockAlert> alerts, CancellationToken cancellationToken)
        {
            if (Fails)
            {
                throw new HttpRequestException("no answer");
            }

            Sent.AddRange(alerts);
            return System.Threading.Tasks.Task.CompletedTask;
        }

        public Task SendNoticeAsync(string subject, string text, CancellationToken cancellationToken) => System.Threading.Tasks.Task.CompletedTask;
    }
}
