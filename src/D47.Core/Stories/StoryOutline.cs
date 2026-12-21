using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace D47.Core.Stories;

/// <summary>What is wrong with a story's document, or worth saying about it, and the line it is on.</summary>
public sealed record StoryFault(int Line, string Text)
{
    public override string ToString() => $"line {Line.ToString(CultureInfo.InvariantCulture)}: {Text}";
}

/// <summary>What a heading of the document holds.</summary>
internal enum OutlineLevel
{
    Story,
    Cast,
    Member,
    Beat,
    Chapter,
    Objective,
    Step,
}

/// <summary>A value that may run over several lines of the document.</summary>
internal sealed class OutlineText(int line, string text)
{
    private readonly StringBuilder _text = new(text.Trim());

    public int Line { get; } = line;

    /// <summary>The value on one line, with each run of white space made one space.</summary>
    public string Value => StoryOutline.Spaces().Replace(_text.ToString().Trim(), " ");

    /// <summary>Whether the author has not written the value yet, which is its only fault.</summary>
    public bool IsUnfilled => StoryOutline.Placeholder().IsMatch(Value);

    public void Add(string more) => _text.Append(' ').Append(more.Trim());
}

/// <summary>One spoken line as written.</summary>
internal sealed class OutlineLine(string speaker, OutlineText text)
{
    public string Speaker { get; } = speaker;

    public OutlineText Text { get; } = text;

    public OutlineText? Say { get; set; }

    public OutlineText? Image { get; set; }
}

/// <summary>One heading of the document with what is under it.</summary>
internal sealed class OutlineNode(OutlineLevel level, string name, int line)
{
    public OutlineLevel Level { get; } = level;

    public string Name { get; } = name;

    public int Line { get; } = line;

    /// <summary>Stands for a heading the document is missing, which has been said already.</summary>
    public bool Implied { get; init; }

    public List<(string Key, OutlineText Value)> Keys { get; } = [];

    public List<OutlineLine> Starts { get; } = [];

    public List<OutlineLine> Ends { get; } = [];

    /// <summary>The lines of <c>unfinished</c>, which only the story takes; null without it.</summary>
    public List<OutlineLine>? Unfinished { get; set; }

    public List<OutlineNode> Children { get; } = [];

    public OutlineText? this[string key] => Keys.Find(entry => string.Equals(entry.Key, key, StringComparison.OrdinalIgnoreCase)).Value;
}

/// <summary>
/// A story's document read into its headings, keys and lines, with comments, notes and the Genre section left out.
/// <see cref="StoryDocument"/> checks what they say.
/// </summary>
internal sealed partial class StoryOutline
{
    public const string Note = "note";

    public const string Say = "say";

    public const string Image = "image";

    public const string StartsKey = "starts";

    public const string EndsKey = "ends";

    public const string UnfinishedKey = "unfinished";

    public const string Boards = "boards";

    public const string Leaves = "leaves";

    private static readonly string[] Sections = ["Genre", "Blurb", "Cast", "Beat"];

    private readonly List<OutlineText> _blurb = [];

    /// <summary>The lines whose speaker or key was not one the format has, checked once the cast is known.</summary>
    private readonly List<(OutlineNode Node, string Token, int Line)> _strays = [];

    private OutlineNode _node;

    /// <summary>The lines being added to; null under a heading's keys.</summary>
    private List<OutlineLine>? _moment;

    private OutlineLine? _lastLine;

    /// <summary>What the next line of the paragraph carries on.</summary>
    private OutlineText? _open;

    private Skipping _skipping;

    /// <summary>The place of the section being read in <see cref="Sections"/>; -1 before the first.</summary>
    private int _section = -1;

    private OutlineNode? _member;

    private OutlineNode? _beat;

    private OutlineNode? _chapter;

    private OutlineNode? _objective;

    private bool _titled;

    private StoryOutline(string text)
    {
        _node = Story = new OutlineNode(OutlineLevel.Story, string.Empty, 1);
        Read(text);
    }

    private enum Skipping
    {
        None,

        /// <summary>To the next blank line.</summary>
        Paragraph,

        /// <summary>To the next blank line, unless a key the author put straight under the note ends it.</summary>
        NoteParagraph,

        /// <summary>To the next heading.</summary>
        Heading,
    }

    /// <summary>The title, the story's own keys and lines, and its beats.</summary>
    public OutlineNode Story { get; private set; }

    public List<OutlineNode> Cast { get; } = [];

    public List<StoryFault> Faults { get; } = [];

    public IReadOnlyList<(OutlineNode Node, string Token, int Line)> Strays => _strays;

    /// <summary>The blurb's paragraphs, a blank line between them.</summary>
    public string Blurb => string.Join("\n\n", _blurb.Select(paragraph => paragraph.Value));

    public bool HasBlurb => _blurb.Count > 0;

    [GeneratedRegex(@"<[^<>]+>")]
    public static partial Regex Placeholder();

    [GeneratedRegex(@"\s+")]
    public static partial Regex Spaces();

    [GeneratedRegex(@"^(#{1,6})\s+(.*)$")]
    private static partial Regex Heading();

    /// <summary>A line that begins with one word, or one placeholder, and a colon.</summary>
    [GeneratedRegex(@"^(<[^<>]+>|[A-Za-z][\w-]*)\s*:(?:\s+(.*))?$")]
    private static partial Regex Keyed();

    [GeneratedRegex(@"^(?:beat|chapter|objective)\s*:|^step$", RegexOptions.IgnoreCase)]
    private static partial Regex Structure();

    [GeneratedRegex(@"^[\w-]+(?:\s*,\s*[\w-]+)*$")]
    private static partial Regex Ids();

    public static StoryOutline Of(string text) => new(text);

    private void Read(string text)
    {
        var lines = text.TrimStart('\uFEFF').ReplaceLineEndings("\n").Split('\n');
        var comment = 0;

        for (var index = 0; index < lines.Length; index++)
        {
            var number = index + 1;
            var visible = Visible(lines[index], number, ref comment, out var commented).Trim();

            if (visible.Length > 0)
            {
                Line(visible, number);
            }
            else if (!commented)
            {
                Blank();
            }
        }

        if (comment > 0)
        {
            Fault(comment, "This comment has no \"-->\", so everything after it is left out.");
        }
    }

    /// <summary>The part of a line outside comments. <paramref name="comment"/> is the line the open comment began on, or 0.</summary>
    private static string Visible(string line, int number, ref int comment, out bool commented)
    {
        var visible = new StringBuilder();
        var at = 0;
        commented = comment > 0;

        while (at < line.Length)
        {
            var mark = comment > 0 ? "-->" : "<!--";
            var next = line.IndexOf(mark, at, StringComparison.Ordinal);

            if (comment == 0)
            {
                visible.Append(line, at, (next < 0 ? line.Length : next) - at);
            }

            if (next < 0)
            {
                break;
            }

            commented = true;
            comment = comment > 0 ? 0 : number;
            at = next + mark.Length;
        }

        return visible.ToString();
    }

    private void Blank()
    {
        _open = null;

        if (_skipping != Skipping.Heading)
        {
            _skipping = Skipping.None;
        }
    }

    private void Line(string line, int number)
    {
        if (Heading().Match(line) is { Success: true } heading)
        {
            Head(heading.Groups[1].Length, heading.Groups[2].Value.Trim(), number);
            return;
        }

        if (_skipping is Skipping.Heading or Skipping.Paragraph)
        {
            return;
        }

        var keyed = Keyed().Match(line);
        var token = keyed.Success ? keyed.Groups[1].Value : null;
        var value = keyed.Groups[2].Value;

        if (_skipping == Skipping.NoteParagraph && !EndsNote(token, value))
        {
            return;
        }

        _skipping = Skipping.None;

        if (Is(token, Note))
        {
            _open = null;
            _skipping = _section == 1 ? Skipping.Paragraph : Skipping.NoteParagraph;
            return;
        }

        Unfilled(line, number);

        if (_section == 1)
        {
            Prose(line, number);
            return;
        }

        if (token is null)
        {
            CarryOn(line, number);
            return;
        }

        Keyword(token, value, number);
    }

    /// <summary>Whether a line straight under a note is the next key rather than more of the note.</summary>
    private bool EndsNote(string? token, string value) =>
        _section != 1
        && (((Is(token, Boards) || Is(token, Leaves)) && (Ids().IsMatch(value) || Placeholder().IsMatch(value)))
            || (IsMoment(token) && value.Length == 0));

    private static bool IsMoment(string? token) => Is(token, StartsKey) || Is(token, EndsKey) || Is(token, UnfinishedKey);

    private void Prose(string line, int number)
    {
        if (_open is null)
        {
            _blurb.Add(_open = new OutlineText(number, line));
        }
        else
        {
            _open.Add(line);
        }
    }

    private void CarryOn(string line, int number)
    {
        if (_open is not null)
        {
            _open.Add(line);
            return;
        }

        if (!Placeholder().IsMatch(line))
        {
            Fault(number, _moment is null
                ? "This text is not under a key, so d47 does not know what it is. A private note starts with \"note:\"."
                : "A spoken line starts with who says it, such as \"narrator:\". A private note starts with \"note:\".");
        }

        // The rest of the paragraph is part of the same fault.
        _open = new OutlineText(number, line);
    }

    private void Keyword(string token, string value, int number)
    {
        var text = new OutlineText(number, value);

        if (Is(token, Say) || Is(token, Image))
        {
            Attach(token.ToLowerInvariant(), text);
            return;
        }

        if (IsMoment(token))
        {
            Moment(token.ToLowerInvariant(), text);
            return;
        }

        if (KeysOf(_node.Level).Contains(token))
        {
            _moment = null;
            _lastLine = null;

            if (_node[token] is not null && !Is(token, StoryObjectiveFields.Where))
            {
                Fault(number, $"\"{token}\" is given twice here.");
            }
            else
            {
                _node.Keys.Add((token, text));
            }

            _open = text;
            return;
        }

        if (_moment is not null)
        {
            _moment.Add(_lastLine = new OutlineLine(token, text));
            _open = text;
            return;
        }

        if (!Placeholder().IsMatch(token))
        {
            _strays.Add((_node, token, number));
        }

        // What carries on from the line, and its "say" and "image", are part of the same fault.
        _open = text;
        _lastLine = new OutlineLine(token, text);
    }

    /// <summary>Puts <c>say</c> or <c>image</c> on the line above it.</summary>
    private void Attach(string key, OutlineText text)
    {
        _open = text;

        if (_lastLine is not { } line)
        {
            Fault(text.Line, $"\"{key}\" has no spoken line above it.");
            return;
        }

        if ((key == Say ? line.Say : line.Image) is not null)
        {
            Fault(text.Line, $"\"{key}\" is given twice for one line.");
        }
        else if (text.Value.Length == 0)
        {
            Fault(text.Line, $"\"{key}\" has no words after it.");
        }
        else if (key == Say)
        {
            line.Say = text;
        }
        else
        {
            line.Image = text;
        }
    }

    /// <summary>Begins the lines of <c>starts</c>, <c>ends</c> or <c>unfinished</c>. Those of a heading that does not take it go nowhere.</summary>
    private void Moment(string key, OutlineText text)
    {
        _open = null;
        _lastLine = null;

        if (key == UnfinishedKey && _node.Level != OutlineLevel.Story)
        {
            Fault(text.Line, $"\"{key}\" goes under the story alone, beside its own \"starts:\" and \"ends:\".");
            _moment = [];
            return;
        }

        if (_node.Level is OutlineLevel.Cast or OutlineLevel.Member or OutlineLevel.Step)
        {
            Fault(text.Line, _node.Level == OutlineLevel.Step
                ? $"A step has no \"{key}\" of its own; put it above the objective's first step."
                : $"\"{key}\" goes under the story, a beat, a chapter or an objective.");
            _moment = [];
            return;
        }

        var again = key == UnfinishedKey && _node.Unfinished is not null;

        _moment = key switch
        {
            StartsKey => _node.Starts,
            EndsKey => _node.Ends,
            _ => _node.Unfinished ??= [],
        };

        if (again || _moment.Count > 0)
        {
            Fault(text.Line, $"\"{key}\" is given twice here.");
        }

        if (text.Value.Length > 0)
        {
            Fault(text.Line, $"\"{key}:\" stands alone; its lines go below it.");
        }
    }

    private void Head(int depth, string name, int number)
    {
        _open = null;
        _lastLine = null;
        _moment = null;

        var structure = Structure().Match(name);

        if (depth == 1)
        {
            Unfilled(name, number);
            Title(name, number);
        }
        else if (structure.Success && (depth != 3 || _section != 2 || !Is(structure.Value, "step")))
        {
            Unfilled(name, number);
            Build(structure.Value.TrimEnd(':', ' ').ToLowerInvariant(), name[structure.Length..].Trim(), depth, number);
        }
        else if (depth == 2)
        {
            Section(name, number);
        }
        else if (_section == 0)
        {
            _skipping = Skipping.Heading;
        }
        else if (depth == 3 && _section == 2)
        {
            Unfilled(name, number);
            _skipping = Skipping.None;
            Cast.Add(_node = _member = new OutlineNode(OutlineLevel.Member, name, number));
        }
        else
        {
            Fault(number, $"\"{name}\" is not a heading the story format has.");
            _skipping = Skipping.Heading;
        }
    }

    private void Title(string name, int number)
    {
        _skipping = Skipping.None;

        if (_titled || _section >= 0)
        {
            Fault(number, _titled ? "The story has a title already; \"#\" is for the title alone." : "The title comes first.");
            _skipping = Skipping.Heading;
            return;
        }

        _titled = true;

        var early = Story;
        _node = Story = new OutlineNode(OutlineLevel.Story, name, number);
        Story.Keys.AddRange(early.Keys);
        Story.Starts.AddRange(early.Starts);
        Story.Ends.AddRange(early.Ends);
        Story.Unfinished = early.Unfinished;

        if (early.Keys.Count > 0 || early.Starts.Count > 0 || early.Ends.Count > 0 || early.Unfinished is not null)
        {
            Fault(number, "The title comes first, above everything else.");
        }
    }

    private void Section(string name, int number)
    {
        var section = Array.FindIndex(Sections, known => Is(name, known));

        if (section < 0)
        {
            Fault(number, $"\"{name}\" is not a heading the story format has.");
            _skipping = Skipping.Heading;
            return;
        }

        Enter(section, number);
        _node = new OutlineNode(OutlineLevel.Cast, name, number);

        if (section == 0)
        {
            _skipping = Skipping.Heading;
        }
    }

    /// <summary>Moves to a section of <see cref="Sections"/>, saying so when it is out of order.</summary>
    private void Enter(int section, int number)
    {
        _skipping = Skipping.None;

        if (section < _section || (section == _section && section != 3))
        {
            Fault(number, section == _section
                ? $"There are two {Sections[section]} sections."
                : $"This heading is out of order: {Sections[section]} comes before {Sections[_section]}.");
        }

        _section = section;
    }

    /// <summary>Adds a beat, chapter, objective or step, standing in for a missing heading above it.</summary>
    private void Build(string kind, string name, int depth, int number)
    {
        var level = kind switch
        {
            "beat" => OutlineLevel.Beat,
            "chapter" => OutlineLevel.Chapter,
            "objective" => OutlineLevel.Objective,
            _ => OutlineLevel.Step,
        };

        var wanted = level - OutlineLevel.Beat + 2;

        if (depth != wanted)
        {
            Fault(number, $"{(level == OutlineLevel.Objective ? "An" : "A")} {kind} heading starts with \"{new string('#', wanted)}\".");
        }

        _skipping = Skipping.None;

        if (level == OutlineLevel.Beat)
        {
            Enter(3, number);
            Story.Children.Add(_node = _beat = new OutlineNode(level, name, number));
            _chapter = _objective = null;
            return;
        }

        var above = level switch
        {
            OutlineLevel.Chapter => _beat,
            OutlineLevel.Objective => _chapter,
            _ => _objective,
        };

        if (_section != 3 || above is null)
        {
            Fault(number, $"This heading is out of order: {level switch { OutlineLevel.Chapter => "a chapter goes under a beat", OutlineLevel.Objective => "an objective goes under a chapter", _ => "a step goes under an objective" }}.");
        }

        _section = 3;

        if (_beat is null)
        {
            Story.Children.Add(_beat = new OutlineNode(OutlineLevel.Beat, string.Empty, number) { Implied = true });
        }

        if (level == OutlineLevel.Chapter)
        {
            _beat.Children.Add(_node = _chapter = new OutlineNode(level, name, number));
            _objective = null;
            return;
        }

        if (_chapter is null)
        {
            _beat.Children.Add(_chapter = new OutlineNode(OutlineLevel.Chapter, string.Empty, number) { Implied = true });
        }

        if (level == OutlineLevel.Objective)
        {
            _chapter.Children.Add(_node = _objective = new OutlineNode(level, name, number));
            return;
        }

        if (_objective is null)
        {
            _chapter.Children.Add(_objective = new OutlineNode(OutlineLevel.Objective, string.Empty, number) { Implied = true });
        }

        _objective.Children.Add(_node = new OutlineNode(level, name, number));
    }

    /// <summary>The keys a heading takes, besides <c>starts</c>, <c>ends</c>, <c>unfinished</c> and <c>note</c>.</summary>
    private static IReadOnlySet<string> KeysOf(OutlineLevel level) => level switch
    {
        OutlineLevel.Story => StoryKeys,
        OutlineLevel.Member => MemberKeys,
        OutlineLevel.Chapter => ChapterKeys,
        OutlineLevel.Objective => ObjectiveKeys,
        OutlineLevel.Step => StepKeys,
        _ => NoKeys,
    };

    private static readonly IReadOnlySet<string> NoKeys = new HashSet<string>();

    private static readonly IReadOnlySet<string> StoryKeys = Words("id", "tagline", "genre", "cover");

    private static readonly IReadOnlySet<string> MemberKeys = Words("which", "name", "role", "who", "looks", "link");

    private static readonly IReadOnlySet<string> ChapterKeys = Words(Boards, Leaves);

    private static readonly IReadOnlySet<string> StepKeys = Words(["do", "why", .. StoryObjectiveFields.All]);

    private static readonly IReadOnlySet<string> ObjectiveKeys = Words([Boards, Leaves, .. StepKeys]);

    /// <summary>The words the format reads for itself, which no cast id may be.</summary>
    public static readonly IReadOnlySet<string> Reserved =
        Words([Note, Say, Image, StartsKey, EndsKey, UnfinishedKey, WrittenStory.ShipSpeaker, .. StoryKeys, .. MemberKeys, .. ObjectiveKeys]);

    private static HashSet<string> Words(params IEnumerable<string> words) => words.ToHashSet(StringComparer.OrdinalIgnoreCase);

    private void Unfilled(string text, int number)
    {
        var left = Placeholder().Matches(text).Select(match => $"\"{match.Value}\"").ToList();

        if (left.Count > 0)
        {
            Fault(number, $"{string.Join(" and ", left)} {(left.Count == 1 ? "is" : "are")} not filled in.");
        }
    }

    private void Fault(int line, string text) => Faults.Add(new StoryFault(line, text));

    private static bool Is(string? text, string word) => string.Equals(text, word, StringComparison.OrdinalIgnoreCase);
}
