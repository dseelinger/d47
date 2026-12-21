namespace D47.Core.Listening;

/// <summary>
/// Turns a model's speech probability, one value per frame, into the start and end of an utterance.
/// </summary>
/// <param name="frame">How much audio each probability covers.</param>
public sealed class SpeechProbabilityRule(TimeSpan frame)
{
    /// <summary>A frame at or over this is speech.</summary>
    public const float SpeechAt = 0.5f;

    /// <summary>A frame under this, while speaking, starts the hangover.</summary>
    public const float QuietBelow = 0.35f;

    /// <summary>How many speech frames in a row open an utterance.</summary>
    public const int OnsetFrames = 2;

    private int _speechFrames;

    /// <summary>Frames since the hangover began, or -1 while it has not.</summary>
    private int _quietFrames = -1;

    private bool _speaking;

    public TimeSpan Frame { get; } = frame;

    /// <summary>How long the quiet after a sentence has to last before the utterance is over.</summary>
    public TimeSpan Hangover { get; set; } = TimeSpan.FromMilliseconds(700);

    /// <summary>Takes one frame's probability and says whether the answer changed.</summary>
    public VoiceActivity Consider(float probability)
    {
        if (probability >= SpeechAt)
        {
            _quietFrames = -1;

            if (_speaking)
            {
                return VoiceActivity.Unchanged;
            }

            _speechFrames++;

            if (_speechFrames < OnsetFrames)
            {
                return VoiceActivity.Unchanged;
            }

            _speechFrames = 0;
            _speaking = true;
            return VoiceActivity.Started;
        }

        _speechFrames = 0;

        if (!_speaking)
        {
            return VoiceActivity.Unchanged;
        }

        if (_quietFrames < 0)
        {
            if (probability >= QuietBelow)
            {
                return VoiceActivity.Unchanged;
            }

            _quietFrames = 0;
        }

        _quietFrames++;

        if (_quietFrames * Frame < Hangover)
        {
            return VoiceActivity.Unchanged;
        }

        Settle();
        return VoiceActivity.Ended;
    }

    /// <summary>Forgets the utterance in progress without reporting an end.</summary>
    public void Settle()
    {
        _speaking = false;
        _speechFrames = 0;
        _quietFrames = -1;
    }
}
