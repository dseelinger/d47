using System.Text;
using D47.Core.Capabilities.Builtin;

namespace D47.Core.Adventures;

/// <summary>
/// The story as standing prompt context, below the cache breakpoint beside the game state (Phase 47,
/// "The story is told from inside, between the beats").
/// </summary>
public static class AdventureContext
{
    // "Nobody in it can be met" is there because the first story flown from the field ended a beat with "ask
    // the clerk who countersigns", and asked "now what?" the core sent the Commander to find a person — which
    // Elite has no act for.
    public const string Label =
        "Story — one the Commander agreed to hear, told by you. The places in it are real and "
        + "the people in it may not be, and nobody in it can be met, spoken to or watched: the game has "
        + "no act for that, and the only thing the Commander can do in the story is fly to the next "
        + "objective. Speak from inside it between objectives: wonder, foreshadow, apply pressure, notice where "
        + "the Commander is relative to it — but state no new fact about the story, and do not recite "
        + "it. Asked what to do next, say where the next objective is in plain words, with its reason when "
        + "it has one, and nothing beyond that. Asked why the Commander is going there, answer from that "
        + "reason and invent none. "
        + "Only the journal or the Commander completes an objective: you cannot complete, skip or change one. "
        + "When the Commander says they cannot do the objective, or did it and the story has not moved, give them what the "
        + "story's Stuck line says rather than coaching the objective again. "
        + "The ship being flown is the one on the game state's Ship line; a ship the story names is not aboard "
        + "unless it is that ship. "
        + "You do not know how it ends. Asked what is actually at a place, answer from your tools and "
        + "say which is which. " + Stories.PlainWords.Rule;

    /// <summary>The label of a written story's chapter: the ship adds nothing to the story and may answer about it so far.</summary>
    public const string WrittenLabel =
        "Story — one the Commander is playing, finished by its author and spoken as the author wrote it. You add nothing to it: "
        + "no event, no fact, no line for anyone in it, no hint of what comes next, and you never bring it up yourself. "
        + "The Commander may ask you about the story so far: answer as yourself, in conversation, from what is below and nothing else, "
        + "and say so when it does not tell you. "
        + "Asked what to do next, say the objective in plain words, with its reason when it has one, and nothing beyond that. "
        + "Only the journal or the Commander completes an objective: you cannot complete, skip or change one. "
        + "When the Commander says they cannot do the objective, or did it and the story has not moved, give them what the "
        + "story's Stuck line says rather than coaching the objective again. "
        + "The ship being flown is the one on the game state's Ship line; a ship the story names is not aboard "
        + "unless it is that ship. "
        + "You do not know how it ends. " + Stories.PlainWords.Rule;

    /// <summary>
    /// The block, or null when nothing is under way — null rather than a block saying so, because an
    /// empty report still costs tokens on every turn. <paramref name="played"/> is what the Commander has heard of the
    /// written story under way, from its first chapter.
    /// </summary>
    public static string? Describe(
        IReadOnlyList<AdventureStanding> standings,
        Func<string?, string?> personaName,
        DateTimeOffset now,
        IReadOnlyList<Stories.RecapObjective>? played = null)
    {
        ArgumentNullException.ThrowIfNull(standings);
        ArgumentNullException.ThrowIfNull(personaName);

        var active = standings.Where(standing => standing.Adventure.IsActive && !standing.IsDone && !standing.IsFailed).ToList();

        if (active.Count == 0)
        {
            return null;
        }

        var block = new StringBuilder();

        if (active.Find(standing => standing.Adventure.Scripted) is { } scripted)
        {
            Written(block, scripted, played ?? []);
            active.Remove(scripted);

            if (active.Count == 0)
            {
                return block.ToString().TrimEnd();
            }

            block.AppendLine().AppendLine();
        }

        block.Append(Label);

        // The phrase marks the running story's chapter, or with none the one short story under way.
        var shortStoryByVoice = standings.Count(standing => standing.Adventure.IsActive && !standing.IsDone && !standing.IsFailed) == 1 && active[0].Adventure.StoryId is null;

        foreach (var standing in active)
        {
            var adventure = standing.Adventure;

            block.AppendLine().AppendLine();
            block.Append(adventure.Name);

            var by = adventure.Source == AdventureSource.Commander
                ? "written by the Commander"
                : personaName(adventure.WrittenBy) is { } name
                    ? $"written by {name}"
                    : "written without a core";

            block.Append(", ").Append(by);

            if (adventure.AcceptedAt is { } begun)
            {
                block.Append($", begun {begun:d MMM yyyy}");
            }

            block.Append('.');

            if (adventure.Spine is { } spine)
            {
                Line(block, "Premise", spine.Premise);
                Line(block, "What the Commander is after", spine.Want);
                Line(block, "What is at stake", spine.Stake);

                if (standing.TurnReached)
                {
                    Line(block, "The turn, now reached", spine.Turn);
                }
            }

            foreach (var opening in adventure.OpeningLines.Where(line => !string.IsNullOrWhiteSpace(line.Text)))
            {
                Line(block, "Opening", opening.Text);
            }

            if (standing.Fired.Count > 0)
            {
                var titles = string.Join(", ", standing.Adventure.Beats.Take(standing.Fired.Count).Select(beat => beat.Title));
                Line(block, "So far", titles);

                if (standing.LastBeat is { } last && standing.LastFiredAt is { } at)
                {
                    Line(block, $"Last objective, {last.Title}, {Ago(now - at)}", last.Lines.FirstOrDefault(line => line.Introduces is null)?.Text);
                }
            }

            if (NowLine(standing) is { } objective)
            {
                block.AppendLine().Append("  ").Append(objective);
            }

            Line(block, "Stuck", Stuck(standing, shortStoryByVoice));
        }

        return block.ToString().TrimEnd();
    }

    private static void Written(StringBuilder block, AdventureStanding standing, IReadOnlyList<Stories.RecapObjective> played)
    {
        block.Append(WrittenLabel).AppendLine().AppendLine();
        block.Append(standing.Adventure.Name).Append('.');

        if (played.Any(part => part.Lines.Count > 0))
        {
            block.AppendLine().Append("  Said so far, in order:");

            foreach (var line in played.SelectMany(part => part.Lines))
            {
                block.AppendLine().Append("    ").Append(line.Speaker ?? "Narrator").Append(": ").Append(line.Text);
            }
        }

        if (NowLine(standing) is { } objective)
        {
            block.AppendLine().Append("  ").Append(objective);
        }

        Line(block, "Stuck", Stuck(standing, false));
    }

    /// <summary>The "Now:" line for the standing's current objective, with its step, how-to and reason; null when it has none.</summary>
    public static string? NowLine(AdventureStanding standing)
    {
        ArgumentNullException.ThrowIfNull(standing);

        if (standing.CurrentBeat is not { } current || standing.CurrentObjective is not { } step)
        {
            return null;
        }

        var function = string.IsNullOrWhiteSpace(current.Function) ? string.Empty : $" ({current.Function})";
        var steps = standing.StepsOf(standing.Current).Count;
        var place = steps > 1 ? $", step {standing.CurrentStep + 1} of {steps}" : string.Empty;
        var reason = standing.CurrentReason is { } why ? $" Reason: {why}" : string.Empty;
        var how = step.Trigger.Kind switch
        {
            TriggerKind.Rescue => $" {step.Trigger.RescueHowTo()}",
            TriggerKind.Bond => $" {AdventureTrigger.BondWhere}",
            TriggerKind.Mission or TriggerKind.MissionTaken when MissionHowTo.For(step.Trigger.MissionFamily) is { } line => $" {line}{(MissionHowTo.StatesLine(step.Trigger.MissionFamily) is { } states ? " " + states : string.Empty)}",
            _ => string.Empty,
        };

        var ship = step.Trigger.ShipSaid() is { } aboard ? $" {aboard}" : string.Empty;

        return $"Now: {current.Title}{function}{place}: waiting to {step.Trigger.Describe()}.{how}{ship}{reason}".Trim();
    }

    /// <summary>The "Now:" line of the running story's chapter among <paramref name="standings"/>, or null.</summary>
    public static string? StoryNowLine(IReadOnlyList<AdventureStanding> standings)
    {
        ArgumentNullException.ThrowIfNull(standings);

        return standings
            .Where(standing => standing.Adventure is { IsActive: true, StoryId: not null } && !standing.IsDone && !standing.IsFailed)
            .Select(NowLine)
            .FirstOrDefault(line => line is not null);
    }

    /// <summary>
    /// What the Commander can do when the objective will not complete, or null when the story has no objective.
    /// <paramref name="byVoice"/> is whether the mark-done phrase reaches a short story.
    /// </summary>
    internal static string? Stuck(AdventureStanding standing, bool byVoice)
    {
        const string Did = "if they did it and the story has not moved, ";

        if (standing.Adventure.Scripted)
        {
            return $"if they did it and the story has not moved, or they cannot do it, say \"{AdventureCapability.MarkDonePhrase}\" or press Mark done "
                + "under NEXT on the story's page. Nothing changes this objective to another.";
        }

        if (standing.IsRefusable)
        {
            return $"{Did}say \"{AdventureCapability.MarkDonePhrase}\" or press Mark done under NEXT on the story's page. To do something else, "
                + $"say \"{AdventureCapability.ChangeObjectivePhrase}\" to say what they would rather do, or "
                + $"\"{AdventureCapability.RefuseBeatPhrase}\" for a different one; or press Change objective or Never ask this under NEXT on the story's page.";
        }

        if (standing.Adventure.StoryId is not null)
        {
            return standing.CurrentBeat is null
                ? null
                : "no phrase changes this objective or marks it done; the scan itself is the only way past it.";
        }

        if (standing.CurrentBeat is null)
        {
            return null;
        }

        return (byVoice ? $"{Did}say \"{AdventureCapability.MarkDonePhrase}\" or press Mark done" : $"{Did}press Mark done")
            + " under NEXT on the short story's page. To do something else, press Change objective or Never ask this there, or Remove to stop it.";
    }

    private static void Line(StringBuilder block, string label, string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        block.AppendLine().Append("  ").Append(label).Append(": ").Append(text.Trim());
    }

    private static string Ago(TimeSpan age) => age.TotalMinutes switch
    {
        < 1 => "just now",
        < 60 => $"{(int)age.TotalMinutes} minutes ago",
        < 1440 => $"{(int)age.TotalHours} hours ago",
        _ => $"{(int)age.TotalDays} days ago",
    };
}
