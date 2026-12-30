namespace D47.Core.Callouts;

/// <summary>Says "It" for a system just named, where the name is the subject that starts a sentence.</summary>
public sealed class SpokenReferent
{
    /// <summary>How long a name stays the referent with nothing else said.</summary>
    public TimeSpan Holds { get; set; } = TimeSpan.FromMinutes(3);

    private string? _last;

    private DateTimeOffset _at;

    /// <summary>What to say instead, given what the line was going to say.</summary>
    /// <param name="text">The line as its callout composed it.</param>
    /// <param name="named">Every system this line is about, longest first.</param>
    public string Speak(string text, IReadOnlyCollection<string> named, DateTimeOffset now)
    {
        if (text.Length == 0)
        {
            return text;
        }

        // More than one system in play clears the referent rather than picking one.
        var distinct = named
            .Where(name => name is { Length: > 0 })
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (distinct.Length != 1)
        {
            _last = null;
            return text;
        }

        var subject = distinct[0];
        var held = _last is not null
            && string.Equals(_last, subject, StringComparison.OrdinalIgnoreCase)
            && now - _at <= Holds;

        _last = subject;
        _at = now;

        // Every subject when the referent held into this line; all but the first mention when it did not, so
        // a fresh mention still introduces itself.
        var spoken = Replace(text, subject, skipFirst: !held);

        return spoken;
    }

    private const string Pronoun = "It";

    /// <summary>The words after the name that make it a subject. Before any other word the name is said.</summary>
    private static readonly HashSet<string> Verbs = new(StringComparer.OrdinalIgnoreCase)
    {
        "is", "was", "has", "had", "does", "did",
        "can", "cannot", "could", "may", "might", "must", "should", "will", "would",
        "appears", "belongs", "contains", "holds", "lacks", "lies", "looks", "needs", "offers", "remains",
        "seems", "sells", "sits",
        "isn't", "wasn't", "hasn't", "hadn't", "doesn't", "didn't", "can't", "couldn't", "won't", "wouldn't",
    };

    private static string Replace(string text, string name, bool skipFirst)
    {
        var at = Find(text, name, 0);

        if (at < 0)
        {
            return text;
        }

        if (skipFirst)
        {
            at = Find(text, name, at + name.Length);

            if (at < 0)
            {
                return text;
            }
        }

        var built = new System.Text.StringBuilder(text.Length);
        var from = 0;

        while (at >= 0)
        {
            built.Append(text, from, at - from);
            built.Append(StartsASentence(text, at) && PrecedesAVerb(text, at + name.Length)
                ? Pronoun
                : text.Substring(at, name.Length));

            from = at + name.Length;
            at = Find(text, name, from);
        }

        built.Append(text, from, text.Length - from);

        return built.ToString();
    }

    /// <summary>The next place the name stands on its own, not as the start of a body name.</summary>
    private static int Find(string text, string name, int from)
    {
        var at = text.IndexOf(name, from, StringComparison.OrdinalIgnoreCase);

        while (at >= 0 && StartsABodyName(text, at + name.Length))
        {
            at = text.IndexOf(name, at + name.Length, StringComparison.OrdinalIgnoreCase);
        }

        return at;
    }

    /// <summary>True when a body designation (a digit or upper-case letter) follows after one space.</summary>
    private static bool StartsABodyName(string text, int end) =>
        end + 1 < text.Length
        && text[end] == ' '
        && (char.IsDigit(text[end + 1]) || char.IsUpper(text[end + 1]));

    private static bool StartsASentence(string text, int at)
    {
        var before = text.AsSpan(0, at).TrimEnd();

        return before.IsEmpty || before[^1] is '.' or '!' or '?';
    }

    private static bool PrecedesAVerb(string text, int end)
    {
        if (end >= text.Length || text[end] != ' ')
        {
            return false;
        }

        var start = end + 1;
        var stop = start;

        while (stop < text.Length && (char.IsLetter(text[stop]) || text[stop] is '\'' or '\u2019'))
        {
            stop++;
        }

        return Verbs.Contains(text[start..stop].Replace('\u2019', '\''));
    }
}
