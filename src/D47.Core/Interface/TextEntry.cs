namespace D47.Core.Interface;

/// <summary>Which way of entering text opens first (Phase 25, "Say it, or type it").</summary>
public enum EntrySurface
{
    /// <summary>d47 listens, shows what it hears as it hears it, and reads back what it got.</summary>
    Voice,

    /// <summary>The drawn keyboard, straight away.</summary>
    Keyboard,
}

/// <summary>Why the keyboard came back on its own (Phase 25).</summary>
public enum EntryFallback
{
    /// <summary>Nothing came back at all.</summary>
    NothingHeard,

    /// <summary>Something came back and the transcriber was not sure of it.</summary>
    LowConfidence,

    /// <summary>A confident transcription of a value that is not a thing.</summary>
    DidNotResolve,
}

/// <summary>What a caller made of a value it was offered.</summary>
/// <param name="Accepted">Whether it is a thing.</param>
/// <param name="Complaint">
/// What was wrong with it, in the Commander's terms, for the keyboard to open under.
/// </param>
public sealed record EntryVerdict(bool Accepted, string? Complaint = null)
{
    public static readonly EntryVerdict Ok = new(true);

    public static EntryVerdict No(string complaint) => new(false, complaint);
}

/// <summary>Something the panel is asking the Commander to say or type (Phase 25, "Say it, or type it").</summary>
/// <param name="Key">The crumb key this becomes.</param>
/// <param name="Word">The crumb word.</param>
/// <param name="Title">What is being entered. "System name".</param>
/// <param name="Context">What it is for, as the header's second line.</param>
/// <param name="Initial">What is in the box to begin with.</param>
/// <param name="Surface">Which surface opens.</param>
/// <param name="Validate">Whether a value is a thing.</param>
/// <param name="Suggestions">
/// Every value the caller would accept, when there are few enough of them to name — the closed list, in
/// the order it should be read.
/// </param>
/// <param name="CommitLabel">
/// What the button that takes the highlighted suggestion says it will do — "Plan this hull". Read only
/// with <paramref name="Suggestions"/>.
/// </param>
/// <param name="Buttons">
/// A small fixed set of values drawn as one button each, where a press commits. Takes precedence over
/// <paramref name="Suggestions"/>; the button whose value is <paramref name="Initial"/> is marked.
/// </param>
/// <param name="Descriptions">
/// A line drawn under a suggestion, keyed on the suggestion. Read only with <paramref name="Suggestions"/>.
/// </param>
public sealed record EntryRequest(
    string Key,
    string Word,
    string Title,
    string? Context,
    string Initial,
    EntrySurface Surface,
    Func<string, EntryVerdict>? Validate = null,
    IReadOnlyList<string>? Suggestions = null,
    string? CommitLabel = null,
    IReadOnlyList<EntryButton>? Buttons = null,
    IReadOnlyDictionary<string, string>? Descriptions = null)
{
    /// <summary>
    /// What the suggestion equal to <see cref="Initial"/> is marked with — "planned now" — or null to mark
    /// nothing. Read only with <see cref="Suggestions"/>.
    /// </summary>
    public string? CurrentWord { get; init; }

    /// <summary>Opens with the keys drawn, so what is heard is spelled onto them.</summary>
    public bool Spelled { get; init; }

    /// <summary>
    /// Draws <see cref="Suggestions"/> as a table with these columns, sortable by a header press and filtered
    /// across every column's text. The suggestions are given in the first column's order, A–Z. Null draws
    /// the plain list.
    /// </summary>
    public IReadOnlyList<EntryColumn>? Columns { get; init; }
}

/// <summary>One column of a picker drawn as a table, read per suggestion.</summary>
/// <param name="Label">The header.</param>
/// <param name="Text">What the column shows for a suggestion.</param>
/// <param name="Figure">
/// What the column sorts on, smallest first, with a null figure last either way; null sorts on <paramref name="Text"/>.
/// </param>
/// <param name="Right">Right-aligned, in mono numbers.</param>
/// <param name="Descending">A first press sorts largest first.</param>
/// <param name="ShownByDefault">Drawn until the Commander arranges the columns; false offers it under ADD A COLUMN only.</param>
public sealed record EntryColumn(string Label, Func<string, string> Text, Func<string, long?>? Figure = null, bool Right = false, bool Descending = false, bool ShownByDefault = true);

/// <summary>One value offered as a button: what it says, and what pressing it commits.</summary>
public sealed record EntryButton(string Label, string Value)
{
    /// <summary>A button for each number from <paramref name="first"/> to <paramref name="last"/>.</summary>
    public static IReadOnlyList<EntryButton> Range(int first, int last) =>
    [
        .. Enumerable.Range(first, last - first + 1)
            .Select(n => n.ToString(System.Globalization.CultureInfo.InvariantCulture))
            .Select(n => new EntryButton(n, n)),
    ];

    /// <summary>
    /// The button an utterance names, or null. The request's word may come first ("grade four"), and a
    /// digit may be said as its word ("four") or written ("4").
    /// </summary>
    public static EntryButton? Named(string? said, string word, IReadOnlyList<EntryButton> buttons)
    {
        var value = Reduce(said, word);

        return value.Length == 0
            ? null
            : buttons.FirstOrDefault(button =>
                string.Equals(button.Value, value, StringComparison.OrdinalIgnoreCase)
                || string.Equals(button.Label, value, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// An utterance with punctuation, case and the request's word taken off, and a digit word turned into
    /// its digit: "Grade four." is "4".
    /// </summary>
    public static string Reduce(string? said, string word)
    {
        var words = (said ?? string.Empty)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(part => part.Trim('.', ',', '!', '?', '"', '\'').ToLowerInvariant())
            .Where(part => part.Length > 0 && !string.Equals(part, word, StringComparison.OrdinalIgnoreCase))
            .Select(part => Spelling.Figures.FirstOrDefault(figure => figure.Value == part) is
                { Value: not null } figure
                ? figure.Key.ToString()
                : part);

        return string.Join(' ', words);
    }
}

/// <summary>What d47 heard, and how sure it was (Phase 25).</summary>
/// <param name="Text">The transcription.</param>
/// <param name="Confidence">0 to 1.</param>
/// <param name="Final">
/// Whether this is the transcriber's answer or a partial on the way to it.
/// </param>
public sealed record Heard(string Text, double Confidence, bool Final);

/// <summary>
/// Something drawn that takes a spoken value — a prompt waiting on speech, or a keyboard on screen
/// (#51). One interface, so the host routes to either without knowing which it has.
/// </summary>
public interface IHearsText
{
    /// <summary>Whether this is taking speech right now, so the host knows to route it here.</summary>
    bool IsListening { get; }

    /// <summary>Hands it what was heard, partials included.</summary>
    void Hear(Heard heard);
}

/// <summary>The correction loop, as arithmetic (Phase 25, "Say it, or type it").</summary>
public static class TextEntryLoop
{
    /// <summary>Below this, the keyboard comes back rather than a guess being committed.</summary>
    public const double ConfidentEnough = 0.6;

    /// <summary>What to do with what was heard.</summary>
    /// <param name="heard">What came back, or null when the transcriber gave nothing at all.</param>
    /// <param name="validate">
    /// Whether the value is a thing, or null when the caller does not care.
    /// </param>
    /// <param name="verdict">What the caller made of it, when it was asked.</param>
    public static EntryFallback? Judge(
        Heard? heard,
        Func<string, EntryVerdict>? validate,
        out EntryVerdict? verdict)
    {
        verdict = null;

        if (heard is null || !heard.Final || Listening.SpeechNoise.IsNothingSaid(heard.Text))
        {
            // A partial is not a failure and is not an answer.
            return heard is { Final: false } ? null : EntryFallback.NothingHeard;
        }

        if (heard.Confidence < ConfidentEnough)
        {
            return EntryFallback.LowConfidence;
        }

        if (validate is null)
        {
            return null;
        }

        verdict = validate(heard.Text.Trim());

        return verdict.Accepted ? null : EntryFallback.DidNotResolve;
    }

    /// <summary>
    /// What to put above the keyboard when it comes back by itself, so its reappearance reads as an
    /// answer rather than as the microphone having failed silently.
    /// </summary>
    public static string Explain(EntryFallback fallback, string? complaint) => fallback switch
    {
        EntryFallback.NothingHeard => "I did not catch that.",
        EntryFallback.LowConfidence => "I was not sure I heard that correctly.",
        _ => complaint ?? "That did not resolve to anything.",
    };
}
