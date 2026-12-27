using TcgStockBot.Library.Enums;
using TcgStockBot.WebApi.Features.Alerts.Models;

namespace TcgStockBot.WebApi.Features.Notifications.Models.Entities;

/// <summary>
/// One alert still to be delivered by one channel (outbox.json). It leaves the file once delivered: the alert itself stays in
/// the history.
/// </summary>
public sealed class Delivery
{
    /// <summary>Gets or sets the identifier.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>Gets or sets the channel.</summary>
    public NotificationChannel Channel { get; set; }

    /// <summary>Gets or sets the alert.</summary>
    public StockAlert Alert { get; set; } = null!;

    /// <summary>Gets or sets when the alert happened.</summary>
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Gets or sets how many times it failed.</summary>
    public int Attempts { get; set; }

    /// <summary>Gets or sets when to try next.</summary>
    public DateTimeOffset NextAt { get; set; }
}
