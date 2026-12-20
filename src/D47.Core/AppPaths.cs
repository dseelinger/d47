using System.Reflection;
using D47.Core.Audio;
using D47.Core.Speech;

namespace D47.Core;

/// <summary>
/// Everything d47 writes lives in one folder beside the executable (Phase 1, "TheApp keeps your key and
/// your state safe").
/// </summary>
public sealed class AppPaths
{
    public const string DataFolderName = "data";

    /// <summary>
    /// <param name="installRoot">Where d47 writes: <c>data\</c> is made inside it.</param> <param
    /// name="buildRoot"> Where the build's own read-only files sit, which is the executable's folder
    /// and is the same place for everything published.
    /// </summary>
    /// <param name="installRoot">Where d47 writes: <c>data\</c> is made inside it.</param>
    /// <param name="buildRoot">
    /// Where the build's own read-only files sit, which is the executable's folder and is the same
    /// place for everything published.
    /// </param>
    public AppPaths(string installRoot, string? buildRoot = null)
    {
        InstallRoot = Path.GetFullPath(installRoot);
        Data = Path.Combine(InstallRoot, DataFolderName);
        Logs = Path.Combine(Data, "logs");
        Audio = Path.Combine(Data, "audio");
        MusicPack = Path.Combine(Data, "music-pack");
        MusicRejects = Path.Combine(Data, "music-rejects.tsv");
        Podcasts = Path.Combine(Data, "podcasts");
        PodcastListening = Path.Combine(Podcasts, "listening.json");
        WatchFile = Path.Combine(Data, "watch.json");
        SettingsFile = Path.Combine(Data, "settings.json");
        SecretsFile = Path.Combine(Data, "secrets.json");
        ViewStateFile = Path.Combine(Data, "view-state.json");
        SpendFile = Path.Combine(Data, "spend.jsonl");
        PronunciationsFile = Path.Combine(Data, PronunciationOverrides.FileName);
        NameAccentsFile = Path.Combine(Data, "name-accents.json");
        GivenNameSexesFile = Path.Combine(Data, "given-name-sexes.json");
        CrewSeatsFile = Path.Combine(Data, "crew-seats.json");
        CharactersFile = Path.Combine(Data, "characters.json");
        VrActions = Path.Combine(Data, "vr-actions");
        DonorTokenFile = Path.Combine(Data, "donor-token.txt");
        EddnUploadersFile = Path.Combine(Data, "eddn-uploaders.json");
        Donations = Path.Combine(Data, "donations");
        Ships = Path.Combine(Data, "ships");
        Stories = Path.Combine(Data, "stories");
        CodexPictures = Path.Combine(Data, "codex-pictures");
        ScreenshotThumbnails = Path.Combine(Data, "screenshot-thumbnails");
        Signals = Path.Combine(Data, "signals");
        Rares = Path.Combine(Data, "rares");
        Commodities = Path.Combine(Data, "commodities");
        Books = Path.Combine(Data, "books");
        Gutenberg = Path.Combine(Books, "gutenberg");
        GalNet = Path.Combine(Data, "galnet.json");
        WatchesFile = Path.Combine(Data, "watches.json");
        Pictures = Path.Combine(Data, "pictures");
        AvatarClips = Path.Combine(Data, "avatar-clips");
        BindingProfiles = Path.Combine(Data, "binding-profiles");
        Captures = Path.Combine(Data, "captures");
        Modules = Path.Combine(Data, "modules");
        ShippedShips = Path.Combine(Path.GetFullPath(buildRoot ?? InstallRoot), "ships");
        ShippedPortraits = Path.Combine(Path.GetFullPath(buildRoot ?? InstallRoot), "portraits");
        ShippedEngineers = Path.Combine(Path.GetFullPath(buildRoot ?? InstallRoot), "engineers");
        ShippedCodexPlaceholders = Path.Combine(Path.GetFullPath(buildRoot ?? InstallRoot), "codex-placeholders");
    }

    /// <summary>Where this build writes.</summary>
    public static AppPaths ForRunningBuild() =>
        BuildMetadata("DevInstallRoot") is { } root
            ? new(root, AppContext.BaseDirectory) { IsTestDrive = true }
            : new(AppContext.BaseDirectory, AppContext.BaseDirectory);

    /// <summary>Whether this is a Debug build writing to the installed app's data folder from outside the install.</summary>
    public bool IsTestDrive { get; init; }

    /// <summary>A Debug-only value compiled into the entry assembly, or null.</summary>
    private static string? BuildMetadata(string key) =>
        System.Reflection.Assembly.GetEntryAssembly()
            ?.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(attribute => string.Equals(attribute.Key, key, StringComparison.Ordinal))
            ?.Value is { Length: > 0 } value
            ? value
            : null;

    public string InstallRoot { get; }
    public string Data { get; }
    public string Logs { get; }

    /// <summary>Where the Commander drops their own cues, beds and ambience (Phase 12).</summary>
    public string Audio { get; }

    /// <summary>Downloaded music, <c>&lt;folder&gt;\&lt;file&gt;</c>; made when something is downloaded into it.</summary>
    public string MusicPack { get; }

    /// <summary>The library tracks the maintainer rejected: folder, a tab, file name.</summary>
    public string MusicRejects { get; }

    /// <summary>Podcast feeds as last fetched, under <c>feeds\</c>, and <see cref="PodcastListening"/>.</summary>
    public string Podcasts { get; }

    /// <summary>Where the Commander stopped in each podcast episode, and which are finished.</summary>
    public string PodcastListening { get; }

    /// <summary>Your list and the place reached in each video title.</summary>
    public string WatchFile { get; }

    public string SettingsFile { get; }
    public string SecretsFile { get; }

    /// <summary>How the panel was left.</summary>
    public string ViewStateFile { get; }

    /// <summary>Every charge d47 has made, one JSON row per line.</summary>
    public string SpendFile { get; }

    /// <summary>How the Commander wants a word said, where the local voice gets one wrong (#150).</summary>
    public string PronunciationsFile { get; }

    /// <summary>The accents the language model judged sender names to suggest.</summary>
    public string NameAccentsFile { get; }

    public string GivenNameSexesFile { get; }

    /// <summary>The crew seat file, read only by <see cref="Characters.SeatMigration"/>.</summary>
    public string CrewSeatsFile { get; }

    /// <summary>Each Commander's own characters, and their notes on the captain, the tower and story cast.</summary>
    public string CharactersFile { get; }

    /// <summary>
    /// The OpenVR action manifest and its binding files, written here rather than shipped as content
    /// beside the executable.
    /// </summary>
    public string VrActions { get; }

    /// <summary>
    /// The random per-installation donor token (#176), or where it will be written the first time a
    /// donation is made.
    /// </summary>
    public string DonorTokenFile { get; }

    /// <summary>The random EDDN uploader number of each Commander, keyed by Frontier ID.</summary>
    public string EddnUploadersFile { get; }

    /// <summary>
    /// The Commander's own copy of every donation they have made (#175) — what was shown, what was
    /// sent, and the hash that ties the two together.
    /// </summary>
    public string Donations { get; }

    /// <summary>
    /// The hull art that arrives after the install: the 4K picture Ship Details shows and the turntable
    /// a card plays, one of each per hull symbol.
    /// </summary>
    public string Ships { get; }

    /// <summary>The stock stories downloaded after the install: <c>index.json</c> and one <c>.sealed</c> file per picked story.</summary>
    public string Stories { get; }

    /// <summary>Codex pictures: <c>stock\</c> holds the fetched index and pictures, <c>local\</c> the Commander's own.</summary>
    public string CodexPictures { get; }

    /// <summary>Small PNG copies of the screenshots the Screenshots ledger draws.</summary>
    public string ScreenshotThumbnails { get; }

    /// <summary>The daily signal index, <c>signals.tsv.gz</c>, downloaded when a signal search asks for it.</summary>
    public string Signals { get; }

    /// <summary>The rare index, <c>rares.tsv</c>, downloaded when a rare is asked about.</summary>
    public string Rares { get; }

    /// <summary>The commodity index, <c>commodities.tsv</c>, downloaded when commodity prices are asked for.</summary>
    public string Commodities { get; }

    /// <summary>The book shelf: <c>shelf.json</c> and each book's paragraphs, one <c>.json</c> file per book.</summary>
    public string Books { get; }

    /// <summary>The Project Gutenberg catalogue, <c>catalogue.tsv.gz</c>, downloaded when the page that browses it opens.</summary>
    public string Gutenberg { get; }

    /// <summary>The kept GalNet articles, <c>galnet.json</c>.</summary>
    public string GalNet { get; }

    /// <summary>The Commander's background watches, <c>watches.json</c>.</summary>
    public string WatchesFile { get; }

    /// <summary>The cast pictures the Commander chose in place of a story's own, one <c>.png</c> per picture name.</summary>
    public string Pictures { get; }

    /// <summary>The avatar clips, one <c>.mp4</c> per core and loop state.</summary>
    public string AvatarClips { get; }

    /// <summary>The Commander's saved copies of Elite's bindings, one folder per profile name.</summary>
    public string BindingProfiles { get; }

    /// <summary>The full-size pictures of the screen the Commander asked for, each with a JSON note.</summary>
    public string Captures { get; }

    /// <summary>One folder per installed module, each holding a <c>module.json</c>.</summary>
    public string Modules { get; }

    /// <summary>The card stills that came with the build, read-only, beside the executable.</summary>
    public string ShippedShips { get; }

    /// <summary>The speaker portraits that came with the build, read-only, beside the executable.</summary>
    public string ShippedPortraits { get; }

    /// <summary>The engineer portraits that came with the build, read-only, beside the executable.</summary>
    public string ShippedEngineers { get; }

    /// <summary>The codex family placeholders that came with the build, read-only, beside the executable.</summary>
    public string ShippedCodexPlaceholders { get; }

    public void EnsureCreated()
    {
        Directory.CreateDirectory(Data);
        Directory.CreateDirectory(Logs);

        // The drop-in folders by name, empty: one per loop state, per alert and per music folder.
        foreach (var state in Enum.GetValues<LoopState>())
        {
            Directory.CreateDirectory(Path.Combine(Audio, FolderAudioSource.CuesFolder, CueLibrary.FolderName(state)));
        }

        foreach (var alert in Enum.GetValues<AlertCue>())
        {
            Directory.CreateDirectory(Path.Combine(Audio, FolderAudioSource.AlertsFolder, CueLibrary.FolderName(alert)));
        }

        Directory.CreateDirectory(Path.Combine(Audio, FolderAudioSource.BedsFolder));
        Directory.CreateDirectory(Path.Combine(Audio, FolderAudioSource.WaitsFolder));
        foreach (var situation in Situations.All)
        {
            Directory.CreateDirectory(Path.Combine(Audio, FolderAudioSource.MusicFolder, situation));
        }

        Directory.CreateDirectory(Ships);
    }
}
