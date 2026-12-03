using D47.Core.Audio;
using D47.Core.Conversation;

namespace D47.App.Voice;

/// <summary>
/// Input answered without running a turn: a walkthrough step, panel navigation, scroll or Find. The answers are
/// asked in the order given and the first one that speaks wins. Spoken input answered here returns the voice loop
/// to idle unless a turn is running, which settles the loop itself.
/// </summary>
internal sealed class AnsweredWithoutATurn(VoicePipeline voice, Func<bool> turnRunning, params Func<string, string?>[] answers)
{
    /// <summary>What <paramref name="input"/> did, or null when a turn should run.</summary>
    public string? Phrase(string input, InputSource source)
    {
        foreach (var answer in answers)
        {
            if (answer(input) is { } said)
            {
                Ended(source);
                return said;
            }
        }

        return null;
    }

    /// <summary>Input from <paramref name="source"/> was answered and no turn will run for it.</summary>
    public void Ended(InputSource source)
    {
        if (source == InputSource.Spoken && !turnRunning())
        {
            voice.EnterState(LoopState.Idle, cue: false);
        }
    }
}
