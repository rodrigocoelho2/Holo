using TcgStockBot.Library.Enums;
using TcgStockBot.Library.Services;
using TcgStockBot.WebApi.Features.Alerts.Models;
using TcgStockBot.WebApi.Features.Notifications.Models.DTOs;

namespace TcgStockBot.WebApi.Features.Notifications.Services;

/// <summary>
/// Business logic for delivering alerts.
/// </summary>
internal interface INotificationService
{
    /// <summary>
    /// Gets the state of each channel (no secrets).
    /// </summary>
    /// <returns>The channel states.</returns>
    Task<ServiceApiResponse<NotificationDTO>> GetAsync();

    /// <summary>
    /// Sends a sample alert through one channel.
    /// </summary>
    /// <param name="item">The channel to test.</param>
    /// <returns>Success, or the reason it failed.</returns>
    Task<ServiceApiResponse<string>> TestAsync(NotificationTestRequest item);

    /// <summary>Gets the channels that are on.</summary>
    IReadOnlyList<NotificationChannel> Channels { get; }

    /// <summary>
    /// Writes alerts to the log.
    /// </summary>
    /// <param name="alerts">The alerts.</param>
    /// <param name="cancellationToken">Stops when the app shuts down.</param>
    /// <returns>The task.</returns>
    Task LogAsync(IReadOnlyList<StockAlert> alerts, CancellationToken cancellationToken);

    /// <summary>
    /// Sends alerts by one channel.
    /// </summary>
    /// <param name="channel">The channel.</param>
    /// <param name="alerts">The alerts.</param>
    /// <param name="cancellationToken">Stops when the app shuts down.</param>
    /// <returns>Why it failed, or null when it was sent (or the channel is off by now).</returns>
    Task<string?> SendAsync(NotificationChannel channel, IReadOnlyList<StockAlert> alerts, CancellationToken cancellationToken);

    /// <summary>
    /// Sends a short notice (not a stock alert) on every enabled channel.
    /// </summary>
    /// <param name="subject">The one-line subject.</param>
    /// <param name="text">The text.</param>
    /// <param name="cancellationToken">Cancels the sends.</param>
    /// <returns>A translated description of each channel that failed.</returns>
    Task<IReadOnlyList<string>> NotifyNoticeAsync(string subject, string text, CancellationToken cancellationToken);
}
