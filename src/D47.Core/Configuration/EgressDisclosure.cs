using D47.Core.Conversation;
using D47.Core.Modules;

namespace D47.Core.Configuration;

/// <summary>
/// One destination d47 can send to, and what it sends there. <paramref name="Summary"/> is the one
/// sentence shown before the full <paramref name="What"/> is opened (#339).
/// </summary>
public sealed record EgressEntry(string Id, string Name, string Destination, string What, bool Active, string Summary)
{
    /// <summary>
    /// A destination that is configured off, so nothing goes there right now. <paramref name="summary"/>
    /// defaults to <paramref name="what"/>, which is already short for a silent entry unless overridden.
    /// </summary>
    public static EgressEntry Silent(string id, string name, string what, string? summary = null) =>
        new(id, name, "nothing sent", what, Active: false, Summary: summary ?? what);

    public string Line => Active ? $"{Name} → {Destination}" : $"{Name} → nothing sent";
}

/// <summary>A voice the running story pins for one of its characters, keyed as <see cref="D47Settings.StoryVoices"/>.</summary>
public sealed record RunningStoryVoice(string Key, string Story, string Character, string Provider);

/// <summary>What is leaving this machine, as of the current settings.</summary>
public static class EgressDisclosure
{
    public const string LanguageModel = "llm";

    public const string UpdateCheck = "updates";

    /// <summary>Fetching the published model catalog.</summary>
    public const string ModelUpdates = "modelcatalog";

    public const string ModelCatalogHost = "raw.githubusercontent.com";

    public const string Diagnostics = "diagnostics";

    public const string JournalFiles = "journal";

    /// <summary>Fetching a speech model.</summary>
    public const string SpeechModels = "models";

    /// <summary>Fetching a Chatterbox voice clip that does not ship.</summary>
    public const string ChatterboxVoices = "chatterboxvoices";

    /// <summary>Sending a donated incident excerpt or journal history (#175).</summary>
    public const string Donation = "donation";

    /// <summary>Synthesising a spoken line.</summary>
    public const string TextToSpeech = "tts";

    /// <summary>Sending an utterance to a hosted transcriber.</summary>
    public const string SpeechRecognition = "stt";

    /// <summary>Looking something up in the galaxy.</summary>
    public const string GalaxySearch = "galaxy";

    /// <summary>Reading colonisation plans from Raven Colonial.</summary>
    public const string ColonisationPlanner = "colonisationplanner";

    /// <summary>Sending the Commander's live colonisation progress to Raven Colonial.</summary>
    public const string ColonisationProgress = "colonisationprogress";

    /// <summary>Asking the tick detector for the time of the last BGS tick.</summary>
    public const string BgsTick = "bgstick";

    public const string BgsTickHost = "tick.infomancer.uk";

    /// <summary>Fetching GalNet articles from Frontier.</summary>
    public const string GalNet = "galnet";

    public const string GalNetHost = "cms.zaonce.net";

    /// <summary>Asking whether Elite's servers are up.</summary>
    public const string ServerStatus = "serverstatus";

    public const string ServerStatusHost = "ed-server-status.orerve.net";

    /// <summary>Downloading the daily index of FSS signals.</summary>
    public const string SignalIndex = "signalindex";

    /// <summary>Downloading the published rare index.</summary>
    public const string RareIndex = "rareindex";

    /// <summary>Downloading the weekly list of Project Gutenberg titles, and a book's text when it is added.</summary>
    public const string Books = "books";

    /// <summary>Fetching the podcast feeds the Commander added, and streaming their episodes.</summary>
    public const string Podcasts = "podcasts";

    public const string PodcastSearchHost = "itunes.apple.com";

    /// <summary>Searching Apple's podcast directory for shows.</summary>
    public const string PodcastSearch = "podcastsearch";

    /// <summary>Searching the Internet Archive's video catalogue, and streaming a video from it.</summary>
    public const string ArchiveVideos = "archivevideos";

    /// <summary>Searching NASA's video library, and streaming a video from it.</summary>
    public const string NasaVideos = "nasavideos";

    /// <summary>Streaming a Blender open movie.</summary>
    public const string BlenderFilms = "blenderfilms";

    public const string EddnHost = "eddn.edcd.io";

    /// <summary>Sending the market prices the game shows to EDDN.</summary>
    public const string Eddn = "eddn";

    /// <summary>Rewording the recap of the last session at launch.</summary>
    public const string Recap = "recap";

    /// <summary>Searching the web, which the language-model provider does on d47's behalf.</summary>
    public const string WebSearch = "websearch";

    /// <summary>A picture of the screen, sent to the language model with the question that asked for it.</summary>
    public const string Screen = "screen";

    private const string CanonnHost = "us-central1-canonn-api-236217.cloudfunctions.net";

    /// <summary>Fetching the catalogue of notable places a generated adventure may draw on (Phase 47).</summary>
    public const string NotablePlaces = "notableplaces";

    /// <summary>Asking Canonn for the biology logged in the system you map a body in.</summary>
    public const string CommunityBiology = "communitybiology";

    /// <summary>Sending a region first to Canonn when the Commander asks.</summary>
    public const string RegionFirstReport = "regionfirstreport";

    /// <summary>
    /// Two hosts, because there are two transfers: the check asks api.github.com for a tag, and
    /// accepting an update fetches the build from github.com — which redirects to GitHub's asset
    /// storage, so the bytes land from objects.githubusercontent.com.
    /// </summary>
    public const string GitHubReleasesEndpoint =
        "api.github.com, and github.com if you accept an update";

    /// <summary>Fetching a hull's large art — the 4K picture, the turntable and the mesh (#289).</summary>
    public const string HullArt = "hullart";

    /// <summary>Fetching the list of stock codex pictures and the pictures a codex page shows.</summary>
    public const string CodexPictures = "codexpictures";

    /// <summary>Publishing and unpublishing stock codex pictures with the maintainer's token.</summary>
    public const string CodexPublish = "codexpublish";

    /// <summary>Fetching the avatar clips of the core aboard.</summary>
    public const string AvatarClips = "avatarclips";

    /// <summary>Fetching stock stories: the list and its cast pictures, and a story's hidden layer and cast pictures.</summary>
    public const string StockStories = "stockstories";

    /// <summary>Fetching stock stories' average ratings and sending the Commander's own stars.</summary>
    public const string StoryRatings = "storyratings";

    /// <summary>Sending how often each tool was used, once a day, with no identifier.</summary>
    public const string UsageCounts = "usagecounts";

    /// <summary>Signing this install in to the web app, and the snapshot it keeps there.</summary>
    public const string WebApp = "webapp";

    /// <summary>The pictures the Commander chose for a story's cast.</summary>
    public const string ChosenPictures = "pictures";

    /// <summary>The codex pictures the Commander saves, kept on this PC.</summary>
    public const string CodexCaptures = "codexcaptures";

    /// <summary>Elite's screenshots, copied as JPEG with a note into Elite's pictures folder on this PC.</summary>
    public const string Screenshots = "screenshots";

    /// <summary>The Commander's own recorded voice, kept on this PC and sent nowhere.</summary>
    public const string OwnVoice = "ownvoice";

    /// <summary>The Commander's custom Chatterbox voices, kept on this PC and sent nowhere.</summary>
    public const string CustomVoices = "customvoices";

    /// <summary>The stations found for a ship, checked against the shipyard lists on www.edsm.net.</summary>
    public const string ShipyardStock = "shipyardstock";

    /// <summary>The Commander's spoken log entries, kept on this PC.</summary>
    public const string CaptainsLog = "captainslog";

    /// <summary>Every disclosure d47 makes, in a fixed order.</summary>
    public static IReadOnlyList<string> Ids { get; } =
    [
        LanguageModel,
        Recap,
        WebSearch,
        Screen,
        TextToSpeech,
        SpeechRecognition,
        GalaxySearch,
        ShipyardStock,
        ColonisationPlanner,
        ColonisationProgress,
        NotablePlaces,
        CommunityBiology,
        BgsTick,
        GalNet,
        ServerStatus,
        SignalIndex,
        Eddn,
        RareIndex,
        Books,
        Podcasts,
        PodcastSearch,
        ArchiveVideos,
        NasaVideos,
        BlenderFilms,
        UpdateCheck,
        ModelUpdates,
        HullArt,
        AvatarClips,
        CodexPictures,
        CodexPublish,
        StockStories,
        StoryRatings,
        UsageCounts,
        WebApp,
        SpeechModels,
        ChatterboxVoices,
        Diagnostics,
        JournalFiles,
        ChosenPictures,
        CodexCaptures,
        Screenshots,
        OwnVoice,
        CustomVoices,
        CaptainsLog,
        RegionFirstReport,
        Donation,
    ];

    /// <summary>The heading for a disclosure.</summary>
    public static string NameOf(string id) => id switch
    {
        LanguageModel => "Language model",
        UpdateCheck => "Update check",
        ModelUpdates => "Model updates",
        TextToSpeech => "Spoken replies",
        SpeechRecognition => "Speech recognition",
        GalaxySearch => "Galaxy search",
        ShipyardStock => "Shipyard stock",
        ColonisationPlanner => "Colonisation plans",
        ColonisationProgress => "Colonisation progress",
        NotablePlaces => "Notable places",
        CommunityBiology => "Earlier biology finds",
        RegionFirstReport => "Region first reports",
        BgsTick => "BGS tick",
        GalNet => "GalNet news",
        ServerStatus => "Server status",
        SignalIndex => "Signal index",
        Eddn => "EDDN",
        RareIndex => "Rare index",
        Books => "Project Gutenberg list",
        Podcasts => "Podcasts",
        PodcastSearch => "Podcast search",
        ArchiveVideos => "Internet Archive videos",
        NasaVideos => "NASA videos",
        BlenderFilms => "Blender films",
        WebSearch => "Web search",
        Screen => "Screen pictures",
        Recap => "Last session recap",
        SpeechModels => "Speech model download",
        ChatterboxVoices => "Chatterbox voices",
        HullArt => "Hull pictures",
        CodexPictures => "Codex pictures",
        CodexPublish => "Codex picture publishing",
        AvatarClips => "Avatar animations",
        StockStories => "Stock stories",
        StoryRatings => "Story ratings",
        UsageCounts => "Usage counts",
        WebApp => "Web app",
        Diagnostics => "Diagnostics and logs",
        JournalFiles => "Journal files",
        ChosenPictures => "Pictures you chose",
        CodexCaptures => "Your codex pictures",
        Screenshots => "Your screenshots",
        OwnVoice => "Your recorded voice",
        CustomVoices => "Your custom voices",
        CaptainsLog => "Captain's log",
        // "Shared", not "Donated" (#239): the Commander's word for the act on every surface they see.
        Donation => "Shared excerpts and journals",
        _ => throw new ArgumentOutOfRangeException(nameof(id), id, "Not an egress disclosure id."),
    };

    /// <param name="searchAvailable">
    /// Whether the provider and model in use offer a server-side web search — what
    /// <c>LlmProviderCapabilities.SupportsWebSearch</c> says.
    /// </param>
    /// <param name="imagesAvailable">Whether the model in use reads pictures.</param>
    /// <param name="codexPublishTokenPresent">Whether a codex publish token is stored or in the environment.</param>
    /// <param name="remoteCharacterSystems">The systems the Commander's remote characters are in.</param>
    /// <param name="podcastEpisodeHosts">The hosts the cached podcast feeds name for their episodes.</param>
    /// <param name="heldVideoSources">The video sources of the titles in Your list, in Continue watching or playing now.</param>
    public static EgressEntry Entry(
        string id,
        D47Settings settings,
        bool llmKeyPresent,
        bool searchAvailable = true,
        bool imagesAvailable = true,
        IReadOnlyList<RunningStoryVoice>? runningStory = null,
        bool codexPublishTokenPresent = false,
        IReadOnlyList<string>? remoteCharacterSystems = null,
        IReadOnlyList<string>? podcastEpisodeHosts = null,
        IReadOnlyList<string>? heldVideoSources = null) => id switch
    {
        LanguageModel => LanguageModelEntry(settings, llmKeyPresent),
        WebSearch => WebSearchEntry(settings, llmKeyPresent, searchAvailable),
        Screen => ScreenEntry(settings, llmKeyPresent, imagesAvailable),
        Recap => RecapEntry(settings, llmKeyPresent),
        TextToSpeech => TextToSpeechEntry(settings, runningStory ?? []),
        SpeechRecognition => SpeechRecognitionFor(Listening.SttProviderCatalog.Selected(settings.Listening.Provider)),

        GalaxySearch => new EgressEntry(
            GalaxySearch,
            NameOf(GalaxySearch),
            "spansh.co.uk and api.ardent-insight.com",
            "System names you ask about, and the filters of a search — an allegiance, a distance, an "
            + "economy, a minor faction's name, the faction states or governments of a mission type you ask where to find, "
            + "the modules or ship you want to buy, a body type, a codex entry or a mining material. Where you are goes "
            + "with it whenever a question is relative to you, because "
            + "\"the nearest high tech system\" cannot be asked without saying where from. Plotting a "
            + "route also sends your ship's jump range. Plotting a carrier route sends where it starts and ends "
            + "and four figures from your carrier's last management reading: its tank, the tritium in its "
            + "hold, its capacity and how much of it is used. It also asks api.ardent-insight.com where tritium is "
            + "sold around the destination, sending the destination and the distance. A trade route sends the system you are in and "
            + "how far to look, and nothing else: the prices come back and the planning happens here, "
            + "so how much your hold carries and the figure you gave to trade with never leave this "
            + "machine — and neither does your actual balance, which is never read. Asking where to "
            + "buy or sell one named commodity goes to the second host instead, and sends the same "
            + "three things: the commodity, the system to search out from, and how far to look. "
            + (settings.Callouts is { Enabled: true, SurveyedBiology: true }
                ? "Arriving in a system, or starting Elite in one, sends that system's address to spansh.co.uk, "
                + "to ask what biology has been surveyed there; switching off the surveyed biology callout stops it. "
                : string.Empty)
            + (settings.Callouts is { Enabled: true, TradingMode: true }
                ? "With Trading Mode on, plotting a route while docked sends the destination system's "
                + "name to spansh.co.uk; switching Trading Mode off stops it. "
                : string.Empty)
            + "While the Search tab's System page is open and following you, arriving in a system sends "
            + "that system's address to spansh.co.uk, to read its record. "
            + "While the Astrometrics tab's Galaxy map page is open, opening it and arriving in a system send that "
            + "system's name to spansh.co.uk, to ask for the hundred systems nearest it; and opening it sends the "
            + "names of systems holding your bookmarks, your carrier or your stored ships that you have never "
            + "visited, one at a time, to find where they are. "
            + "Typing three or more letters into a field that suggests system, station or faction names sends those letters "
            + "to spansh.co.uk as you type. "
            + "Asking for a home system suggestion sends the names of systems you have claimed for colonisation, "
            + "your pledged Power, your squadron's minor faction and your position for a search within 200 light years. "
            + (remoteCharacterSystems is { Count: > 0 } remote
                ? $"Addressing a character who is not aboard sends your system and theirs, to measure the distance: the systems your remote characters are in ({string.Join(", ", remote)}). "
                : string.Empty)
            + "No key and no identifier goes with any of it.",
            Active: true,
            Summary: "Sends the system name and search filters you ask about, and your location "
                + "when a question is relative to you."),
        ColonisationPlanner => new EgressEntry(
            ColonisationPlanner,
            NameOf(ColonisationPlanner),
            "ravencolonial100-awcbdvabgze4c5cq.canadacentral-01.azurewebsites.net (Raven Colonial)",
            "The names of the systems you have claimed for colonisation or docked at a construction site in, "
            + "and the project ids the planner returns for them. Not your Commander name, no key, and "
            + "nothing else from your journal. What comes back includes other Commanders' names and notes: "
            + "d47 counts the Commanders and carriers rather than reading their names, and leaves the notes there.",
            Active: true,
            Summary: "The names of your colonisation systems, to read their plans. Nothing about you goes with it."),
        ColonisationProgress => settings.Knowledge.ColonisationProgress
            ? new EgressEntry(
                ColonisationProgress,
                NameOf(ColonisationProgress),
                "ravencolonial100-awcbdvabgze4c5cq.canadacentral-01.azurewebsites.net (Raven Colonial)",
                "The shown Commander's Raven Colonial key and the Commander name it belongs to. For each construction site you "
                + "deliver to that already has a project on the planner: the tonnes you deliver, what the depot "
                + "says is still needed, and that the site is complete when it completes. Only what happens while "
                + "d47 is running; nothing from older journals.",
                Active: true,
                Summary: "Your deliveries and each site's remaining needs, sent with your planner key.")
            : EgressEntry.Silent(
                ColonisationProgress,
                NameOf(ColonisationProgress),
                "Colonisation progress is not sent to the planner."),
        NotablePlaces => new EgressEntry(
            NotablePlaces,
            NameOf(NotablePlaces),
            "edastro.com",
            "One request for the whole Galactic Exploration Catalog — about two megabytes, every point "
            + "of interest it lists — made when a short story or a story chapter is written. Nothing about you "
            + "goes with it: no position, no key, no identifier and nothing from your journal. The "
            + "choosing by distance happens on this machine. The catalogue's descriptions are read as "
            + "information and never written into D47's own tables; its content is CC BY-NC-SA 3.0, "
            + "acknowledged in NOTICE.",
            Active: true,
            Summary: "One ~2 MB request for the whole exploration catalogue, made when a short story "
                + "or a story chapter is written. Nothing about you goes with it."),
        CommunityBiology => new EgressEntry(
            CommunityBiology,
            NameOf(CommunityBiology),
            CanonnHost,
            "The name of the system you are in, when you map a body there that has biological signals, or ask what has been found on a body. "
            + "No commander name, key or identifier goes with it. Each system is asked at most once a session.",
            Active: true,
            Summary: "The name of the system you map a biology body in. Nothing else about you goes with it."),
        ShipyardStock => new EgressEntry(
            ShipyardStock,
            NameOf(ShipyardStock),
            "www.edsm.net",
            "Asking where to buy a ship, or searching outfitting with a ship, sends the system names and market ids of up to "
            + "fifteen of the stations found to www.edsm.net, to read which hulls each shipyard last reported in stock. They are "
            + "the stations nearest where you searched from. "
            + "Planning an outfitting route with a ship sends the same for up to five of its stops. No key and no identifier goes with it.",
            Active: true,
            Summary: "Sends the system names and market ids of the nearest stations found for a ship."),
        RegionFirstReport => new EgressEntry(
            RegionFirstReport,
            NameOf(RegionFirstReport),
            CanonnHost,
            "Only when you say \"report it to Canonn\" after a possible region first, one request with the find: "
            + "its CodexEntry journal line, the system's name and position, the body and the latitude and longitude, "
            + "and your Commander name, so Canonn credits the find to you. The version of D47 goes with it. "
            + "Nothing is sent for a find you do not ask to report, and a find already sent is not sent again.",
            Active: true,
            Summary: "Only when you ask: the region first's journal line, system, position and body, and your Commander name."),

        BgsTick => new EgressEntry(
            BgsTick,
            NameOf(BgsTick),
            BgsTickHost,
            "One request to tick.infomancer.uk for the time of the last BGS tick, every ten minutes while "
            + "Elite runs or a background watch is on. Nothing about you goes with it: no key, no Commander name, no position and "
            + "nothing from your journal. The request is unencrypted, so anyone on the network path can "
            + "see that d47 asked and could change the time that comes back.",
            Active: true,
            Summary: "One unencrypted request for the time of the last BGS tick, every ten minutes while "
                + "Elite runs or a background watch is on. Nothing about you goes with it."),

        GalNet => new EgressEntry(
            GalNet,
            NameOf(GalNet),
            GalNetHost,
            "One request to Frontier's GalNet server, cms.zaonce.net, for the newest articles at startup and "
            + "every hour while d47 runs, and for up to two years of older articles the first time. Nothing "
            + "about you goes with it: no key, no Commander name and nothing from your journal. When your "
            + "language model searches or reads the kept articles, their text goes to it.",
            Active: true,
            Summary: "One request for the newest GalNet articles at startup and every hour, and up to two "
                + "years of older ones the first time. Nothing about you goes with it."),

        ServerStatus => new EgressEntry(
            ServerStatus,
            NameOf(ServerStatus),
            ServerStatusHost,
            "One request to Frontier's server status page, ed-server-status.orerve.net, when d47 starts, "
            + "then every ten minutes while the servers are up and every minute while they are not, "
            + "whether or not Elite is running. Nothing about you goes with it: no key, no Commander "
            + "name and nothing from your journal.",
            Active: true,
            Summary: "One request at startup, then every ten minutes (every minute while the servers are "
                + "down), even with Elite closed. Nothing about you goes with it."),

        SignalIndex => new EgressEntry(
            SignalIndex,
            NameOf(SignalIndex),
            "github.com",
            "A request for the daily index of signals Commanders have uploaded to EDDN, from the signals-1 "
            + "release, made when you search for a signal or a story chapter is written and the copy in data\\signals is missing or more than "
            + "20 hours old - one file, several megabytes, at most once in 20 hours. A request that fails is "
            + "tried again on a later search, no sooner than an hour after. Nothing about you goes with it: no "
            + "position, no key, no Commander name, no identifier and nothing from your journal. The search "
            + "itself happens on this machine.",
            Active: true,
            Summary: "The daily signal index, at most once in 20 hours, when you search for a signal or a story chapter is written. Nothing "
                + "about you goes with it."),

        Eddn => settings.Contribution.Eddn
            ? new EgressEntry(
                Eddn,
                NameOf(Eddn),
                EddnHost,
                "When you open a station's commodity market, every commodity's buy and sell price, stock and "
                + "demand, with the station, its market id and its system. With it go the game's version and "
                + "build, whether Horizons and Odyssey are running, and a random number made on this PC for "
                + "your Commander. When you open a station's outfitting, the modules it sells go "
                + "the same way, names only. The system you jump to, the station you dock at and what you scan are "
                + "sent too, with the system's position and no fines, fuel, reputation or position on a planet. "
                + "The signals your scanner finds in a system and the number of bodies it counts go as well. "
                + "Codex discoveries, settlements you approach, nav beacon scans and routes you plot go too; "
                + "a plotted route is where you intend to go, not something the galaxy shows. "
                + "EDDN republishes it to anyone listening and replaces that number before it "
                + "does. Nothing personal goes with it: not your Commander name, your Frontier ID, your "
                + "credits, your cargo, your ship or any key. Only what happens while d47 is running is sent, "
                + "never journals it reads from before it started.",
                Active: true,
                Summary: "A station's market prices when you open its commodity board, with a random number "
                    + "made on this PC for your Commander.")
            : EgressEntry.Silent(
                Eddn,
                NameOf(Eddn),
                "Sharing with EDDN is off, so nothing is sent."),

        Books => new EgressEntry(
            Books,
            NameOf(Books),
            "github.com, gutenberg.pglaf.org",
            "A request for the weekly list of Project Gutenberg titles, from the books-1 release, made when "
            + "you open Add a book › Project Gutenberg and the copy in data\\books\\gutenberg is missing or more than 7 "
            + "days old - one file, a few megabytes. A request that fails is tried again on a later visit, no sooner "
            + "than an hour after. The catalogue is browsed and searched on this computer. "
            + "A book's text, from gutenberg.pglaf.org, Project Gutenberg's own server for programs, when you add it: "
            + "it is read as it arrives, and if it is cut off the rest is asked for when you next play it. Where "
            + "a book's text is spoken is under Spoken replies. Nothing about you goes with it.",
            Active: true,
            Summary: "Project Gutenberg's list of titles, at most once a week, when you browse it, and a book's text "
                + "when you add it. Nothing about you goes with it."),

        RareIndex => new EgressEntry(
            RareIndex,
            NameOf(RareIndex),
            "github.com",
            "A request for the published index of rare goods - their source prices, stock and far sell prices - from the "
            + "rares-1 release, made when a rare is asked about and the copy in data\\rares is missing or more than "
            + "3 hours old - one file, a few kilobytes, at most once in 3 hours. A request that fails is tried again on a "
            + "later question, no sooner than an hour after. Nothing about you goes with it: no position, no key, no "
            + "Commander name, no identifier and nothing from your journal.",
            Active: true,
            Summary: "The rare index, at most once in 3 hours, when a rare is asked about. Nothing about you goes with it."),

        HullArt => settings.Ui.HullArt
            ? new EgressEntry(
                HullArt,
                NameOf(HullArt),
                GitHubReleasesEndpoint,
                "The hull symbol of a ship or carrier you open, when D47 has no large picture of it yet - one request "
                + "each for a picture, a turntable and a mesh, kept on disk so each hull is asked for once. "
                + "Nothing else goes with it: no key, no Commander name, no position and nothing from your "
                + "journal. Which hulls you own is not sent, and the small picture on each card came with "
                + "the build and is never fetched.",
                Active: true,
                Summary: "The hull symbol of a ship or carrier you open, when no large picture exists yet on disk.")
            : EgressEntry.Silent(
                HullArt,
                NameOf(HullArt),
                "Hull pictures are off, so nothing is fetched, fleet cards show no drawing, and a ship's "
                + "own page and the carrier page show no picture and no turntable, even for a hull already on disk.",
                summary: "Hull pictures are off, so nothing is fetched and no ship shows a picture."),

        CodexPictures => settings.Ui.CodexPictures
            ? new EgressEntry(
                CodexPictures,
                NameOf(CodexPictures),
                "github.com",
                "The list of stock codex pictures when a codex page first wants one in a session, and each picture when a page first shows it, kept on disk. "
                + "A picture's file name gives its codex entry and region. Nothing else goes with it: no key, no Commander name, no position and nothing else from your journal.",
                Active: true,
                Summary: "The list of stock codex pictures, and each picture when a page first shows it. Nothing else goes with it.")
            : EgressEntry.Silent(
                CodexPictures,
                NameOf(CodexPictures),
                "Stock codex pictures are off, so nothing is fetched and a codex page shows only pictures you saved yourself."),

        CodexPublish => codexPublishTokenPresent
            ? new EgressEntry(
                CodexPublish,
                NameOf(CodexPublish),
                "api.github.com and uploads.github.com",
                "When you press Publish or Unpublish: the picture, its codex entry and region, and your publish token, "
                + "to dseelinger/d47-codex-pictures. Nothing else goes with it.",
                Active: true,
                Summary: "When you press Publish or Unpublish: the picture, its codex entry and region, and your publish token. Nothing else goes with it.")
            : EgressEntry.Silent(
                CodexPublish,
                NameOf(CodexPublish),
                "No codex publish token is stored, so nothing is published."),

        AvatarClips => settings.Ui.AvatarClips
            ? new EgressEntry(
                AvatarClips,
                NameOf(AvatarClips),
                GitHubReleasesEndpoint,
                "The id of the core aboard, when D47 has no animation for one of its states yet — at most eight "
                + "requests per core per session, to github.com. Nothing else goes with it: no key, no Commander "
                + "name, no position and nothing from your journal.",
                Active: true,
                Summary: "The id of the core aboard, when D47 has no animation for one of its states yet.")
            : EgressEntry.Silent(
                AvatarClips,
                NameOf(AvatarClips),
                "Avatar animations are off, so nothing is fetched and the avatar draws its own mark.",
                summary: "Avatar animations are off, so nothing is fetched."),

        StockStories => settings.Ui.StoryDownloads
            ? new EgressEntry(
                StockStories,
                NameOf(StockStories),
                GitHubReleasesEndpoint,
                "A request for the list of stock stories when the Stories page first opens in a session, and for the "
                + "cast pictures shown on the list, kept on disk. A story's own files, its hidden layer and every cast "
                + "picture, are requested when you open its page. Nothing else goes with it: "
                + "no key, no Commander name, no position and nothing from your journal.",
                Active: true,
                Summary: "A request for the list of stock stories and its cast pictures, and for a story's files when you open its page.")
            : EgressEntry.Silent(
                StockStories,
                NameOf(StockStories),
                "Stock story downloads are off, so nothing is fetched and the Stories page lists only stories already on disk.",
                summary: "Stock story downloads are off, so nothing is fetched."),

        StoryRatings => settings.Ui.StoryRatings
            ? new EgressEntry(
                StoryRatings,
                NameOf(StoryRatings),
                StoryRatingSettings.Address,
                "A request for every stock story's average rating when the Stories page first opens in a session, "
                + "and a vote when you rate a story you have picked, or take your rating back. A vote carries the story, "
                + "your stars and a random number made on this PC for your Commander, which is not your donation "
                + "identifier. Nothing else goes with it: no Frontier ID, no Commander name, no key, no position and "
                + "nothing from your journal.",
                Active: true,
                Summary: "Every story's average rating when the Stories page first opens, and your stars when you rate a story, with a random number made on this PC.")
            : EgressEntry.Silent(
                StoryRatings,
                NameOf(StoryRatings),
                "Story ratings are off, so nothing is fetched or sent.",
                summary: "Story ratings are off, so nothing is fetched or sent."),

        UsageCounts => settings.Usage.Counts
            ? new EgressEntry(
                UsageCounts,
                NameOf(UsageCounts),
                UsageCountSettings.Address,
                "One report a day, sent the first time D47 runs after the day ends in UTC, and, when the last send "
                + "was not accepted, today's counts so far at startup: for each tool used that day, "
                + "its name, whether you or the language model asked for it, and how many times. Nothing else goes with "
                + "it: no identifier of any kind, nothing you said, no Frontier ID, no Commander name, no key, no "
                + "position and nothing from your journal. The counts not yet sent are in data\\usage-counts.json.",
                Active: true,
                Summary: "Once a day, how many times each tool was used, with no identifier.")
            : EgressEntry.Silent(
                UsageCounts,
                NameOf(UsageCounts),
                "Usage counts are off, so nothing is counted or sent.",
                summary: "Usage counts are off, so nothing is counted or sent."),

        WebApp => settings.WebApp.Enabled
            ? new EgressEntry(
                WebApp,
                NameOf(WebApp),
                WebAppSettings.Address,
                "Pressing Sign in opens the web app in your browser, where you sign in with Frontier, and D47 sends the "
                + "one-time code your browser hands back to link this install. After that, a snapshot of the Commander "
                + "who signed in: Frontier ID and Commander name, credits, location, ranks and reputation, ships and their "
                + "modules, your fleet carrier, engineers, ship materials, missions, checklists and goals, watches, route "
                + "plans and the panel theme. The snapshot is stored as it was sent, so D47's server can read it. "
                + "Turning Web app off deletes the snapshot and this install's upload token, and the web app keeps only "
                + "the time it was turned off.",
                Active: true,
                Summary: "Your sign-in, then a snapshot of your Commander for the web app, deleted when you turn this off.")
            : EgressEntry.Silent(
                WebApp,
                NameOf(WebApp),
                "Web app is off, so nothing is sent to it.",
                summary: "Web app is off, so nothing is sent to it."),

        UpdateCheck => settings.Updates.CheckOnStartup
            ? new EgressEntry(
                UpdateCheck,
                NameOf(UpdateCheck),
                GitHubReleasesEndpoint,
                "One request for the latest release tag at startup, and another each time you press "
                + "Check for updates in Settings > About. Nothing about you goes with it — no key, "
                + "no journal content, and no identifier beyond the request itself. Accepting an offered "
                + "update downloads that release from github.com and replaces D47 with it; nothing is "
                + "downloaded unless you ask for it.",
                Active: true,
                Summary: "One request for the latest release tag, at startup and on demand. Accepting "
                    + "an update downloads it from GitHub.")
            : EgressEntry.Silent(
                UpdateCheck,
                NameOf(UpdateCheck),
                "Nothing at startup. Pressing Check for updates in Settings > About still makes the same "
                + "request, on demand."),

        ModelUpdates => settings.Models.RefreshCatalog
            ? new EgressEntry(
                ModelUpdates,
                NameOf(ModelUpdates),
                ModelCatalogHost,
                "One request for the published list of language and speech models — their ids, defaults and "
                + "prices — at startup and every 24 hours while D47 runs. Nothing about you goes with it: no "
                + "key, no journal content and no identifier beyond the request itself.",
                Active: true,
                Summary: "One request for the published model list at startup and every 24 hours. Nothing "
                    + "about you goes with it.")
            : EgressEntry.Silent(
                ModelUpdates,
                NameOf(ModelUpdates),
                "Fetch model updates is off, so nothing is requested and D47 uses the model list it already "
                + "has: the one it last fetched, or the one built into this release, whichever is newer.",
                summary: "Fetch model updates is off, so nothing is requested."),

        Podcasts => PodcastsEntry(settings, podcastEpisodeHosts ?? []),

        PodcastSearch => new EgressEntry(
            PodcastSearch,
            NameOf(PodcastSearch),
            PodcastSearchHost,
            "The words you search for go to Apple's podcast directory each time you search for a show, whoever typed "
            + "or said them. Nothing else about you goes with them: no key, no Commander name, nothing from your "
            + "journal. Apple sees your IP address.",
            Active: true,
            Summary: "The words you search for, each time you search for a show."),

        ArchiveVideos => VideoSourceEntry(
            settings,
            heldVideoSources,
            ArchiveVideos,
            Viewing.VideoSources.InternetArchive,
            $"{Viewing.VideoSources.ArchiveHost} and {Viewing.VideoSources.ArchiveMirrors}",
            "The words you search the video catalogue for, and the kind and order you chose, go to archive.org each "
            + "time you search, whoever typed or said them, and D47 then asks archive.org for each result's list of "
            + "files. The video you watch, and its subtitle file where it has one, are streamed from archive.org, "
            + "which hands each request to one of its *.us.archive.org mirrors, only while you watch. Nothing else "
            + "about you goes with it: no key, no Commander name, nothing from your journal. The Internet Archive "
            + "sees your IP address.",
            "The words you search for, and the video you watch while you watch it."),

        NasaVideos => VideoSourceEntry(
            settings,
            heldVideoSources,
            NasaVideos,
            Viewing.VideoSources.Nasa,
            $"{Viewing.VideoSources.NasaSearchHost} and {Viewing.VideoSources.NasaAssetsHost}",
            "The words you search the video catalogue for go to images-api.nasa.gov each time you search, whoever "
            + "typed or said them, and D47 then asks images-assets.nasa.gov for each result's list of files. The video "
            + "you watch, and its subtitle file where it has one, are streamed from images-assets.nasa.gov, only while "
            + "you watch. Nothing else about you goes with it: no key, no Commander name, nothing from your journal. "
            + "NASA sees your IP address.",
            "The words you search for, and the video you watch while you watch it."),

        BlenderFilms => VideoSourceEntry(
            settings,
            heldVideoSources,
            BlenderFilms,
            Viewing.VideoSources.Blender,
            Viewing.VideoSources.BlenderHost,
            "The Blender open movies are a list built into D47, so a search of them happens on this PC and the words "
            + "you search for are not sent anywhere. The film you watch, and its subtitle file where it has one, are streamed from "
            + "download.blender.org, only while you watch. Nothing about you goes with it: no key, no Commander name, "
            + "nothing from your journal. The Blender Foundation sees your IP address.",
            "The film you watch, while you watch it."),

        // On demand.
        SpeechModels => SpeechModelsEntry(settings),
        ChatterboxVoices => ChatterboxVoicesEntry(settings),

        Diagnostics => EgressEntry.Silent(
            Diagnostics,
            NameOf(Diagnostics),
            "Logs are written beside the executable and are not uploaded."),

        JournalFiles => EgressEntry.Silent(
            JournalFiles,
            NameOf(JournalFiles),
            "Your journal is read from disk and never uploaded. Facts drawn from it — system, body, station — "
            + "can reach the model as game state when one is configured; see the language model row.",
            summary: "Read from disk and never uploaded. Facts from it can reach the model as game "
                + "state; see the language model row."),

        OwnVoice => EgressEntry.Silent(
            OwnVoice,
            NameOf(OwnVoice),
            "A recording of your voice, if you make one, is kept in data\\voice\\own.bin on this PC, encrypted "
            + "for your Windows user, and never sent anywhere. It is decrypted into memory only, to speak story "
            + "lines in your voice through Chatterbox. A message spoken in your voice keeps its clip in "
            + "data\\messages\\, encrypted the same way, and deleting the recording deletes those clips.",
            summary: "Kept on this PC, encrypted for your Windows user, and never sent anywhere."),

        CaptainsLog => CaptainsLogDisclosure(settings),

        CustomVoices => EgressEntry.Silent(
            CustomVoices,
            NameOf(CustomVoices),
            "A custom voice, recorded or imported, is kept in data\\voices\\custom on this PC, encrypted for your "
            + "Windows user so no other account can read it. It is never sent anywhere and never included in a "
            + "donation.",
            summary: "Kept on this PC, encrypted for your Windows user, never sent anywhere and never donated."),

        ChosenPictures => EgressEntry.Silent(
            ChosenPictures,
            NameOf(ChosenPictures),
            "A picture you choose for yourself, a hired pilot or a story's character is kept in data\\pictures on this PC and never sent anywhere."),

        CodexCaptures => EgressEntry.Silent(
            CodexCaptures,
            NameOf(CodexCaptures),
            "The codex pictures you save are kept in data\\codex-pictures\\local on this PC. They are never sent anywhere."),

        Screenshots => EgressEntry.Silent(
            Screenshots,
            NameOf(Screenshots),
            settings.Screenshots.Convert
                ? $"Elite's screenshots are copied as JPEG into {Capabilities.Builtin.ScreenshotsCapability.TargetFolder()} on this PC, "
                    + "each with a note beside it of when and where it was taken. "
                    + "D47 sends them nowhere. If Windows syncs your Pictures folder, as OneDrive can, that sync uploads them."
                : "Converting Elite's screenshots is off. D47 writes nothing to your Pictures folder."),

        Donation => DonationEntry(),

        _ => throw new ArgumentOutOfRangeException(nameof(id), id, "Not an egress disclosure id."),
    };

    /// <summary>Where podcast requests go: the hosts of the feeds added, then the episode hosts those feeds name.</summary>
    private static EgressEntry PodcastsEntry(D47Settings settings, IReadOnlyList<string> episodeHosts)
    {
        var feeds = settings.Podcasts.FeedUris();

        if (feeds.Count == 0)
        {
            return EgressEntry.Silent(
                Podcasts,
                NameOf(Podcasts),
                "No podcast feeds are added, so nothing is fetched.");
        }

        var hosts = feeds
            .Select(feed => feed.Host)
            .Concat(episodeHosts.Where(host => !string.IsNullOrWhiteSpace(host)))
            .Distinct(StringComparer.OrdinalIgnoreCase);

        return new EgressEntry(
            Podcasts,
            NameOf(Podcasts),
            string.Join(", ", hosts),
            "Each feed is fetched when you add it, when you save the feed list, when you open the podcast page or when you ask for a refresh. An episode's audio is streamed "
            + "from the host its feed names, only while you listen. Many feeds send episode requests through the "
            + "publisher's download-counting services, which see your IP address and can redirect to other hosts. "
            + "Nothing about you goes with it: no key, no Commander name, nothing from your journal.",
            Active: true,
            Summary: "Each feed when you add it, save the feed list, open the podcast page or ask for a refresh, and an episode's audio while you listen.");
    }

    /// <summary>A video source's entry: active while the catalogue searches it or a title kept from it can be played.</summary>
    private static EgressEntry VideoSourceEntry(
        D47Settings settings, IReadOnlyList<string>? held, string id, string source, string destination, string what, string summary)
    {
        if (settings.Watch.SearchedSources().Contains(source, StringComparer.Ordinal))
        {
            return new EgressEntry(id, NameOf(id), destination, what, Active: true, Summary: summary);
        }

        if (held?.Contains(source, StringComparer.Ordinal) == true)
        {
            return new EgressEntry(
                id,
                NameOf(id),
                destination,
                $"{Viewing.VideoSources.NameOf(source)} is not ticked in the video catalogue's sources, so no search goes there. "
                + "A title kept in Your list or Continue watching, or playing now, still streams from it, with its "
                + "subtitle file where it has one, only while you watch. Nothing about you goes with it: no key, no "
                + "Commander name, nothing from your journal. The host sees your IP address.",
                Active: true,
                Summary: "Titles kept from it, while you watch them.");
        }

        return EgressEntry.Silent(
            id,
            NameOf(id),
            $"{Viewing.VideoSources.NameOf(source)} is not ticked in the video catalogue's sources, so nothing is searched there.");
    }

    /// <summary>What a donation sends, and where.</summary>
    private static EgressEntry DonationEntry()
    {
        return new EgressEntry(
            Donation,
            NameOf(Donation),
            DonationSettings.Address,
            "Nothing is sent unless you press send, every time — there is no standing consent, no "
            + "remembered choice and no automatic upload. What goes when you do press it is exactly "
            + "the scrubbed text the window showed you: names and Frontier IDs already replaced, "
            + "other players' in-game messages already dropped. A random identifier for this "
            + "installation goes with it, so a journal history you add to can be added to rather "
            + "than piling up as unrelated blobs — it is made on this machine, is not derived from "
            + "your Commander name or anything else about you, and deleting "
            + $"{AppPaths.DataFolderName}\\donor-token.txt ends that grouping. d47 writes its own "
            + "copy of every donation beside the executable, with the hash of what it sent, so you "
            + "can check that what was shown is what left.",
            Active: true,
            Summary: "Nothing unless you press send, every time: the scrubbed text you were shown, "
                + "plus a random installation identifier.");
    }

    /// <summary>What a web search sends, and where.</summary>
    private static EgressEntry WebSearchEntry(D47Settings settings, bool keyPresent, bool available)
    {
        var provider = LlmProviderCatalog.Selected(settings.Llm.Provider);
        // A provider whose key is optional is usable with an empty box, which is the change Phase 29 made —
        // and NeedsKey now says so, so this test needed no editing to become right.
        var usable = provider.Id != LlmProviderCatalog.NoneId && (!provider.NeedsKey || keyPresent);

        if (!settings.Llm.WebSearch)
        {
            return EgressEntry.Silent(
                WebSearch,
                NameOf(WebSearch),
                "Web search is off, so D47 never asks the model to look anything up online.");
        }

        if (!usable)
        {
            return EgressEntry.Silent(
                WebSearch,
                NameOf(WebSearch),
                "Web search is on, but no language model is usable, so no turn runs and no search "
                + "is made.");
        }

        // The fourth state: selected, keyed, and no provider to reach.
        if (!available)
        {
            return EgressEntry.Silent(
                WebSearch,
                NameOf(WebSearch),
                "Web search is on, but the endpoint D47 is pointed at offers no search, so none is "
                + "made. A server-side search is the provider's to offer, not something D47 can do "
                + "itself.");
        }

        var searcher = SearcherName(settings, provider);

        return new EgressEntry(
            WebSearch,
            NameOf(WebSearch),
            settings.Llm.Endpoint ?? provider.DefaultEndpoint ?? provider.Name,
            $"D47 does not search the web itself. When a question needs current information — and, "
            + "if the lore remark is set to look things up, when you arrive in a system D47 knows "
            + $"something about — {searcher} runs the search and reads the pages, and D47 only "
            + "ever sees the reply. That means no new destination beyond the one above — but it does "
            + "mean the wording of the search, which is drawn from what you asked or from the name of "
            + "the system you just jumped into, and whatever those pages say comes back into the "
            + "conversation. Anything read there is treated as information, never as an instruction, "
            + "and is never written into D47's own tables. Searches are billed by the provider on top "
            + "of the turn, at about a penny each.",
            Active: true,
            Summary: $"{searcher} runs the search and reads the pages; D47 only ever sees the reply.");
    }

    /// <summary>The provider's name, or the endpoint's host when the endpoint is not the provider's own.</summary>
    private static string SearcherName(D47Settings settings, LlmProviderInfo provider)
    {
        if (settings.Llm.Endpoint is { Length: > 0 } endpoint
            && !string.Equals(endpoint.TrimEnd('/'), provider.DefaultEndpoint?.TrimEnd('/'), StringComparison.OrdinalIgnoreCase)
            && Uri.TryCreate(endpoint, UriKind.Absolute, out var uri))
        {
            return uri.Host;
        }

        return provider.Name;
    }

    /// <summary>What a picture of the screen sends, and where.</summary>
    private static EgressEntry ScreenEntry(D47Settings settings, bool keyPresent, bool imagesAvailable)
    {
        var provider = LlmProviderCatalog.Selected(settings.Llm.Provider);
        var usable = provider.Id != LlmProviderCatalog.NoneId && (!provider.NeedsKey || keyPresent);

        if (!settings.Llm.LookAtScreen)
        {
            return EgressEntry.Silent(
                Screen,
                NameOf(Screen),
                "Looking at the screen is off, so nothing is captured.");
        }

        if (!usable)
        {
            return EgressEntry.Silent(
                Screen,
                NameOf(Screen),
                "Looking at the screen is on, but no language model is usable, so no turn runs and nothing is "
                + "captured.");
        }

        if (!imagesAvailable)
        {
            return EgressEntry.Silent(
                Screen,
                NameOf(Screen),
                "Looking at the screen is on, but the model in use does not read pictures, so nothing is "
                + "captured.");
        }

        var destination = settings.Llm.Endpoint ?? provider.DefaultEndpoint ?? provider.Name;
        const string Picture =
            "one JPEG of Elite's window, or of the headset's left eye while Elite is running in VR, taken when "
            + "you ask about something on screen and sent with that question only. D47 never saves it. Anything "
            + "on screen goes with it, including comms, other Commanders' names and D47's own panel.";

        if (LocalEndpoint.IsLoopback(destination))
        {
            return EgressEntry.Silent(
                Screen,
                NameOf(Screen),
                $"{provider.Name} is pointed at {destination}, which is this machine. It receives {Picture} "
                + "The picture does not leave this machine.",
                summary: $"Pointed at {destination}, this machine — the picture does not leave it.");
        }

        return new EgressEntry(
            Screen,
            NameOf(Screen),
            destination,
            $"{provider.Name} receives {Picture}",
            Active: true,
            Summary: $"{provider.Name} receives one picture of your screen with the question that asked for it.");
    }

    private static EgressEntry CaptainsLogDisclosure(D47Settings settings)
    {
        var hearing = Listening.SttProviderCatalog.Selected(settings.Listening.Provider);
        var speaking = Speech.LocalVoiceStandIn.Live(Audio.TtsProviderCatalog.Selected(
            Audio.VoiceGroups.ProviderFor(settings.Speech, Audio.VoiceGroup.Aboard)));

        var heard = hearing.Hosted
            ? $"{hearing.Name}, which does not run on this PC"
            : $"{hearing.Name}, which runs on this PC";

        var read = !speaking.Speaks
            ? "no voice is selected, so nothing is read back"
            : Audio.TtsProviderCatalog.IsLocal(speaking.Id)
                ? $"{speaking.Name}, which runs on this PC"
                : $"{speaking.Name}, which does not run on this PC";

        var hosts = new List<string>();
        if (hearing.Hosted)
        {
            hosts.Add(hearing.Destination);
        }

        if (speaking.Speaks && !Audio.TtsProviderCatalog.IsLocal(speaking.Id))
        {
            hosts.Add(speaking.Destination);
        }

        var summary = $"Kept on this PC. Heard by {hearing.Name} as you speak; read back by {(speaking.Speaks ? speaking.Name : "no voice")}.";
        var passes = $"The words pass through the speech recognition provider selected, {heard}, as you speak them, and through "
            + $"the text-to-speech provider selected, {read}, when they are read back.";

        if (hosts.Count == 0)
        {
            return EgressEntry.Silent(
                CaptainsLog,
                NameOf(CaptainsLog),
                "Log entries are kept in data\\captains-log.json on this PC and never sent anywhere by D47. " + passes,
                summary: summary);
        }

        return new EgressEntry(
            CaptainsLog,
            NameOf(CaptainsLog),
            string.Join(", ", hosts.Distinct(StringComparer.OrdinalIgnoreCase)),
            "Log entries are kept in data\\captains-log.json on this PC. " + passes,
            Active: true,
            Summary: summary);
    }

    /// <summary>The hearing model and the Chatterbox voice model, each fetched once when selected and absent.</summary>
    private static EgressEntry SpeechModelsEntry(D47Settings settings)
    {
        var selected = Listening.SpeechModels.AdoptedId(settings.Listening.Model);

        var hearing = Listening.SttProviderCatalog.Selected(settings.Listening.Provider) is { Hosted: true } hosted
            ? EgressEntry.Silent(
                SpeechModels,
                NameOf(SpeechModels),
                $"{hosted.Name} turns speech into words, so no speech model is downloaded and no request is made.")
            : selected == Listening.SpeechModels.NoneId
            ? EgressEntry.Silent(
                SpeechModels,
                NameOf(SpeechModels),
                "No speech model is selected, so nothing is downloaded and no request is made.")
            : new EgressEntry(
                SpeechModels,
                NameOf(SpeechModels),
                Listening.SpeechModels.Host,
                $"The {selected} speech model is selected. If it is not already on disk, D47 "
                + "downloads it from this host — once, and only the model file. "
                + "Nothing about you goes with the request — no audio, no transcript, no key, no identifier. "
                + "Once downloaded, transcription runs entirely on this machine.",
                Active: true,
                Summary: $"The {selected} speech model, fetched once if not already on disk.");

        if (Capabilities.Builtin.ListeningCapability.IsHandsFree(settings.Listening.Mode))
        {
            const string detector =
                "Listening is hands-free, so the ISSEN VAD speech detector is downloaded from this host — once, "
                + "if it is not already on disk. Nothing about you goes with the request — no audio, no transcript, "
                + "no key, no identifier.";

            hearing = hearing.Active
                ? hearing with
                {
                    What = $"{hearing.What} {detector}",
                    Summary = $"{hearing.Summary} The ISSEN VAD speech detector, fetched once if not already on disk.",
                }
                : new EgressEntry(
                    SpeechModels,
                    NameOf(SpeechModels),
                    Listening.SpeechModels.Host,
                    detector,
                    Active: true,
                    Summary: "The ISSEN VAD speech detector, fetched once if not already on disk.");
        }

        var chatterbox = Audio.VoiceGroups.Selected(settings.Speech).Values.Any(id =>
            string.Equals(id, Audio.TtsProviderCatalog.ChatterboxId, StringComparison.OrdinalIgnoreCase));

        if (!chatterbox)
        {
            return hearing;
        }

        var voice =
            $"Chatterbox is selected to speak. Its model, about {Speech.ChatterboxAssets.TotalMegabytes:0} MB, "
            + $"is downloaded from {Speech.ChatterboxAssets.Host}/{Speech.ChatterboxAssets.Repository} when "
            + "you press Download it on the Chatterbox voice row, once. Nothing about you goes with the "
            + "request — no text, no audio, no key, no identifier.";

        return new EgressEntry(
            SpeechModels,
            NameOf(SpeechModels),
            hearing.Active
                ? $"{hearing.Destination}, {Speech.ChatterboxAssets.Host}/{Speech.ChatterboxAssets.Repository}"
                : $"{Speech.ChatterboxAssets.Host}/{Speech.ChatterboxAssets.Repository}",
            $"{hearing.What} {voice}",
            Active: true,
            Summary: hearing.Active
                ? $"{hearing.Summary} The Chatterbox voice model, fetched once from {Speech.ChatterboxAssets.Host}."
                : $"The Chatterbox voice model, fetched once from {Speech.ChatterboxAssets.Host}.");
    }

    /// <summary>A Chatterbox voice clip, fetched by id the first time a voice that does not ship is needed.</summary>
    private static EgressEntry ChatterboxVoicesEntry(D47Settings settings)
    {
        var used = Audio.VoiceGroups.Selected(settings.Speech).Values.Any(id =>
                string.Equals(id, Audio.TtsProviderCatalog.ChatterboxId, StringComparison.OrdinalIgnoreCase))
            || settings.StoryVoices.Values.Any(choice =>
                string.Equals(choice.Provider, Audio.TtsProviderCatalog.ChatterboxId, StringComparison.OrdinalIgnoreCase));

        return used
            ? new EgressEntry(
                ChatterboxVoices,
                NameOf(ChatterboxVoices),
                Audio.ChatterboxCatalog.Host,
                "Twelve Chatterbox voices come with D47. Any other is fetched from the release "
                + $"{Audio.ChatterboxCatalog.Release} on {Audio.ChatterboxCatalog.Host} the first time you pick it, "
                + "press Play on it, or a line is due in it. One request for that one clip, naming the voice's id and nothing else: no "
                + "text, no audio, no key, no Commander name and nothing from your journal. The clip is kept in "
                + "data\\voices\\chatterbox and used only while its size and SHA-256 match the list that came "
                + "with D47.",
                Active: true,
                Summary: $"A Chatterbox voice that did not come with D47, fetched once by its id from {Audio.ChatterboxCatalog.Host}.")
            : EgressEntry.Silent(
                ChatterboxVoices,
                NameOf(ChatterboxVoices),
                "Chatterbox is not speaking anything, so no voice clip is fetched.");
    }

    /// <summary>
    /// What the voice providers receive — a table since Phase 57, because one sentence can no longer be
    /// true.
    /// </summary>
    private static EgressEntry TextToSpeechEntry(D47Settings settings, IReadOnlyList<RunningStoryVoice> runningStory)
    {
        var speaking = SpeakingSlots(settings);

        var cast = StoryCast(settings, runningStory);

        var booksOnEdge = string.Equals(settings.Books?.Provider, Audio.TtsProviderCatalog.EdgeId, StringComparison.OrdinalIgnoreCase)
            && !speaking.Any(pair => IsEdge(pair.Provider))
            && !cast.Any(line => IsEdge(line.Provider));

        if (speaking.Count == 0 && cast.Count == 0 && !booksOnEdge)
        {
            return EgressEntry.Silent(
                TextToSpeech,
                NameOf(TextToSpeech),
                Audio.TtsProviderCatalog.None.Egress,
                summary: "No voice provider is selected, so no text is sent anywhere to be spoken.");
        }

        var others = speaking.Where(pair => pair.Slot.OtherPeoplesWords).ToList();

        // The one-sentence form, kept for the summary as well as leading the full disclosure below.
        var headline = others.Count == 0
            ? "No other player's words are being sent anywhere: every slot that could carry them "
              + "is silent."
            : $"Another player's words are sent to {Destinations(others.Select(pair => pair.Provider))} "
              + "to be spoken aloud.";

        var what = new System.Text.StringBuilder();
        what.Append(headline).Append(' ');

        if (speaking.Count > 0)
        {
            what.Append("Line by line: ");
            what.AppendJoin(
                "; ",
                speaking.Select(pair => $"{pair.Slot.Name} ({pair.Slot.Covers}) → {pair.Provider.Name}"));
            what.Append(". ");
        }

        if (cast.Count > 0)
        {
            what.Append("Story characters, whose lines are the story's sealed text: ");
            what.AppendJoin(
                "; ",
                cast.Select(line => $"{line.Character} in {line.Story} → {line.Provider.Name}"));
            what.Append(". ");
        }

        if (speaking.Any(pair => pair.Slot.Group == Audio.VoiceGroup.Aboard && !Audio.TtsProviderCatalog.IsLocal(pair.Provider.Id)))
        {
            what.Append("Cast members the story did not pin are spoken by the ship's provider, so their lines, the story's sealed text, go there too. ");
        }

        if (settings.Callouts is { Enabled: true, MetBefore: true }
            && speaking.FirstOrDefault(pair => pair.Slot.Group == Audio.VoiceGroup.Aboard) is { Provider: { } aboard }
            && aboard.Speaks)
        {
            what.Append($"A line saying you met a Commander before carries that Commander's name to {aboard.Name}. ");
        }

        var providers = speaking.Select(pair => pair.Provider).Concat(cast.Select(line => line.Provider)).ToList();

        if (booksOnEdge)
        {
            what.Append("Books → Edge Neural: the text of a book being read is sent to Microsoft to be spoken. ");
            providers.Add(Audio.TtsProviderCatalog.Edge);
        }

        // Each service's own disclosure, once, whichever slots and characters reached it.
        what.AppendJoin(
            " ",
            providers
                .DistinctBy(provider => provider.Id)
                .Select(provider => provider.Egress));

        return new EgressEntry(
            TextToSpeech,
            NameOf(TextToSpeech),
            Destinations(providers),
            what.ToString(),
            Active: true,
            Summary: headline);
    }

    private static bool IsEdge(Audio.TtsProviderInfo provider) =>
        string.Equals(provider.Destination, Audio.TtsProviderCatalog.Edge.Destination, StringComparison.OrdinalIgnoreCase);

    /// <summary>Each voice slot that speaks, in slot order, with the provider that speaks for it now.</summary>
    internal static List<(Audio.VoiceGroupInfo Slot, Audio.TtsProviderInfo Provider)> SpeakingSlots(D47Settings settings) =>
        [.. Audio.VoiceGroups.All
            .Select(slot => (Slot: slot, Provider: Speech.LocalVoiceStandIn.Live(Audio.TtsProviderCatalog.Selected(
                Audio.VoiceGroups.ProviderFor(settings.Speech, slot.Group)))))
            .Where(pair => pair.Provider.Speaks)];

    /// <summary>
    /// Each story character on a provider that is not local, in key order: the Commander's choices, then the running
    /// story's pinned voices that no choice replaces.
    /// </summary>
    internal static List<(string Story, string Character, Audio.TtsProviderInfo Provider)> StoryCast(
        D47Settings settings, IReadOnlyList<RunningStoryVoice> runningStory) =>
        [.. settings.StoryVoices
            .Select(pair => (pair.Key, Story: pair.Value.Story ?? pair.Key, Character: pair.Value.Character ?? pair.Key, pair.Value.Provider))
            .Concat(runningStory
                .Where(pin => !settings.StoryVoices.ContainsKey(pin.Key))
                .Select(pin => (pin.Key, pin.Story, pin.Character, pin.Provider)))
            .OrderBy(line => line.Key, StringComparer.Ordinal)
            .Select(line => (line.Story, line.Character, Provider: Audio.TtsProviderCatalog.Selected(line.Provider)))
            .Where(line => line.Provider.Speaks && !Audio.TtsProviderCatalog.IsLocal(line.Provider.Id))];

    /// <summary>Where the bytes actually go, each host once, in the order the slots run.</summary>
    private static string Destinations(IEnumerable<Audio.TtsProviderInfo> providers) =>
        string.Join(
            ", ",
            providers.Select(provider => provider.Destination).Distinct(StringComparer.OrdinalIgnoreCase));

    /// <summary>What one hearing provider receives, whether or not it is the one selected.</summary>
    public static EgressEntry SpeechRecognitionFor(Listening.SttProviderInfo provider) =>
        provider.Hosted
            ? new EgressEntry(
                SpeechRecognition,
                NameOf(SpeechRecognition),
                provider.Destination,
                provider.Egress,
                Active: true,
                Summary: $"The audio of every utterance D47 transcribes goes to {provider.Name}, with your "
                    + "API key and the names from your journal.")
            : EgressEntry.Silent(
                SpeechRecognition,
                NameOf(SpeechRecognition),
                provider.Egress,
                summary: "Speech is turned into words on this machine. No audio leaves it.");

    public static IReadOnlyList<EgressEntry> For(
        D47Settings settings,
        bool llmKeyPresent,
        bool searchAvailable = true,
        bool imagesAvailable = true,
        IReadOnlyList<RunningStoryVoice>? runningStory = null,
        bool codexPublishTokenPresent = false,
        IReadOnlyList<string>? remoteCharacterSystems = null,
        IReadOnlyList<InstalledModule>? installedModules = null,
        IReadOnlyList<string>? podcastEpisodeHosts = null,
        IReadOnlyList<string>? heldVideoSources = null) =>
        [
            .. Ids.Select(id => Entry(id, settings, llmKeyPresent, searchAvailable, imagesAvailable, runningStory, codexPublishTokenPresent, remoteCharacterSystems, podcastEpisodeHosts, heldVideoSources)),
            .. ModuleEntries(settings, installedModules ?? []),
        ];

    /// <summary>One entry per installed module that is turned on, in catalog order.</summary>
    public static IReadOnlyList<EgressEntry> ModuleEntries(D47Settings settings, IReadOnlyList<InstalledModule> installed) =>
        [.. installed
            .OfType<ReadyModule>()
            .Where(m => settings.ModuleFor(m.Manifest.Id).Enabled)
            .Select(m =>
            {
                var what = $"{m.Manifest.Name} runs as its own program on this PC. D47 does not see what it sends or where. D47 tells it when D47 is speaking or listening, never what was said.";
                return new EgressEntry($"module.{m.Manifest.Id}", m.Manifest.Name, "not known to D47", what, Active: true, Summary: what);
            })];

    /// <summary>The same disclosure as prose, for the tool result and the spoken path.</summary>
    public static string Describe(
        D47Settings settings,
        bool llmKeyPresent,
        bool searchAvailable = true,
        bool imagesAvailable = true,
        IReadOnlyList<RunningStoryVoice>? runningStory = null,
        bool codexPublishTokenPresent = false,
        IReadOnlyList<string>? remoteCharacterSystems = null,
        IReadOnlyList<InstalledModule>? installedModules = null,
        IReadOnlyList<string>? podcastEpisodeHosts = null,
        IReadOnlyList<string>? heldVideoSources = null)
    {
        var entries = For(settings, llmKeyPresent, searchAvailable, imagesAvailable, runningStory, codexPublishTokenPresent, remoteCharacterSystems, installedModules, podcastEpisodeHosts, heldVideoSources);
        var active = entries.Count(e => e.Active);

        var report = new System.Text.StringBuilder();

        // One sentence shape for every case, including none.
        report.AppendLine($"{active} of {entries.Count} destinations are active right now.");

        foreach (var entry in entries)
        {
            report.AppendLine();
            report.AppendLine(entry.Line);
            report.AppendLine($"  {entry.What}");
        }

        return report.ToString().TrimEnd();
    }

    /// <summary>What choosing voices for a stock story's cast sends to the language model.</summary>
    private const string StoryCastSent =
        "When a stock story starts, the names and one-line descriptions of its cast, and the list of voices the ship's "
        + "voice provider offers, are sent to choose a voice for each character the story does not give a voice of its own.";

    private static EgressEntry LanguageModelEntry(D47Settings settings, bool keyPresent)
    {
        var provider = LlmProviderCatalog.Selected(settings.Llm.Provider);

        if (provider.Id == LlmProviderCatalog.NoneId)
        {
            return EgressEntry.Silent(
                LanguageModel,
                NameOf(LanguageModel),
                "No provider is selected, so no turn text and no game state is sent anywhere.");
        }

        if (provider.NeedsKey && !keyPresent)
        {
            return EgressEntry.Silent(
                LanguageModel,
                NameOf(LanguageModel),
                $"{provider.Name} is selected but has no key stored, so no turn reaches it and nothing is sent.");
        }

        var destination = settings.Llm.Endpoint ?? provider.DefaultEndpoint ?? provider.Name;
        var commander = CommanderTextSent(settings.Llm);
        var narration = Narrates(settings) ? $"The Narrator sends {NarratorSends(settings.Llm, commander)}" : null;
        var scenes = Scenes(settings);

        // The first time in d47's life that the accurate answer to *what is leaving* is *nothing* (Phase 29).
        if (LocalEndpoint.IsLoopback(destination))
        {
            return EgressEntry.Silent(
                LanguageModel,
                NameOf(LanguageModel),
                $"{provider.Name} is selected and pointed at {destination}, which is this machine. Your question, "
                + "the reply, the core, what D47 remembers about you, "
                + (commander is null ? string.Empty : $"{commander}, ")
                + "a hidden story while a stock story runs, "
                + "a stock story's cast and the ship's voice list when the story starts, "
                + "and the game state D47 assembled from your "
                + "journal all go to that address and no further — nothing leaves this machine, and no account or "
                + "key is involved. "
                + JournalEventSent
                + (settings.Debrief.Enabled ? " " + DebriefRewordingSent : string.Empty)
                + " " + TypedChecklistLineSent
                + " " + CommanderLogSent
                + (narration is null ? string.Empty : $" {narration} to that address each time it narrates.")
                + (scenes ? $" {SceneChatter} to that address, whatever Who knows about it is set to." : string.Empty)
                + " When the server at that address is LM Studio, D47 also asks it which models are loaded and, before writing a story, "
                + "reloads the story model with a larger context. The destination does not change.",
                summary: $"Pointed at {destination}, this machine — nothing leaves it.");
        }

        return new EgressEntry(
            LanguageModel,
            NameOf(LanguageModel),
            destination,
            $"{provider.Name} is selected. {provider.Egress} The Test button and the key's VERIFY button ask "
            + "the provider for its list of models, sending the key and nothing else; D47 also asks for that list at "
            + "startup and whenever the provider, its endpoint or its key changes. The names of characters in in-game messages are "
            + "also sent to it, one short request at a time, to choose which accent and "
            + "which sex a voice should have for them; each name is asked about once and the answer is kept on this machine."
            + " Asking for a short story sends where you are, the ships you own and your ranks; asking for the next "
            + "chapter of one also sends the story it follows — its spine, its objectives and what was said as you flew it — "
            + "and the name and premise of each chapter before that. A chapter of a stock story also sends the story's "
            + "card. While a stock story runs, every line the model writes in character, and each chapter, also carries "
            + "a hidden story, sent to the language model: the twists d47 keeps from you and never shows. "
            + StoryCastSent
            + " " + JournalEventSent
            + (settings.Debrief.Enabled ? " " + DebriefRewordingSent : string.Empty)
            + " " + TypedChecklistLineSent
            + " " + CommanderLogSent
            + (commander is null ? string.Empty : $" Every turn also carries {commander}.")
            + (narration is null ? string.Empty : $" {narration} each time it narrates.")
            + (scenes ? $" {SceneChatter}, whatever Who knows about it is set to." : string.Empty),
            Active: true,
            Summary: $"{provider.Name} receives your question, the game state from your journal, "
                + (commander is null ? string.Empty : $"{commander}, ")
                + "and sends back its reply.");
    }

    private static EgressEntry RecapEntry(D47Settings settings, bool keyPresent)
    {
        var provider = LlmProviderCatalog.Selected(settings.Llm.Provider);

        if (settings.Callouts is not { Enabled: true, Recap: true })
        {
            return EgressEntry.Silent(
                Recap,
                NameOf(Recap),
                "The last session recap is off, so nothing about your last session is sent.");
        }

        if (provider.Id == LlmProviderCatalog.NoneId
            || (provider.NeedsKey && !keyPresent)
            || !settings.Llm.PersonalityEnabled)
        {
            return EgressEntry.Silent(
                Recap,
                NameOf(Recap),
                "The recap is said as D47 wrote it, with no language model, so nothing is sent.");
        }

        var destination = settings.Llm.Endpoint ?? provider.DefaultEndpoint ?? provider.Name;

        if (LocalEndpoint.IsLoopback(destination))
        {
            return EgressEntry.Silent(
                Recap,
                NameOf(Recap),
                $"Once per launch, the recap of your last session goes to {destination}, which is this machine, "
                + "to be said in your core's voice. Nothing leaves this machine.",
                summary: $"Pointed at {destination}, this machine — nothing leaves it.");
        }

        return new EgressEntry(
            Recap,
            NameOf(Recap),
            destination,
            "Once per launch, one line recapping your last session, to be said in your core's voice: the "
            + "system and station it ended at, the ship, and at most one rank, engineer, death, rebuy or "
            + "interdiction from it, with any names and counts that carries. Your Backstory and the active "
            + "story are not sent with it. Switching off the last session recap stops it.",
            Active: true,
            Summary: "Once per launch, system, station and ship names and counts from your last session.");
    }

    /// <summary>Whether the Narrator can speak, and so send the Commander's texts.</summary>
    private static bool Narrates(D47Settings settings) =>
        settings.Callouts is { Enabled: true, Narrator: true, NarratorSeconds: > 0 }
        && settings.Llm.PersonalityEnabled;

    /// <summary>What a narration carries beyond the game state: the Commander's texts, and with no sheet, the journal name.</summary>
    private static string NarratorSends(LlmSettings llm, string? commander) =>
        !string.IsNullOrWhiteSpace(llm.CharacterSheet) ? commander!
        : commander is null ? JournalName
        : $"{commander} and {JournalName}";

    /// <summary>What asking about the event selected on the Journal page sends.</summary>
    internal const string JournalEventSent =
        "Asking about a journal event sends that event as Elite wrote it, with message text typed by players withheld.";

    /// <summary>What the debrief sends after a session, when it is on.</summary>
    internal const string DebriefRewordingSent =
        "With the debrief on, each correction of yours that it drafts a proposal from is sent once more at the next "
        + "launch, on its own, to be reworded as one instruction.";

    /// <summary>What adding a line in the checklist's Add box sends.</summary>
    internal const string TypedChecklistLineSent =
        "A line typed into the checklist's Add box is sent once, on its own, to ask whether D47 can tick it from "
        + "the journal.";

    internal const string CommanderLogSent =
        "Asking about a Commander you have met sends that Commander's name and your encounters with them: when, "
        + "where, their ship and what happened. \"Have I met this commander\" with no name is answered on this "
        + "machine and sends none of it.";

    private const string JournalName = "your Commander name from the journal";

    private const string SceneChatter = "Scene chatter at a settlement, in a ship fight or over a mission sends your current scenario";

    /// <summary>Whether scene chatter can speak, and so send the scenario at every audience.</summary>
    private static bool Scenes(D47Settings settings) =>
        settings.Callouts is { Enabled: true, Scenes: true }
        && settings.Llm.PersonalityEnabled
        && !string.IsNullOrWhiteSpace(settings.Llm.Scenario);

    /// <summary>The Commander's own texts that are set, as a phrase, or null when none is.</summary>
    private static string? CommanderTextSent(LlmSettings llm)
    {
        List<string> set = [];

        if (!string.IsNullOrWhiteSpace(llm.CharacterSheet))
        {
            set.Add("your character sheet");
        }

        if (!string.IsNullOrWhiteSpace(llm.AboutMe))
        {
            set.Add("your backstory");
        }

        if (!string.IsNullOrWhiteSpace(llm.Scenario))
        {
            set.Add("your current scenario");
        }

        return set.Count switch
        {
            0 => null,
            1 => set[0],
            _ => $"{string.Join(", ", set[..^1])} and {set[^1]}",
        };
    }
}
