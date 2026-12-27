using TcgStockBot.WebApi.Features.Lessons.Services;
using TcgStockBot.WebApi.Features.Msrps.Services;
using TcgStockBot.WebApi.Features.Sets.Services;
using TcgStockBot.WebApi.Features.Settings.Repositories;

namespace TcgStockBot.WebApi.Features.StockTasks.Services;

/// <summary>
/// Builds the matcher with what the app knows now: sets, MSRPs, lessons and settings.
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
/// Default <see cref="IProductMatcherFactory"/>.
/// </summary>
/// <param name="setService">The sets.</param>
/// <param name="msrpService">The MSRPs.</param>
/// <param name="lessonService">The lessons.</param>
/// <param name="settingRepository">The settings.</param>
internal sealed class ProductMatcherFactory(
    ISetService setService,
    IMsrpService msrpService,
    ILessonService lessonService,
    ISettingRepository settingRepository) : IProductMatcherFactory
{
    /// <inheritdoc />
    public async Task<ProductMatcher> CreateAsync() => new(
        await setService.LookupAsync(),
        await msrpService.LookupAsync(),
        await lessonService.BookAsync(),
        (await settingRepository.GetAsync()).LocalSetNames);
}
