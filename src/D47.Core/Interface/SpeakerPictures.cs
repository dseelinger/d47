using System.Globalization;
using System.Text.RegularExpressions;
using D47.Core.Audio;
using D47.Core.Messages;
using D47.Core.Storage;
using D47.Core.Stories;

namespace D47.Core.Interface;

/// <summary>
/// A speaker's picture on disk: the Commander's own <c>&lt;picture&gt;.png</c> in <see cref="AppPaths.Pictures"/>
/// first (never for a core), then the shipped <c>&lt;picture&gt;.jpg</c> in <see cref="AppPaths.ShippedPortraits"/>, then a story's
/// downloaded <c>&lt;picture&gt;.jpg</c> in <see cref="AppPaths.Stories"/>.
/// </summary>
public sealed partial class SpeakerPictures(IFileSystem files, string chosenFolder, string shippedFolder, string storiesFolder)
{
    /// <summary>The Narrator's picture name.</summary>
    public const string Narrator = "narrator";

    /// <summary>The picture name of the Commander who speaks in stories. The player's own picture is <see cref="Commander"/>.</summary>
    public const string StoryCommander = "commander";

    /// <summary>The shipped portrait every core the Commander wrote shares.</summary>
    public const string CustomCore = "core.custom";

    public SpeakerPictures(IFileSystem files, AppPaths paths)
        : this(files, paths.Pictures, paths.ShippedPortraits, paths.Stories)
    {
    }

    /// <summary>A core's picture name, from its persona id.</summary>
    public static string Core(string personaId) => "core." + personaId;

    /// <summary>A Commander's picture name, from their Frontier id.</summary>
    public static string Commander(string frontierId) => "commander." + frontierId;

    /// <summary>A hired pilot's picture name, from their crew id.</summary>
    public static string Crew(long crewId) => "crew." + crewId.ToString(CultureInfo.InvariantCulture);

    /// <summary>A custom character's picture name, from its id.</summary>
    public static string Character(string characterId) => "character." + characterId;

    /// <summary>
    /// The picture name of the carrier captain or the tower speaking in a voice of <paramref name="gender"/>, carrying
    /// the Commander's Frontier id when known; null for any other role, or a voice whose listing gives no gender.
    /// </summary>
    public static string? ByVoice(VoiceRole role, VoiceGender gender, string? frontierId = null)
    {
        var prefix = role switch
        {
            VoiceRole.CarrierCaptain => "captain",
            VoiceRole.TowerControl => "tower",
            _ => null,
        };

        var name = (prefix, gender) switch
        {
            (null, _) => null,
            (_, VoiceGender.Masculine) => prefix + ".man",
            (_, VoiceGender.Feminine) => prefix + ".woman",
            _ => null,
        };

        return name is not null && IsName(frontierId) ? name + "." + frontierId : name;
    }

    /// <summary>The files an unpublished story's picture may be in, nearest first; empty for any other picture.</summary>
    public Func<string, IReadOnlyList<string>> UnpublishedFiles { get; set; } = _ => [];

    /// <summary>The file system the pictures are found and read in.</summary>
    public IFileSystem Files => files;

    /// <summary>Where the Commander's file for <paramref name="picture"/> is kept.</summary>
    public string Chosen(string picture) => Path.Combine(chosenFolder, picture + ".png");

    /// <summary>Where the build's own file for <paramref name="picture"/> is installed.</summary>
    public string Shipped(string picture) => Path.Combine(shippedFolder, picture + ".jpg");

    /// <summary>Where the story's own file for <paramref name="picture"/> is downloaded.</summary>
    public string Default(string picture) => Path.Combine(storiesFolder, picture + ".jpg");

    /// <summary>Whether <paramref name="picture"/> is a picture name and not a path.</summary>
    public static bool IsName(string? picture) =>
        picture is { Length: > 0 } && !picture.Contains("..", StringComparison.Ordinal) && Name().IsMatch(picture);

    /// <summary>Whether the Commander has chosen their own file for <paramref name="picture"/>.</summary>
    public bool IsChosen(string? picture) => IsName(picture) && !IsCore(picture!) && files.Stat(Chosen(picture!)) is not null;

    /// <summary>
    /// The file to show for <paramref name="picture"/>, or null when none is on disk. A captain's or tower's
    /// per-Commander name falls back to the shipped picture of its gender; a written core's to <see cref="CustomCore"/>.
    /// </summary>
    public string? Find(string? picture)
    {
        if (!IsName(picture))
        {
            return null;
        }

        foreach (var file in IsCore(picture!) ? (string[])[Shipped(ShippedCore(picture!)), Default(picture!)] : [Chosen(picture!), Shipped(Gendered(picture!)), .. UnpublishedFiles(picture!), Default(picture!)])
        {
            if (files.Stat(file) is not null)
            {
                return file;
            }
        }

        return null;
    }

    private static string Gendered(string picture) =>
        PerCommander().Match(picture) is { Success: true } match ? match.Groups[1].Value : picture;

    private static bool IsCore(string picture) => picture.StartsWith("core.", StringComparison.Ordinal);

    private static string ShippedCore(string picture) =>
        picture.StartsWith("core.own.", StringComparison.Ordinal) ? CustomCore : picture;

    /// <summary>
    /// The picture a line from <paramref name="speaker"/> carries: a primary member's always, another member's
    /// when its picture is on disk, and none for the ship or a member without one. The narrator's lines carry none
    /// here; <see cref="OfMessage"/> gives the Narrator's messages <see cref="Narrator"/>.
    /// </summary>
    public string? For(StorySpeakerShown? speaker) =>
        speaker is { } shown && IsName(shown.Picture) && (shown.Primary || Find(shown.Picture) is not null)
            ? shown.Picture
            : null;

    /// <summary>The picture of <paramref name="message"/>: its own, else <see cref="Narrator"/> for a Narrator message.</summary>
    public static string? OfMessage(D47Message message) =>
        message.Picture ?? (message.From == MessageStore.Narrator ? Narrator : null);

    /// <summary>Deletes the Commander's file, so the shipped or story's own shows again.</summary>
    public void UseDefault(string picture)
    {
        if (!IsName(picture))
        {
            return;
        }

        files.Delete(Chosen(picture));
    }

    [GeneratedRegex(@"^((?:captain|tower)\.(?:man|woman))\.[A-Za-z0-9_-]+$")]
    private static partial Regex PerCommander();

    [GeneratedRegex(@"^[A-Za-z0-9._-]+$")]
    private static partial Regex Name();
}
