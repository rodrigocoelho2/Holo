using TcgStockBot.WebApi.Extensions.Data;
using TcgStockBot.WebApi.Features.Sets.Models.Entities;

namespace TcgStockBot.WebApi.Features.Sets.Repositories;

/// <summary>
/// Data access for what the app learned from the stores.
/// </summary>
internal interface ILearnedSetRepository
{
    /// <summary>Reads everything learned.</summary>
    /// <returns>The learned data; empty at first.</returns>
    Task<LearnedData> GetAsync();

    /// <summary>Changes what was learned, one change at a time.</summary>
    /// <param name="change">Receives a copy and changes it.</param>
    /// <returns>The task.</returns>
    Task WriteAsync(Action<LearnedData> change);
}

/// <summary>
/// <see cref="ILearnedSetRepository"/> over learned-sets.json, kept in memory: it is read for every product list.
/// </summary>
/// <param name="dataContext">Data files.</param>
internal sealed class LearnedSetRepository(BotDataContext dataContext) : RepositoryBase(dataContext), ILearnedSetRepository
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private LearnedData? _data;

    /// <inheritdoc />
    public async Task<LearnedData> GetAsync()
    {
        await _lock.WaitAsync();
        try
        {
            return JsonFile.Clone(await LoadAsync());
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <inheritdoc />
    public async Task WriteAsync(Action<LearnedData> change)
    {
        await _lock.WaitAsync();
        try
        {
            var data = JsonFile.Clone(await LoadAsync());
            change(data);
            await JsonFile.WriteAsync(DataContext.LearnedSetsPath, data, CancellationToken.None);
            _data = data;
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task<LearnedData> LoadAsync() =>
        _data ??= await JsonFile.ReadAsync<LearnedData>(DataContext.LearnedSetsPath, CancellationToken.None) ?? new LearnedData();
}
