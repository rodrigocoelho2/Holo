using TcgStockBot.WebApi.Features.Alerts.Models;
using TcgStockBot.WebApi.Features.Monitors.Models.DTOs;

namespace TcgStockBot.WebApi.Features.Monitors.Services;

/// <summary>
/// In-memory record of what the bot is doing, read by the dashboard. Thread-safe. Not persisted:
/// after a restart the feed starts empty and the first cycle fills the searches again.
/// </summary>
/// <param name="timeProvider">Clock.</param>
internal sealed class BotActivity(TimeProvider timeProvider)
{
    private const int MaxEvents = 300;
    private const int MaxCycles = 100;

    private readonly Lock _lock = new();
    private readonly Dictionary<string, (SearchReportDTO Report, long Version)> _searches = [];

    // Starts at the time of the start, so a version from before a restart is never taken for one of this run.
    private readonly long _firstVersion = timeProvider.GetUtcNow().ToUnixTimeMilliseconds();
    private long _version = timeProvider.GetUtcNow().ToUnixTimeMilliseconds() + 1;
    private long _eventsVersion;
    private readonly LinkedList<ActivityEventDTO> _events = new();
    private readonly LinkedList<CycleSummaryDTO> _cycles = new();
    private DateTimeOffset? _currentCycleStartedAt;
    private DateTimeOffset? _nextCheckAt;

    /// <summary>
    /// Marks the start of a cycle.
    /// </summary>
    public void CycleStarted()
    {
        lock (_lock)
        {
            _currentCycleStartedAt = timeProvider.GetUtcNow();
            _nextCheckAt = null;
        }

        Log("info", "Check started");
    }

    /// <summary>
    /// Marks the end of a cycle.
    /// </summary>
    /// <param name="searches">Searches run.</param>
    /// <param name="failed">Searches that failed.</param>
    /// <param name="matches">Matching listings.</param>
    /// <param name="newAlerts">New alerts sent.</param>
    public void CycleFinished(int searches, int failed, int matches, int newAlerts)
    {
        lock (_lock)
        {
            _cycles.AddFirst(new CycleSummaryDTO
            {
                StartedAt = _currentCycleStartedAt ?? timeProvider.GetUtcNow(),
                FinishedAt = timeProvider.GetUtcNow(),
                Searches = searches,
                Failed = failed,
                Matches = matches,
                NewAlerts = newAlerts,
            });

            if (_cycles.Count > MaxCycles)
            {
                _cycles.RemoveLast();
            }

            _currentCycleStartedAt = null;
        }

        Log(failed > 0 ? "warn" : "info",
            $"Check done: {searches - failed}/{searches} searches ok, {matches} in stock, {newAlerts} new alert(s)");
    }

    /// <summary>
    /// Records the latest search of a task on a store.
    /// </summary>
    /// <param name="report">The search report.</param>
    public void SearchCompleted(SearchReportDTO report)
    {
        lock (_lock)
        {
            _searches[StockAlert.SearchKey(report.StoreName, report.StockTaskId)] = (report, ++_version);
        }

        if (!report.Succeeded)
        {
            Log("error", $"{report.StoreName}: the search for '{report.StockTaskId}' failed — {report.Error}");
        }
    }

    /// <summary>
    /// Sets when the next cycle is due.
    /// </summary>
    /// <param name="nextCheckAt">The due time, or null while paused.</param>
    public void SetNextCheck(DateTimeOffset? nextCheckAt)
    {
        lock (_lock)
        {
            _nextCheckAt = nextCheckAt;
        }
    }

    /// <summary>
    /// Adds a line to the activity feed.
    /// </summary>
    /// <param name="level">info, warn, error or alert.</param>
    /// <param name="message">The message.</param>
    public void Log(string level, string message)
    {
        lock (_lock)
        {
            _events.AddFirst(new ActivityEventDTO { At = timeProvider.GetUtcNow(), Level = level, Message = message });
            if (_events.Count > MaxEvents)
            {
                _events.RemoveLast();
            }

            _eventsVersion = ++_version;
        }
    }

    /// <summary>
    /// The last search of each task on each store.
    /// </summary>
    /// <returns>The searches.</returns>
    public IReadOnlyList<SearchReportDTO> Searches()
    {
        lock (_lock)
        {
            return [.. _searches.Values.Select(static search => search.Report)];
        }
    }

    /// <summary>
    /// Puts a search judged again in the place of the old one, unless the bot has searched again meanwhile.
    /// </summary>
    /// <param name="report">The search as it was.</param>
    /// <param name="refreshed">The search judged again.</param>
    public void Replace(SearchReportDTO report, SearchReportDTO refreshed)
    {
        lock (_lock)
        {
            var key = StockAlert.SearchKey(report.StoreName, report.StockTaskId);
            if (_searches.TryGetValue(key, out var current) && ReferenceEquals(current.Report, report))
            {
                _searches[key] = (refreshed, ++_version);
            }
        }
    }

    /// <summary>
    /// The state for the dashboard: everything, or only what changed since a version it already has.
    /// </summary>
    /// <param name="paused">Whether the bot is paused.</param>
    /// <param name="since">The version the dashboard has; null, or one from before a restart, gets everything.</param>
    /// <returns>The state.</returns>
    public MonitorDTO Snapshot(bool paused, long? since = null)
    {
        lock (_lock)
        {
            var known = since >= _firstVersion && since <= _version ? since.Value : 0;
            var newEvents = _eventsVersion > known;
            return new MonitorDTO
            {
                Version = _version,
                IsPartial = known > 0,
                Paused = paused,
                IsChecking = _currentCycleStartedAt is not null,
                CurrentCycleStartedAt = _currentCycleStartedAt,
                NextCheckAt = _nextCheckAt,
                LastCycle = _cycles.First?.Value,
                RecentCycles = newEvents ? [.. _cycles] : null,   // every cycle that ends writes an event
                Searches = [.. _searches.Values.Where(search => search.Version > known).Select(static search => search.Report)],
                Events = newEvents ? [.. _events] : null,
            };
        }
    }
}
