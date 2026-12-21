using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using D47.Core.Persona;
using D47.Core.Storage;
using Microsoft.Extensions.Logging;

namespace D47.Core.Stories;

/// <summary>A stock story's public layer: what the Commander picks it by.</summary>
public sealed record StoryCard
{
    /// <summary>The ten Save the Cat genres a card's <see cref="Genre"/> is one of.</summary>
    public static readonly IReadOnlyList<string> Genres =
    [
        "Monster in the House",
        "Golden Fleece",
        "Dude with a Problem",
        "Whydunit",
        "Buddy Love",
        "Rites of Passage",
        "Fool Triumphant",
        "Institutionalized",
        "Out of the Bottle",
        "Superhero",
    ];

    /// <summary>The <see cref="Format"/> of a story built from the author's document.</summary>
    public const int WrittenFormat = 2;

    /// <summary>The card's format: <see cref="WrittenFormat"/>.</summary>
    public int Format { get; init; }

    /// <summary>Whether the card is of a story read from the maintainer's folder that is not on the published list.</summary>
    [JsonIgnore]
    public bool Unpublished { get; init; }

    /// <summary>Whether the author will publish more of the story's chapters.</summary>
    public bool Unfinished { get; init; }

    public required string Id { get; init; }

    public int Number { get; init; }

    public required string Title { get; init; }

    /// <summary>One of <see cref="Genres"/>.</summary>
    public required string Genre { get; init; }

    /// <summary>One sentence that sells the story; null on a card published without it.</summary>
    public string? Tagline { get; init; }

    /// <summary>The story's cast, in the document's order.</summary>
    public IReadOnlyList<StoryCardMember> Cast { get; init; } = [];

    /// <summary>The SHA-256 of the story's <c>.sealed</c> file in lower-case hex; null on a card published without it.</summary>
    public string? SealedSha256 { get; init; }

    /// <summary>The SHA-256 of the story's media file in lower-case hex; null on a card published without it.</summary>
    public string? MediaSha256 { get; init; }

    /// <summary>The picture name of the story's cover; null on a card published without it.</summary>
    public string? Cover { get; init; }

    /// <summary>The SHA-256 of the cover and of each picture in <see cref="CastPictures"/>, in lower-case hex, by picture name.</summary>
    public IReadOnlyDictionary<string, string>? PictureSha256 { get; init; }

    /// <summary>The id of the Guardian core the story is written for; null on a story with no core.</summary>
    public string? Core { get; init; }

    /// <summary>The name of <see cref="Core"/>.</summary>
    public string CoreName => PersonaCatalog.Resolve(Core).Name;

    /// <summary>Why a player would pick this story, like the back cover of a novel.</summary>
    public required string Blurb { get; init; }

    /// <summary>The picture names of the cast, in cast order.</summary>
    public IReadOnlyList<string> CastPictures { get; init; } = [];
}

/// <summary>A cast member as a written story's card names them.</summary>
public sealed record StoryCardMember(string Id, string Name, string Role);

/// <summary>
/// A story's speaker as the panel shows them. <see cref="Picture"/> names <c>&lt;Picture&gt;.jpg</c> in
/// <see cref="AppPaths.Stories"/>, and is the member's <see cref="Configuration.D47Settings.StoryVoices"/> key.
/// </summary>
public sealed record StorySpeakerShown(string Id, string Name, string Picture)
{
    /// <summary>Whether the speaker always has a picture.</summary>
    public bool Primary { get; init; }

    /// <summary><paramref name="member"/> of story <paramref name="storyId"/> as the panel shows them.</summary>
    public static StorySpeakerShown Of(string storyId, WrittenMember member)
    {
        ArgumentNullException.ThrowIfNull(member);

        return new(member.Id, member.Name, $"{storyId}.{member.Id}");
    }
}

/// <summary>
/// The stock stories downloaded into the stories folder: public cards from <c>index.json</c>, and each written story
/// from <c>&lt;id&gt;.sealed</c> (raw deflate then base64) once its media file is there too.
/// </summary>
public sealed class StoryCatalog
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
    };

    private readonly IReadOnlyDictionary<string, WrittenStory> _written;

    private readonly UnpublishedStory? _unpublished;

    public StoryCatalog(IReadOnlyList<StoryCard> cards, IReadOnlyList<WrittenStory>? written = null)
    {
        Cards = cards;
        _written = (written ?? []).ToDictionary(story => story.Id, StringComparer.OrdinalIgnoreCase);
    }

    private StoryCatalog(StoryCatalog from, UnpublishedStory story)
    {
        Cards = [.. from.Cards.Where(card => !string.Equals(card.Id, story.Card.Id, StringComparison.OrdinalIgnoreCase)), story.Card];
        _written = new Dictionary<string, WrittenStory>(from._written, StringComparer.OrdinalIgnoreCase) { [story.Story.Id] = story.Story };
        _unpublished = story;
    }

    /// <summary>
    /// The catalog with <paramref name="story"/> added, replacing a published story of the same id: its card marked
    /// unpublished, and playable with no media file.
    /// </summary>
    public StoryCatalog With(UnpublishedStory story)
    {
        ArgumentNullException.ThrowIfNull(story);

        return new(this, story);
    }

    /// <summary>The unpublished story of <paramref name="id"/>, or null when it is not the story added with <see cref="With"/>.</summary>
    public UnpublishedStory? Unpublished(string? id) =>
        _unpublished is { } story && string.Equals(story.Card.Id, id, StringComparison.OrdinalIgnoreCase) ? story : null;

    /// <summary>The files a picture of the unpublished story may be in, nearest first; empty for any other picture.</summary>
    public IReadOnlyList<string> UnpublishedPictureFiles(string picture) => _unpublished?.PictureFiles(picture) ?? [];

    /// <summary>A card as <c>card.json</c> writes it; null when the text is JSON null.</summary>
    internal static StoryCard? ReadCard(string json) => JsonSerializer.Deserialize<StoryCard>(json, Json);

    public const string IndexFile = "index.json";

    public const string SealedExtension = ".sealed";

    /// <summary>
    /// The written stories downloaded into <paramref name="folder"/>: the cards of <c>index.json</c> of
    /// <see cref="StoryCard.WrittenFormat"/>, and the story of each <c>&lt;id&gt;.sealed</c> present beside its
    /// <see cref="StoryMedia"/> file. A card without both files, or whose story cannot be read, is listed with no story;
    /// the second is logged by story id.
    /// </summary>
    public static StoryCatalog Load(IFileSystem files, string folder, ILogger? logger = null)
    {
        var cards = ReadIndex(files, folder, logger);
        var written = new List<WrittenStory>();

        foreach (var card in cards)
        {
            var path = Path.Combine(folder, card.Id + SealedExtension);

            try
            {
                if (files.Stat(Path.Combine(folder, card.Id + StoryMedia.Extension)) is null)
                {
                    continue;
                }

                using var stream = files.OpenRead(path);

                if (stream is null)
                {
                    continue;
                }

                using var reader = new StreamReader(stream, Encoding.ASCII);

                if (WrittenStory.Unseal(reader.ReadToEnd(), card.Id) is { } story)
                {
                    written.Add(story);
                }
                else
                {
                    logger?.LogWarning("Story {StoryId}: its file does not hold a story that can be played.", card.Id);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                logger?.LogWarning("Story {StoryId}: its file could not be read ({Error}).", card.Id, ex.GetType().Name);
            }
        }

        return new StoryCatalog(cards, written);
    }

    private static IReadOnlyList<StoryCard> ReadIndex(IFileSystem files, string folder, ILogger? logger)
    {
        var path = Path.Combine(folder, IndexFile);

        try
        {
            using var stream = files.OpenRead(path);

            if (stream is null)
            {
                return [];
            }

            using var index = JsonDocument.Parse(stream);

            // Read one by one, so a card of another format cannot stop the list being read.
            return
            [
                .. index.RootElement.EnumerateArray()
                    .Where(card => card.ValueKind == JsonValueKind.Object
                        && card.TryGetProperty("format", out var format)
                        && format.ValueKind == JsonValueKind.Number
                        && format.TryGetInt32(out var number)
                        && number == StoryCard.WrittenFormat)
                    .Select(card => card.Deserialize<StoryCard>(Json))
                    .OfType<StoryCard>()
                    .DistinctBy(card => card.Id, StringComparer.OrdinalIgnoreCase),
            ];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            logger?.LogWarning("The downloaded story list could not be read ({Error}).", ex.GetType().Name);
            return [];
        }
    }

    /// <summary>Every card, in catalog order. Every card is offered.</summary>
    public IReadOnlyList<StoryCard> Cards { get; }

    public StoryCard? Find(string? id) =>
        Cards.FirstOrDefault(card => string.Equals(card.Id, id, StringComparison.OrdinalIgnoreCase));

    /// <summary>The story the author wrote, or null when its files are not downloaded.</summary>
    public WrittenStory? Written(string id) => _written.GetValueOrDefault(id);

    /// <summary>Every written story on this PC.</summary>
    public IReadOnlyCollection<WrittenStory> AllWritten => [.. _written.Values];

    /// <summary>Whether the story's files are here.</summary>
    public bool Holds(string id) => Written(id) is not null;
}
