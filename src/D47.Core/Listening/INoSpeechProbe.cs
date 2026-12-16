namespace D47.Core.Listening;

/// <summary>An unprompted second opinion on whether a clip contains speech at all (#196).</summary>
public interface INoSpeechProbe : IDisposable
{
    /// <summary>
    /// How likely it is that the clip holds no speech, 0 to 1, or null where there is no answer: the probe's
    /// model is not in <paramref name="modelsFolder"/>, or the probe failed.
    /// </summary>
    Task<double?> NoSpeechAsync(
        Utterance utterance,
        string modelsFolder,
        CancellationToken cancellationToken = default);
}
