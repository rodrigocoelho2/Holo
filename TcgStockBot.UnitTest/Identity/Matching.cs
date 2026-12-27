using TcgStockBot.Library.Enums;
using TcgStockBot.WebApi.Features.Lessons.Services;
using TcgStockBot.WebApi.Features.Msrps.Services;
using TcgStockBot.WebApi.Features.Sets.Services;
using TcgStockBot.WebApi.Features.StockTasks.Models.Entities;
using TcgStockBot.WebApi.Features.StockTasks.Services;
using TcgStockBot.WebApi.Features.Stores.Services.Adapters;

namespace TcgStockBot.UnitTest.Identity;

/// <summary>The outcome of one listing for one task, with no lessons.</summary>
internal static class Matching
{
    public static MatchOutcome Evaluate(StockTask task, StoreListing listing, UnmarkedLanguagePolicy unmarkedLanguage, MsrpLookup? msrp = null, SetLookup? sets = null) =>
        new ProductMatcher(sets ?? SetLookup.Empty, msrp ?? MsrpLookup.Empty, LessonBook.Empty, LocalSetNamePolicy.Ask).Evaluate(task, listing, unmarkedLanguage).Outcome;
}
