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

/// <summary>Something the Commander does in d47 that a story objective can ask for.</summary>
/// <param name="Name">What the author writes, such as "search for a station".</param>
/// <param name="Past">The same in the past tense, such as "searched for a station".</param>
/// <param name="Tool">The tool whose clean run does it, whoever called it; null for one another signal raises.</param>
public sealed record StoryActivity(string Name, string Past, ActivitySubject Subject, string? Tool);

/// <summary>The activities a story objective can ask for.</summary>
public static class StoryActivities
{
    /// <summary>A line put on a checklist, raised by <c>ChecklistService.LineAdded</c>.</summary>
    public static StoryActivity ChecklistLine { get; } = new("add a checklist line", "added a checklist line", ActivitySubject.None, null);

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
    ];

    /// <summary>The activity of this name, compared without case or surrounding spaces; null for a name the list does not hold.</summary>
    public static StoryActivity? Find(string? name) =>
        string.IsNullOrWhiteSpace(name) ? null : All.FirstOrDefault(activity => string.Equals(activity.Name, name.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>The activities a clean run of <paramref name="tool"/> does.</summary>
    public static IEnumerable<StoryActivity> RaisedBy(string tool) =>
        All.Where(activity => string.Equals(activity.Tool, tool, StringComparison.Ordinal));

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
