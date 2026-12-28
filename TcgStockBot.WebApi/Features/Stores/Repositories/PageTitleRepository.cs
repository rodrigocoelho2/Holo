using TcgStockBot.WebApi.Extensions.Data;
using TcgStockBot.WebApi.Features.Stores.Models.Entities;

namespace TcgStockBot.WebApi.Features.Stores.Repositories;

/// <summary>
/// Data access for the full titles read on product pages.
/// </summary>
internal interface IPageTitleRepository
{
    /// <summary>Gets what is known of a product page.</summary>
    /// <param name="url">The product page.</param>
    /// <returns>What was read, or null when it was never read.</returns>
    Task<PageTitle?> GetAsync(string url);

    /// <summary>Keeps what was read on a product page.</summary>
    /// <param name="url">The product page.</param>
    /// <param name="title">What was read.</param>
    /// <returns>The task.</returns>
    Task SaveAsync(string url, PageTitle title);
}

/// <summary>
/// <see cref="IPageTitleRepository"/> over page-titles.json, kept in memory: every cut title of every check asks for it.
/// </summary>
/// <param name="dataContext">Data files.</param>
internal sealed class PageTitleRepository(BotDataContext dataContext) : RepositoryBase(dataContext), IPageTitleRepository
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private Dictionary<string, PageTitle>? _titles;

    /// <inheritdoc />
    public async Task<PageTitle?> GetAsync(string url)
    {
        await _lock.WaitAsync();
        try
        {
            return (await LoadAsync()).GetValueOrDefault(url);
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <inheritdoc />
    public async Task SaveAsync(string url, PageTitle title)
    {
        await _lock.WaitAsync();
        try
        {
            var titles = await LoadAsync();
            titles[url] = title;
            await JsonFile.WriteAsync(DataContext.PageTitlesPath, titles, CancellationToken.None);
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task<Dictionary<string, PageTitle>> LoadAsync() =>
        _titles ??= await JsonFile.ReadAsync<Dictionary<string, PageTitle>>(DataContext.PageTitlesPath, CancellationToken.None) ?? [];
}
