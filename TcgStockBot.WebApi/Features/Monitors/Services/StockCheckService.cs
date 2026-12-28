using System.Collections.Concurrent;
using System.Diagnostics;
using TcgStockBot.Library.Enums;
using TcgStockBot.Library.Text;
using TcgStockBot.WebApi.Extensions.Globalization;
using TcgStockBot.WebApi.Features.Alerts.Models;
using TcgStockBot.WebApi.Features.Alerts.Services;
using TcgStockBot.WebApi.Features.Monitors.Models.DTOs;
using TcgStockBot.WebApi.Features.Notifications.Services;
using TcgStockBot.WebApi.Features.PriceHistories.Models.Entities;
using TcgStockBot.WebApi.Features.PriceHistories.Services;
using TcgStockBot.WebApi.Features.Sets.Services;
using TcgStockBot.WebApi.Features.Settings.Repositories;
using TcgStockBot.WebApi.Features.StockTasks.Models.Entities;
using TcgStockBot.WebApi.Features.StockTasks.Repositories;
using TcgStockBot.WebApi.Features.StockTasks.Services;
using TcgStockBot.WebApi.Features.Stores.Models.Entities;
using TcgStockBot.WebApi.Features.Stores.Repositories;
using TcgStockBot.WebApi.Features.Stores.Services;
using TcgStockBot.WebApi.Features.Stores.Services.Adapters;
using TcgStockBot.WebApi.Features.Targets.Services;

namespace TcgStockBot.WebApi.Features.Monitors.Services;

/// <summary>
/// One full pass: search every running task on each of its stores, then alert on new matches.
/// </summary>
internal interface IStockCheckService
{
    /// <summary>
    /// Runs one check cycle.
    /// </summary>
    /// <param name="cancellationToken">Stops the cycle when the app shuts down.</param>
    /// <returns>The new alerts sent.</returns>
    Task<IReadOnlyList<StockAlert>> RunCycleAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Default <see cref="IStockCheckService"/>.
/// </summary>
/// <param name="stockTaskRepository">Tasks.</param>
/// <param name="storeRepository">Stores.</param>
/// <param name="settingRepository">Settings (pause between requests).</param>
/// <param name="storeAdapterResolver">Platform adapters.</param>
/// <param name="alertService">New-alert selection and history.</param>
/// <param name="notificationService">Notices about the stores.</param>
/// <param name="outboxService">Alert delivery.</param>
/// <param name="targetService">The prices the owner waits for.</param>
/// <param name="storeRefusals">Stores that refuse the bot, left alone for a while.</param>
/// <param name="priceHistoryService">Price history of the relevant products.</param>
/// <param name="matcherFactory">Builds the matcher of the cycle.</param>
/// <param name="storeHealthService">Failed-cycle counting and automatic turn-off of stores.</param>
/// <param name="activity">Dashboard activity record.</param>
/// <param name="globalizationHelper">Translations.</param>
/// <param name="timeProvider">Clock.</param>
/// <param name="logger">Logger.</param>
/// <param name="setService">Learns new sets from the titles of the cycle.</param>
/// <param name="pageTitleService">Completes the titles a store cuts short.</param>
internal sealed class StockCheckService(
    IStockTaskRepository stockTaskRepository,
    IStoreRepository storeRepository,
    ISettingRepository settingRepository,
    IStoreAdapterResolver storeAdapterResolver,
    IAlertService alertService,
    INotificationService notificationService,
    IOutboxService outboxService,
    ITargetService targetService,
    StoreRefusals storeRefusals,
    IPriceHistoryService priceHistoryService,
    IProductMatcherFactory matcherFactory,
    IStoreHealthService storeHealthService,
    BotActivity activity,
    IGlobalizationHelper globalizationHelper,
    TimeProvider timeProvider,
    ILogger<StockCheckService> logger,
    ISetService setService,
    IPageTitleService pageTitleService) : IStockCheckService
{
    /// <summary>For this long after the owner says a listing in stock is right, it doesn't alert: they just saw it.</summary>
    private static readonly TimeSpan JustSeen = TimeSpan.FromHours(2);

    /// <summary>How many stores are searched at the same time.</summary>
    private const int StoresAtOnce = 6;

    /// <summary>How many product pages of one store a cycle may read to complete cut titles. Each page is read once.</summary>
    private const int PagesInACycle = 40;

    private int _cycleNumber;

    /// <inheritdoc />
    public async Task<IReadOnlyList<StockAlert>> RunCycleAsync(CancellationToken cancellationToken)
    {
        var cycleNumber = Interlocked.Increment(ref _cycleNumber);
        var tasks = await stockTaskRepository.ListAsync();
        var stores = await storeRepository.ListAsync();
        var settings = await settingRepository.GetAsync();

        var context = new CycleContext(
            cycleNumber,
            tasks,
            settings.DelayBetweenRequests,
            await priceHistoryService.LowestPricesAsync(),
            await matcherFactory.CreateAsync(),
            await targetService.PricesAsync());
        var checks = new ConcurrentBag<StoreCheck>();

        activity.CycleStarted();

        // Several stores at the same time, but one request at a time to each: stores on the same site share a lane. Stores
        // without integration are only a reference in the list: never searched.
        var lanes = stores.Where(static store => store.Enabled && store.Platform != StorePlatform.Manual).GroupBy(Lane, StringComparer.OrdinalIgnoreCase);
        await Parallel.ForEachAsync(lanes, new ParallelOptions { MaxDegreeOfParallelism = StoresAtOnce, CancellationToken = cancellationToken }, async (lane, token) =>
        {
            foreach (var store in lane)
            {
                checks.Add(await CheckStoreAsync(store, context, token));
            }
        });

        var observations = checks.SelectMany(static check => check.Observations).ToList();
        try
        {
            await priceHistoryService.RecordAsync(observations);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The history is a convenience: never let it stop the alerts.
            if (logger.IsEnabled(LogLevel.Warning))
                logger.LogWarning("Price history not saved: {Error}", exception.Message);
        }

        await RecordStoreHealthAsync(
            checks.Where(static check => check.Healthy is not null).ToDictionary(static check => check.StoreName, static check => check.Healthy!.Value, StringComparer.OrdinalIgnoreCase),
            checks.Where(static check => check.LastError is not null).ToDictionary(static check => check.StoreName, static check => check.LastError!, StringComparer.OrdinalIgnoreCase),
            settings.AutoDisableAfterFailures, cancellationToken);

        await LearnAsync(checks.SelectMany(static check => check.Titles).ToHashSet());

        var newAlerts = checks.SelectMany(static check => check.NewAlerts).ToList();
        var (searches, failed, matching) = (checks.Sum(static check => check.Searches), checks.Sum(static check => check.Failed), checks.Sum(static check => check.Matches));
        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation("Cycle done: {Searches} searches ok, {Failed} failed, {Matches} matching listings, {New} new alert(s)", searches - failed, failed, matching, newAlerts.Count);

        activity.CycleFinished(searches, failed, matching, newAlerts.Count);
        return newAlerts;
    }

    /// <summary>
    /// Searches every task of one store, one request at a time, and alerts on what is new as soon as the store is done.
    /// </summary>
    private async Task<StoreCheck> CheckStoreAsync(Store store, CycleContext context, CancellationToken cancellationToken)
    {
        var check = new StoreCheck(store.Name);
        if (storeRefusals.WaitUntil(store.Name) is not null)
        {
            return check;   // it refused the bot lately: left alone for now
        }

        // Rotate the order every cycle: when a domain's rate limit only lets a few requests through,
        // every task still gets its turn instead of the first ones always winning.
        var storeTasks = Rotate(context.Tasks.Where(task => RunsOn(task, store)).ToList(), context.CycleNumber);
        var matches = new List<StockAlert>();
        var completedSearches = new HashSet<string>();
        var quiet = new HashSet<string>();
        var refusals = 0;

        for (var index = 0; index < storeTasks.Count && refusals < StoreRefusals.EnoughInACycle; index++)
        {
            if (index > 0)
            {
                await Task.Delay(context.DelayBetweenRequests, timeProvider, cancellationToken);
            }

            var task = storeTasks[index];
            var report = await SearchAsync(store, task, context, check, cancellationToken);
            activity.SearchCompleted(report);
            check.Searches++;

            if (!report.Succeeded)
            {
                check.Failed++;
                refusals = report.Refused ? refusals + 1 : 0;
                if (report.CountsAgainstStore)
                {
                    check.Healthy ??= false;   // one search that worked keeps the store healthy
                    check.LastError = report.Error ?? string.Empty;
                }

                continue;
            }

            refusals = 0;
            check.Healthy = true;
            completedSearches.Add(StockAlert.SearchKey(store.Name, task.Id));
            check.Titles.UnionWith(report.Listings.Select(listing => (store.Name, listing.Title)));
            check.Observations.AddRange(report.Listings.Where(static listing => listing.Outcome.IsRelevant() && listing.Price is > 0)
                .Select(listing => new PriceObservation(store.Name, listing.Title, listing.Url, listing.ProductId, listing.Currency, listing.Price!.Value, listing.InStock, task.Id, listing.ImageUrl)));

            foreach (var listing in report.Listings)
            {
                var target = ReachedTarget(listing, context.Targets);
                if (!listing.Outcome.IsMatch() && target is null)
                {
                    continue;
                }

                var alert = new StockAlert(task.Id, task.Name,
                    new StoreListing(store.Name, listing.Title, new Uri(listing.Url), listing.Price, listing.InStock, listing.ProductId, listing.Currency, listing.Seller, listing.PreOrder, listing.ImageUrl),
                    LanguageToConfirm: listing.Outcome is MatchOutcome.MatchLanguageToConfirm or MatchOutcome.LanguageUnknown,
                    Msrp: listing.Msrp,
                    Shipping: store.ShippingFor(listing.Price),
                    ProductKey: listing.ProductKey,
                    Target: target);
                matches.Add(alert);
                if (timeProvider.GetUtcNow() - listing.ApprovedInStockAt < JustSeen)
                {
                    quiet.Add(alert.Key);
                }
            }
        }

        if (storeRefusals.Record(store.Name, refusedEverything: check.Healthy != true && refusals > 0) is { } until)
        {
            activity.Log("warn", $"{store.Name} refuses the bot: left alone until {TimeZoneInfo.ConvertTime(until, timeProvider.LocalTimeZone):HH:mm}");
        }

        check.Matches = matches.Count;
        var rulesChanged = await alertService.RulesChangedAsync(store.Name);
        check.NewAlerts = await AlertAsync(matches, completedSearches, quiet, rulesChanged, cancellationToken);

        // With pages still to read, some offers it already had only match in the next check: those are no news either.
        if (check.Healthy == true && check.PagesRead < PagesInACycle)
        {
            await alertService.RulesAppliedAsync(store.Name);
        }

        return check;
    }

    /// <summary>Selects the new alerts of a store, writes them down to be delivered and adds them to the history.</summary>
    private async Task<IReadOnlyList<StockAlert>> AlertAsync(List<StockAlert> matches, HashSet<string> completedSearches, HashSet<string> quiet, bool rulesChanged, CancellationToken cancellationToken)
    {
        var newAlerts = await alertService.SelectNewAlertsAsync(matches, completedSearches, quiet, alerts => outboxService.AddAsync(alerts, cancellationToken), rulesChanged);
        if (newAlerts.Count == 0)
        {
            return newAlerts;
        }

        await alertService.RecordAsync(newAlerts);
        foreach (var alert in newAlerts)
        {
            var headline = alert.IsPriceDrop ? $"PRICE DROP (€{alert.PreviousPrice:0.00} →)" : alert.Listing.PreOrder ? "PRE-ORDER" : "IN STOCK";
            activity.Log("alert", $"{headline}: {alert.Listing.Title} — {alert.Listing.StoreName} (€{alert.Listing.Price:0.00})"
                + (alert.LanguageToConfirm ? " · check the language" : string.Empty));
        }

        return newAlerts;
    }

    /// <summary>The price the owner waits for, when this offer is at or below it.</summary>
    private static decimal? ReachedTarget(ListingReportDTO listing, IReadOnlyDictionary<string, decimal> targets) =>
        listing.ProductKey is not null && listing.Outcome.IsRelevant() && listing.InStock && listing.Price is > 0 && listing.Currency == "EUR"
        && targets.TryGetValue(listing.ProductKey, out var target) && listing.Price <= target
            ? target
            : null;

    /// <summary>What a store shares its requests with: its site, or the provider of its data.</summary>
    private static string Lane(Store store) => store.Platform switch
    {
        StorePlatform.Shopify or StorePlatform.WooCommerce or StorePlatform.Html =>
            Uri.TryCreate(store.BaseUrl, UriKind.Absolute, out var address) ? address.Host.Replace("www.", string.Empty, StringComparison.OrdinalIgnoreCase) : store.Name,
        StorePlatform.Amazon => nameof(StorePlatform.Amazon),
        _ => "Awin",
    };

    /// <summary>
    /// Learns new sets from what the stores showed in this cycle and before (never blocks the cycle).
    /// </summary>
    private async Task LearnAsync(HashSet<(string Store, string Title)> titles)
    {
        try
        {
            var history = await priceHistoryService.SnapshotAsync();
            titles.UnionWith(history.Values.Select(static entry => (entry.StoreName, entry.Title)));
            foreach (var name in await setService.LearnAsync(titles))
            {
                activity.Log("info", $"New set learned from the stores: {name}");
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            if (logger.IsEnabled(LogLevel.Warning))
                logger.LogWarning("Learned sets not saved: {Error}", exception.Message);
        }
    }

    /// <summary>
    /// Counts failed cycles per store and turns off the ones that keep failing, with one notice (never blocks the cycle).
    /// </summary>
    private async Task RecordStoreHealthAsync(Dictionary<string, bool> outcomes, Dictionary<string, string> lastErrors, int disableAfterFailures, CancellationToken cancellationToken)
    {
        try
        {
            var turnedOff = await storeHealthService.RecordCycleAsync(outcomes, disableAfterFailures);
            if (turnedOff.Count == 0)
            {
                return;
            }

            var lines = new List<string>();
            foreach (var (name, failures) in turnedOff)
            {
                var line = await globalizationHelper.TranslateAsync(nameof(TranslationKeys.StoreAutoDisabledLine), name, failures, lastErrors.GetValueOrDefault(name, string.Empty));
                lines.Add(line);
                activity.Log("error", $"Store turned off automatically — {line}");
            }

            var subject = await globalizationHelper.TranslateAsync(nameof(TranslationKeys.StoresAutoDisabledSubject), string.Join(", ", turnedOff.Select(static store => store.Name)));
            foreach (var failure in await notificationService.NotifyNoticeAsync(subject, string.Join(Environment.NewLine, lines), cancellationToken))
            {
                activity.Log("error", failure);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            if (logger.IsEnabled(LogLevel.Warning))
                logger.LogWarning("Store health not saved: {Error}", exception.Message);
        }
    }

    private static List<StockTask> Rotate(List<StockTask> tasks, int offset) =>
        tasks.Count <= 1 ? tasks : [.. tasks.Skip(offset % tasks.Count), .. tasks.Take(offset % tasks.Count)];

    private static bool RunsOn(StockTask task, Store store) =>
        task.Enabled && (task.StoreNames.Count == 0 || task.StoreNames.Contains(store.Name, StringComparer.OrdinalIgnoreCase));

    /// <summary>
    /// Gives the listings their full titles: the ones already known, and the ones whose set or format only the product page
    /// tells. A store that doesn't answer is not asked again in this cycle: those listings stay to decide.
    /// </summary>
    private async Task<List<StoreListing>> CompleteTitlesAsync(IReadOnlyList<StoreListing> listings, Store store, StockTask task, CycleContext context, StoreCheck check, CancellationToken cancellationToken)
    {
        var completed = new List<StoreListing>(listings.Count);
        foreach (var listing in listings)
        {
            var (known, worthReading) = await pageTitleService.KnownAsync(listing);
            if (worthReading && check.PagesRead < PagesInACycle
                && context.Matcher.Evaluate(task, known, store.UnmarkedLanguage).Reasons.Any(static reason => reason.Code == MatchReasonCode.TitleCut))
            {
                check.PagesRead++;
                await Task.Delay(context.DelayBetweenRequests, timeProvider, cancellationToken);
                try
                {
                    known = await pageTitleService.ReadAsync(known, cancellationToken);
                }
                catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
                {
                    check.PagesRead = PagesInACycle;
                    if (logger.IsEnabled(LogLevel.Warning))
                        logger.LogWarning("Product page not read on {Store}: {Error}", store.Name, exception.Message);
                }
            }

            completed.Add(known);
        }

        return completed;
    }

    private async Task<SearchReportDTO> SearchAsync(Store store, StockTask task, CycleContext context, StoreCheck check, CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        var report = new SearchReportDTO { StoreName = store.Name, StockTaskId = task.Id };

        try
        {
            var found = await storeAdapterResolver.Resolve(store).SearchAsync(store, task.SearchQuery, cancellationToken);
            var listings = await CompleteTitlesAsync(found, store, task, context, check, cancellationToken);

            report.Succeeded = true;
            report.Listings = listings.Select(listing =>
            {
                var verdict = context.Matcher.Evaluate(task, listing, store.UnmarkedLanguage);
                return new ListingReportDTO
                {
                    PriceHistoryKey = PriceObservation.KeyFor(store.Name, listing.Url.AbsoluteUri),
                    Title = listing.Title,
                    Url = listing.Url.AbsoluteUri,
                    Price = listing.Price,
                    InStock = listing.InStock,
                    Language = verdict.Identity.Language,
                    Outcome = verdict.Outcome,
                    Reasons = verdict.Reasons,
                    SetId = verdict.Identity.Set?.SetId,
                    ProductKey = verdict.Outcome.IsRelevant() && ProductKeys.For(task, verdict.Identity, context.Matcher.Sets) is var key && ProductKeys.IsExact(key) ? key : null,
                    ApprovedInStockAt = verdict.Lesson is { Answer: LessonAnswer.Right, InStock: true } lesson ? lesson.At : null,
                    ProductId = listing.ProductId,
                    Currency = listing.Currency,
                    Seller = listing.Seller,
                    ImageUrl = listing.ImageUrl,
                    PreOrder = listing.PreOrder || PreOrderDetector.IsPreOrder(listing.Title),
                    Kind = verdict.Identity.Kind.Code,
                    KindLabel = verdict.Identity.Kind.Label,
                    Msrp = verdict.Price.Msrp?.Price,
                    PriceLimit = verdict.Price.Limit,
                };
            }).ToList();

            foreach (var listing in report.Listings)
            {
                var seen = context.LowestPrices.TryGetValue(listing.PriceHistoryKey, out var lowest) ? lowest : (decimal?)null;
                listing.LowestPrice = (seen, listing.Price) switch
                {
                    ({ } history, { } now) => Math.Min(history, now),
                    (null, { } now) => now,
                    ({ } history, null) => history,
                    _ => null,
                };
            }
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            if (logger.IsEnabled(LogLevel.Warning))
                logger.LogWarning("Search failed on {Store} for '{Query}': {Error}", store.Name, task.SearchQuery, exception.Message);

            report.Succeeded = false;
            report.Error = await StoreFailure.DescribeAsync(exception, globalizationHelper);
            report.CountsAgainstStore = StoreHealthService.IsStoreFailure(exception);
            report.Refused = StoreRefusals.IsRefusal(exception);
        }

        report.CheckedAt = timeProvider.GetUtcNow();
        report.DurationMs = stopwatch.ElapsedMilliseconds;
        return report;
    }

    /// <summary>What every store of a cycle shares.</summary>
    private sealed record CycleContext(
        int CycleNumber,
        List<StockTask> Tasks,
        TimeSpan DelayBetweenRequests,
        IReadOnlyDictionary<string, decimal> LowestPrices,
        ProductMatcher Matcher,
        IReadOnlyDictionary<string, decimal> Targets);

    /// <summary>What one store gave in a cycle.</summary>
    private sealed class StoreCheck(string storeName)
    {
        public string StoreName { get; } = storeName;

        public int Searches { get; set; }

        public int Failed { get; set; }

        public int Matches { get; set; }

        public int PagesRead { get; set; }

        /// <summary>Gets or sets whether the store answered; null when it was not asked, or the failure wasn't its own.</summary>
        public bool? Healthy { get; set; }

        public string? LastError { get; set; }

        public HashSet<(string Store, string Title)> Titles { get; } = [];

        public List<PriceObservation> Observations { get; } = [];

        public IReadOnlyList<StockAlert> NewAlerts { get; set; } = [];
    }
}
