using D47.Core.Audio;
using D47.Core.Callouts;
using D47.Core.Input;

namespace D47.Core.Actions;

/// <summary>
/// The terse reply a performed command answers with. Never the form it said last, so a run of
/// commands is not one word repeated. Some replies come from a stock the core's model wrote earlier,
/// so a command never waits for a model.
/// </summary>
public sealed class Acknowledgements(Random? choice = null)
{
    /// <summary>Stands in a written form for the Commander's own phrase, such as "gear down".</summary>
    public const string Slot = "<control>";

    /// <summary>A stock smaller than this is written again.</summary>
    public const int LowStock = 4;

    /// <summary>How many commands pass before a model that wrote nothing usable is asked again.</summary>
    public const int RestAfterNothing = 20;

    /// <summary>What a model is asked for.</summary>
    public const string Instruction =
        "The Commander gives you ship commands all day, and you answer each one briefly once it is done. Write twelve "
        + "different answers in your own voice, one per line and nothing else. One to four words each. Six of them hold "
        + Slot + " where the thing done is named, as in \"Aye, " + Slot + ".\"; it is replaced with words such as \"gear "
        + "down\" or \"lights off\", so no verb goes in front of it. The other six name no part of the ship. Every one "
        + "says the command is done. No numbers, no questions, no quotation marks.";

    /// <summary>Forms that name nothing, and so fit any action.</summary>
    private static readonly IReadOnlyList<string> Bare = ["Aye.", "Aye, aye.", "Done.", "Acknowledged."];

    /// <summary>The words of <see cref="Bare"/>.</summary>
    private static readonly HashSet<string> BareWords = [.. Bare.SelectMany(Words)];

    /// <summary>Above this the named form stops being an acknowledgement and becomes a sentence again.</summary>
    private const int LongestNamedPhrase = 3;

    /// <summary>The most words a written form may hold, its slot counted as one.</summary>
    private const int LongestWritten = 4;

    /// <summary>Words that name a control, so a written form without the slot cannot claim the wrong one.</summary>
    private static readonly HashSet<string> ControlWords =
    [
        .. GameActions.All
            .SelectMany(action => action.Names.Append(action.Label))
            .SelectMany(Words)
            .Where(word => word.Length >= 4),
    ];

    private readonly Random _choice = choice ?? Random.Shared;
    private readonly Lock _gate = new();
    private readonly List<string> _written = [];

    private string? _writtenFor;
    private string? _last;
    private bool _asked;
    private int _rest;

    /// <summary>The core whose model may write forms, or null when none may.</summary>
    public Func<string?> Writer { get; init; } = () => null;

    /// <summary>The chance, 0-100, that a written form is said rather than an authored one.</summary>
    public Func<int> WrittenPercent { get; init; } = () => 0;

    /// <summary>
    /// Asked for more forms in the named core's voice. Must return at once and answer through <see cref="Supply"/>.
    /// </summary>
    public Action<string> Low { get; init; } = _ => { };

    /// <summary>What to say for an action that has just been performed.</summary>
    public string For(GameAction action, DesiredState state)
    {
        var percent = Math.Clamp(WrittenPercent(), 0, 100);
        var writer = percent == 0 ? null : Writer();
        var ask = false;
        string picked;

        lock (_gate)
        {
            if (writer != _writtenFor)
            {
                _written.Clear();
                _writtenFor = writer;
                _asked = false;
                _rest = 0;
            }

            picked = (writer is not null && _choice.Next(100) < percent ? TakeWritten(action, state) : null)
                     ?? Authored(action, state);
            _last = picked;

            if (writer is not null && !_asked && _written.Count < LowStock)
            {
                ask = _rest == 0;
                _rest = Math.Max(0, _rest - 1);
                _asked = ask;
            }
        }

        if (ask)
        {
            Low(writer!);
        }

        return picked;
    }

    /// <summary>Takes a model's reply, or null when none came. A reply for a core no longer aboard is dropped.</summary>
    public void Supply(string writer, string? reply)
    {
        var forms = Usable(reply);

        lock (_gate)
        {
            if (writer != _writtenFor)
            {
                return;
            }

            _asked = false;
            _rest = forms.Count == 0 ? RestAfterNothing : 0;
            _written.AddRange(forms.Except(_written, StringComparer.OrdinalIgnoreCase).ToList());
        }
    }

    /// <summary>Every authored acknowledgement this action and state can produce.</summary>
    public static IReadOnlyList<string> Forms(GameAction action, DesiredState state) =>
        Phrase(action, state) is { } phrase ? [.. Bare, $"Aye, {phrase}."] : Bare;

    /// <summary>
    /// Whether a line is an acknowledgement and nothing more, delivery direction and "Commander" aside.
    /// </summary>
    public static bool IsBare(string line)
    {
        var letters = AudioTags.Remove(line).Select(letter => char.IsLetter(letter) ? letter : ' ');
        var words = Words(string.Concat(letters)).Where(word => word != "commander").ToList();

        return words.Count > 0 && words.All(BareWords.Contains);
    }

    /// <summary>The lines of a model's reply that are safe to say as an acknowledgement.</summary>
    public static IReadOnlyList<string> Usable(string? reply)
    {
        if (string.IsNullOrWhiteSpace(reply))
        {
            return [];
        }

        return
        [
            .. reply.Split('\n')
                .Select(line => line.Trim().TrimStart('-', '*', '•', ' ').Trim())
                .Where(IsUsable)
                .Select(line => line[^1] is '.' or '!' ? line : line + ".")
                .Distinct(StringComparer.OrdinalIgnoreCase),
        ];
    }

    private static bool IsUsable(string line)
    {
        var bare = line.Replace(Slot, " ", StringComparison.Ordinal);
        var slots = (line.Length - line.Replace(Slot, string.Empty, StringComparison.Ordinal).Length) / Slot.Length;
        var words = Words(bare).ToList();

        return slots <= 1
            && words.Count > 0
            && words.Count + slots <= LongestWritten
            && bare.All(letter => char.IsLetter(letter) || letter is ' ' or ',' or '.' or '!' or '\'' or '’' or '-')
            && !words.Any(ControlWords.Contains)
            && FlavourBriefs.MayBeSpoken(line);
    }

    private string? TakeWritten(GameAction action, DesiredState state)
    {
        var phrase = Phrase(action, state);

        var open = _written
            .Where(form => phrase is not null || !form.Contains(Slot, StringComparison.Ordinal))
            .Where(form => !string.Equals(Filled(form, phrase), _last, StringComparison.Ordinal))
            .ToList();

        if (open.Count == 0)
        {
            return null;
        }

        var picked = open[_choice.Next(open.Count)];
        _written.Remove(picked);

        return Filled(picked, phrase);
    }

    private string Authored(GameAction action, DesiredState state)
    {
        var open = Forms(action, state).Where(form => !string.Equals(form, _last, StringComparison.Ordinal)).ToArray();

        return open[_choice.Next(open.Length)];
    }

    private static string Filled(string form, string? phrase)
    {
        var filled = form.Replace(Slot, phrase, StringComparison.Ordinal);

        return char.ToUpperInvariant(filled[0]) + filled[1..];
    }

    /// <summary>
    /// The Commander's own short phrase for what was asked — "gear down" — where the catalogue
    /// has one and it is short enough to say.
    /// </summary>
    private static string? Phrase(GameAction action, DesiredState state)
    {
        var phrase = action.Phrases.FirstOrDefault(entry => entry.State == state).Phrase;

        return phrase is { Length: > 0 } && phrase.Split(' ').Length <= LongestNamedPhrase ? phrase : null;
    }

    private static IEnumerable<string> Words(string text) =>
        text.ToLowerInvariant().Split([' ', ',', '.', '!', '-'], StringSplitOptions.RemoveEmptyEntries);
}
