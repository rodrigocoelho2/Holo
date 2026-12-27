namespace TcgStockBot.Sdk.Models;

/// <summary>Mirror of the WebApi PriceTargetDTO.</summary>
public sealed class PriceTargetDTO
{
    public string ProductKey { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public DateTimeOffset SetAt { get; set; }
}

/// <summary>Mirror of the WebApi PriceTargetSaveRequest.</summary>
public sealed class PriceTargetSaveRequest
{
    public string ProductKey { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public decimal? Price { get; set; }
}
