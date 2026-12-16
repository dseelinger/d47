namespace D47.Core.Listening;

/// <summary>A transcriber that runs a model file on this machine.</summary>
public interface ILocalTranscriber : ISpeechTranscriber
{
    /// <summary>The id of the loaded model, or null.</summary>
    string? Model { get; }

    /// <summary>Whether a load is queued or running.</summary>
    bool IsLoading { get; }

    /// <summary>
    /// Completed when no load is pending. Wait on it before concluding that nothing is loaded, or a press
    /// made while the model is still loading is answered with an empty transcription (#147).
    /// </summary>
    Task Ready { get; }

    /// <summary>
    /// Loads a model file on the thread pool. A request made while one is pending supersedes it, and the
    /// superseded request's result is false.
    /// </summary>
    Task<bool> LoadAsync(SpeechModel model, string path, bool useGpu);

    /// <summary>Drops the loaded model and any pending load; another can be loaded afterwards.</summary>
    void Unload();
}
