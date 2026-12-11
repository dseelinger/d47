using D47.Core.Journal;
using D47.Core.Knowledge;

namespace D47.Core.Capabilities.Builtin;

/// <summary>Answers what a Powerplay activity involves, from the table of activities and the Commander's location.</summary>
internal static class PowerplayActivityAnswer
{
    private const int MaxNamed = 3;

    public static IReadOnlyList<string> ActivityIds { get; } =
        PowerplayActivities.All.Select(a => a.Id).Distinct(StringComparer.Ordinal).ToList();

    public static IReadOnlyList<string> TargetNames { get; } = Enum.GetNames<PowerplayTarget>();

    private enum Here
    {
        Nowhere,
        Own,
        Rival,
        Unoccupied,
    }

    public static ToolResult Answer(CommanderGameState? state, ToolArguments arguments)
    {
        var pledge = state?.Pledge ?? PowerplayPledge.None;

        arguments.TryGetString("power", out var said);

        if (said is not { Length: > 0 })
        {
            if (!pledge.IsPledged)
            {
                return ToolResult.Ok(
                    (pledge.IsKnown ? "You are not pledged to a Power." : "I do not know which Power you are pledged to.")
                    + " Name a Power and I will say what counts for it.");
            }

            said = pledge.Power;
        }

        var power = PowerplayRanks.Powers.FirstOrDefault(p => string.Equals(p, said, StringComparison.OrdinalIgnoreCase));

        if (power is null)
        {
            return ToolResult.Ok($"I have no activity table for {said}.");
        }

        string? activity = null;

        if (arguments.TryGetString("activity", out var rawActivity) && rawActivity.Length > 0)
        {
            activity = ActivityIds.FirstOrDefault(id => string.Equals(id, rawActivity, StringComparison.OrdinalIgnoreCase));

            if (activity is null)
            {
                return ToolResult.Error($"activity must be one of: {string.Join(", ", ActivityIds)}.");
            }
        }

        PowerplayTarget? target = null;

        if (arguments.TryGetString("target", out var rawTarget) && rawTarget.Length > 0)
        {
            if (!Enum.TryParse<PowerplayTarget>(rawTarget, ignoreCase: true, out var parsed) || !Enum.IsDefined(parsed))
            {
                return ToolResult.Error($"target must be one of: {string.Join(", ", TargetNames)}.");
            }

            target = parsed;
        }

        var (here, controlling, stronghold) = Locate(state?.Location, power);

        return activity is not null
            ? AboutActivity(activity, target, power)
            : AboutTarget(target, power, here, controlling, stronghold);
    }

    private static ToolResult AboutActivity(string id, PowerplayTarget? target, string power)
    {
        var all = PowerplayActivities.All.Where(a => a.Id == id).ToList();
        var rows = all.Where(a => target is null || a.Target == target).ToList();

        if (rows.Count == 0)
        {
            return ToolResult.Ok($"{all[0].Name} does not count in {Label(target!.Value)}.");
        }

        var lines = new List<string> { $"{rows[0].Name} for {power}." };

        foreach (var row in rows)
        {
            var line = $"{Cap(Label(row.Target))}: {row.Does}{(row.OnFoot ? " On foot." : "")} "
                + (PowerplayActivities.IsFavoured(row, power) ? $"{power} favours it here." : $"{power} does not favour it here.");

            if (row.WeakOnly)
            {
                line += $" Open against {JoinWords(row.Weak)} only.";
            }

            if (row.Unconfirmed)
            {
                line += " Reported, not confirmed.";
            }

            lines.Add(line);
        }

        var favoured = rows.Where(r => PowerplayActivities.IsFavoured(r, power)).Select(r => Label(r.Target)).ToList();
        var spoken = $"{rows[0].Name} counts in {JoinWords(rows.Select(r => Label(r.Target)))}; "
            + (favoured.Count > 0 ? $"{power} favours it in {JoinWords(favoured)}." : $"{power} does not favour it in any.")
            + (rows.Any(r => r.Unconfirmed) ? " Part of that is reported, not confirmed." : "");

        return ToolResult.Ok(string.Join('\n', lines), spoken);
    }

    private static ToolResult AboutTarget(PowerplayTarget? asked, string power, Here here, string? controlling, bool stronghold)
    {
        var target = asked;
        var because = "";

        if (target is null)
        {
            (target, because) = here switch
            {
                Here.Own => ((PowerplayTarget?)PowerplayTarget.Reinforcement, $"You are in {power}'s system, so reinforcement counts."),
                Here.Rival => (PowerplayTarget.Undermining, $"You are in {controlling}'s system, so undermining counts."),
                Here.Unoccupied => (PowerplayTarget.Acquisition, "This system is unoccupied, so acquisition counts."),
                _ => ((PowerplayTarget?)null, ""),
            };

            if (target is null)
            {
                return ToolResult.Ok(
                    "No Power is present here, so I cannot say which target counts. "
                    + "Ask about acquisition, reinforcement or undermining.");
            }
        }

        var rival = here == Here.Rival ? controlling : null;
        var carrier = target == PowerplayTarget.StrongholdCarrier
            || (target == PowerplayTarget.Undermining && here == Here.Rival && stronghold);

        List<PowerplayActivity> rows;
        var notes = new List<string>();

        if (carrier)
        {
            rows = [.. PowerplayActivities.AtStrongholdCarrier(rival)];
            notes.Add(CarrierRule(rival));
        }
        else if (target == PowerplayTarget.Undermining)
        {
            rows = PowerplayActivities.ActivitiesFor(target.Value).Where(a => !a.WeakOnly).ToList();

            if (rival is not null)
            {
                var extra = PowerplayActivities.WeakTo(rival).Where(a => a.WeakOnly).ToList();

                if (extra.Count > 0)
                {
                    rows.AddRange(extra);
                    notes.Add($"{JoinWords(extra.Select(a => a.Name))} {(extra.Count == 1 ? "is" : "are")} open against {rival} only.");
                }
            }
            else
            {
                notes.Add("Some undermining is open against one Power only; it is listed in that Power's system.");
            }
        }
        else
        {
            rows = [.. PowerplayActivities.ActivitiesFor(target.Value)];
        }

        rows = rows.OrderByDescending(r => PowerplayActivities.IsFavoured(r, power)).ToList();

        if (target == PowerplayTarget.Acquisition)
        {
            notes.Add($"Acquisition counts only in range of one of {power}'s Fortified or Stronghold systems; D47 has not checked the range.");
        }
        else if (target == PowerplayTarget.AcquisitionConflict)
        {
            notes.Add("These count only in a system in conflict; D47 does not detect that.");
        }

        var label = carrier ? "Stronghold carrier" : Label(target.Value);
        var content = new List<string>();

        if (because.Length > 0)
        {
            content.Add(because);
        }

        content.Add($"{Cap(label)} activities for {power}, the ones it favours first:");
        content.AddRange(rows.Select(r =>
            $"{r.Name}: {r.Does}{(r.OnFoot ? " On foot." : "")}"
            + (PowerplayActivities.IsFavoured(r, power) ? $" {power} favours it." : "")
            + (r.Unconfirmed ? " Reported, not confirmed." : "")));
        content.AddRange(notes);

        var named = rows.Take(MaxNamed).Select(r => r.Unconfirmed ? $"{r.Name} (reported, not confirmed)" : r.Name).ToList();
        var more = rows.Count - named.Count;
        var spoken = new List<string>();

        if (because.Length > 0)
        {
            spoken.Add(because);
        }

        spoken.Add($"{Cap(label)} for {power}: {string.Join(", ", named)}{(more > 0 ? $" and {more} more" : "")}.");
        spoken.AddRange(notes);

        return ToolResult.Ok(string.Join('\n', content), string.Join(' ', spoken));
    }

    private static string CarrierRule(string? rival) =>
        "Against a Stronghold carrier only the carrier jobs, power kills and holoscreen hacking count"
        + (string.Equals(rival, "Archon Delaine", StringComparison.OrdinalIgnoreCase)
            ? ", and so does bounty hunting against Archon Delaine"
            : ", and bounty hunting too when the Stronghold is Archon Delaine's")
        + "; other undermining does not.";

    private static (Here Here, string? Controlling, bool Stronghold) Locate(JournalLocation? location, string power)
    {
        if (location is null)
        {
            return (Here.Nowhere, null, false);
        }

        if (location.PowerplayState == "Unoccupied")
        {
            return (Here.Unoccupied, null, false);
        }

        if (location.PowerplayState is "Exploited" or "Fortified" or "Stronghold"
            && location.ControllingPower is { Length: > 0 } controlling)
        {
            return (
                string.Equals(controlling, power, StringComparison.OrdinalIgnoreCase) ? Here.Own : Here.Rival,
                controlling,
                location.PowerplayState == "Stronghold");
        }

        return (Here.Nowhere, null, false);
    }

    private static string Label(PowerplayTarget target) => target switch
    {
        PowerplayTarget.Acquisition => "acquisition",
        PowerplayTarget.AcquisitionConflict => "acquisition in conflict",
        PowerplayTarget.Reinforcement => "reinforcement",
        PowerplayTarget.Undermining => "undermining",
        _ => "a Stronghold carrier",
    };

    private static string Cap(string text) => char.ToUpperInvariant(text[0]) + text[1..];

    private static string JoinWords(IEnumerable<string> items)
    {
        var list = items.ToList();

        return list.Count <= 1
            ? string.Concat(list)
            : $"{string.Join(", ", list.Take(list.Count - 1))} and {list[^1]}";
    }
}
