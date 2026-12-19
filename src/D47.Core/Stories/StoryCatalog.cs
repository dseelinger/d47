using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using D47.Core.Goals;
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

    /// <summary>The Commander levels a card's <see cref="Level"/> is one of; a guide to choosing, not a limit.</summary>
    public static readonly IReadOnlyList<string> Levels = ["new", "midrange", "endgame"];

    /// <summary>The <see cref="Format"/> of a story built from the author's document.</summary>
    public const int WrittenFormat = 2;

    /// <summary>The card's format: <see cref="WrittenFormat"/>, or 0 for a card with a hidden entry.</summary>
    public int Format { get; init; }

    /// <summary>Whether the card is of a written story, which has no length, level, Backstory or beacon.</summary>
    public bool IsWritten => Format == WrittenFormat;

    /// <summary>Whether the card is of a story read from the maintainer's folder that is not on the published list.</summary>
    [JsonIgnore]
    public bool Unpublished { get; init; }

    public required string Id { get; init; }

    public int Number { get; init; }

    public required string Title { get; init; }

    /// <summary>One of <see cref="Genres"/>.</summary>
    public required string Genre { get; init; }

    /// <summary>One sentence that sells a written story; null on any other card.</summary>
    public string? Tagline { get; init; }

    /// <summary>A written story's cast, in the document's order; empty on any other card.</summary>
    public IReadOnlyList<StoryCardMember> Cast { get; init; } = [];

    /// <summary>One of <see cref="Levels"/>: the Commander the story was written for; empty on a written story.</summary>
    public string Level { get; init; } = string.Empty;

    public string? Tone { get; init; }

    /// <summary>The key of one of <see cref="StoryPacing.All"/>: how long the story runs.</summary>
    public string? Length { get; init; }

    /// <summary>One of <see cref="StoryBlack.Values"/>: how much of the story is in the black; null on a card published without it.</summary>
    public string? Black { get; init; }

    /// <summary>How much of the story is in the black; none for a card without the field.</summary>
    public StoryBlackAmount InTheBlack => StoryBlack.Parse(Black);

    /// <summary>The SHA-256 of the story's <c>.sealed</c> file in lower-case hex; null on a card published without it.</summary>
    public string? SealedSha256 { get; init; }

    /// <summary>The SHA-256 of the story's media file in lower-case hex; null on a card published without it.</summary>
    public string? MediaSha256 { get; init; }

    /// <summary>The picture name of the story's cover; null on a card published without it.</summary>
    public string? Cover { get; init; }

    /// <summary>The SHA-256 of the cover and of each picture in <see cref="CastPictures"/>, in lower-case hex, by picture name.</summary>
    public IReadOnlyDictionary<string, string>? PictureSha256 { get; init; }

    /// <summary>How the story is paced: by its <see cref="Length"/>, or as a year for a missing or unknown key.</summary>
    public StoryPacing Pacing => StoryPacing.Find(Length) ?? StoryPacing.OneYear;

    /// <summary>The id of the Guardian core the story is written for; null on a written story with no core.</summary>
    public string? Core { get; init; }

    /// <summary>The level as the list row names it.</summary>
    public string LevelName => Level switch
    {
        "new" => "New commander",
        "midrange" => "Mid-range commander",
        "endgame" => "Endgame commander",
        _ => Level,
    };

    /// <summary>What the level means, as the story's page shows it.</summary>
    public string LevelGuideline => Level switch
    {
        "new" => "For a new commander: no engineering done yet.",
        "midrange" => "For a mid-range commander: some ship engineering done.",
        "endgame" => "For an endgame commander: most ship and on-foot engineers unlocked, and at least one ship, suit and weapon fully engineered.",
        _ => Level,
    };

    /// <summary>The name of <see cref="Core"/>.</summary>
    public string CoreName => PersonaCatalog.Resolve(Core).Name;

    /// <summary>Why a player would pick this story, like the back cover of a novel.</summary>
    public required string Blurb { get; init; }

    /// <summary>The Commander's backstory in the first person; picking the story makes it their Backstory. Empty on a written story.</summary>
    public string InYourWords { get; init; } = string.Empty;

    /// <summary>Why this Commander goes to a Guardian beacon.</summary>
    public string? Beacon { get; init; }

    /// <summary>Whether this is a Goals story: each chapter between the beacon scan and the finale works the two Goals arcs furthest behind, or one when only one can give a step.</summary>
    public bool Goals { get; init; }

    /// <summary>The <see cref="GoalCatalogue"/> arc keys a Goals story works, or null for every arc.</summary>
    public IReadOnlyList<string>? GoalArcs { get; init; }

    /// <summary>Whether the story's plot happens at the beacon scan: it flies to a beacon even when a scan is on record.</summary>
    public bool BeaconTrip { get; init; }

    /// <summary>The picture names of the primary cast, in cast order, both version names for a member with versions.</summary>
    public IReadOnlyList<string> CastPictures { get; init; } = [];

    /// <summary>
    /// The names in <see cref="CastPictures"/> a Commander of <paramref name="gender"/> sees: each name without a
    /// version suffix, and for a member with versions the one for the gender, or the other when it is missing. A
    /// member with versions shows nothing while the gender is unset.
    /// </summary>
    public IReadOnlyList<string> PicturesFor(string? gender)
    {
        var shown = new List<string>();
        var versions = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        var order = new List<string>();

        foreach (var name in CastPictures)
        {
            if (VersionOf(name) is not { } split)
            {
                order.Add(name);
                continue;
            }

            if (!versions.TryGetValue(split.Base, out var keyed))
            {
                versions[split.Base] = keyed = new Dictionary<string, string>(StringComparer.Ordinal);
                order.Add(split.Base);
            }

            keyed[split.Key] = name;
        }

        foreach (var entry in order)
        {
            if (!versions.TryGetValue(entry, out var keyed))
            {
                shown.Add(entry);
                continue;
            }

            if (!CommanderGender.IsSet(gender))
            {
                continue;
            }

            var woman = gender == CommanderGender.Woman;
            var first = woman ? StorySpeakerVersions.ForWomanKey : StorySpeakerVersions.ForManKey;
            var second = woman ? StorySpeakerVersions.ForManKey : StorySpeakerVersions.ForWomanKey;

            if (keyed.TryGetValue(first, out var name) || keyed.TryGetValue(second, out name))
            {
                shown.Add(name);
            }
        }

        return shown;
    }

    private static (string Base, string Key)? VersionOf(string name)
    {
        foreach (var key in new[] { StorySpeakerVersions.ForManKey, StorySpeakerVersions.ForWomanKey })
        {
            if (name.EndsWith("." + key, StringComparison.Ordinal))
            {
                return (name[..^(key.Length + 1)], key);
            }
        }

        return null;
    }

    /// <summary>The layer as the model reads it; without the beacon line for a story that opens with the scan behind it.</summary>
    public string Describe(bool withBeacon = true)
    {
        var text = new StringBuilder();
        text.AppendLine(Tone is { Length: > 0 } tone ? $"{Title} — {tone}." : $"{Title}.");
        Line(text, "Genre", Genre);
        Line(text, "Length", Pacing.Name);
        Line(text, "Written for", LevelGuideline);
        Line(text, "The core aboard once the beacon is scanned", CoreName);
        text.AppendLine($"In the Commander's words: \"{InYourWords}\"");
        if (withBeacon)
        {
            Line(text, "The beacon", Beacon);
        }

        return text.ToString().TrimEnd();
    }

    /// <summary>The most characters of the Commander's words an <see cref="Excerpt"/> carries, beyond the first sentence.</summary>
    public const int ExcerptWords = 240;

    /// <summary>A short excerpt of the layer: the title and tone, and the Commander's words cut to whole sentences.</summary>
    public string Excerpt()
    {
        var sentences = Regex.Split(InYourWords.Trim(), @"(?<=[.!?])\s+");
        var words = sentences[0];

        foreach (var sentence in sentences.Skip(1))
        {
            if (words.Length + 1 + sentence.Length > ExcerptWords)
            {
                break;
            }

            words += " " + sentence;
        }

        var heading = Tone is { Length: > 0 } tone ? $"\"{Title}\" — {tone}." : $"\"{Title}\".";

        return $"{heading} In the Commander's words: \"{words}\"";
    }

    internal static void Line(StringBuilder text, string label, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            text.AppendLine($"{label}: {value}");
        }
    }
}

/// <summary>A cast member as a written story's card names them.</summary>
public sealed record StoryCardMember(string Id, string Name, string Role);

/// <summary>One spoken line of a hidden story: what is said, and the id of the speaker who says it.</summary>
public sealed record StoryLine(string Text, string Speaker)
{
    /// <summary>The English of a line spoken in the speaker's <see cref="StorySpeaker.Language"/>; null for English.</summary>
    public string? Translation { get; init; }
}

/// <summary>One way a story may end. <see cref="Add"/> names the persona ids that come aboard after it.</summary>
public sealed record StoryOption
{
    public required string Id { get; init; }

    public required string Label { get; init; }

    public required string After { get; init; }

    public IReadOnlyList<string> Add { get; init; } = [];
}

/// <summary>A speaker who exists only in one story's fiction, pinned to a local voice.</summary>
public sealed record StorySpeaker
{
    /// <summary>In every story's cast without being listed: the Commander's ship AI, in the voice they set for it.</summary>
    public const string Ship = "ship";

    /// <summary>In every story's cast without being listed: the narrator voice.</summary>
    public const string Narrator = "narrator";

    public const string Kokoro = "kokoro";

    public const string Chatterbox = "chatterbox";

    /// <summary>The Chatterbox voice recorded from the Commander.</summary>
    public const string Own = "own";

    public required string Id { get; init; }

    /// <summary>Null when the member has <see cref="Versions"/>.</summary>
    public string? Name { get; init; }

    /// <summary>One line for the writer: who they are and how they speak.</summary>
    public required string Who { get; init; }

    /// <summary>The sentence every prompt that passes <see cref="Who"/> to a writer carries.</summary>
    public const string MannerRule =
        "A manner of speaking in that description is how they talk, not a label or a set phrase: never open every line "
        + "with the same word or phrase, and show the manner in the wording.";

    /// <summary>The longest <see cref="Role"/> a story may be published with.</summary>
    public const int MostRoleLength = 160;

    /// <summary>Who the member is to the Commander, public and in lower case; null for a story published without one.</summary>
    public string? Role { get; init; }

    /// <summary>The language codes a member may speak.</summary>
    public static readonly IReadOnlyList<string> Languages = ["ja"];

    /// <summary>The language the member speaks and nothing else, one of <see cref="Languages"/>; null for English.</summary>
    public string? Language { get; init; }

    /// <summary>The id of a speaking provider in <see cref="TtsProviderCatalog"/>.</summary>
    public required string Provider { get; init; }

    /// <summary>Null when the member has <see cref="Versions"/>.</summary>
    public string? Voice { get; init; }

    /// <summary>Whether the member speaks in its <see cref="Provider"/> and voice rather than the ship's provider; covers both versions.</summary>
    public bool Pinned { get; init; }

    /// <summary>The member as a Commander who is a man, and one who is a woman, meets them; null for one version.</summary>
    public StorySpeakerVersions? Versions { get; init; }

    /// <summary>A recurring character the Commander knows from the card. A primary member always has a picture.</summary>
    public bool Primary { get; init; }

    /// <summary>Whether the member is heard only in recordings or messages and never speaks live; not with <see cref="Aboard"/>.</summary>
    public bool Recorded { get; init; }

    /// <summary>Signal strength, 0 to 1, of the comms link the member is heard through; null for none.</summary>
    public double? Link { get; init; }

    /// <summary>Guardian effects the member's voice passes through, in order.</summary>
    public IReadOnlyList<StorySpeakerEffect>? Effects { get; init; }

    /// <summary>
    /// When the member is aboard the Commander's ship, heard in the cockpit rather than through <see cref="Link"/>: its spans in
    /// story order, read from one span object or a list of them; null for never.
    /// </summary>
    [JsonConverter(typeof(StorySpeakerAboardConverter))]
    public IReadOnlyList<StorySpeakerAboard>? Aboard { get; init; }

    /// <summary>Whether the member's spans are on the Commander's fleet carrier rather than their ship, by the first span's place.</summary>
    [JsonIgnore]
    public bool OnCarrier => Aboard is [{ Place: StorySpeakerAboard.Carrier }, ..];

    /// <summary>
    /// The member as a Commander of <paramref name="gender"/> meets them. An unset gender meets the
    /// <see cref="StorySpeakerVersions.ForMan"/> version.
    /// </summary>
    public string? ParentWord(string? gender)
    {
        var woman = gender == CommanderGender.Woman;
        return Versions is { } versions && (woman ? versions.ForWoman ?? versions.ForMan : versions.ForMan ?? versions.ForWoman) is { } version
            ? version.Parent
            : null;
    }

    public StorySpeakerShown Shown(string storyId, string? gender)
    {
        var woman = gender == CommanderGender.Woman;

        if (Versions is not { } versions || (woman ? versions.ForWoman ?? versions.ForMan : versions.ForMan ?? versions.ForWoman) is not { } version)
        {
            return new StorySpeakerShown(Id, Name ?? string.Empty, Provider, Voice ?? string.Empty, $"{storyId}.{Id}")
            {
                Primary = Primary,
                Pinned = Pinned || Voice == Own,
            };
        }

        var key = woman && versions.ForWoman is not null ? StorySpeakerVersions.ForWomanKey : StorySpeakerVersions.ForManKey;
        return new StorySpeakerShown(Id, version.Name, version.Provider ?? Provider, version.Voice, $"{storyId}.{Id}.{key}")
        {
            Primary = Primary,
            Pinned = Pinned || version.Voice == Own,
        };
    }
}

/// <summary>The words the story's children use for the Commander, by the Commander's gender.</summary>
public sealed record StoryParent
{
    public string? Man { get; init; }

    public string? Woman { get; init; }

    /// <summary>The word for a Commander of <paramref name="gender"/>; an unset gender takes <see cref="Man"/>.</summary>
    public string? For(string? gender) => gender == CommanderGender.Woman ? Woman : Man;
}

/// <summary>What the Commander has said of their Commander, for a story with a member in two versions.</summary>
public static class CommanderGender
{
    public const string Man = "man";

    public const string Woman = "woman";

    /// <summary>Whether <paramref name="gender"/> is <see cref="Man"/> or <see cref="Woman"/>.</summary>
    public static bool IsSet(string? gender) => gender is Man or Woman;
}

/// <summary>One version of a cast member.</summary>
public sealed record StorySpeakerVersion
{
    public required string Name { get; init; }

    /// <summary>Null for the member's own provider.</summary>
    public string? Provider { get; init; }

    public required string Voice { get; init; }

    /// <summary>The word this version calls the Commander, for <c>{parent:&lt;cast-id&gt;}</c>.</summary>
    public string? Parent { get; init; }

    /// <summary>Properties this build does not read; <c>pinned</c> here is a fault, as it belongs on the member.</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; init; }
}

/// <summary>
/// A cast member's time aboard: from the <see cref="Boards"/> beat up to, not including, the <see cref="Leaves"/> beat,
/// each a key of the story length's <see cref="StoryPacing.BeatKeys"/>. Null boards at the story's start; null leaves at its end.
/// <paramref name="Place"/> is <see cref="Ship"/> or <see cref="Carrier"/>; null is the ship.
/// </summary>
public sealed record StorySpeakerAboard(
    string? Boards,
    string? Leaves,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Place = null)
{
    /// <summary>Aboard the Commander's ship.</summary>
    public const string Ship = "ship";

    /// <summary>Aboard the Commander's own fleet carrier.</summary>
    public const string Carrier = "carrier";
}

/// <summary>
/// A span of a story in the black: from the <see cref="From"/> beat up to, not including, the <see cref="To"/> beat, each a key of
/// the story length's <see cref="StoryPacing.BeatKeys"/>. Null from is the story's start; null to is its end. Toward, when set,
/// names the systems the chapters in the span travel toward, in order.
/// </summary>
public sealed record StoryBlackSpan(string? From, string? To, StoryToward? Toward = null);

/// <summary>Reads a cast member's <c>"aboard"</c> as one span object or a list of them, and writes one span as an object.</summary>
internal sealed class StorySpeakerAboardConverter : JsonConverter<IReadOnlyList<StorySpeakerAboard>>
{
    public override IReadOnlyList<StorySpeakerAboard>? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.StartArray
            ? JsonSerializer.Deserialize<List<StorySpeakerAboard>>(ref reader, options)
            : JsonSerializer.Deserialize<StorySpeakerAboard>(ref reader, options) is { } span ? [span] : null;

    public override void Write(Utf8JsonWriter writer, IReadOnlyList<StorySpeakerAboard> value, JsonSerializerOptions options)
    {
        if (value.Count == 1)
        {
            JsonSerializer.Serialize(writer, value[0], options);
        }
        else
        {
            JsonSerializer.Serialize<IEnumerable<StorySpeakerAboard>>(writer, value, options);
        }
    }
}

/// <summary>One Guardian effect on a cast member's voice: a <see cref="Audio.GuardianEffect.Id"/> and a level, 1 to 20.</summary>
public sealed record StorySpeakerEffect(string Id, int Level);

/// <summary>A cast member's two versions, keyed by the Commander who meets them, never by the character.</summary>
public sealed record StorySpeakerVersions
{
    /// <summary>The picture suffix of <see cref="ForMan"/>.</summary>
    public const string ForManKey = "for-man";

    /// <summary>The picture suffix of <see cref="ForWoman"/>.</summary>
    public const string ForWomanKey = "for-woman";

    /// <summary>The version a Commander who is a man meets.</summary>
    public StorySpeakerVersion? ForMan { get; init; }

    /// <summary>The version a Commander who is a woman meets.</summary>
    public StorySpeakerVersion? ForWoman { get; init; }
}

/// <summary>
/// A cast member as the current Commander meets them. <see cref="Picture"/> names <c>&lt;Picture&gt;.jpg</c> in
/// <see cref="AppPaths.Stories"/>.
/// </summary>
public sealed record StorySpeakerShown(string Id, string Name, string Provider, string Voice, string Picture)
{
    /// <summary>Whether the member is primary, so has a picture.</summary>
    public bool Primary { get; init; }

    /// <summary>Whether the member speaks in <see cref="Provider"/> and <see cref="Voice"/> whatever the ship's provider is.</summary>
    public bool Pinned { get; init; }
}

/// <summary>The fifteen Save the Cat beats of one story. A line may be general; the chapter writer fills it in.</summary>
public sealed record StoryBeats
{
    public string? OpeningImage { get; init; }

    public string? ThemeStated { get; init; }

    public string? SetUp { get; init; }

    public string? Catalyst { get; init; }

    public string? Debate { get; init; }

    public string? BreakIntoTwo { get; init; }

    public string? BStory { get; init; }

    public string? FunAndGames { get; init; }

    public string? Midpoint { get; init; }

    public string? BadGuysCloseIn { get; init; }

    public string? AllIsLost { get; init; }

    public string? DarkNightOfTheSoul { get; init; }

    public string? BreakIntoThree { get; init; }

    public string? Finale { get; init; }

    public string? FinalImage { get; init; }

    /// <summary>Every beat key, in story order.</summary>
    public static IReadOnlyList<string> Keys { get; } = [.. new StoryBeats().All.Select(beat => beat.Key)];

    /// <summary>Every beat in order, keyed as in the sealed file.</summary>
    public IReadOnlyList<(string Key, string? Line)> All =>
    [
        ("openingImage", OpeningImage),
        ("themeStated", ThemeStated),
        ("setUp", SetUp),
        ("catalyst", Catalyst),
        ("debate", Debate),
        ("breakIntoTwo", BreakIntoTwo),
        ("bStory", BStory),
        ("funAndGames", FunAndGames),
        ("midpoint", Midpoint),
        ("badGuysCloseIn", BadGuysCloseIn),
        ("allIsLost", AllIsLost),
        ("darkNightOfTheSoul", DarkNightOfTheSoul),
        ("breakIntoThree", BreakIntoThree),
        ("finale", Finale),
        ("finalImage", FinalImage),
    ];
}

/// <summary>A stock story's hidden layer. Sent to the model; never shown or logged.</summary>
public sealed partial record StorySecret
{
    public const int MostOptions = 4;

    public required string Id { get; init; }

    public required string Secret { get; init; }

    public required string End { get; init; }

    public StoryBeats Beats { get; init; } = new();

    /// <summary>Fixed lines said in order at the pick, before the scan line and chapter one; null when the story has none.</summary>
    public IReadOnlyList<StoryLine>? Opening { get; init; }

    /// <summary>The Commander's beacon scan before the story opens, narrated at the pick; only a story whose length narrates the scan has one.</summary>
    public StoryLine? Scan { get; init; }

    /// <summary>One line for each clue day of the card's length.</summary>
    public IReadOnlyList<StoryLine> Clues { get; init; } = [];

    /// <summary>One line for each finale chapter.</summary>
    public IReadOnlyList<StoryLine> Finale { get; init; } = [];

    public IReadOnlyList<StoryOption> Options { get; init; } = [];

    /// <summary>The speakers besides <see cref="StorySpeaker.Ship"/> and <see cref="StorySpeaker.Narrator"/>.</summary>
    public IReadOnlyList<StorySpeaker> Cast { get; init; } = [];

    /// <summary>The spans of the beat sheet that take place in the black, where chapters are held to neither the Sol band nor the home leg; null or empty for none.</summary>
    public IReadOnlyList<StoryBlackSpan>? Black { get; init; }

    /// <summary>The words for <c>{parent}</c>, by the Commander's gender; null for none.</summary>
    public StoryParent? Parent { get; init; }

    /// <summary>The cast member <paramref name="castId"/> as a Commander of <paramref name="gender"/> meets them, or null.</summary>
    public StorySpeakerShown? Speaker(string castId, string? gender) =>
        Cast.FirstOrDefault(speaker => string.Equals(speaker.Id, castId, StringComparison.Ordinal))?.Shown(Id, gender);

    /// <summary>
    /// This hidden layer with every <c>{name:&lt;cast-id&gt;}</c> replaced by the name a Commander of
    /// <paramref name="gender"/> meets, and every <c>{parent}</c> and <c>{parent:&lt;cast-id&gt;}</c> by the word for the
    /// Commander. Resolve before any hidden text is shown, spoken, logged or written from.
    /// </summary>
    public StorySecret For(string? gender)
    {
        string Parented(string text) => ParentToken().Replace(text, match =>
            (match.Groups[1].Success
                ? Cast.FirstOrDefault(speaker => string.Equals(speaker.Id, match.Groups[1].Value, StringComparison.Ordinal))?.ParentWord(gender)
                : Parent?.For(gender)) is { Length: > 0 } word ? word : match.Value);

        string Resolve(string text) => Parented(NameToken().Replace(
            text, match => Speaker(match.Groups[1].Value, gender) is { Name.Length: > 0 } shown ? shown.Name : match.Value));

        string? Maybe(string? text) => text is null ? null : Resolve(text);

        return this with
        {
            Secret = Resolve(Secret),
            End = Resolve(End),
            Beats = new StoryBeats
            {
                OpeningImage = Maybe(Beats.OpeningImage),
                ThemeStated = Maybe(Beats.ThemeStated),
                SetUp = Maybe(Beats.SetUp),
                Catalyst = Maybe(Beats.Catalyst),
                Debate = Maybe(Beats.Debate),
                BreakIntoTwo = Maybe(Beats.BreakIntoTwo),
                BStory = Maybe(Beats.BStory),
                FunAndGames = Maybe(Beats.FunAndGames),
                Midpoint = Maybe(Beats.Midpoint),
                BadGuysCloseIn = Maybe(Beats.BadGuysCloseIn),
                AllIsLost = Maybe(Beats.AllIsLost),
                DarkNightOfTheSoul = Maybe(Beats.DarkNightOfTheSoul),
                BreakIntoThree = Maybe(Beats.BreakIntoThree),
                Finale = Maybe(Beats.Finale),
                FinalImage = Maybe(Beats.FinalImage),
            },
            Opening = Opening is null ? null : [.. Opening.Select(line => line with { Text = Resolve(line.Text) })],
            Scan = Scan is null ? null : Scan with { Text = Resolve(Scan.Text) },
            Clues = [.. Clues.Select(line => line with { Text = Resolve(line.Text) })],
            Finale = [.. Finale.Select(line => line with { Text = Resolve(line.Text) })],
            Options = [.. Options.Select(option => option with { Label = Resolve(option.Label), After = Resolve(option.After) })],
            Cast = [.. Cast.Select(speaker => speaker with { Who = Resolve(speaker.Who) })],
        };
    }

    /// <summary>A <c>{name:&lt;cast-id&gt;}</c> token; group 1 is the cast id.</summary>
    [GeneratedRegex(@"\{name:([^{}\s]+)\}")]
    public static partial Regex NameToken();

    /// <summary>A <c>{parent}</c> or <c>{parent:&lt;cast-id&gt;}</c> token; group 1 is the cast id, absent for the first.</summary>
    [GeneratedRegex(@"\{parent(?::([^{}\s]+))?\}")]
    public static partial Regex ParentToken();

    /// <summary>A <c>{commander}</c>, <c>{their}</c> or <c>{they}</c> token; group 1 is the word.</summary>
    [GeneratedRegex(@"\{(commander|their|they)\}")]
    public static partial Regex CommanderToken();

    /// <summary>
    /// <paramref name="text"/> with its Commander tokens replaced for a Commander called <paramref name="name"/> of
    /// <paramref name="gender"/>: "Commander" and the name, or "Commander" alone; "his", "her" or "their"; "he", "she"
    /// or "they". Resolve as the line is spoken, not at the pick.
    /// </summary>
    public static string ForCommander(string text, string? name, string? gender)
    {
        ArgumentNullException.ThrowIfNull(text);

        return CommanderToken().Replace(text, match => match.Groups[1].Value switch
        {
            "commander" => string.IsNullOrWhiteSpace(name) ? "Commander" : $"Commander {name.Trim()}",
            "their" => gender switch { CommanderGender.Man => "his", CommanderGender.Woman => "her", _ => "their" },
            _ => gender switch { CommanderGender.Man => "he", CommanderGender.Woman => "she", _ => "they" },
        });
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

    private readonly Lazy<IReadOnlyDictionary<string, StorySecret>> _secrets;

    private readonly IReadOnlyDictionary<string, WrittenStory> _written;

    private readonly UnpublishedStory? _unpublished;

    public StoryCatalog(IReadOnlyList<StoryCard> cards, Func<IReadOnlyList<StorySecret>> secrets, IReadOnlyList<WrittenStory>? written = null)
    {
        Cards = cards;
        _secrets = new(() => secrets().ToDictionary(secret => secret.Id, StringComparer.OrdinalIgnoreCase));
        _written = (written ?? []).ToDictionary(story => story.Id, StringComparer.OrdinalIgnoreCase);
    }

    private StoryCatalog(StoryCatalog from, UnpublishedStory story)
    {
        Cards = [.. from.Cards.Where(card => !string.Equals(card.Id, story.Card.Id, StringComparison.OrdinalIgnoreCase)), story.Card];
        _secrets = from._secrets;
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

        return new StoryCatalog(cards, () => [], written);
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

    /// <summary>The hidden layer of one story, decoded on first use.</summary>
    public StorySecret? Secret(string id) => _secrets.Value.GetValueOrDefault(id);

    /// <summary>The story the author wrote, or null when its files are not downloaded.</summary>
    public WrittenStory? Written(string id) => _written.GetValueOrDefault(id);

    /// <summary>Every written story on this PC.</summary>
    public IReadOnlyCollection<WrittenStory> AllWritten => [.. _written.Values];

    /// <summary>Every hidden entry.</summary>
    public IReadOnlyCollection<StorySecret> Secrets => [.. _secrets.Value.Values];

    /// <summary>Whether what a story is played from is here: the written story, or the hidden layer.</summary>
    public bool Holds(string id) => Written(id) is not null || Secret(id) is not null;
}
