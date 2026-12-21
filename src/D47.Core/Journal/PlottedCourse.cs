namespace D47.Core.Journal;

/// <summary>
/// The destination of each route plotted while d47 runs: the last hop of <c>NavRoute.json</c>, once the file has been rewritten for a
/// live <c>NavRoute</c> event. The event has no fields, and the file holds only the latest route.
/// </summary>
public sealed class PlottedCourse
{
    private DateTimeOffset? _plottedAt;

    /// <summary>
    /// Takes this tick's events and file, and returns the route's last hop and its <c>NavRoute</c> event's time once the file was
    /// written in that event's second or later. Events read while not <paramref name="live"/> plot nothing.
    /// </summary>
    public (RouteHop Destination, DateTimeOffset At)? Fold(IReadOnlyList<JournalEvent> events, NavRoute file, bool live)
    {
        ArgumentNullException.ThrowIfNull(events);
        ArgumentNullException.ThrowIfNull(file);

        foreach (var journalEvent in events)
        {
            switch (journalEvent.Kind)
            {
                case "NavRoute":
                    _plottedAt = live ? journalEvent.Timestamp : null;
                    break;

                case "NavRouteClear":
                    _plottedAt = null;
                    break;
            }
        }

        if (_plottedAt is not { } at || file.ReadAt is not { } written || written < Second(at))
        {
            return null;
        }

        _plottedAt = null;

        return file.IsPlotted ? (file.Hops[^1], at) : null;
    }

    private static DateTimeOffset Second(DateTimeOffset at) =>
        new(at.Ticks - (at.Ticks % TimeSpan.TicksPerSecond), at.Offset);
}
