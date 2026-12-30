using System.Runtime.CompilerServices;
using D47.Core.Capabilities;
using D47.Core.Configuration;
using D47.Core.Listening;
using Microsoft.Extensions.Logging;

namespace D47.Core.Conversation;

public enum TurnRoute
{
    /// <summary>Answered by the model-free keyword router.</summary>
    KeywordRouter,

    /// <summary>A settings change made by the model-free router.</summary>
    SettingCommand,

    /// <summary>A game action performed by the model-free router from a declared phrase.</summary>
    ActionCommand,

    /// <summary>An answer to the offer d47 left standing.</summary>
    Offer,

    /// <summary>Answered by the language model.</summary>
    Model,

    /// <summary>Nothing could answer it.</summary>
    NoCapability,

    /// <summary>Spoken on comms to a carrier character or a custom character beyond comms range.</summary>
    CarrierOutOfRange,

    /// <summary>Spoken on comms with no one on the selected channel to answer.</summary>
    NoOneOnComms,
}

public enum TurnOutcome
{
    Answered,

    /// <summary>An explicit result, not a score.</summary>
    Unsure,

    Failed,

    /// <summary>The model reached the output ceiling before it finished answering.</summary>
    Truncated,
}

public sealed record TurnResult(
    TurnOutcome Outcome,
    TurnRoute Route,
    string Text,
    ThinkingEffort? Effort,
    TurnCost? Cost,
    string? Model = null,
    PageRef? Page = null,
    IReadOnlyList<string>? Pictures = null);

public abstract record TurnEvent
{
    private TurnEvent()
    {
    }

    /// <summary>The turn is answered by someone other than the ship's AI. Emitted before any text.</summary>
    /// <param name="Cast">The id of the running story's cast member answering, or null.</param>
    /// <param name="Voice">The speaker's own voice, or null for their role's.</param>
    /// <param name="Picture">The picture name the reply is shown with, or null to choose one by role.</param>
    /// <param name="HeardAs">The incoming message a comms speaker's reply is voiced as, or null.</param>
    public sealed record Addressed(D47.Core.Audio.VoiceRole Role, string Name, double Signal, string? Cast = null, Characters.CharacterVoice? Voice = null, string? Picture = null, Callouts.Announcement? HeardAs = null, bool InCabin = false) : TurnEvent;

    /// <summary>Emitted as soon as routing is decided, before any work.</summary>
    public sealed record Routed(TurnRoute Route, ThinkingEffort? Effort) : TurnEvent;

    public sealed record TextDelta(string Text) : TurnEvent;

    /// <summary>The English of the reply the next <see cref="TextDelta"/> speaks in another language. Emitted before that delta.</summary>
    public sealed record Translation(string Text) : TurnEvent;

    public sealed record ThinkingDelta(string Text) : TurnEvent;

    /// <summary>About to try again after a transient failure.</summary>
    public sealed record Retrying(int Attempt, int Of, TimeSpan Wait, string Because) : TurnEvent;

    /// <summary>A tool the model asked for is about to run.</summary>
    public sealed record ToolStarted(string Tool) : TurnEvent;

    /// <summary>A tool the model asked for has finished.</summary>
    public sealed record ToolFinished(string Tool, bool Succeeded) : TurnEvent;

    public sealed record Completed(TurnResult Result) : TurnEvent;
}

/// <summary>One turn, start to finish.</summary>
public sealed class TurnLoop(
    CapabilityRegistry capabilities,
    KeywordRouter keywordRouter,
    LlmAvailabilityState availability,
    SpendTracker spend,
    PriceTable prices,
    ILogger<TurnLoop> logger,
    ILlmProvider? provider = null,
    string? model = null,
    SettingsService? settings = null,
    ITurnClock? clock = null,
    OfferWindow? offers = null)
{
    private readonly ITurnClock _clock = clock ?? SystemTurnClock.Instance;

    private List<ConversationMessage> _history = [];

    private string? _lastModelUsed;

    /// <summary>An offer to learn a phrase, waiting on the Commander's next reply (#169).</summary>
    private (string Said, string Phrase)? _pendingLearn;

    /// <summary>Utterances declined for learning this session, reduced (#169).</summary>
    private readonly HashSet<string> _declinedLearn = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Engineers whose invitation requirement has been offered for a remark this session (#26).</summary>
    private readonly HashSet<int> _quippedEngineers = [];

    /// <summary>A phrase being taught by voice, waiting on the Commander's next reply; null when none is.</summary>
    private Teaching? _teaching;

    /// <summary>When a bare "captain's log" was heard; the next utterance within <see cref="LogHeldFor"/> is the entry.</summary>
    private TimeSpan? _logOpenedAt;

    private static readonly TimeSpan LogHeldFor = TimeSpan.FromMinutes(2);

    /// <summary>True when the words are a captain's log entry, or the entry a bare "captain's log" is holding open.</summary>
    public bool IsLogEntry(string input) =>
        CaptainsLog.CaptainsLogPhrase.Read(input) is CaptainsLog.CaptainsLogReading.Entry
        || (_logOpenedAt is { } openedAt && _clock.Now - openedAt <= LogHeldFor);

    /// <summary>The "did you mean" choices put while a phrase is being taught.</summary>
    private readonly OfferWindow _teachingChoices = new();

    /// <summary>The wording captured so far, and the phrase it will run once that is known.</summary>
    private sealed record Teaching(string? Wording = null, string? Phrase = null);

    /// <summary>Replies that end a teaching exchange at any step.</summary>
    private static readonly HashSet<string> CancelsTeaching =
        new(["cancel", "cancel that", "never mind", "nevermind", "forget it"], StringComparer.OrdinalIgnoreCase);

    /// <summary>Replies that, as the held utterance, save no log entry.</summary>
    private static readonly HashSet<string> CancelsLogEntry =
        new(["cancel", "cancel that", "never mind", "nevermind"], StringComparer.OrdinalIgnoreCase);

    /// <summary>How hard to try before saying so out loud.</summary>
    public RetryPolicy Retry { get; set; } = RetryPolicy.Default;

    /// <summary>
    /// Business the Commander has left open, in one line, or null when there is none (remediation.md
    /// 10, item 10).
    /// </summary>
    public Func<string?>? Standing { get; set; }

    /// <summary>
    /// Told when <see cref="Standing"/>'s line was actually appended, so the thing that wrote it can
    /// decay it (#154).
    /// </summary>
    public Action? StandingSaid { get; set; }

    /// <summary>How many times in one turn the model may ask for tools and be answered.</summary>
    public int MaxToolRounds { get; set; } = 8;

    /// <summary>
    /// Records something d47 said without being asked, so the next turn knows it said it
    /// (remediation.md 17, item 4).
    /// </summary>
    public void Said(string line, string? asked = null) => Record(line, asked, speaker: null);

    /// <summary>Records an exchange the Commander had with an addressed speaker, which the ship's AI overheard.</summary>
    private void Record(string line, string? asked, string? speaker)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return;
        }

        lock (_spokenLock)
        {
            SpokenLine added = new(
                string.IsNullOrWhiteSpace(asked) ? null : asked.Trim(),
                line.Trim(),
                speaker);

            _spoken.Add(added);

            // A Commander who does not ask anything for an hour is not owed every ambient line of it.
            bool SameKind(SpokenLine entry) => entry.Kind == added.Kind;

            while (_spoken.Count(SameKind) > SpokenCarried)
            {
                _spoken.RemoveAt(_spoken.FindIndex(SameKind));
            }
        }
    }

    /// <summary>The block that carries those lines into the turn, and empties itself doing it.</summary>
    private string Spoken()
    {
        List<SpokenLine> said;

        lock (_spokenLock)
        {
            if (_spoken.Count == 0)
            {
                return string.Empty;
            }

            said = [.. _spoken];
            _spoken.Clear();
        }

        List<string> parts = [];

        if (said.Where(entry => entry.Asked is null).ToList() is { Count: > 0 } unprompted)
        {
            parts.Add(
                "Since the last exchange you spoke these lines to the Commander without "
                + "being asked. They are your own words, and the Commander heard them.\n"
                + string.Join('\n', unprompted.Select(entry => $"- {entry.Line}")));
        }

        if (said.Where(entry => entry.Kind == SpokenKind.Exchange).ToList() is { Count: > 0 } exchanges)
        {
            parts.Add(
                "Since the last exchange the Commander asked for these and one of your own "
                + "commands answered, without you being consulted. They are exchanges that "
                + "happened, not lines you spoke unprompted.\n"
                + string.Join(
                    '\n',
                    exchanges.Select(entry =>
                        $"- The Commander said \"{entry.Asked}\", and you answered \"{entry.Line}\"."))
                + $"\nThe last of those — \"{exchanges[^1].Asked}\" — was the Commander's most "
                + "recent request before the words that follow in this message, and they are a "
                + "follow-up to it rather than to any earlier request."
                + "\nEach line above is what was true when you said it, and nothing more. Where a "
                + "tool answers on this turn, its answer is what is true now and replaces anything "
                + "above it — including a refusal, which describes one attempt and never what you "
                + "are able to do.");
        }

        if (said.Where(entry => entry.Kind == SpokenKind.Overheard).ToList() is { Count: > 0 } overheard)
        {
            parts.Add(
                "Since the last exchange the Commander spoke over comms with someone other than you, and "
                + "you overheard it. These are exchanges between the Commander and that speaker, not ones "
                + "you had, and the answers are theirs rather than yours.\n"
                + string.Join(
                    '\n',
                    overheard.Select(entry =>
                        $"- The Commander said \"{entry.Asked}\", and {entry.Speaker} answered \"{entry.Line}\".")));
        }

        return "<said-aloud>\n" + string.Join('\n', parts) + "\n</said-aloud>\n\n";
    }

    private enum SpokenKind
    {
        Unprompted,
        Exchange,
        Overheard,
    }

    /// <summary>
    /// One line spoken, the Commander's own words that asked for it or null where nothing did (#415), and
    /// who answered, or null for d47 itself.
    /// </summary>
    private sealed record SpokenLine(string? Asked, string Line, string? Speaker)
    {
        public SpokenKind Kind =>
            Speaker is not null ? SpokenKind.Overheard
            : Asked is null ? SpokenKind.Unprompted
            : SpokenKind.Exchange;
    }

    /// <summary>How many lines of each kind are carried into the next turn.</summary>
    private const int SpokenCarried = 8;

    /// <summary>How many messages of one persona's transcript are kept (remediation.md 17, item 4).</summary>
    public const int TranscriptKept = 80;

    /// <summary>
    /// How many messages a trim leaves. Trimming in chunks keeps the front of the transcript, and so the
    /// cached history, the same between trims.
    /// </summary>
    public const int TranscriptTrimmedTo = 60;

    /// <summary>A turn with fewer output tokens left than this sends no further request.</summary>
    public const int MinimumRoundOutputTokens = 1024;

    /// <summary>The output tokens a whole turn may use at this effort.</summary>
    public static int OutputCeilingFor(ThinkingEffort effort) =>
        effort is ThinkingEffort.Xhigh or ThinkingEffort.Max ? 16384 : 8192;

    /// <summary>Said after whatever a turn managed before it reached the output ceiling.</summary>
    public const string TruncatedLine = "I ran out of room before I could finish that answer.";

    /// <summary>The sentence that follows <see cref="TruncatedLine"/>, chosen by the effort the turn ran at.</summary>
    public static string TruncatedAdvice(bool supportsEffort, ThinkingEffort effort, ThinkingEffort? ceiling)
    {
        const string OnePartAtATime = "Ask for one part of it at a time.";

        if (!supportsEffort)
        {
            return OnePartAtATime;
        }

        if (ceiling == effort && effort != ThinkingEffortRange.Highest)
        {
            return $"\"Never think harder than this\" is holding me at {ThinkingEffortRange.Name(effort)}.";
        }

        return effort == ThinkingEffortRange.Highest
            ? OnePartAtATime
            : "Ask again and say \"think carefully\", and I'll have more room.";
    }

    /// <summary>
    /// Trims the transcript to <see cref="TranscriptTrimmedTo"/> once it passes <see cref="TranscriptKept"/>,
    /// never leaving a tool call whose result was dropped with it.
    /// </summary>
    private static void Bound(List<ConversationMessage> transcript)
    {
        if (transcript.Count <= TranscriptKept)
        {
            return;
        }

        var cut = transcript.Count - TranscriptTrimmedTo;

        // Forward past any message that would leave a dangling half: a tool result whose call is being
        // dropped, the assistant call it belongs to, and a provider block tied to either.
        while (cut < transcript.Count
               && transcript[cut].Content.Any(part => part is ConversationContent.ToolResult
                                                      or ConversationContent.ToolUse
                                                      or ConversationContent.Opaque))
        {
            cut++;
        }

        // A transcript that is all one enormous tool conversation would otherwise be emptied.
        if (cut >= transcript.Count)
        {
            return;
        }

        transcript.RemoveRange(0, cut);
    }

    private readonly List<SpokenLine> _spoken = [];

    /// <summary>
    /// Callouts are spoken from the tick loop and turns run on their own thread, so the two genuinely
    /// race.
    /// </summary>
    private readonly Lock _spokenLock = new();

    /// <summary>Points the loop at a different transcript.</summary>
    public void UseTranscript(List<ConversationMessage> transcript) => _history = transcript;

    /// <summary>The provider answering turns, or null for none.</summary>
    public ILlmProvider? Provider { get; set; } = provider;

    /// <summary>How the turn running now, or the last one, reached d47.</summary>
    public InputSource Source { get; private set; }

    /// <summary>Which push-to-talk the turn running now, or the last one, was spoken through.</summary>
    public PttTarget Target { get; private set; }

    /// <summary>The pinned model, or null for the provider's own default.</summary>
    public string? Model { get; set; } = model;

    /// <summary>
    /// The model for calls the Commander is not waiting on — ambient remarks, the opening brief, the
    /// gap reaction, the two lore lookups, voice casting (Phase 54).
    /// </summary>
    public string? BackgroundModel { get; set; } = model;

    /// <summary>The model for calls that reason across game data, such as talking through a build.</summary>
    public string? HighModel { get; set; } = model;

    /// <summary>
    /// The least effort a turn may run at, or null for whatever <see cref="EffortRouter"/> answered
    /// (Phase 54).
    /// </summary>
    public ThinkingEffort? EffortFloor { get; set; }

    /// <summary>
    /// The most effort a turn may run at, or null for whatever <see cref="EffortRouter"/> answered
    /// (Phase 54).
    /// </summary>
    public ThinkingEffort? EffortCeiling { get; set; }

    /// <summary>The persona block, or null for "personality off".</summary>
    public string? Persona { get; set; }

    /// <summary>
    /// What this Commander's transcriber reliably gets wrong, applied to a spoken utterance before
    /// anything reads it (#134).
    /// </summary>
    public Func<string, string>? Heard { get; set; }

    /// <summary>
    /// The phrase this Commander has taught d47 an utterance stands for, or null for nothing learned.
    /// Applied to typed and spoken input alike after <see cref="Heard"/>, and only when the phrase is still
    /// in <see cref="KeywordRouter.Book"/> (#169).
    /// </summary>
    public Func<string, string?>? LearnedPhraseFor { get; set; }

    /// <summary>The Frontier id of whoever is flying, or null when none is known (#169).</summary>
    public Func<string?>? CommanderId { get; set; }

    /// <summary>Records that an utterance stands for a phrase, for whoever is flying (#169).</summary>
    public Action<string, string>? LearnPhrase { get; set; }

    /// <summary>
    /// The choices put to the Commander, read before any other route. Shared with a capability that
    /// opens its own offer directly, such as <see cref="Capabilities.Builtin.HelpCapability"/> (#168).
    /// </summary>
    public OfferWindow Offers { get; } = offers ?? new();

    public string? AboutMe { get; set; }

    /// <summary>The Commander's current scenario, sent only to a speaker <see cref="ScenarioAudience"/> reaches.</summary>
    public string? Scenario { get; set; }

    public ScenarioAudience ScenarioAudience { get; set; }

    /// <summary>The running stock story's hidden layer, read once per turn, or null.</summary>
    public Func<string?>? HiddenStory { get; set; }

    /// <summary>
    /// What d47 remembers about the Commander, already bounded and labelled by <see
    /// cref="Memory.MemoryRecall"/> (Phase 31).
    /// </summary>
    public string? Recall { get; set; }

    /// <summary>Position 6 — the standing directions the Commander adopted by hand (#162).</summary>
    public string? Directions { get; set; }

    /// <summary>
    /// Whether the voice that will speak this turn performs delivery direction, and so whether the
    /// model is told it may write any (<see cref="PromptAssembly.CanBeDirected"/>, #291).
    /// </summary>
    public Func<bool>? CanBeDirected { get; set; }

    /// <summary>
    /// Rolls humor for one turn: given the group speaking and whether the voice can be directed, the
    /// instruction on a hit, or null.
    /// </summary>
    public Func<D47.Core.Persona.HumorGroup, bool, string?>? HumorFor { get; set; }

    /// <summary>Live game state for the turn about to run.</summary>
    public Func<string?>? LiveGameState { get; set; }

    /// <summary>The mode the Commander is in, for choosing the tool profile.</summary>
    public Func<Input.ControlContext>? ToolContext { get; set; }

    /// <summary>Whether the Commander has allowed d47 to press keys.</summary>
    public Func<bool>? ActionsEnabled { get; set; }

    /// <summary>Whether the Commander has allowed the model to search the web.</summary>
    public Func<bool>? WebSearchEnabled { get; set; }

    /// <summary>The event selected on the Journal page, or null when none is.</summary>
    public Func<Journal.JournalEntry?>? SelectedJournalEvent { get; set; }

    /// <summary>The speakers on the comms channels, asked in order with the selection on a comms turn and never on any other.</summary>
    public List<Persona.ILine> Lines { get; } = [];

    /// <summary>The comms selection a comms turn is spoken to, or null for none.</summary>
    public Func<CommsSelection?>? CommsSelected { get; set; }

    /// <summary>The names that address the ship's AI; one at the front of an utterance is removed.</summary>
    public Func<IReadOnlyList<string>>? ShipAiNames { get; set; }

    /// <summary>Tells the first line of type <typeparamref name="T"/> what was heard on it.</summary>
    public void LineHeard<T>(Action<T> heard)
        where T : class, Persona.ILine
    {
        ArgumentNullException.ThrowIfNull(heard);

        if (Lines.OfType<T>().FirstOrDefault() is { } line)
        {
            heard(line);
        }
    }

    /// <summary>Who answered the last model turn, or null for the ship's AI.</summary>
    private string? _lastSpeaker;

    public async IAsyncEnumerable<TurnEvent> RunAsync(
        string input,
        InputSource source,
        PttTarget target,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        availability.BeginTurn();
        Source = source;
        Target = target;

        // 0.
        if (source == InputSource.Spoken && Heard is { } heard)
        {
            var corrected = heard(input);

            if (!string.Equals(corrected, input, StringComparison.Ordinal))
            {
                if (IsLogEntry(input) || IsLogEntry(corrected))
                {
                    logger.LogInformation("Heard captain's log entry and read it as captain's log entry");
                }
                else
                {
                    logger.LogInformation(
                        "Heard \"{Said}\" and read it as \"{Meant}\"", input, corrected);
                }

                input = corrected;
            }
        }

        // 0.2. Spoken through the comms push-to-talk: the selected party answers, and nothing below is read.
        if (target == PttTarget.Comms)
        {
            await foreach (var turnEvent in CommsTurnAsync(input, cancellationToken).ConfigureAwait(false))
            {
                yield return turnEvent;
            }

            yield break;
        }

        // 0.25. A reply in a teaching exchange, read before learned phrases or any route.
        if (_teaching is { } teaching)
        {
            await foreach (var turnEvent in TeachingAsync(teaching, input, source, cancellationToken).ConfigureAwait(false))
            {
                yield return turnEvent;
            }

            yield break;
        }

        // 0.3. The utterance after a bare "captain's log", read before learned phrases or any route.
        if (_logOpenedAt is { } logOpenedAt)
        {
            _logOpenedAt = null;

            if (_clock.Now - logOpenedAt <= LogHeldFor && capabilities.Find(Capabilities.Builtin.CaptainsLogCapability.Id) is not null)
            {
                ToolResult answer;

                if (CancelsLogEntry.Contains(KeywordRouter.Utterance(input)))
                {
                    answer = ToolResult.Ok("Not logged.");
                }
                else
                {
                    answer = await capabilities
                        .InvokeAsync(
                            Capabilities.Builtin.CaptainsLogCapability.AddTool,
                            new ToolArguments(new Dictionary<string, string>(StringComparer.Ordinal) { ["text"] = input }),
                            cancellationToken)
                        .ConfigureAwait(false);
                }

                foreach (var turnEvent in LogAnswered(answer))
                {
                    yield return turnEvent;
                }

                yield break;
            }
        }

        // 0.4. Addressed to the ship's AI by name.
        if (ShipAiNames?.Invoke() is { Count: > 0 } shipAiNames
            && D47.Core.Persona.ShipAiAddressing.Opens(input, shipAiNames) is { Length: > 0 } rest)
        {
            input = rest;
        }

        if (LearnedPhraseFor?.Invoke(input) is { } taught && InBook(taught))
        {
            logger.LogInformation("Read \"{Said}\" as the learned phrase \"{Phrase}\"", input, taught);
            input = taught;
        }

        if (_pendingLearn is { } pending)
        {
            _pendingLearn = null;

            var reading = ReadYesNo(input);

            if (reading is OfferReading.Picked)
            {
                LearnPhrase?.Invoke(PhrasePattern.Literal(pending.Said), pending.Phrase);

                foreach (var turnEvent in Offered("Learned.", input))
                {
                    yield return turnEvent;
                }

                yield break;
            }

            if (reading is OfferReading.Declined)
            {
                _declinedLearn.Add(KeywordRouter.Utterance(pending.Said));

                foreach (var turnEvent in Offered("Dropped.", input))
                {
                    yield return turnEvent;
                }

                yield break;
            }
        }

        switch (Offers.Read(input))
        {
            case OfferReading.Picked { Choice.Target: OfferTarget.RoutePhrase route }:
                var picked = new Routing();
                TurnResult? ran = null;

                await foreach (var turnEvent in ModelFreeAsync(route.Phrase, source, picked, cancellationToken)
                                   .ConfigureAwait(false))
                {
                    if (turnEvent is TurnEvent.Completed completed)
                    {
                        ran = completed.Result;
                        continue;
                    }

                    yield return turnEvent;
                }

                if (!picked.Handled)
                {
                    foreach (var turnEvent in Offered("That isn't available right now.", input, TurnOutcome.Unsure))
                    {
                        yield return turnEvent;
                    }

                    yield break;
                }

                if (route.Said is { } said && _teaching is null && !Offers.IsStanding && ShouldOfferToLearn(said, route.Phrase))
                {
                    _pendingLearn = (said, route.Phrase);

                    var question = $"Want me to remember '{said}' as another way to say that?";
                    var text = $"{ran!.Text} {question}";

                    yield return new TurnEvent.TextDelta(" " + question);
                    yield return new TurnEvent.Completed(ran with { Text = text });
                    yield break;
                }

                yield return new TurnEvent.Completed(ran!);
                yield break;

            case OfferReading.Picked { Choice.Target: OfferTarget.Answer answer }:
                var answered = answer.Respond();

                if (answered.Next is { } next)
                {
                    Offers.Open(next);
                }

                foreach (var turnEvent in Offered(answered.Text, input))
                {
                    yield return turnEvent;
                }

                yield break;

            case OfferReading.Declined declined:
                foreach (var turnEvent in Offered(declined.Reply, input))
                {
                    yield return turnEvent;
                }

                yield break;

            case OfferReading.Unclear:
                foreach (var turnEvent in Offered("Which one?", input))
                {
                    yield return turnEvent;
                }

                yield break;
        }

        // Ahead of the near misses, which would otherwise offer something else for "explain that".
        if (Journal.JournalEventGrounding.Asks(input))
        {
            if (SelectedJournalEvent?.Invoke() is not { } selected)
            {
                foreach (var turnEvent in AnsweredByRouter(Journal.JournalEventGrounding.NothingSelected, input))
                {
                    yield return turnEvent;
                }

                yield break;
            }

            await foreach (var turnEvent in ModelTurnAsync(input, Journal.JournalEventGrounding.For(selected), cancellationToken)
                               .ConfigureAwait(false))
            {
                yield return turnEvent;
            }

            yield break;
        }

        var routed = new Routing();

        await foreach (var turnEvent in ModelFreeAsync(input, source, routed, cancellationToken)
                           .ConfigureAwait(false))
        {
            yield return turnEvent;
        }

        if (routed.Handled)
        {
            yield break;
        }

        // A setting named by sound: "switch to Quora" is Cora. One spelt close as well runs; anything else is
        // offered, and only what it sounds like is.
        if (settings is not null && keywordRouter.MatchSettingBySound(input) is { } soundMatch)
        {
            var bySound = soundMatch.Matches;

            if (soundMatch.Certain && bySound is [var soundsLike])
            {
                logger.LogInformation(
                    "Read \"{Said}\" by sound as {Key} {Value}", input, soundsLike.Row.Key, soundsLike.Value);

                foreach (var turnEvent in AppliedSetting(settings, soundsLike, input))
                {
                    yield return turnEvent;
                }

                yield break;
            }

            var describe = bySound[0].Row.DescriberFor(settings.Current);
            List<SettingCommandMatch> named = [.. bySound.Take(OfferedAtMost)];

            Offers.Open(new Offer(
            [
                .. named.Select(match => new OfferChoice(
                    describe(match.Value ?? string.Empty),
                    new OfferTarget.Answer(() => new OfferAnswer(
                        settings.Apply(match.Row.Key, match.Value, SettingsCaller.KeywordRouter).Message)))),
            ]));

            foreach (var turnEvent in Offered(DidYouMean([.. named.Select(match => describe(match.Value ?? string.Empty))]), input))
            {
                yield return turnEvent;
            }

            yield break;
        }

        // Near misses: one unguarded Equivalent runs, anything else is offered. A destination no phrase names
        // is left to the model when there is one.
        var candidates = keywordRouter.Book.Candidates(
            input, source, leaveDestinations: Provider is not null && availability.CanAttemptModelTurn);

        if (candidates is [{ Match: PhraseMatch.Equivalent, Guarded: false } only])
        {
            logger.LogInformation("Read \"{Said}\" as the phrase \"{Phrase}\"", input, only.Phrase);

            var ran = new Routing();

            await foreach (var turnEvent in ModelFreeAsync(only.Phrase, source, ran, cancellationToken)
                               .ConfigureAwait(false))
            {
                yield return turnEvent;
            }

            if (ran.Handled)
            {
                yield break;
            }
        }
        else if (candidates.Count > 0)
        {
            List<PhraseCandidate> offered = [.. candidates.Take(OfferedAtMost)];

            logger.LogInformation(
                "Offered {Phrases} for \"{Said}\"", string.Join(", ", offered.Select(c => c.Phrase)), input);

            Offers.Open(new Offer(
            [
                .. offered.Select(candidate => new OfferChoice(
                    candidate.Phrase, new OfferTarget.RoutePhrase(candidate.Phrase, candidate.Guarded, Said: input))),
            ]));

            foreach (var turnEvent in Offered(DidYouMean(offered), input))
            {
                yield return turnEvent;
            }

            yield break;
        }

        // 3.5. "How do I ...": land on a feature by the words that reach it, rather than the model
        // (#170). A goal matching nothing falls through to the model below when one is configured, and
        // to the top level of the spoken map when none is.
        if (Help.HowDoI.GoalFor(input) is { } goal)
        {
            var matched = Help.HowDoI.Match(goal, capabilities);

            if (matched.Count == 1)
            {
                var text = Capabilities.Builtin.HelpCapability.Answer(matched[0], capabilities).Text;

                foreach (var turnEvent in AnsweredByRouter(text, input))
                {
                    yield return turnEvent;
                }

                yield break;
            }

            if (matched.Count is 2 or 3)
            {
                Offers.Open(new Offer(
                [
                    .. matched.Select(node => new OfferChoice(
                        node.Name,
                        new OfferTarget.Answer(() => Capabilities.Builtin.HelpCapability.Answer(node, capabilities)))),
                ]));

                foreach (var turnEvent in Offered(Ways(matched), input))
                {
                    yield return turnEvent;
                }

                yield break;
            }

            if (matched.Count is 0 or > 3 && (Provider is null || !availability.CanAttemptModelTurn))
            {
                var (text, offer) = Capabilities.Builtin.HelpCapability.LevelAnswer(Help.HelpTaxonomy.Top, capabilities);
                Offers.Open(offer);

                foreach (var turnEvent in AnsweredByRouter(text, input))
                {
                    yield return turnEvent;
                }

                yield break;
            }
        }

        // 4.
        await foreach (var turnEvent in ModelTurnAsync(input, grounding: null, cancellationToken).ConfigureAwait(false))
        {
            yield return turnEvent;
        }
    }

    /// <summary>A turn for the ship's AI, or the reason there is no model to take it.</summary>
    private async IAsyncEnumerable<TurnEvent> ModelTurnAsync(
        string input,
        string? grounding,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var activeProvider = Provider;

        if (activeProvider is null || !availability.CanAttemptModelTurn)
        {
            var reason = availability.Reason ?? "No language model provider is configured.";
            logger.LogInformation("No model available for this turn: {Reason}", reason);

            var text = NoCapabilityText(input, reason);

            yield return new TurnEvent.Routed(TurnRoute.NoCapability, Effort: null);
            yield return new TurnEvent.TextDelta(text);
            yield return new TurnEvent.Completed(new TurnResult(
                TurnOutcome.Unsure, TurnRoute.NoCapability, text, Effort: null, Cost: null));
            yield break;
        }

        await foreach (var turnEvent in RunModelTurnAsync(input, activeProvider, speaker: null, cancellationToken, grounding)
                           .ConfigureAwait(false))
        {
            yield return turnEvent;
        }
    }

    /// <summary>
    /// A comms turn: the first line that speaks for the selected party answers, or the ship's AI says no one is there. With
    /// All selected, the parties chosen from those whose lines take it answer in turn.
    /// </summary>
    private async IAsyncEnumerable<TurnEvent> CommsTurnAsync(
        string input,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var selected = CommsSelected?.Invoke();
        List<(CommsSelection Party, Persona.LineDecision.Taken Taken)> candidates = [];
        var decision = await CommsDecisionAsync(selected, input, candidates, cancellationToken).ConfigureAwait(false);

        if (selected is { IsAll: true } && candidates.Count > 0)
        {
            await foreach (var turnEvent in AllTurnAsync(selected.Channel, input, candidates, cancellationToken).ConfigureAwait(false))
            {
                yield return turnEvent;
            }

            yield break;
        }

        if (decision is Persona.LineDecision.Taken taken)
        {
            await foreach (var turnEvent in AddressedTurnAsync(input, taken, cancellationToken).ConfigureAwait(false))
            {
                yield return turnEvent;
            }

            yield break;
        }

        var refused = (Persona.LineDecision.Refused)decision;

        yield return new TurnEvent.Routed(refused.Route, Effort: null);

        Said(refused.Line, input);

        yield return new TurnEvent.TextDelta(refused.Line);
        yield return new TurnEvent.Completed(new TurnResult(
            TurnOutcome.Answered, refused.Route, refused.Line, Effort: null, Cost: null));
    }

    /// <summary>
    /// The parties chosen from <paramref name="candidates"/> answer in turn, each told the replies before its own; then every
    /// candidate overhears the exchange.
    /// </summary>
    private async IAsyncEnumerable<TurnEvent> AllTurnAsync(
        CommsChannel channel,
        string input,
        List<(CommsSelection Party, Persona.LineDecision.Taken Taken)> candidates,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var chosen = candidates.Count == 1 ? [0] : await AnswerersAsync(channel, input, candidates, cancellationToken).ConfigureAwait(false);
        List<Persona.CommsReply> replies = [];
        var ownReply = new int?[candidates.Count];

        foreach (var index in chosen)
        {
            var taken = candidates[index].Taken;
            var asked = taken with { Question = AllOnComms.Question(channel, taken.Question, replies) };
            var cameThrough = new StrongBox<string?>();

            await foreach (var turnEvent in AddressedTurnAsync(input, asked, cancellationToken, cameThrough).ConfigureAwait(false))
            {
                yield return turnEvent;
            }

            if (cameThrough.Value is not { } said)
            {
                break;
            }

            ownReply[index] = replies.Count;
            replies.Add(new Persona.CommsReply(taken.Speaker.Name, said));

            if (cancellationToken.IsCancellationRequested)
            {
                break;
            }
        }

        if (replies.Count == 0)
        {
            yield break;
        }

        var exchange = new Persona.CommsExchange(channel, input, replies);

        _lastAllExchange[channel] = [.. D47.Core.Persona.Overheard.ForTranscript(exchange, ownReply: null).TakeLast(D47.Core.Persona.ExchangeLines.Most)];

        for (var i = 0; i < candidates.Count; i++)
        {
            var (party, own) = (candidates[i].Party, ownReply[i]);

            Lines.ForEach(line => line.Overhear(party, exchange, own));
        }
    }

    /// <summary>The lines of the last message said to everyone on each comms channel and its replies, oldest first.</summary>
    private readonly Dictionary<CommsChannel, List<string>> _lastAllExchange = [];

    /// <summary>Indexes into <paramref name="candidates"/> of the parties that answer, in speaking order; the first on any miss.</summary>
    private async Task<IReadOnlyList<int>> AnswerersAsync(
        CommsChannel channel,
        string input,
        List<(CommsSelection Party, Persona.LineDecision.Taken Taken)> candidates,
        CancellationToken cancellationToken)
    {
        var asking = Provider;

        if (asking is null || !availability.CanAttemptModelTurn)
        {
            return [0];
        }

        List<AllOnComms.Candidate> parties =
        [
            .. candidates.Select(candidate => new AllOnComms.Candidate(
                candidate.Party.SubChannel!.Key,
                candidate.Taken.Speaker.Name,
                candidate.Taken.Speaker.Brief)),
        ];

        var reply = await FlavourTurn.AskForAsync(
            asking,
            BackgroundModel,
            persona: null,
            aboutMe: null,
            AllOnComms.Instruction(channel, input, parties, _lastAllExchange.GetValueOrDefault(channel) ?? []),
            gameState: null,
            spend,
            prices,
            logger,
            purpose: SpendPurposes.Conversation,
            cancellationToken,
            effort: ThinkingEffort.Low,
            sampling: LlmSampling.CommsRouting,
            thinking: false,
            limits: asking.RunsOnThisMachine ? null : new FlavourLimits(AllOnComms.RoutingLimit, AllOnComms.RoutingLimit),
            responseSchema: AllOnComms.Schema(parties),
            underway: true).ConfigureAwait(false);

        var chosen = AllOnComms.Chosen(reply.Line, parties);

        logger.LogInformation(
            "All on {Channel} answered by {Parties}{Miss}",
            channel,
            string.Join(", ", chosen.Select(index => parties[index].Name)),
            reply.Line is null ? $" ({reply.Miss})" : string.Empty);

        return chosen;
    }

    /// <summary>Taken or Refused, never NotMine: a party no line speaks for is no one.</summary>
    private async Task<Persona.LineDecision> CommsDecisionAsync(
        CommsSelection? selected,
        string input,
        List<(CommsSelection Party, Persona.LineDecision.Taken Taken)> candidates,
        CancellationToken cancellationToken)
    {
        if (selected is null)
        {
            return new Persona.LineDecision.Refused(NoChannel, TurnRoute.NoOneOnComms);
        }

        if (selected.IsAll)
        {
            Persona.LineDecision? firstRefusal = null;

            foreach (var party in selected.Everyone)
            {
                var decision = await RouteToAsync(new CommsSelection(selected.Channel, party), input, cancellationToken).ConfigureAwait(false);

                if (decision is Persona.LineDecision.Taken candidate)
                {
                    candidates.Add((new CommsSelection(selected.Channel, party), candidate));
                }
                else if (decision is not null)
                {
                    firstRefusal ??= decision;
                }
            }

            return candidates.Count > 0 ? candidates[0].Taken : firstRefusal ?? new Persona.LineDecision.Refused(NoOneOn(selected.Channel), TurnRoute.NoOneOnComms);
        }

        if (!selected.IsNoOne && await RouteToAsync(selected, input, cancellationToken).ConfigureAwait(false) is { } routed)
        {
            return routed;
        }

        return new Persona.LineDecision.Refused(NoOneOn(selected.Channel), TurnRoute.NoOneOnComms);
    }

    private async Task<Persona.LineDecision?> RouteToAsync(CommsSelection selected, string input, CancellationToken cancellationToken)
    {
        foreach (var line in Lines)
        {
            var decision = await line.RouteAsync(selected, input, cancellationToken).ConfigureAwait(false);

            if (decision is not D47.Core.Persona.LineDecision.NotMine)
            {
                return decision;
            }
        }

        return null;
    }

    /// <summary>What the ship's AI says to a comms turn while no comms channel is available.</summary>
    public const string NoChannel = "No comms channel is open.";

    /// <summary>What the ship's AI says to a comms turn with no one on <paramref name="channel"/> to answer it.</summary>
    public static string NoOneOn(CommsChannel channel) => $"No one on {channel}.";

    /// <summary>
    /// A turn answered by an addressed speaker, from their own brief and transcript. Skips the model-free
    /// routes, leaves the said-aloud block unread, and records the exchange into it as overheard.
    /// </summary>
    /// <param name="cameThrough">Set to the reply as the Commander heard it, when the speaker answered.</param>
    private async IAsyncEnumerable<TurnEvent> AddressedTurnAsync(
        string input,
        Persona.LineDecision.Taken taken,
        [EnumeratorCancellation] CancellationToken cancellationToken,
        StrongBox<string?>? cameThrough = null)
    {
        var speaker = taken.Speaker;

        logger.LogInformation("Turn addressed to {Name}", speaker.Name);

        yield return new TurnEvent.Addressed(speaker.Role, speaker.Name, speaker.Signal, speaker.Cast, speaker.Voice, speaker.Picture, speaker.HeardAs, speaker.InCabin);

        var activeProvider = Provider;

        if (activeProvider is null || !availability.CanAttemptModelTurn)
        {
            var reason = availability.Reason ?? "No language model provider is configured.";

            yield return new TurnEvent.Routed(TurnRoute.NoCapability, Effort: null);
            yield return new TurnEvent.TextDelta(reason);
            yield return new TurnEvent.Completed(new TurnResult(
                TurnOutcome.Unsure, TurnRoute.NoCapability, reason, Effort: null, Cost: null));
            yield break;
        }

        TurnResult? result = null;

        // A weak link loses words before they leave the loop, so the panel, the caption and the voice carry the
        // same text. The speaker's transcript keeps what the model wrote.
        var thinner = speaker.Signal < 1 ? Audio.LinkSignal.Thin(speaker.Signal, taken.Question) : null;
        var heard = new System.Text.StringBuilder();

        await foreach (var turnEvent in RunModelTurnAsync(taken.Question, activeProvider, speaker, cancellationToken)
                           .ConfigureAwait(false))
        {
            if (speaker.ScreenReply is { } screenReply)
            {
                if (turnEvent is TurnEvent.TextDelta)
                {
                    continue;
                }

                if (turnEvent is TurnEvent.Completed { Result.Outcome: TurnOutcome.Answered or TurnOutcome.Truncated } unscreenedReply)
                {
                    var screened = screenReply(unscreenedReply.Result.Text);

                    if (screened.Spoken.Length > 0)
                    {
                        if (screened.Translation is { Length: > 0 } translation)
                        {
                            yield return new TurnEvent.Translation(translation);
                        }

                        yield return new TurnEvent.TextDelta(screened.Spoken);
                    }

                    var english = screened.Translation is { Length: > 0 } ? screened.Translation : screened.Spoken;

                    HoldSpoken(speaker, unscreenedReply.Result, screened.Spoken.Length > 0 ? screened.Spoken : english);

                    result = unscreenedReply.Result with { Text = english };
                    yield return new TurnEvent.Completed(result);
                    continue;
                }
            }
            else if (speaker.Screen is { } screen)
            {
                if (turnEvent is TurnEvent.TextDelta)
                {
                    continue;
                }

                if (turnEvent is TurnEvent.Completed { Result.Outcome: TurnOutcome.Answered or TurnOutcome.Truncated } unscreened)
                {
                    var said = screen(unscreened.Result.Text);

                    HoldSpoken(speaker, unscreened.Result, said);

                    if (thinner is not null)
                    {
                        said = (thinner.Push(said) + thinner.Flush()).Trim();
                        heard.Append(said);
                    }

                    if (said.Length > 0)
                    {
                        yield return new TurnEvent.TextDelta(said);
                    }

                    result = unscreened.Result with { Text = said };
                    yield return new TurnEvent.Completed(result);
                    continue;
                }
            }

            if (thinner is not null)
            {
                if (turnEvent is TurnEvent.TextDelta delta)
                {
                    if (thinner.Push(delta.Text) is { Length: > 0 } released)
                    {
                        heard.Append(released);
                        yield return new TurnEvent.TextDelta(released);
                    }

                    continue;
                }

                if (thinner.Flush() is { Length: > 0 } rest)
                {
                    heard.Append(rest);
                    yield return new TurnEvent.TextDelta(rest);
                }
            }

            if (turnEvent is TurnEvent.Completed completed)
            {
                result = completed.Result;
            }

            yield return turnEvent;
        }

        // The ship AI overhears what came through.
        if (result is { Outcome: TurnOutcome.Answered })
        {
            var said = thinner is null || speaker.ScreenReply is not null ? result.Text : heard.ToString().Trim();

            Record(said, input, speaker.Name);

            if (cameThrough is not null)
            {
                cameThrough.Value = said;
            }
        }
    }

    /// <summary>Replaces the model's answer, just committed to the speaker's transcript, with the line that was spoken.</summary>
    private static void HoldSpoken(Persona.Speaker speaker, TurnResult result, string spoken)
    {
        if (result.Outcome != TurnOutcome.Answered
            || spoken.Length == 0
            || speaker.Transcript is not { Count: > 0 } transcript
            || transcript[^1].Role != ConversationRole.Assistant)
        {
            return;
        }

        transcript[^1] = new ConversationMessage(ConversationRole.Assistant, spoken);
    }

    /// <summary>How many near misses one offer names.</summary>
    private const int OfferedAtMost = 3;

    /// <summary>"Did you mean 'a'?", "Did you mean 'a', or 'b'?", and so on.</summary>
    private static string DidYouMean(IReadOnlyList<PhraseCandidate> offered) =>
        DidYouMean([.. offered.Select(candidate => candidate.Phrase)]);

    private static string DidYouMean(IReadOnlyList<string> phrases)
    {
        var quoted = phrases.Select(phrase => $"'{phrase}'").ToList();

        return quoted.Count == 1
            ? $"Did you mean {quoted[0]}?"
            : $"Did you mean {string.Join(", ", quoted.SkipLast(1))}, or {quoted[^1]}?";
    }

    /// <summary>
    /// With no model, names the #166 area nearest the utterance and offers its list, or says there is
    /// nothing for it when no leaf shares enough words (#172).
    /// </summary>
    private string NoCapabilityText(string input, string reason)
    {
        var matched = Help.HowDoI.Match(input, capabilities);

        if (matched.Count == 0)
        {
            return $"I have nothing for that. Say 'what can you do' for the list. {reason}";
        }

        var category = Help.HelpTaxonomy.CategoryOf(matched[0]) ?? matched[0];

        Offers.Open(new Offer(
        [
            new OfferChoice(
                category.Name,
                new OfferTarget.Answer(() => Capabilities.Builtin.HelpCapability.Answer(category, capabilities))),
        ]));

        return $"I have nothing for that. The closest area is {category.Name}; want the list? {reason}";
    }

    /// <summary>"Two ways: 'a', or 'b'. Which one?" for a "how do I" that matched two or three leaves.</summary>
    private static string Ways(IReadOnlyList<Help.HelpNode> matched)
    {
        var names = matched.Select(node => node.Name).ToArray();
        var count = names.Length == 2 ? "Two" : "Three";

        var listed = names.Length == 2
            ? $"{names[0]}, or {names[1]}"
            : $"{names[0]}, {names[1]}, or {names[2]}";

        return $"{count} ways: {listed}. Which one?";
    }

    /// <summary>A model-free answer that is not a reply to a standing offer, such as a "how do I" leaf.</summary>
    private IEnumerable<TurnEvent> AnsweredByRouter(string text, string input)
    {
        yield return new TurnEvent.Routed(TurnRoute.KeywordRouter, Effort: null);

        Said(text, input);

        yield return new TurnEvent.TextDelta(text);
        yield return new TurnEvent.Completed(new TurnResult(
            TurnOutcome.Answered, TurnRoute.KeywordRouter, text, Effort: null, Cost: null));
    }

    /// <summary>Whether a model-free route answered.</summary>
    private sealed class Routing
    {
        public bool Handled { get; set; }
    }

    /// <summary>
    /// Whether a run from a near miss (#167) is worth asking to learn: a Commander is known, the wording
    /// has not already been declined this session, is more than one word, is not already a declared phrase,
    /// and is not already learned for something else (#169).
    /// </summary>
    private bool ShouldOfferToLearn(string said, string phrase)
    {
        if (CommanderId?.Invoke() is not { Length: > 0 })
        {
            return false;
        }

        var reduced = KeywordRouter.Utterance(said);

        if (KeywordRouter.Words(reduced).Length <= 1)
        {
            return false;
        }

        if (_declinedLearn.Contains(reduced))
        {
            return false;
        }

        if (string.Equals(reduced, KeywordRouter.Utterance(phrase), StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (InBook(said))
        {
            return false;
        }

        return LearnedPhraseFor?.Invoke(said) is null;
    }

    /// <summary>Whether a phrase (as opposed to an arbitrary utterance) is one the router still declares.</summary>
    private bool InBook(string phrase) => BookPhrase(phrase) is not null;

    /// <summary>The declared phrase an utterance says exactly, as the book writes it, or null.</summary>
    private string? BookPhrase(string utterance)
    {
        var reduced = KeywordRouter.Utterance(utterance);

        return keywordRouter.Book.Entries.FirstOrDefault(entry =>
            string.Equals(KeywordRouter.Utterance(entry.Phrase), reduced, StringComparison.OrdinalIgnoreCase))?.Phrase;
    }

    /// <summary>
    /// One reply in the exchange that teaches a phrase by voice: the wording, word for word and never routed;
    /// then the phrase it runs, said or picked from a "did you mean"; then yes to store it through
    /// <c>add_phrase</c>. A cancel at any step ends it with nothing learned.
    /// </summary>
    private async IAsyncEnumerable<TurnEvent> TeachingAsync(
        Teaching teaching,
        string input,
        InputSource source,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        if (CancelsTeaching.Contains(KeywordRouter.Utterance(input)))
        {
            _teaching = null;
            _teachingChoices.Close();

            foreach (var turnEvent in Offered("Dropped.", input))
            {
                yield return turnEvent;
            }

            yield break;
        }

        if (teaching.Wording is null)
        {
            var wording = KeywordRouter.Utterance(PhrasePattern.Literal(input));

            // A learned wording is read ahead of every offer, so one that answers an offer would take over the answer.
            var answers = wording.Length > 0 && AnswersAnOffer(wording);

            if (wording.Length > 0 && !answers)
            {
                _teaching = teaching with { Wording = wording };
            }

            var asked = answers ? $"'{wording}' answers questions, so it cannot be taught. What do you want to say?"
                : wording.Length > 0 ? "What should it do?"
                : "What do you want to say?";

            foreach (var turnEvent in Offered(asked, input))
            {
                yield return turnEvent;
            }

            yield break;
        }

        if (teaching.Phrase is null)
        {
            string? phrase = null;

            if (_teachingChoices.IsStanding)
            {
                switch (_teachingChoices.Read(input))
                {
                    case OfferReading.Picked picked:
                        phrase = picked.Choice.Name;
                        break;

                    case OfferReading.Unclear:
                        foreach (var turnEvent in Offered("Which one?", input))
                        {
                            yield return turnEvent;
                        }

                        yield break;

                    case OfferReading.Declined:
                        _teaching = null;

                        foreach (var turnEvent in Offered("Dropped.", input))
                        {
                            yield return turnEvent;
                        }

                        yield break;
                }
            }

            phrase ??= BookPhrase(input)
                       ?? (LearnedPhraseFor?.Invoke(input) is { } taught ? BookPhrase(taught) : null);

            if (phrase is null)
            {
                List<PhraseCandidate> offered = [.. keywordRouter.Book.Candidates(input, source).Take(OfferedAtMost)];

                if (offered.Count == 0)
                {
                    _teaching = null;

                    foreach (var turnEvent in Offered("No phrase matches that.", input, TurnOutcome.Unsure))
                    {
                        yield return turnEvent;
                    }

                    yield break;
                }

                _teachingChoices.Open(new Offer(
                [
                    .. offered.Select(candidate => new OfferChoice(
                        candidate.Phrase, new OfferTarget.RoutePhrase(candidate.Phrase, candidate.Guarded))),
                ]));

                foreach (var turnEvent in Offered(DidYouMean(offered), input))
                {
                    yield return turnEvent;
                }

                yield break;
            }

            _teaching = teaching with { Phrase = phrase };

            foreach (var turnEvent in Offered($"'{teaching.Wording}' will do '{phrase}'. Keep it?", input))
            {
                yield return turnEvent;
            }

            yield break;
        }

        _teaching = null;

        if (!IsAffirmative(input))
        {
            foreach (var turnEvent in Offered("Dropped.", input))
            {
                yield return turnEvent;
            }

            yield break;
        }

        var arguments = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["pattern"] = teaching.Wording,
            ["phrase"] = teaching.Phrase,
        };

        var taughtResult = await capabilities
            .InvokeAsync(Capabilities.Builtin.LearnedPhrasesCapability.AddTool, new ToolArguments(arguments), cancellationToken)
            .ConfigureAwait(false);

        logger.LogInformation(
            "Taught \"{Wording}\" for \"{Phrase}\" by voice: {Outcome}",
            teaching.Wording,
            teaching.Phrase,
            taughtResult.IsError ? "refused" : "stored");

        foreach (var turnEvent in Offered(
                     taughtResult.Spoken, input, taughtResult.IsError ? TurnOutcome.Failed : TurnOutcome.Answered))
        {
            yield return turnEvent;
        }
    }

    /// <summary>Reads a yes/no answer the same way the offer window would, for the one standing choice.</summary>
    private static bool IsAffirmative(string input) => ReadYesNo(input) is OfferReading.Picked;

    private static OfferReading ReadYesNo(string input)
    {
        var probe = new OfferWindow();
        probe.Open(new Offer([new OfferChoice("that", new OfferTarget.Answer(() => new OfferAnswer(string.Empty)))]));

        return probe.Read(input);
    }

    /// <summary>Whether an utterance is read as a yes, a no or a pick by any standing offer.</summary>
    private static bool AnswersAnOffer(string input)
    {
        var probe = new OfferWindow();
        probe.Open(new Offer(
        [
            new OfferChoice("that", new OfferTarget.Answer(() => new OfferAnswer(string.Empty))),
            new OfferChoice("other", new OfferTarget.Answer(() => new OfferAnswer(string.Empty))),
        ]));

        return probe.Read(input) is not OfferReading.Unrelated;
    }

    private static Dictionary<string, string> FindArguments(CaptainsLog.CaptainsLogReading.Find find)
    {
        var arguments = new Dictionary<string, string>(StringComparer.Ordinal);

        if (find.Span is not null)
        {
            arguments["span"] = find.Span;
        }

        if (find.System is not null)
        {
            arguments["system"] = find.System;
        }

        if (find.Words is not null)
        {
            arguments["words"] = find.Words;
        }

        return arguments;
    }

    private IEnumerable<TurnEvent> LogAnswered(
        ToolResult answer,
        string asked = Capabilities.Builtin.CaptainsLogCapability.Asked,
        string? recorded = null)
    {
        yield return new TurnEvent.Routed(TurnRoute.ActionCommand, Effort: null);

        Said(recorded ?? answer.Spoken, asked);

        yield return new TurnEvent.TextDelta(answer.Spoken);
        yield return new TurnEvent.Completed(new TurnResult(
            answer.IsError ? TurnOutcome.Failed : TurnOutcome.Answered,
            TurnRoute.ActionCommand,
            answer.Spoken,
            Effort: null,
            Cost: null));
    }

    private IEnumerable<TurnEvent> Offered(string text, string input, TurnOutcome outcome = TurnOutcome.Answered)
    {
        yield return new TurnEvent.Routed(TurnRoute.Offer, Effort: null);

        Said(text, input);

        yield return new TurnEvent.TextDelta(text);
        yield return new TurnEvent.Completed(new TurnResult(outcome, TurnRoute.Offer, text, Effort: null, Cost: null));
    }

    /// <summary>A settings row set by the router, said and recorded.</summary>
    private IEnumerable<TurnEvent> AppliedSetting(SettingsService settings, SettingCommandMatch command, string input)
    {
        yield return new TurnEvent.Routed(TurnRoute.SettingCommand, Effort: null);

        var applied = settings.Apply(command.Row.Key, command.Value, SettingsCaller.KeywordRouter);

        logger.LogInformation(
            "Keyword router applied {Key} from the phrase \"{Phrase}\": {Status}",
            command.Row.Key,
            command.Phrase,
            applied.Status);

        // Recorded, so a follow-up lands in a conversation that knows this happened (remediation.md 17,
        // item 4). *"Stop calling things out"* answered by the router, and then *"why did you do that?"*,
        // reproduces the reported transcript by a second road: none of these four routes ever wrote a
        // word into history.
        Said(applied.Message, input);

        yield return new TurnEvent.TextDelta(applied.Message);
        yield return new TurnEvent.Completed(new TurnResult(
            applied.Ok ? TurnOutcome.Answered : TurnOutcome.Failed,
            TurnRoute.SettingCommand,
            applied.Message,
            Effort: null,
            Cost: null));
    }

    /// <summary>Steps 0-3, which never reach the model.</summary>
    private async IAsyncEnumerable<TurnEvent> ModelFreeAsync(
        string input,
        InputSource source,
        Routing routing,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        // 0. Free text the declared phrases below cannot capture.
        if (capabilities.Find(Capabilities.Builtin.CaptainsLogCapability.Id) is not null
            && CaptainsLog.CaptainsLogPhrase.Read(input) is { } logged)
        {
            routing.Handled = true;

            ToolResult answer;
            var asked = Capabilities.Builtin.CaptainsLogCapability.Asked;
            string? recorded = null;

            if (logged is CaptainsLog.CaptainsLogReading.Entry entry)
            {
                answer = await capabilities
                    .InvokeAsync(
                        Capabilities.Builtin.CaptainsLogCapability.AddTool,
                        new ToolArguments(new Dictionary<string, string>(StringComparer.Ordinal) { ["text"] = entry.Text }),
                        cancellationToken)
                    .ConfigureAwait(false);
            }
            else if (logged is CaptainsLog.CaptainsLogReading.Empty)
            {
                _logOpenedAt = _clock.Now;
                answer = ToolResult.Ok(CaptainsLog.CaptainsLogPhrase.GoAhead);
            }
            else
            {
                (var tool, var toolArguments) = logged switch
                {
                    CaptainsLog.CaptainsLogReading.DeleteLast => (Capabilities.Builtin.CaptainsLogCapability.DeleteTool, new Dictionary<string, string>(StringComparer.Ordinal)),
                    CaptainsLog.CaptainsLogReading.ExportAll => (Capabilities.Builtin.CaptainsLogCapability.ExportTool, new Dictionary<string, string>(StringComparer.Ordinal)),
                    CaptainsLog.CaptainsLogReading.Count => (Capabilities.Builtin.CaptainsLogCapability.FindTool, new Dictionary<string, string>(StringComparer.Ordinal) { ["count_only"] = "true" }),
                    CaptainsLog.CaptainsLogReading.Find find => (Capabilities.Builtin.CaptainsLogCapability.FindTool, FindArguments(find)),
                    _ => throw new InvalidOperationException("Unhandled captain's log reading."),
                };

                answer = await capabilities
                    .InvokeAsync(tool, new ToolArguments(toolArguments), cancellationToken)
                    .ConfigureAwait(false);

                switch (logged)
                {
                    case CaptainsLog.CaptainsLogReading.Find:
                        asked = Capabilities.Builtin.CaptainsLogCapability.AskedForRead(answer);
                        recorded = $"{char.ToUpperInvariant(asked[0])}{asked[1..]}.";
                        break;
                    case CaptainsLog.CaptainsLogReading.ExportAll:
                        asked = "export captain's log entries";
                        recorded = answer.IsError ? answer.Spoken : "Exported the captain's log entries.";
                        break;
                    case CaptainsLog.CaptainsLogReading.Count:
                        asked = "count captain's log entries";
                        break;
                    default:
                        asked = "delete captain's log entry";
                        recorded = answer.IsError ? answer.Spoken : "Deleted a captain's log entry.";
                        break;
                }
            }

            foreach (var turnEvent in LogAnswered(answer, asked, recorded))
            {
                yield return turnEvent;
            }

            yield break;
        }

        if (capabilities.Find(Capabilities.Builtin.RemindersCapability.Id) is not null
            && Reminders.JournalReminderPhrase.Read(input, timersRegistered: capabilities.Find(Capabilities.Builtin.UtilitiesCapability.Id) is not null)
                is { } reminder
            && keywordRouter.MatchToolCommand(input)?.CapabilityId != Capabilities.Builtin.RemindersCapability.Id)
        {
            routing.Handled = true;
            yield return new TurnEvent.Routed(TurnRoute.ActionCommand, Effort: null);

            var reminded = reminder switch
            {
                Reminders.JournalReminderReading.Set set => await capabilities
                    .InvokeAsync(
                        Capabilities.Builtin.RemindersCapability.SetTool,
                        Capabilities.Builtin.RemindersCapability.ArgumentsFor(set),
                        cancellationToken)
                    .ConfigureAwait(false),
                Reminders.JournalReminderReading.Cancel cancel => await capabilities
                    .InvokeAsync(
                        Capabilities.Builtin.RemindersCapability.CancelTool,
                        new ToolArguments(new Dictionary<string, string>(StringComparer.Ordinal) { ["words"] = cancel.Words }),
                        cancellationToken)
                    .ConfigureAwait(false),
                Reminders.JournalReminderReading.Declined declined => ToolResult.Ok(declined.Reply),
                _ => ToolResult.Error("That is not a reminder I can set."),
            };

            logger.LogInformation("Reminder grammar read \"{Said}\" as {Reading}", input, reminder.GetType().Name);

            Said(reminded.Spoken, input);

            yield return new TurnEvent.TextDelta(reminded.Spoken);
            yield return new TurnEvent.Completed(new TurnResult(
                reminded.IsError ? TurnOutcome.Failed : TurnOutcome.Answered,
                TurnRoute.ActionCommand,
                reminded.Spoken,
                Effort: null,
                Cost: null));
            yield break;
        }

        if (capabilities.Find(Capabilities.Builtin.WatchesCapability.Id) is not null
            && Watches.WatchPhrase.Read(input) is { } watching
            && keywordRouter.MatchToolCommand(input)?.CapabilityId != Capabilities.Builtin.WatchesCapability.Id)
        {
            routing.Handled = true;
            yield return new TurnEvent.Routed(TurnRoute.ActionCommand, Effort: null);

            var watched = watching switch
            {
                Watches.WatchReading.Add => await capabilities
                    .InvokeAsync(
                        Capabilities.Builtin.WatchesCapability.AddTool,
                        Capabilities.Builtin.WatchesCapability.ArgumentsFor(watching),
                        cancellationToken)
                    .ConfigureAwait(false),
                Watches.WatchReading.Delete => await capabilities
                    .InvokeAsync(
                        Capabilities.Builtin.WatchesCapability.DeleteTool,
                        Capabilities.Builtin.WatchesCapability.ArgumentsFor(watching),
                        cancellationToken)
                    .ConfigureAwait(false),
                Watches.WatchReading.Declined declined => ToolResult.Ok(Watches.WatchVoice.Declined(declined.Said)),
                _ => ToolResult.Error("That is not a watch I can set."),
            };

            logger.LogInformation("Watch grammar read \"{Said}\" as {Reading}", input, watching.GetType().Name);

            Said(watched.Spoken, input);

            yield return new TurnEvent.TextDelta(watched.Spoken);
            yield return new TurnEvent.Completed(new TurnResult(
                watched.IsError ? TurnOutcome.Failed : TurnOutcome.Answered,
                TurnRoute.ActionCommand,
                watched.Spoken,
                Effort: null,
                Cost: null));
            yield break;
        }

        // 0. A squadron's faction name, which no declared phrase can carry.
        if (capabilities.Find(Capabilities.Builtin.GalaxyCapability.Id) is not null
            && SquadronFactionPhrase.Read(input) is { } squadronFaction)
        {
            routing.Handled = true;
            yield return new TurnEvent.Routed(TurnRoute.ActionCommand, Effort: null);

            var stored = await capabilities
                .InvokeAsync(
                    Capabilities.Builtin.GalaxyCapability.SetSquadronFactionTool,
                    new ToolArguments(new Dictionary<string, string>(StringComparer.Ordinal) { ["faction"] = squadronFaction }),
                    cancellationToken)
                .ConfigureAwait(false);

            Said(stored.Spoken, input);

            yield return new TurnEvent.TextDelta(stored.Spoken);
            yield return new TurnEvent.Completed(new TurnResult(
                stored.IsError ? TurnOutcome.Failed : TurnOutcome.Answered,
                TurnRoute.ActionCommand,
                stored.Spoken,
                Effort: null,
                Cost: null));
            yield break;
        }

        // 0. The campaign's faction name, which no declared phrase can carry.
        if (capabilities.Find(Capabilities.Builtin.CampaignCapability.Id) is not null
            && CampaignFactionPhrase.Read(input) is { } campaignFaction)
        {
            routing.Handled = true;
            yield return new TurnEvent.Routed(TurnRoute.ActionCommand, Effort: null);

            var named = await capabilities
                .InvokeAsync(
                    Capabilities.Builtin.CampaignCapability.SetFactionTool,
                    new ToolArguments(new Dictionary<string, string>(StringComparer.Ordinal) { ["faction"] = campaignFaction }),
                    cancellationToken)
                .ConfigureAwait(false);

            Said(named.Spoken, input);

            yield return new TurnEvent.TextDelta(named.Spoken);
            yield return new TurnEvent.Completed(new TurnResult(
                named.IsError ? TurnOutcome.Failed : TurnOutcome.Answered,
                TurnRoute.ActionCommand,
                named.Spoken,
                Effort: null,
                Cost: null));
            yield break;
        }

        // 0. A faction's name in a report request, which no declared phrase can carry.
        if (capabilities.Find(Capabilities.Builtin.GalaxyCapability.Id) is not null
            && FactionReportPhrase.Read(input) is { } reportFaction)
        {
            routing.Handled = true;
            yield return new TurnEvent.Routed(TurnRoute.ActionCommand, Effort: null);

            var reported = await capabilities
                .InvokeAsync(
                    Capabilities.Builtin.GalaxyCapability.FactionReportTool,
                    new ToolArguments(new Dictionary<string, string>(StringComparer.Ordinal) { ["faction"] = reportFaction }),
                    cancellationToken)
                .ConfigureAwait(false);

            Said(reported.Spoken, input);

            yield return new TurnEvent.TextDelta(reported.Spoken);
            yield return new TurnEvent.Completed(new TurnResult(
                reported.IsError ? TurnOutcome.Failed : TurnOutcome.Answered,
                TurnRoute.ActionCommand,
                reported.Spoken,
                Effort: null,
                Cost: null));
            yield break;
        }

        // 0. A binding profile name, which no declared phrase can carry.
        if (capabilities.Find(Capabilities.Builtin.BindingProfilesCapability.Id) is not null
            && Input.BindingProfilePhrase.Read(input) is { } profile)
        {
            routing.Handled = true;
            yield return new TurnEvent.Routed(TurnRoute.ActionCommand, Effort: null);

            var done = await capabilities
                .InvokeAsync(
                    profile.Tool,
                    Capabilities.Builtin.BindingProfilesCapability.ArgumentsFor(profile.Name),
                    cancellationToken)
                .ConfigureAwait(false);

            Said(done.Spoken, input);

            yield return new TurnEvent.TextDelta(done.Spoken);
            yield return new TurnEvent.Completed(new TurnResult(
                done.IsError ? TurnOutcome.Failed : TurnOutcome.Answered,
                TurnRoute.ActionCommand,
                done.Spoken,
                Effort: null,
                Cost: null));
            yield break;
        }

        // 0. A hull, module or blueprint by name, which no declared phrase can carry.
        if (Knowledge.NamedLookupPhrase.Read(input) is { } lookup
            && capabilities.Find(lookup.CapabilityId) is not null)
        {
            routing.Handled = true;
            yield return new TurnEvent.Routed(TurnRoute.ActionCommand, Effort: null);

            var looked = await capabilities
                .InvokeAsync(lookup.Tool, new ToolArguments(lookup.Arguments), cancellationToken)
                .ConfigureAwait(false);

            Said(looked.Spoken, input);

            yield return new TurnEvent.TextDelta(looked.Spoken);
            yield return new TurnEvent.Completed(new TurnResult(
                looked.IsError ? TurnOutcome.Failed : TurnOutcome.Answered,
                TurnRoute.ActionCommand,
                looked.Spoken,
                Effort: null,
                Cost: null));
            yield break;
        }

        // 1.
        if (settings is not null && keywordRouter.MatchSetting(input) is { } settingCommand)
        {
            routing.Handled = true;

            foreach (var turnEvent in AppliedSetting(settings, settingCommand, input))
            {
                yield return turnEvent;
            }

            yield break;
        }

        // 2.
        if (keywordRouter.MatchToolCommand(input) is { } toolCommand)
        {
            routing.Handled = true;
            yield return new TurnEvent.Routed(TurnRoute.ActionCommand, Effort: null);

            if (toolCommand.ToolName == Capabilities.Builtin.LearnedPhrasesCapability.TeachTool)
            {
                var flying = CommanderId?.Invoke() is { Length: > 0 };
                var asked = flying ? "What do you want to say?" : "Nobody is flying, so there is nobody to teach a phrase to.";

                if (flying)
                {
                    _teaching = new Teaching();
                    _teachingChoices.Close();
                }

                Said(asked, input);

                yield return new TurnEvent.TextDelta(asked);
                yield return new TurnEvent.Completed(new TurnResult(
                    flying ? TurnOutcome.Answered : TurnOutcome.Failed, TurnRoute.ActionCommand, asked, Effort: null, Cost: null));
                yield break;
            }

            var actioned = await capabilities
                .InvokeAsync(toolCommand.ToolName, toolCommand.Arguments, cancellationToken)
                .ConfigureAwait(false);

            logger.LogInformation(
                "Keyword router performed {Tool} from the phrase \"{Phrase}\"",
                toolCommand.ToolName,
                toolCommand.Phrase);

            // With what was asked for, as above (#415).
            if (!actioned.IsError && actioned.SpokenBy is { } speaker)
            {
                yield return new TurnEvent.Addressed(speaker.Role, speaker.Name, 1);
                Record(actioned.Spoken, input, speaker.Name);
            }
            else
            {
                Said(actioned.Spoken, input);
            }

            yield return new TurnEvent.TextDelta(actioned.Spoken);
            yield return new TurnEvent.Completed(new TurnResult(
                actioned.IsError ? TurnOutcome.Failed : TurnOutcome.Answered,
                TurnRoute.ActionCommand,
                actioned.Spoken,
                Effort: null,
                Cost: null,
                Page: actioned.IsError ? null : actioned.Page));
            yield break;
        }

        // 3.
        if (keywordRouter.Match(input, source) is { } match)
        {
            routing.Handled = true;
            yield return new TurnEvent.Routed(TurnRoute.KeywordRouter, Effort: null);

            var result = await capabilities
                .InvokeAsync(match.ToolName, match.Arguments, cancellationToken)
                .ConfigureAwait(false);

            logger.LogInformation(
                "Keyword router answered with {Capability}/{Tool}", match.CapabilityId, match.ToolName);

            // With what was asked for, as above (#415).
            Said(result.Spoken, input);

            yield return new TurnEvent.TextDelta(result.Spoken);
            yield return new TurnEvent.Completed(new TurnResult(
                result.IsError ? TurnOutcome.Failed : TurnOutcome.Answered,
                TurnRoute.KeywordRouter,
                result.Spoken,
                Effort: null,
                Cost: null,
                Page: result.IsError ? null : result.Page));
        }
    }

    private async IAsyncEnumerable<TurnEvent> RunModelTurnAsync(
        string input,
        ILlmProvider activeProvider,
        Persona.Speaker? speaker,
        [EnumeratorCancellation] CancellationToken cancellationToken,
        string? grounding = null)
    {
        var chosenModel = speaker?.Model ?? Model ?? activeProvider.DefaultModel;
        // What the Commander asked for, held between what they will pay for (Phase 54).
        var effort = ThinkingEffortRange.Clamp(EffortRouter.ChooseFor(input), EffortFloor, EffortCeiling);

        // A cold prefix is only sanctioned on the first turn and after a change of model or of speaker.
        var coldPrefixExpected = _lastModelUsed != chosenModel || _lastSpeaker != speaker?.Name;
        _lastModelUsed = chosenModel;
        _lastSpeaker = speaker?.Name;

        // An addressed speaker's turn reads and writes that speaker's transcript only.
        var transcript = speaker?.Transcript ?? _history;

        // Which tools ship is a choice between pre-declared lists, never between individual tools — a per-turn
        // set would rewrite position 1 and invalidate the whole cached prefix. A provider that searches its
        // tools is sent every tool, the same in every mode; an out-of-mode call is refused where it runs. An
        // addressed speaker is sent the mode-free list or nothing.
        var providerCapabilities = activeProvider.CapabilitiesFor(chosenModel);
        var searchable = speaker is null
                         && providerCapabilities.SupportsToolCalls
                         && providerCapabilities.SupportsToolSearch;

        // A model whose endpoint refused a request for size, and whose context is still below what it needed, is
        // sent the short list on every turn (#423).
        var compact = providerCapabilities.OffersShortToolList;

        // A tool whose result is a picture is left out where the model cannot read one.
        IReadOnlyList<ToolAdvertisement> Readable(IReadOnlyList<ToolAdvertisement> tools) =>
            providerCapabilities.SupportsImages || !tools.Any(tool => tool.ReturnsImage)
                ? tools
                : [.. tools.Where(tool => !tool.ReturnsImage)];

        IReadOnlyList<ToolAdvertisement> ModeTools()
        {
            var context = speaker is null ? ToolContext?.Invoke() ?? Input.ControlContext.None : Input.ControlContext.None;
            var actionsEnabled = speaker is null && (ActionsEnabled?.Invoke() ?? false);

            return WithModules(Readable(compact
                ? ToolSurface.Compact(capabilities, context, actionsEnabled).Tools
                : ToolSurface.ForMode(capabilities, context, actionsEnabled).Tools), deferred: false);
        }

        // The running modules' tools follow the built-ins, so the built-in prefix is the same whichever modules run.
        IReadOnlyList<ToolAdvertisement> WithModules(IReadOnlyList<ToolAdvertisement> tools, bool deferred) =>
            capabilities.Modules?.Advertise(deferred) is { Count: > 0 } modules ? [.. tools, .. modules] : tools;

        IReadOnlyList<ToolAdvertisement> advertised =
            !providerCapabilities.SupportsToolCalls ? []
            : speaker is { OffersTools: false } ? []
            : searchable ? WithModules(Readable(ToolSurface.Searchable(capabilities).Tools), deferred: true)
            : ModeTools();

        // Set once a round has been refused for size even with the short list: from then on the round carries
        // only this turn's exchange.
        var trimmed = false;

        // Both halves, and the endpoint half is not the Commander's doing: pointing llm.endpoint at a gateway
        // turns this off whatever the setting says, because a server-side tool is the provider's to offer.
        var webSearch = speaker is null
                        && providerCapabilities.SupportsWebSearch
                        && (WebSearchEnabled?.Invoke() ?? false);

        // What this turn says it thought at, which is not always what it asked for (Phase 54).
        var effortReported = providerCapabilities.SupportsThinkingEffort ? effort : (ThinkingEffort?)null;

        // Rolled once for the whole turn, so the rounds of one reply agree.
        var directed = CanBeDirected?.Invoke() == true;
        var humor = HumorFor?.Invoke(
            speaker is null ? D47.Core.Persona.HumorGroup.Cores : D47.Core.Persona.Humor.GroupOf(speaker.Role),
            directed);

        // What this turn has said so far, tool rounds included.
        List<ConversationMessage> pending =
            [new ConversationMessage(ConversationRole.User, speaker is null ? Spoken() + grounding + input : input)];

        yield return new TurnEvent.Routed(TurnRoute.Model, effortReported);

        var usage = LlmUsage.None;

        // The first completed round's usage, which alone shows whether the prefix carried over from the last turn.
        var firstRound = LlmUsage.None;
        var longestGap = TimeSpan.Zero;

        // Requests that started and did not complete, and how many rounds completed: both are billed.
        var unfinished = new UnfinishedRequests();
        var roundsBilled = 0;

        // Whether the turn reached a point that records its own spend; otherwise the finally below records it.
        var recordsItself = false;

        var answer = string.Empty;
        var stopReason = LlmStopReason.Completed;

        // Taken before the model is asked anything, so that a turn which resolves it can be told apart from a
        // turn which merely says it did.
        var standingBefore = speaker is null ? Standing?.Invoke() : null;

        // A tool the model already called this turn, keyed by name and exact arguments, so a repeat is
        // answered rather than run again — the second identical call is not tried, and whatever it does the
        // first time (an announcement included) does not happen twice (#87).
        var triedThisTurn = new Dictionary<string, ToolResult>();

        // The page of the last result this turn that named one.
        PageRef? page = null;

        // Where each picture sent this turn was taken from.
        var pictures = new List<string>();

        // Whether the round that just finished spoke any text, so the next round's text is not run onto
        // the end of it without a space (#87).
        var previousRoundSpoke = false;

        // The last round's content when it asked for no tools, and the standing offer appended to its answer.
        IReadOnlyList<ConversationContent>? closingContent = null;
        string? standingAdded = null;

        // Read once for the whole turn: a replayed thinking block is refused, or dropped, when anything before
        // it has changed since it was written.
        var persona = speaker?.Brief ?? Persona;
        var aboutMe = AboutMe;
        var scenario = ScenarioAudiences.Reaches(ScenarioAudience, speaker?.Role ?? Audio.VoiceRole.ShipAi) ? Scenario : null;
        var hiddenStory = speaker is null ? HiddenStory?.Invoke() : speaker.HiddenStory?.Invoke();
        var recall = speaker is null ? Recall : null;
        var directions = speaker is null ? Directions : null;

        // The live game state an earlier round sent, which stays where it was sent.
        string? stateSent = null;

        // Whether the last round left a call the provider runs itself without its result: the message after it
        // may then hold only tool results, so the state waits for the next round.
        var resultsOnly = false;

        // The provider's container the last round that ran code used.
        string? container = null;

        try
        {
            for (var round = 1; ; round++)
            {
                // The last round may not call the tools it is still shown.
                var lastRound = round > MaxToolRounds;

                var remaining = OutputCeilingFor(effort) - usage.OutputTokens;

                if (remaining < MinimumRoundOutputTokens)
                {
                    stopReason = LlmStopReason.MaxTokens;
                    break;
                }

                if (round > 1 && previousRoundSpoke)
                {
                    yield return new TurnEvent.TextDelta(" ");
                }

                // After the first round, only a state that has changed is sent, after everything already sent.
                var live = speaker?.LiveState is { } own ? own() : LiveGameState?.Invoke();
                var liveToSend = !resultsOnly && (round == 1 || !string.Equals(live, stateSent, StringComparison.Ordinal))
                    ? live
                    : null;

                var request = new LlmRequest
                {
                    Model = chosenModel,
                    Effort = effort,
                    MaxOutputTokens = remaining,

                    // Warm, on every round including the last one (#98).
                    Sampling = LlmSampling.Conversation,
                    WebSearch = webSearch,

                    // The last round exists to force an answer out of what is already known.
                    ToolCallsAllowed = !lastRound,
                    ContainerId = container,
                    Prompt = new PromptAssembly
                    {
                        Tools = advertised,
                        ToolsSearchable = searchable,
                        Persona = persona,
                        CanBeDirected = directed,
                        AboutMe = aboutMe,
                        Scenario = scenario,
                        HiddenStory = hiddenStory,
                        Recall = recall,
                        Directions = directions,
                        History = trimmed ? [.. pending] : [.. transcript, .. pending],
                        LiveGameState = liveToSend,
                        Humor = round == 1 ? humor : null,
                    },
                };

                var outcome = new RoundOutcome();

                await foreach (var turnEvent in RunRoundAsync(request, activeProvider, outcome, unfinished, cancellationToken)
                                   .ConfigureAwait(false))
                {
                    yield return turnEvent;
                }

                // The provider withdrew tool search on refusing this request, so the round is asked once more with the
                // mode's list. Its space, if any, has already been said.
                if (outcome.Failure is not null && searchable && !activeProvider.CapabilitiesFor(chosenModel).SupportsToolSearch)
                {
                    logger.LogInformation("Asking round {Round} again with the mode's tool list: {Failure}", round, outcome.Failure);

                    searchable = false;
                    advertised = ModeTools();
                    previousRoundSpoke = false;
                    round--;
                    continue;
                }

                // The endpoint refused this request for size, so the round is asked once more with the short list.
                if (outcome.Failure is not null
                    && !compact
                    && !searchable
                    && providerCapabilities.SupportsToolCalls
                    && speaker is not { OffersTools: false }
                    && activeProvider.CapabilitiesFor(chosenModel) is { OffersShortToolList: true, ContextTokens: { } learned })
                {
                    compact = true;
                    var full = advertised.Count;
                    advertised = ModeTools();

                    logger.LogInformation(
                        "This model's context is {Context} tokens, so it is offered {Offered} of {Tools} tools; asking round {Round} again",
                        learned,
                        advertised.Count,
                        full,
                        round);

                    previousRoundSpoke = false;
                    round--;
                    continue;
                }

                // Too large even with the short list, so the round is asked once more without the earlier turns.
                if (outcome.Failure is not null && outcome.ContextExceeded && !trimmed)
                {
                    logger.LogInformation("Asking round {Round} again with only this turn's exchange: {Failure}", round, outcome.Failure);

                    trimmed = true;
                    previousRoundSpoke = false;
                    round--;
                    continue;
                }

                if (outcome.Failure is not null)
                {
                    RecordEarlyEnd();
                    recordsItself = true;

                    // Said out loud in the current voice, because the alternative is silence, and silence here is
                    // indistinguishable from a model with nothing to say.
                    var text = outcome.Attempts > 1
                        ? $"I couldn't reach the model after {outcome.Attempts} tries. {outcome.Failure}"
                        : $"I couldn't reach the model just then. {outcome.Failure}";

                    yield return new TurnEvent.TextDelta(text);
                    yield return new TurnEvent.Completed(new TurnResult(
                        TurnOutcome.Failed, TurnRoute.Model, text, effortReported, Cost: null, chosenModel));
                    yield break;
                }

                // Every round is a billed request, so usage accumulates across the whole turn.
                usage = Add(usage, outcome.Usage);

                if (roundsBilled == 0)
                {
                    firstRound = outcome.Usage;
                }

                roundsBilled++;
                longestGap = Max(longestGap, outcome.LongestGap);
                answer = outcome.Reply.ToString().Trim();
                stopReason = outcome.StopReason;
                previousRoundSpoke = answer.Length > 0;
                resultsOnly = outcome.ServerCallPending;
                container = outcome.ContainerId ?? container;

                foreach (var query in outcome.WebSearches)
                {
                    logger.LogInformation("Model searched the web in round {Round} for \"{Query}\"", round, query);
                }

                foreach (var search in outcome.Searches)
                {
                    logger.LogInformation(
                        "Model searched its tools in round {Round} for \"{Query}\": found {Tools}",
                        round,
                        search.Query,
                        search.Found.Count == 0 ? "nothing" : string.Join(", ", search.Found));
                }

                // A call on the last round is not run, and not kept: a tool_use with no result is refused next turn.
                if (outcome.ToolUses.Count == 0 || lastRound)
                {
                    closingContent = [.. outcome.Content.Where(part => part is not ConversationContent.ToolUse)];
                    break;
                }

                // The state this round sent, kept on the message it followed.
                if (request.Prompt.TrailingState is { } trailing)
                {
                    pending[^1] = pending[^1] with
                    {
                        Content = [.. pending[^1].Content, new ConversationContent.TrailingState(trailing)],
                    };
                }

                stateSent = liveToSend ?? stateSent;

                // The assistant's own turn, carrying the calls it asked for, in the order they arrived.
                pending.Add(new ConversationMessage(ConversationRole.Assistant, [.. outcome.Content]));

                var results = new List<ConversationContent>();

                // Results the tool asked to have spoken as written (#111).
                var relayed = new List<string>();

                foreach (var call in outcome.ToolUses)
                {
                    yield return new TurnEvent.ToolStarted(call.Name);

                    var key = call.Name + " " + call.InputJson;
                    ToolResult result;

                    if (triedThisTurn.TryGetValue(key, out var prior))
                    {
                        // Not run again: whatever the first attempt did — an announcement included — happens once,
                        // and the model is told plainly that asking again will not change the answer (#87).
                        result = ToolResult.Error(
                            "Already tried once this turn with the same arguments, and the answer was: "
                            + $"{prior.Content} Asking again will not change it.");

                        logger.LogInformation(
                            "Model called {Tool} in round {Round}: skipped, already tried this turn",
                            call.Name,
                            round);
                    }
                    else if (pictures.Count > 0 && ReturnsImage(call.Name))
                    {
                        // At most one picture per question, whichever tool takes it.
                        result = ToolResult.Error(
                            "A picture was already taken for this question, so no other was taken. Read it from that picture.");

                        logger.LogInformation(
                            "Model called {Tool} in round {Round}: skipped, a picture was already taken this turn",
                            call.Name,
                            round);
                    }
                    else
                    {
                        // The one call site that says Model.
                        result = await capabilities
                            .InvokeAsync(
                                call.Name,
                                ToolArguments.FromJson(call.InputJson),
                                cancellationToken,
                                ToolCaller.Model)
                            .ConfigureAwait(false);

                        triedThisTurn[key] = result;

                        if (result.IsError)
                        {
                            logger.LogInformation(
                                "Model called {Tool} in round {Round}: error, arguments {Arguments}",
                                call.Name,
                                round,
                                call.InputJson);
                        }
                        else
                        {
                            logger.LogInformation(
                                "Model called {Tool} in round {Round}: ok",
                                call.Name,
                                round);
                        }
                    }

                    yield return new TurnEvent.ToolFinished(call.Name, !result.IsError);

                    var content = result.Content;

                    // Once per engineer per session, and only in the ship AI's own voice with personality on.
                    if (!result.IsError
                        && speaker is null
                        && persona is not null
                        && result.Page is { Kind: PageKind.Engineer } engineerPage
                        && Knowledge.EngineerDirectory.ById((int)engineerPage.Id) is { } quipped
                        && Engineers.EngineerQuips.NoteFor(quipped) is { } note
                        && _quippedEngineers.Add(quipped.Id))
                    {
                        content += "\n\n" + note;
                    }

                    results.Add(new ConversationContent.ToolResult(call.Id, content, result.IsError) { Image = result.Image });

                    if (!result.IsError && result.Page is { } named)
                    {
                        page = named;
                    }

                    if (result.Image is { Source: { } source })
                    {
                        pictures.Add(source);
                    }

                    if (result.Relayed)
                    {
                        relayed.Add(result.Spoken);
                    }
                }

                pending.Add(new ConversationMessage(ConversationRole.User, results));

                // The turn ends on the tool's own sentence, so the model is never asked to report an action it
                // has just taken. Any other result in the same round is committed to history unspoken, and a
                // follow-up next turn is answered from the transcript rather than by running the tool again.
                if (relayed.Count > 0)
                {
                    var said = string.Join(' ', relayed);

                    if (previousRoundSpoke)
                    {
                        yield return new TurnEvent.TextDelta(" ");
                    }

                    yield return new TurnEvent.TextDelta(said);

                    answer = previousRoundSpoke ? $"{answer} {said}" : said;
                    break;
                }
            }

            recordsItself = true;
        }
        finally
        {
            if (!recordsItself)
            {
                RecordEarlyEnd();
            }
        }

        availability.MarkAvailable();

        // Thinking counts against the ceiling, so a turn can spend it all and say nothing, or stop mid-sentence.
        var truncated = stopReason == LlmStopReason.MaxTokens;

        if (truncated)
        {
            var closing = $"{TruncatedLine} {TruncatedAdvice(providerCapabilities.SupportsThinkingEffort, effort, EffortCeiling)}";

            yield return new TurnEvent.TextDelta(answer.Length > 0 ? " " + closing : closing);
            answer = answer.Length > 0 ? $"{answer} {closing}" : closing;
        }

        // Still open, and the model has finished talking about it.
        if (!truncated
            && answer.Length > 0
            && standingBefore is { Length: > 0 }
            && string.Equals(standingBefore, Standing?.Invoke(), StringComparison.Ordinal))
        {
            yield return new TurnEvent.TextDelta(" " + standingBefore);
            answer = $"{answer} {standingBefore}";
            standingAdded = standingBefore;

            StandingSaid?.Invoke();
        }

        // Warmth is read from the first completed round alone; the bill is every round, unfinished ones included.
        var cost = CostOf(Add(usage, unfinished.Usage));
        spend.Record(cost, SpendPurposes.Conversation, coldPrefixExpected, activeProvider.Id, chosenModel, Warmth(firstRound, providerCapabilities));

        // A refusal is an unsure turn, not an error: the model declined, which is a real answer about what it
        // will do rather than a fault in the pipeline.
        var turnOutcome = truncated ? TurnOutcome.Truncated
            : stopReason is LlmStopReason.Refusal or LlmStopReason.Paused || answer.Length == 0 ? TurnOutcome.Unsure
            : TurnOutcome.Answered;

        if (turnOutcome == TurnOutcome.Answered)
        {
            // The tool rounds are committed too, not just the question and the answer.
            transcript.AddRange(pending.Select(Settled));
            transcript.Add(Closing(answer, closingContent, standingAdded));

            Bound(transcript);
        }

        logger.LogInformation(
            "Model turn {Outcome} at {Effort} effort, stopped on {Stop}; {Input} in ({CacheRead} cached), {Output} out, {Cost}, longest gap {Gap:0.0} s",
            turnOutcome,
            effort,
            stopReason,
            usage.TotalInputTokens,
            usage.CacheReadInputTokens,
            usage.OutputTokens,
            cost.Priced ? cost.Dollars.ToString("C4") : "unpriced",
            longestGap.TotalSeconds);

        yield return new TurnEvent.Completed(new TurnResult(
            turnOutcome, TurnRoute.Model, answer, effortReported, cost, chosenModel, page, pictures.Count == 0 ? null : pictures));

        // A turn that ends early is still billed for every request it started. Its warmth is not judged.
        void RecordEarlyEnd()
        {
            if (roundsBilled > 0 || unfinished.Count > 0)
            {
                spend.Record(CostOf(Add(usage, unfinished.Usage)), SpendPurposes.Conversation, coldPrefixExpected: true, activeProvider.Id, chosenModel);
            }
        }

        TurnCost CostOf(LlmUsage billed)
        {
            // A model on the Commander's own machine is free, and that is a fact about the address rather than
            // about the model id — no table row could hold it, because the id is whatever the local server
            // happens to call the weights it loaded (Phase 29).
            var price = activeProvider.RunsOnThisMachine
                ? PriceTable.Free
                : prices.For(activeProvider.Id, chosenModel);

            // Usage the provider never sent is unpriced even when the model is in the table.
            return price is null || !billed.Reported
                ? TurnCost.Unpriced(billed)
                : new TurnCost(billed, price.DollarsFor(billed), true);
        }
    }

    /// <summary>
    /// The assistant message that ends a turn: the answer as prose, or the closing round's content in order
    /// when it holds a provider block.
    /// </summary>
    private static ConversationMessage Closing(
        string answer,
        IReadOnlyList<ConversationContent>? closingContent,
        string? standingAdded)
    {
        if (closingContent is null || !closingContent.Any(part => part is ConversationContent.Opaque))
        {
            return new ConversationMessage(ConversationRole.Assistant, answer);
        }

        List<ConversationContent> content =
            [.. Settled(new ConversationMessage(ConversationRole.Assistant, closingContent)).Content];

        if (standingAdded is not null)
        {
            content.Add(new ConversationContent.Text(standingAdded));
        }

        return new ConversationMessage(ConversationRole.Assistant, content);
    }

    private bool ReturnsImage(string toolName) =>
        capabilities.All.Any(capability => capability.Descriptor.Tools.Any(tool => tool.ReturnsImage && tool.Name == toolName));

    /// <summary>
    /// The message without the parts that belong only to the turn that produced it. The assistant's text is
    /// joined across the provider's own tool calls and trimmed.
    /// </summary>
    private static ConversationMessage Settled(ConversationMessage message)
    {
        var kept = new List<ConversationContent>();
        var run = new System.Text.StringBuilder();

        foreach (var part in message.Content)
        {
            switch (part)
            {
                case ConversationContent.Text text when message.Role == ConversationRole.Assistant:
                    run.Append(text.Value);
                    break;

                case ConversationContent.ServerToolBlock or ConversationContent.TrailingState:
                    break;

                case ConversationContent.ThinkingBlock:
                    EndRun();
                    break;

                case ConversationContent.ToolUse call:
                    EndRun();
                    kept.Add(call with { Block = null });
                    break;

                case ConversationContent.ToolResult result:
                    kept.Add(result with { Image = null });
                    break;

                default:
                    EndRun();
                    kept.Add(part);
                    break;
            }
        }

        EndRun();

        return message with { Content = kept };

        void EndRun()
        {
            var text = run.ToString().Trim();
            run.Clear();

            if (text.Length > 0)
            {
                kept.Add(new ConversationContent.Text(text));
            }
        }
    }

    /// <summary>What one round of the model turn produced.</summary>
    private sealed class RoundOutcome
    {
        private readonly System.Text.StringBuilder _run = new();

        /// <summary>All of the round's text, for speaking.</summary>
        public System.Text.StringBuilder Reply { get; } = new();

        /// <summary>Text runs, provider blocks and tool calls, in the order they arrived.</summary>
        public List<ConversationContent> Content { get; } = [];

        public List<ConversationContent.ToolUse> ToolUses { get; } = [];

        /// <summary>The tool searches the provider ran, for the log.</summary>
        public List<LlmStreamEvent.ToolSearched> Searches { get; } = [];

        /// <summary>What the model searched the web for, for the log.</summary>
        public List<string> WebSearches { get; } = [];

        /// <summary><see cref="LlmStreamEvent.Completed.ServerCallPending"/>.</summary>
        public bool ServerCallPending { get; set; }

        /// <summary><see cref="LlmStreamEvent.Completed.ContainerId"/>.</summary>
        public string? ContainerId { get; set; }

        public LlmUsage Usage { get; set; } = LlmUsage.None;

        public LlmStopReason StopReason { get; set; } = LlmStopReason.Completed;

        public string? Failure { get; set; }

        /// <summary>The failure was the endpoint refusing the prompt as larger than the model's context.</summary>
        public bool ContextExceeded { get; set; }

        /// <summary>The requests made for this round, retries included.</summary>
        public int Attempts { get; set; }

        /// <summary>The longest wait for a stream event across the round's attempts.</summary>
        public TimeSpan LongestGap { get; set; }

        public void AddText(string text)
        {
            Reply.Append(text);
            _run.Append(text);
        }

        public void Add(ConversationContent part)
        {
            EndRun();
            Content.Add(part);

            if (part is ConversationContent.ToolUse call)
            {
                ToolUses.Add(call);
            }
        }

        /// <summary>
        /// Closes the text run in progress: untrimmed with <paramref name="block"/> when the provider sent one,
        /// else as trimmed prose. Call once the stream has ended.
        /// </summary>
        public void EndRun(ProviderBlock? block = null)
        {
            var text = _run.ToString();
            _run.Clear();

            if (block is not null)
            {
                Content.Add(new ConversationContent.Text(text) { Block = block });
                return;
            }

            text = text.Trim();

            if (text.Length > 0)
            {
                Content.Add(new ConversationContent.Text(text));
            }
        }

        public void Reset()
        {
            _run.Clear();
            Reply.Clear();
            Content.Clear();
            ToolUses.Clear();
            Searches.Clear();
            WebSearches.Clear();
            ServerCallPending = false;
            ContainerId = null;
            Usage = LlmUsage.None;
            StopReason = LlmStopReason.Completed;
            Failure = null;
            ContextExceeded = false;
        }
    }

    /// <summary>The requests of one turn that started and did not complete, billed for their start usage.</summary>
    private sealed class UnfinishedRequests
    {
        public LlmUsage Usage { get; private set; } = LlmUsage.None;

        public int Count { get; private set; }

        public void Add(LlmUsage started)
        {
            Usage = TurnLoop.Add(Usage, started);
            Count++;
        }
    }

    /// <summary>
    /// Judged from a turn's first round: cold when it read nothing from cache and sent at least a cacheable
    /// prefix. Writing cache is not cold, because every turn writes its new history.
    /// </summary>
    private static PrefixWarmth Warmth(LlmUsage usage, LlmProviderCapabilities capabilities)
    {
        if (!usage.Reported || !capabilities.SupportsPromptCaching)
        {
            return PrefixWarmth.Unknown;
        }

        if (usage.CacheReadInputTokens > 0)
        {
            return PrefixWarmth.Warm;
        }

        return usage.TotalInputTokens >= capabilities.MinimumCacheablePrefixTokens
            ? PrefixWarmth.Cold
            : PrefixWarmth.Unknown;
    }

    private static TimeSpan Max(TimeSpan a, TimeSpan b) => a > b ? a : b;

    private static LlmUsage Add(LlmUsage running, LlmUsage round) => new(
        running.InputTokens + round.InputTokens,
        running.OutputTokens + round.OutputTokens,
        running.CacheCreationInputTokens + round.CacheCreationInputTokens,
        running.CacheReadInputTokens + round.CacheReadInputTokens)
    {
        WebSearchRequests = running.WebSearchRequests + round.WebSearchRequests,

        // One silent round makes the whole turn unpriced, not partly priced.
        Reported = running.Reported && round.Reported,
    };

    /// <summary>One request to the provider, retried where retrying is warranted.</summary>
    private async IAsyncEnumerable<TurnEvent> RunRoundAsync(
        LlmRequest request,
        ILlmProvider activeProvider,
        RoundOutcome outcome,
        UnfinishedRequests unfinished,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var transient = false;

        for (var attempt = 1; attempt <= Math.Max(1, Retry.Attempts); attempt++)
        {
            if (attempt > 1)
            {
                var wait = Retry.WaitBefore(attempt);

                yield return new TurnEvent.Retrying(attempt, Retry.Attempts, wait, outcome.Failure ?? "no answer");
                logger.LogInformation(
                    "Retrying the model turn, attempt {Attempt} of {Total}, after {Wait}",
                    attempt,
                    Retry.Attempts,
                    wait);

                await _clock.DelayAsync(wait, cancellationToken).ConfigureAwait(false);
            }

            outcome.Reset();
            outcome.Attempts = attempt;
            transient = false;
            var receivedContent = false;
            LlmUsage? started = null;
            var completed = false;

            try
            {
                await foreach (var streamEvent in AttemptAsync(request, activeProvider, outcome, cancellationToken)
                                   .ConfigureAwait(false))
                {
                    switch (streamEvent)
                    {
                        // Not content: an attempt that has only begun may still be retried.
                        case LlmStreamEvent.Started start:
                            started = start.Usage;
                            break;

                        case LlmStreamEvent.TextDelta text:
                            outcome.AddText(text.Text);
                            receivedContent = true;
                            yield return new TurnEvent.TextDelta(text.Text);
                            break;

                        case LlmStreamEvent.ThinkingDelta thinking:
                            receivedContent = true;
                            yield return new TurnEvent.ThinkingDelta(thinking.Text);
                            break;

                        case LlmStreamEvent.ToolUse toolUse:
                            outcome.Add(new ConversationContent.ToolUse(toolUse.Id, toolUse.Name, toolUse.InputJson)
                            {
                                Block = toolUse.BlockJson is { } json ? new ProviderBlock(activeProvider.Id, json) : null,
                            });
                            receivedContent = true;
                            break;

                        case LlmStreamEvent.Opaque opaque:
                            outcome.Add(new ConversationContent.Opaque(activeProvider.Id, opaque.Json));
                            receivedContent = true;
                            break;

                        case LlmStreamEvent.ThinkingBlock thinking:
                            outcome.Add(new ConversationContent.ThinkingBlock(activeProvider.Id, thinking.Json));
                            receivedContent = true;
                            break;

                        case LlmStreamEvent.TextBlock block:
                            outcome.EndRun(new ProviderBlock(activeProvider.Id, block.Json));
                            break;

                        case LlmStreamEvent.ServerToolBlock block:
                            outcome.Add(new ConversationContent.ServerToolBlock(activeProvider.Id, block.Json));
                            receivedContent = true;
                            break;

                        case LlmStreamEvent.WebSearched searched:
                            outcome.WebSearches.Add(searched.Query);
                            break;

                        case LlmStreamEvent.ToolSearched searched:
                            outcome.Searches.Add(searched);
                            receivedContent = true;
                            break;

                        case LlmStreamEvent.Completed done:
                            completed = true;
                            outcome.Usage = done.Usage;
                            outcome.StopReason = done.StopReason;
                            outcome.ServerCallPending = done.ServerCallPending;
                            outcome.ContainerId = done.ContainerId;
                            break;

                        case LlmStreamEvent.Failed failed:
                            outcome.Failure = failed.Message;
                            outcome.ContextExceeded = failed.ContextExceeded;
                            transient = failed.Transient;

                            if (!failed.TimedOut)
                            {
                                availability.MarkFailed(failed.Message, failed.Transient);
                            }

                            logger.LogWarning(
                                "Model turn failed ({Kind}): {Message}",
                                failed.Transient ? "transient" : "configuration",
                                failed.Message);
                            break;
                    }
                }
            }
            finally
            {
                // Billed from its start, whether it timed out, failed or was called off.
                if (!completed && started is { } billed)
                {
                    unfinished.Add(billed);
                }
            }

            outcome.EndRun();

            // A configuration failure will fail identically next time, so retrying it only spends the
            // Commander's silence. An attempt that produced content is not resent: that bills it again.
            if (outcome.Failure is null || receivedContent || !transient)
            {
                break;
            }
        }
    }

    /// <summary>
    /// One attempt, with a stall turned into an ordinary failure event. The timeout restarts on every stream
    /// event, so it measures silence rather than total time.
    /// </summary>
    private async IAsyncEnumerable<LlmStreamEvent> AttemptAsync(
        LlmRequest request,
        ILlmProvider activeProvider,
        RoundOutcome outcome,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        using var timeout = _clock.CreateTimeout(Retry.AttemptTimeout, cancellationToken);
        var lastEvent = _clock.Now;

        await using var events = activeProvider
            .StreamAsync(request, timeout.Token)
            .GetAsyncEnumerator(timeout.Token);

        while (true)
        {
            LlmStreamEvent? current = null;
            LlmStreamEvent.Failed? failed = null;
            var ended = false;

            try
            {
                if (await events.MoveNextAsync().ConfigureAwait(false))
                {
                    current = events.Current;

                    var now = _clock.Now;
                    outcome.LongestGap = Max(outcome.LongestGap, now - lastEvent);
                    lastEvent = now;
                    _clock.Restart(timeout, Retry.AttemptTimeout);
                }
                else
                {
                    ended = true;
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // The Commander called the turn off.
                throw;
            }
            catch (OperationCanceledException)
            {
                // Ours tripped, not the caller's: the attempt ran out of time.
                failed = new LlmStreamEvent.Failed(
                    $"It sent nothing for {Retry.AttemptTimeout.TotalSeconds:0} seconds.",
                    Transient: true)
                {
                    TimedOut = true,
                };
            }
            catch (Exception ex)
            {
                // A provider throwing rather than reporting is still just a failed turn.
                failed = new LlmStreamEvent.Failed(ex.Message, Transient: true);
            }

            // Yielded out here because a `yield` cannot sit in a `catch` either — the value is decided inside
            // the guarded region and emitted outside it.
            if (failed is not null)
            {
                yield return failed;
                yield break;
            }

            if (ended)
            {
                yield break;
            }

            yield return current!;
        }
    }
}
