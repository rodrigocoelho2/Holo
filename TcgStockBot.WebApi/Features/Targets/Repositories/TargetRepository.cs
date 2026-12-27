using TcgStockBot.WebApi.Extensions.Data;
using TcgStockBot.WebApi.Features.Targets.Models.Entities;

namespace TcgStockBot.WebApi.Features.Targets.Repositories;

/// <summary>
/// Data access for the prices to wait for.
/// </summary>
internal interface ITargetRepository
{
    /// <summary>Lists every target, removed ones included.</summary>
    /// <returns>The targets.</returns>
    Task<List<PriceTarget>> ListAsync();

    /// <summary>Changes the targets, one change at a time.</summary>
    /// <param name="change">Receives a copy of the list and changes it.</param>
    /// <returns>The task.</returns>
    Task WriteAsync(Action<List<PriceTarget>> change);
}

/// <summary>
/// <see cref="ITargetRepository"/> over targets.json.
/// </summary>
/// <param name="dataContext">Data files.</param>
internal sealed class TargetRepository(BotDataContext dataContext) : RepositoryBase(dataContext), ITargetRepository
{
    private readonly SemaphoreSlim _lock = new(1, 1);

    /// <inheritdoc />
    public async Task<List<PriceTarget>> ListAsync()
    {
        await _lock.WaitAsync();
        try
        {
            return await LoadAsync();
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <inheritdoc />
    public async Task WriteAsync(Action<List<PriceTarget>> change)
    {
        await _lock.WaitAsync();
        try
        {
            var targets = await LoadAsync();
            change(targets);
            await JsonFile.WriteAsync(DataContext.TargetsPath, targets, CancellationToken.None);
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task<List<PriceTarget>> LoadAsync() =>
        await JsonFile.ReadAsync<List<PriceTarget>>(DataContext.TargetsPath, CancellationToken.None) ?? [];
}
