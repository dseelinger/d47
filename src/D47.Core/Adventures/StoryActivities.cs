using D47.Core.Knowledge;

namespace D47.Core.Adventures;

/// <summary>The field an activity objective may name to say what the activity has to be done for.</summary>
public enum ActivitySubject
{
    /// <summary>The activity takes no subject.</summary>
    None,

    /// <summary>A system, named by <see cref="AdventureTrigger.System"/>.</summary>
    System,

    /// <summary>A name, given by <see cref="AdventureTrigger.Name"/>.</summary>
    Name,
}

/// <summary>What an activity leaves behind for its subject, so an objective that names one is done when that already holds.</summary>
public enum ActivityLeaves
{
    /// <summary>Only a new act does it.</summary>
    Nothing,

    /// <summary>The subject is there afterwards.</summary>
    Subject,

    /// <summary>The subject is gone afterwards.</summary>
    NoSubject,
}

/// <summary>Something the Commander does in d47 that a story objective can ask for.</summary>
/// <param name="Name">What the author writes, such as "search for a station".</param>
/// <param name="Past">The same in the past tense, such as "searched for a station".</param>
/// <param name="Tool">The tool whose clean run does it, whoever called it; null for one another signal raises.</param>
/// <param name="Names">For a <see cref="ActivitySubject.Name"/> subject, the names it may be; null for any name.</param>
/// <param name="Minutes">Its count is minutes played, one event per whole minute, rather than times done.</param>
/// <param name="Leaves">For an activity that adds or removes its subject, whether a named subject already there, or already gone, does it.</param>
public sealed record StoryActivity(string Name, string Past, ActivitySubject Subject, string? Tool, IReadOnlyList<string>? Names = null, bool Minutes = false, ActivityLeaves Leaves = ActivityLeaves.Nothing);

/// <summary>The activities a story objective can ask for.</summary>
public static class StoryActivities
{
    /// <summary>A line put on a checklist, raised by <c>ChecklistService.LineAdded</c>.</summary>
    public static StoryActivity ChecklistLine { get; } = new("add a checklist line", "added a checklist line", ActivitySubject.None, null);

    /// <summary>A bookmark added, raised by <c>BookmarkStore.Added</c>.</summary>
    public static StoryActivity BookmarkAdded { get; } = new("add a bookmark", "added a bookmark", ActivitySubject.System, null, Leaves: ActivityLeaves.Subject);

    /// <summary>A bookmark deleted, raised by <c>BookmarkStore.Deleted</c>.</summary>
    public static StoryActivity BookmarkRemoved { get; } = new("remove a bookmark", "removed a bookmark", ActivitySubject.System, null, Leaves: ActivityLeaves.NoSubject);

    /// <summary>An expedition created, raised by <c>ExpeditionBook.Created</c>.</summary>
    public static StoryActivity ExpeditionCreated { get; } = new("create an expedition", "created an expedition", ActivitySubject.None, null);

    /// <summary>A stop added to an expedition, raised by <c>ExpeditionBook.StopAdded</c>.</summary>
    public static StoryActivity ExpeditionStopAdded { get; } = new("add an expedition stop", "added an expedition stop", ActivitySubject.System, null, Leaves: ActivityLeaves.Subject);

    /// <summary>A watch written, raised by <c>D47.Core.Watches.WatchStore.Added</c>.</summary>
    public static StoryActivity WatchSet { get; } = new("set a watch", "set a watch", ActivitySubject.None, null);

    /// <summary>A Galaxy map layer newly on the map, named by its <see cref="StarCharts"/> title.</summary>
    public static StoryActivity MapLayerAdded { get; } = new("add a map layer", "added a map layer", ActivitySubject.Name, null, LayerTitles, Leaves: ActivityLeaves.Subject);

    /// <summary>A Galaxy map layer taken off the map, named by its <see cref="StarCharts"/> title.</summary>
    public static StoryActivity MapLayerRemoved { get; } = new("remove a map layer", "removed a map layer", ActivitySubject.Name, null, LayerTitles, Leaves: ActivityLeaves.NoSubject);

    /// <summary>A character added, raised by <c>CharacterStore.Created</c>.</summary>
    public static StoryActivity CharacterCreated { get; } = new("create a character", "created a character", ActivitySubject.None, null);

    /// <summary>A checklist line ticked by hand or by this tick's journal events, raised by <c>ChecklistService.LineCompleted</c>.</summary>
    public static StoryActivity ChecklistLineFinished { get; } = new("finish a checklist line", "finished a checklist line", ActivitySubject.None, null);

    /// <summary>The most minutes a minutes activity counts to.</summary>
    public const int MostMinutes = 60;

    /// <summary>A minute of a podcast episode played, named by its show.</summary>
    public static StoryActivity PodcastListened { get; } = new("listen to a podcast", "listened to a podcast", ActivitySubject.Name, null, Minutes: true);

    /// <summary>A minute of a shelf book read aloud, named by its title.</summary>
    public static StoryActivity BookListened { get; } = new("listen to a book", "listened to a book", ActivitySubject.Name, null, Minutes: true);

    /// <summary>A minute of a video played, named by its title.</summary>
    public static StoryActivity VideoWatched { get; } = new("watch a video", "watched a video", ActivitySubject.Name, null, Minutes: true);

    /// <summary>A minute of ambient music played.</summary>
    public static StoryActivity MusicListened { get; } = new("listen to music", "listened to music", ActivitySubject.None, null, Minutes: true);

    /// <summary>A podcast paused by the Commander from the page, a phrase or a media key.</summary>
    public static StoryActivity PodcastPaused { get; } = new("pause a podcast", "paused a podcast", ActivitySubject.None, null);

    /// <summary>A book paused by the Commander from the page, a phrase or a media key.</summary>
    public static StoryActivity BookPaused { get; } = new("pause a book", "paused a book", ActivitySubject.None, null);

    /// <summary>A video paused by the Commander from the page, a phrase or a media key.</summary>
    public static StoryActivity VideoPaused { get; } = new("pause a video", "paused a video", ActivitySubject.None, null);

    /// <summary>Ambient music paused by the Commander from the page, a phrase or a media key.</summary>
    public static StoryActivity MusicPaused { get; } = new("pause the music", "paused the music", ActivitySubject.None, null);

    /// <summary>A podcast feed added, named by its show.</summary>
    public static StoryActivity PodcastAdded { get; } = new("add a podcast", "added a podcast", ActivitySubject.Name, null, Leaves: ActivityLeaves.Subject);

    /// <summary>A podcast feed removed, named by its show.</summary>
    public static StoryActivity PodcastRemoved { get; } = new("remove a podcast", "removed a podcast", ActivitySubject.Name, null, Leaves: ActivityLeaves.NoSubject);

    /// <summary>A book put on the shelf, named by its title.</summary>
    public static StoryActivity BookAdded { get; } = new("add a book", "added a book", ActivitySubject.Name, null, Leaves: ActivityLeaves.Subject);

    /// <summary>A book taken off the shelf, named by its title.</summary>
    public static StoryActivity BookRemoved { get; } = new("remove a book", "removed a book", ActivitySubject.Name, null, Leaves: ActivityLeaves.NoSubject);

    /// <summary>A video put on Your list, named by its title.</summary>
    public static StoryActivity VideoAdded { get; } = new("add a video", "added a video", ActivitySubject.Name, null, Leaves: ActivityLeaves.Subject);

    private static IReadOnlyList<string> LayerTitles => [.. StarCharts.All.Select(kind => StarCharts.Info(kind).Title)];

    public static IReadOnlyList<StoryActivity> All { get; } =
    [
        new("search for a system", "searched for a system", ActivitySubject.None, "search_systems"),
        new("search for a station", "searched for a station", ActivitySubject.None, "search_stations"),
        new("search for a body", "searched for a body", ActivitySubject.None, "find_body"),
        new("search for a signal", "searched for a signal", ActivitySubject.None, "find_signal"),
        new("search outfitting", "searched outfitting", ActivitySubject.None, "search_outfitting"),
        new("check the market", "checked the market", ActivitySubject.None, "find_nearest_station"),
        new("plan a trade run", "planned a trade run", ActivitySubject.None, "plot_trade_route"),
        new("find the best cargo", "found the best cargo", ActivitySubject.None, "best_commodities_for"),
        new("plan a neutron route", "planned a neutron route", ActivitySubject.None, "plot_route"),
        new("plan a road to riches", "planned a road to riches", ActivitySubject.None, "plot_exploration_route"),
        new("plan an exobiology route", "planned an exobiology route", ActivitySubject.None, "plot_exobiology_route"),
        new("plan a carrier route", "planned a carrier route", ActivitySubject.None, "plot_carrier_route"),
        new("plan an outfitting route", "planned an outfitting route", ActivitySubject.None, "plot_outfitting_route"),
        ChecklistLine,
        BookmarkAdded,
        BookmarkRemoved,
        ExpeditionCreated,
        ExpeditionStopAdded,
        WatchSet,
        MapLayerAdded,
        MapLayerRemoved,
        CharacterCreated,
        ChecklistLineFinished,
        PodcastListened,
        BookListened,
        VideoWatched,
        MusicListened,
        PodcastPaused,
        BookPaused,
        VideoPaused,
        MusicPaused,
        PodcastAdded,
        PodcastRemoved,
        BookAdded,
        BookRemoved,
        VideoAdded,
    ];

    /// <summary>The activity of this name, compared without case or surrounding spaces; null for a name the list does not hold.</summary>
    public static StoryActivity? Find(string? name) =>
        string.IsNullOrWhiteSpace(name) ? null : All.FirstOrDefault(activity => string.Equals(activity.Name, name.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>The activities a clean run of <paramref name="tool"/> does.</summary>
    public static IEnumerable<StoryActivity> RaisedBy(string tool) =>
        All.Where(activity => string.Equals(activity.Tool, tool, StringComparison.Ordinal));

    /// <summary>Whether a system named <paramref name="subject"/>, at <paramref name="wanted"/> when known, is <paramref name="system"/>: by address when both sides have one, else by name, ignoring case.</summary>
    public static bool SameSystem(string subject, long? wanted, string? system, long? address) =>
        wanted is { } a && address is { } b ? a == b : string.Equals(system?.Trim(), subject?.Trim(), StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether one of <paramref name="systems"/> is the system <paramref name="subject"/>, as <see cref="SameSystem"/> compares them.</summary>
    public static bool AmongSystems(string subject, long? wanted, IEnumerable<(string? System, long? Address)> systems)
    {
        ArgumentNullException.ThrowIfNull(systems);

        return systems.Any(system => SameSystem(subject, wanted, system.System, system.Address));
    }

    /// <summary>
    /// Whether <paramref name="subject"/> is one of <paramref name="names"/>, ignoring case; null when it is not and a name is not
    /// known yet (null), so it may be the one.
    /// </summary>
    public static bool? AmongNames(string subject, IEnumerable<string?> names)
    {
        ArgumentNullException.ThrowIfNull(names);

        var unknown = false;

        foreach (var name in names)
        {
            if (name is null)
            {
                unknown = true;
            }
            else if (string.Equals(name.Trim(), subject?.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return unknown ? null : false;
    }

    /// <summary>
    /// Whether <paramref name="trigger"/> is done by what is there now rather than by a new act: its activity adds or removes its
    /// subject, it names one, and it counts to one.
    /// </summary>
    public static bool IsJudgedByState(AdventureTrigger trigger)
    {
        ArgumentNullException.ThrowIfNull(trigger);

        return trigger.Kind == TriggerKind.Activity
            && Find(trigger.Activity) is { Leaves: not ActivityLeaves.Nothing }
            && SubjectOf(trigger) is not null
            && trigger.Count is null or 1;
    }

    /// <summary>The subject <paramref name="trigger"/> names for its activity, or null when the activity takes none or the trigger names none.</summary>
    public static string? SubjectOf(AdventureTrigger trigger)
    {
        ArgumentNullException.ThrowIfNull(trigger);

        var subject = Find(trigger.Activity)?.Subject switch
        {
            ActivitySubject.System => trigger.System,
            ActivitySubject.Name => trigger.Name,
            _ => null,
        };

        return string.IsNullOrWhiteSpace(subject) ? null : subject.Trim();
    }
}
