using D47.Core.Listening;
using D47.Core.Viewing;
using D47.Core.Vr;
using Microsoft.Extensions.Logging;

namespace D47.Stt;

/// <summary>Writes captions with the captioner for the runtime of the selected speech model.</summary>
public sealed class SelectedSoundtrackCaptioner : ISoundtrackCaptioner, IDisposable
{
    private const string NoModel = "Writing captions needs a speech model on this computer. Choose one in Settings › Speech recognition.";

    private readonly Func<SpeechRuntime?> _selected;
    private readonly WhisperSoundtrackCaptioner _whisper;
    private readonly CrispAsrSoundtrackCaptioner _crispAsr;

    /// <param name="selected">The runtime of the selected model when it is on disk, or null when it is not.</param>
    /// <param name="whisperFile">The Whisper model file and whether it runs on the GPU.</param>
    /// <param name="crispAsrFile">The CrispASR model file.</param>
    /// <param name="installRoot">The folder <see cref="CrispAsrLibrary.LibraryPath"/> starts from.</param>
    /// <param name="listenerBusy">Whether the Listener is listening or transcribing, which writing gives way to.</param>
    public SelectedSoundtrackCaptioner(
        Func<SpeechRuntime?> selected,
        Func<(string Path, bool UseGpu)?> whisperFile,
        Func<string?> crispAsrFile,
        string installRoot,
        Func<bool> listenerBusy,
        ILoggerFactory loggers)
    {
        _selected = selected;
        _whisper = new WhisperSoundtrackCaptioner(whisperFile, listenerBusy, loggers.CreateLogger<WhisperSoundtrackCaptioner>());
        _crispAsr = new CrispAsrSoundtrackCaptioner(installRoot, crispAsrFile, listenerBusy, loggers.CreateLogger<CrispAsrSoundtrackCaptioner>());
    }

    public string? Unavailable => Current is { } current ? current.Unavailable : NoModel;

    public Task<IReadOnlyList<SubtitleCue>> CaptionAsync(Utterance sound, CancellationToken cancellationToken) =>
        (Current ?? throw new InvalidOperationException(NoModel)).CaptionAsync(sound, cancellationToken);

    public void Release()
    {
        _whisper.Release();
        _crispAsr.Release();
    }

    public void Dispose()
    {
        _whisper.Dispose();
        _crispAsr.Dispose();
    }

    private ISoundtrackCaptioner? Current => _selected() switch
    {
        SpeechRuntime.Whisper => _whisper,
        SpeechRuntime.CrispAsr => _crispAsr,
        _ => null,
    };
}
