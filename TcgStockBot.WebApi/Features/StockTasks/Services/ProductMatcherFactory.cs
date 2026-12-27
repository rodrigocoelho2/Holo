using TcgStockBot.WebApi.Features.Lessons.Services;
using TcgStockBot.WebApi.Features.Msrps.Services;
using TcgStockBot.WebApi.Features.PriceHistories.Services;
using TcgStockBot.WebApi.Features.Sets.Services;
using TcgStockBot.WebApi.Features.Settings.Repositories;
using TcgStockBot.WebApi.Features.StockTasks.Repositories;

namespace TcgStockBot.WebApi.Features.StockTasks.Services;

/// <summary>
/// Builds the matcher with what the app knows now: sets, MSRPs, usual prices, lessons and settings.
/// </summary>
internal interface IProductMatcherFactory
{
    /// <summary>
    /// Builds a matcher. It doesn't change afterwards: build one per cycle, list or search.
    /// </summary>
    /// <returns>The matcher.</returns>
    Task<ProductMatcher> CreateAsync();
}

/// <summary>
/// Default <see cref="IProductMatcherFactory"/>. The usual prices are kept for a while: they need the whole price history.
/// </summary>
/// <param name="setService">The sets.</param>
/// <param name="msrpService">The MSRPs.</param>
/// <param name="lessonService">The lessons.</param>
/// <param name="settingRepository">The settings.</param>
/// <param name="priceHistoryService">The price histories.</param>
/// <param name="stockTaskRepository">The tasks.</param>
/// <param name="timeProvider">Clock.</param>
internal sealed class ProductMatcherFactory(
    ISetService setService,
    IMsrpService msrpService,
    ILessonService lessonService,
    ISettingRepository settingRepository,
    IPriceHistoryService priceHistoryService,
    IStockTaskRepository stockTaskRepository,
    TimeProvider timeProvider) : IProductMatcherFactory
{
    private static readonly TimeSpan UsualPricesLast = TimeSpan.FromMinutes(15);

    private readonly SemaphoreSlim _lock = new(1, 1);
    private Dictionary<string, decimal>? _usualPrices;
    private DateTimeOffset _usualPricesAt;

    /// <inheritdoc />
    public async Task<ProductMatcher> CreateAsync()
    {
        var sets = await setService.LookupAsync();
        var msrp = await msrpService.LookupAsync();
        var lessons = await lessonService.BookAsync();
        var localSetNames = (await settingRepository.GetAsync()).LocalSetNames;
        var usualPrices = await UsualPricesAsync(new ProductMatcher(sets, msrp, lessons, localSetNames));
        return new ProductMatcher(sets, msrp, lessons, localSetNames, usualPrices);
    }

    private async Task<Dictionary<string, decimal>> UsualPricesAsync(ProductMatcher matcher)
    {
        await _lock.WaitAsync();
        try
        {
            var now = timeProvider.GetUtcNow();
            if (_usualPrices is null || now - _usualPricesAt > UsualPricesLast)
            {
                var tasks = (await stockTaskRepository.ListAsync()).ToDictionary(static task => task.Id, StringComparer.OrdinalIgnoreCase);
                _usualPrices = UsualPrices.Find((await priceHistoryService.SnapshotAsync()).Values, tasks, matcher, now);
                _usualPricesAt = now;
            }

            return _usualPrices;
        }
        finally
        {
            _lock.Release();
        }
    }
}
