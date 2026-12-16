using D47.Core.Listening;
using D47.Core.Viewing;
using D47.Core.Vr;
using Microsoft.Extensions.Logging;

namespace D47.Stt;

/// <summary>
/// Writes captions with a CrispASR session of its own, opened from a model file on the first stretch, so a stretch never
/// holds up the Listener's session. Each cue is made from the words' times by <see cref="CaptionCues"/>.
/// </summary>
/// <param name="installRoot">The folder <see cref="CrispAsrLibrary.LibraryPath"/> starts from.</param>
/// <param name="modelFile">The model file, or null when none is on disk.</param>
/// <param name="listenerBusy">Whether the Listener is listening or transcribing, which writing gives way to.</param>
internal sealed class CrispAsrSoundtrackCaptioner(
    string installRoot,
    Func<string?> modelFile,
    Func<bool> listenerBusy,
    ILogger<CrispAsrSoundtrackCaptioner> logger,
    TimeProvider? time = null) : ISoundtrackCaptioner, IDisposable
{
    private readonly SemaphoreSlim _one = new(1, 1);
    private readonly TimeProvider _time = time ?? TimeProvider.System;

    private CrispAsrFunctions? _functions;
    private CrispAsrSession? _session;
    private string? _loaded;
    private bool _disposed;

    public string? Unavailable =>
        modelFile() is not null && SpeechModels.ProcessorRunsCrispAsr
            ? null
            : "Writing captions needs a speech model on this computer. Choose one in Settings › Speech recognition.";

    public async Task<IReadOnlyList<SubtitleCue>> CaptionAsync(Utterance sound, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(sound);

        await _one.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);

            var session = Load()
                ?? throw new InvalidOperationException(Unavailable ?? "The speech model could not be loaded to write captions.");

            return await GivesWayToListener
                .RunAsync(token => Task.Run(() => Write(session, sound, token), token), listenerBusy, _time, cancellationToken)
                .ConfigureAwait(false);
        }
        finally
        {
            _one.Release();
        }
    }

    public void Release()
    {
        if (_disposed)
        {
            return;
        }

        _one.Wait();

        try
        {
            Unload();
        }
        finally
        {
            _one.Release();
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        Release();
        _disposed = true;
        _one.Dispose();
    }

    /// <summary>The library cannot be interrupted, so the call finishes and the token is read after it.</summary>
    private static IReadOnlyList<SubtitleCue> Write(CrispAsrSession session, Utterance sound, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();

        var words = session.TranscribeWords(sound.Samples);

        token.ThrowIfCancellationRequested();

        return CaptionCues.From(words);
    }

    private CrispAsrSession? Load()
    {
        var path = modelFile();

        if (path is null || !SpeechModels.ProcessorRunsCrispAsr)
        {
            Unload();
            return null;
        }

        if (_session is not null && _loaded == path)
        {
            return _session;
        }

        Unload();

        try
        {
            _functions ??= new CrispAsrFunctions(CrispAsrLibrary.Load(CrispAsrLibrary.LibraryPath(installRoot)));
            _session = CrispAsrSession.Open(
                _functions,
                path,
                CrispAsrLibrary.RequiredBackend,
                LocalTranscriber.ThreadsFor(Environment.ProcessorCount));

            if (_session is null)
            {
                logger.LogError("CrispASR could not open {File} to write captions", Path.GetFileName(path));
                return null;
            }

            _session.EnableWordTimestamps();
            _loaded = path;

            logger.LogInformation("Loaded {File} to write captions", Path.GetFileName(path));
            return _session;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not load {File} to write captions", Path.GetFileName(path));
            Unload();
            return null;
        }
    }

    private void Unload()
    {
        _session?.Dispose();
        _session = null;
        _loaded = null;
    }
}
