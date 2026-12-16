using D47.Core.Vr;

namespace D47.Core.Viewing;

/// <summary>One recognized word with the times it starts and ends, from the start of the sound.</summary>
public readonly record struct TimedWord(string Text, TimeSpan Start, TimeSpan End);

/// <summary>Turns timed words into caption cues.</summary>
public static class CaptionCues
{
    /// <summary>The most characters in a cue: two caption lines.</summary>
    public const int MostCharacters = Caption.CharactersPerLine * 2;

    /// <summary>A pause between words at least this long starts a new cue.</summary>
    public static readonly TimeSpan Pause = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Cues of at most <see cref="MostCharacters"/> characters, split at a word. A cue runs from its first word's start to
    /// its last word's end, and a new one starts after a word that ends a sentence and after a <see cref="Pause"/>.
    /// A word longer than the limit is a cue of its own.
    /// </summary>
    public static IReadOnlyList<SubtitleCue> From(IReadOnlyList<TimedWord> words)
    {
        ArgumentNullException.ThrowIfNull(words);

        var cues = new List<SubtitleCue>();
        var text = new List<string>();
        var length = 0;
        var start = TimeSpan.Zero;
        var end = TimeSpan.Zero;

        foreach (var word in words)
        {
            var spoken = word.Text.Trim();

            if (spoken.Length == 0)
            {
                continue;
            }

            if (text.Count > 0 && (length + 1 + spoken.Length > MostCharacters || word.Start - end >= Pause))
            {
                Close();
            }

            if (text.Count == 0)
            {
                start = word.Start;
            }

            length += text.Count == 0 ? spoken.Length : 1 + spoken.Length;
            text.Add(spoken);
            end = word.End;

            if (EndsSentence(spoken))
            {
                Close();
            }
        }

        Close();

        return cues;

        void Close()
        {
            if (text.Count > 0 && end > start)
            {
                cues.Add(new SubtitleCue(start, end, string.Join(' ', text)));
            }

            text.Clear();
            length = 0;
        }
    }

    private static bool EndsSentence(string word) =>
        word[^1] is '.' or '!' or '?' or '…';
}
