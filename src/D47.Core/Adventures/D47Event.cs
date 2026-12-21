using System.Text.Json;
using D47.Core.Capabilities;
using D47.Core.Checklists;
using D47.Core.Journal;

namespace D47.Core.Adventures;

/// <summary>Something d47 saw the Commander do that the journal does not record, named and shaped as the step event table spells it.</summary>
public sealed record D47Event(string Name, IReadOnlyList<EventField> Fields, DateTimeOffset At)
{
    /// <summary>A tool's handler ran for the Commander and returned no error.</summary>
    public const string ToolRun = "ToolRun";

    /// <summary>A line landed on a checklist.</summary>
    public const string ChecklistLineAdded = "ChecklistLineAdded";

    /// <summary>The Commander saved their own picture for a codex entry. Fields: <c>Entry</c>, <c>Region</c> and <c>OnRecord</c> (<c>true</c> or <c>false</c>).</summary>
    public const string CodexPicture = "CodexPicture";

    /// <summary>A route was plotted while d47 ran, read from <c>NavRoute.json</c> after a live <c>NavRoute</c> event. Fields: <c>System</c>, its last hop, and <c>SystemAddress</c> when the file gives one.</summary>
    public const string CoursePlotted = "CoursePlotted";

    /// <summary>The Commander did one of <see cref="StoryActivities.All"/>. Fields: <c>Activity</c>, its name, <c>Subject</c> where the raiser knows one, and <c>SubjectAddress</c> for a system subject whose address is known.</summary>
    public const string Activity = "Activity";

    /// <summary>The <see cref="Activity"/> events a tool call makes, whoever called it; none when the handler did not run and return no error.</summary>
    public static IReadOnlyList<D47Event> Did(ToolInvocation invocation, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(invocation);

        return invocation.Ran ? [.. StoryActivities.RaisedBy(invocation.Tool).Select(activity => Did(activity, at))] : [];
    }

    /// <summary>The <see cref="Activity"/> event for <paramref name="activity"/>, done for <paramref name="subject"/> when it is given, in the system at <paramref name="subjectAddress"/> when that is known.</summary>
    public static D47Event Did(StoryActivity activity, DateTimeOffset at, string? subject = null, long? subjectAddress = null)
    {
        ArgumentNullException.ThrowIfNull(activity);

        List<EventField> fields = [new EventField("Activity", activity.Name)];

        if (!string.IsNullOrWhiteSpace(subject))
        {
            fields.Add(new EventField("Subject", subject.Trim()));
        }

        if (subjectAddress is { } address)
        {
            fields.Add(new EventField("SubjectAddress", address.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        }

        return new D47Event(Activity, fields, at);
    }

    /// <summary>The <see cref="ToolRun"/> a tool call makes, or null when the model called it or the handler did not run and return no error.</summary>
    public static D47Event? Ran(ToolInvocation invocation, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(invocation);

        return invocation is { Caller: ToolCaller.Commander, Ran: true }
            ? new D47Event(ToolRun, [new EventField("Tool", invocation.Tool)], at)
            : null;
    }

    /// <summary>The <see cref="ChecklistLineAdded"/> for a line added to <paramref name="scope"/>, its group spelled as <c>add_to_checklist</c> spells it.</summary>
    public static D47Event LineAdded(ChecklistScope scope, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(scope);

        return new D47Event(ChecklistLineAdded, [new EventField("Group", ChecklistScope.Word(scope.Group))], at);
    }

    /// <summary>The <see cref="CodexPicture"/> for a picture saved for <paramref name="entryId"/> in <paramref name="regionId"/>.</summary>
    public static D47Event PictureSaved(long entryId, int regionId, bool onRecord, DateTimeOffset at) =>
        new(
            CodexPicture,
            [
                new EventField("Entry", entryId.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                new EventField("Region", regionId.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                new EventField("OnRecord", onRecord ? "true" : "false"),
            ],
            at);

    /// <summary>The <see cref="CoursePlotted"/> for a route ending at <paramref name="destination"/>, at the time of its <c>NavRoute</c> event.</summary>
    public static D47Event Plotted(RouteHop destination, DateTimeOffset at)
    {
        ArgumentNullException.ThrowIfNull(destination);

        List<EventField> fields = [new EventField("System", destination.StarSystem)];

        if (destination.SystemAddress is { } address)
        {
            fields.Add(new EventField("SystemAddress", address.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        }

        return new D47Event(CoursePlotted, fields, at);
    }

    /// <summary>The event as the fold reads a journal event: its name as the kind, its fields as string properties.</summary>
    public JournalEvent AsJournalEvent()
    {
        var raw = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var field in Fields)
        {
            raw[field.Field] = field.Value;
        }

        return new JournalEvent(At, Name, JsonSerializer.SerializeToElement(raw));
    }
}
