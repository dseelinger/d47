using System.Threading.Channels;
using D47.Core.Speech;
using Microsoft.Extensions.Logging;

namespace D47.Core.Audio;

/// <summary>What one sentence was rendered by, and how long it took (#164).</summary>
/// <param name="Phonemes">
/// The phoneme string the phonemiser emitted, for a provider that speaks phonemes rather than text.
/// </param>
/// <param name="Elapsed">From the request to the whole clip.</param>
/// <param name="FirstAudio">From the request to the first byte, for a clip that arrived in parts; otherwise null.</param>
public sealed record SynthesisNote(
    string Text,
    string Provider,
    string? Voice,
    string? Phonemes,
    TimeSpan Elapsed,
    TimeSpan? FirstAudio = null);

/// <summary>One reply, spoken.</summary>
public sealed class SpeechPipeline : IAsyncDisposable
{
    private readonly AudioArbiter _arbiter;

    /// <summary>Whether rendered clips are queued to play; when false they are only kept, and a silence does not abandon them.</summary>
    private readonly bool _queue;
    private readonly ITtsProvider _tts;

    /// <summary>The voice in force.</summary>
    private VoiceSelection _voice;
    private readonly string _group;
    private readonly ILogger _logger;

    private readonly SentenceSplitter _splitter = new();
    private readonly Channel<Task<Spoken?>> _rendered = Channel.CreateUnbounded<Task<Spoken?>>();

    /// <summary>
    /// Closed sentences waiting for the rest of their group, for a provider that asked to be handed
    /// more than one at a time (<see cref="ITtsProvider.GroupsSentencesUpTo"/>).
    /// </summary>
    private readonly List<string> _gathering = [];

    /// <summary>How long <see cref="_gathering"/> would be once joined.</summary>
    private int _gathered;

    /// <summary>Whether a group has gone for rendering yet.</summary>
    private bool _spoke;

    /// <summary>Which channel the rendered sentences enter the arbiter on.</summary>
    private readonly AudioChannel _channel;

    /// <summary>
    /// What every rendered sentence is put through before it reaches the queue, or null for the voice
    /// as the provider sent it.
    /// </summary>
    private readonly Func<AudioClip, AudioClip>? _colour;

    /// <summary>
    /// Whether <see cref="_colour"/> is the Guardian voice rather than a radio link — the two would
    /// otherwise both read as "over the air" in the log (#225).
    /// </summary>
    private readonly bool _guardianTreated;

    /// <summary>
    /// Makes a fresh filter for each clip, which then plays while it arrives in place of <see cref="_colour"/>;
    /// or null. Over a whole clip it must give the same bytes as <see cref="_colour"/>.
    /// </summary>
    private readonly Func<IPcmFilter>? _running;

    /// <summary>
    /// Who this is, for the log line — a sender's name, a role, or null when the caller has nothing
    /// more specific to say than the group already does.
    /// </summary>
    private readonly string? _speaker;

    /// <summary>Whether what is said here should also be read in the headset.</summary>
    private readonly bool _captioned;

    /// <summary>
    /// Who to name on the caption, or null for the speaker a caption band is already understood to
    /// belong to (#201).
    /// </summary>
    private readonly string? _captionSpeaker;

    /// <summary>
    /// The caption for the whole utterance, carried by the first request in place of each sentence's own
    /// text; null to caption each sentence.
    /// </summary>
    private readonly string? _utteranceCaption;

    /// <summary>Whether the speaker ID has already gone out for this utterance.</summary>
    private int _attributed;

    /// <summary>Told what each sentence was rendered by, or null when nobody is recording.</summary>
    private readonly Action<SynthesisNote>? _noted;

    /// <summary>Drops a repeated "Commander" from what is spoken, shared with every other pipeline (#196).</summary>
    private readonly SpokenAddress? _address;

    private readonly CancellationTokenSource _abandon = new();
    private readonly Task _drain;

    private int _failures;

    /// <summary>Whether the voice has already been written down for this utterance.</summary>
    private int _recorded;

    /// <summary>The clips queued to play, in order, when the caller asked for them to be kept; otherwise null.</summary>
    private readonly List<Task<AudioClip>>? _kept;

    /// <summary>Every clip queued while still arriving; written by the drain, and <see cref="CompleteAsync"/> waits for them.</summary>
    private readonly List<Task<AudioClip>> _arriving = [];

    /// <summary>The row this pipeline's voice was cast in where it is not the provider's own, or null.</summary>
    private readonly string? _voiceRow;

    /// <summary>The picture name of the speaker, carried on every request, or null.</summary>
    private readonly string? _picture;

    /// <summary>
    /// Where each voice's leveller ended, when every rendered clip is levelled ahead of <see cref="_colour"/> or
    /// <see cref="_running"/>; or null for the voice at the level the provider sent it.
    /// </summary>
    private readonly SpeechLevels? _levels;

    /// <summary>Where the speaker sits, set on every request queued.</summary>
    private readonly float _place;

    /// <summary><param name="Text"> The written form: no delivery direction in it, ever.</summary>
    /// <param name="Text">The written form: no delivery direction in it, ever.</param>
    /// <param name="Directed">
    /// The same words with the direction still in place, where any was written and the provider
    /// performs it.
    /// </param>
    /// <param name="Clip">The whole clip, coloured; null when <paramref name="Arriving"/> is set.</param>
    /// <param name="Arriving">
    /// The clip still arriving, as the provider sends it or through the running filters; null when <paramref name="Clip"/> is set.
    /// </param>
    private sealed record Spoken(string Text, string Directed, AudioClip? Clip, ArrivingClip? Arriving);

    public SpeechPipeline(
        AudioArbiter arbiter,
        ITtsProvider tts,
        VoiceSelection voice,
        string group,
        ILogger logger,
        AudioChannel channel = AudioChannel.Speech,
        Func<AudioClip, AudioClip>? colour = null,
        string? speaker = null,
        bool captioned = true,

        // Appended rather than slotted in beside the parameters it most resembles: every caller here passes
        // positionally, so a parameter added in the middle silently rebinds every argument after it
        // (remediation.md 11, item 9).
        Action<SynthesisNote>? noted = null,
        string? captionSpeaker = null,
        SpokenAddress? address = null,
        bool guardianTreated = false,
        bool keep = false,
        Func<IPcmFilter>? running = null,
        string? voiceRow = null,
        string? picture = null,
        string? utteranceCaption = null,
        bool queue = true,
        SpeechLevels? levels = null,
        float place = 0f)
    {
        _arbiter = arbiter;
        _queue = queue;
        _tts = tts;
        _voice = voice;
        _group = group;
        _logger = logger;
        _channel = channel;
        _colour = colour;
        _guardianTreated = guardianTreated;
        _running = running;
        _speaker = speaker;
        _captioned = captioned;
        _noted = noted;
        _captionSpeaker = captionSpeaker;
        _address = address;
        _kept = keep ? [] : null;
        _voiceRow = voiceRow;
        _picture = picture;
        _levels = levels;
        _place = place;
        _utteranceCaption = utteranceCaption is { Length: > 0 } ? utteranceCaption : null;

        // Shut up has to reach synthesis, not just the queue.
        if (_queue)
        {
            _arbiter.Silenced += Abandon;
        }

        _drain = DrainAsync();
    }

    /// <summary>What a failure says, naming the cast row rather than the provider's when the voice is what is missing.</summary>
    private SynthesisFailure FailureOf(Exception ex) => new(
        ex.Message,
        ex is TtsException tts
            ? tts.Fault == TtsFault.NoVoice && _voiceRow is not null ? _voiceRow : tts.SettingKey
            : null);

    /// <summary>Raised when the provider could not synthesise.</summary>
    public event Action<SynthesisFailure>? SynthesisFailed;

    /// <summary>Raised with a voice id the provider refused, once per pipeline.</summary>
    public event Action<string>? VoiceRejected;

    /// <summary>
    /// What was queued to play, once <see cref="CompleteAsync"/> has returned, or null when nothing was or the
    /// pipeline was not asked to keep it.
    /// </summary>
    public SpokenClip? Kept =>
        _kept?.Where(clip => clip.IsCompletedSuccessfully).Select(clip => clip.Result).ToList() is { Count: > 0 } kept
            ? new SpokenClip(kept, _tts.Id, _voice.VoiceId)
            : null;

    /// <summary>How many sentences failed to render.</summary>
    public int Failures => Volatile.Read(ref _failures);

    /// <summary>Feeds one model delta.</summary>
    public void Push(string delta)
    {
        foreach (var sentence in _splitter.Push(delta))
        {
            Group(sentence);
        }

        // The first group of a turn goes with whatever has arrived, however little. That is the Phase
        // 5 latency win and it is not negotiable: waiting for a group to fill would put a whole group's worth
        // of streaming in front of the first sound.
        if (!_spoke)
        {
            Gathered();
        }
    }

    /// <summary>One closed sentence, either rendered on its own or added to the group being gathered.</summary>
    private void Group(string sentence)
    {
        if (_tts.GroupsSentencesUpTo is var budget && budget <= 0)
        {
            Render(sentence);
            return;
        }

        // A sentence that will not fit closes the group in front of it rather than being cut, and one longer
        // than the whole budget is its own group.
        if (_gathering.Count > 0 && _gathered + 1 + sentence.Length > budget)
        {
            Gathered();
        }

        _gathered += (_gathering.Count == 0 ? 0 : 1) + sentence.Length;
        _gathering.Add(sentence);

        if (_gathered >= budget)
        {
            Gathered();
        }
    }

    /// <summary>Sends the gathered group to be rendered, if there is one.</summary>
    private void Gathered()
    {
        if (_gathering.Count == 0)
        {
            return;
        }

        Render(string.Join(' ', _gathering));

        _gathering.Clear();
        _gathered = 0;
        _spoke = true;
    }

    /// <summary>The stream ended.</summary>
    public async Task CompleteAsync()
    {
        if (_splitter.Flush() is { } tail)
        {
            Group(tail);
        }

        Gathered();

        _rendered.Writer.TryComplete();
        await _drain.ConfigureAwait(false);

        // Disposal cancels synthesis, so a clip still arriving would be cut short by it.
        await ((Task)Task.WhenAll(_arriving)).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
    }

    /// <summary>Stop.</summary>
    public void Abandon()
    {
        _rendered.Writer.TryComplete();

        if (!_abandon.IsCancellationRequested)
        {
            _abandon.Cancel();
        }
    }

    /// <summary>One sentence, in both of its forms.</summary>
    private void Render(string sentence)
    {
        // Markdown first, and for the whole sentence rather than the spoken half alone: a model writes
        // **bold** without being asked, a voice reads the asterisks aloud, and a caption or a "said:" line
        // carrying them is markup on a surface that renders none.
        var plain = PlainSpeech.Strip(sentence);

        // Delivery direction parts company from the words here, and this is the only place it could: the
        // written form goes to the caption and the panel, the spoken form goes on the wire, and only one of
        // the two may carry [sighs].
        var written = AudioTags.Strip(plain);

        if (written.Length == 0)
        {
            return;
        }

        var directed = AudioTags.For(plain, _tts.Performs);
        var spoken = directed;

        // The rewrites write English words.
        if (SpokenLanguage.IsEnglish(_voice.Language))
        {
            spoken = SpokenRatingA.Rewrite(
                SpokenUnits.Rewrite(SpokenDesignations.Rewrite(SpokenNumerals.Expand(spoken))));

            if (_address is not null)
            {
                spoken = _address.Rewrite(spoken);
            }
        }

        // The address was all there was to say — nothing left to send the provider (#196).
        if (!spoken.Any(char.IsLetterOrDigit))
        {
            return;
        }

        _rendered.Writer.TryWrite(SynthesizeAsync(written, spoken, directed));
    }

    /// <summary>
    /// <param name="directed"> The sentence with its delivery direction still in it, for the log.
    /// </summary>
    /// <param name="directed">
    /// The sentence with its delivery direction still in it, for the log.
    /// </param>
    private async Task<Spoken?> SynthesizeAsync(
        string sentence,
        string spoken,
        string directed)
    {
        try
        {
            return await StreamAsync(sentence, spoken, directed).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Abandoned.
            return null;
        }
        catch (TtsException ex) when (ex.Fault == TtsFault.VoiceRejected && Forget() is { } refused)
        {
            // The one failure d47 can do something about.
            _logger.LogWarning(
                "{Voice} was refused; dropping it and letting the provider choose. {Because}",
                refused,
                ex.Message);

            VoiceRejected?.Invoke(refused);

            return await SpeakWithoutAVoiceAsync(sentence, spoken, directed).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Interlocked.Increment(ref _failures);
            _logger.LogWarning(ex, "Could not synthesise a sentence; it will not be spoken");
            SynthesisFailed?.Invoke(FailureOf(ex));
            return null;
        }
    }

    /// <summary>
    /// A clip still arriving is queued as it arrives, through the leveller and a fresh running filter where there are
    /// any, or as it is. Anything else is awaited whole, levelled and coloured, which gives the bytes the filters would.
    /// </summary>
    private async Task<Spoken> ArrivedAsync(
        string sentence,
        string spoken,
        string directed,
        ArrivingClip arriving,
        long started)
    {
        var leveller = _levels?.For(_tts.Id, _voice.VoiceId);

        if ((_running is not null || _colour is null) && !arriving.IsComplete)
        {
            _ = NoteWhenWholeAsync(sentence, spoken, arriving, started);

            IPcmFilter? filter = (leveller, _running) switch
            {
                (null, null) => null,
                (null, { } running) => running(),
                ({ } level, null) => level,
                ({ } level, { } running) => new SeriesPcmFilter(level, running()),
            };

            return new Spoken(sentence, directed, Clip: null, filter is null ? arriving : arriving.Through(filter));
        }

        var clip = await arriving.Whole.ConfigureAwait(false);
        Note(sentence, spoken, arriving, started);

        var levelled = leveller is null ? clip : leveller.Run(clip);

        return new Spoken(sentence, directed, _colour is null ? levelled : _colour(levelled), Arriving: null);
    }

    /// <summary>Notes an arriving clip once it is whole; one that fails part-way counts as a failure.</summary>
    private async Task NoteWhenWholeAsync(string sentence, string spoken, ArrivingClip arriving, long started)
    {
        try
        {
            await arriving.Whole.ConfigureAwait(false);
            Note(sentence, spoken, arriving, started);
        }
        catch (OperationCanceledException)
        {
            // Abandoned.
        }
        catch (Exception ex)
        {
            Interlocked.Increment(ref _failures);
            SynthesisFailed?.Invoke(FailureOf(ex));
        }
    }

    /// <summary>
    /// Writes down which voice this was actually spoken in (remediation.md, "In the log file, record
    /// which voice was used").
    /// </summary>
    private void Record()
    {
        if (Interlocked.Exchange(ref _recorded, 1) == 1)
        {
            return;
        }

        _logger.LogInformation(
            "Spoken by {Who} in {Voice} through {Provider} ({Group}, {Link})",
            _speaker ?? "D47",
            Named(_voice),

            // Which service said it, asked of the client rather than of settings, so it names what actually
            // spoke rather than what is currently selected (2026-08-28). A voice id means nothing without
            // it. Since Phase 57 six slots can name three providers at once, and this line read "Spoken
            // by Boe Dock in pFQStpMdprGFILRDrWR2" — an opaque id, with no way to tell whose it was or which
            // of the three was billed for it.
            _tts.Name,
            _group,

            // Which side of the hull this came from, because "it did not sound like a radio" is otherwise a
            // report with nothing to check it against.
            _colour is null && _running is null ? "in the room" : _guardianTreated ? "guardian-treated" : "over the air");
    }

    /// <summary>
    /// Hands one sentence's rendering to whoever is recording, and logs a streamed group's timing at Debug.
    /// </summary>
    private void Note(string sentence, string spoken, ArrivingClip arriving, long started)
    {
        var elapsed = System.Diagnostics.Stopwatch.GetElapsedTime(started);
        TimeSpan? firstAudio = arriving.FirstAppendedAt is { } first
            ? System.Diagnostics.Stopwatch.GetElapsedTime(started, first)
            : null;

        if (firstAudio is { } heard)
        {
            _logger.LogDebug(
                "{Provider} streamed a group: FirstAudio {FirstAudio:0} ms, whole clip {Elapsed:0} ms",
                _tts.Name,
                heard.TotalMilliseconds,
                elapsed.TotalMilliseconds);
        }

        _noted?.Invoke(new SynthesisNote(
            sentence,
            _tts.Name,
            Named(_voice),
            _tts.Phonemes(spoken, _voice),
            elapsed,
            firstAudio));
    }

    /// <summary>
    /// The voice as a person would say it: the name with the id beside it, the id alone when no name
    /// was resolved, and a plain sentence when there is no voice at all.
    /// </summary>
    private static string Named(VoiceSelection voice) => voice switch
    {
        { VoiceId: { Length: > 0 } id } when CustomVoices.IsId(id) => id,
        { VoiceId: { Length: > 0 } id, Name: { Length: > 0 } name } => $"{name} ({id})",
        { VoiceId: { Length: > 0 } id } => id,
        _ => "the provider's own voice",
    };

    /// <summary>
    /// Drops the voice, and answers what it was — or null if it has already been dropped, which is what
    /// stops several sentences failing at once from each raising the same complaint.
    /// </summary>
    private string? Forget()
    {
        var refused = Interlocked.Exchange(ref _voice, _voice with { VoiceId = null }).VoiceId;

        return string.IsNullOrEmpty(refused) ? null : refused;
    }

    /// <summary>Streams the sentence from the provider, records it and returns it as it arrives.</summary>
    private async Task<Spoken> StreamAsync(string sentence, string spoken, string directed)
    {
        var started = System.Diagnostics.Stopwatch.GetTimestamp();

        var arriving = await _tts
            .StreamAsync(spoken, _voice, _abandon.Token)
            .ConfigureAwait(false);

        Record();

        return await ArrivedAsync(sentence, spoken, directed, arriving, started).ConfigureAwait(false);
    }

    /// <summary>The same sentence again with no voice named, so the provider falls back to its own.</summary>
    private async Task<Spoken?> SpeakWithoutAVoiceAsync(
        string sentence,
        string spoken,
        string directed)
    {
        try
        {
            return await StreamAsync(sentence, spoken, directed).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (Exception ex)
        {
            Interlocked.Increment(ref _failures);
            _logger.LogWarning(ex, "Could not synthesise a sentence; it will not be spoken");
            SynthesisFailed?.Invoke(FailureOf(ex));
            return null;
        }
    }

    /// <summary>
    /// The caption text, with a speaker ID in front of it the first time somebody who is not the ship's
    /// AI says something (#201).
    /// </summary>
    private string Attributed(string text) =>
        _captionSpeaker is { Length: > 0 } named && Interlocked.Exchange(ref _attributed, 1) == 0
            ? $"[{named}] {text}"
            : text;

    private async Task DrainAsync()
    {
        var said = new System.Text.StringBuilder();
        var firstRequest = true;

        try
        {
            await foreach (var pending in _rendered.Reader.ReadAllAsync().ConfigureAwait(false))
            {
                // Awaiting in read order is what keeps the reply in order while still letting every sentence
                // render concurrently.
                var spoken = await pending.ConfigureAwait(false);

                if (spoken is null || _abandon.IsCancellationRequested)
                {
                    continue;
                }

                var caption = !_captioned
                    ? null
                    : _utteranceCaption is null
                        ? Attributed(spoken.Text)
                        : firstRequest ? Attributed(_utteranceCaption) : null;

                firstRequest = false;

                if (_queue)
                {
                    _arbiter.Enqueue(new AudioRequest
                    {
                        Channel = _channel,
                        Clip = spoken.Clip,
                        Arriving = spoken.Arriving,
                        Group = _group,
                        Caption = caption,
                        Picture = _picture,
                        Place = _place,
                    });
                }

                var whole = spoken.Arriving?.Whole ?? Task.FromResult(spoken.Clip!);

                if (spoken.Arriving is not null)
                {
                    _arriving.Add(whole);
                }

                _kept?.Add(whole);

                // Accumulated here rather than where the text arrived, because this is the point a sentence
                // is actually going to be heard.
                said.Append(said.Length == 0 ? string.Empty : " ").Append(spoken.Directed);
            }
        }
        catch (OperationCanceledException)
        {
        // Abandoned mid-drain.
        }

        Said(said);
    }

    /// <summary>Writes down what was spoken, beside <see cref="Record"/>'s note of who spoke it.</summary>
    private void Said(System.Text.StringBuilder said)
    {
        if (said.Length == 0 || !_queue)
        {
            return;
        }

        _logger.LogInformation(
            "{Who} said: {Said}",
            _speaker ?? "D47",
            said.ToString());
    }

    public async ValueTask DisposeAsync()
    {
        _arbiter.Silenced -= Abandon;
        Abandon();

        try
        {
            await _drain.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        // Expected when disposal is what abandoned it.
        }

        _abandon.Dispose();
    }
}
