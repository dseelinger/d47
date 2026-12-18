using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using D47.Core.Adventures;
using D47.Core.Storage;

namespace D47.Core.Stories;

/// <summary>A stock story as its author wrote it: the card's words, the cast, and every chapter finished.</summary>
public sealed record WrittenStory
{
    /// <summary>The speaker id of the narrator.</summary>
    public const string Narrator = "narrator";

    /// <summary>The speaker id of the story's core, whichever core <see cref="Core"/> names.</summary>
    public const string CoreSpeaker = "core";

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

    /// <summary>The persona id of the core <see cref="CoreSpeaker"/> speaks as; null when the story has none.</summary>
    public string? Core { get; init; }

    /// <summary>The author's own characters; the narrator and the core are not among them.</summary>
    public IReadOnlyList<WrittenMember> Cast { get; init; } = [];

    public IReadOnlyList<WrittenChapter> Chapters { get; init; } = [];

    /// <summary>Every line in the order it is said.</summary>
    public IEnumerable<WrittenLine> Lines() => Chapters.SelectMany(chapter => chapter.Lines());

    /// <summary>Reads what <see cref="ToStoryJson"/> wrote.</summary>
    public static WrittenStory? Read(string storyJson) => JsonSerializer.Deserialize<WrittenStory>(storyJson, Json);

    /// <summary><c>story.json</c>: the whole story as the app plays it.</summary>
    public string ToStoryJson() => JsonText(this);

    /// <summary><c>card.json</c>: the part of the story a Commander picks it by, read as a <see cref="StoryCard"/>.</summary>
    public string ToCardJson() => JsonText(new
    {
        Format,
        Id,
        Title,
        Tagline,
        Genre,
        Blurb,
        Core,
        Cast = Cast.Select(member => new StoryCardMember(member.Id, member.Name, member.Role)),
    });

    /// <summary><c>lines.json</c>: each different line to record, in the order it is first said.</summary>
    public string ToLinesJson() => JsonText(Lines().DistinctBy(line => line.Id).Select(line => new { line.Id, line.Speaker, line.Words }));

    /// <summary><c>assets.json</c>: every file the author supplies. The narrator's and the core's portraits are d47's own.</summary>
    public string ToAssetsJson() => JsonText(Assets());

    /// <summary>What <see cref="ToAssetsJson"/> writes.</summary>
    internal object Assets()
    {
        var lines = Lines().DistinctBy(line => line.Id).ToList();
        var speakers = lines.Select(line => line.Speaker).ToHashSet(StringComparer.Ordinal);
        IEnumerable<string> order = [Narrator, CoreSpeaker, .. Cast.Select(member => member.Id)];

        return new
        {
            Cover = true,
            Portraits = Cast.Select(member => new { member.Id, member.Name }),
            Pictures = Lines()
                .Where(line => line.Picture is not null)
                .GroupBy(line => line.Picture)
                .Select(shown => new { Id = shown.Key, shown.First().Image, Lines = shown.Select(line => line.Id).Distinct() }),
            Voices = order.Where(speakers.Contains).Select(speaker => new { Speaker = speaker, Core = speaker == CoreSpeaker ? Core : null }),
            Recordings = lines.Select(line => line.Id),
        };
    }

    internal static string JsonText<T>(T value) => JsonSerializer.Serialize(value, Json).ReplaceLineEndings("\n") + "\n";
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

    public IReadOnlyList<WrittenObjective> Objectives { get; init; } = [];

    /// <summary>Every line of the chapter in the order it is said.</summary>
    internal IEnumerable<WrittenLine> Lines() => OpeningLines.Concat(Objectives.SelectMany(objective => objective.Lines));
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

    /// <summary><see cref="WrittenStory.Narrator"/>, <see cref="WrittenStory.CoreSpeaker"/> or a cast id.</summary>
    public required string Speaker { get; init; }

    /// <summary>The line as the panel shows it.</summary>
    public required string Text { get; init; }

    /// <summary>The name of the line's own picture: a hash of <see cref="Image"/>; null for the speaker's portrait.</summary>
    public string? Picture { get; init; }

    /// <summary>The words the voice reads; empty in a built story, where the recording stands for them.</summary>
    [JsonIgnore]
    public string Words { get; init; } = string.Empty;

    /// <summary>What the author says the picture shows; null in a built story.</summary>
    [JsonIgnore]
    public string? Image { get; init; }

    /// <summary>A line whose voice reads <paramref name="say"/>, or the text when that is null.</summary>
    public static WrittenLine Of(string speaker, string text, string? say = null, string? image = null) => new()
    {
        Id = Hash($"{speaker}\n{say ?? text}"),
        Speaker = speaker,
        Text = text,
        Picture = image is null ? null : Hash(image),
        Words = say ?? text,
        Image = image,
    };

    private static string Hash(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..32];
}
