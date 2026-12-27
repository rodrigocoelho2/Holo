using TcgStockBot.WebApi.Features.Monitors.Models.DTOs;
using TcgStockBot.WebApi.Features.Monitors.Services;

namespace TcgStockBot.UnitTest.Monitors;

/// <summary>
/// The dashboard asks every few seconds: it gets only what changed since the version it has.
/// </summary>
public sealed class BotActivityTests
{
    private static SearchReportDTO Report(string store) => new() { StoreName = store, StockTaskId = "etb", Succeeded = true };

    [Fact]
    public void Snapshot_SinceAVersion_HasOnlyWhatChanged()
    {
        var activity = new BotActivity(TimeProvider.System);
        activity.SearchCompleted(Report("A"));
        activity.SearchCompleted(Report("B"));
        activity.Log("info", "hello");

        var all = activity.Snapshot(false);
        Assert.False(all.IsPartial);
        Assert.Equal(2, all.Searches.Count);
        Assert.Single(all.Events!);

        var nothing = activity.Snapshot(false, all.Version);
        Assert.True(nothing.IsPartial);
        Assert.Empty(nothing.Searches);
        Assert.Null(nothing.Events);

        activity.SearchCompleted(Report("B"));
        var changed = activity.Snapshot(false, all.Version);
        Assert.Equal("B", Assert.Single(changed.Searches).StoreName);
        Assert.Null(changed.Events);
    }

    [Theory]
    [InlineData(5L)]                  // from before a restart
    [InlineData(long.MaxValue)]
    public void Snapshot_SinceAnUnknownVersion_HasEverything(long since)
    {
        var activity = new BotActivity(TimeProvider.System);
        activity.SearchCompleted(Report("A"));

        var state = activity.Snapshot(false, since);
        Assert.False(state.IsPartial);
        Assert.Single(state.Searches);
    }
}
