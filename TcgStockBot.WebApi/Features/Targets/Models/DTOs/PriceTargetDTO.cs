using TcgStockBot.WebApi.Features.Targets.Models.Entities;

namespace TcgStockBot.WebApi.Features.Targets.Models.DTOs;

/// <summary>
/// The price the owner waits for on one product.
/// </summary>
public sealed class PriceTargetDTO
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PriceTargetDTO"/> class.
    /// </summary>
    public PriceTargetDTO()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="PriceTargetDTO"/> class from a target.
    /// </summary>
    /// <param name="entity">The target.</param>
    public PriceTargetDTO(PriceTarget entity)
    {
        ProductKey = entity.ProductKey;
        Title = entity.Title;
        Price = entity.Price;
        SetAt = entity.SetAt;
    }

    /// <summary>Gets or sets the product (the key of the catalogue).</summary>
    public string ProductKey { get; set; } = string.Empty;

    /// <summary>Gets or sets the name of the product when it was set.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Gets or sets the price, in euros.</summary>
    public decimal Price { get; set; }

    /// <summary>Gets or sets when it was set.</summary>
    public DateTimeOffset SetAt { get; set; }
}

/// <summary>
/// Sets the price to wait for, or removes it.
/// </summary>
public sealed class PriceTargetSaveRequest
{
    /// <summary>Gets or sets the product (the key of the catalogue).</summary>
    public string ProductKey { get; set; } = string.Empty;

    /// <summary>Gets or sets the name of the product.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Gets or sets the price, in euros; null removes it.</summary>
    public decimal? Price { get; set; }
}
