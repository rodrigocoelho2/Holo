namespace TcgStockBot.WebApi.Features.Notifications.Services;

/// <summary>
/// Sends the alerts as the stores answer. Looking every few seconds, instead of after each store, puts together in one
/// message what several stores found at the same time.
/// </summary>
/// <param name="outboxService">The outbox.</param>
/// <param name="timeProvider">Clock.</param>
/// <param name="logger">Logger.</param>
internal sealed class OutboxWorker(IOutboxService outboxService, TimeProvider timeProvider, ILogger<OutboxWorker> logger) : BackgroundService
{
    private static readonly TimeSpan Every = TimeSpan.FromSeconds(15);

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Every, timeProvider);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await outboxService.DeliverAsync(stoppingToken);
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Alert delivery crashed; trying again");
            }
        }
    }
}
