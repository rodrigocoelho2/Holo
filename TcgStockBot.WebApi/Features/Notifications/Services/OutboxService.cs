using TcgStockBot.WebApi.Features.Alerts.Models;
using TcgStockBot.WebApi.Features.Monitors.Services;
using TcgStockBot.WebApi.Features.Notifications.Models.Entities;
using TcgStockBot.WebApi.Features.Notifications.Repositories;

namespace TcgStockBot.WebApi.Features.Notifications.Services;

/// <summary>
/// Delivers the alerts, and tries again the ones a channel refused: an alert is written down before it is sent, so neither
/// a failed channel nor a restart loses it.
/// </summary>
internal interface IOutboxService
{
    /// <summary>
    /// Writes alerts down for every channel that is on.
    /// </summary>
    /// <param name="alerts">The alerts.</param>
    /// <param name="cancellationToken">Stops when the app shuts down.</param>
    /// <returns>The task.</returns>
    Task AddAsync(IReadOnlyList<StockAlert> alerts, CancellationToken cancellationToken);

    /// <summary>
    /// Sends what is due, in one message per channel.
    /// </summary>
    /// <param name="cancellationToken">Stops when the app shuts down.</param>
    /// <returns>How many alerts were delivered.</returns>
    Task<int> DeliverAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Default <see cref="IOutboxService"/>.
/// </summary>
/// <param name="outboxRepository">What is still to be delivered.</param>
/// <param name="notificationService">The channels.</param>
/// <param name="activity">Dashboard activity record.</param>
/// <param name="timeProvider">Clock.</param>
internal sealed class OutboxService(
    IOutboxRepository outboxRepository,
    INotificationService notificationService,
    BotActivity activity,
    TimeProvider timeProvider) : IOutboxService
{
    /// <summary>After this an alert is old news: the offer has probably changed.</summary>
    internal static readonly TimeSpan GiveUpAfter = TimeSpan.FromHours(12);

    /// <summary>The wait after each failure; the last one repeats.</summary>
    private static readonly TimeSpan[] Waits =
        [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(30), TimeSpan.FromHours(1)];

    /// <inheritdoc />
    public async Task AddAsync(IReadOnlyList<StockAlert> alerts, CancellationToken cancellationToken)
    {
        await notificationService.LogAsync(alerts, cancellationToken);
        var channels = notificationService.Channels;
        if (alerts.Count == 0 || channels.Count == 0)
        {
            return;
        }

        var now = timeProvider.GetUtcNow();
        await outboxRepository.WriteAsync(deliveries => deliveries.AddRange(channels.SelectMany(channel => alerts.Select(alert => new Delivery
        {
            Id = Guid.NewGuid().ToString("N"),
            Channel = channel,
            Alert = alert,
            CreatedAt = now,
            NextAt = now,
        }))));
    }

    /// <inheritdoc />
    public async Task<int> DeliverAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var due = (await outboxRepository.ListAsync()).Where(delivery => delivery.NextAt <= now).ToList();
        var delivered = 0;

        foreach (var channel in due.GroupBy(static delivery => delivery.Channel))
        {
            var ids = channel.Select(static delivery => delivery.Id).ToHashSet();
            var failure = await notificationService.SendAsync(channel.Key, OnePerProduct(channel.Select(static delivery => delivery.Alert)), cancellationToken);
            if (failure is null)
            {
                delivered += ids.Count;
                await outboxRepository.WriteAsync(deliveries => deliveries.RemoveAll(delivery => ids.Contains(delivery.Id)));
                continue;
            }

            var failedAt = timeProvider.GetUtcNow();
            var givenUp = 0;
            await outboxRepository.WriteAsync(deliveries =>
            {
                givenUp = deliveries.RemoveAll(delivery => ids.Contains(delivery.Id) && failedAt - delivery.CreatedAt >= GiveUpAfter);
                foreach (var delivery in deliveries.Where(delivery => ids.Contains(delivery.Id)))
                {
                    delivery.Attempts++;
                    delivery.NextAt = failedAt + Waits[Math.Min(delivery.Attempts, Waits.Length) - 1];
                }
            });

            activity.Log("error", givenUp == ids.Count
                ? $"{failure} Gave up on {givenUp} alert(s); they are in the Alerts page."
                : $"{failure} {ids.Count - givenUp} alert(s) will be tried again.");
        }

        return delivered;
    }

    /// <summary>Of a product that several stores had while the message waited, only the cheapest offer is sent.</summary>
    private static List<StockAlert> OnePerProduct(IEnumerable<StockAlert> alerts) =>
        [.. alerts.GroupBy(static alert => alert.ProductKey ?? alert.Key).Select(static product => product.MinBy(static alert => alert.Total ?? decimal.MaxValue)!)];
}
