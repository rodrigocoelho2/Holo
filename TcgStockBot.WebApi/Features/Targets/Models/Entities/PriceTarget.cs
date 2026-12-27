namespace TcgStockBot.WebApi.Features.Targets.Models.Entities;

/// <summary>
/// "Tell me at €X": the price the owner waits for on one product (targets.json).
/// </summary>
public sealed class PriceTarget
{
    /// <summary>Gets or sets the product (the key of the catalogue).</summary>
    public string ProductKey { get; set; } = string.Empty;

    /// <summary>Gets or sets the name of the product when it was set.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Gets or sets the price, in euros.</summary>
    public decimal Price { get; set; }

    /// <summary>Gets or sets when it was set.</summary>
    public DateTimeOffset SetAt { get; set; }

    /// <summary>Gets or sets when it was removed; null while it counts.</summary>
    public DateTimeOffset? RemovedAt { get; set; }
}
