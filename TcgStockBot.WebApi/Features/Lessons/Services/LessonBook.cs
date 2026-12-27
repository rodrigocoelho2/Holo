using TcgStockBot.Library.Enums;
using TcgStockBot.Library.Identity;
using TcgStockBot.WebApi.Features.Lessons.Models.Entities;
using TcgStockBot.WebApi.Features.PriceHistories.Models.Entities;

namespace TcgStockBot.WebApi.Features.Lessons.Services;

/// <summary>
/// The lessons that count, ready to be applied. A lesson about a listing wins over one about words, one for the task over
/// one for every task, and the newest over the older.
/// </summary>
internal sealed class LessonBook
{
    private readonly ILookup<string, Lesson> _byPage;
    private readonly ILookup<string, Lesson> _byTitle;
    private readonly List<(Lesson Lesson, string Words)> _byWords;

    /// <summary>
    /// Initializes a new instance of the <see cref="LessonBook"/> class.
    /// </summary>
    /// <param name="lessons">The lessons; the undone ones are left out.</param>
    public LessonBook(IEnumerable<Lesson> lessons)
    {
        var active = lessons.Where(static lesson => lesson.UndoneAt is null).OrderByDescending(static lesson => lesson.At).ToList();
        var listings = active.Where(static lesson => lesson.Scope == LessonScope.Listing).ToList();
        _byPage = listings.ToLookup(static lesson => PriceObservation.KeyFor(lesson.StoreName, lesson.Url));
        _byTitle = listings.Where(static lesson => IsWhole(lesson.Title)).ToLookup(static lesson => ProductIdentifier.Normalize(lesson.Title));
        _byWords = [.. active.Where(static lesson => lesson.Scope == LessonScope.Words)
            .Select(static lesson => (lesson, ProductIdentifier.Normalize(lesson.Words)))
            .Where(static item => item.Item2.Length > 0)];
    }

    /// <summary>Gets a book with no lessons.</summary>
    public static LessonBook Empty { get; } = new([]);

    /// <summary>
    /// The lesson about a listing.
    /// </summary>
    /// <param name="stockTaskId">The task that found it, or null when nobody in particular asks.</param>
    /// <param name="storeName">The store.</param>
    /// <param name="title">The title.</param>
    /// <param name="url">The product page.</param>
    /// <returns>The lesson that decides, or null.</returns>
    public Lesson? Find(string? stockTaskId, string storeName, string title, string url)
    {
        if (Best(_byPage[PriceObservation.KeyFor(storeName, url)], stockTaskId) is { } page)
        {
            return page;
        }

        var words = ProductIdentifier.Normalize(title);
        return (IsWhole(title) ? Best(_byTitle[words], stockTaskId) : null)
            ?? Best(_byWords.Where(item => $" {words} ".Contains($" {item.Words} ", StringComparison.Ordinal)).Select(static item => item.Lesson), stockTaskId);
    }

    private static Lesson? Best(IEnumerable<Lesson> lessons, string? stockTaskId) => lessons
        .Where(lesson => lesson.StockTaskId is null || lesson.StockTaskId.Equals(stockTaskId, StringComparison.OrdinalIgnoreCase))
        .MinBy(static lesson => lesson.StockTaskId is null ? 1 : 0);

    /// <summary>Two different products can be cut to the same title, so only whole titles are compared.</summary>
    private static bool IsWhole(string title) =>
        !title.TrimEnd().EndsWith("...", StringComparison.Ordinal) && !title.TrimEnd().EndsWith('…');
}
