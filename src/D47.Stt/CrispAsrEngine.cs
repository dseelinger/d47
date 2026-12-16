using D47.Core.Listening;
using Microsoft.Extensions.Logging;

namespace D47.Stt;

/// <summary>The Cohere Nano, through the CrispASR library beside the exe, on the CPU.</summary>
/// <param name="installRoot">The folder <see cref="CrispAsrLibrary.LibraryPath"/> starts from.</param>
internal sealed class CrispAsrEngine(string installRoot, ILogger<CrispAsrEngine> logger) : ILocalEngine
{
    /// <summary>How much a hotword raises the score of its own tokens. At 6 and above the transcripts break down.</summary>
    internal const float HotwordBoost = 4;

    private CrispAsrFunctions? _functions;
    private CrispAsrSession? _session;

    /// <summary>The hotwords the open session has; a new session has none.</summary>
    private string _hotwords = string.Empty;

    public SpeechRuntime Runtime => SpeechRuntime.CrispAsr;

    public string? Load(string path, string modelId, bool useGpu)
    {
        if (!File.Exists(path))
        {
            return $"The model file {Path.GetFileName(path)} is not on disk.";
        }

        if (!SpeechModels.ProcessorRunsCrispAsr)
        {
            return $"{modelId} needs a processor with AVX2 and FMA, and this one lacks them. Choose a Whisper model in Settings.";
        }

        try
        {
            _functions ??= new CrispAsrFunctions(CrispAsrLibrary.Load(CrispAsrLibrary.LibraryPath(installRoot)));

            _session = CrispAsrSession.Open(
                _functions,
                path,
                CrispAsrLibrary.RequiredBackend,
                LocalTranscriber.ThreadsFor(Environment.ProcessorCount));
        }
        catch (DllNotFoundException ex)
        {
            logger.LogError(ex, "Could not load CrispASR's library for {Model}", modelId);

            return CrispAsrLibrary.WhyNotLoaded(CrispAsrLibrary.LibraryPath(installRoot), ex.Message);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Could not load {Model}", modelId);
            Unload();

            return $"The model could not be loaded: {ex.Message}";
        }

        if (_session is null)
        {
            logger.LogError("CrispASR could not open {File} for {Model}", Path.GetFileName(path), modelId);

            return $"The model file {Path.GetFileName(path)} could not be opened.";
        }

        logger.LogInformation("Loaded speech model {Model} on the CPU", modelId);

        return null;
    }

    /// <summary>
    /// The library cannot be interrupted, so cancellation is read before the transcription and after it. Its
    /// confidence is always 1.
    /// </summary>
    public Task<Transcription> TranscribeAsync(
        Utterance utterance,
        IReadOnlyList<string> properNouns,
        CancellationToken cancellationToken) =>
        Task.Run(() => Transcribe(utterance, properNouns, cancellationToken), cancellationToken);

    private Transcription Transcribe(
        Utterance utterance,
        IReadOnlyList<string> properNouns,
        CancellationToken cancellationToken)
    {
        if (_session is not { } session)
        {
            return new Transcription(string.Empty);
        }

        var hotwords = ProperNouns.Hotwords(properNouns);

        if (!string.Equals(hotwords, _hotwords, StringComparison.Ordinal))
        {
            session.SetHotwords(hotwords, HotwordBoost);
            _hotwords = hotwords;
        }

        cancellationToken.ThrowIfCancellationRequested();

        var text = session.Transcribe(utterance.Samples);

        cancellationToken.ThrowIfCancellationRequested();

        return new Transcription(text);
    }

    public void Unload()
    {
        _session?.Dispose();
        _session = null;
        _hotwords = string.Empty;
    }

    public void Dispose() => Unload();
}
