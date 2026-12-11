using System.Globalization;
using D47.Core.Activities;
using D47.Core.Configuration;
using D47.Core.Interface;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Powerplay;

namespace D47.Core.Capabilities.Builtin;

/// <summary>Reads the week's Powerplay assignments from a picture of the screen, records them row by row, and says them.</summary>
internal static class PowerplayAssignmentAnswer
{
    private const int MaxNamed = 3;

    public static IReadOnlyList<string> ActivityValues { get; } =
        [.. PowerplayActivityAnswer.ActivityIds, PowerplayAssignmentStore.Other];

    public static IReadOnlyList<string> SystemTypes { get; } =
    [
        nameof(PowerplayTarget.Reinforcement),
        nameof(PowerplayTarget.Acquisition),
        nameof(PowerplayTarget.Undermining),
    ];

    /// <summary>Each activity id with the table's name, and the two Elite spells differently.</summary>
    public static string ActivityNames { get; } =
        string.Join("; ", PowerplayActivityAnswer.ActivityIds.Select(id => $"{id} is {NameOf(id)}"))
        + ". Elite's \"Distribute Power malware\" is upload-malware and \"Salvage cargo\" is salvage.";

    /// <summary>What the model is told to do with the picture.</summary>
    public const string Instructions =
        "Find the Powerplay Assignments list in this picture; Elite shows it on the left panel's Transactions tab. "
        + "Call " + PowerplayCapability.RecordAssignmentTool + " once for each row, numbering the rows from 1 at the top: "
        + "the activity as one of its ids, or other where none fits; the system type where the row names "
        + "reinforcement, acquisition or undermining systems; the system where it names one; and the target and "
        + "progress as whole numbers from the row's done-over-target figure. Record nothing else from the picture. "
        + "If the list is not in the picture, record nothing and say so. "
        + "Once the rows are recorded, answer with the number of rows you recorded and nothing else: "
        + "D47's Powerplay handler explains them aloud.";

    public const string NothingRecorded =
        "No Powerplay assignments are recorded for this cycle. Open the Transactions tab on Elite's left panel, "
        + "where the Powerplay Assignments are listed, and ask D47 to read the assignments.";

    public const string NotRecognised = "The system was not recognised, so it was not kept.";

    private const string NoStore = "D47 has nowhere to keep Powerplay assignments here.";

    public static async Task<ToolResult> ReadAsync(
        SettingsService? settings,
        IScreenCapture? capture,
        CancellationToken cancellationToken)
    {
        if (settings is null)
        {
            return ToolResult.Error("D47 has no way to take a picture of the screen here.");
        }

        var result = await ScreenCapability.LookAsync(settings, capture, cancellationToken).ConfigureAwait(false);

        return result.IsError ? result : result with { Content = Instructions + " " + result.Content };
    }

    public static async Task<ToolResult> RecordAsync(
        CommanderGameState? state,
        IStarSystemService? starSystems,
        PowerplayAssignmentStore? store,
        DateTimeOffset now,
        ToolArguments arguments,
        CancellationToken cancellationToken)
    {
        if (store is null)
        {
            return ToolResult.Error(NoStore);
        }

        if (state is null || string.IsNullOrEmpty(state.Identity.FrontierId))
        {
            return ToolResult.Error("No Commander is loaded, so no assignment was recorded.");
        }

        if (!state.Pledge.IsPledged)
        {
            return ToolResult.Error("The Commander is not pledged to a Power, so no assignment was recorded.");
        }

        if (!arguments.TryGetInt32("row", out var row) || row < 1 || row > PowerplayAssignmentStore.Rows)
        {
            return ToolResult.Error($"row must be a whole number from 1 to {PowerplayAssignmentStore.Rows}.");
        }

        var activity = arguments.TryGetString("activity", out var rawActivity)
            ? ActivityValues.FirstOrDefault(id => string.Equals(id, rawActivity, StringComparison.OrdinalIgnoreCase))
            : null;

        if (activity is null)
        {
            return ToolResult.Error($"activity must be one of: {string.Join(", ", ActivityValues)}.");
        }

        if (!arguments.TryGetInt32("target", out var target) || target < 1)
        {
            return ToolResult.Error("target must be a whole number of 1 or more.");
        }

        if (!arguments.TryGetInt32("progress", out var progress) || progress < 0)
        {
            return ToolResult.Error("progress must be a whole number of 0 or more.");
        }

        PowerplayTarget? systemType = null;

        if (arguments.Text("system_type") is { } rawType)
        {
            var type = SystemTypes.FirstOrDefault(name => string.Equals(name, rawType.Trim(), StringComparison.OrdinalIgnoreCase));

            if (type is null)
            {
                return ToolResult.Error($"system_type must be one of: {string.Join(", ", SystemTypes)}.");
            }

            systemType = Enum.Parse<PowerplayTarget>(type);
        }

        string? system = null;
        PowerplaySystemReading? standing = null;
        var dropped = false;

        if (arguments.Text("system") is { } named)
        {
            var match = await CheckedAsync(starSystems, named.Trim(), cancellationToken).ConfigureAwait(false);

            system = match?.Name;
            dropped = match is null;

            if (match is not null)
            {
                standing = await StandingAsync(starSystems, match.SystemAddress, now, cancellationToken).ConfigureAwait(false);
            }
        }

        var assignment = new PowerplayAssignment(row, activity, systemType, system, target, progress, now, standing);

        if (!store.Record(state.Identity.FrontierId, PowerplayCapability.CycleStart(now), assignment))
        {
            return ToolResult.Error("The assignment could not be saved.");
        }

        var answer = $"Recorded row {row}: {Say(assignment)}.";

        return ToolResult.Ok(dropped ? $"{answer} {NotRecognised}" : answer);
    }

    public static ToolResult Describe(CommanderGameState? state, PowerplayAssignmentStore? store, DateTimeOffset now)
    {
        if (store is null)
        {
            return ToolResult.Error(NoStore);
        }

        var rows = store.Assignments(state?.Identity.FrontierId, PowerplayCapability.CycleStart(now));

        if (rows.Count == 0)
        {
            return ToolResult.Ok(NothingRecorded);
        }

        var read = $"Read from the screen {ActivityAge.Say(rows.Max(row => row.Read), now)}.";
        var content = new List<string> { "Powerplay assignments for this cycle:" };

        content.AddRange(rows.Select(row => $"{row.Row}. {Say(row)}."));
        content.Add(read);

        var named = rows.Take(MaxNamed).Select(Say).ToList();
        var more = rows.Count - named.Count;
        var spoken = $"{string.Join("; ", named)}{(more > 0 ? $"; and {more} more" : "")}. {read}";

        return ToolResult.Ok(string.Join('\n', content), spoken);
    }

    /// <summary>The activity's name, its place, and progress of target.</summary>
    internal static string Say(PowerplayAssignment row)
    {
        var name = row.Activity == PowerplayAssignmentStore.Other
            ? "An assignment D47 has no entry for"
            : NameOf(row.Activity);

        var place = row.System is { Length: > 0 } system ? $" in {system}"
            : row.SystemType is { } type ? $" in {type.ToString().ToLowerInvariant()} systems"
            : "";

        var unit = row.Activity == PowerplayAssignmentFacts.InCredits ? " credits" : "";

        return string.Create(CultureInfo.InvariantCulture, $"{name}{place}, {row.Progress:N0} of {row.Target:N0}{unit}");
    }

    private static string NameOf(string id) =>
        PowerplayActivities.All.First(activity => activity.Id == id).Name;

    /// <summary>The system's controlling Power and state as the service reports them now; null when it cannot be read.</summary>
    private static async Task<PowerplaySystemReading?> StandingAsync(
        IStarSystemService? starSystems,
        long address,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        try
        {
            var profile = await starSystems!.ProfileAsync(address, cancellationToken).ConfigureAwait(false);

            return profile is null ? null : new PowerplaySystemReading(profile.Powerplay?.ControllingPower, profile.Powerplay?.State, now);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return null;
        }
    }

    /// <summary>The service's match for the system when it matches <paramref name="named"/> exactly; otherwise null.</summary>
    private static async Task<SystemNameMatch?> CheckedAsync(IStarSystemService? starSystems, string named, CancellationToken cancellationToken)
    {
        if (starSystems is null || named.Length == 0)
        {
            return null;
        }

        IReadOnlyList<SystemNameMatch> matches;

        try
        {
            matches = await starSystems.MatchNamesAsync(named, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return null;
        }

        return matches.FirstOrDefault(match => string.Equals(match.Name, named, StringComparison.OrdinalIgnoreCase));
    }
}
