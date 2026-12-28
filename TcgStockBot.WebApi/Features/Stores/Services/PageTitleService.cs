using AngleSharp.Html.Parser;
using TcgStockBot.Library.Identity;
using TcgStockBot.WebApi.Features.Stores.Models.Entities;
using TcgStockBot.WebApi.Features.Stores.Repositories;
using TcgStockBot.WebApi.Features.Stores.Services.Adapters;

namespace TcgStockBot.WebApi.Features.Stores.Services;

/// <summary>
/// Completes the titles that a store cuts short in its search results, from the product page.
/// </summary>
internal interface IPageTitleService
{
    /// <summary>
    /// The listing with its full title, when the page was read before.
    /// </summary>
    /// <param name="listing">The listing.</param>
    /// <returns>The listing, unchanged when nothing better is known, and whether reading its page now could help.</returns>
    Task<(StoreListing Listing, bool WorthReading)> KnownAsync(StoreListing listing);

    /// <summary>
    /// Reads the product page and remembers its title. The caller keeps the pause between requests to the store.
    /// </summary>
    /// <param name="listing">The listing.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The listing with its full title, or unchanged when the page doesn't have one.</returns>
    Task<StoreListing> ReadAsync(StoreListing listing, CancellationToken cancellationToken);
}

/// <summary>
/// Default <see cref="IPageTitleService"/>.
/// </summary>
/// <param name="repository">What was read before.</param>
/// <param name="httpClientFactory">Creates the store HttpClient.</param>
/// <param name="timeProvider">Clock.</param>
internal sealed class PageTitleService(IPageTitleRepository repository, IHttpClientFactory httpClientFactory, TimeProvider timeProvider) : IPageTitleService
{
    /// <summary>A page without a usable title is read again after this long.</summary>
    private static readonly TimeSpan TryAgainAfter = TimeSpan.FromDays(7);

    /// <inheritdoc />
    public async Task<(StoreListing Listing, bool WorthReading)> KnownAsync(StoreListing listing)
    {
        if (!IsCut(listing.Title))
        {
            return (listing, false);
        }

        var known = await repository.GetAsync(listing.Url.AbsoluteUri);
        if (known is null || known.Cut != listing.Title)
        {
            return (listing, true);
        }

        return known.Full.Length > 0
            ? (listing with { Title = known.Full }, false)
            : (listing, timeProvider.GetUtcNow() - known.ReadAt > TryAgainAfter);
    }

    /// <inheritdoc />
    public async Task<StoreListing> ReadAsync(StoreListing listing, CancellationToken cancellationToken)
    {
        using var response = await httpClientFactory.CreateClient(StoreHttpClient.Name).GetAsync(listing.Url, cancellationToken);
        response.EnsureSuccessStatusCode();
        var full = FullTitle(await response.Content.ReadAsStringAsync(cancellationToken), listing.Title);

        await repository.SaveAsync(listing.Url.AbsoluteUri, new PageTitle { Cut = listing.Title, Full = full ?? string.Empty, ReadAt = timeProvider.GetUtcNow() });
        return full is null ? listing : listing with { Title = full };
    }

    /// <summary>Whether a store cut a title short.</summary>
    /// <param name="title">The title.</param>
    /// <returns>True for "Pokemon ME Phantasmal...".</returns>
    internal static bool IsCut(string title) => title.TrimEnd() is var trimmed && (trimmed.EndsWith("...", StringComparison.Ordinal) || trimmed.EndsWith('…'));

    /// <summary>
    /// The title of a product page: the heading, else what the page says to search engines. Only a text that starts like the
    /// cut title and says more is accepted ("18 boosters" is no title for "Pokemon ME Phantasmal...").
    /// </summary>
    /// <param name="html">The page.</param>
    /// <param name="cut">The title in the search results.</param>
    /// <returns>The title, or null.</returns>
    internal static string? FullTitle(string html, string cut)
    {
        var document = new HtmlParser().ParseDocument(html);
        var start = ProductIdentifier.Normalize(cut);
        return document.QuerySelectorAll("h1").Select(static heading => heading.TextContent)
            .Append(document.QuerySelector("meta[property='og:title']")?.GetAttribute("content") ?? string.Empty)
            .Append(document.Title ?? string.Empty)
            .Select(static text => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)))
            .FirstOrDefault(text => !IsCut(text) && ProductIdentifier.Normalize(text) is var words && words.Length > start.Length && words.StartsWith(start, StringComparison.Ordinal));
    }
}
