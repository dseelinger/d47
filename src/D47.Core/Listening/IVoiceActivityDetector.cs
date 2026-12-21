namespace D47.Core.Listening;

/// <summary>Decides from audio whether somebody is talking, for the hands-free modes of <see cref="ListenGate"/>.</summary>
public interface IVoiceActivityDetector
{
    /// <summary>How long the quiet after a sentence has to last before the utterance is over.</summary>
    TimeSpan Hangover { get; set; }

    /// <summary>Feeds audio at the gate's sample rate and says whether the answer changed.</summary>
    VoiceActivity Write(ReadOnlySpan<float> samples);

    /// <summary>Forgets everything it has heard.</summary>
    void Reset();

    /// <summary>Drops its own idea of an utterance without reporting an end, keeping what it knows of the room.</summary>
    void Settle();
}
