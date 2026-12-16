using D47.Core.Listening;

namespace D47.Stt;

/// <summary>
/// One runtime that <see cref="LocalTranscriber"/> loads models with. Its caller makes one call at a time.
/// </summary>
internal interface ILocalEngine : IDisposable
{
    SpeechRuntime Runtime { get; }

    /// <summary>
    /// Loads a model file into an engine with nothing loaded. Returns null when it loaded, or a sentence saying
    /// why it did not, with nothing left loaded.
    /// </summary>
    string? Load(string path, string modelId, bool useGpu);

    /// <summary>
    /// The words and the confidence; the caller fills in the model and the elapsed time. Throws when the
    /// transcription fails.
    /// </summary>
    Task<Transcription> TranscribeAsync(
        Utterance utterance,
        IReadOnlyList<string> properNouns,
        CancellationToken cancellationToken);

    /// <summary>Releases the loaded model, if there is one.</summary>
    void Unload();
}
