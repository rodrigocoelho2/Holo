namespace TcgStockBot.WebApi.Features.Stores.Models.Entities;

/// <summary>
/// The full title of a product whose store cuts it short in the search results (page-titles.json).
/// </summary>
public sealed class PageTitle
{
    /// <summary>Gets or sets the title as the search results show it ("Pokemon ME Phantasmal...").</summary>
    public string Cut { get; set; } = string.Empty;

    /// <summary>Gets or sets the title of the page; empty when the page didn't have it.</summary>
    public string Full { get; set; } = string.Empty;

    /// <summary>Gets or sets when the page was read.</summary>
    public DateTimeOffset ReadAt { get; set; }
}
