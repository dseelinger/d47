using System.Globalization;
using System.Text;
using D47.Core.Audio;
using D47.Core.Callouts;

namespace D47.Core.Stories;

/// <summary>
/// A clue that is due: the story it belongs to, its place in the hidden layer, the clues first and then the finale lines, and
/// whether it is a finale line.
/// </summary>
public sealed record StoryClueDue(string StoryId, int Index, bool Finale = false);

/// <summary>Where a story stands in its beat sheet.</summary>
public enum StoryStage
{
    ActOne,
    BreakIntoTwo,
    FunAndGames,
    Midpoint,
    BadGuysCloseIn,
    AllIsLost,
    DarkNightOfTheSoul,
    Finale,
}

/// <summary>Where a beat stands against the story's current stage.</summary>
public enum StoryBeatState
{
    Reached,
    Current,
    Later,
}

/// <summary>A beat on the story's sheet: its key, name, 1-based number in story order and state.</summary>
public sealed record StoryBeatStanding(string Key, string Name, int Number, StoryBeatState State);

/// <summary>When the hidden layer's clues are spoken, and the hidden layer as every speaker reads it.</summary>
public static class StoryClues
{
    /// <summary>Whether the Narrator speaks a clue: always while the core aboard is stock, otherwise when the Narrator is on.</summary>
    public static bool Narrated(Persona.Persona? core, bool narratorOn) => core?.Stock == true || narratorOn;

    /// <summary>
    /// Whether a speaker reads the hidden layer: the ship AI unless it is a stock core, hired crew, the Narrator, story
    /// cast, scene chatter and the chapter writer. Real comms NPCs, invented strangers, the targeted pilot and custom
    /// characters read none.
    /// </summary>
    public static bool ReadsHiddenStory(VoiceRole speaker, Persona.Persona core)
    {
        ArgumentNullException.ThrowIfNull(core);

        return !(speaker == VoiceRole.ShipAi && core.Stock);
    }

    /// <summary>Limits a cast member to what their character would know at this point in the story.</summary>
    public const string CastKnowledge =
        "You know the secret and the ending only as far as your character would at this point in the story. The "
        + "clues given so far are the furthest the story has reached.";

    /// <summary>The hidden layer for a cast member: <paramref name="brief"/> with <see cref="CastKnowledge"/>, or null when there is none.</summary>
    public static string? ForCast(string? brief) =>
        string.IsNullOrWhiteSpace(brief) ? null : $"{brief}{Environment.NewLine}{CastKnowledge}";

    /// <summary>The rule every speaker of a hidden story follows.</summary>
    public const string Rule =
        "Hint at it; never state it. You may mislead the Commander about the story, never about the game: fuel, "
        + "cargo, credits, routes, rank and danger are always as the game state gives them.";

    /// <summary>
    /// The clue the running story owes the Commander now, or null. A clue before the finale is due when
    /// <paramref name="chapterDone"/>, the current chapter is finished, and that chapter came after
    /// <see cref="Story.ClueChapter"/>; in a Goals story it also waits for <paramref name="goals"/>, the overall Goals
    /// progress, to reach its <see cref="GoalsThreshold"/>. A finale clue is due as its chapter begins.
    /// <paramref name="goals"/> is read last, only for a Goals story, and none counts as 0.
    /// </summary>
    public static StoryClueDue? Due(Story story, bool chapterDone, Func<double>? goals = null)
    {
        ArgumentNullException.ThrowIfNull(story);

        if (story.State != StoryState.Running)
        {
            return null;
        }

        var pacing = story.Pacing;

        if (story.FinaleChapter is { } finale)
        {
            return story.CluesGiven < pacing.Clues + Math.Min(finale, pacing.FinaleChapters)
                ? new StoryClueDue(story.Id, story.CluesGiven, Finale: true)
                : null;
        }

        if (!chapterDone
            || story.CluesGiven >= pacing.Clues
            || story.BeaconScanAt is null
            || story.Chapters.Count <= (story.ClueChapter ?? 0)
            || (story.GoalsAtPick is not null && GoalsHeld(story, story.CluesGiven, goals?.Invoke() ?? 0)))
        {
            return null;
        }

        return new StoryClueDue(story.Id, story.CluesGiven);
    }

    /// <summary>
    /// The overall Goals progress a Goals story's clue before the finale waits for, by its 0-based index: even steps
    /// from <see cref="Story.GoalsAtPick"/> to 1, the last step left to the finale. 0 for any other story.
    /// </summary>
    public static double GoalsThreshold(Story story, int index)
    {
        ArgumentNullException.ThrowIfNull(story);

        return story.GoalsAtPick is { } start
            ? start + ((1 - start) * (index + 1) / (story.Pacing.Clues + 1))
            : 0;
    }

    /// <summary>Whether <paramref name="goals"/>, the overall Goals progress, is short of the clue's <see cref="GoalsThreshold"/>; reaching it counts.</summary>
    public static bool GoalsHeld(Story story, int index, double goals) => goals < GoalsThreshold(story, index) - 1e-9;

    /// <summary>
    /// Whether the next chapter written opens the finale: every clue before the finale given, and in a Goals story
    /// <paramref name="goalsDone"/>, every Goal done.
    /// </summary>
    public static bool FinaleDue(Story story, bool goalsDone = false)
    {
        ArgumentNullException.ThrowIfNull(story);

        return story.FinaleFrom is null
            && story.CluesGiven >= story.Pacing.Clues
            && story.BeaconScanAt is not null
            && (story.GoalsAtPick is null || goalsDone);
    }

    /// <summary>Whether the story's last finale chapter is under way and its clue given, so the story finishes when the chapter does.</summary>
    public static bool AtTheEnd(Story story)
    {
        ArgumentNullException.ThrowIfNull(story);

        return story.FinaleChapter >= story.Pacing.FinaleChapters && story.CluesGiven >= story.Pacing.Lines;
    }

    /// <summary>
    /// Where the story stands in its beat sheet: act one before the beacon scan, and for chapter one after a narrated
    /// or remembered scan unless a jump has passed act one, then by the clues given.
    /// </summary>
    public static StoryStage Stage(Story story)
    {
        ArgumentNullException.ThrowIfNull(story);

        if (story.FinaleChapter is not null)
        {
            return StoryStage.Finale;
        }

        if (story.BeaconScanAt is null || story is { OpenedAfterScan: true, Chapters.Count: 0, ClueChapter: not 0 })
        {
            return StoryStage.ActOne;
        }

        var stages = story.Pacing.Stages;

        return stages[Math.Clamp(story.CluesGiven, 0, stages.Count - 1)];
    }

    /// <summary>A stage as the chapter writer is told it and the Goals page shows it.</summary>
    public static string StageName(StoryStage stage) => stage switch
    {
        StoryStage.ActOne => "Act one",
        StoryStage.BreakIntoTwo => "Break into Two",
        StoryStage.FunAndGames => "Fun and Games",
        StoryStage.Midpoint => "Midpoint",
        StoryStage.BadGuysCloseIn => "Bad Guys Close In",
        StoryStage.AllIsLost => "All Is Lost",
        StoryStage.DarkNightOfTheSoul => "Dark Night of the Soul",
        _ => "Finale",
    };

    /// <summary>A beat's name as the Story bench shows it, by its sealed key; the key itself when unknown.</summary>
    public static string BeatName(string key) => key switch
    {
        "openingImage" => "Opening Image",
        "themeStated" => "Theme Stated",
        "setUp" => "Set-Up",
        "catalyst" => "Catalyst",
        "debate" => "Debate",
        "breakIntoTwo" => "Break into Two",
        "bStory" => "B Story",
        "funAndGames" => "Fun and Games",
        "midpoint" => "Midpoint",
        "badGuysCloseIn" => "Bad Guys Close In",
        "allIsLost" => "All Is Lost",
        "darkNightOfTheSoul" => "Dark Night of the Soul",
        "breakIntoThree" => "Break into Three",
        "finale" => "Finale",
        "finalImage" => "Final Image",
        _ => key,
    };

    /// <summary>
    /// Every beat the story's length has, in story order, each reached, current or later. A beat belongs to the first
    /// stage that hands it out; <c>finalImage</c> belongs to the last finale chapter. Names only, never the beat's line.
    /// </summary>
    public static IReadOnlyList<StoryBeatStanding> BeatSheet(Story story)
    {
        ArgumentNullException.ThrowIfNull(story);

        var pacing = story.Pacing;
        var stage = Stage(story);
        var firstStage = new Dictionary<string, StoryStage>(StringComparer.Ordinal);

        foreach (var each in Enum.GetValues<StoryStage>())
        {
            foreach (var key in BeatKeys(pacing, each, true, pacing.FinaleChapters))
            {
                firstStage.TryAdd(key, each);
            }
        }

        var now = stage == StoryStage.Finale
            ? BeatKeys(pacing, stage, true, story.FinaleChapter).ToHashSet(StringComparer.Ordinal)
            : [.. BeatKeys(pacing, stage, true, null)];
        var have = pacing.BeatKeys.ToHashSet(StringComparer.Ordinal);
        var sheet = new List<StoryBeatStanding>();

        foreach (var key in StoryBeats.Keys.Where(have.Contains))
        {
            var own = firstStage[key];
            var state = own < stage
                ? StoryBeatState.Reached
                : own == stage && now.Contains(key) ? StoryBeatState.Current : StoryBeatState.Later;

            sheet.Add(new StoryBeatStanding(key, BeatName(key), sheet.Count + 1, state));
        }

        return sheet;
    }

    /// <summary>The beat-sheet lines of the beats <paramref name="keys"/> names, in story order.</summary>
    public static IReadOnlyList<(string Key, string Line)> Beats(StoryBeats beats, IReadOnlyList<string> keys)
    {
        ArgumentNullException.ThrowIfNull(beats);

        return
        [
            .. beats.All
                .Where(beat => keys.Contains(beat.Key, StringComparer.Ordinal) && !string.IsNullOrWhiteSpace(beat.Line))
                .Select(beat => (beat.Key, beat.Line!)),
        ];
    }

    /// <summary>
    /// The sealed keys of the beats of a stage. Act one stops before <c>breakIntoTwo</c> while the
    /// beacon is out of reach; the last finale chapter adds <c>finalImage</c>. A short sheet has only the beats of
    /// the stages its length reaches. A <paramref name="laterActOne"/> chapter skips the act-one beats an earlier
    /// chapter had, down to the last one when none follow.
    /// </summary>
    public static IReadOnlyList<string> BeatKeys(StoryPacing pacing, StoryStage stage, bool beaconInReach, int? finaleChapter, bool laterActOne = false)
    {
        ArgumentNullException.ThrowIfNull(pacing);

        if (laterActOne && stage == StoryStage.ActOne)
        {
            var all = BeatKeys(pacing, stage, beaconInReach, finaleChapter);
            var firstOnly = new[] { "openingImage", "themeStated", "setUp", "catalyst" };
            var rest = all.Where(key => !firstOnly.Contains(key, StringComparer.Ordinal)).ToList();

            return rest.Count > 0 ? rest : [all[^1]];
        }

        var last = finaleChapter >= pacing.FinaleChapters;

        if (!pacing.FullSheet)
        {
            return stage switch
            {
                StoryStage.ActOne when beaconInReach => ["openingImage", "catalyst", "breakIntoTwo"],
                StoryStage.ActOne => ["openingImage", "catalyst"],
                StoryStage.BreakIntoTwo => ["breakIntoTwo"],
                StoryStage.FunAndGames => ["funAndGames"],
                StoryStage.Midpoint => ["midpoint"],
                StoryStage.AllIsLost => ["allIsLost"],
                StoryStage.Finale when last => ["finale", "finalImage"],
                StoryStage.Finale => ["finale"],
                _ => [],
            };
        }

        return stage switch
        {
            StoryStage.ActOne when beaconInReach => ["openingImage", "themeStated", "setUp", "catalyst", "debate", "breakIntoTwo"],
            StoryStage.ActOne => ["openingImage", "themeStated", "setUp", "catalyst", "debate"],
            StoryStage.BreakIntoTwo => ["breakIntoTwo", "bStory"],
            StoryStage.FunAndGames => ["bStory", "funAndGames"],
            StoryStage.Midpoint => ["midpoint"],
            StoryStage.BadGuysCloseIn => ["badGuysCloseIn"],
            StoryStage.AllIsLost => ["allIsLost"],
            StoryStage.DarkNightOfTheSoul => ["darkNightOfTheSoul"],
            _ when last => ["breakIntoThree", "finale", "finalImage"],
            _ => ["breakIntoThree", "finale"],
        };
    }

    /// <summary>
    /// The sealed keys of the beats a chapter is handed: <see cref="BeatKeys"/>, and before those, for a finale's first
    /// chapter that directly follows the last clue's, the beats of the stage that clue led to.
    /// </summary>
    public static IReadOnlyList<string> ChapterBeatKeys(
        Story story, StoryStage stage, bool beaconInReach, int? finaleChapter, int? finaleFrom, bool laterActOne = false)
    {
        ArgumentNullException.ThrowIfNull(story);

        var pacing = story.Pacing;
        var keys = BeatKeys(pacing, stage, beaconInReach, finaleChapter, laterActOne);

        return finaleChapter == 1 && finaleFrom - 1 <= story.ClueChapter
            ? [.. BeatKeys(pacing, pacing.Stages[^1], true, null), .. keys]
            : keys;
    }

    /// <summary>The text of the clue at <paramref name="index"/> in a story paced by <paramref name="pacing"/>: the clues, then the finale lines.</summary>
    public static string? Text(StorySecret secret, StoryPacing pacing, int index) => Line(secret, pacing, index)?.Text;

    /// <summary>The clue at <paramref name="index"/>, with its speaker: the clues, then the finale lines.</summary>
    public static StoryLine? Line(StorySecret secret, StoryPacing pacing, int index)
    {
        ArgumentNullException.ThrowIfNull(secret);
        ArgumentNullException.ThrowIfNull(pacing);

        return index < pacing.Clues
            ? secret.Clues.ElementAtOrDefault(index)
            : secret.Finale.ElementAtOrDefault(index - pacing.Clues);
    }

    /// <summary>The hidden layer as those who read it are given it.</summary>
    public static string Brief(Story story, StorySecret secret)
    {
        ArgumentNullException.ThrowIfNull(story);
        ArgumentNullException.ThrowIfNull(secret);

        var text = new StringBuilder();
        text.AppendLine(
            $"The hidden story of \"{story.Title}\", the stock story the Commander is playing. They do not know it; "
            + "you do.");
        text.AppendLine(Rule);
        text.AppendLine(PlainWords.Rule);
        StoryCard.Line(text, "The secret", secret.Secret);
        StoryCard.Line(text, "Where it ends", secret.End);

        var given = Enumerable.Range(0, Math.Min(story.CluesGiven, story.Pacing.Lines))
            .Select(index => Text(secret, story.Pacing, index))
            .Where(clue => !string.IsNullOrWhiteSpace(clue))
            .ToList();

        if (given.Count == 0)
        {
            text.AppendLine("The Commander has had no clue yet. Bring in none of your own.");
        }
        else
        {
            text.AppendLine("The clues the Commander has had, which you may echo. Bring in no other:");

            for (var at = 0; at < given.Count; at++)
            {
                text.AppendLine($"{(at + 1).ToString(CultureInfo.InvariantCulture)}. {given[at]}");
            }
        }

        return text.ToString().TrimEnd();
    }

    /// <summary>What the model is asked to write when a cast member of the story speaks a clue.</summary>
    public static FlavourBrief Speaking(string clue, string name, string? who) => new()
    {
        Speaker = $"You are {name}, a character in the stock story the Commander is playing. {who} {StorySpeaker.MannerRule}".TrimEnd(),
        Instruction =
            $"Say one line to the Commander as {name}, in {name}'s own words, carrying a clue to the hidden story as a "
            + "detail they could miss. Hint at what it points to; never state it. One to three sentences. Do not give "
            + $"advice. The clue: \"{clue}\"",
        NeedsPersona = false,
        NeedsGameState = true,
        NeedsAboutMe = false,
        NeedsScenario = false,
        NeedsStory = false,
    };

    /// <summary>What the model is asked to write when a clue is spoken.</summary>
    public static FlavourBrief Speaking(string clue, bool narrated) => narrated
        ? FlavourBriefs.Narration with
        {
            Instruction =
                FlavourBriefs.Narration.Instruction
                + " Let this narration carry a clue to the hidden story, as a detail the Commander could miss. "
                + $"Hint at what it points to; never state it. The clue: \"{clue}\"",
        }
        : new FlavourBrief
        {
            Instruction =
                "Pass the Commander a clue to the hidden story, in your own voice, as something they could miss. "
                + "Hint at what it points to; never state it. One to three sentences. Do not ask a question and do "
                + $"not give advice. The clue: \"{clue}\"",
            NeedsPersona = true,
            NeedsGameState = true,
            NeedsAboutMe = true,
            NeedsScenario = true,
            NeedsStory = true,
        };
}
