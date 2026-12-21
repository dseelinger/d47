using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using D47.Core.Adventures;
using D47.Core.Storage;

namespace D47.Core.Stories;

/// <summary>A stock story as its author wrote it: the card's words, the cast, and its chapters.</summary>
public sealed record WrittenStory
{
    /// <summary>The speaker id of the narrator.</summary>
    public const string Narrator = "narrator";

    /// <summary>The speaker id a chapter of the retired format gave a line of the ship's.</summary>
    public const string ShipSpeaker = "ship";

    /// <summary>The speaker id of the story's core, whichever core <see cref="Core"/> names.</summary>
    public const string CoreSpeaker = "core";

    /// <summary>The speaker id of the Commander.</summary>
    public const string CommanderSpeaker = "cmdr";

    /// <summary>The name the Commander's lines are shown under.</summary>
    public const string CommanderName = "Commander";

    internal static readonly JsonSerializerOptions Json = new(StoreJson.OmittingNulls)
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public int Format { get; init; } = StoryCard.WrittenFormat;

    public required string Id { get; init; }

    public required string Title { get; init; }

    public string Tagline { get; init; } = string.Empty;

    /// <summary>One of <see cref="StoryCard.Genres"/>.</summary>
    public string Genre { get; init; } = string.Empty;

    public string Blurb { get; init; } = string.Empty;

    /// <summary>What the author says the cover shows; null when they do not say, and in a built story.</summary>
    [JsonIgnore]
    public string? Cover { get; init; }

    /// <summary>The persona id of the core <see cref="CoreSpeaker"/> speaks as; null when the story has none.</summary>
    public string? Core { get; init; }

    /// <summary>Whether the author will publish more chapters after the last one here.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Unfinished { get; init; }

    /// <summary>The author's own characters; the narrator, the core and the Commander are not among them.</summary>
    public IReadOnlyList<WrittenMember> Cast { get; init; } = [];

    public IReadOnlyList<WrittenChapter> Chapters { get; init; } = [];

    /// <summary>Reads <c>story.json</c>; null when it holds none.</summary>
    public static WrittenStory? Read(string storyJson) => JsonSerializer.Deserialize<WrittenStory>(storyJson, Json);

    /// <summary>The story of a <c>.sealed</c> file: base64, then raw deflate, then <c>story.json</c>. Null when it does not hold <paramref name="id"/> with a chapter to play.</summary>
    public static WrittenStory? Unseal(string sealedText, string id)
    {
        ArgumentNullException.ThrowIfNull(sealedText);

        try
        {
            using var packed = new MemoryStream(Convert.FromBase64String(sealedText));
            using var deflate = new DeflateStream(packed, CompressionMode.Decompress);
            using var text = new StreamReader(deflate, Encoding.UTF8);

            return Playable(Read(text.ReadToEnd()), id);
        }
        catch (Exception ex) when (ex is FormatException or JsonException or InvalidDataException)
        {
            return null;
        }
    }

    /// <summary><paramref name="story"/> when it is the story <paramref name="id"/> with a chapter to play; otherwise null.</summary>
    public static WrittenStory? Playable(WrittenStory? story, string id) =>
        story is { Format: StoryCard.WrittenFormat, Chapters.Count: > 0 }
        && string.Equals(story.Id, id, StringComparison.OrdinalIgnoreCase)
        && story.Chapters.All(chapter => chapter.Objectives.Count > 0 && chapter.Objectives.All(objective => objective.Steps.Count > 0))
            ? story
            : null;

    /// <summary>The cast member <paramref name="speaker"/> names; null for the narrator, the core, the Commander and an id the story does not have.</summary>
    public WrittenMember? Member(string? speaker) => Cast.FirstOrDefault(member => string.Equals(member.Id, speaker, StringComparison.Ordinal));

    /// <summary>
    /// The line of chapter <paramref name="chapter"/>, counted from 0, that <paramref name="told"/> was made from: the one at
    /// <paramref name="line"/> of beat <paramref name="beat"/>, or else any other line of the chapter with the same speaker and
    /// text. Null when the story was published again without it.
    /// </summary>
    public WrittenLine? LineOf(int chapter, int beat, int line, AdventureLine told)
    {
        ArgumentNullException.ThrowIfNull(told);

        bool Same(WrittenLine written) =>
            string.Equals(written.Speaker, told.Speaker, StringComparison.Ordinal)
            && string.Equals(written.Text.Trim(), told.Text.Trim(), StringComparison.Ordinal);

        if (Chapters.ElementAtOrDefault(chapter) is not { } at)
        {
            return null;
        }

        var here = beat < 0 ? at.OpeningLines : at.Objectives.ElementAtOrDefault(beat)?.Lines;

        return here?.ElementAtOrDefault(line) is { } exact && Same(exact)
            ? exact
            : at.OpeningLines.Concat(at.Objectives.SelectMany(objective => objective.Lines)).FirstOrDefault(Same);
    }

    /// <summary>
    /// The cast ids aboard as line <paramref name="line"/> of beat <paramref name="beat"/> of chapter <paramref name="chapter"/>
    /// is said, the chapter counted from 0 and its opening being beat -1.
    /// </summary>
    public IReadOnlySet<string> AboardAt(int chapter, int beat, int line)
    {
        var aboard = new HashSet<string>(StringComparer.Ordinal);

        void Move(IReadOnlyList<string> boards, IReadOnlyList<string> leaves)
        {
            aboard.UnionWith(boards);
            aboard.ExceptWith(leaves);
        }

        for (var index = 0; index <= chapter && index < Chapters.Count; index++)
        {
            var at = Chapters[index];

            if (index == chapter && beat < 0 && line < at.LinesBeforeBoarding)
            {
                break;
            }

            Move(at.Boards, at.Leaves);

            foreach (var objective in index == chapter ? at.Objectives.Take(beat + 1) : at.Objectives)
            {
                Move(objective.Boards, objective.Leaves);
            }
        }

        return aboard;
    }
}

/// <summary>One of the author's characters.</summary>
public sealed record WrittenMember
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    /// <summary>Who they are to the Commander.</summary>
    public required string Role { get; init; }

    /// <summary>Who they are, for a model that answers as them.</summary>
    public required string Who { get; init; }

    /// <summary>What the author says they look like; null when they do not say, and in a built story.</summary>
    [JsonIgnore]
    public string? Looks { get; init; }

    /// <summary>Signal strength, 0 to 1, of the comms link they are heard through; null for in person.</summary>
    public double? Link { get; init; }
}

/// <summary>One chapter, with the lines of its moments placed where they are said.</summary>
public sealed record WrittenChapter
{
    /// <summary>The author's label for the beat the chapter is in.</summary>
    public string Beat { get; init; } = string.Empty;

    public required string Title { get; init; }

    /// <summary>The cast ids who come aboard as the chapter opens.</summary>
    public IReadOnlyList<string> Boards { get; init; } = [];

    /// <summary>The cast ids who leave the ship as the chapter opens.</summary>
    public IReadOnlyList<string> Leaves { get; init; } = [];

    public IReadOnlyList<WrittenLine> OpeningLines { get; init; } = [];

    /// <summary>How many of <see cref="OpeningLines"/> are said before <see cref="Boards"/> and <see cref="Leaves"/> happen: the story's and the beat's own.</summary>
    public int LinesBeforeBoarding { get; init; }

    public IReadOnlyList<WrittenObjective> Objectives { get; init; } = [];

    /// <summary>Whether a step docks at a station found when the chapter starts.</summary>
    [JsonIgnore]
    public bool FindsStation => Objectives.SelectMany(objective => objective.Steps).Any(step => step.Find == WrittenStep.FindStation);

    /// <summary>
    /// The chapter as an adventure of the story <paramref name="storyId"/> under <paramref name="key"/>, its lines, objectives
    /// and places as written; <paramref name="station"/> is the dock of each step that <see cref="FindsStation"/>.
    /// </summary>
    public Adventure ToAdventure(string storyId, string key, DateTimeOffset now, AdventureTrigger? station) => new()
    {
        Key = key,
        Name = Title,
        Source = AdventureSource.Generated,
        Written = now,
        StoryId = storyId,
        Scripted = true,
        OpeningLines = [.. OpeningLines.Select(Spoken)],
        Beats = [.. Objectives.Select(objective => new AdventureBeat
        {
            Title = objective.Title,
            Lines = [.. objective.Lines.Select(Spoken)],
            Steps = [.. objective.Steps.Select(step => new BeatStep
            {
                Trigger = step.Find is null ? step.Trigger : station ?? step.Trigger,
                Reason = step.Reason,
            })],
        })],
    };

    /// <summary>The lines said once the chapter's last objective is done, as <see cref="ToAdventure"/> makes them.</summary>
    public IReadOnlyList<AdventureLine> ClosingLines => [.. Objectives[^1].Lines.Select(Spoken)];

    private static AdventureLine Spoken(WrittenLine line) => new() { Text = line.Text, Speaker = line.Speaker };
}

/// <summary>One objective: its steps in order, and what is said once the last is done.</summary>
public sealed record WrittenObjective
{
    public required string Title { get; init; }

    /// <summary>The cast ids who come aboard as the objective ends, before its lines.</summary>
    public IReadOnlyList<string> Boards { get; init; } = [];

    /// <summary>The cast ids who leave the ship as the objective ends, before its lines.</summary>
    public IReadOnlyList<string> Leaves { get; init; } = [];

    public IReadOnlyList<WrittenLine> Lines { get; init; } = [];

    public IReadOnlyList<WrittenStep> Steps { get; init; } = [];
}

/// <summary>One thing to do.</summary>
public sealed record WrittenStep
{
    /// <summary>The <see cref="Find"/> of a dock at the nearest open station that fits the ship, found when the chapter starts.</summary>
    public const string FindStation = "station";

    [JsonConverter(typeof(AdventureTriggerConverter))]
    public required AdventureTrigger Trigger { get; init; }

    /// <summary><see cref="FindStation"/>, and the trigger then names no place; null for any other step.</summary>
    public string? Find { get; init; }

    public string? Reason { get; init; }

    /// <summary>The line of the document the step is written on; 0 in a built story.</summary>
    [JsonIgnore]
    public int DocumentLine { get; init; }
}

/// <summary>One spoken line.</summary>
public sealed record WrittenLine
{
    /// <summary>The name of the line's recording: a hash of the speaker and the spoken words.</summary>
    public required string Id { get; init; }

    /// <summary><see cref="WrittenStory.Narrator"/>, <see cref="WrittenStory.CoreSpeaker"/>, <see cref="WrittenStory.CommanderSpeaker"/> or a cast id.</summary>
    public required string Speaker { get; init; }

    /// <summary>The line as the panel shows it, with "Commander" where <see cref="WithName"/> has a placeholder.</summary>
    public required string Text { get; init; }

    /// <summary>The line with its <see cref="CommanderPlaceholders"/>; null when it has none.</summary>
    public string? WithName { get; init; }

    /// <summary>The name of the line's own picture: a hash of <see cref="Image"/>; null for the speaker's portrait.</summary>
    public string? Picture { get; init; }

    /// <summary>The words the voice reads; empty in a built story, where the recording stands for them.</summary>
    [JsonIgnore]
    public string Words { get; init; } = string.Empty;

    /// <summary>What the author says the picture shows; null in a built story.</summary>
    [JsonIgnore]
    public string? Image { get; init; }
}
