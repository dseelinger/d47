using D47.Core;
using D47.Core.Audio;
using D47.Core.Callouts;
using D47.Core.Capabilities.Builtin;
using D47.Core.Conversation;
using D47.Core.Journal;
using D47.Core.Speech;
using Microsoft.Extensions.Logging;

namespace D47.App.Voice;

/// <summary>A line rendered without playing it: the clip, or the provider's reason it could not be; both null when nothing can speak it.</summary>
public sealed record RenderedLine(SpokenClip? Clip, string? Failure);

/// <summary>One turn, made audible.</summary>
/// <param name="cues">
/// Asked for each time rather than held, because the library is rebuilt when the Commander drops a file
/// into <c>data/audio/</c> and a reference captured at startup would go on playing the set that existed
/// then (Phase 12, "Pick up dropped-in audio without a restart").
/// </param>
public sealed class VoicePipeline(
    AudioArbiter arbiter,
    Func<CueLibrary> cues,
    ILoggerFactory loggers,
    IWallClock? clock = null,
    TimeProvider? time = null)
{
    private readonly ILogger<VoicePipeline> _logger = loggers.CreateLogger<VoicePipeline>();

    /// <summary>
    /// The thirty-second window shared by every voice, so the second pipeline of a turn knows what the
    /// first one just said (#196).
    /// </summary>
    private readonly SpokenAddress _address = new(clock ?? SystemWallClock.Instance);

    /// <summary>Where each voice's leveller ended, so a voice's next clip in any pipeline here starts at the gain its last one ended at.</summary>
    public SpeechLevels Levels { get; } = new();

    /// <summary>The Commander's name, so the address rule knows the surname to recognise.</summary>
    public string? CommanderName
    {
        set => _address.CommanderName = value;
    }

    private int _turnNumber;

    /// <summary>The state the loop is showing. Read off the thread that speaks callouts.</summary>
    private volatile LoopState _state = LoopState.Idle;

    /// <summary>Whether this turn was spoken aloud.</summary>
    private bool _spoke;

    /// <summary>
    /// Whether the Commander is mid-exchange — from the moment the microphone opens until the answer
    /// has been spoken and the loop has settled (#61).
    /// </summary>
    public bool Engaged => _state != LoopState.Idle;

    /// <summary>The provider aboard the ship, or null when no voice is configured.</summary>
    public ITtsProvider? Tts { get; set; }

    /// <summary>The client for one slot, since Phase 57 let each name a different provider.</summary>
    public Func<VoiceGroup, ITtsProvider?>? SpeakerFor { get; set; }

    /// <summary>Which client speaks for a slot.</summary>
    private ITtsProvider? Speaker(VoiceGroup group) => SpeakerFor?.Invoke(group) ?? Tts;

    /// <summary>The client for a provider id, whatever the slots are on, for a story line pinned to a cast member's voice.</summary>
    public Func<string, ITtsProvider?>? PinnedFor { get; set; }

    /// <summary>Told the StoryVoices key and the reason when a character's chosen voice fails and its pinned voice speaks instead.</summary>
    public Action<string, string>? CastVoiceFailed { get; set; }

    private volatile bool _held;

    /// <summary>While true, nothing is synthesised or played, and a line pushed meanwhile is dropped, not queued.</summary>
    public bool Held
    {
        get => _held;
        set => _held = value;
    }

    /// <summary>Whether the Commander has switched speech off; a story's recording is then shown and not played.</summary>
    public Func<bool> SpeechOff { get; set; } = () => false;

    /// <summary>While true, an announcement on a billed provider is not synthesised.</summary>
    public Func<bool> PaidCallsStopped { get; set; } = () => false;

    private bool Refuses(ITtsProvider provider) =>
        PaidCallsStopped() && TtsProviderCatalog.Selected(provider.Id).Billed;

    public VoiceSelection Voice { get; set; } = VoiceSelection.Default;

    /// <summary>The story cast member's voice the next turn is spoken in, or null for <see cref="Voice"/>.</summary>
    public D47.Core.Stories.PinnedVoice? Pinned { get; set; }

    /// <summary>The language the next turn is spoken in; null for English.</summary>
    public string? SpeakingLanguage { get; set; }

    /// <summary>The picture name of the speaker answering the next turn, or null for the ship's AI.</summary>
    public string? Picture { get; set; }

    /// <summary>What each reply of the last turn queued to play, in order: one entry per <see cref="TurnEvent.Addressed"/> segment, null where a reply kept no clip.</summary>
    public IReadOnlyList<SpokenClip?> KeptReplies { get; private set; } = [];

    /// <summary>Who to name on the captions of the next turn, or null for the ship's AI (#201).</summary>
    public string? CaptionSpeaker { get; set; }

    /// <summary>
    /// An id to what the voice is called, or null where nothing can say (remediation.md 10, item 9).
    /// </summary>
    public Func<string?, string?>? VoiceName { get; set; }

    public bool CuesEnabled { get; set; } = true;

    private volatile bool _gameRunning = true;

    /// <summary>False while Elite is not running: invented chatter is cut and stays refused until it runs again.</summary>
    public bool GameRunning
    {
        get => _gameRunning;
        set
        {
            if (_gameRunning == value)
            {
                return;
            }

            _gameRunning = value;

            if (!value)
            {
                arbiter.CloseGroup(SpokenGroup.InventedChatter);
                arbiter.CloseGroup(SpokenGroup.Module);
            }
            else if (_state == LoopState.Idle)
            {
                arbiter.OpenGroup(SpokenGroup.InventedChatter);
                arbiter.OpenGroup(SpokenGroup.Module);
            }
        }
    }

    public bool BedEnabled { get; set; } = true;

    /// <summary>The ship AI's Guardian treatment for the settings in force, or null with every toggle off (#225).</summary>
    public Func<AudioClip, AudioClip>? GuardianColour { get; set; }

    /// <summary><see cref="GuardianColour"/> as a running filter, so the ship AI plays while it arrives.</summary>
    public Func<IPcmFilter>? GuardianRunning { get; set; }

    /// <summary>The ship AI's treatment for a Commander out of their ship: <see cref="GuardianColour"/>'s effects, then the radio link.</summary>
    public Func<AudioClip, AudioClip>? AwayColour { get; set; }

    /// <summary><see cref="AwayColour"/> as a running filter.</summary>
    public Func<IPcmFilter>? AwayRunning { get; set; }

    /// <summary>Where the Commander is, read once as a ship AI line starts synthesising; null reads as in the ship.</summary>
    public Func<GameStatus>? Status { get; set; }

    private readonly TimeProvider _time = time ?? TimeProvider.System;

    private bool Away => Status?.Invoke().IsAwayFromShipAt(_time.GetUtcNow()) == true;

    /// <summary>
    /// Who speaks the reply in progress. Guardian treatment reaches only <see cref="VoiceRole.ShipAi"/>, and a
    /// role heard over the air gets a radio link (#225).
    /// </summary>
    public VoiceRole SpeakingAs { get; set; } = VoiceRole.ShipAi;

    /// <summary>Told what each sentence was rendered by, when something is recording (#164).</summary>
    public Action<SynthesisNote>? Synthesised { get; set; }

    /// <summary>Raised when synthesis failed, so availability can be flipped rather than handled.</summary>
    public event Action<SynthesisFailure>? SynthesisFailed;

    /// <summary>Raised with a voice id the provider refused, so it can be written out of settings.</summary>
    public event Action<string>? VoiceRejected;

    /// <summary>Consumes a turn's events, making each one audible as it arrives.</summary>
    public async Task<TurnResult?> RunAsync(
        IAsyncEnumerable<TurnEvent> turn,
        Action<TurnEvent>? onEvent = null,
        CancellationToken cancellationToken = default)
    {
        var number = Interlocked.Increment(ref _turnNumber);
        var group = $"turn-{number}";

        // Whatever the previous turn had left to say is no longer the answer to anything.
        arbiter.DropGroup($"turn-{number - 1}");

        SpeechPipeline? speech = null;
        TurnResult? result = null;
        var signal = 1.0;
        var inCabin = false;
        string? translation = null;
        var addressedSeen = false;
        List<SpokenClip?> kept = [];

        KeptReplies = [];

        // Ends the reply in progress; the next text opens a pipeline in whatever voice is set by then.
        async Task FinishReplyAsync()
        {
            if (speech is null)
            {
                kept.Add(null);
                return;
            }

            await speech.CompleteAsync().ConfigureAwait(false);
            kept.Add(speech.Kept);

            speech.SynthesisFailed -= OnSynthesisFailed;
            speech.VoiceRejected -= OnVoiceRejected;
            await speech.DisposeAsync().ConfigureAwait(false);
            speech = null;
        }

        try
        {
            _spoke = false;
            EnterState(LoopState.Thinking);

            await foreach (var turnEvent in turn.WithCancellation(cancellationToken).ConfigureAwait(false))
            {
                onEvent?.Invoke(turnEvent);

                switch (turnEvent)
                {
                    case TurnEvent.Addressed addressed:
                        if (addressedSeen)
                        {
                            await FinishReplyAsync().ConfigureAwait(false);
                            translation = null;
                        }

                        addressedSeen = true;
                        signal = addressed.Signal;
                        inCabin = addressed.InCabin;
                        break;

                    case TurnEvent.Translation english:
                        translation = english.Text;
                        break;

                    case TurnEvent.TextDelta text:
                        // Created on the first delta rather than up front, so a turn that never speaks never
                        // opens a pipeline — and, more to the point, the bed stops the moment there are words
                        // rather than when the turn ends.
                        if (speech is null && !_held && Pinned is { } pinned)
                        {
                            speech = CastTurnSpeech(pinned, group, translation, inCabin);
                            _spoke = speech is not null;
                        }
                        else if (speech is null && !_held && Speaker(VoiceGroups.Of(SpeakingAs)) is { } provider)
                        {
                            _spoke = true;

                            var role = SpeakingAs;
                            var colour = Colour(role, signal, inCabin: inCabin);

                            speech = new SpeechPipeline(
                                arbiter,
                                provider,
                                Introduce(Voice),
                                group,
                                loggers.CreateLogger<SpeechPipeline>(),
                                colour: colour,
                                speaker: "D47",
                                noted: Synthesised,
                                captionSpeaker: CaptionSpeaker,
                                address: _address,
                                guardianTreated: IsGuardianTreated(role, colour),
                                running: Running(role, colour, signal, inCabin: inCabin),
                                voiceRow: SpeechCapability.VoiceRowFor(role),
                                picture: Picture,
                                utteranceCaption: translation,
                                levels: Levels,
                                place: PlaceOf(role, CaptionSpeaker, Voice.VoiceId, inCabin));
                            speech.SynthesisFailed += OnSynthesisFailed;
                            speech.VoiceRejected += OnVoiceRejected;
                        }

                        arbiter.StopBed();
                        speech?.Push(text.Text);
                        break;

                    case TurnEvent.Retrying retry:
                        _logger.LogInformation(
                            "Turn is being retried ({Attempt}/{Of}) after {Wait}: {Because}",
                            retry.Attempt,
                            retry.Of,
                            retry.Wait,
                            retry.Because);
                        break;

                    case TurnEvent.Completed completed:
                        result = completed.Result;
                        break;
                }
            }

            await FinishReplyAsync().ConfigureAwait(false);

            KeptReplies = kept;
        }
        finally
        {
            if (speech is not null)
            {
                speech.SynthesisFailed -= OnSynthesisFailed;
                speech.VoiceRejected -= OnVoiceRejected;
                await speech.DisposeAsync().ConfigureAwait(false);
            }

            // The bed is dropped by entering any state that is not Thinking, so a turn that ends by throwing
            // still cannot leave it looping.
            var settled = result?.Outcome switch
            {
                TurnOutcome.Answered => LoopState.Answered,
                TurnOutcome.Unsure or TurnOutcome.Truncated => LoopState.Unsure,
                TurnOutcome.Failed => LoopState.Failed,
                _ => cancellationToken.IsCancellationRequested ? LoopState.Idle : LoopState.Failed,
            };

            // Answered and spoken needs no chime.
            EnterState(settled, cue: !(settled == LoopState.Answered && _spoke));
        }

        return result;
    }

    /// <summary>Says something without a turn behind it, and returns what was queued to play.</summary>
    /// <param name="speaker">
    /// Who is talking, for the log line that records which voice said it.
    /// </param>
    /// <param name="role">
    /// Who this is, for choosing a treatment when <paramref name="colour"/> is not given: an
    /// over-the-air role gets a radio link, the ship AI gets its Guardian treatment where one is
    /// switched on, and every other role is unchanged (#225).
    /// </param>
    public async Task<SpokenClip?> AnnounceAsync(
        string text,
        AudioChannel channel = AudioChannel.Speech,
        VoiceSelection? voice = null,
        string group = "announcement",
        Func<AudioClip, AudioClip>? colour = null,
        string? speaker = null,
        bool captioned = true,
        VoiceGroup slot = VoiceGroup.Aboard,
        string? captionSpeaker = null,
        VoiceRole role = VoiceRole.ShipAi,
        bool overheard = false,
        Func<IPcmFilter>? runningColour = null,
        string? picture = null,
        string? utteranceCaption = null)
    {
        if (_held || Speaker(slot) is not { } provider || Refuses(provider))
        {
            return null;
        }

        var applied = colour ?? Colour(role, overheard: overheard);
        var running = runningColour ?? (colour is null ? Running(role, applied, overheard: overheard) : null);

        return await SpeakAsync(provider, text, channel, voice, group, applied, running, speaker, captioned, captionSpeaker, role, pinned: false, picture, utteranceCaption)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// A turn's speech in a story cast member's voice, with the member's own treatment and kept with the story run's lines, as
    /// <see cref="AnnounceAsync(Announcement, VoiceSelection?)"/> speaks the member's lines; null when nothing can speak it.
    /// </summary>
    private SpeechPipeline? CastTurnSpeech(D47.Core.Stories.PinnedVoice pinned, string group, string? translation, bool inCabin)
    {
        var crew = pinned is { IsCrewVoice: true, Fallback: null };

        if ((crew ? Speaker(VoiceGroup.Aboard) : CastSpeaker(pinned)) is not { } provider)
        {
            _logger.LogWarning("No {Provider} client to speak a reply in its pinned voice", pinned.ProviderId);
            return null;
        }

        var colour = D47.Core.Stories.CastVoice.Treatment(pinned);

        var speech = new SpeechPipeline(
            arbiter,
            provider,
            Introduce(crew ? Voice : new VoiceSelection(pinned.VoiceId) { Language = SpeakingLanguage }),
            group,
            loggers.CreateLogger<SpeechPipeline>(),
            colour: colour,
            speaker: CaptionSpeaker ?? SpeakingAs.ToString(),
            noted: Synthesised,
            captionSpeaker: CaptionSpeaker,
            address: _address,
            guardianTreated: IsGuardianTreated(SpeakingAs, colour),
            keep: true,
            running: D47.Core.Stories.CastVoice.Running(pinned),
            voiceRow: SpeechCapability.VoiceRowFor(SpeakingAs),
            picture: Picture,
            utteranceCaption: translation,
            levels: Levels,
            place: PlaceOf(SpeakingAs, CaptionSpeaker, crew ? Voice.VoiceId : pinned.VoiceId, inCabin));

        // A member in the crew voice speaks through the slot, so its failures count against the slot; a pinned voice's do not.
        if (crew)
        {
            speech.SynthesisFailed += OnSynthesisFailed;
            speech.VoiceRejected += OnVoiceRejected;
        }

        return speech;
    }

    /// <summary>
    /// The client for a cast member's voice: for a voice the Commander chose, one that speaks a failed sentence in the
    /// story's pinned voice, or the pinned voice outright when the chosen provider has no client.
    /// </summary>
    private ITtsProvider? CastSpeaker(D47.Core.Stories.PinnedVoice pinned)
    {
        var client = PinnedFor?.Invoke(pinned.ProviderId);

        if (pinned.Fallback is not { } fallback || PinnedFor?.Invoke(fallback.ProviderId) is not { } story)
        {
            return client;
        }

        var fallbackVoice = fallback.IsCrewVoice ? Voice.VoiceId ?? string.Empty : fallback.VoiceId;

        void Failed(string reason)
        {
            _logger.LogWarning("A story character's chosen {Provider} voice failed; its pinned voice speaks instead. {Reason}", pinned.ProviderId, reason);

            if (pinned.Key is { } key)
            {
                CastVoiceFailed?.Invoke(key, reason);
            }
        }

        if (client is null)
        {
            Failed($"d47 has no {pinned.ProviderId} voice.");
            return new D47.Core.Stories.FallingBackTtsProvider(story, story, fallbackVoice, _ => { }) { AlwaysFallBack = true };
        }

        return new D47.Core.Stories.FallingBackTtsProvider(client, story, fallbackVoice, Failed);
    }

    /// <summary>
    /// Renders <paramref name="text"/> with the client and treatment a line spoken as <paramref name="role"/>, or by a cast member
    /// in <paramref name="pinned"/>, gets, without queuing it to play or counting a failure against a slot.
    /// </summary>
    /// <param name="voice">The voice for the role, or for a cast member in the crew voice.</param>
    /// <param name="progress">Raised with the share of sentences rendered so far, on any thread.</param>
    public async Task<RenderedLine> RenderAsync(
        string text, VoiceRole role, VoiceSelection voice, D47.Core.Stories.PinnedVoice? pinned, Action<double>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(voice);

        ITtsProvider? provider;
        Func<AudioClip, AudioClip>? colour;

        if (pinned is { IsCrewVoice: true, Fallback: null } crew)
        {
            provider = Speaker(VoiceGroup.Aboard);
            colour = D47.Core.Stories.CastVoice.Treatment(crew);
        }
        else if (pinned is not null)
        {
            provider = CastSpeaker(pinned);
            voice = new VoiceSelection(pinned.VoiceId) { Language = voice.Language };
            colour = D47.Core.Stories.CastVoice.Treatment(pinned);
        }
        else
        {
            provider = Speaker(VoiceGroups.Of(role, null));
            colour = Colour(role);
        }

        if (provider is null)
        {
            return new RenderedLine(null, null);
        }

        string? failure = null;
        var splitter = new SentenceSplitter();
        var sentences = Math.Max(1, splitter.Push(text).Count + (splitter.Flush() is null ? 0 : 1));
        var rendered = 0;

        void Noted(SynthesisNote note)
        {
            Synthesised?.Invoke(note);
            progress?.Invoke(Math.Min(1, (double)Interlocked.Increment(ref rendered) / sentences));
        }

        // No running filter: an arriving clip is awaited whole and coloured, since nothing plays it as it arrives.
        await using var speech = new SpeechPipeline(
            arbiter,
            provider,
            Introduce(voice),
            "story-line-render",
            loggers.CreateLogger<SpeechPipeline>(),
            AudioChannel.Speech,
            colour,
            role.ToString(),
            captioned: false,
            Noted,
            address: _address,
            guardianTreated: IsGuardianTreated(role, colour),
            keep: true,
            voiceRow: SpeechCapability.VoiceRowFor(role),
            queue: false,
            levels: Levels);

        speech.SynthesisFailed += said => failure ??= said.Text;
        speech.Push(text);
        await speech.CompleteAsync().ConfigureAwait(false);

        return speech.Failures == 0 && speech.Kept is { } kept
            ? new RenderedLine(kept, null)
            : new RenderedLine(null, failure ?? $"{provider.Name} returned no audio.");
    }

    /// <summary>Speaks through <paramref name="provider"/> with the treatment already chosen, and returns what was queued.</summary>
    /// <param name="pinned">
    /// Whether the voice is a story cast member's rather than one from settings: a refusal or a failure is logged by the
    /// pipeline and neither written out of settings nor counted against the slot's provider.
    /// </param>
    private async Task<SpokenClip?> SpeakAsync(
        ITtsProvider provider,
        string text,
        AudioChannel channel,
        VoiceSelection? voice,
        string group,
        Func<AudioClip, AudioClip>? applied,
        Func<IPcmFilter>? running,
        string? speaker,
        bool captioned,
        string? captionSpeaker,
        VoiceRole role,
        bool pinned,
        string? picture = null,
        string? utteranceCaption = null)
    {
        // The voice is a parameter rather than always the ship AI's, because Phase 11 has several things to
        // say that are not the ship AI speaking — a re-voiced in-game message, a carrier's tower, a crew
        // member.
        await using var speech = new SpeechPipeline(
            arbiter,
            provider,
            Introduce(voice ?? Voice),
            group,
            loggers.CreateLogger<SpeechPipeline>(),
            channel,
            applied,
            speaker,
            captioned,
            Synthesised,
            captionSpeaker,
            _address,
            IsGuardianTreated(role, applied),
            keep: true,
            running: running,
            voiceRow: SpeechCapability.VoiceRowFor(role),
            picture: picture,
            utteranceCaption: utteranceCaption,
            levels: Levels,
            place: PlaceOf(role, speaker, (voice ?? Voice).VoiceId, inCabin: false));

        if (!pinned)
        {
            speech.SynthesisFailed += OnSynthesisFailed;
            speech.VoiceRejected += OnVoiceRejected;
        }

        speech.Push(text);
        await speech.CompleteAsync().ConfigureAwait(false);

        return speech.Kept;
    }

    /// <summary>Where a speaker sits; a name that is only the role's own is no name.</summary>
    private static float PlaceOf(VoiceRole role, string? name, string? voiceId, bool inCabin)
    {
        if (name is not null
            && (string.Equals(name, role.ToString(), StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, VoiceRoles.Called(role), StringComparison.OrdinalIgnoreCase)))
        {
            name = null;
        }

        return VoicePlace.Of(role, name, voiceId, inCabin);
    }

    /// <summary>The group a persona's introduction or gap reaction is spoken in.</summary>
    private const string PersonaGroup = "persona-acknowledgement";

    /// <summary>A newly selected core, acknowledging that it has been picked.</summary>
    public async Task AcknowledgePersonaAsync(string text, VoiceSelection? voice = null)
    {
        arbiter.DropGroup(PersonaGroup);

        await AnnounceAsync(text, AudioChannel.Speech, voice, PersonaGroup, speaker: "D47").ConfigureAwait(false);
    }

    /// <summary>Speaks one unprompted callout (Phase 8), and returns what was queued to play.</summary>
    public async Task<SpokenClip?> AnnounceAsync(Announcement announcement, VoiceSelection? voice = null)
    {
        if (_held || Refuses(announcement))
        {
            return null;
        }

        if (announcement.Urgency == CalloutUrgency.Urgent)
        {
            arbiter.SilenceForAlert();
        }

        // After the silence and before the speech, on the announcement's own channel, so the queue orders the
        // two: cue, then line.
        if (announcement.Cue is { } alert)
        {
            arbiter.Enqueue(new AudioRequest
            {
                Channel = announcement.Channel,
                Clip = cues().For(alert),

                // Written down as well as heard (#201).
                Caption = AlertCues.Caption(alert),
            });
        }

        _logger.LogDebug(
            "Speaking callout {Key} as {Role}", announcement.Key, announcement.Voice);

        if (announcement.Language is { } language)
        {
            voice = (voice ?? Voice) with { Language = language };
        }

        // A story's cast member, in the voice the story pinned and with the treatment the story gave them.
        if (announcement.Pinned is { IsCrewVoice: true, Fallback: null } crew)
        {
            return await AnnounceAsync(
                    announcement.Text,
                    announcement.Channel,
                    voice,
                    announcement.Group,
                    D47.Core.Stories.CastVoice.Treatment(crew),
                    announcement.Speaker is { Length: > 0 } member ? member : announcement.Voice.ToString(),
                    announcement.Transcript is null,
                    VoiceGroup.Aboard,
                    announcement.Speaker,
                    announcement.Voice,
                    runningColour: D47.Core.Stories.CastVoice.Running(crew),
                    picture: announcement.Picture,
                    utteranceCaption: announcement.Translation)
                .ConfigureAwait(false);
        }

        if (announcement.Pinned is { } pinned)
        {
            if (CastSpeaker(pinned) is not { } client)
            {
                _logger.LogWarning("No {Provider} client to speak {Key} in its pinned voice", pinned.ProviderId, announcement.Key);
                return null;
            }

            return await SpeakAsync(
                    client,
                    announcement.Text,
                    announcement.Channel,
                    new VoiceSelection(pinned.VoiceId) { Language = announcement.Language },
                    announcement.Group,
                    D47.Core.Stories.CastVoice.Treatment(pinned),
                    D47.Core.Stories.CastVoice.Running(pinned),
                    announcement.Speaker is { Length: > 0 } member ? member : announcement.Voice.ToString(),
                    announcement.Transcript is null,
                    announcement.Speaker,
                    announcement.Voice,
                    pinned: true,
                    announcement.Picture,
                    announcement.Translation)
                .ConfigureAwait(false);
        }

        // The role decides whether this is somebody in the ship or somebody transmitting to it.
        return await AnnounceAsync(
                announcement.Text,
                announcement.Channel,
                voice,

                // The group a reply may drop this by.
                announcement.Group,
                role: announcement.Voice,
                overheard: announcement.Overheard,

                // The sender where there is one and the role otherwise, which is the difference between "Ilse
                // Bruhn" and "Comms" in the log — and the reason for writing the voice down is being able
                // to tell two senders apart.
                speaker: announcement.Speaker is { Length: > 0 } named
                    ? named
                    : announcement.Voice.ToString(),

                // Anything already written onto the comms page is not also captioned.
                captioned: announcement.Transcript is null,

                // Which slot pays for it, and so which provider says it.
                slot: VoiceGroups.Of(announcement.Voice, announcement.CommsChannel),

                // And who to name on the caption when this is not d47 talking (#201).
                captionSpeaker: VoiceRoles.Called(announcement.Voice),

                // The speaker's picture, shown in the avatar while the line plays.
                picture: announcement.Picture,
                utteranceCaption: announcement.Translation)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Queues a written story's recorded line in place of synthesising it, captioned under its speaker's name; nothing when
    /// speech is off or waiting on the first run. Asks no provider, so nothing is billed.
    /// </summary>
    public void PlayRecorded(Announcement announcement, AudioClip recorded)
    {
        ArgumentNullException.ThrowIfNull(announcement);

        if (_held || SpeechOff())
        {
            return;
        }

        var name = announcement.Speaker is { Length: > 0 } speaker ? speaker : VoiceRoles.Called(announcement.Voice);

        arbiter.Enqueue(new AudioRequest
        {
            Channel = announcement.Channel,
            Clip = recorded,
            Group = announcement.Group,
            Caption = name is null ? announcement.Text : $"[{name}] {announcement.Text}",
            Picture = announcement.Picture,
            Place = PlaceOf(announcement.Voice, announcement.Speaker, voiceId: null, inCabin: false),
        });

        _logger.LogInformation("{Who} said: {Said}", name ?? "D47", announcement.Text);
    }

    private bool Refuses(Announcement announcement)
    {
        if (!PaidCallsStopped())
        {
            return false;
        }

        return announcement.Pinned switch
        {
            { IsCrewVoice: true, Fallback: null } => Speaker(VoiceGroup.Aboard) is { } crew && Refuses(crew),
            { } pinned => TtsProviderCatalog.Selected(pinned.ProviderId).Billed,
            _ => Speaker(VoiceGroups.Of(announcement.Voice, announcement.CommsChannel)) is { } slot && Refuses(slot),
        };
    }

    /// <summary>Raised as the loop moves.</summary>
    public event Action<LoopState>? StateEntered;

    public void EnterState(LoopState state) => EnterState(state, cue: true);

    /// <summary>Moves the loop, optionally without its cue.</summary>
    public void EnterState(LoopState state, bool cue)
    {
        // The arbiter calls back into Settle before these calls return, so the loop has to be showing the
        // state being entered first. Settle reading the state being left reopens the group just closed,
        // and a follow-up asked while the loop still sits in Answered goes unsuppressed (#61).
        _state = state;

        // A settled outcome leaves its reply queued, and the queued speech holds a podcast from there.
        arbiter.TurnInFlight = state is LoopState.Listening or LoopState.Transcribing or LoopState.Thinking or LoopState.Speaking;

        // Invented chatter gets out of the way the moment the Commander starts talking, or a turn starts
        // without them having talked at all — cut mid-word if it is playing, dropped if it is queued, and
        // refused until the loop settles, because the lines after it are synthesised while it is speaking
        // and would otherwise arrive behind the answer. Waiting for the answer is far too late:
        // transcription and the model together run to several seconds, and a four-line exchange finishes
        // inside them. Callouts and relayed in-game comms are in another group (#61).
        if (state is LoopState.Listening or LoopState.Thinking)
        {
            arbiter.CloseGroup(SpokenGroup.InventedChatter);
            arbiter.CloseGroup(SpokenGroup.Module);
        }
        else if (state == LoopState.Idle && _gameRunning)
        {
            arbiter.OpenGroup(SpokenGroup.InventedChatter);
            arbiter.OpenGroup(SpokenGroup.Module);
        }

        arbiter.EnterState(state, cues(), CuesEnabled && cue, BedEnabled);

        // Settle may have moved the loop on while that ran.
        if (_state == state)
        {
            StateEntered?.Invoke(state);
        }
    }

    /// <summary>Plays a state's cue, when cues are on, without moving the loop.</summary>
    public void Cue(LoopState state)
    {
        if (!CuesEnabled)
        {
            return;
        }

        arbiter.Enqueue(new AudioRequest
        {
            Channel = AudioChannel.Cue,
            Clip = cues().For(state),
        });
    }

    /// <summary>Returns the loop to idle once nothing is audible any more.</summary>
    public void Settle(AudioActivity activity)
    {
        if (activity.Channel is not null || activity.BedPlaying)
        {
            return;
        }

        if (_state is LoopState.Idle or LoopState.Listening or LoopState.Transcribing or LoopState.Thinking)
        {
            return;
        }

        _state = LoopState.Idle;
        arbiter.TurnInFlight = false;

        if (_gameRunning)
        {
            arbiter.OpenGroup(SpokenGroup.InventedChatter);
            arbiter.OpenGroup(SpokenGroup.Module);
        }

        StateEntered?.Invoke(LoopState.Idle);
    }

    private void OnSynthesisFailed(SynthesisFailure failure) => SynthesisFailed?.Invoke(failure);

    /// <summary>
    /// A radio link for an over-the-air role, the ship AI's Guardian treatment where one is switched
    /// on, and no treatment for every other role — Crew included (#225).
    /// </summary>
    private Func<AudioClip, AudioClip>? Colour(VoiceRole role, double signal = 1, bool overheard = false, bool inCabin = false) =>
        RadioVoice.Colours(role, signal, overheard, inCabin) ?? (role == VoiceRole.ShipAi ? (Away && AwayColour is { } away ? away : GuardianColour) : null);

    /// <summary>
    /// <see cref="Colour"/> as a running filter: the radio link for an over-the-air role, and
    /// <see cref="GuardianRunning"/> or <see cref="AwayRunning"/> where the resolved colour is the ship AI's own treatment; otherwise null.
    /// </summary>
    private Func<IPcmFilter>? Running(VoiceRole role, Func<AudioClip, AudioClip>? colour, double signal = 1, bool overheard = false, bool inCabin = false) =>
        RadioVoice.RunningColours(role, signal, overheard, inCabin)
        ?? (role != VoiceRole.ShipAi || colour is null ? null : colour == AwayColour ? AwayRunning : colour == GuardianColour ? GuardianRunning : null);

    /// <summary>Whether a resolved colour is the Guardian treatment rather than a radio link, for the log.</summary>
    private static bool IsGuardianTreated(VoiceRole role, Func<AudioClip, AudioClip>? colour) =>
        role == VoiceRole.ShipAi && colour is not null;

    /// <summary>The same selection with the voice's name attached, where the host can say what it is.</summary>
    internal VoiceSelection Introduce(VoiceSelection voice) =>
        voice.Name is { Length: > 0 } || voice.VoiceId is not { Length: > 0 } id
            ? voice
            : voice with { Name = VoiceName?.Invoke(id) };

    private void OnVoiceRejected(string voiceId) => VoiceRejected?.Invoke(voiceId);
}
