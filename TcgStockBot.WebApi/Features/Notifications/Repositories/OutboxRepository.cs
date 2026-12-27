using TcgStockBot.WebApi.Extensions.Data;
using TcgStockBot.WebApi.Features.Notifications.Models.Entities;

namespace TcgStockBot.WebApi.Features.Notifications.Repositories;

/// <summary>
/// Data access for the alerts still to be delivered.
/// </summary>
internal interface IOutboxRepository
{
    /// <summary>Lists what is still to be delivered, oldest first.</summary>
    /// <returns>The deliveries.</returns>
    Task<List<Delivery>> ListAsync();

    /// <summary>Changes the outbox, one change at a time.</summary>
    /// <param name="change">Receives a copy of the list and changes it.</param>
    /// <returns>The task.</returns>
    Task WriteAsync(Action<List<Delivery>> change);
}

/// <summary>
/// <see cref="IOutboxRepository"/> over outbox.json, kept in memory: it is looked at every few seconds.
/// </summary>
/// <param name="dataContext">Data files.</param>
internal sealed class OutboxRepository(BotDataContext dataContext) : RepositoryBase(dataContext), IOutboxRepository
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private List<Delivery>? _deliveries;

    /// <inheritdoc />
    public async Task<List<Delivery>> ListAsync()
    {
        await _lock.WaitAsync();
        try
        {
            return [.. await LoadAsync()];
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <inheritdoc />
    public async Task WriteAsync(Action<List<Delivery>> change)
    {
        await _lock.WaitAsync();
        try
        {
            var deliveries = JsonFile.Clone(await LoadAsync());
            change(deliveries);
            await JsonFile.WriteAsync(DataContext.OutboxPath, deliveries, CancellationToken.None);
            _deliveries = deliveries;
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task<List<Delivery>> LoadAsync() =>
        _deliveries ??= await JsonFile.ReadAsync<List<Delivery>>(DataContext.OutboxPath, CancellationToken.None) ?? [];
}
