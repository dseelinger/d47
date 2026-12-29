using D47.Core.Callouts;
using D47.Core.Journal;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace D47.Core.Adventures;

/// <summary>
/// A beat, said when it is reached (Phase 47, "The ship's AI tells it, and the authored beat is the
/// floor").
/// </summary>
public sealed class AdventureCallout(AdventureBook book) : ICallout
{
    public string Id => "adventure";

    public const string KeyPrefix = "adventure.";

    /// <summary>The last part of the opening's key, where a beat's key has its index.</summary>
    public const string Opening = "opening";

    /// <summary>
    /// The short acknowledgement's own prefix, and it is deliberately not <see cref="KeyPrefix"/>
    /// (asked for 2026-08-22).
    /// </summary>
    public const string AckPrefix = "adventure-ack.";

    public const string BackstoryPrefix = "adventure-backstory.";

    public const string CrimePrefix = "adventure-crime.";

    /// <summary>The hand-off after a beat whose line is not the ship's, said by the ship.</summary>
    public const string HandOffPrefix = "adventure-handoff.";

    /// <summary>The hand-off to the next step after a step that is not its beat's last, keyed <c>adventure-step.&lt;story&gt;.&lt;beat&gt;.&lt;step&gt;</c>.</summary>
    public const string StepPrefix = "adventure-step.";

    /// <summary>The line said when a chapter fails, keyed <c>adventure-failed.&lt;story&gt;</c>.</summary>
    public const string FailedPrefix = "adventure-failed.";

    /// <summary>A beat's second or third line, keyed <c>adventure-line.&lt;story&gt;.&lt;beat&gt;.&lt;line&gt;</c>.</summary>
    public const string LinePrefix = "adventure-line.";

    /// <summary>The running total of a counted objective, keyed <c>adventure-progress.&lt;story&gt;.&lt;total&gt;</c>.</summary>
    public const string ProgressPrefix = "adventure-progress.";

    /// <summary>The line said when a chapter ends in an option's ending, keyed <c>adventure-ended.&lt;story&gt;</c>.</summary>
    public const string EndedPrefix = "adventure-ended.";

    /// <summary>
    /// The phrases that choose each option, said as written after the line that offers the choice, keyed
    /// <c>adventure-offer.&lt;story&gt;.&lt;beat&gt;</c> with the beat the choice begins.
    /// </summary>
    public const string OfferPrefix = "adventure-offer.";

    /// <summary>A story character's line about the ship the chapter needs, keyed <c>adventure-ship.&lt;story&gt;.&lt;beat&gt;.&lt;step&gt;</c>, with -1 for the step of a whole beat.</summary>
    public const string ShipPrefix = "adventure-ship.";

    public const string BackstoryLine =
        "The story has turned. Your Backstory still describes where it began, and it is yours to change.";

    /// <summary>Whether the Commander has a Backstory set.</summary>
    public Func<bool> HasBackstory { get; init; } = () => false;

    /// <summary>Whether the Backstory nudge is switched on.</summary>
    public Func<bool> NudgeBackstory { get; init; } = () => true;

    /// <summary>Whether the core aboard is a stock core, whose Narrator tells a failure instead of the ship.</summary>
    public Func<bool> StockCoreAboard { get; set; } = () => false;

    /// <summary>
    /// The cast id of the character who gives a chapter's ship clue, by Commander, standing and the beat whose lines were just
    /// said (-1 for the opening, null for none); null when no character can.
    /// </summary>
    public Func<string?, AdventureStanding, int?, string?> ShipClueSpeaker { get; set; } = (_, _, _) => null;

    /// <summary>Whether a Commander's reached beats wait, unsaid, behind lines that must be said first.</summary>
    public Func<string?, bool> Held { get; init; } = _ => false;

    /// <summary>How long a reached beat waits before it is said.</summary>
    public TimeSpan Settle { get; set; } = TimeSpan.FromSeconds(20);

    public ILogger Log { get; init; } = NullLogger.Instance;

    private readonly List<AdventureMoment> _waiting = [];

    /// <summary>Beats that came due in danger; once clear they say only their hand-off.</summary>
    private readonly HashSet<AdventureMoment> _held = new(ReferenceEqualityComparer.Instance);

    /// <summary>When this session last yielded or queued each choice's offer, and how many times, by commander, story and beat.</summary>
    private readonly Dictionary<string, (DateTimeOffset At, int Times)> _offering = new(StringComparer.Ordinal);

    /// <summary>How often the stories are looked over for a choice whose offer was never said.</summary>
    private static readonly TimeSpan OfferCheck = TimeSpan.FromSeconds(5);

    /// <summary>How long an offer that was yielded may go unrecorded as said before it is offered again.</summary>
    public TimeSpan OfferRetry { get; set; } = TimeSpan.FromMinutes(3);

    /// <summary>How many times a session offers one choice.</summary>
    private const int MostOffers = 3;

    private DateTimeOffset? _offerChecked;

    /// <summary>Missions already warned about this session.</summary>
    private readonly HashSet<long> _warned = [];

    /// <summary>Which stock acknowledgement is next.</summary>
    private int _acks;

    /// <summary>
    /// Which story and which beat an announcement of this family is about, or null if it is not one
    /// (asked for 2026-08-22).
    /// </summary>
    /// <returns>The adventure's key and the beat index, with <c>-1</c> for the opening.</returns>
    public static (string Key, int Beat)? Reached(string? announcementKey)
    {
        // From the right: an adventure's key is the Commander's or a model's and may hold a dot, and the part
        // after the last one is always the beat.
        if (CalloutKey.Split(announcementKey, KeyPrefix, System.Globalization.NumberStyles.Integer) is var (story, beat))
        {
            return (story, beat);
        }

        return CalloutKey.Cut(announcementKey, KeyPrefix) is var (opened, Opening)
            ? (opened, -1)
            : null;
    }

    /// <summary>
    /// Which story, beat and line an announcement is, for a beat's first line (<see cref="KeyPrefix"/>) and its
    /// later ones (<see cref="LinePrefix"/>); null for anything else.
    /// </summary>
    public static (string Key, int Beat, int Line)? Spoken(string? announcementKey)
    {
        if (Reached(announcementKey) is var (key, beat))
        {
            return (key, beat, 0);
        }

        return CalloutKey.Split(announcementKey, LinePrefix, System.Globalization.NumberStyles.Integer) is var (head, line)
               && CalloutKey.Split(head, string.Empty, System.Globalization.NumberStyles.Integer) is var (story, index)
            ? (story, index, line)
            : null;
    }

    /// <summary>The announcement key of the offer of the choice that begins beat <paramref name="beat"/> of story <paramref name="key"/>.</summary>
    public static string OfferKey(string key, int beat) =>
        CalloutKey.Join(OfferPrefix, key, beat);

    /// <summary>Which story and which beat's choice an offer announcement is, or null for anything else.</summary>
    public static (string Key, int Beat)? Offer(string? announcementKey)
    {
        return CalloutKey.Split(announcementKey, OfferPrefix, System.Globalization.NumberStyles.Integer);
    }

    /// <summary>
    /// Queues, due now, the lines offering each choice with no offer recorded as said, unless a line of that story is waiting, the offer
    /// was yielded or queued within <see cref="OfferRetry"/>, or this session has offered it <see cref="MostOffers"/> times.
    /// </summary>
    private void OfferAgain(CalloutContext context, string? commander)
    {
        var who = commander ?? AdventureStore.NoCommander;

        foreach (var standing in book.Audible(commander, context.Now))
        {
            if (standing is not { InChoice: true, CurrentStep: 0, OpenChoice: null })
            {
                continue;
            }

            var key = standing.Adventure.Key;
            var offer = StoryOffer(who, key, standing.Current);
            var last = _offering.GetValueOrDefault(offer);

            if (_waiting.Any(moment => moment.FrontierId == who && moment.Adventure.Key == key)
                || last.Times >= MostOffers
                || (last.Times > 0 && context.Now - last.At < OfferRetry))
            {
                continue;
            }

            _offering[offer] = (context.Now, last.Times + 1);
            Log.LogInformation("Offering the choice in beat {Beat} of {Story} again", standing.Current + 1, key);
            _waiting.Add(new AdventureMoment(who, standing.Adventure, standing.Current - 1, context.Now - Settle));
        }
    }

    /// <summary>Notes that the offer of a choice was yielded now, so it is not offered again before <see cref="OfferRetry"/>.</summary>
    private void Offering(string commander, string key, int beat, DateTimeOffset now)
    {
        var offer = StoryOffer(commander, key, beat);

        _offering[offer] = (now, Math.Max(_offering.GetValueOrDefault(offer).Times, 1));
    }

    private static string StoryOffer(string commander, string key, int beat) => $"{commander}\n{key}\n{beat.ToString(System.Globalization.CultureInfo.InvariantCulture)}";

    /// <summary>
    /// Says once per mission that a settlement is a crime scene for it: the current beat is an illegal
    /// mission beat and a live mission of that family has this settlement as its target.
    /// </summary>
    private IEnumerable<Announcement> CrimeWarnings(CalloutContext context, string? commander)
    {
        if (context.State is not { } state || state.Missions.Missions.Count == 0)
        {
            yield break;
        }

        foreach (var journalEvent in context.Events)
        {
            if (journalEvent.Kind != "ApproachSettlement"
                || journalEvent.String("Name") is not { Length: > 0 } settlement
                || journalEvent.Named("StationGovernment") is not { Length: > 0 } government
                || government[0] == '$')
            {
                continue;
            }

            var families = book.Active(commander)
                .Where(standing => !book.IsSilenced(commander, standing.Adventure, context.Now))
                .Select(standing => standing.CurrentTrigger)
                .Where(trigger => trigger is { Kind: TriggerKind.Mission or TriggerKind.MissionTaken } && MissionFamilies.IsIllegal(trigger.MissionFamily))
                .Select(trigger => trigger!.MissionFamily)
                .ToList();

            var targets = state.Missions.Missions
                .Where(mission => string.Equals(mission.DestinationStation, settlement, StringComparison.OrdinalIgnoreCase)
                    && families.Any(family => MissionFamilies.Counts(family, mission.Name))
                    && !_warned.Contains(mission.Id))
                .ToList();

            if (targets.Count == 0)
            {
                continue;
            }

            _warned.UnionWith(targets.Select(mission => mission.Id));

            yield return new Announcement(
                $"{CrimePrefix}{targets[0].Id.ToString(System.Globalization.CultureInfo.InvariantCulture)}",
                $"{settlement} is run by a {government} faction. This job is a crime here.")
            {
                Urgency = CalloutUrgency.Routine,
            };
        }
    }

    /// <summary>The stock line, then what the Commander did when the trigger names it.</summary>
    private static string Acknowledgement(AdventureMoment moment, int index)
    {
        var stock = AdventureAcks.Pick(index);
        var steps = moment.Adventure.Beats[moment.Beat].StepsWith(moment.Chosen);
        var trigger = moment.Step is { } step ? steps.ElementAtOrDefault(step)?.Trigger : steps.LastOrDefault()?.Trigger;

        return trigger?.Done() is { } done ? $"{stock} {done}" : stock;
    }

    /// <summary>
    /// The nearest need the ship aboard lacks, said by a story character after the opening or a hand-off to a place. None in a
    /// short story, with no character to say it, or when the story is no longer on the objective this moment hands over to.
    /// </summary>
    private IEnumerable<Announcement> ShipClue(AdventureMoment moment, CalloutContext context, bool saidLines)
    {
        var next = (moment.IsStep ? moment.NextStep : moment.Next?.Steps.ElementAtOrDefault(0))?.Trigger;

        if (moment.Adventure.StoryId is null
            || (!moment.IsOpening && next?.Kind is not (TriggerKind.Arrive or TriggerKind.Dock or TriggerKind.Land or TriggerKind.Scan))
            || book.Standing(moment.FrontierId, moment.Adventure.Key) is not { } standing
            || standing.CurrentTrigger != next)
        {
            yield break;
        }

        var held = context.State is { } state && (state.Identity.FrontierId ?? AdventureStore.NoCommander) == moment.FrontierId
            ? Stories.ChapterActivities.Held(state.Ranks, state.Ship, odyssey: false)
            : Stories.ActivityGate.None;

        if (Stories.ShipClues.Lacking(Stories.ShipClues.Of(standing), held) is not { } need
            || ShipClueSpeaker(moment.FrontierId, standing, saidLines ? moment.Beat : null) is not { } castId)
        {
            yield break;
        }

        yield return new Announcement(CalloutKey.Join(ShipPrefix, moment.Adventure.Key, moment.Beat, moment.Step ?? -1), Stories.ShipClues.Said(need))
        {
            Urgency = CalloutUrgency.Routine,
            Voice = Audio.VoiceRole.Crew,
            Cast = castId,
            Variant = moment.Beat,
            WhileAnotherFlies = moment.IsOpening,
        };
    }

    public IEnumerable<Announcement> Examine(CalloutContext context)
    {
        var commander = context.State?.Identity.FrontierId;

        foreach (var journalEvent in context.Events)
        {
            book.Observe(journalEvent, commander);
        }

        var reached = book.Drain();

        // While another Commander flies, a chapter's opening is still said when the chapter is written; nothing in
        // the game caused it. Every other beat is dropped.
        var openingsOnly = context.IsPriming && context.AnotherFlying;

        // Priming folds the backlog into the standings and announces none of it — a beat that fired two hours
        // ago is in the past, and the context block already says so. Each dropped beat stops its wait.
        if (context.IsPriming && !openingsOnly)
        {
            foreach (var moment in reached)
            {
                book.Quiet(moment.FrontierId, moment.Adventure.Key);
            }

            yield break;
        }

        foreach (var moment in reached)
        {
            if (moment.IsProgress)
            {
                if (!openingsOnly && !book.IsSilenced(moment.FrontierId, moment.Adventure, context.Now))
                {
                    _waiting.RemoveAll(other => other.IsProgress && SameStory(other, moment));
                    _waiting.Add(moment with { At = context.Now });
                }

                continue;
            }

            // A beat, step or failure ends the objective a waiting total was about.
            _waiting.RemoveAll(other => other.IsProgress && SameStory(other, moment));

            if (book.IsSilenced(moment.FrontierId, moment.Adventure, context.Now) || (openingsOnly && !moment.IsOpening))
            {
                book.Quiet(moment.FrontierId, moment.Adventure.Key);
                continue;
            }

            // Stamped with the tick rather than the journal's time, so the settle is measured from when d47
            // learned of it rather than from a timestamp that may be a file flush behind.
            _waiting.RemoveAll(other => other.IsStep && other.FrontierId == moment.FrontierId && other.Adventure.Key == moment.Adventure.Key && other.Position < moment.Position);
            _waiting.Add(moment with { At = context.Now });

            // And the acknowledgement, now, with no settle: <see cref="AdventureAcks"/>, in the core's words or as written.
            if (!moment.IsOpening && !moment.IsFailure && !context.InOperation)
            {
                yield return new Announcement($"{AckPrefix}{moment.Adventure.Key}.{moment.Beat}{(moment.Step is { } step ? "." + step.ToString(System.Globalization.CultureInfo.InvariantCulture) : string.Empty)}", Acknowledgement(moment, _acks++))
                {
                    Urgency = CalloutUrgency.Routine,
                };
            }
        }

        foreach (var warning in openingsOnly || context.InOperation ? Enumerable.Empty<Announcement>() : CrimeWarnings(context, commander))
        {
            yield return warning;
        }

        if (!openingsOnly && !context.InOperation && (_offerChecked is not { } checkedAt || context.Now - checkedAt >= OfferCheck))
        {
            _offerChecked = context.Now;
            OfferAgain(context, commander);
        }

        if (_waiting.Count == 0)
        {
            yield break;
        }

        var inDanger = context.Status.IsKnown
                       && (context.Status.Has(StatusFlags.InDanger) || context.Status.Has(StatusFlags.BeingInterdicted));

        var due = _waiting
            .Where(moment => !context.InOperation && (moment.IsOpening || moment.IsFailure || moment.IsProgress || context.Now - moment.At >= Settle) && !Held(moment.FrontierId))
            .ToList();

        foreach (var moment in due)
        {
            // A total waits out danger, and behind a beat of its story that is still to be said.
            if (moment.IsProgress)
            {
                if (inDanger || _waiting.Any(other => !other.IsProgress && SameStory(other, moment)))
                {
                    continue;
                }

                _waiting.Remove(moment);

                if (!book.IsSilenced(moment.FrontierId, moment.Adventure, context.Now))
                {
                    yield return new Announcement(moment.Key, moment.Line)
                    {
                        Urgency = CalloutUrgency.Routine,
                    };
                }

                continue;
            }

            if (inDanger && !moment.IsOpening)
            {
                if (_held.Add(moment))
                {
                    Log.LogInformation("Holding beat {Beat} of {Story} until the ship is out of danger", moment.Beat, moment.Adventure.Key);
                }

                continue;
            }

            _waiting.Remove(moment);
            var wasHeld = _held.Remove(moment);

            if (book.IsSilenced(moment.FrontierId, moment.Adventure, context.Now) || (openingsOnly && !moment.IsOpening))
            {
                book.Quiet(moment.FrontierId, moment.Adventure.Key);
                continue;
            }

            // A beat that offers a choice, and a chapter's ending, are said in full once clear.
            if (wasHeld && !moment.OffersChoice && !moment.IsEnding)
            {
                var superseded = _waiting.Any(other => other.FrontierId == moment.FrontierId
                    && other.Adventure.Key == moment.Adventure.Key
                    && other.Position > moment.Position);

                if (superseded || moment.HandOff is not { } held)
                {
                    book.Quiet(moment.FrontierId, moment.Adventure.Key);
                    continue;
                }

                yield return new Announcement(moment.IsStep ? moment.Key : $"{HandOffPrefix}{moment.Key[KeyPrefix.Length..]}", held)
                {
                    Urgency = CalloutUrgency.Routine,
                    Voice = Audio.VoiceRole.Narrator,
                };

                foreach (var clue in ShipClue(moment, context, saidLines: false))
                {
                    yield return clue;
                }

                continue;
            }

            if (moment.IsEnding)
            {
                // Nothing records an ending's line as told, so it stops the wait as it is queued.
                book.Quiet(moment.FrontierId, moment.Adventure.Key);

                var narrated = StockCoreAboard();

                yield return new Announcement(moment.Key, moment.Reason ?? $"{moment.Adventure.Name} has ended.")
                {
                    Urgency = CalloutUrgency.Routine,
                    Voice = narrated ? Audio.VoiceRole.Narrator : Audio.VoiceRole.ShipAi,
                };

                continue;
            }

            if (moment.IsStep)
            {
                if (moment.HandOff is { } next)
                {
                    yield return new Announcement(moment.Key, next)
                    {
                        Urgency = CalloutUrgency.Routine,
                        Voice = Audio.VoiceRole.Narrator,
                    };

                    foreach (var clue in ShipClue(moment, context, saidLines: false))
                    {
                        yield return clue;
                    }
                }

                continue;
            }

            if (moment.IsFailure)
            {
                var narrated = StockCoreAboard();

                yield return new Announcement(
                    moment.Key,
                    narrated ? $"The chapter failed. {moment.Reason}" : $"This chapter has failed. {moment.Reason}")
                {
                    Urgency = CalloutUrgency.Routine,
                    Voice = narrated ? Audio.VoiceRole.Narrator : Audio.VoiceRole.ShipAi,
                };

                continue;
            }

            // The hand-off is its own announcement, narrated as written; an offer's phrases are another, which no model rewords.
            var lines = moment.Lines;
            var offers = moment.OffersChoice;

            for (var index = 0; index < lines.Count; index++)
            {
                yield return new Announcement(moment.LineKey(index), lines[index].Text)
                {
                    Urgency = CalloutUrgency.Routine,

                    // The beat index rides along so the brief can say which this is without parsing the key; the
                    // opening is -1.
                    Variant = moment.Beat,
                    WhileAnotherFlies = moment.IsOpening,
                };
            }

            if (offers && moment.HandOff is { } offer)
            {
                Offering(moment.FrontierId, moment.Adventure.Key, moment.Beat + 1, context.Now);

                yield return new Announcement(OfferKey(moment.Adventure.Key, moment.Beat + 1), offer)
                {
                    Urgency = CalloutUrgency.Routine,
                    WhileAnotherFlies = moment.IsOpening,
                };
            }
            else if (lines.Count > 0 && moment.HandOff is { } handOff)
            {
                yield return new Announcement($"{HandOffPrefix}{moment.Key[KeyPrefix.Length..]}", handOff)
                {
                    Urgency = CalloutUrgency.Routine,
                    Voice = Audio.VoiceRole.Narrator,
                    WhileAnotherFlies = moment.IsOpening,
                };
            }

            if (lines.Count > 0)
            {
                foreach (var clue in ShipClue(moment, context, saidLines: true))
                {
                    yield return clue;
                }
            }

            if (!moment.IsOpening
                && moment.Beat < moment.Adventure.Beats.Count
                && AdventureStanding.IsTurning(moment.Adventure.Beats[moment.Beat].Function)
                && NudgeBackstory()
                && HasBackstory())
            {
                yield return new Announcement($"{BackstoryPrefix}{moment.Adventure.Key}.{moment.Beat}", BackstoryLine)
                {
                    Urgency = CalloutUrgency.Routine,
                };
            }
        }
    }

    private static bool SameStory(AdventureMoment moment, AdventureMoment other) =>
        moment.FrontierId == other.FrontierId && moment.Adventure.Key == other.Adventure.Key;
}
