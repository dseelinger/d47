using System.Runtime.InteropServices;
using System.Runtime.CompilerServices;
using System.Reflection;
using D47.App.Diagnostics;
using D47.App.Input;
using D47.App.Logging;
using D47.App.Media;
using D47.App.Panel;
using D47.App.Ticking;
using D47.App.Updates;
using D47.App.Voice;
using D47.Core.Books;
using D47.Audio;
using D47.Core.Audio;
using D47.Core;
using D47.Core.Actions;
using D47.Core.Capabilities;
using D47.Core.Callouts;
using D47.Core.Catalog;
using D47.Core.Capabilities.Builtin;
using D47.Core.Checklists;
using D47.Core.Ships;
using D47.Core.Utilities;
using D47.Core.Configuration;
using D47.Core.Conversation;
using D47.Core.Debrief;
using D47.Core.Diagnostics;
using D47.Core.Hotas;
using D47.Core.Input;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Listening;
using D47.Core.Lore;
using D47.Core.Memory;
using D47.Core.Persona;
using D47.Core.Storage;
using D47.Core.Ticking;
using D47.Llm;
using D47.Llm.OpenAi;
using D47.Stt;
using D47.Tts;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Extensions.Logging;

namespace D47.App;

/// <summary>The composition root.</summary>
public sealed class AppHost : IDisposable
{
    private readonly ILoggerFactory _loggerFactory;
    private readonly ILogger<AppHost> _logger;
    private readonly IReadOnlyList<D47.Core.Viewing.IVideoSource> _videoSources;
    private readonly Input.GameActions _actions;
    private readonly WasapiAudioSink _audioSink;

    private readonly DefaultDeviceFollowPolicy _outputFollow;

    private AppHost(FoundationParts foundations, StoreParts stores, LoopParts loop, ServiceParts services, CapabilityParts registry, CrewParts crew)
    {
        var paths = foundations.Paths;
        var files = foundations.Files;
        var router = registry.Router;
        var cancellation = services.Cancellation;
        var loggerFactory = foundations.LoggerFactory;
        var settings = foundations.Settings;
        var secrets = foundations.Secrets;
        var viewState = foundations.ViewState;
        var gameState = stores.GameState;
        var tick = loop.Tick;
        var callouts = stores.Callouts;
        var capabilities = registry.Capabilities;
        var updates = registry.Updates;
        var installer = registry.Installer;
        var turns = crew.Turns;
        var personas = services.Personas;
        var shipCores = services.ShipCores;
        var llmAvailability = services.LlmAvailability;
        var spend = services.Spend;
        var spendLedger = services.SpendLedger;
        var audioSink = services.AudioSink;
        var audio = services.Audio;
        var cues = services.Cues;
        var voice = services.Voice;
        var ownVoice = services.OwnVoice;
        var customVoices = services.CustomVoices;
        var speech = services.Speech;
        var pairing = crew.Pairing;
        var gate = services.Gate;
        var echo = services.Echo;
        var microphone = services.Microphone;
        var pushToTalk = services.PushToTalk;
        var pushToTalkButton = services.PushToTalkButton;
        var binds = services.Binds;
        var gameInput = services.Injector;
        var models = services.Models;
        var transcriber = services.Transcriber;
        var wording = services.Wording;
        var wake = services.Wake;
        var heardAt = services.HeardAt;
        var version = foundations.Version;
        var startupError = foundations.StartupError;
        var stories = crew.StoryDirector;
        var adventures = stores.AdventureBook;
        var messages = stores.MessageStore;
        var fight = stores.Fight;
        var scenes = stores.Scenes;
        var storyReaction = stores.StoryReaction;
        Func<Core.Journal.GameStatus> liveStatus = () => stores.Status.Current;

        Paths = paths;
        Files = files;
        _loggerFactory = loggerFactory;
        PanelRouting = new PanelRouting(
            () => Vr?.State == Core.Vr.VrState.Active,
            () => Ships.Fleet(),
            loggerFactory.CreateLogger<PanelRouting>());
        Router = router;
        Cancellation = cancellation;
        _logger = loggerFactory.CreateLogger<AppHost>();
        Presence = new CommanderPresence(NativeInput.LastInput, () => NativeInput.LastSent, loggerFactory.CreateLogger<CommanderPresence>());
        AddressedVoices = new AddressedVoices(settings, speech, voice, gameState, () => SpeakerPictures, () => Stories, () => Writer!);
        Writer = new LineWriter(
            settings,
            personas,
            gameState,
            turns,
            spend,
            _logger,
            stories,
            adventures,
            () => Galaxy,
            fight,
            scenes,
            liveStatus,
            speech.DirectableIn,
            speech.CastClient,
            AddressedVoices.CastFor,
            () => CanSearch,
            cast => SpeakerPictures.For(cast),
            storyReaction,
            new D47.Core.Callouts.ChatterMemory(viewState));
        Records = new StoryRecords(messages, stories, adventures, personas, gameState, cast => SpeakerPictures.For(cast), storyReaction);
        Settings = settings;
        Secrets = secrets;
        ViewState = viewState;
        NextBar = new Panel.NextBarMemory(viewState);
        GameState = gameState;
        Tick = tick;
        Callouts = callouts;
        Capabilities = capabilities;
        Updates = updates;
        Installer = installer;
        Turns = turns;
        Personas = personas;
        Panel.ShipNameSource = () => personas.Current.Name;
        Panel.ShipPictureSource = () => ShipPicture;
        Panel.CommanderPictureSource = () => CommanderPicture;
        Panel.CarrierPictureSource = AddressedVoices.SpeakerPicture;
        ShipCores = shipCores;
        LlmAvailability = llmAvailability;
        Spend = spend;
        Speech = speech;
        Microphone = microphone;
        Pairing = pairing;
        Speech.NameAccents.Ask = (names, givenNames, accents, token) => VoicePairing.AskAccentsAsync(
            names,
            givenNames,
            accents,
            Turns.Provider,
            Turns.BackgroundModel,
            Spend,
            PriceTable.Default,
            _logger,
            token);
        SpendLedger = spendLedger;
        Transcription = new TranscriptionSpend(spendLedger);
        _audioSink = audioSink;
        _outputFollow = new DefaultDeviceFollowPolicy(audioSink);
        Audio = audio;
        RunVoicing = new StoryRunVoicing(
            () => Stories?.Records,
            () => GameState.Active?.Identity.FrontierId,
            AddressedVoices.LineSpeech,
            ForgottenVoice,
            (speech, text, progress) => voice.RenderAsync(text, speech.Role, speech.Voice, speech.Pinned, progress),
            _logger);
        RunPlayer = new StoryRunPlayer(audio, RunLineClip, speakAgain: RunVoicing.SpeakAsync);
        ModuleMedia = new D47.Core.Modules.ModuleMedia(() => _modules?.Host.Media ?? []);
        RunPlayer.Changed += () => Avalonia.Threading.Dispatcher.UIThread.Post(() => Panel.StoryPlayback = RunPlayer.Now is not null);
        Panel.StoryPlayer = RunPlayer;
        Panel.StoryPlaybackProgress = () => audio.SpeechProgress(StoryRunPlayer.Group);
        MusicRejects = new MusicRejects(paths.MusicRejects, files);
        _sungGenres = new SungGenres(
            () => Environment.GetEnvironmentVariable(MusicRejectDeleter.SourceVariable),
            files,
            loggerFactory.CreateLogger<SungGenres>());
        var savedFolder = viewState.Load().LastMusicFolder;
        Music = new AmbientMusic(audio, () => Cues, rejects: MusicRejects, deleteFile: RecycleFile, lastFolder: savedFolder);
        Music.Changed += state =>
        {
            Panel.AudioPlayer = AudioPlayerReadout.From(state, Settings.Current.Audio.Music.Muted);

            if (Music.LastFolder is { } folder && !string.Equals(folder, savedFolder, StringComparison.OrdinalIgnoreCase))
            {
                savedFolder = folder;
                _ = Task.Run(() => viewState.Save(viewState.Load() with { LastMusicFolder = folder }));
            }
        };
        Books = new BookShelf(files, paths.Books, loggerFactory.CreateLogger<BookShelf>());
        BookFiles = new BookFolder(files, paths.Books, Books, loggerFactory.CreateLogger<BookFolder>());
        BookDownloads = new GutenbergBookFetch(Books, loggerFactory.CreateLogger<GutenbergBookFetch>());
        BookCatalogue = new GutenbergCatalogueStore(paths.Gutenberg, files, () => DateTimeOffset.UtcNow, loggerFactory.CreateLogger<GutenbergCatalogueStore>());
        BookPlayer = new BookPlayer(
            audio,
            Books,
            speech.LocalClient,
            () => settings.Current.Books,
            story: RunPlayer,
            music: Music,
            downloads: BookDownloads);
        Video = new VideoPlayback(
            audio,
            story: RunPlayer,
            music: Music,
            logger: loggerFactory.CreateLogger<VideoPlayback>(),
            pauseForPushToTalk: () => settings.Current.Watch.PauseForPushToTalk);
        WatchStore = new D47.Core.Viewing.WatchStore(paths.WatchFile, files, loggerFactory.CreateLogger<D47.Core.Viewing.WatchStore>());
        WatchStore.Load();
        _videoSources =
        [
            new D47.Knowledge.InternetArchiveVideoSource(loggerFactory.CreateLogger<D47.Knowledge.InternetArchiveVideoSource>()),
            new D47.Knowledge.NasaVideoSource(loggerFactory.CreateLogger<D47.Knowledge.NasaVideoSource>()),
            new D47.Core.Viewing.BlenderOpenMovies(),
        ];
        var hearing = 0;
        voice.StateEntered += state => Volatile.Write(ref hearing, state is Core.Audio.LoopState.Listening or Core.Audio.LoopState.Transcribing ? 1 : 0);
        WatchHost = new D47.App.Panel.WatchHost(
            Video,
            WatchStore,
            settings,
            files,
            catalogue: true,
            videos: new D47.Core.Viewing.VideoCatalogue(_videoSources, () => settings.Current.Watch.SearchedSources()),
            captioner: new SelectedSoundtrackCaptioner(
                () => SpeechModels.ForCaptions(settings.Current.Listening.Model, models)?.Runtime,
                () => SpeechModels.ForCaptions(settings.Current.Listening.Model, models) is { Runtime: SpeechRuntime.Whisper } model && models.PathOf(model) is { } path
                    ? (path, settings.Current.Listening.UseGpu)
                    : null,
                () => SpeechModels.ForCaptions(settings.Current.Listening.Model, models) is { Runtime: SpeechRuntime.CrispAsr } model
                    ? models.PathOf(model)
                    : null,
                AppContext.BaseDirectory,
                () => audio.Listening || Volatile.Read(ref hearing) == 1,
                loggerFactory),
            logger: loggerFactory.CreateLogger<D47.App.Panel.WatchHost>());
        Video.TakesTurnsWith(BookPlayer);
        voice.StateEntered += state =>
        {
            if (state == Core.Audio.LoopState.Idle)
            {
                BookPlayer.Settled();
                Video.Settled();
            }
        };
        Panel.AudioPlayer = AudioPlayerReadout.From(Music.State, Settings.Current.Audio.Music.Muted);
        Panel.AudioProgress = Music.Progress;
        _cues = cues;
        Panel.WaitSound = new WaitSound(audio, () => Cues, () => Settings.Current.Speech.WaitingBedEnabled);
        Voice = voice;
        _binds = binds;
        _gameInput = gameInput;
        Models = models;
        Wording = wording;
        Version = version;
        StartupError = startupError;

        Announcer = new Announcer(
            voice,
            audio,
            () => Cues,
            turns,
            personas,
            gameState,
            () => Route,
            loggerFactory,
            AddressedVoices.CastFor,
            AddressedVoices.RoleGender,
            line => Said?.Invoke(line),
            settings,
            spend,
            callouts,
            Writer,
            Records,
            text => Debrief?.NoteHeardFromOutside(text),
            () => CanSearch)
        {
            Hailed = name => Volatile.Write(ref _hailedBy, name),
        };

        Writer.SexOfHeard = name => Announcer.NpcsHere.Find(name)?.Sex ?? D47.Core.Audio.VoiceGender.Unlabelled;

        _actions = new Input.GameActions(
            _logger,
            announcement => Voice.AnnounceAsync(announcement),
            announcement => Announcer.SayAsync(announcement));

        Listener = new Listener(
            settings,
            secrets,
            loggerFactory,
            voice,
            said: text => Said?.Invoke(text),
            prompted: PanelRouting.Prompted,
            properNouns: commands => ProperNouns.From(
                GameState.Active,
                _route?.Invoke(),
                NamesToHear(personas),
                turns.Lines.OfType<ChatterLine>().FirstOrDefault()?.Speakers,
                commands,
                settings.Current.Callouts.HomeSystem,
                _bookmarks?.For(GameState.Active?.Identity.FrontierId ?? string.Empty)),
            recorder: () => AudioRecorder,
            shipName: () => personas.Current.Name,
            withheld: turns.IsLogEntry,
            panel: Panel,
            gate,
            echo,
            microphone,
            transcriber,
            new WhisperNoSpeechProbe(loggerFactory.CreateLogger<WhisperNoSpeechProbe>()),
            models,
            binds,
            pushToTalk,
            pushToTalkButton,
            wake,
            heardAt,
            Transcription);

        OwnVoice = ownVoice;
        CustomVoices = customVoices;
        _ownVoiceRecording = new OwnVoiceRecording(
            OwnVoice,
            new OwnVoiceCapture(loggerFactory.CreateLogger<OwnVoiceCapture>()),
            () => Settings.Current.Listening.InputDevice,
            Listener.PauseListening,
            Listener.ResumeListening,
            PlayOwnVoice,
            loggerFactory.CreateLogger<OwnVoiceRecording>());
        _customVoiceDraft = new CustomVoiceDraft(
            customVoices,
            _ownVoiceRecording,
            new MediaFoundationFileDecoder(),
            PlayOwnVoice,
            loggerFactory.CreateLogger<CustomVoiceDraft>());
        ClipCompressor = new MediaFoundationClipCompressor(loggerFactory.CreateLogger<MediaFoundationClipCompressor>());
        CustomVoiceEditing = new Settings.CustomVoicesEditing(
            customVoices,
            _ownVoiceRecording,
            _customVoiceDraft,
            PlayOwnVoice,
            () => D47.Core.Speech.ChatterboxAssets.IsInstalled(Files, speech.ChatterboxFolder()),
            speech.DownloadChatterbox);
        Absences = new CoreAbsences(viewState, () => DateTimeOffset.Now, loggerFactory.CreateLogger<CoreAbsences>());
        Narration = new StoryNarration(Announcer, Writer, Records, pairing, stories, messages, personas, gameState, settings, SpeakerPictures, _logger);
    }

    /// <summary>Shows the changelog that shipped inside this build (#50).</summary>
    public Action? ShowChangelog { get; set; }

    /// <summary>Reopens the guided key setup (#50).</summary>
    public Func<Task>? SetUpKeys { get; set; }

    /// <summary>Checks GitHub for an update on demand, from the About area (#193).</summary>
    public LongPress? CheckForUpdate { get; set; }

    /// <summary>Downloads and installs the update <see cref="CheckForUpdate"/> found (#193).</summary>
    public LongPress? InstallUpdate { get; set; }

    /// <summary>The version <see cref="CheckForUpdate"/> found, or null while none is pending (#193).</summary>
    public string? PendingUpdateVersion { get; set; }

    public AppPaths Paths { get; }

    /// <summary>The file system on disk, for the stores to read and write through.</summary>
    public IFileSystem Files { get; }

    /// <summary>The speech clients, voice lists and cast.</summary>
    public SpeechClients Speech { get; }

    public VoicePairer Pairing { get; }

    /// <summary>Plays voices before they are chosen; set once composition has built it.</summary>
    internal VoiceAuditions? Auditions { get; set; }

    /// <summary>The settings surface.</summary>
    public SettingsService Settings { get; }

    public SecretStore Secrets { get; }

    private IReadOnlyList<IAccountReader>? _accountReaders;

    /// <summary>The providers' account readers; each takes its key from <see cref="Secrets"/> at every read.</summary>
    internal IReadOnlyList<IAccountReader> AccountReaders => _accountReaders ??=
    [
        new ElevenLabsAccountReader(KeyOf(TtsProviderCatalog.ElevenLabsKeySecretName)),
        new DeepgramBalanceReader(KeyOf(SttProviderCatalog.Selected(SttProviderCatalog.DeepgramId).KeySecretName!)),
    ];

    private Func<string?> KeyOf(string name) => () => Secrets.TryGet(name, out var key) ? key : null;

    /// <summary>The readers for the providers the current settings use, ElevenLabs first.</summary>
    internal IReadOnlyList<IAccountReader> AccountReadersInUse()
    {
        var running = Stories?.RunningVoices(GameState.Active?.Identity.FrontierId) ?? [];
        var inUse = AccountTargets.InUse(Settings.Current, running);

        return [.. AccountReaders.Where(reader => inUse.Contains(reader.Provider))];
    }

    /// <summary>How the panel was left.</summary>
    public ViewStateStore ViewState { get; }

    /// <summary>What the NEXT bar shows; shared by the desktop panel and the headset's.</summary>
    public Panel.NextBarMemory NextBar { get; }

    public GameStateStore GameState { get; }

    /// <summary>
    /// The last few thousand journal events, kept so the Transcript can show them
    /// (https://github.com/dseelinger/d47/issues/51).
    /// </summary>
    public D47.Core.Journal.JournalLog JournalLog { get; private set; } = new();

    /// <summary>The ~4-10 Hz loop.</summary>
    public TickLoop Tick { get; }

    /// <summary>What the panel is showing.</summary>
    public Panel.PanelViewModel Panel { get; } = new();

    /// <summary>The headset path, once Avalonia has come up.</summary>
    public PanelRouting PanelRouting { get; }

    public Headset.VrHost? Vr { get; set; }

    /// <summary>Whether the Commander is at the controls, worked out on the tick.</summary>
    public CommanderPresence Presence { get; }

    /// <summary>Whether paid calls stop because the Commander has been away for the away minutes; read from any thread.</summary>
    public bool PaidCallsStopped => Presence.PaidCallsStopped;

    /// <summary>The flat mini panel over the game, once Avalonia has come up (Phase 48).</summary>
    public Windowing.OverlayPanel? Overlay { get; set; }

    /// <summary>Whether Elite is running and in front.</summary>
    public IEliteWindow Elite { get; private set; } = null!;

    /// <summary>The main window's handle, set by <c>MainWindow</c> once it has one; 0 before.</summary>
    public nint MainWindowHandle { get; set; }

    /// <summary>What d47 says without being asked (Phase 8).</summary>
    public CalloutEngine Callouts { get; }

    public CapabilityRegistry Capabilities { get; }

    /// <summary>The model-free command path.</summary>
    public KeywordRouter Router { get; }

    /// <summary>The handle on the turn in recording.</summary>
    public TurnCancellation Cancellation { get; }

    /// <summary>Cancel: stop talking, and abandon the turn that is running (#221).</summary>
    public bool CancelNow()
    {
        CommanderStop.Silence(Audio, RunPlayer, BookPlayer);
        return Cancellation.Cancel();
    }

    public UpdateChecker Updates { get; }

    /// <summary>Records what has been exercised by hand, when this process was asked to.</summary>
    public D47.App.Coverage.CoverageRecorder? CoverageRecorder { get; private set; }

    public D47.App.Usage.UsageReporter? UsageReporter { get; private set; }

    /// <summary>The web app sign-in, and the snapshot deletes it starts.</summary>
    public D47.Core.Web.WebAppLink? WebApp { get; private set; }

    /// <summary>
    /// Retains what crossed the audio boundary in both directions, when this process was asked to
    /// (#164).
    /// </summary>
    public Recording.AudioRecorder? AudioRecorder { get; private set; }

    /// <summary>Writes what the injector sent, step by step, when this process was asked to (#365).</summary>
    public Diagnostics.InputTraceWriter? InputTrace { get; private set; }

    /// <summary>What the Commander is looking at: the headset's eye while SteamVR shows Elite, otherwise Elite's window.</summary>
    public Diagnostics.HeadsetEyeCapture ScreenCapture { get; private set; } = null!;

    /// <summary>Fetches and installs what <see cref="Updates"/> found.</summary>
    public UpdateInstaller Installer { get; }

    /// <summary>
    /// Gives up this process's claim on being the only d47, so the build replacing it can start before
    /// this one has finished exiting.
    /// </summary>
    public Action? ReleaseSingleInstance { get; set; }

    /// <summary>One turn of conversation, whichever path answers it.</summary>
    public TurnLoop Turns { get; }

    /// <summary>Which Guardian core is aboard, and what it remembers (Phase 11).</summary>
    public PersonaHost Personas { get; }

    /// <summary>Which core flies which ship (Phase 35).</summary>
    public ShipCoreService ShipCores { get; }

    /// <summary>
    /// The session's opening line (Phase 31), held here so a Commander switch can make it due again
    /// (Phase 44, "Welcome back, Commander").
    /// </summary>
    public ContinuityCallout? Continuity { get; set; }

    /// <summary>The Commander's own per-state avatar frames, if they have supplied any.</summary>
    public D47.Core.Interface.AvatarLibrary? Avatars { get; private set; }

    /// <summary>Whether the model is usable right now, and why not when it isn't.</summary>
    public LlmAvailabilityState LlmAvailability { get; }

    /// <summary>Per-turn cost and the running total.</summary>
    public SpendTracker Spend { get; }

    /// <summary>
    /// When this process started, for the one question that needs it: what "this session" means as a
    /// span of the spend ledger (#197).
    /// </summary>
    public DateTimeOffset LaunchedAt { get; } = SystemWallClock.Instance.UtcNow;

    /// <summary>Every charge, kept between runs.</summary>
    public SpendLedger SpendLedger { get; }

    /// <summary>What hosted transcription has cost this session.</summary>
    public TranscriptionSpend Transcription { get; }

    /// <summary>The one queue every audible thing goes through.</summary>
    public AudioArbiter Audio { get; }

    /// <summary>Play all on a story run's page; it keeps playing when the page is left.</summary>
    public StoryRunPlayer RunPlayer { get; }

    /// <summary>The books added to read aloud, and where each was left.</summary>
    public BookShelf Books { get; }

    /// <summary>The .txt and .epub files in the books folder.</summary>
    public BookFolder BookFiles { get; }

    /// <summary>Reads a shelf book aloud with a local voice.</summary>
    public BookPlayer BookPlayer { get; }

    /// <summary>Plays a video from a file or an HTTPS URL; the one instance the Watch pages drive.</summary>
    public VideoPlayback Video { get; }

    /// <summary>Your list and the place reached in each video.</summary>
    internal D47.Core.Viewing.WatchStore WatchStore { get; }

    /// <summary>What Media › Movies reads and does, shared by the window and the headset.</summary>
    public D47.App.Panel.WatchHost WatchHost { get; }

    /// <summary>Brings Project Gutenberg books onto the shelf; the one instance the player listens to.</summary>
    public GutenbergBookFetch BookDownloads { get; }

    /// <summary>The Project Gutenberg catalogue, fetched only when Add a book › Project Gutenberg asks for it.</summary>
    public GutenbergCatalogueStore BookCatalogue { get; }

    /// <summary>Speaks again a story run's line that kept no clip, and keeps the clip it makes.</summary>
    public StoryRunVoicing RunVoicing { get; }

    /// <summary>The ambience layer and its pause, next and resume (Phase 12).</summary>
    public AmbientMusic Music { get; }

    /// <summary>
    /// The cues, beds and ambience currently loaded — the shipped set plus whatever is in
    /// <c>data/audio/</c>.
    /// </summary>
    public CueLibrary Cues => _cues;

    /// <summary>Downloads the music library while <see cref="UiSettings.MusicLibrary"/> is on.</summary>
    internal MusicPackStore? MusicPack { get; private set; }

    /// <summary>The podcast feeds as last fetched; a feed is requested only when asked.</summary>
    internal PodcastStore? Podcasts { get; private set; }

    /// <summary>Plays podcast episodes and keeps where each was left.</summary>
    internal Core.Podcasts.PodcastPlayer? PodcastPlayer { get; private set; }

    /// <summary>The podcast voice commands act on this: the player, the shows, searches and adding a feed.</summary>
    internal Core.Podcasts.PodcastDesk? PodcastDesk { get; private set; }

    internal PodcastSearchClient? PodcastSearch { get; private set; }

    /// <summary>Whether a Music publish token is stored or in the environment.</summary>
    internal bool MusicMaintainer =>
        MusicPublishToken.Present(Secrets.Names.Contains(MusicPublishToken.SecretName), Environment.GetEnvironmentVariable);

    /// <summary>Reads and removes the genres of the maintainer's sung songs.</summary>
    private readonly SungGenres _sungGenres;

    /// <summary>
    /// Recycles the playing own track, or queues the playing library track with a token, and skips it. The reply may
    /// end with a question, which the next utterance answers.
    /// </summary>
    internal Task<string> ThumbsDownMusicAsync() => _sungGenres.ThumbsDownAsync(Music, MusicMaintainer, Turns.Offers);

    /// <summary>Thumbs down the playing track and says what happened, for the page's button and the hotkey.</summary>
    internal async Task SayThumbsDownMusicAsync()
    {
        try
        {
            Announcer.SayAside(await ThumbsDownMusicAsync());
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Thumbs down on the playing track failed");
        }
    }

    private Panel.SpeakerPortraits? _playbackPortraits;

    /// <summary>Builds a copy of the story playback box for a window or the headset.</summary>
    internal Controls.StoryPlaybackDialog NewStoryPlayback(bool headset) => new(
        RunPlayer,
        () => Audio.SpeechProgress(StoryRunPlayer.Group),
        PlaybackChapter,
        _playbackPortraits ??= new Panel.SpeakerPortraits(SpeakerPictures, Loggers.CreateLogger<Panel.SpeakerPortraits>()),
        headset ? Controls.StoryPlaybackDialog.PollEveryInHeadset : null,
        Avatars,
        stillClips: headset);

    /// <summary>The chapter name the playback box shows over <paramref name="playback"/>'s line, or null.</summary>
    private string? PlaybackChapter(StoryRunPlayback playback)
    {
        var commander = GameState.Active?.Identity.FrontierId;
        var sections = D47.Core.Stories.StoryRunLog.Of(
            playback.Run,
            playback.Lines,
            key => Stories?.Archive.Find(commander, playback.Run, key)?.Adventure ?? Adventures?.Book.Store.Find(commander, key));

        return sections
            .FirstOrDefault(section => section.Entries.Any(entry => ReferenceEquals(entry.Line, playback.Line)))
            is { } found ? D47.App.Panel.StoryRunPage.ChapterName(found) : null;
    }

    /// <summary>
    /// Opens the audio player by putting every surface on Media › Music, or closes it by putting each surface on
    /// that page back where it was, and says which.
    /// </summary>
    internal string ControlAudioPlayer(AudioPlayerAction action)
    {
        bool? open = action switch
        {
            AudioPlayerAction.Open => true,
            AudioPlayerAction.Close => false,
            _ => null,
        };

        return PanelRouting.Toggle(D47.App.Panel.MediaFurnishing.MusicRoot, open) switch
        {
            D47.App.Panel.PageToggle.Opened => "Audio player opened.",
            D47.App.Panel.PageToggle.Closed => "Audio player closed.",
            D47.App.Panel.PageToggle.AlreadyOpen => "The audio player is already open.",
            _ => "The audio player is already closed.",
        };
    }

    internal static bool RecycleFile(string path)
    {
        if (!File.Exists(path))
        {
            return true;
        }

        Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(
            path, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
        return !File.Exists(path);
    }

    /// <summary>Sends a file to the Recycle Bin from the pool; shows no dialog, confirmation or progress.</summary>
    internal static bool RecycleFileSilently(string path)
    {
        if (!File.Exists(path))
        {
            return true;
        }

        var operation = new ShFileOperation
        {
            Function = 0x3,
            From = path + "\0\0",
            Flags = 0x40 | 0x10 | 0x400 | 0x4,
        };

        return SHFileOperation(ref operation) == 0 && !operation.Aborted && !File.Exists(path);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ShFileOperation
    {
        public nint Window;

        public uint Function;

        public string From;

        public string? To;

        public ushort Flags;

        [MarshalAs(UnmanagedType.Bool)]
        public bool Aborted;

        public nint Mappings;

        public string? Title;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHFileOperation(ref ShFileOperation operation);

    /// <summary>The library tracks the maintainer queued for deletion.</summary>
    internal MusicRejects MusicRejects { get; }

    /// <summary>Deletes the queued library tracks from the release and this PC.</summary>
    internal MusicRejectDeleter? MusicRejectDeleter { get; private set; }

    /// <summary>
    /// Starts deleting the queued library tracks and returns the reply to say now; the reply when it ends is said
    /// aside. Refused without a token.
    /// </summary>
    internal string DeleteMusicRejects()
    {
        if (!MusicMaintainer || MusicRejectDeleter is not { } deleter)
        {
            return "Deleting the thumbs-down tracks is not available.";
        }

        var (reply, run) = deleter.Start();

        run?.ContinueWith(
            done =>
            {
                try
                {
                    Announcer.SayAside(done.Result);
                    _reloadAudio?.Invoke();
                    MusicPack?.Start();
                }
                catch (Exception exception)
                {
                    _logger.LogWarning(exception, "Reporting the deleted music tracks failed");
                }
            },
            CancellationToken.None,
            TaskContinuationOptions.None,
            TaskScheduler.Default);

        return reply;
    }

    /// <summary>The Delete button: the same run as the phrase, with its first reply said aside.</summary>
    internal void DeleteMusicRejectsFromPage() => Announcer.SayAside(DeleteMusicRejects());

    /// <summary>Replaced whole by the audio folder watch, from the thread pool.</summary>
    private volatile CueLibrary _cues;

    private AudioFolderWatch? _audioWatch;
    private AudioFolderWatch? _bookWatch;
    private AudioFolderWatch? _musicPackWatch;

    private Action? _reloadAudio;

    private ModelCatalogRefresher? _modelCatalog;

    private ModuleRunning? _modules;

    /// <summary>The installed modules, or null before the host starts ticking.</summary>
    internal ModuleRunning? Modules => _modules;

    /// <summary>Which module's audio can take the media keys and the bare "play" and "pause".</summary>
    internal D47.Core.Modules.ModuleMedia ModuleMedia { get; }

    private readonly List<IDisposable> _feedSources = [];

    private readonly Dictionary<string, D47.Knowledge.RavenColonialPlanWriter> _colonisationPlanWriters = new(StringComparer.Ordinal);

    /// <summary>The time of the last BGS tick d47 has read.</summary>
    public BgsTickWatch? BgsTick { get; private set; }

    public D47.Core.Knowledge.SquadronFactions? SquadronFactions { get; private set; }

    public GalNetWatch? GalNet { get; private set; }

    public D47.Core.Campaigns.CampaignFrontsWatch? CampaignFronts { get; private set; }

    public D47.Core.Powerplay.PowerplayOrdersWatch? PowerplayOrders { get; private set; }

    public D47.Core.Powerplay.PowerplayOrderStore? PowerplayOrderStore { get; private set; }

    public D47.Core.Powerplay.PowerplayAssignmentStore? PowerplayAssignments { get; private set; }

    public D47.Core.Campaigns.CampaignStore? Campaigns { get; private set; }

    public D47.Core.Campaigns.CampaignFocus? CampaignFocus { get; private set; }

    public ServerStatusWatch? ServerStatus { get; private set; }

    /// <summary>Checks the Commander's background watches.</summary>
    public D47.Core.Watches.WatchRunner? Watches { get; private set; }

    public D47.App.Panel.WatchesDesk? WatchesDesk { get; private set; }

    /// <summary>The colonisation planner's plans read this session.</summary>
    public ColonisationPlans? ColonisationPlans { get; private set; }

    public ColonisationProgress? ColonisationProgress { get; private set; }

    /// <summary>What a turn sounds like.</summary>
    public VoicePipeline Voice { get; }

    /// <summary>What d47 says unasked, one speaker at a time.</summary>
    public Announcer Announcer { get; }

    internal LineWriter Writer { get; }

    internal AddressedVoices AddressedVoices { get; }

    internal StoryRecords Records { get; }

    /// <summary>What d47 says of a story's openings, scan and ending.</summary>
    public StoryNarration Narration { get; }

    /// <summary>The capture endpoints.</summary>
    public WasapiMicrophone Microphone { get; }

    /// <summary>Hearing: the microphone, the transcribers, push-to-talk and the wake word.</summary>
    public Listener Listener { get; }

    /// <summary>The stick buttons bound to the nine hotkey actions; <c>MainWindow</c> dispatches their presses.</summary>
    public ActionButtons ActionButtons { get; } = new();

    /// <summary>The motion controllers' buttons, read by the headset's aim loop and polled with the stick.</summary>
    public D47.Core.Vr.MotionControllerButtons ControllerButtons { get; } = new();

    /// <summary>The Commander's Elite bindings.</summary>
    public EliteBinds Binds => _binds.Current;

    private BindingConflictWatch? _bindingConflicts;

    /// <summary>The certain conflicts between d47's bindings and Elite's, or null until both have been read.</summary>
    public IReadOnlyList<BindingConflict>? BindingConflicts => _bindingConflicts?.Current;

    private BindingErrorsWatch? _bindingErrors;

    /// <summary>The Commander's macros.</summary>
    public MacroStore Macros { get; private set; } = null!;

    /// <summary>The Commander's saved binding profiles.</summary>
    public BindingProfiles BindingProfiles { get; private set; } = null!;

    /// <summary>The cores the Commander wrote themselves (remediation.md 11, item 9).</summary>
    public OwnPersonaStore OwnPersonas { get; private set; } = null!;

    /// <summary>The Commander's checklist, and the proposals waiting on it (Phase 17).</summary>
    public ChecklistService Checklists { get; private set; } = null!;

    /// <summary>The Commander's ship builds, joined to the fleet (Phase 26).</summary>
    public ShipPlanService Ships { get; private set; } = null!;

    /// <summary>The conversation about each build's plan (#570).</summary>
    public BuildTalk BuildTalk { get; private set; } = null!;

    /// <summary>The Commander's suit and weapon plans, joined to what they are wearing (Phase 27).</summary>
    public D47.Core.Loadout.OnFootPlanService OnFootPlans { get; private set; } = null!;

    /// <summary>Which engineer to go and get next, read across both plan stores (Phase 28).</summary>
    public D47.Core.Engineers.EngineerPlanService Unlocks { get; private set; } = null!;

    /// <summary>
    /// Every phrase d47 already answers to, so the macro editor can refuse one that would shadow a
    /// built-in command.
    /// </summary>
    public IReadOnlyList<string> ReservedPhrases { get; private set; } = [];

    /// <summary>What the settings surface needs to walk and assign a HOTAS switch (Phase 21).</summary>
    public Settings.SwitchEditing? SwitchEditing { get; private set; }

    /// <summary>
    /// What the settings surface needs to show and write the Commander's own lore notes (Phase 23).
    /// </summary>
    public Settings.LoreEditing? LoreEditing { get; private set; }

    /// <summary>
    /// What d47 remembers about the Commander, and the clock a fact typed on the panel is stamped with
    /// (Phase 31).
    /// </summary>
    /// <summary>What the Commander flying has taught d47 about their words.</summary>
    public LearnedWording Wording { get; }

    public (MemoryBook Book, Func<DateTimeOffset> Now)? Memories { get; private set; }

    /// <summary>The debrief: the session record, the signals and the standing directions (#162).</summary>
    public DebriefHost? Debrief { get; private set; }

    private readonly Lock _personaGate = new();

    /// <summary>The <see cref="HeldCores"/> the persona was last admitted under.</summary>
    private int _heldCores;

    /// <summary>The Commander's log (Phase 33).</summary>
    public D47.Core.Logbook.LogbookBook? Logbook { get; private set; }

    /// <summary>When each activity was last done, and which may be suggested (#585).</summary>
    public D47.Core.Activities.ActivityLedger? Activities { get; private set; }

    /// <summary>The Commander's long arcs (Phase 34).</summary>
    public (D47.Core.Goals.GoalBook Book, Action? Backfill)? Goals { get; private set; }

    /// <summary>The stories the Commander flies, and the thing that writes one (Phase 47).</summary>
    public (D47.Core.Adventures.AdventureBook Book, D47.Core.Adventures.AdventureGenerator Generator)? Adventures { get; private set; }

    public D47.Core.Messages.MessageStore? Messages { get; private set; }

    /// <summary>The stock story the Commander picked, run as a chain of adventures.</summary>
    public D47.Core.Stories.StoryDirector? Stories { get; private set; }

    public AdventureCapability.AdventureDesk? AdventureDesk { get; private set; }

    public D47.Core.Conversation.LearnedPhrasesStore? LearnedPhrases { get; private set; }

    /// <summary>Fetches stock stories from the stories release.</summary>
    public StoryDownloader? StoryDownloads { get; private set; }

    /// <summary>Fetches stock codex pictures and lists the Commander's own.</summary>
    public CodexPictureStore? CodexPictures { get; private set; }

    public CodexPictureSet? CodexPictureSet { get; private set; }

    public D47.Core.Journal.RegionFirstBook? RegionFirsts { get; private set; }

    public D47.Core.Knowledge.GuardianLogStore? GuardianLogs { get; private set; }

    public D47.Core.Knowledge.MissionRouteBook? MissionRoutes { get; private set; }

    public ScreenshotSet? Screenshots { get; private set; }

    /// <summary>Fetches stock stories' average ratings and sends the Commander's votes.</summary>
    public StoryRatingClient? StoryRatings { get; private set; }

    /// <summary>The story bench's slots; null unless the bench is on.</summary>
    public D47.Core.Stories.StoryBench? StoryBench { get; private set; }

    private D47.Core.Interface.SpeakerPictures? _speakerPictures;

    /// <summary>Where a story cast member's picture is read, and the Commander's replacement kept.</summary>
    public D47.Core.Interface.SpeakerPictures SpeakerPictures => _speakerPictures ??= new(Files, Paths);

    /// <summary>The galaxy service, for the adventure editor to check a typed place against (Phase 47).</summary>
    public D47.Core.Knowledge.IGalaxyService? Galaxy { get; private set; }

    private VisitedStarsBook? _visitedStars;

    /// <summary>What the visited-systems list of the Commander with this FID says about a system. Reads a file.</summary>
    public VisitState Visit(string? frontierId, long systemAddress) =>
        _visitedStars?.Find(frontierId, systemAddress).State ?? VisitState.Unreadable;

    /// <summary>One system's full record, for the Search tab's System page.</summary>
    public D47.Core.Knowledge.IStarSystemService? StarSystems { get; private set; }

    /// <summary>The system names d47 holds, for the finder that picks them out of text (#156).</summary>
    public D47.Core.Knowledge.SystemsInPlay? SystemsInPlay { get; private set; }

    /// <summary>The desktop clipboard.</summary>
    public IClipboard? Clipboard { get; private set; }

    /// <summary>Where Elite writes its journals, for the adventure catch-up that walks them.</summary>
    public string? JournalDirectory { get; private set; }

    /// <summary>The walk back through older journals, which runs once the window is up (#148).</summary>
    public HistoryBackfill History { get; private set; } = null!;

    /// <summary>Every Commander in the journals, and the pick that changes which one d47 shows.</summary>
    public CommanderRoster Commanders { get; private set; } = null!;

    /// <summary>When the "is starting" line was written, for the line the window logs (#148).</summary>
    private long _startedLogging;

    /// <summary>Stops the walk, whether or not it has started.</summary>
    private readonly CancellationTokenSource _warming = new();

    private Task? _warmingUp;

    /// <summary>
    /// Reads the journal history off the startup path. Idempotent: a second call is handed the first
    /// call's task (#148).
    /// </summary>
    public Task WarmUp() => _warmingUp ??= Task.Run(() => History.Run(_warming.Token), _warming.Token);

    /// <summary>
    /// Waits for a cancelled walk to reach the end of the journal file it is on, so that teardown does not
    /// close the logging it writes through or race its write of the heard-names file (#148).
    /// </summary>
    private void StopWarmingUp()
    {
        if (_warmingUp is not { } walk)
        {
            return;
        }

        try
        {
            // One journal file, not the whole walk. Bounded, because a file that will not read must not
            // hold up the quit.
            if (!walk.Wait(TimeSpan.FromSeconds(5)))
            {
                _logger.LogWarning("The journal history walk did not stop within five seconds of being asked");
            }
        }
        catch (Exception ex) when (ex is OperationCanceledException or AggregateException)
        {
            // Cancelled before it started, or it reported its own failure when it ran.
        }
    }

    /// <summary>How long the window took to appear, measured from the line that opens the log (#148).</summary>
    public void ReportWindowUp() =>
        _logger.LogInformation(
            "Window is up {Seconds} seconds after d47 started",
            Math.Round(
                System.Diagnostics.Stopwatch.GetElapsedTime(_startedLogging).TotalSeconds,
                1));

    /// <summary>What the walk over older journals is doing, for the panel's startup row (#148).</summary>
    private void ShowHistory()
    {
        var saying = History.Pending
            ? $"Reading journal history ({(int)History.Elapsed.TotalSeconds} s)"
            : null;

        Avalonia.Threading.Dispatcher.UIThread.Post(() => Panel.StartupText = saying);
    }

    /// <summary>Describes the stored loadouts and rebuilds them (#128).</summary>
    internal LoadoutRescanner Rescanner { get; private set; } = null!;

    /// <summary>The systems this Commander has named (#488), for the panel page that lists, renames and
    /// deletes one (#490).</summary>
    private BookmarkStore? _bookmarks;

    /// <summary>The same store, for the panel page that lists, renames and deletes a bookmark (#490).</summary>
    public BookmarkStore? Bookmarks => _bookmarks;

    /// <summary>The systems each Commander pinned on the Galaxy map (#2788).</summary>
    public D47.Core.Knowledge.PinStore? Pins { get; private set; }

    public D47.Core.Knowledge.ExpeditionBook? Expeditions { get; private set; }

    public SurfaceMarks SurfaceMarks { get; private set; } = new();

    public D47.Core.Knowledge.EarlierFinds EarlierFinds { get; private set; } = new();

    /// <summary>Spansh's surveyed biology for each system asked this session.</summary>
    public D47.Core.Knowledge.SurveyedBiology SurveyedBiology { get; private set; } = new();

    /// <summary>Every phrase already in use, for the panel page's rename prompt (#490).</summary>
    public Func<IReadOnlyCollection<string>> BookmarkPhrasesTaken { get; private set; } = () => [];

    /// <summary>The last plan each planner produced (Phase 37).</summary>
    public D47.Core.Knowledge.RoutePlanBook? Plans { get; private set; }

    /// <summary>The routes each Commander saved from a plan's result.</summary>
    public D47.Core.Knowledge.SavedRouteBook? SavedRoutes { get; private set; }

    /// <summary>
    /// The last commodity answer (Phase 49), so the spoken one and the drawn one are one answer.
    /// </summary>
    public D47.Core.Knowledge.CommodityBoard Commodities { get; private set; } = new();

    /// <summary>
    /// The last shopping list for a construction site (Phase 50), on the same terms as <see
    /// cref="Commodities"/> and for the same reason.
    /// </summary>
    public D47.Core.Knowledge.SourcingBoard Sourcing { get; private set; } = new();

    /// <summary>The last best cargo search (#849), on the same terms as <see cref="Commodities"/>.</summary>
    public D47.Core.Knowledge.BestCargoBoard Cargo { get; private set; } = new();

    /// <summary>The last answer of each galaxy search kind.</summary>
    public D47.Core.Knowledge.GalaxySearchBoard GalaxySearches { get; private set; } = new();

    /// <summary>The galaxy searches each Commander has named, saved and forgotten on the search pages.</summary>
    public D47.Core.Knowledge.SavedSearchStore? SavedSearches { get; private set; }

    /// <summary>The last 25 galaxy searches each Commander has asked.</summary>
    public D47.Core.Knowledge.SearchHistory? SearchHistory { get; private set; }

    /// <summary>The signals the Commander's journals have shown.</summary>
    public D47.Core.Journal.SignalSightings? SignalSightings { get; private set; }

    /// <summary>Who the comms key reaches.</summary>
    public D47.Core.Conversation.CommsChannels? CommsChannels { get; private set; }

    private D47.App.Panel.CommsSelectionMemory? _commsSelection;

    /// <summary>Each Commander's arrivals, with their positions.</summary>
    public D47.Core.Journal.TravelLog? TravelLog { get; private set; }

    /// <summary>Which journal files hold each Commander's exploration events for each system.</summary>
    public D47.Core.Journal.OwnScanIndex? OwnScans { get; private set; }

    /// <summary>Speech models on disk, and the way to fetch one.</summary>
    public IModelStore Models { get; }

    /// <summary>
    /// Raised with something d47 is saying that no turn produced, so the transcript can carry it too.
    /// </summary>
    public event Action<string>? Said;

    /// <summary>
    /// Raised with something that happened to the conversation rather than something said in it — the
    /// core changing under it being the case this exists for.
    /// </summary>
    public event Action<string>? Noted;

    /// <summary>Raised on the tick thread with each command the Commander typed into Elite's local chat.</summary>
    public event Action<string>? ChatBoxCommand;

    /// <summary>
    /// Raised true when a core has been chosen and has not yet worked out what to say, and false when
    /// it has (Phase 12, "Anything that might take a moment says it is working").
    /// </summary>
    public event Action<bool>? PersonaSettling;

    /// <summary>Raised when the Commander's audio folder was re-read and the library replaced.</summary>
    public event Action? AudioReloaded;

    /// <summary>Raised on the tick thread when Elite's bindings were re-read.</summary>
    public event Action? BindsChanged;

    /// <summary>Raised on the thread that changed it when the story's hold on the Guardian cores changes.</summary>
    public event Action? CoreHoldChanged;

    private readonly BindsWatch _binds;

    private readonly OwnVoiceRecording _ownVoiceRecording;

    private readonly CustomVoiceDraft _customVoiceDraft;

    /// <summary>What the Custom voices page reads and drives.</summary>
    internal Settings.CustomVoicesEditing CustomVoiceEditing { get; }

    /// <summary>The Commander's own recorded voice, which Chatterbox speaks as <see cref="OwnVoice.VoiceId"/>.</summary>
    internal OwnVoice OwnVoice { get; }

    /// <summary>The Commander's custom Chatterbox voices, listed where a voice is picked and never drawn for anyone else.</summary>
    internal CustomVoices CustomVoices { get; }

    /// <summary>Compresses spoken clips for keeping, and reads them back.</summary>
    internal IClipCompressor ClipCompressor { get; }

    /// <summary>
    /// The one thing that presses a key in the game, held only so that shutting down lets go of
    /// whatever it is holding (#206).
    /// </summary>
    private readonly ScancodeInjector _gameInput;

    /// <summary>
    /// The controllers, for the one question the push-to-talk button has to ask outside the tick:
    /// whether the device list has stopped changing.
    /// </summary>
    public D47.Core.Hotas.IHotasReader? Controllers { get; private set; }

    public string Version { get; }

    /// <summary>Whether GitHub calls this build's Release a pre-release (#92).</summary>
    public D47.Core.Updates.ReleaseChannel Channel { get; internal set; }
        = D47.Core.Updates.ReleaseChannel.Unknown;

    /// <summary>For surfaces that need a logger of their own — the theme manager, so far.</summary>
    public ILoggerFactory Loggers => _loggerFactory;

    /// <summary>Set when settings could not be loaded.</summary>
    public string? StartupError { get; }

    public static AppHost Start()
    {
        var host = Start(startTicking: true);

        host.CheckMusic(host.Cues);

        return host;
    }

    /// <summary><see cref="Start"/> without starting the catalog refresh, the controller sampler or the tick driver (#79).</summary>
    internal static AppHost Compose() => Start(startTicking: false);

    private static AppHost Start(bool startTicking)
    {
        var late = new LateBound();

        var splash = Windowing.SplashScreen.Current;

        var foundations = ComposeFoundations();
        splash?.Reached(Windowing.BootStage.Foundations);
        var stores = ComposeStores(foundations, late);
        splash?.Reached(Windowing.BootStage.Stores);
        var loop = PrimeGameLoop(foundations, stores);
        splash?.Reached(Windowing.BootStage.GameLoop);
        var services = ComposeServices(foundations, stores, loop, late);
        splash?.Reached(Windowing.BootStage.Services);
        var registry = ComposeCapabilities(foundations, stores, loop, services, late);
        splash?.Reached(Windowing.BootStage.Capabilities);
        var crew = ComposeCrew(foundations, stores, services, registry, late);
        splash?.Reached(Windowing.BootStage.Crew);
        var host = ComposeHost(foundations, stores, loop, services, registry, crew, late);
        splash?.Reached(Windowing.BootStage.Host);
        RegisterHostTicks(host, foundations, stores, loop, services, registry, crew, late);
        StartRunning(host, foundations, loop, services, startTicking);
        splash?.Reached(Windowing.BootStage.Running);

        return host;
    }

    /// <summary>The names that address the ship's AI: the core's name, then "D47".</summary>
    private static IReadOnlyList<string> ShipAiNames(PersonaHost personas) =>
        [personas.Current.Name, ShipAiAddressing.CallSign];

    /// <summary>
    /// The ship AI's names, then every core's, for the transcriber to expect. Not names that address the ship
    /// AI: saying a core's name mid-sentence must not open a line.
    /// </summary>
    private static IReadOnlyList<string> NamesToHear(PersonaHost personas) =>
        [.. ShipAiNames(personas), .. PersonaCatalog.All.Select(core => core.Name)];

    private static FoundationParts ComposeFoundations()
    {
        var paths = AppPaths.ForRunningBuild();
        paths.EnsureCreated();
        var files = new DiskFileSystem();

        // **The version, not the stamp** (#92).
        var version = BuildInfo.Semantic;

        // Logging first, so everything below has somewhere to report a failure.
        var verbosity = new SerilogVerbosityControl();

        Log.Logger = LoggingSetup.Create(paths, verbosity);
        var loggerFactory = new SerilogLoggerFactory(Log.Logger);
        var logger = loggerFactory.CreateLogger<AppHost>();
        LegacyLogSweep.Run(files, paths.Logs, logger);

        // What the line the window logs measures from (#148).
        var startedLogging = System.Diagnostics.Stopwatch.GetTimestamp();

        // The earliest thing written, before settings, providers or the headset exist. The seconds cover
        // everything that ran before there was anywhere to log it.
        logger.LogInformation(
            "d47 {Version} is starting, {Seconds} seconds after the process did; data folder {Data}",
            version,
            Math.Round(StartupTimer.SinceProcessStart.TotalSeconds, 1),
            paths.Data);

        // Immediately after it, because the thing this catches makes every line below it a description of a
        // build that is not running (bugs.md, 2026-08-23).
        StaleBuildCheck.Report(logger, Environment.ProcessPath ?? string.Empty);

        var loadingStores = StartupTimer.Step("settings and stores");

        var store = new SettingsStore(paths, files, loggerFactory.CreateLogger<SettingsStore>());

        var loaded = new D47Settings();
        string? startupError = null;
        var settingsRefused = false;
        try
        {
            loaded = store.Load(
                !paths.IsTestDrive && D47.Core.Updates.ReleaseVersion.TryParse(version, out var published)
                    ? published
                    : null);
        }
        catch (SettingsLoadException ex)
        {
            loaded = store.Defaults();
            startupError = ex.Message;
            settingsRefused = true;
            logger.LogCritical(ex, "Settings could not be loaded; continuing on defaults");
        }

        // A key this build does not know is kept rather than refused (#368), so the startup message is now
        // the only place a typo shows: without it, a mistyped row would silently do nothing and the
        // protection that unmapped keys used to give would be gone.
        if (StartupProblems.UnknownKeys(paths.IsTestDrive, paths.SettingsFile, store.UnknownKeys) is { } kept)
        {
            startupError = startupError is null ? kept : $"{startupError} {kept}";
        }

        verbosity.Apply(loaded.Logging);

        var secrets = new SecretStore(
            paths,
            new DpapiSecretProtector(),
            files,
            loggerFactory.CreateLogger<SecretStore>());

        // A key stored for the retired community goal listing; nothing reads it now.
        secrets.Remove("inara.apiKey");

        // The last of the three defences (#368), and the floor under the other two: while the file stands
        // refused, a change is applied in memory and never written, so one toggled row cannot replace a
        // configuration d47 could not read with the defaults it fell back to.
        var settings = new SettingsService(
            store, secrets, loaded, loggerFactory.CreateLogger<SettingsService>(), settingsRefused);

        // From here a level change is live wherever it came from — panel, tool or settings file.
        verbosity.FollowSettings(settings);

        // Before anything reads a model default.
        var modelCatalog = new ModelCatalogCache(
            ModelCatalogSource.Shared,
            ModelCatalog.Embedded,
            files,
            Path.Combine(paths.Data, ModelCatalogCache.FileName),
            loggerFactory.CreateLogger<ModelCatalogCache>());

        modelCatalog.Load();

        var viewState = new ViewStateStore(paths, files, loggerFactory.CreateLogger<ViewStateStore>());

        return new FoundationParts
        {
            Files = files,
            Loaded = loaded,
            LoadingStores = loadingStores,
            Logger = logger,
            LoggerFactory = loggerFactory,
            ModelCatalog = modelCatalog,
            Paths = paths,
            Secrets = secrets,
            Settings = settings,
            StartedLogging = startedLogging,
            StartupError = startupError,
            Verbosity = verbosity,
            Version = version,
            ViewState = viewState,
        };
    }

    private static StoreParts ComposeStores(FoundationParts foundations, LateBound late)
    {
        var files = foundations.Files;
        var logger = foundations.Logger;
        var loggerFactory = foundations.LoggerFactory;
        var paths = foundations.Paths;
        var settings = foundations.Settings;
        var viewState = foundations.ViewState;

        var journalDirectory = ResolveJournalDirectory();

        // Sampling history, which is the one derived state that has to outlive a session: the spine tails the
        // newest journal, so a run begun yesterday is otherwise simply gone (Phase 18).
        var sampling = new SamplingStore(foundations.Data("sampling.json"), files, foundations.Log<SamplingStore>());

        sampling.Load();

        // Systems worth remarking on, in two files with two different characters (Phase 23).
        var lore = new LoreBook(new LoreStore(foundations.Data("lore.json"), files, foundations.Log<LoreStore>()));

        var loreVisits = new LoreVisits(foundations.Data("lore-visits.json"), files, foundations.Log<LoreVisits>());

        lore.Store.Poll();
        loreVisits.Load();

        // What every ship the Commander has flown was last seen holding, kept between sessions (#128).
        var loadouts = new LoadoutStore(foundations.Data("loadouts.json"), files, foundations.Log<LoadoutStore>());

        loadouts.Load();

        // Every suit and hand weapon the Commander owns, kept between sessions the same way (#293).
        var kit = new KitStore(foundations.Data("kit.json"), files, foundations.Log<KitStore>());

        kit.Load();

        // Every place this Commander has met, and what their transcriber gets wrong about them (#134).
        var heardNames = new HeardNamesStore(foundations.Data("heard-names.json"), files, foundations.Log<HeardNamesStore>());

        heardNames.Load();

        // What this Commander has taught d47 stands for a declared phrase, on a "did you mean" yes (#169).
        var learnedPhrases = new LearnedPhrasesStore(foundations.Data("phrases.json"), files, foundations.Log<LearnedPhrasesStore>());

        learnedPhrases.Load();

        // The systems this Commander has named, so they can be said back as a course (#488).
        var bookmarks = new BookmarkStore(foundations.Data("bookmarks.json"), files, foundations.Log<BookmarkStore>());

        bookmarks.Load();

        // The systems each Commander pinned on the Galaxy map (#2788).
        var pins = new D47.Core.Knowledge.PinStore(foundations.Data("pins.json"), files, foundations.Log<D47.Core.Knowledge.PinStore>());

        pins.Load();

        var savedSearches = new D47.Core.Knowledge.SavedSearchStore(foundations.Data("saved-searches.json"), files, foundations.Log<D47.Core.Knowledge.SavedSearchStore>());

        savedSearches.Load();

        var searchHistory = new D47.Core.Knowledge.SearchHistory(foundations.Data("search-history.json"), files, foundations.Log<D47.Core.Knowledge.SearchHistory>());

        searchHistory.Load();

        var squadronFactions = new D47.Core.Knowledge.SquadronFactions(foundations.Data("squadron-factions.json"), files, foundations.Log<D47.Core.Knowledge.SquadronFactions>());

        squadronFactions.Load();

        var campaigns = new D47.Core.Campaigns.CampaignStore(foundations.Data("campaigns.json"), files, foundations.Log<D47.Core.Campaigns.CampaignStore>());

        campaigns.Load();

        // Every run, not only behind the timers switch (#90).
        var journalReminders = new D47.Core.Reminders.JournalReminderStore(foundations.Data("journal-reminders.json"), files, foundations.Log<D47.Core.Reminders.JournalReminderStore>());

        journalReminders.Poll();

        var captainsLog = new D47.Core.CaptainsLog.CaptainsLogStore(foundations.Data("captains-log.json"), files, foundations.Log<D47.Core.CaptainsLog.CaptainsLogStore>());

        captainsLog.Load();

        var standingWarnings = new D47.Core.Callouts.StandingWarnings();

        var miningTargets = new D47.Core.Mining.MiningTargetStore(foundations.Data("mining.json"), files, foundations.Log<D47.Core.Mining.MiningTargetStore>());

        miningTargets.Load();

        var guardianLogs = new D47.Core.Knowledge.GuardianLogStore(foundations.Data("guardian-logs.json"), files, foundations.Log<D47.Core.Knowledge.GuardianLogStore>());

        guardianLogs.Load();

        var powerplayAssignments = new D47.Core.Powerplay.PowerplayAssignmentStore(foundations.Data("powerplay-assignments.json"), files, foundations.Log<D47.Core.Powerplay.PowerplayAssignmentStore>());

        powerplayAssignments.Load();

        var powerplayOrderStore = new D47.Core.Powerplay.PowerplayOrderStore(foundations.Data("powerplay-order.json"), files, foundations.Log<D47.Core.Powerplay.PowerplayOrderStore>());

        powerplayOrderStore.Load();

        // The Commander's ship builds (Phase 26), before the history walk that looks for the ships they name.
        var shipBuilds = new ShipBuildStore(foundations.Data("ships.json"), files, foundations.Log<ShipBuildStore>());

        shipBuilds.Poll();

        // The five walks back through older journal files, run together and after the window is up (#148): on
        // a data folder with no watermark the names walk reads every file in the folder, which is every first
        // run of a fresh install. Nothing here reads a journal until WarmUp asks it to.
        // Organic data analysed and not yet sold, rebuilt by the history walk below (#526).
        var exobiology = new D47.Core.Journal.ExobiologyLedger(foundations.Data("unsold-data.json"), files, foundations.Log<D47.Core.Journal.ExobiologyLedger>());

        exobiology.Load();

        // Bodies mapped with the DSS and not yet sold, rebuilt by the same walk (#527).
        var cartography = new D47.Core.Journal.CartographyLedger(foundations.Data("unsold-data.json"), files, foundations.Log<D47.Core.Journal.CartographyLedger>());

        cartography.Load();

        // Unpaid fines and bounties, rebuilt by the same walk (#639).
        var crimes = new D47.Core.Journal.OutstandingCrimes(
            files,
            loggerFactory.CreateLogger<D47.Core.Journal.OutstandingCrimes>());

        var activities = new D47.Core.Activities.ActivityLedger(files, foundations.Log<D47.Core.Activities.ActivityLedger>());

        var activityBars = new D47.Core.Adventures.ActivityBars(foundations.Data("activity-bars.json"), files, foundations.Log<D47.Core.Adventures.ActivityBars>());

        activityBars.Load();

        // Mail Elite also sends and d47 has not said, with its read watermark (#618).
        var mail = new D47.Core.Journal.MailLedger(foundations.Data(D47.Core.Journal.MailLedger.FileName), files, foundations.Log<D47.Core.Journal.MailLedger>());

        // Each Commander's possible region firsts, judged once and kept (#2590).
        var regionFirsts = new D47.Core.Journal.RegionFirstBook(foundations.Data(D47.Core.Journal.RegionFirstBook.FileName), files, foundations.Log<D47.Core.Journal.RegionFirstBook>());

        // The signals the Commander scans, rebuilt by the same walk and extended live.
        var signalSightings = new D47.Core.Journal.SignalSightings(
            files,
            loggerFactory.CreateLogger<D47.Core.Journal.SignalSightings>());

        // The trader types the Commander's own trades show, rebuilt by the same walk and extended live.
        var traderSightings = new D47.Core.Journal.TraderSightings(
            files,
            loggerFactory.CreateLogger<D47.Core.Journal.TraderSightings>());

        var friends = new D47.Core.Journal.FriendRoster();

        var commsChannels = new D47.Core.Conversation.CommsChannels();

        var commanderLog = new D47.Core.Journal.CommanderLog(
            files,
            loggerFactory.CreateLogger<D47.Core.Journal.CommanderLog>());

        var commanderErases = new D47.Core.Journal.CommanderErases(
            files,
            loggerFactory.CreateLogger<D47.Core.Journal.CommanderErases>());

        var travelLog = new D47.Core.Journal.TravelLog(
            files,
            loggerFactory.CreateLogger<D47.Core.Journal.TravelLog>());

        var fullyFound = new D47.Core.Journal.FullyFoundSystems(
            files,
            loggerFactory.CreateLogger<D47.Core.Journal.FullyFoundSystems>());

        var hulls = new D47.Core.Journal.HullHistory(
            files,
            loggerFactory.CreateLogger<D47.Core.Journal.HullHistory>());

        var ownScans = new D47.Core.Journal.OwnScanIndex(
            files,
            loggerFactory.CreateLogger<D47.Core.Journal.OwnScanIndex>());

        var history = new HistoryBackfill
        {
            Directory = journalDirectory,
            FileSystem = files,
            Loggers = loggerFactory,
            LoadoutFile = loadouts,
            WantedShips = () =>
            [
                .. shipBuilds.Builds
                    .Where(build => build.ShipId is not null)
                    .Select(build => (build.CommanderFid, build.ShipId.GetValueOrDefault())),
            ],
            KitFile = kit,
            NameFile = heardNames,
            Exobiology = exobiology,
            Cartography = cartography,
            Crimes = crimes,
            Activities = activities,
            Mail = mail,
            Signals = signalSightings,
            Traders = traderSightings,
            MetCommanders = commanderLog,
            Erases = commanderErases,
            Travel = travelLog,
            FullyFound = fullyFound,
            Hulls = hulls,
            OwnScans = ownScans,
            Step = StartupTimer.Step,
        };

        var gameState = new GameStateStore
        {
            Restore = sampling.For,

            // Null until the walk is done, and the priming tick then takes what the current journal takes;
            // RestoreLate offers these again once it is.
            //
            // The fleet cannot always be refolded from the newest journal: StoredShips is written only on
            // docking at a shipyard, and a session may contain no such docking — which is how a Commander
            // with eleven ships was shown the one they were sitting in.
            RestoreFleet = fid => history.Fleets?.GetValueOrDefault(fid),

            RestoreLocation = fid => history.Locations?.GetValueOrDefault(fid),

            // And Loadout describes one ship, so without this every parked ship's slots read as never seen
            // the moment the Commander swapped out of it.
            RestoreLoadouts = fid => history.Loadouts?.GetValueOrDefault(fid),

            // A suit bought and not worn since may be found only by the walk, not the file alone (#294).
            RestoreKit = fid => history.Kits?.GetValueOrDefault(fid),

            // And where the carrier was parked, so "where is my carrier" survives a restart.
            RestoreCarrier = fid => history.Carriers?.GetValueOrDefault(fid),

            // And the construction sites, which are otherwise unknown until the Commander docks at one again.
            RestoreColonisation = fid => history.Colonisation?.GetValueOrDefault(fid),

            // And the live missions' detail, which is on each accept however many sessions ago it was.
            RestoreMissions = fid => history.Missions?.GetValueOrDefault(fid),

            // And the names, so a failing lookup has something to match against on the very first question of
            // the session rather than after a few jumps.
            RestoreNames = fid => history.Names?.GetValueOrDefault(fid),

            // And faction reputation and engineer contributions, which Elite writes only where the faction is
            // present or the engineer is visited.
            RestoreEvidence = fid => history.Evidence?.GetValueOrDefault(fid),
            RestoreEngineers = fid => history.Engineers?.GetValueOrDefault(fid),
            RestoreTechBroker = fid => history.TechBroker?.GetValueOrDefault(fid),
            RestoreCrew = fid => history.Crews?.GetValueOrDefault(fid),
            RestoreHangars = fid => history.Hangars?.GetValueOrDefault(fid),
            RestoreSquadronFactions = fid => history.SquadronFactions?.GetValueOrDefault(fid),

            // And the merits earned for the Commander's Power earlier this cycle.
            RestoreCycleMerits = fid => history.CycleMerits?.GetValueOrDefault(fid),
            RestoreBgsWork = fid => history.BgsWork?.GetValueOrDefault(fid),
            RestoreStandings = fid => history.Standings?.GetValueOrDefault(fid),

            // And every kill, offered only once the walk is done so that a record is whole when it arrives.
            RestoreCombat = fid => history.State is HistoryState.Done
                ? history.Combat?.GetValueOrDefault(fid) ?? CombatRecord.None
                : null,

            RestoreSurfaceMining = fid => history.State is HistoryState.Done
                ? history.SurfaceMining?.GetValueOrDefault(fid) ?? SurfaceMiningSites.None
                : null,

            RestoreBiology = fid => history.State is HistoryState.Done
                ? history.Biology?.GetValueOrDefault(fid) ?? BiologyBodies.None
                : null,

            RestoreCreditLedger = fid => history.State is HistoryState.Done
                ? history.CreditLedgers?.GetValueOrDefault(fid) ?? CreditLedger.None
                : null,

            RestoreCodexLedger = fid => history.State is HistoryState.Done
                ? history.CodexLedgers?.GetValueOrDefault(fid) ?? CodexLedger.None
                : null,

            // And the credits the Commander's newest LoadGame reported, which a Commander picked while someone
            // else is in the game never folds.
            RestoreCredits = fid => history.Credits is { } credits && credits.TryGetValue(fid, out var held) ? held : null,
        };

        // The settings follow the shown Commander, picked or logged in.
        gameState.CommanderChanged += change =>
            settings.UseCommander(change.Current.FrontierId, change.Current.Name);

        // The two state files Elite rewrites in place.
        var status = new GameStatusReader(journalDirectory, files, loggerFactory.CreateLogger<GameStatusReader>());
        var route = new NavRouteReader(journalDirectory, files, loggerFactory.CreateLogger<NavRouteReader>());

        // A third of the same kind (Phase 38): what Elite says each module in the ship the Commander is
        // flying actually draws, engineering included.
        var modulePower = new ModulePowerReader(
            journalDirectory, files, loggerFactory.CreateLogger<ModulePowerReader>());

        // A third file of the same kind, and the markets read out of it (Phase 36).
        var marketBook = new D47.Core.Knowledge.MarketBook(foundations.Data("markets.json"), files, foundations.Log<D47.Core.Knowledge.MarketBook>());

        marketBook.Load();

        // And a fourth (Phase 37).
        var planBook = new D47.Core.Knowledge.RoutePlanBook(foundations.Data("route-plans.json"), files, foundations.Log<D47.Core.Knowledge.RoutePlanBook>(),
            () => gameState.Active?.Identity.FrontierId);

        planBook.Load();

        var savedRoutes = new D47.Core.Knowledge.SavedRouteBook(foundations.Data("saved-routes.json"), files, foundations.Log<D47.Core.Knowledge.SavedRouteBook>(),
            () => gameState.Active?.Identity.FrontierId);

        savedRoutes.Load();

        var expeditions = new D47.Core.Knowledge.ExpeditionBook(foundations.Data("expeditions.json"), files, foundations.Log<D47.Core.Knowledge.ExpeditionBook>(),
            () => gameState.Active?.Identity.FrontierId);

        expeditions.Load();

        var missionRoutes = new D47.Core.Knowledge.MissionRouteBook(foundations.Data("mission-route.json"), files, foundations.Log<D47.Core.Knowledge.MissionRouteBook>(),
            () => gameState.Active?.Identity.FrontierId);

        missionRoutes.Load();

        // In memory rather than loaded, unlike the plan book above: a commodity price is the thing here that
        // ages fastest, so one restored from disk would look current because it was saved rather than because
        // it is true (Phase 49).
        var commodityBoard = new D47.Core.Knowledge.CommodityBoard();
        var sourcingBoard = new D47.Core.Knowledge.SourcingBoard();
        var cargoBoard = new D47.Core.Knowledge.BestCargoBoard();
        var galaxySearchBoard = new D47.Core.Knowledge.GalaxySearchBoard();

        // The Community Goal supply search, saved once (#296), and the ledger of what its commodity has made
        // or lost.
        var communityGoalSearch = new D47.Core.Knowledge.CommunityGoalSearch
        {
            // Where the search measures from (#331): the live goal's own system, because a supply run is buy
            // near where you sell and that answer holds for the life of the goal.
            Board = () => gameState.Active?.CommunityGoals,
        };
        var commodityLedger = new D47.Core.Journal.CommodityLedger();

        // Where a nearest-first commodity search last sent the Commander (#325), so "set a course" and "set a
        // course and take us out" have something to act on without them repeating a system name they just
        // heard.
        var lastFoundSystem = new D47.Core.Conversation.LastFoundSystem();

        commodityLedger.FoldHistory(
            files,
            journalDirectory,
            DateTimeOffset.Now - D47.Core.Journal.CommodityLedger.Lookback,
            loggerFactory.CreateLogger<D47.Core.Journal.CommodityLedger>());

        var markets = new D47.Core.Knowledge.MarketReader(
            journalDirectory,
            marketBook,
            files,
            loggerFactory.CreateLogger<D47.Core.Knowledge.MarketReader>());

        // After the status reader, because the spine stamps a surface position onto events that carry none —
        // organic sampling is the whole reason (Phase 18).
        var journal = new JournalSpine(journalDirectory, files, gameState, loggerFactory, () => status.Current);

        // The Commander's checklist and the proposals waiting on it, in two files beside the executable
        // (Phase 17).
        var checklists = new ChecklistService(
            new ChecklistStore(foundations.Data("checklist.json"), files, foundations.Log<ChecklistStore>()),
            new ChecklistProposalStore(foundations.Data("checklist-proposals.json"), files, foundations.Log<ChecklistProposalStore>()),
            () => gameState.Active,

            // The chosen filter outlives the session, which is what was asked for on 2026-08-23.
            view => viewState.Save(viewState.Load() with
            {
                ChecklistFilter = view.Filter,
                ChecklistPartialGrades = view.IncludePartialGrades,
                PinnedEngineers = view.PinnedEngineers ?? [],
                PinsByCommander = view.PinsByCommander ?? new Dictionary<string, IReadOnlyList<int>>(),
            }),
            () => settings.Current.Checklists.RemoveFulfilled,
            () => DateTimeOffset.Now);

        // The engineer filter is a question about where the ship is, so the list is re-read when it moves
        // (#93).
        checklists.Follow(gameState);

        checklists.Restore(
            new ChecklistView(
                viewState.Load().ChecklistFilter ?? ChecklistService.Everything,
                viewState.Load().ChecklistPartialGrades,
                viewState.Load().PinnedEngineers,
                viewState.Load().PinsByCommander));

        // What d47 remembers about the Commander (Phase 31).
        var memories = new MemoryStore(foundations.Data("memories.json"), files, foundations.Log<MemoryStore>());

        memories.Poll();

        var memoryBook = new MemoryBook(
            memories,
            () => gameState.Active?.Identity.FrontierId,
            () => MemorySituation.Of(gameState.Active, status.Current));

        // The only thing in the phase that writes a memory nobody asked for, and the only producer of the
        // observed tier — without it that tier would be an enum member reachable by nothing.
        var memoryObserver = new MemoryObserver(memoryBook);

        // The standing directions the debrief pass drafts and the Commander adopts (#162).
        var directions = new StandingDirectionsStore(foundations.Data(DebriefWriteFence.FileName), files, foundations.Log<StandingDirectionsStore>());

        directions.Poll();

        var debriefBook = new DebriefBook(directions, () => gameState.Active?.Identity.FrontierId);

        // The withdrawn Habits feature's data file, deleted on every start with no repair flag (#84).
        var retiredHabits = Path.Combine(paths.Data, "habits.json");

        try
        {
            if (File.Exists(retiredHabits))
            {
                File.Delete(retiredHabits);
                logger.LogInformation(
                    "Habits was withdrawn; {Path} has been deleted", retiredHabits);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A file that cannot be deleted is a file nothing reads.
            logger.LogWarning(ex, "Could not delete the retired {Path}", retiredHabits);
        }

        // The Commander's long arcs (Phase 34).
        var goals = new D47.Core.Goals.GoalStore(foundations.Data("goals.json"), files, foundations.Log<D47.Core.Goals.GoalStore>());

        goals.Poll();

        // The story bench is a maintainer's tool for testing stories, on only while D47_STORY_BENCH is 1.
        var storyBenchOn = Environment.GetEnvironmentVariable("D47_STORY_BENCH") == "1";

        D47.Core.Stories.StoryBench.RemoveSlots(paths.Data, files);

        // The stories the Commander flies (Phase 47).
        var adventureStore = new D47.Core.Adventures.AdventureStore(
            foundations.Data("adventures.json"),
            files,
            loggerFactory.CreateLogger<D47.Core.Adventures.AdventureStore>());

        adventureStore.Poll();

        var messageStore = new D47.Core.Messages.MessageStore(foundations.Data("messages.json"), files, foundations.Log<D47.Core.Messages.MessageStore>(),
            new D47.Core.Messages.MessageClips(files, Path.Combine(paths.Data, "messages"), new DpapiSecretProtector()));

        var adventureBook = new D47.Core.Adventures.AdventureBook(
            adventureStore, loggerFactory.CreateLogger<D47.Core.Adventures.AdventureBook>());

        // Read before the catch-up in PrimeGameLoop: a place visited while the Commander had the story off is not remembered.
        var storyStore = D47.Core.Stories.StoryStore.Open(
            foundations.Data("story.json"),
            files,
            loggerFactory.CreateLogger<D47.Core.Stories.StoryStore>());

        var storyArchive = D47.Core.Stories.StoryChapterArchive.Open(
            files,
            foundations.Data("story-chapters.jsonl"),
            loggerFactory.CreateLogger<D47.Core.Stories.StoryChapterArchive>());

        var storyBench = storyBenchOn
            ? new D47.Core.Stories.StoryBench(
                paths.Data, files, storyStore, adventureStore, storyArchive, loggerFactory.CreateLogger<D47.Core.Stories.StoryBench>())
            : null;

        adventureBook.Silenced = (commander, id, at) => storyStore.Find(commander, id)?.WasOffAt(at) == true;

        // A hand edit, a Begin or an Abandon all arrive here; the book keeps what it can and asks for a walk
        // over the files when a stamp moved, which the adventures tick grants.
        adventureStore.Changed += adventureBook.Reconcile;

        var storyLogger = loggerFactory.CreateLogger<D47.Core.Stories.StoryCatalog>();

        D47.Core.Stories.StoryCatalog LoadStories() => D47.Core.Stories.StoryCatalog.Load(files, paths.Stories, storyLogger);

        var storyCatalog = LoadStories();

        var storyDownloads = new StoryDownloader(
            paths.Stories,
            () => settings.Current.Ui.StoryDownloads,
            loggerFactory.CreateLogger<StoryDownloader>());

        // Replaced before the Stories page redraws, because the page subscribes after this does.
        storyDownloads.Landed += () => storyCatalog = LoadStories();

        _ = storyDownloads.FetchMissing(storyStore.AllCurrentOrShelved()
            .Where(story => story.Format == D47.Core.Stories.Story.CurrentFormat)
            .Select(story => story.Id));

        var storyRatings = new StoryRatingClient(
            storyStore,
            () => settings.Current.Ui.StoryRatings,
            loggerFactory.CreateLogger<StoryRatingClient>());

        void SweepOrphanMessages() => messageStore.RemoveOrphans(
            key => D47.Core.Messages.MessageOwnership.Owned(key, adventureStore, storyStore));

        SweepOrphanMessages();
        adventureStore.Changed += SweepOrphanMessages;
        storyStore.Changed += SweepOrphanMessages;

        var goalMiner = new D47.Core.Goals.GoalMiner(
            files,
            loggerFactory.CreateLogger<D47.Core.Goals.GoalMiner>());

        var backfilling = 0;

        // Off the UI thread, because the pass is seconds long over hundreds of megabytes, and guarded because
        // the button is a press and a Commander who sees nothing happen presses it again.
        void BackfillGoals()
        {
            if (Interlocked.Exchange(ref backfilling, 1) == 1)
            {
                return;
            }

            _ = Task.Run(() =>
            {
                try
                {
                    goals.Record(goalMiner.Mine(journalDirectory, DateTimeOffset.Now));
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    logger.LogWarning(ex, "Could not read the journals for goals");
                }
                finally
                {
                    Interlocked.Exchange(ref backfilling, 0);
                }
            });
        }

        // Reads the same holder the callouts do, because the engineers arc delegates its "what do I do about
        // this today" to the unlock solver rather than growing a worse one.
        var goalBook = new D47.Core.Goals.GoalBook(
            goals,
            () => gameState.Active?.Identity.FrontierId,
            () => gameState.Active,
            checklists,
            () => late.Unlocks);

        var fight = new NearbyFight();
        var scenes = new SceneTracker();
        var handInOffer = new D47.Core.Conversation.HandInOffer();
        var neutronOffer = new D47.Core.Conversation.NeutronOffer();
        var passengerStop = new D47.Core.Conversation.PassengerStopOffer();
        var missionStop = new D47.Core.Conversation.MissionStopOffer();
        var storyClue = new D47.Core.Stories.StoryClueCallout(fight);
        var storyReaction = new D47.Core.Stories.StoryReactionCallout(fight);

        var callouts = ShippedCallouts.Build(
            new ShippedCallouts.Sources
            {
                Settings = settings,
                ChatterVariantOffset = (int)(SystemWallClock.Instance.UtcNow.ToUnixTimeSeconds() / 60 % 100_000),
                Loggers = loggerFactory,
                Checklists = checklists,
                CommanderLog = commanderLog,
                Hulls = hulls,
                Friends = friends,
                Lore = lore,
                LoreVisits = loreVisits,
                Adventures = adventureBook,
                ViewState = viewState,
                Ledger = commodityLedger,
                CommunityGoal = communityGoalSearch,
                GameState = gameState,
                Exobiology = exobiology,
                Cartography = cartography,
                Signals = signalSightings,
                Crimes = crimes,
                Fight = fight,
                Scenes = scenes,
                HandInOffer = handInOffer,
                NeutronOffer = neutronOffer,
                PassengerStop = passengerStop,
                MissionStop = missionStop,
                MarketBook = marketBook,
                PlanBook = planBook,
                Expeditions = expeditions,
                StoryClue = storyClue,
                StoryReaction = storyReaction,
                JournalReminders = journalReminders,
                GuardianLogs = guardianLogs,
                StandingWarnings = standingWarnings,
                MiningTargets = miningTargets,
                StoryOpening = commander => late.StoryOpening?.Invoke(commander) == true,
                BindingConflicts = () => late.Host?.BindingConflicts,
                MissingControllers = () => late.Host?._bindingErrors?.Current,
                PresetFallback = () => late.Host?._binds.Fallback,
                TraderType = id => traderSightings.TypeOf(id) ?? D47.Core.Knowledge.MaterialTraderTable.TypeOf(id),
            },
            DateTimeOffset.Now);

        // The modules start with the tick, after this is built.
        callouts.Add(new D47.Core.Modules.ModuleSpeechCallout(new D47.Core.Modules.ModuleSpeechSources
        {
            Lines = () => late.Host?._modules?.Host.Inbox.Drain<D47.Core.Modules.ModuleLine>() ?? [],
            Installed = () => late.Host?._modules?.Installed ?? [],
            Settings = () => settings.Current,
            AboardName = () => late.Host?.Personas.Current.Name ?? string.Empty,
            Cores = () => [.. D47.Core.Persona.PersonaCatalog.Stocked.Select(p => (p.Id, p.Name))],
            YourCores = () => late.Host is { } host ? [.. host.OwnPersonas.Cores.Select(c => (c.Id, c.Name))] : [],
            Characters = () => late.Host?.Characters.CharactersOf(gameState.Active?.Identity.FrontierId) ?? [],
        }));

        // Acting on the game without being asked (Phase 10, item 2).
        var autonomous = new AutonomousActionRunner(loggerFactory.CreateLogger<AutonomousActionRunner>())
            .Add(new HonkOnArrival(
                () => settings.Current.Actions.HonkOnArrival,
                () => late.Binds!(),
                () => late.Foreground!(),
                address => gameState.Active is { Identity.FrontierId: { } fid } && fullyFound.Contains(fid, address)));

        foundations.LoadingStores.Dispose();

        return new StoreParts
        {
            Activities = activities,
            ActivityBars = activityBars,
            AdventureBook = adventureBook,
            AdventureStore = adventureStore,
            Autonomous = autonomous,
            BackfillGoals = BackfillGoals,
            Bookmarks = bookmarks,
            Pins = pins,
            SurfaceMarks = new SurfaceMarks(),
            SavedSearches = savedSearches,
            SearchHistory = searchHistory,
            SquadronFactions = squadronFactions,
            Campaigns = campaigns,
            CampaignSystems = new D47.Core.Campaigns.FactionSystemsSeen(),
            CampaignFocus = new D47.Core.Campaigns.CampaignFocus(
                campaigns,
                () => late.Host?.CampaignFronts?.Snapshot,
                () => gameState.Active,
                () => late.Host?.BgsTick?.Last,
                () => SystemWallClock.Instance.UtcNow),
            Callouts = callouts,
            CargoBoard = cargoBoard,
            Cartography = cartography,
            Checklists = checklists,
            CommodityBoard = commodityBoard,
            CommodityLedger = commodityLedger,
            CommunityGoalSearch = communityGoalSearch,
            Crimes = crimes,
            DebriefBook = debriefBook,
            Exobiology = exobiology,
            Fight = fight,
            GalaxySearchBoard = galaxySearchBoard,
            GameState = gameState,
            GoalBook = goalBook,
            Goals = goals,
            HandInOffer = handInOffer,
            NeutronOffer = neutronOffer,
            PassengerStop = passengerStop,
            MissionStop = missionStop,
            HeardNames = heardNames,
            History = history,
            Journal = journal,
            JournalDirectory = journalDirectory,
            JournalReminders = journalReminders,
            CaptainsLog = captainsLog,
            Kit = kit,
            LastFoundSystem = lastFoundSystem,
            LearnedPhrases = learnedPhrases,
            Loadouts = loadouts,
            Lore = lore,
            LoreVisits = loreVisits,
            Mail = mail,
            RegionFirsts = regionFirsts,
            MarketBook = marketBook,
            Markets = markets,
            Memories = memories,
            SignalSightings = signalSightings,
            TraderSightings = traderSightings,
            CommanderLog = commanderLog,
            CommanderErases = commanderErases,
            Friends = friends,
            CommsChannels = commsChannels,
            TravelLog = travelLog,
            FullyFound = fullyFound,
            Hulls = hulls,
            GuardianLogs = guardianLogs,
            PowerplayAssignments = powerplayAssignments,
            PowerplayOrderStore = powerplayOrderStore,
            OwnScans = ownScans,
            MemoryBook = memoryBook,
            MemoryObserver = memoryObserver,
            MessageStore = messageStore,
            MiningTargets = miningTargets,
            ModulePower = modulePower,
            PlanBook = planBook,
            SavedRoutes = savedRoutes,
            Expeditions = expeditions,
            MissionRoutes = missionRoutes,
            Route = route,
            Sampling = sampling,
            Scenes = scenes,
            ShipBuilds = shipBuilds,
            SourcingBoard = sourcingBoard,
            StandingWarnings = standingWarnings,
            Status = status,
            StoryArchive = storyArchive,
            StoryBench = storyBench,
            StoryCatalog = () => storyCatalog,
            StoryClue = storyClue,
            StoryDownloads = storyDownloads,
            StoryReaction = storyReaction,
            StoryRatings = storyRatings,
            StoryStore = storyStore,
        };
    }

    private static bool EddnTestSchemas =>
#if DEBUG
        true;
#else
        BuildInfo.IsLocal;
#endif

    private static LoopParts PrimeGameLoop(FoundationParts foundations, StoreParts stores)
    {
        var files = foundations.Files;
        var loggerFactory = foundations.LoggerFactory;
        var gameState = stores.GameState;
        var journalDirectory = stores.JournalDirectory;

        var eddn = new D47.Knowledge.EddnUploader(
            () => foundations.Settings.Current.Contribution.Eddn,
            loggerFactory.CreateLogger<D47.Knowledge.EddnUploader>());
        eddn.Start();

        var uploaderIds = new D47.Core.Contribution.EddnUploaderIds(files, foundations.Paths.EddnUploadersFile);
        var eddnContribution = new D47.Core.Contribution.EddnContribution(
            new D47.Core.Contribution.EddnComposer(
                () => gameState.InGame?.Identity.FrontierId is { Length: > 0 } frontierId ? uploaderIds.For(frontierId) : null,
                BuildInfo.Semantic,
                () => files.ReadText(Path.Combine(journalDirectory, "Market.json")),
                useTestSchemas: EddnTestSchemas,
                readOutfitting: () => files.ReadText(Path.Combine(journalDirectory, "Outfitting.json")),
                readNavRoute: () => files.ReadText(Path.Combine(journalDirectory, "NavRoute.json")),
                statusBodyName: () => stores.Status.Current.BodyName),
            eddn,
            () => foundations.Settings.Current.Contribution.Eddn);

        // The ~4-10 Hz loop.
        var tick = new TickLoop(loggerFactory.CreateLogger<TickLoop>());

        var journalTick = new JournalTick(new JournalTick.Sources
        {
            Journal = stores.Journal,
            GameState = gameState,
            History = stores.History,
            Status = stores.Status,
            Route = stores.Route,
            ModulePower = stores.ModulePower,
            Markets = stores.Markets,
            Eddn = eddnContribution,
            Checklists = stores.Checklists,
            CommodityLedger = stores.CommodityLedger,
            Exobiology = stores.Exobiology,
            Cartography = stores.Cartography,
            Crimes = stores.Crimes,
            Activities = stores.Activities,
            SignalSightings = stores.SignalSightings,
            TraderSightings = stores.TraderSightings,
            CommanderErases = stores.CommanderErases,
            Friends = stores.Friends,
            CommanderLog = stores.CommanderLog,
            TravelLog = stores.TravelLog,
            FullyFound = stores.FullyFound,
            Hulls = stores.Hulls,
            OwnScans = stores.OwnScans,
            Mail = stores.Mail,
            PlanBook = stores.PlanBook,
            Expeditions = stores.Expeditions,
            MissionRoutes = stores.MissionRoutes,
            Fight = stores.Fight,
            Scenes = stores.Scenes,
            Callouts = stores.Callouts,
            Autonomous = stores.Autonomous,
            Sampling = stores.Sampling,
            Loadouts = stores.Loadouts,
            Kit = stores.Kit,
            Lore = stores.Lore,
            LoreVisits = stores.LoreVisits,
            RegionFirsts = stores.RegionFirsts,
        });

        // History is adopted directly after the fold, so every subscriber registered after it reads the adopted
        // state on the same tick.
        tick.Add("journal", journalTick.Fold);
        tick.Add("journal history", journalTick.AdoptHistory);
        tick.Add("commander pick", journalTick.TakePicks);

        // Every Commander's screenshots are copied; the place they fall back to is the shown Commander's, and none
        // while Elite runs another.
        var screenshots = new ScreenshotConverter(files, EliteScreenshot.Folder(), loggerFactory.CreateLogger<ScreenshotConverter>(), RecycleFileSilently);

        tick.Add("screenshots", context => screenshots.Observe(
            journalTick.Events,
            context.IsFirst,
            foundations.Settings.Current.Screenshots.Convert,
            foundations.Settings.Current.Screenshots.DeleteOriginal,
            gameState.IsOffDuty ? JournalLocation.Unknown : gameState.Active?.Location ?? JournalLocation.Unknown,
            gameState.IsOffDuty ? null : gameState.Active));

        // The pictures "take a picture" kept in data\captures join the screenshots, once, while converting is on.
        if (foundations.Settings.Current.Screenshots.Convert)
        {
            var screenshotsLogger = loggerFactory.CreateLogger<ScreenshotConverter>();

            _ = Task.Run(() =>
            {
                try
                {
                    var moved = D47.Core.Interface.ScreenshotFolder.MoveCaptures(files, foundations.Paths.Captures, screenshots.Target);

                    if (moved > 0)
                    {
                        screenshotsLogger.LogInformation("Moved {Count} pictures from the captures folder into {Folder}", moved, screenshots.Target);
                    }

                    if (files.Enumerate(foundations.Paths.Captures, "capture-*.jpg").Count is > 0 and var left)
                    {
                        screenshotsLogger.LogWarning("{Count} pictures in the captures folder could not be moved", left);
                    }
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    screenshotsLogger.LogWarning(ex, "The pictures in the captures folder could not be moved");
                }
            });
        }

        // A story under way is caught up before the priming tick replays the current session (Phase 47): the
        // walk is bounded to the files since the earliest acceptance, so with nothing under way it reads
        // nothing, and a beat that fired while d47 was closed is in the standing before the first live event
        // arrives.
        stores.AdventureBook.CatchUp(D47.Core.Adventures.AdventureBook.FilesToWalk(files, journalDirectory, stores.AdventureBook.EarliestAcceptance()));

        // The only thing that presses a key in the game. Checked before the priming tick: the journal subscriber
        // reads whether Elite runs on that tick and on the first live tick, before "ambience" checks again.
        var eliteWindow = StartupTimer.Time(
            "Elite window", () => new EliteWindow(loggerFactory.CreateLogger<EliteWindow>()));

        gameState.GameRunning(eliteWindow.IsRunning);

        // Primed synchronously before anything reads game state, so a journal already on disk when d47 starts
        // is answered correctly, backlog and all — and so the panel's first status is not a race against the
        // first timer tick.
        using (StartupTimer.Step("priming tick"))
        {
            tick.Tick(DateTimeOffset.Now);
        }

        foundations.Logger.LogInformation(
            "Journal folder {Directory}; tailing {File}",
            journalDirectory,
            stores.Journal.CurrentFile ?? "(none found)");

        return new LoopParts
        {
            Feed = journalTick,
            Tick = tick,
            Eddn = eddn,
            EliteWindow = eliteWindow,
        };
    }

    private static ServiceParts ComposeServices(FoundationParts foundations, StoreParts stores, LoopParts loop, LateBound late)
    {
        var files = foundations.Files;
        var loggerFactory = foundations.LoggerFactory;
        var paths = foundations.Paths;
        var settings = foundations.Settings;
        var checklists = stores.Checklists;
        var gameState = stores.GameState;

        // Availability and spend exist before the registry because capabilities report on them; the provider
        // itself is built afterwards, from settings, by ApplyLlmSettings.
        var llmAvailability = new LlmAvailabilityState(providerConfigured: false);

        // The history behind the running totals.
        var spendLedger = StartupTimer.Time(
            "spend ledger",
            () => new SpendLedger(
                paths.SpendFile,
                files,
                SystemWallClock.Instance,
                loggerFactory.CreateLogger<SpendLedger>()));

        var spend = new SpendTracker(spendLedger);

        // Clocks, timers and alarms (Phase 24): null unless this run was started with the switch (#90).
        var timersAndAlarms = Timekeeping.TimersAndAlarms.Create(paths, files, loggerFactory);

        // The fleet joined to the builds.
        var shipPlans = new ShipPlanService(stores.ShipBuilds, checklists, () => gameState.Active);

        // Which core flies which ship (Phase 35).
        var shipCoreStore = StartupTimer.Time(
            "ship cores",
            () =>
            {
                var store = new ShipCoreStore(foundations.Data("ship-cores.json"), files, foundations.Log<ShipCoreStore>());
                store.Poll();
                return store;
            });

        var shipCores = new ShipCoreService(shipCoreStore, () => gameState.Active);

        // And the same arrangement on foot (Phase 27).
        var onFootBuilds = StartupTimer.Time(
            "on-foot builds",
            () =>
            {
                var store = new D47.Core.Loadout.OnFootBuildStore(foundations.Data("on-foot.json"), files, foundations.Log<D47.Core.Loadout.OnFootBuildStore>());
                store.Poll();
                return store;
            });

        var onFootPlans = new D47.Core.Loadout.OnFootPlanService(
            onFootBuilds, checklists, () => gameState.Active, () => stores.Kit.All);

        // The engineer solver (Phase 28).
        var unlocks = new D47.Core.Engineers.EngineerPlanService(
            stores.ShipBuilds, onFootBuilds, checklists, () => gameState.Active);

        // The goal book reads it through the holder.
        late.Unlocks = unlocks;

        var clipboard = new DesktopClipboard(loggerFactory.CreateLogger<DesktopClipboard>());

        var wake = new WakeWordGate();

        var wording = new LearnedWording(
            stores.HeardNames,
            stores.LearnedPhrases,
            () => gameState.Active?.Identity.FrontierId,
            () => late.Host?.ReservedPhrases ?? [],
            () => DateTimeOffset.Now);

        // The conversation about each build's plan (#570). Late-bound to the turn loop through `late.Host`.
        var buildAdvisor = new ShipPlanAdvisor(
            () => late.Host?.Turns.Provider,
            () => late.Host?.Turns.HighModel,
            () => late.Host?.Personas.RenderBlock(settings.Current.Llm.PersonalityEnabled),
            () => CommanderStory.Compose(settings.Current.Llm.CharacterSheet, settings.Current.Llm.AboutMe, withStory: false),
            () => gameState.Active,
            spend,
            PriceTable.Default,
            loggerFactory.CreateLogger<ShipPlanAdvisor>());

        var buildTalk = new BuildTalk(shipPlans, buildAdvisor.AdviseAsync, () => SystemWallClock.Instance.UtcNow)
        {
            TurnSource = () => late.Host?.Turns.Source ?? InputSource.Spoken,
        };

        // A session, written up (Phase 33).
        var logbook = new D47.Core.Logbook.LogbookBook(
            new D47.Core.Logbook.LogFolder(foundations.Data(D47.Core.Logbook.LogFolder.FolderName), files, foundations.Log<D47.Core.Logbook.LogFolder>(),
                () => gameState.Active?.Identity.FrontierId),
            new D47.Core.Logbook.LogDigestBuilder(files, loggerFactory.CreateLogger<D47.Core.Logbook.LogDigestBuilder>(), stores.RegionFirsts),
            new D47.Core.Logbook.LogWriter(loggerFactory.CreateLogger<D47.Core.Logbook.LogWriter>()),
            () => settings.Current.Logbook,

            // Read at the moment a log is asked for rather than captured now, because a Commander who has
            // been flying since launch has journals here that did not exist then.
            () => JournalsOnDisk(foundations.Files, stores.JournalDirectory, foundations.Logger),
            () => DateTimeOffset.Now,

            // The provider, the model and the persona as they are at this instant.
            () => new D47.Core.Logbook.LogbookContext
            {
                Provider = late.Host?.Turns.Provider,
                Model = late.Host?.Turns.Model,
                PersonalityEnabled = settings.Current.Llm.PersonalityEnabled,
                Persona = late.Host?.Personas.RenderBlock(settings.Current.Llm.PersonalityEnabled),

                // Both halves.
                AboutMe = CommanderStory.Compose(
                    settings.Current.Llm.CharacterSheet, settings.Current.Llm.AboutMe, withStory: true),
                Ledger = spendLedger,
                Version = foundations.Version,
                FrontierId = gameState.Active?.Identity.FrontierId,
            },
            loggerFactory.CreateLogger<D47.Core.Logbook.LogbookBook>(),
            () =>
            {
                var frontierId = gameState.Active?.Identity.FrontierId;

                return D47.Core.Logbook.LogStoryBeat.From(
                    stores.AdventureBook.Standings(frontierId), id => stores.StoryStore.Find(frontierId, id), stores.StoryArchive.For(frontierId));
            },
            frontierId => frontierId is null ? [] : stores.CaptainsLog.For(frontierId));

        // Audio comes up before the registry because the speech capability's settings rows read the bed names
        // and the device list from it.
        var dropsLogger = loggerFactory.CreateLogger<FolderAudioSource>();
        var cueLogger = loggerFactory.CreateLogger<CueLibrary>();
        var cues = StartupTimer.Time(
            "cue library", () => LoadCues(paths, files, settings.Current.Ui.MusicLibrary, dropsLogger, cueLogger));

        var audioSink = new WasapiAudioSink(loggerFactory.CreateLogger<WasapiAudioSink>());
        var audio = new AudioArbiter(audioSink, loggerFactory.CreateLogger<AudioArbiter>()).Start();
        var voice = new VoicePipeline(audio, () => late.Host!.Cues, loggerFactory)
        {
            // What a voice is called, for the log line that says who spoke (remediation.md 10, item 9).
            VoiceName = id => id is { Length: > 0 } ? late.Host?.Speech.VoiceNameFor(id) : null,
            PaidCallsStopped = () => late.Host is { PaidCallsStopped: true },
        };

        // The loop settles back to idle when the arbiter goes quiet rather than when the turn returns,
        // because the turn returns while the reply is still being spoken.
        audio.ActivityChanged += voice.Settle;

        // Off unless D47_RECORD_AUDIO=1 (#164).
        var recording = Recording.AudioRecorder.Create(
            paths,
            () => DateTimeOffset.Now,
            loggerFactory.CreateLogger<Recording.AudioRecorder>());

        if (recording is not null)
        {
            recording.Watch(audio, audioSink.ReferenceTap);

            // What each sentence was rendered by — the provider, the voice and, for the local voice, the
            // phonemes.
            voice.Synthesised = recording.Noted;
        }

        // A track ending is how the next one is asked for.
        audio.MusicFinished += () => late.Host?.Music.TrackFinished();

        try
        {
            using var opening = StartupTimer.Step("audio output");

            audioSink.Open(foundations.Loaded.Speech.OutputDevice);
        }
        catch (Exception ex)
        {
            // No audio output is a capability being off, not a startup failure. d47 stays fully usable in
            // text (Phase 3, "Capabilities as state, not guard").
            foundations.Logger.LogError(ex, "No audio output could be opened; D47 will be silent");
        }

        // Listening.
        var models = new HttpModelStore(paths, loggerFactory.CreateLogger<HttpModelStore>());
        var transcriber = StartupTimer.Time("transcriber", () => new LocalTranscriber(loggerFactory));
        var gate = new ListenGate(
            WasapiMicrophone.SampleRate,
            loggerFactory.CreateLogger<ListenGate>(),
            new FallbackVoiceDetector(
                new VoiceActivityDetector(WasapiMicrophone.SampleRate),
                loggerFactory.CreateLogger<FallbackVoiceDetector>()));

        // Between the microphone and the gate, consuming the arbiter's render reference tap rather than a
        // loopback capture.
        var echo = StartupTimer.Time(
            "echo canceller",
            () => new EchoCanceller(
                gate,
                audioSink.ReferenceTap,
                WasapiMicrophone.SampleRate,
                loggerFactory.CreateLogger<EchoCanceller>()));

        // Whether d47 is currently audible, which the gate needs only when nothing is cancelling it:
        // uncancelled, a hands-free mode with speakers is a loop where d47 hears itself, transcribes itself
        // and answers itself.
        audio.ActivityChanged += activity => gate.FarEndActive = activity.Channel is not null;

        var microphone = new WasapiMicrophone(echo, loggerFactory.CreateLogger<WasapiMicrophone>());
        var pushToTalk = new PushToTalkKey(loggerFactory.CreateLogger<PushToTalkKey>());

        // The stick's half of push-to-talk, and the two of them as one gate (Phase 53).
        var pushToTalkButton = new D47.Core.Hotas.BoundButton();
        var sources = new D47.Core.Hotas.PushToTalkSources();

        var eliteWindow = loop.EliteWindow;

        // The input trace's stills and the pictures of the screen, from one capture. Nothing touches Direct3D
        // until the first still.
        var screenCapture = new Diagnostics.HeadsetEyeCapture(
            () => late.Host?.Vr?.Session,
            () => eliteWindow.ProcessId,
            new Diagnostics.EliteWindowCapture(
                () => eliteWindow.Handle,
                Diagnostics.InputTraceWriter.StillWidth,
                loggerFactory.CreateLogger<Diagnostics.EliteWindowCapture>()),
            Diagnostics.InputTraceWriter.StillWidth,
            loggerFactory.CreateLogger<Diagnostics.HeadsetEyeCapture>(),
            () => late.Host?.Vr?.Layer);

        // Off unless D47_TRACE_INPUT=1 or --trace-input (#365).
        var inputTrace = Diagnostics.InputTraceWriter.Create(
            paths,
            files,
            () => DateTimeOffset.Now,
            () => stores.Status.Current,
            () => loop.Feed.EliteMusic.Track,
            screenCapture,
            loggerFactory.CreateLogger<Diagnostics.InputTraceWriter>());

        // With the status alongside the window (#242): running and in front are not the same as in the game,
        // and the injector is the one place the difference is enforced.
        var injector = new ScancodeInjector(
            eliteWindow, loggerFactory.CreateLogger<ScancodeInjector>(), () => stores.Status.Current, inputTrace);

        // Nothing is pressed in a game running a Commander other than the one shown.
        var gameInput = new OffDutyGameInput(injector, gameState);

        // Named copies of the bindings. Saving and loading work while Elite runs.
        var bindingProfiles = new BindingProfiles(
            BindsResolver.DefaultBindingsDirectory(),
            paths.BindingProfiles,
            () => eliteWindow.IsRunning,
            loggerFactory.CreateLogger<BindingProfiles>());

        // Read at startup and re-read when Elite rewrites it.
        var binds = StartupTimer.Time(
            "bindings",
            () => new BindsWatch(
                files,
                BindsResolver.DefaultBindingsDirectory(),
                EliteInstallations(),
                loggerFactory.CreateLogger<AppHost>())
            {
                ProfileLoads = () => bindingProfiles.Loads,
                SavedProfiles = () => bindingProfiles.Names,
                HoldsCurrentSet = bindingProfiles.HoldsCurrentSet,
            });

        late.Binds = () => binds.Current;
        late.Foreground = () => gameInput.IsGameForeground;

        // The Commander's own macros, beside the executable like everything else d47 writes.
        var macros = new MacroStore(foundations.Data("macros.json"), files, foundations.Log<MacroStore>());

        // What d47 last offered to put on the clipboard.
        var clipboardOffer = new D47.Core.Conversation.ClipboardOffer();

        // The Commander's HOTAS switches, in the same shape and beside the same executable (Phase 21).
        var switches = new SwitchStore(foundations.Data("switches.json"), files, foundations.Log<SwitchStore>());

        // The constructor only: the controllers are first listed on the sampler thread.
        var controllers = StartupTimer.Time(
            "controllers", () => new HidControllers(loggerFactory.CreateLogger<HidControllers>()));
        var headsetView = new D47.Vr.VirtualDesktopView();
        var reconciler = new SwitchReconciler(loggerFactory.CreateLogger<SwitchReconciler>(), headsetView);
        var chordSender = new ChordSender(loggerFactory.CreateLogger<ChordSender>());
        var mainWindowLogger = loggerFactory.CreateLogger<AppHost>();
        var headsetKey = new HeadsetViewKey(
            headsetView,
            loggerFactory.CreateLogger<HeadsetViewKey>(),
            chordSender,
            eliteWindow,
            () => ForegroundWindow.Raise(late.Host?.MainWindowHandle ?? 0, "d47", mainWindowLogger));

        // What the tick reads the controllers through, so no tick calls into hid.dll.
        var sampledControllers = new ControllerSampler(
            controllers, loggerFactory.CreateLogger<ControllerSampler>());

        var cancellation = new TurnCancellation(loggerFactory.CreateLogger<TurnCancellation>());

        // The cores the Commander wrote, beside the executable and polled like the macros above
        // (remediation.md 11, item 9).
        var ownPersonas = new OwnPersonaStore(foundations.Data("personas.json"), files, foundations.Log<OwnPersonaStore>());

        ownPersonas.Poll();

        PersonaCatalog.Own = () => [.. ownPersonas.Cores.Select(core => core.AsPersona())];

        // Built before the registry, because the persona capability declares settings rows from it and which
        // rows exist has to be settled before registration — descriptors are registered once and never
        // mutated.

        var guardianCores = new GuardianCores(() =>
            stores.StoryStore.Current(gameState.Active?.Identity.FrontierId)?.CoreHold ?? CoreHold.None);

        var personas = new PersonaHost(
            PersonaCatalog.Resolve(settings.Current.Persona.Id),
            new ViewStateIntroductions(foundations.ViewState),
            guardianCores,
            () => gameState.Active?.Identity.FrontierId);

        // When the Commander was last understood.
        var heardAt = new StrongBox<DateTimeOffset?>(null);

        // Off unless D47_COVERAGE=1.
        var coverage = D47.App.Coverage.CoverageRecorder.Create(
            paths,
            files,
            () => DateTimeOffset.Now,
            loggerFactory.CreateLogger<D47.App.Coverage.CoverageRecorder>());

        var galaxy = new D47.Core.Knowledge.GalaxySearchNames(new D47.Core.Knowledge.ShipStockCheck(
            new D47.Core.Knowledge.StationPowerFilter(
                new D47.Core.Knowledge.TraderTypeCorrection(
                    new D47.Knowledge.SpanshGalaxyService(loggerFactory.CreateLogger<D47.Knowledge.SpanshGalaxyService>()),
                    id => stores.TraderSightings.TypeOf(id) ?? D47.Core.Knowledge.MaterialTraderTable.TypeOf(id)),
                () => gameState.Active?.Pledge),
            new D47.Knowledge.EdsmShipyardStock(loggerFactory.CreateLogger<D47.Knowledge.EdsmShipyardStock>()),
            loggerFactory.CreateLogger<D47.Core.Knowledge.ShipStockCheck>()));

        var visitedStars = new VisitedStarsBook(VisitedStarsCache.DefaultFolder(), files);
        var signalIndexStore = new D47.App.Panel.SignalIndexStore(
            paths.Signals,
            files,
            () => DateTimeOffset.UtcNow,
            loggerFactory.CreateLogger<D47.App.Panel.SignalIndexStore>());
        var rareIndexStore = new D47.App.Panel.RareIndexStore(
            paths.Rares,
            files,
            () => DateTimeOffset.UtcNow,
            loggerFactory.CreateLogger<D47.App.Panel.RareIndexStore>());
        var commodityIndexStore = new D47.App.Panel.CommodityIndexStore(
            paths.Commodities,
            files,
            () => DateTimeOffset.UtcNow,
            loggerFactory.CreateLogger<D47.App.Panel.CommodityIndexStore>());

        var starSystems = new D47.Knowledge.SpanshStarSystemService(
            loggerFactory.CreateLogger<D47.Knowledge.SpanshStarSystemService>());

        var routePlanner = new D47.Knowledge.SpanshRouteService(
            loggerFactory.CreateLogger<D47.Knowledge.SpanshRouteService>());

        // Where a named commodity's prices come from since #350: a live EDDN-fed index, applied as each
        // message arrives, rather than the station index's market figures — which ran hours and sometimes
        // weeks behind during a Community Goal rush and sent the Commander to a station that had already been
        // emptied.
        var commodities = new D47.Knowledge.ArdentCommodityService(
            loggerFactory.CreateLogger<D47.Knowledge.ArdentCommodityService>());

        // d47's own trade planner (Phase 36).
        var tradePlanner = new D47.Knowledge.SpanshTradePlanService(
            loggerFactory.CreateLogger<D47.Knowledge.SpanshTradePlanService>(),
            commodities,
            stores.MarketBook,
            pledge: () => gameState.Active?.Pledge);

        var buildingRegistry = StartupTimer.Step("capability registry");

        var ownVoice = new OwnVoice(paths.Data, files, new DpapiSecretProtector());
        var customVoices = new CustomVoices(paths.Data, files, new DpapiSecretProtector());
        var speech = new SpeechClients(
            settings,
            foundations.Secrets,
            loggerFactory,
            paths,
            files,
            personas,
            voice,
            audio,
            ownVoice,
            customVoices);

        var auditions = new VoiceAuditions(speech, audio, settings, personas, speech.LocalClient);

        // Built once and shared with TurnLoop, so the drill capability (#168) opens an offer TurnLoop
        // itself reads, rather than one nobody looks at.
        var offers = new OfferWindow();

        var storySwitch = new AdventureCapability.StorySwitch();
        var endingAnswer = new AdventureCapability.EndingAnswer();
        var storyRecapper = new AdventureCapability.StoryRecapper();
        var beatRefusal = new AdventureCapability.BeatRefusal();
        var objectiveMark = new AdventureCapability.ObjectiveMark();
        var storyChoice = new AdventureCapability.StoryChoice();
        var objectiveCourse = new AdventureCapability.ObjectiveCourse();
        var objectiveSteps = new AdventureCapability.ObjectiveSteps();
        var adventureDesk = new AdventureCapability.AdventureDesk();
        var canonn = new D47.Knowledge.CanonnBiologyService(loggerFactory.CreateLogger<D47.Knowledge.CanonnBiologyService>());

        return new ServiceParts
        {
            CommunityBiology = canonn,
            RegionFirstReport = canonn,
            EarlierFinds = new D47.Core.Knowledge.EarlierFinds(),
            SurveyedBiology = new D47.Core.Knowledge.SurveyedBiology(),
            AdventureDesk = adventureDesk,
            Audio = audio,
            AudioSink = audioSink,
            Auditions = auditions,
            BeatRefusal = beatRefusal,
            BindingProfiles = bindingProfiles,
            Binds = binds,
            BuildTalk = buildTalk,
            BuildingRegistry = buildingRegistry,
            Cancellation = cancellation,
            Clipboard = clipboard,
            ClipboardOffer = clipboardOffer,
            Controllers = controllers,
            Coverage = coverage,
            CueLogger = cueLogger,
            Cues = cues,
            CustomVoices = customVoices,
            DropsLogger = dropsLogger,
            Echo = echo,
            EliteWindow = eliteWindow,
            EndingAnswer = endingAnswer,
            StoryRecapper = storyRecapper,
            Galaxy = galaxy,
            GameInput = gameInput,
            Gate = gate,
            HeadsetKey = headsetKey,
            Chords = chordSender,
            HeardAt = heardAt,
            Injector = injector,
            InputTrace = inputTrace,
            LlmAvailability = llmAvailability,
            Logbook = logbook,
            Macros = macros,
            Microphone = microphone,
            Models = models,
            ObjectiveMark = objectiveMark,
            Offers = offers,
            OnFootBuilds = onFootBuilds,
            OnFootPlans = onFootPlans,
            OwnPersonas = ownPersonas,
            OwnVoice = ownVoice,
            Personas = personas,
            PushToTalk = pushToTalk,
            PushToTalkButton = pushToTalkButton,
            Reconciler = reconciler,
            Recording = recording,
            RoutePlanner = routePlanner,
            SampledControllers = sampledControllers,
            ScreenCapture = screenCapture,
            ShipCoreStore = shipCoreStore,
            ShipCores = shipCores,
            ShipPlans = shipPlans,
            Sources = sources,
            Speech = speech,
            Spend = spend,
            SpendLedger = spendLedger,
            StarSystems = starSystems,
            VisitedStars = visitedStars,
            SignalIndexStore = signalIndexStore,
            RareIndexStore = rareIndexStore,
            CommodityIndexStore = commodityIndexStore,
            StorySwitch = storySwitch,
            StoryChoice = storyChoice,
            ObjectiveCourse = objectiveCourse,
            ObjectiveSteps = objectiveSteps,
            Switches = switches,
            TimersAndAlarms = timersAndAlarms,
            TradePlanner = tradePlanner,
            Transcriber = transcriber,
            Unlocks = unlocks,
            Voice = voice,
            Wake = wake,
            Wording = wording,
        };
    }

    private static CapabilityParts ComposeCapabilities(FoundationParts foundations, StoreParts stores, LoopParts loop, ServiceParts services, LateBound late)
    {
        var files = foundations.Files;
        var logger = foundations.Logger;
        var loggerFactory = foundations.LoggerFactory;
        var paths = foundations.Paths;
        var settings = foundations.Settings;
        var bookmarks = stores.Bookmarks;
        var gameState = stores.GameState;
        var route = stores.Route;
        var status = stores.Status;
        var audioSink = services.AudioSink;
        var auditions = services.Auditions;
        var microphone = services.Microphone;
        var speech = services.Speech;
        var transcriber = services.Transcriber;
        var wording = services.Wording;

        // Assigned inside the registry build, so the capabilities and the prompt's game-state block are looking
        // at one surface rather than two that could disagree about what is reachable.
        ActionSurface actionSurface;

        Core.Actions.Acknowledgements? acknowledgements = null;
        acknowledgements = new Core.Actions.Acknowledgements
        {
            Writer = () => late.Host?.Writer.AcknowledgementWriter,
            WrittenPercent = () => settings.Current.Llm.RewordPercent,
            Low = core => _ = late.Host?.Writer.WriteAcknowledgementsAsync(core, acknowledgements!),
        };

        var webAppClient = new D47.App.Web.WebAppClient(OpenWithShell, loggerFactory.CreateLogger<D47.App.Web.WebAppClient>());
        var webApp = new D47.Core.Web.WebAppLink(
            () => settings.Current,
            foundations.Secrets,
            () => gameState.Active?.Identity,
            webAppClient,
            canSend: !paths.IsTestDrive,
            loggerFactory.CreateLogger<D47.Core.Web.WebAppLink>());

        var capabilities = CapabilityRegistry.Build(
            BuiltinCapabilities.All(
                paths,
                foundations.Verbosity,
                gameState,
                settings,
                services.LlmAvailability,
                services.Spend,
                foundations.Version,
                new SpeechCapability.SpeechSurface
                {
                    Silence = () => CommanderStop.Silence(services.Audio, late.Host?.RunPlayer, late.Host?.BookPlayer),

                    // The local voice, and what fetching it would cost (Phase 59).
                    LocalVoiceState = speech.LocalVoiceState,
                    DownloadLocalVoice = () => speech.DownloadLocalVoice,
                    LocalVoiceInstalled = () => D47.Core.Speech.KokoroAssets.IsInstalled(files, speech.KokoroFolder()),

                    // Which of the eight builds is actually on disk, and the swap onto another (#139).
                    InstalledLocalVoiceBuild = () =>
                        D47.Core.Speech.KokoroAssets.InstalledBuild(files, speech.KokoroFolder())?.Id,
                    SwitchLocalVoiceBuild = build => (progress, cancellationToken) =>
                        speech.SwitchLocalVoiceBuild(build, progress, cancellationToken),
                    ChatterboxState = speech.ChatterboxState,
                    CustomVoicesState = () => late.Host?.CustomVoiceEditing.Summary() ?? "Not available.",
                    DownloadChatterbox = () => speech.DownloadChatterbox,
                    ChatterboxInstalled = () => D47.Core.Speech.ChatterboxAssets.IsInstalled(files, speech.ChatterboxFolder()),
                    StoryCastUses = providerId => late.Host?.Stories?.CastUses(providerId) == true,
                    ChatterboxJapaneseState = speech.ChatterboxJapaneseState,
                    DownloadChatterboxJapanese = () => speech.DownloadChatterboxJapanese,
                    ChatterboxJapaneseInstalled = speech.ChatterboxJapaneseInstalled,
                    StoryCastSpeaksJapaneseOnChatterbox = () => late.Host?.Stories?.CastSpeaksJapaneseOnChatterbox() == true,
                    OutputDevices = () => [.. audioSink.Devices().Select(device => device.Id)],
                    DeviceLabel = id => audioSink.Devices()
                        .FirstOrDefault(device => device.Id == id).Name ?? id,
                    DefaultDeviceName = audioSink.DefaultDeviceName,

                    // Late-bound like the headset surface below, and for the same reason: the list is fetched
                    // from the provider over the network after this point.
                    Voices = group => speech.VoiceIds(group),
                    VoiceLabel = (group, id) => speech.VoiceLabelFor(group, id),
                    VoiceGender = (group, id) => speech.VoiceGenderFor(group, id),
                    VoiceCustom = (group, id) => speech.VoiceIsCustom(group, id),
                    VoicePitch = (group, id) => speech.VoiceInfoFor(group, id)?.Pitch,
                    VoicePace = (group, id) => speech.VoiceInfoFor(group, id)?.Pace,
                    VoiceClip = (group, id) => speech.ChatterboxClipFor(group, id),
                    WatchVoiceClips = refresh =>
                    {
                        speech.ChatterboxClipChanged += refresh;
                        return () => speech.ChatterboxClipChanged -= refresh;
                    },
                    FetchVoice = (group, id) => speech.FetchVoice(group, id),
                    SuggestedVoice = role => speech.SuggestedVoiceFor(role),
                    VoiceName = (group, id) => speech.VoiceInfoFor(group, id)?.Name,
                    ChatterboxCatalogue = group => speech.ChatterboxCatalogueFor(group),
                    WhyNoVoices = group => speech.WhyNoVoices(group),
                    SpeechSpend = () => speech.Spend,

                    KeyStored = settings.HoldsSecret,

                    // Asked of the slot's own provider, not the ship's.
                    HasKey = group => speech.HasKeyFor(TtsProviderCatalog.Selected(
                        VoiceGroups.ProviderFor(settings.Current.Speech, group))),
                    Audition = auditions.AuditionVoiceAsync,
                    Preview = auditions.AuditionPreviewAsync,
                    HasPreview = (group, id) => speech.HasPreviewFor(group, id),
                    GuardianTest = auditions.GuardianTestAsync,
                    CovasTest = _ => Task.FromResult<string?>(auditions.CovasTest()),

                    // Late-bound like the two above, because the check is a network call made by a host that
                    // does not exist yet at this point in composition.
                    VerifyKey = speech.VerifySpeechKeyAsync,

                    // Late-bound for the same reason as the local voice download above.
                    ResetVoices = () => late.Host is null ? null : late.Host.Pairing.ResetVoicesAsync,
                },
                new ShipsCapability.ShipsSurface
                {
                    // Read at draw time, so the row says what is stored now rather than what was stored when
                    // the surface was assembled — including straight after a rescan.
                    Remembered = () => late.Host?.Rescanner.Remembered() ?? "Nothing is remembered yet.",

                    // The delegate answers a press rather than being one, for the reason
                    // SpeechCapability.DownloadLocalVoice records: rows are built before `late.Host` exists, so a
                    // press asked for here would be null and stay null.
                    Rescan = () => late.Host is null ? null : late.Host.Rescanner.RescanAsync,

                    Talk = () => services.BuildTalk,
                },

                // How a misheard proper noun is recovered (#134).
                new SpokenNamesSurface(
                    () => gameState.Active?.Names ?? SpokenNames.Empty,
                    new MishearingWatch(),
                    wording.LearnCorrection),
                services.Cancellation,
                stores.Callouts,
                () => late.Registry ?? throw new InvalidOperationException(
                    "Spoken help was asked what D47 can do before the registry finished building."),
                new ListeningCapability.ListeningSurface
                {
                    InputDevices = () => [.. microphone.Devices().Select(device => device.Id)],
                    DeviceLabel = id => microphone.Devices()
                        .FirstOrDefault(device => device.Id == id).Name ?? id,
                    CaptureState = () => (microphone.IsCapturing, microphone.Unavailable),
                    DefaultDeviceName = microphone.DefaultDeviceName,

                    // The demonstration beats any assertion about device state: if words arrived recently,
                    // hearing works, and that is the answer.
                    SinceHeard = () => services.HeardAt.Value is { } heard ? DateTimeOffset.Now - heard : null,

                    TranscriberState = () => (
                        transcriber.IsReady,
                        transcriber.Model,
                        transcriber.Unavailable ?? "No speech model is selected."),
                    Binds = () => services.Binds.Current,
                    Controllers = () => services.SampledControllers.Poll(),
                    Switches = () => services.Switches.Switches,
                    InstalledModels = () => services.Models.Installed(),
                    KeyStored = foundations.Secrets.Has,

                    // Read at draw time, so the row shows what has been learned rather than what had been
                    // when the surface was assembled (#134).
                    Corrections = () => wording.LearnedCorrections(),
                    ForgetCorrections = wording.ForgetCorrections,

                    // What the gate policy is actually doing, which is the question a Commander running hands
                    // free is asking when they ask this one (Phase 13).
                    Microphone = () => services.Gate.State,
                    EchoState = () => (services.Echo.IsActive, services.Echo.Unavailable),
                    WakeWords = () => services.Wake.Phrases,

                    // So the status says "[" where the settings row already does.
                    KeyLabel = Input.Gestures.Describe,
                },
                // Late-bound for the same reason spoken help's registry accessor is: the headset path needs a
                // dispatcher and a widget tree, so it does not exist yet.
                new VrCapability.HeadsetSurface
                {
                    Report = () => late.Host?.Vr is { } vr
                        ? (vr.State, vr.Reason)
                        : (Core.Vr.VrState.Connecting, "Looking for a headset."),
                    Nudge = (nudge, steps) =>
                        late.Host?.Vr?.Nudge(nudge, steps) ?? Core.Vr.VrNudgeOutcome.NoHeadset,
                    Resize = on => late.Host?.Vr?.Resize(on) ?? Core.Vr.VrResizeOutcome.NoHeadset,
                    PlaceWhereLooking = () => late.Host?.Vr?.PlaceWhereLooking() ?? Core.Vr.VrGazeOutcome.NoHeadset,
                    SetPanelHidden = hidden => late.Host?.Vr?.SetPanelHidden(hidden),
                    ResetPlacement = slot =>
                        late.Host?.Vr?.ResetPlacement(slot) ?? Core.Vr.VrResetOutcome.ResetNoHeadset,
                },
                actionSurface = new ActionSurface
                {
                    Acknowledgements = acknowledgements,
                    Binds = () => services.Binds.Current,

                    Status = () => status.Current,
                    Input = services.GameInput,
                    Enabled = () => settings.Current.Actions.Keyboard,

                    // The plotted route rather than Status.json's Destination (#344).
                    SystemTargeted = () =>
                        RouteProgress.For(route.Current, gameState.Active?.Location.StarSystem)
                            .JumpsRemaining > 0,
                    NoFireZone = new Core.Actions.NoFireZoneWarning { InZone = () => gameState.Active?.NoFireZone.Inside == true },

                    // Not awaited (#158).
                    Acknowledge = said => _ = late.Host?.Announcer.SayAsync(
                        new Announcement("action.acknowledge", said)),
                },
                () => AutonomousCapability.Describe(stores.Autonomous),
                new NavigationSurface
                {
                    Clipboard = services.Clipboard,
                    Actions = actionSurface,
                    AutoPlotEnabled = () => settings.Current.Actions.AutoPlot,
                    HomeSystem = () => settings.Current.Callouts.HomeSystem,
                    SpellSystem = initial => late.Host?.SpellSystem(initial),
                    OfferSpelling = system => late.Host?.OfferSpelling(system),
                    WatchRoute = () => new Input.RoutePlotWatch(
                        route,
                        loggerFactory.CreateLogger<Input.RoutePlotWatch>(),
                        () => gameState.Active?.Location.StarSystem),
                    AwaitGalaxyMap = (open, token) => StatusWaits.AwaitStatus(
                        status,
                        current => (current.GuiFocus == Core.Journal.GuiFocus.GalaxyMap) == open,
                        TimeSpan.FromSeconds(3),
                        open ? "galaxy map open" : "galaxy map closed",
                        logger,
                        token),

                    // Where the attempt says how far it got, on every exit including a cancelled turn (#365).
                    Log = logger,
                },
                services.Macros,
                services.Personas,
                stores.Checklists,
                () => (late.Host?.Cues ?? services.Cues).DescribeDrops(),
                services.Coverage is null ? null : () => services.Coverage.Report().Summary,

                // Constructed unconditionally and gated by its setting rather than by whether it exists: the
                // row that turns it on has to work without a restart, and a service built only when the
                // setting was already true could not (Phase 4).
                services.Galaxy,
                services.RoutePlanner,
                services.TradePlanner,
                () => DateTimeOffset.Now,

                // Late-bound like the surfaces above: the check is a real network call and the host that
                // makes it does not exist yet at this point in composition.
                (provider, token) => late.Host is { } host
                    ? host.VerifyLanguageModelKeyAsync(provider, token)
                    : Task.FromResult(SecretCheck.Unreachable("D47 is still starting up.")),

                // Where the Commander is standing, which only Status.json knows — ScanOrganic carries no
                // position at all (Phase 18).
                () => status.Current,

                // The same window object the injector asks about before every key.
                () => Task.Run(services.EliteWindow.Raise),

                new SwitchSurface
                {
                    Mappings = () => services.Switches.Switches,
                    States = () => services.Reconciler.States,
                    Unavailable = () => services.Controllers.Unavailable,
                    Problems = () => services.Switches.Problems,
                },
                stores.Lore,

                // The Commander's timers and alarms (Phase 24).
                services.TimersAndAlarms?.Timekeeper,

                // How to present an instant locally.
                () => TimeZoneInfo.Local,
                services.ShipPlans,

                // And the suit and weapon plans beside them (Phase 27).
                services.OnFootPlans,

                // Which engineer to go and get next, read across both of them (Phase 28).
                services.Unlocks,

                // The endpoint half of web search, for the egress row.
                () => late.Host?.SearchReachesTheWeb ?? true,

                // What the endpoint said it serves (Phase 29).
                () => late.Host?.EndpointModelIds ?? [],

                // What d47 remembers about the Commander (Phase 31).
                stores.MemoryBook,

                // Turning a session into something worth keeping (Phase 33).
                services.Logbook,

                // The campaigns that outlive a checklist (Phase 34).
                stores.GoalBook,

                // What the "read my journals" button does for the arcs' ages.
                () => stores.BackfillGoals,

                // Which core flies which ship (Phase 35).
                services.ShipCores,

                // And where a plan goes once it is made (Phase 37), so the spoken route and the drawn one are
                // one answer rather than two.
                stores.PlanBook,

                // What d47 last offered to copy (asked for 2026-08-21).
                services.ClipboardOffer,

                // The three waits the compound ship commands need (Phase 52).
                new ShipCommandSurface
                {
                    Enabled = command => ShipCommands.IsEnabled(settings.Current, command),

                    AwaitLeftPanel = (open, token) => StatusWaits.AwaitStatus(
                        status,
                        current => (current.GuiFocus == Core.Actions.Launch.Panel) == open,
                        TimeSpan.FromSeconds(3),
                        open ? "left panel open" : "left panel closed",
                        logger,
                        token),

                    // Longer than the others on purpose: the pad lift and the mail slot take real seconds,
                    // and a launch reported as failed because d47 stopped watching too early is the same lie
                    // as one reported as succeeded.
                    AwaitUndocked = token => StatusWaits.AwaitStatus(
                        status,
                        current => !current.Has(Core.Journal.StatusFlags.Docked),
                        TimeSpan.FromSeconds(30),
                        "undocked",
                        logger,
                        token),

                    NextStatus = token => StatusWaits.NextStatus(status, token),

                    // Opened before the contacts walk sends a key, so a request already in is not read as
                    // this one (#150).
                    WatchDockingRequest = () => new Input.DockingRequestWatch(
                        () => loop.Feed.DockingRequests, logger),

                    DockingComputerFitted = () =>
                        gameState.Active?.FlownShip.Fitted(Core.Journal.ShipLoadout.DockingComputer),

                    // The boost loop's pacing.
                    Now = () => DateTimeOffset.Now,
                },

                // Where a commodity answer is posted on its way out (Phase 49), so the Astrometrics tab draws what
                // was just said rather than asking again.
                stores.CommodityBoard,

                // Where a build's shopping list is posted on its way out (Phase 50).
                stores.SourcingBoard,

                // What this build is, for the About area (#50).
                new AboutSurface
                {
                    Build = BuildInfo.Full,

                    // Asked each time the row is drawn, not captured: the answer arrives over the network
                    // after this page exists, and it changes again if the release is promoted while d47 is
                    // running (#92).
                    Channel = () => late.Host?.Channel ?? D47.Core.Updates.ReleaseChannel.Unknown,

                    // Late-bound through the host like the speech surface's three, because the changelog opens on
                    // a panel and nothing here has one yet.
                    ShowChangelog = () => late.Host?.ShowChangelog?.Invoke(),
                    ShowChangelogOnline = () => OpenWithShell(Controls.ChangelogPage.OnlineUrl),

                    // Neither of these needs a window, so both are answered here.
                    AddToStartMenu = () =>
                    {
                        if (Environment.ProcessPath is { } executable)
                        {
                            StartMenuShortcut.TryCreate(StartMenuShortcut.DefaultPath, executable, logger);
                        }
                    },

                    StartMenuWanted = () => !StartMenuShortcut.Exists() && Environment.ProcessPath is not null,
                    SetUpKeys = () => _ = late.Host?.SetUpKeys?.Invoke(),

                    CheckForUpdate = (progress, token) => late.Host?.CheckForUpdate is { } check
                        ? check(progress, token)
                        : Task.FromResult<string?>(null),

                    InstallUpdate = (progress, token) => late.Host?.InstallUpdate is { } install
                        ? install(progress, token)
                        : Task.FromResult<string?>(null),

                    PendingUpdateVersion = () => late.Host?.PendingUpdateVersion,

                    ShowCommunity = () => OpenWithShell(D47.Core.Interface.Community.Url),

                    // Moved off the foot of the Settings tab and onto the row that names the folder
                    // (2026-09-01).
                    OpenDataFolder = () => OpenWithShell(paths.Data),
                },

                // What the audio recorder has kept (#164), so the privacy capability can carry the row that
                // empties it.
                services.Recording?.Log,

                // **Withdrawal, and it now reaches the store rather than only this machine** (#167).
                async (_, cancel) =>
                {
                    var forgotten = await Donation.DonationDispatch
                        .For(paths, files, static () => DonationSettings.Address, loggerFactory)
                        .ForgetAsync(cancel);

                    return forgotten.Receipt is { } receipt
                        ? $"{forgotten.Outcome.Said} A record of it is in {receipt}."
                        : forgotten.Outcome.Said;
                },

                // What the debrief drafted and what the Commander took (#162).
                stores.DebriefBook,

                // What the Community Goal commodity has made or lost, and which commodity that is (#296), for
                // the earnings question on the community goals capability.
                stores.CommodityLedger,
                stores.CommunityGoalSearch,

                // Where a nearest-first commodity search last sent the Commander (#325), threaded to the
                // galaxy search that writes it and the ship command that reads it.
                stores.LastFoundSystem,

                // So a fleet question says the history is still being read rather than reporting an absence
                // it cannot yet know about (#148).
                stores.History,

                // Where "how many jumps are left" is answered from (#152), which is the file the Route
                // Progress page already draws.
                () => route.Current,

                // So a subscriber the loop has paused is named on the diagnostics card rather than only in
                // the log (#58).
                loop.Tick,

                // Timers and alarms register only for a run started with the switch (#90).
                timersAndAlarms: services.TimersAndAlarms is not null,
                offers: services.Offers,
                learnedPhrases: stores.LearnedPhrases,
                bookmarks: bookmarks,
                surfaceMarks: stores.SurfaceMarks,
                phraseBook: () => late.Router?.Book ?? throw new InvalidOperationException(
                    "The phrase book was asked for before the router finished building."),
                contextNote: () => late.Host?.ContextNote,
                openAudioFolder: () => OpenWithShell(paths.Audio),
                controlMusic: action => late.Host?.Music.Control(action) ?? "Ambient music is not available.",
                thumbsDownMusic: () => late.Host?.ThumbsDownMusicAsync() ?? Task.FromResult("Ambient music is not available."),
                audioPlayer: action => late.Host?.ControlAudioPlayer(action) ?? "The audio player is not available.",
                musicMaintainer: () => late.Host?.MusicMaintainer == true,
                deleteMusicRejects: () => late.Host?.DeleteMusicRejects() ?? "Ambient music is not available.",
                musicRejectCount: () => late.Host?.MusicRejects.Count ?? 0,
                musicRejectsRunning: () => late.Host?.MusicRejectDeleter?.Running == true,
                deleteMusicRejectsNow: () => late.Host?.DeleteMusicRejectsFromPage(),
                watchMusicRejects: refresh =>
                {
                    if (late.Host is not { } host)
                    {
                        return () => { };
                    }

                    var deleter = host.MusicRejectDeleter;
                    host.MusicRejects.Changed += refresh;

                    if (deleter is not null)
                    {
                        deleter.RunningChanged += refresh;
                    }

                    return () =>
                    {
                        host.MusicRejects.Changed -= refresh;

                        if (deleter is not null)
                        {
                            deleter.RunningChanged -= refresh;
                        }
                    };
                },
                ownAudio: () => OwnAudioReport.From(late.Host?.Cues ?? services.Cues),
                colonisationPlans: () => late.Host?.ColonisationPlans,
                colonisationProgress: () => late.Host?.ColonisationProgress,
                commanderLog: stores.CommanderLog,
                musicLibrary: () => late.Host?.MusicPack?.Status,
                watchMusicLibrary: refresh =>
                {
                    if (late.Host?.MusicPack is not { } store)
                    {
                        return () => { };
                    }

                    store.Changed += refresh;
                    return () => store.Changed -= refresh;
                },
                exobiology: stores.Exobiology,
                communityBiology: services.CommunityBiology,
                earlierFinds: services.EarlierFinds,
                surveyedBiology: services.SurveyedBiology,
                cartography: stores.Cartography,
                storySwitch: services.StorySwitch,
                endingAnswer: services.EndingAnswer,
                beatRefusal: services.BeatRefusal,
                adventureDesk: services.AdventureDesk,
                storyRecapper: services.StoryRecapper,
                objectiveMark: services.ObjectiveMark,
                storyChoice: services.StoryChoice,
                objectiveCourse: services.ObjectiveCourse,
                objectiveSteps: services.ObjectiveSteps,
                journalReminders: stores.JournalReminders,
                captainsLog: stores.CaptainsLog,
                miningTargets: stores.MiningTargets,
                guardianLogs: stores.GuardianLogs,
                expeditions: stores.Expeditions,
                powerplayAssignments: stores.PowerplayAssignments,
                powerplayOrders: () => late.Host?.PowerplayOrders?.Snapshot,
                powerplayOrderStore: stores.PowerplayOrderStore,
                savedRoutes: stores.SavedRoutes,
                crimes: stores.Crimes,
                liveStatus: () => status.Current,
                activities: stores.Activities,
                cargo: stores.CargoBoard,
                mail: stores.Mail,
                friends: stores.Friends,
                commsChannels: stores.CommsChannels,
                searches: stores.GalaxySearchBoard,
                starSystems: services.StarSystems,
                visitedStars: services.VisitedStars,
                searchHistory: stores.SearchHistory,
                squadronFactions: stores.SquadronFactions,
                campaigns: stores.Campaigns,
                campaignSystems: stores.CampaignSystems,
                campaignFronts: () => late.Host?.CampaignFronts?.Snapshot,
                campaignFocus: stores.CampaignFocus,
                travelLog: stores.TravelLog,
                webApp: webApp,
                regionFirsts: stores.RegionFirsts,
                regionFirstReport: services.RegionFirstReport,
                neutronOffer: stores.NeutronOffer,
                passengerStop: stores.PassengerStop,
                missionStop: stores.MissionStop,
                missionRoutes: stores.MissionRoutes,
                bgsTick: () => late.Host?.BgsTick?.Last,
                signalSightings: stores.SignalSightings,
                ownScans: stores.OwnScans,
                fullyFound: stores.FullyFound,
                signalIndex: services.SignalIndexStore,
                rareIndex: services.RareIndexStore,
                commodityIndex: services.CommodityIndexStore,
                markets: () => stores.MarketBook.Markets,
                pickCommander: loop.Feed.Picks.Enqueue,
                galNetArchive: () => late.Host?.GalNet?.Archive,
                serverStatus: () => late.Host?.ServerStatus,
                standingWarnings: stores.StandingWarnings,
                bindingProfiles: services.BindingProfiles,
                screen: services.ScreenCapture,
                headsetPictures: new D47.Core.Capabilities.Builtin.HeadsetKeeping(
                    services.ScreenCapture.KeepLayerViewAsync,
                    files,
                    EliteScreenshot.Folder,
                    paths.Captures),
                imagesAvailable: () => late.Host?.ReadsPictures ?? true,
                pictureNote: () => late.Host?.PictureNote,
                files: files,
                runningStory: () => late.Host?.Stories?.RunningVoices(gameState.Active?.Identity.FrontierId) ?? [],
                remoteCharacterSystems: () => late.Host?.Characters.CharactersOf(gameState.Active?.Identity.FrontierId)
                    .Where(c => !c.Aboard && c.System is { Length: > 0 })
                    .Select(c => c.System!)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList() ?? [],
                podcastEpisodeHosts: () => late.Host?.Podcasts?.EpisodeHosts ?? [],
                heldVideoSources: () => late.Host?.WatchHost.HeldSources ?? [],
                podcastDesk: () => late.Host?.PodcastDesk,
                bookDesk: () => late.Host?.BookDesk,
                watchDesk: () => late.Host?.WatchDesk,
                moduleMedia: () => late.Host?.ModuleMedia.Now,
                liveRoute: () => loop.Feed.LiveRoute,
                installedModules: () => late.Host?._modules?.Installed ?? [],
                watches: () => late.Host?.WatchesDesk?.Store.Watches ?? [],
                watchVoice: new D47.Core.Watches.WatchVoice(
                    () => late.Host?.WatchesDesk?.Store,
                    () => services.Galaxy,
                    // Null while Elite is closed, as for the arrival check.
                    () => gameState.IsGameRunning ? gameState.Active?.Location.StarSystem : null,
                    loggerFactory.CreateLogger<D47.Core.Watches.WatchVoice>())));

        services.BuildingRegistry.Dispose();

        late.Registry = capabilities;
        var moduleTools = new D47.Core.Modules.ModuleTools(
            new LateModuleTools(() => late.Host?._modules), capabilities, loggerFactory.CreateLogger<D47.Core.Modules.ModuleTools>());
        capabilities.Modules = moduleTools;

        // The one late-bound edge in the composition: descriptors declare the settings rows and some
        // descriptors read settings, so the row table is supplied once the registry exists.
        settings.Bind(capabilities);

        logger.LogInformation(
            "Registered {Count} capabilities exposing {ToolCount} tools",
            capabilities.All.Count,
            capabilities.ToolNames.Count());

        var updates = new UpdateChecker(loggerFactory.CreateLogger<UpdateChecker>());
        var installer = new UpdateInstaller(paths, loggerFactory.CreateLogger<UpdateInstaller>());

        // The moment the retired build is no longer the running image is startup, so this is the first chance
        // to delete what a previous update left behind.
        if (Environment.ProcessPath is { } runningExecutable)
        {
            installer.CleanUpRetired(runningExecutable);
        }

        // The router's dynamic vocabulary: the Commander's own macro names, and — while one is standing — the
        // phrases that take up a clipboard offer.
        IEnumerable<DynamicCommand> OtherDynamicCommands() =>
            services.ClipboardOffer.Phrases()
                .Concat(AdventureCapability.RunPhrases(services.AdventureDesk))
                .Concat(BookCapability.ReadPhrases(late.Host?.BookDesk))
                .Concat(WatchCapability.WatchPhrases(late.Host?.WatchDesk))
                .Concat(stores.HandInOffer.Phrases())
                .Concat(stores.NeutronOffer.Phrases())
                .Concat(stores.PassengerStop.Phrases())
                .Concat(stores.MissionStop.Phrases())

                // And "set course for my carrier", which is an instruction rather than a topic and has to
                // out-match the "my carrier" keyword that was answering it with a position report
                // (change-requests.md 31).
                .Concat(CarrierCourse.Phrases(() => gameState.Active?.Carrier))
                .Concat(HomeCourse.Phrases(() => settings.Current.Callouts.HomeSystem))

                // And "what is Conductive Polymers for", one phrase per material something planned actually
                // wants (change-requests.md 37).
                .Concat(GapCapability.Phrases(services.ShipPlans, services.OnFootPlans, () => gameState.Active))

                // And "community goal search" (#296): the INARA query with its knobs baked, pointed at
                // find_nearest_station, plus "refresh" while the page that draws it is up.
                .Concat(stores.CommunityGoalSearch.Phrases())

                // And the fixed quick searches, such as "black market search" (#812).
                .Concat(D47.Core.Knowledge.QuickSearches.Phrases())
                .Concat(D47.Core.Knowledge.QuickSearches.CoursePhrases())

                // And the Commander's own saved searches, such as "large pad repairs search" (#1078).
                .Concat(D47.Core.Knowledge.SavedSearchPhrases.Commands(stores.SavedSearches))

                // And "set a course" (#325): plot_course pointed at whatever a nearest-first commodity search
                // last found. "Set a course and take us out" is not here — it is a fixed phrase on
                // ship_command's own compound tool, since it runs two tools in order rather than baking one
                // argument.
                .Concat(CommunityGoalCourse.Phrases(stores.LastFoundSystem))

                // And "what's my reputation with Mother Gaia" (#418), one set per faction a reading is held for.
                .Concat(JournalCapability.StandingPhrases(() => gameState.Active))

                // And "hold Lave" / "leave Lave alone", one set per system the campaign faction is known to be in.
                .Concat(CampaignCapability.Phrases(stores.Campaigns, () => gameState.Active, stores.SquadronFactions, stores.CampaignSystems, stores.CampaignFocus, () => late.Host?.CampaignFronts?.Snapshot))

                // And "take the order in Lave" (#2839), one per ranked Powerplay order.
                .Concat(PowerplayCapability.Phrases(() => gameState.Active, () => late.Host?.PowerplayOrders?.Snapshot))

                // And "forget 'set focus on elite'" (#171), one per phrase the flying Commander has taught
                // d47 stands for a declared phrase.
                .Concat(LearnedPhrasesCapability.Phrases(
                    stores.LearnedPhrases, () => gameState.Active?.Identity.FrontierId ?? string.Empty))

                // And "set course for Current CG" (#488), one set of spellings per bookmark the flying
                // Commander has made.
                .Concat(BookmarkCourse.Phrases(
                    bookmarks, () => gameState.Active?.Identity.FrontierId ?? string.Empty))

                // And "delete bookmark Current CG" / "forget bookmark Current CG" (#489), one pair per
                // bookmark the flying Commander has made.
                .Concat(BookmarksCapability.Phrases(
                    bookmarks, () => gameState.Active?.Identity.FrontierId ?? string.Empty))

                // And "which way to mark 1", one per mark valid for the body the Commander is at.
                .Concat(SurfaceGuidanceCapability.Phrases(stores.SurfaceMarks, () => gameState.Active))

                // And "switch to commander Kestrel Vane" (#895), one pair per Commander but the one flying.
                .Concat(CommandersCapability.Phrases(
                    () => stores.History.Commanders, () => gameState.Active?.Identity.FrontierId))

                // And "comms Tower", one or two per party on an open comms channel (#1601).
                .Concat(CommsCapability.ChannelPhrases(stores.CommsChannels))

                // And "mark buy limpets as done" / "remove buy limpets" (#1957), per line of the Commander's own.
                .Concat(ChecklistCapability.Phrases(stores.Checklists));

        // A module phrase comes last and only where no phrase of d47's own or the Commander's already says it.
        var router = new KeywordRouter(
            capabilities,
            () =>
            {
                List<DynamicCommand> others = [.. MacroCapability.Phrases(services.Macros), .. OtherDynamicCommands()];
                return [.. others, .. moduleTools.Phrases(others, MediaModule())];
            });

        // The module that takes the bare "play" and "pause" now, or null.
        string? MediaModule() =>
            late.Host is { } host
            && host.ModuleMedia.Now is { } now
            && MediaOwners.Of(
                () => services.AdventureDesk.PlaybackOpen(),
                () => host.BookDesk,
                () => host.PodcastDesk,
                () => host.WatchDesk,
                () => now) == MediaOwner.Module
                ? now.Item.ModuleId
                : null;

        late.Router = router;

        return new CapabilityParts
        {
            ActionSurface = actionSurface,
            Capabilities = capabilities,
            Installer = installer,
            OtherDynamicCommands = OtherDynamicCommands,
            Router = router,
            Updates = updates,
            WebApp = webApp,
            WebAppClient = webAppClient,
        };
    }

    private static CrewParts ComposeCrew(FoundationParts foundations, StoreParts stores, ServiceParts services, CapabilityParts registry, LateBound late)
    {
        var loggerFactory = foundations.LoggerFactory;
        var settings = foundations.Settings;
        var adventureBook = stores.AdventureBook;
        var checklists = stores.Checklists;
        var gameState = stores.GameState;
        var goalBook = stores.GoalBook;
        var storyStore = stores.StoryStore;
        var galaxy = services.Galaxy;
        var personas = services.Personas;
        var spend = services.Spend;

        var turns = new TurnLoop(
            registry.Capabilities,
            registry.Router,
            services.LlmAvailability,
            spend,
            PriceTable.Default,
            loggerFactory.CreateLogger<TurnLoop>(),
            settings: settings,
            offers: services.Offers)
        {
            // Asked once per turn rather than assigned, so the state the model sees is the state as of the
            // moment the prompt was built — not as of whenever something last pushed it in.
            ToolContext = () => registry.ActionSurface.Context,
            ActionsEnabled = () => settings.Current.Actions.Keyboard,
            WebSearchEnabled = () => settings.Current.Llm.WebSearch,

            // A proposal the Commander has not answered, stated by the store rather than by the model
            // (remediation.md 10, item 10).
            Standing = checklists.Standing,
            StandingSaid = checklists.SaidStanding,

            LiveGameState = () => Join(
                // The live Status.json read alongside the folded journal (#360): read per turn like
                // everything else here, not captured once, so the balance the model sees is the balance the
                // game is showing.
                Situation.Describe(
                    gameState.Active,
                    stores.Status.Current,
                    SystemWallClock.Instance.UtcNow,
                    stores.Route.Current,
                    settings.Current.Callouts.WeekBoundaryDay,
                    settings.Current.Callouts.WeekBoundaryHourUtc,
                    late.Host?.LiveRoute),
                ActionCapabilities.Describe(registry.ActionSurface),
                MacroCapability.Live(services.Macros),
                ChecklistCapability.Live(checklists),

                // The story under way, told from inside (Phase 47).
                D47.Core.Adventures.AdventureContext.Describe(
                    adventureBook.Audible(gameState.Active?.Identity.FrontierId, SystemWallClock.Instance.UtcNow),
                    id => PersonaCatalog.Knows(id) ? PersonaCatalog.Resolve(id).Name : null,
                    SystemWallClock.Instance.UtcNow),

                // Both dates, already worked out, below the cache breakpoint where a per-turn
                // value costs nothing (Phase 24).
                Timekeeping.TimersAndAlarms.Live(
                    services.TimersAndAlarms, SystemWallClock.Instance.UtcNow, TimeZoneInfo.Local),

                // Why d47 cannot look something up, when it cannot.
                ConversationCapability.LiveSearch(
                    settings.Current.Llm.WebSearch,
                    late.Host?.SearchReachesTheWeb ?? true)),
        };

        // The ship's AI, by its name, "D47" or a wake phrase, any of them removed from the front of an utterance.
        turns.ShipAiNames = () => [.. ShipAiNames(personas), .. services.Wake.Phrases];

        // Who a comms turn is spoken to. The lines below answer only there.
        turns.CommsSelected = () => stores.CommsChannels.Selected;

        // The carrier's captain. The distance is asked of the galaxy service only while galaxy search is on.
        turns.Lines.Add(new CaptainLine(
            () => gameState.Active,
            () => gameState.Active?.Location.StarSystem,
            () => SystemWallClock.Instance.UtcNow,
            GatedDistance(settings, () => galaxy),
            () => stores.Fight.Snapshot,
            () => settings.Current.Speech.CarrierCaptainName,
            () => CarrierNotes(D47.Core.Characters.CarrierCharacter.Captain)));

        // The carrier's tower control.
        turns.Lines.Add(new TowerLine(
            () => gameState.Active,
            () => gameState.Active?.Location.StarSystem,
            () => SystemWallClock.Instance.UtcNow,
            GatedDistance(settings, () => galaxy),
            () => CarrierNotes(D47.Core.Characters.CarrierCharacter.Tower)));

        // The Commander's own characters. Aboard they are on the intercom; elsewhere, on the radio.
        turns.Lines.Add(new CharacterLine(
            () => late.Host?.Characters.CharactersOf(gameState.Active?.Identity.FrontierId) ?? [],
            () => gameState.Active?.Location.StarSystem,
            GatedDistance(settings, () => galaxy),
            DockedStation));

        string? DockedStation() => gameState.Active?.Location is { Docked: true } place ? place.StationName : null;

        string? CarrierNotes(D47.Core.Characters.CarrierCharacter who) =>
            late.Host?.Characters.NotesFor(gameState.Active?.Identity.FrontierId, who);

        // A hired pilot (#188).
        turns.Lines.Add(new CrewLine(
            () => gameState.Active?.Crew,
            () => gameState.Active?.Ship.Name,
            () => late.Host?.Writer.HiddenStory(VoiceRole.Crew)));

        Func<NpcHeard, CancellationToken, Task<string?>> StrangerAsk(Microsoft.Extensions.Logging.ILogger logger) =>
            (npc, cancellationToken) => FlavourTurn.AskAsync(
                turns.Provider,
                turns.BackgroundModel,
                persona: null,
                aboutMe: null,
                StrangerPersonality.Instruction(npc),
                gameState: null,
                spend,
                PriceTable.Default,
                logger,
                purpose: SpendPurposes.NpcChatter,
                cancellationToken,

                // Written while the Commander talks to the NPC.
                underway: true);

        // A stranger heard in this system: an invented speaker or a real comms NPC.
        turns.Lines.Add(new ChatterLine(
            () => gameState.Active?.Location.StarSystem,
            () => turns.BackgroundModel,
            voiceId => late.Host?.Writer.NpcCast.AccentOf(voiceId),
            () => ShipFacts.Of(gameState.Active),
            loggerFactory.CreateLogger<ChatterLine>(),
            () => late.Host?.Announcer.NpcsHere,
            StrangerAsk(loggerFactory.CreateLogger<ChatterLine>()),
            heardAs => late.Host?.AddressedVoices.AccentHeardAs(heardAs),
            DockedStation,
            givenName => late.Host?.Speech.NameAccents.SexOfGivenName(givenName)));

        // The held target's NPC pilot.
        turns.Lines.Add(new TargetLine(
            () => gameState.Active?.Target,
            () => turns.BackgroundModel,
            () => ShipFacts.Of(gameState.Active),
            loggerFactory.CreateLogger<TargetLine>(),
            StrangerAsk(loggerFactory.CreateLogger<TargetLine>()),
            () => late.Host?.Announcer.NpcsHere,
            heardAs => late.Host?.AddressedVoices.AccentHeardAs(heardAs),
            () => gameState.Active?.Location.StarSystem,
            DockedStation,
            () => SystemWallClock.Instance.UtcNow,
            () => stores.Fight.On(SystemWallClock.Instance.UtcNow, stores.Status.Current),
            () => gameState.Active is { } commander
                ? new CommandersSide(commander.Fighter, commander.Crew.Active?.Name, commander.Wing.Members.Count)
                : new CommandersSide(null, null, 0)));

        // The pilot of the shuttle the Commander rides.
        turns.Lines.Add(new ShuttleLine(
            () => gameState.Active?.Shuttle,
            () => gameState.Active?.Location.StarSystem,
            () => turns.BackgroundModel,
            loggerFactory.CreateLogger<ShuttleLine>(),
            StrangerAsk(loggerFactory.CreateLogger<ShuttleLine>()),
            heardAs => late.Host?.AddressedVoices.AccentHeardAs(heardAs)));

        // The Narrator, while the STORY channel offers it.
        turns.Lines.Add(new NarratorLine(
            () => late.Host?.Writer.HiddenStory(VoiceRole.Narrator),
            () => string.IsNullOrWhiteSpace(settings.Current.Llm.CharacterSheet)
                ? CommanderStory.SheetOrName(null, gameState.Active?.Identity.Name)
                : null,
            () => turns.BackgroundModel,
            () => ShipFacts.Of(gameState.Active),
            loggerFactory.CreateLogger<NarratorLine>(),
            () => settings.Current.Speech.NarratorFourthWall)
        {
            Said = reply => late.Host?.Messages?.Post(
                D47.Core.Messages.MessageStore.Narrator, "Narration", reply, DateTimeOffset.Now),
        });

        // The catalogue a generated story may draw its stops from (Phase 47).
        var notablePlaces = new D47.Knowledge.GecNotablePlacesService(
            loggerFactory.CreateLogger<D47.Knowledge.GecNotablePlacesService>());

        // What writes an adventure, once, for the Commander to agree to.
        var adventureGenerator = new D47.Core.Adventures.AdventureGenerator(
            () => turns.Provider,
            () => turns.Model,
            () => personas.RenderBlock(settings.Current.Llm.PersonalityEnabled),
            () => settings.Current.Llm.PersonalityEnabled ? personas.Current.Id : null,
            () => CommanderStory.Compose(settings.Current.Llm.CharacterSheet, settings.Current.Llm.AboutMe, withStory: true),
            () => gameState.Active,
            () => galaxy,
            () => notablePlaces,
            spend,
            PriceTable.Default,
            loggerFactory.CreateLogger<D47.Core.Adventures.AdventureGenerator>(),
            (providerId, chosen) => ModelCatalogSource.Shared.TraitsFor(providerId, chosen).StoryEffort,
            () => services.SignalIndexStore,
            services.VisitedStars,
            (providerId, chosen) => ModelCatalogSource.Shared.TraitsFor(providerId, chosen).WritesStories);

        // A stock story picked on the Stories page; each chapter is an adventure the generator writes.
        var storyDirector = new D47.Core.Stories.StoryDirector(
            storyStore,
            adventureBook,
            stores.StoryCatalog,
            adventureGenerator.GenerateAsync,
            () => gameState.Active?.Location.StarPos,
            backstory => settings.Apply("llm.aboutMe", backstory, SettingsCaller.Panel),
            loggerFactory.CreateLogger<D47.Core.Stories.StoryDirector>())
        {
            Archive = stores.StoryArchive,
            Galaxy = () => galaxy,
            Front = () => stores.CampaignFocus.Chosen() is { } front && late.Host?.CampaignFronts?.Snapshot is { } held
                ? new D47.Core.Stories.ChapterFront(held.Faction, front.System, gameState.Active?.BgsWork.AddressOf(front.System))
                : null,
            Places = () => notablePlaces,
            Ledger = () => late.Host?.Activities,
            Bars = stores.ActivityBars,
            Detours = new D47.Core.Stories.DetourProposer(
                () => turns.Provider,
                () => turns.Model,
                () => personas.RenderBlock(settings.Current.Llm.PersonalityEnabled),
                () => gameState.Active,
                () => galaxy,
                spend,
                PriceTable.Default,
                loggerFactory.CreateLogger<D47.Core.Stories.DetourProposer>())
            {
                HomeSystem = () => settings.Current.Callouts.HomeSystem,
            },
            Engineers = () => late.Unlocks?.Report(),
            Mine = () => goalBook.Mine,
            PaidCallsStopped = () => late.Host is { PaidCallsStopped: true } && turns.Provider is { RunsOnThisMachine: false },
            Tools = () =>
                [.. (late.Registry?.All ?? [])
                    .SelectMany(capability => capability.Descriptor.Tools)
                    .Where(tool => tool.Commands.Count > 0)
                    .Select(tool => new D47.Core.Stories.DrawableTool(tool.Name, tool.Commands[0].Phrase))],
        };

        adventureGenerator.Barred = () => stores.ActivityBars.Barred(gameState.Active?.Identity.FrontierId);
        adventureGenerator.HomeSystem = () => settings.Current.Callouts.HomeSystem;
        adventureGenerator.Systems = () => services.StarSystems;
        adventureGenerator.Weights = storyDirector.CurrentWeights;

        // After the startup catch-up, so each chapter moved keeps when its beats fired.
        storyDirector.EndOtherFormats(DateTimeOffset.Now);
        storyDirector.ArchiveChapters();

        // Raised by the history walk at start and by a live NewCommander on the tick.
        var erasing = new Lock();

        stores.CommanderErases.Changed += (frontierId, erasedAt) => _ = Task.Run(() =>
        {
            try
            {
                lock (erasing)
                {
                    storyDirector.ForgetErased(frontierId, erasedAt);
                }
            }
            catch (Exception ex)
            {
                foundations.Logger.LogError(ex, "Could not delete the stories and adventures of an erased Commander");
            }
        });

        if (stores.StoryBench is { } storyBench)
        {
            storyBench.Director = storyDirector;
        }

        goalBook.Story = () =>
        {
            var frontierId = gameState.Active?.Identity.FrontierId;

            return D47.Core.Goals.StoryGoal.Of(storyStore.For(frontierId), key => adventureBook.Standing(frontierId, key));
        };

        storyDirector.Gender = () => settings.Current.CommanderGender;
        storyDirector.Backstory = () => settings.Current.Llm.AboutMe;
        storyDirector.Game = () => gameState.Active;
        storyDirector.Ratings = () => settings.Current.CareerRatings;
        storyDirector.RaiseWeakestAreas = () => settings.Current.RaiseWeakestAreas;
        storyDirector.StockCarrier = () => settings.Current.StockCarrier;
        storyDirector.SetGender = gender => settings.Replace(
            "the Commander's gender changed", current => current with { CommanderGender = gender });
        storyDirector.Choices = () => settings.Current.StoryVoices;
        storyDirector.Carrier = () => gameState.Active is { Identity.FrontierId: { } fid } active
            ? D47.Core.Stories.CarrierFix.Of(
                active.Carrier, active.Location.StarSystem, active.Location.StarPos, system => stores.TravelLog.PositionOf(fid, system))
            : null;
        storyDirector.Ship = () =>
        {
            var current = settings.Current;
            var provider = VoiceGroups.ProviderFor(current.Speech, VoiceGroup.Aboard);

            return new D47.Core.Stories.ShipSpeech(provider, D47.Core.Stories.StoryCastPairing.On(current, provider));
        };

        services.StorySwitch.Set = on => storyDirector.SetOn(gameState.Active?.Identity.FrontierId, on, DateTimeOffset.Now);
        services.BeatRefusal.Refuse = cancellationToken => storyDirector.RefuseBeatAsync(gameState.Active?.Identity.FrontierId, cancellationToken);
        services.ObjectiveMark.Mark = () => storyDirector.MarkObjectiveDone(gameState.Active?.Identity.FrontierId, DateTimeOffset.Now);
        services.ObjectiveCourse.Resolve = () => storyDirector.ObjectiveSystem(gameState.Active?.Identity.FrontierId);
        services.ObjectiveSteps.Resolve = () => storyDirector.ObjectiveSteps(gameState.Active?.Identity.FrontierId, gameState.Active?.Carrier);
        services.StoryChoice.IsOpen = () => storyDirector.ChoiceOpen(gameState.Active?.Identity.FrontierId);
        services.StoryChoice.Choose = option => storyDirector.Choose(gameState.Active?.Identity.FrontierId, option, DateTimeOffset.Now);
        services.AdventureDesk.Titles = () => D47.Core.Stories.StoryRunVoice.Titles(storyDirector, gameState.Active?.Identity.FrontierId);
        services.AdventureDesk.Switch = (title, cancellationToken) => D47.Core.Stories.StoryRunVoice.SwitchAsync(
            storyDirector, gameState.Active?.Identity.FrontierId, title, DateTimeOffset.Now, cancellationToken);
        services.AdventureDesk.HasDraft = () => adventureBook.Standings(gameState.Active?.Identity.FrontierId).Any(standing => standing.Adventure.IsDraft);

        stores.StoryClue.Due = () => storyDirector.ClueDue(gameState.Active?.Identity.FrontierId);
        stores.StoryClue.Telling = () => settings.Current.Callouts.Adventure && storyDirector.IsTelling(gameState.Active?.Identity.FrontierId);
        stores.StoryClue.VoiceOf = due => storyDirector.ClueVoice(gameState.Active?.Identity.FrontierId, due);
        stores.StoryReaction.Window = () => storyDirector.ReactionWindow(gameState.Active?.Identity.FrontierId);
        storyDirector.Aboard = () => personas.Current;
        storyDirector.CastNotes = (fid, storyId, castId) => late.Host?.Characters.CastNotes(fid, storyId, castId);

        storyDirector.MissionAsides.Excerpt = () => storyDirector.MissionExcerpt(gameState.Active?.Identity.FrontierId);

        // A running story's cast member the Commander has been introduced to.
        turns.Lines.Add(new CastLine(
            castId => storyDirector.Answering(gameState.Active?.Identity.FrontierId, castId),
            () => storyDirector.HiddenBrief(gameState.Active?.Identity.FrontierId),
            () => ShipFacts.Of(gameState.Active),
            loggerFactory.CreateLogger<CastLine>(),
            castId => storyDirector.CastCarrierAway(gameState.Active?.Identity.FrontierId, castId),
            castId => storyDirector.CastInCockpit(gameState.Active?.Identity.FrontierId, castId),
            () => gameState.Active?.Location.StarSystem,
            DockedStation,
            () => D47.Core.Adventures.AdventureContext.StoryNowLine(
                adventureBook.Audible(gameState.Active?.Identity.FrontierId, SystemWallClock.Instance.UtcNow)),
            () => D47.Core.Adventures.AdventureContext.ShipLine(
                adventureBook.Audible(gameState.Active?.Identity.FrontierId, SystemWallClock.Instance.UtcNow))));

        ShippedCallouts.Connect(stores.Callouts, new ShippedCallouts.Services
        {
            Settings = settings,
            Galaxy = galaxy,
            Trade = services.TradePlanner,
            StarSystems = () => services.StarSystems,
            Visited = address => services.VisitedStars.Find(gameState.Active?.Identity.FrontierId, address).State == D47.Core.Journal.VisitState.Visited,
            CommunityBiology = () => services.CommunityBiology,
            EarlierFinds = services.EarlierFinds,
            SurveyedBiology = services.SurveyedBiology,
            StoryRunning = () => storyDirector.IsRunning(gameState.Active?.Identity.FrontierId),
            StoryAsides = storyDirector.MissionAsides,
            StockCoreAboard = () => personas.Current.Stock,
            ShipClueSpeaker = (frontierId, standing, said) => storyDirector.ShipClueCharacter(frontierId, standing, said)?.Shown.Id,
            BgsLastTick = () => late.Host?.BgsTick?.Last,
            CampaignFaction = () => stores.Campaigns.For(gameState.Active?.Identity.FrontierId).FactionOr(D47.Core.Journal.SquadronFactionResolver.Resolve(gameState.Active, stores.SquadronFactions)),
            Campaigns = stores.Campaigns,
            CampaignFronts = () => late.Host?.CampaignFronts?.Snapshot,
            CampaignProposal = () => stores.CampaignFocus.Proposal,
            LiaisonVoice = faction => D47.Core.Campaigns.CampaignLiaison.Voice(faction, settings.Current.Speech, services.Speech.Casting.Of),
            PowerplayOrderStore = stores.PowerplayOrderStore,
            PowerplayAssignments = stores.PowerplayAssignments,
            PowerplayOrders = () => late.Host?.PowerplayOrders?.Snapshot,
            HandlerVoice = power => D47.Core.Powerplay.PowerplayHandler.Voice(power, settings.Current.Speech, services.Speech.Casting.Of),
            NemesisVoice = (rival, faction) => D47.Core.Campaigns.CampaignArcs.Voice(rival, faction, settings.Current.Speech, services.Speech.Casting.Of),
            InformantVoice = (informant, faction, rival) => D47.Core.Campaigns.CampaignLeaks.Voice(informant, faction, stores.Campaigns.For(gameState.Active?.Identity.FrontierId).Arc?.Rival ?? rival, settings.Current.Speech, services.Speech.Casting.Of),
            PoliticsVoice = (name, faction, before) => D47.Core.Campaigns.CampaignInternalPolitics.Voice(name, faction, before, settings.Current.Speech, services.Speech.Casting.Of),
            GalNetArrived = () => late.Host?.GalNet?.Arrived ?? [],
            ServerStatusAnnounce = () => late.Host?.ServerStatus?.Announce,
            WatchesReady = () => late.Host?.Watches?.Ready ?? [],
            ComposeRecap = (launch, running) => ComposeRecap(foundations.Files, launch, running, JournalsOnDisk(foundations.Files, stores.JournalDirectory, foundations.Logger), loggerFactory),
        });

        var pairing = new VoicePairer(
            services.Speech, settings, personas, turns, spend, loggerFactory.CreateLogger<VoicePairer>())
        {
            CurrentStory = () => storyDirector.CurrentCast(gameState.Active?.Identity.FrontierId),
            StoryById = id => storyDirector.Catalog.Secret(id) is { } secret
                ? (secret, storyDirector.Catalog.Find(id)?.Title ?? id)
                : null,
        };

        storyDirector.Began += () => _ = Task.Run(() => pairing.PairStoryCastAsync());
        gameState.CommanderChanged += change => _ = Task.Run(() => pairing.PairStoryCastAsync());

        return new CrewParts
        {
            AdventureGenerator = adventureGenerator,
            Pairing = pairing,
            StoryDirector = storyDirector,
            Turns = turns,
        };
    }

    private static AppHost ComposeHost(FoundationParts foundations, StoreParts stores, LoopParts loop, ServiceParts services, CapabilityParts registry, CrewParts crew, LateBound late)
    {
        var files = foundations.Files;
        var loggerFactory = foundations.LoggerFactory;
        var paths = foundations.Paths;
        var settings = foundations.Settings;
        var checklists = stores.Checklists;
        var gameState = stores.GameState;
        var history = stores.History;
        var messageStore = stores.MessageStore;
        var audio = services.Audio;
        var gate = services.Gate;
        var personas = services.Personas;
        var sources = services.Sources;
        var speech = services.Speech;
        var voice = services.Voice;
        var capabilities = registry.Capabilities;
        var storyDirector = crew.StoryDirector;

        var host = late.Host = new AppHost(foundations, stores, loop, services, registry, crew);

        host.Auditions = services.Auditions;

        // Before ApplyLlmSettings, which reads the persona block it points the loop at.
        personas.Changed += host.OnPersonaChanged;
        stores.StoryStore.Changed += host.ReadmitIfTheHoldChanged;
        crew.Turns.UseTranscript(personas.Transcript);

        // Speech reaches the ledger too, or the running totals would look authoritative while covering only
        // what the model cost.
        host.Speech.Spend.LedgerTo(services.SpendLedger, () => settings.Current);

        // The avatar's own imagery, if the Commander has dropped any in.
        host.Avatars = D47.Core.Interface.AvatarLibrary.Load(files, paths);
        host.Panel.CoreId = personas.Current.Id;

        // The entry reference is set on the UI thread and read here whole, so the turn thread sees either the old or the new one.
        crew.Turns.SelectedJournalEvent = () => host.Panel.JournalSelected;

        // Read now, so the first turn does not read the file or run the seat migration.
        _ = host.Characters;

        AvatarClipStore.Enable(
            paths.AvatarClips,
            () => settings.Current.Ui.AvatarClips,
            loggerFactory.CreateLogger("D47.App.Panel.AvatarClipStore"));
        AvatarClipStore.Want(personas.Current.Id);

        // The buffer the tick closure has been filling since before this instance existed (#51).
        host.JournalLog = loop.Feed.JournalLog;

        // The face follows the loop.
        voice.StateEntered += state => host.Panel.LoopState = state;

        // And shows the speaker while their line plays. Read when the post runs, because two changes raised on
        // different threads can be posted out of order.
        audio.ActivityChanged += _ => Avalonia.Threading.Dispatcher.UIThread.Post(() => host.Panel.SpeakingPicture = audio.Activity.Picture);

        // That the microphone is open, on both surfaces, as a property of the gate policy rather than of any
        // one capability (Phase 13).
        gate.StateChanged += state => host.Listener.ShowMicrophone(state);
        gate.StateChanged += state => audio.Listening = state == MicrophoneState.Open;

        // Beside it, because a model that is still loading is not the same as a microphone that is ready
        // (#147).
        gate.ModelLoadingChanged += loading => host.Panel.ModelLoading = loading;

        // Stated once at startup as well as on every change, because the opening state is the one a Commander
        // sees for longest and nothing had raised an event yet.
        host.Listener.ShowMicrophone(gate.State);

        // A voice the provider refuses is written out of settings rather than merely skipped for the turn it
        // broke.
        voice.VoiceRejected += speech.ForgetTheVoice;
        voice.Status = () => host.LiveStatus;

        using (StartupTimer.Step("model settings"))
        {
            host.ApplyLlmSettings();
        }

        using (StartupTimer.Step("speech settings"))
        {
            host.ApplySpeechSettings();
        }

        using (StartupTimer.Step("listening settings"))
        {
            host.Listener.Controllers = services.SampledControllers.Poll;
            host.Listener.ApplyListeningSettings();
        }

        host.ActionButtons.Bind(settings.Current);

        // The mixer as the file left it, before anything is audible.
        audio.Mix = foundations.Loaded.Audio;

        // From here on, a setting takes effect because it changed — not because something was restarted
        // (Phase 4, "Apply every setting without a restart").
        settings.Changed += host.OnSettingsChanged;

        // The OpenXR layer's registry value follows the headset settings, off the tick thread.
        var layerRegistration = new Headset.OpenXrLayerRegistration(
            new Headset.RegistryImplicitLayerStore(),
            Headset.OpenXrLayerRegistration.ManifestPathBeside(
                Path.GetDirectoryName(Environment.ProcessPath) ?? AppContext.BaseDirectory),
            host.Loggers.CreateLogger<Headset.OpenXrLayerRegistration>());
        _ = Task.Run(() => layerRegistration.Apply(settings.Current.Vr));
        settings.Changed += change =>
        {
            if (change.Key is VrCapability.EnabledKey or VrCapability.OpenXrLayerKey)
            {
                _ = Task.Run(() => layerRegistration.Apply(settings.Current.Vr));
            }
        };

        // The one instance, shared: the injector's foreground rule and the overlay's visibility rule are the
        // same question about the same window, and two readers would be two caches of one handle.
        host.Elite = services.EliteWindow;

        host.Macros = services.Macros;
        host.BindingProfiles = services.BindingProfiles;
        host.OwnPersonas = services.OwnPersonas;
        host.Checklists = checklists;

        // The conversation's own record of a proposal, independent of whoever raised or settled it — a
        // tool call, an arc's own tick, the Checklist page's card, or a spoken "accept" (#277).
        checklists.Proposals.Added += proposal => host.Panel.AppendProposal(proposal.Id, proposal.Summary);
        checklists.ProposalSettled += (id, accepted, outcome) => host.Panel.SettleProposal(id, accepted, outcome);
        checklists.Typed += host.AskForWatch;
        host.Ships = services.ShipPlans;
        host.BuildTalk = services.BuildTalk;
        host._visitedStars = services.VisitedStars;
        host.OnFootPlans = services.OnFootPlans;
        host.Unlocks = services.Unlocks;

        // The Commander switch (Phase 44).
        host.Continuity = stores.Callouts.Callouts.OfType<ContinuityCallout>().Single();
        gameState.CommanderChanged += host.OnCommanderChanged;

        host.SwitchEditing = new Settings.SwitchEditing(
            services.Switches,
            services.Controllers,
            services.Reconciler,
            () => DateTimeOffset.Now,
            Path.Combine(paths.Data, "switch-capture.txt"),
            () => host.PanelRouting.Snapshot.Destinations,
            settings)
        {
            MotionControllers = () => host.ControllerButtons.Poll(DateTimeOffset.Now),
        };
        // Whether a lookup is possible is asked at the moment the window opens rather than captured now: the
        // Commander can change the setting or the provider between launching d47 and writing a note, and the
        // window's own first sentence depends on the answer.
        host.LoreEditing = new Settings.LoreEditing(
            stores.Lore,
            () => LoreCapability.PlaceOf(host.GameState.Active),
            () => host.CanSearch,
            host.SearchForAsync,
            () => DateTimeOffset.Now);

        // The store and the clock, together, because a fact typed here is stamped with a real instant and
        // Core reads no clock of its own.
        host.Memories = (stores.MemoryBook, () => DateTimeOffset.Now);

        // Same reason (#162): an adoption is stamped with a real instant and Core reads no clock of its own.
        var debrief = new DebriefHost(stores.DebriefBook, () => DateTimeOffset.Now, settings, host.Personas, loggerFactory.CreateLogger<DebriefHost>());
        host.Debrief = debrief;

        // The session opens here, over what the file says right now.
        host.BeginDirections();

        // After the session's directions are latched, so a rewording lands in the pane and never in this
        // session's prompt.
        host.RewordProposals();

        // A callout switched off within seconds of it speaking (#162).
        stores.Callouts.Silenced += debrief.NoteSilenced;
        host.Logbook = services.Logbook;
        host.Goals = (stores.GoalBook, stores.BackfillGoals);
        host.SquadronFactions = stores.SquadronFactions;
        host.Campaigns = stores.Campaigns;
        host.PowerplayOrderStore = stores.PowerplayOrderStore;
        host.PowerplayAssignments = stores.PowerplayAssignments;
        stores.Campaigns.ChronicleGrew += _ =>
        {
            host.WriteLegends();
            host.WriteArcSecret();
        };
        stores.Campaigns.ArcOpened += _ => host.WriteArcSecret();
        host.CampaignFocus = stores.CampaignFocus;
        host.Activities = stores.Activities;
        host.RegionFirsts = stores.RegionFirsts;
        host.GuardianLogs = stores.GuardianLogs;
        host.MissionRoutes = stores.MissionRoutes;
        host.Adventures = (stores.AdventureBook, crew.AdventureGenerator);
        host.Stories = storyDirector;
        host.StoryStore = stores.StoryStore;
        host.StoryDownloads = stores.StoryDownloads;
        host.CodexPictures = new CodexPictureStore(
            files,
            paths.CodexPictures,
            () => settings.Current.Ui.CodexPictures,
            loggerFactory.CreateLogger<CodexPictureStore>(),
            commander: () => gameState.Active?.Identity.FrontierId,
            shared: () => settings.Current.Ui.ShareCodexPictures,
            screenshots: D47.Core.Capabilities.Builtin.ScreenshotsCapability.TargetFolder());
        host.CodexPictureSet = new CodexPictureSet(
            host.CodexPictures,
            () => settings.Current.Ui.CodexPictures,
            files,
            paths.ShippedCodexPlaceholders,
            D47.Core.Capabilities.Builtin.ScreenshotsCapability.TargetFolder(),
            new CodexPicturePublisher(
                host.CodexPictures,
                () => D47.Core.Interface.CodexPublishToken.Resolve(
                    host.Secrets.TryGet(D47.Core.Interface.CodexPublishToken.SecretName, out var stored) ? stored : null, Environment.GetEnvironmentVariable),
                () => D47.Core.Interface.CodexPublishToken.Present(host.Secrets.Names.Contains(D47.Core.Interface.CodexPublishToken.SecretName), Environment.GetEnvironmentVariable),
                loggerFactory.CreateLogger<CodexPicturePublisher>()));
        host.Screenshots = new ScreenshotSet(
            files,
            D47.Core.Capabilities.Builtin.ScreenshotsCapability.TargetFolder(),
            paths.ScreenshotThumbnails,
            host.CodexPictures.ScreenshotsCutFrom,
            recycle: RecycleFile,
            bmpFolder: D47.Core.Journal.EliteScreenshot.Folder(),
            codex: new CodexLinks(
                name => [.. host.CodexPictures.PicturesCutFrom(name)
                    .Where(key => string.Equals(host.CodexPictures.LocalScreenshot(key), name, StringComparison.OrdinalIgnoreCase))],
                host.CodexPictures.ScreenshotRenamed,
                host.CodexPictures.RemoveLocal));
        host.StoryRatings = stores.StoryRatings;
        host.StoryBench = stores.StoryBench;
        services.EndingAnswer.Answer = host.Narration.AnswerEnding;
        services.StoryRecapper.Write = cancellationToken => host.Narration.WriteRecapAsync(null, cancellationToken);
        host.AdventureDesk = services.AdventureDesk;
        services.AdventureDesk.PlaybackOpen = () => host.RunPlayer.Now is not null;
        services.AdventureDesk.Playback = action =>
        {
            if (host.RunPlayer.Now is null)
            {
                return "No story is playing.";
            }

            switch (action)
            {
                case "play":
                    host.RunPlayer.Resume();
                    break;
                case "pause":
                    host.RunPlayer.Pause(StoryRunPause.Commander);
                    break;
                default:
                    host.RunPlayer.Skip();
                    break;
            }

            return null;
        };
        host.LearnedPhrases = stores.LearnedPhrases;
        host.Messages = messageStore;

        // A story's cast speaks through the local voices; a pick waits, and a running story pauses, until they are ready.
        storyDirector.VoicesHere = speech.CastVoicesHere;
        storyDirector.VoicesNotReady += host.PostVoicesNotReady;
        storyDirector.Says += host.Announcer.SayAside;
        storyDirector.WritingAgain += host.Announcer.SayAside;

        // A story's opening is said before any beat of its chapter one.
        late.StoryOpening = commander => storyDirector.OpeningWaits(commander) || host.Narration.IsSayingOpening;

        // Wired while the story bench runs too; runs are told apart by when they were picked.
        var runRecords = new D47.Core.Stories.StoryRunRecord(
            files,
            foundations.Data("story-runs"),
            stores.StoryStore,
            () => gameState.Active?.Identity.FrontierId,
            host.ClipCompressor,
            new DpapiSecretProtector(),
            foundations.Log<D47.Core.Stories.StoryRunRecord>());
        messageStore.Record = runRecords;
        storyDirector.Records = runRecords;

        // Runs from before the record existed are filled once, off the tick, when the Commander is known.
        var backfillStarted = 0;

        void BackfillRunRecords()
        {
            if (gameState.Active?.Identity.FrontierId is null || Interlocked.Exchange(ref backfillStarted, 1) == 1)
            {
                return;
            }

            _ = Task.Run(() => runRecords.Backfill(
                messageStore.All,
                D47.Core.Stories.StoryRunRecord.StoredClips(
                    new D47.Core.Messages.MessageClips(files, Path.Combine(paths.Data, "messages"), new DpapiSecretProtector()))));
        }

        BackfillRunRecords();
        gameState.CommanderChanged += _ => BackfillRunRecords();

        // Chronicle entries without a Chronicler's passage are written once a launch, when the Commander is known.
        var legendsStarted = 0;

        void WriteLegendsOnce()
        {
            if (gameState.Active?.Identity.FrontierId is null || Interlocked.Exchange(ref legendsStarted, 1) == 1)
            {
                return;
            }

            host.WriteLegends();
            host.WriteArcSecret();
        }

        WriteLegendsOnce();
        gameState.CommanderChanged += _ => WriteLegendsOnce();

        // Deleting the recording deletes every clip spoken in it; the messages keep their text.
        host.OwnVoice.Changed += () =>
        {
            if (!host.OwnVoice.Exists)
            {
                _ = Task.Run(messageStore.ForgetOwnVoice);
            }

            speech.RelistChatterboxVoices();
        };

        // The same for a deleted custom voice.
        var customIds = host.CustomVoices.List().Select(voice => voice.Id).ToHashSet(StringComparer.Ordinal);

        host.CustomVoices.Changed += () =>
        {
            var now = host.CustomVoices.List().Select(voice => voice.Id).ToHashSet(StringComparer.Ordinal);

            foreach (var gone in customIds.Where(id => !now.Contains(id)).ToList())
            {
                _ = Task.Run(() => messageStore.ForgetCustomVoice(gone));
            }

            customIds = now;
            speech.RelistChatterboxVoices();
        };

        if (!host.OwnVoice.Exists)
        {
            _ = Task.Run(messageStore.ForgetOwnVoice);
        }
        host.Galaxy = services.Galaxy;
        host.StarSystems = services.StarSystems;
        host.JournalDirectory = stores.JournalDirectory;
        host.History = history;
        host.Commanders = new CommanderRoster(
            () => history.Commanders,
            () => history.CommanderFilesExamined,
            () => gameState.Active?.Identity.FrontierId,
            () => gameState.IsOffDuty,
            loop.Feed.Picks.Enqueue);
        host._startedLogging = foundations.StartedLogging;

        // Through the dispatcher: the walk raises this on the thread pool thread WarmUp put it on (#148).
        history.Changed += host.ShowHistory;
        host.Rescanner = new LoadoutRescanner(
            gameState, stores.Loadouts, host.Files, stores.JournalDirectory, loggerFactory, () => DateTimeOffset.Now);
        host._bookmarks = stores.Bookmarks;
        host.Pins = stores.Pins;
        host.Expeditions = stores.Expeditions;
        host.SurfaceMarks = stores.SurfaceMarks;
        host.EarlierFinds = services.EarlierFinds;
        host.SurveyedBiology = services.SurveyedBiology;

        host.BookmarkPhrasesTaken = () => late.Router is null
            ? []
            : BookmarksCapability.TakenPhrases(late.Router.Book);

        host.Plans = stores.PlanBook;
        host.SavedRoutes = stores.SavedRoutes;

        // Every system name d47 already holds, for the finder that picks them out of text (#156).
        var systemsInPlay = new D47.Core.Knowledge.SystemsInPlay();

        systemsInPlay.Add(() => [services.ClipboardOffer.Text]);
        systemsInPlay.Add(() => D47.Core.Knowledge.CommanderSystems.Of(gameState.Active));
        systemsInPlay.Add(() => stores.Route.Current.Hops.Select(hop => hop.StarSystem));
        systemsInPlay.Add(() => D47.Core.Knowledge.EngineerDirectory.All.Select(engineer => engineer.System));
        systemsInPlay.Add(() => D47.Core.Knowledge.LoreDirectory.All.Select(entry => entry.Name));
        systemsInPlay.Add(stores.PlanBook.Systems);
        systemsInPlay.Add(stores.CommodityBoard.Systems);
        systemsInPlay.Add(() => services.Galaxy.Names);

        host.SystemsInPlay = systemsInPlay;
        host.Clipboard = services.Clipboard;
        host.Controllers = services.Controllers;
        host.Commodities = stores.CommodityBoard;
        host.Sourcing = stores.SourcingBoard;
        host.Cargo = stores.CargoBoard;
        host.GalaxySearches = stores.GalaxySearchBoard;
        host.SavedSearches = stores.SavedSearches;
        host.SearchHistory = stores.SearchHistory;
        host.SignalSightings = stores.SignalSightings;
        host.CommsChannels = stores.CommsChannels;
        host._commsSelection = new D47.App.Panel.CommsSelectionMemory(
            stores.CommsChannels, foundations.ViewState, action => Avalonia.Threading.Dispatcher.UIThread.Post(action), TimeProvider.System);
        host.TravelLog = stores.TravelLog;
        host.OwnScans = stores.OwnScans;

        host.ReservedPhrases = PhrasesAlreadyTaken(capabilities, registry.OtherDynamicCommands());

        host.CoverageRecorder = services.Coverage;
        services.Coverage?.Follow(capabilities, settings);

        var usage = new D47.App.Usage.UsageReporter(
            Path.Combine(paths.Data, "usage-counts.json"),
            files,
            () => settings.Current.Usage.Counts,
            () => DateTimeOffset.UtcNow,
            canSend: !paths.IsTestDrive,
            loggerFactory.CreateLogger<D47.App.Usage.UsageReporter>());
        usage.Follow(capabilities);
        settings.Changed += _ => usage.SettingsChanged();
        host.UsageReporter = usage;

        settings.Changed += _ => registry.WebApp.SettingsChanged();
        host.WebApp = registry.WebApp;

        var storyLogger = loggerFactory.CreateLogger<D47.Core.Adventures.AdventureBook>();

        // On the pool: a tool can be run from any thread, the tick's included, and recording saves the adventures file.
        void RecordForStories(D47.Core.Adventures.D47Event? made)
        {
            if (made is null)
            {
                return;
            }

            var frontierId = gameState.Active?.Identity.FrontierId;

            _ = Task.Run(() =>
            {
                try
                {
                    stores.AdventureBook.Record(frontierId, made);
                }
                catch (Exception ex)
                {
                    storyLogger.LogWarning(ex, "Could not record the d47 event {Event}", made.Name);
                }
            });
        }

        capabilities.ToolInvoked += invocation => RecordForStories(D47.Core.Adventures.D47Event.Ran(invocation, DateTimeOffset.Now));
        checklists.LineAdded += scope => RecordForStories(D47.Core.Adventures.D47Event.LineAdded(scope, DateTimeOffset.Now));
        host.CodexPictureSet.PictureSaved += key =>
        {
            if (key.EntryId is not { } entryId)
            {
                return;
            }

            var onRecord = gameState.Active?.CodexLedger.Logged.Contains((entryId, key.RegionId)) == true;

            RecordForStories(D47.Core.Adventures.D47Event.PictureSaved(entryId, key.RegionId, onRecord, DateTimeOffset.Now));
        };

        host.AudioRecorder = services.Recording;
        host.InputTrace = services.InputTrace;
        host.ScreenCapture = services.ScreenCapture;

        // Captured audio becomes words on the thread pool, never on the audio thread that produced it.
        gate.Captured += host.Listener.TranscribeAsync;

        // The route reader lives in the tick closure, so the host reaches it through this rather than owning
        // it — proper-noun biasing wants the systems the Commander is about to arrive in, and those are only
        // in the route file.
        host._route = () => stores.Route.Current;
        host.LiveRoute = loop.Feed.LiveRoute;
        host._modulePower = () => stores.ModulePower.Current;

        // Two sources, one gate (Phase 53).
        services.PushToTalk.Pressed += sources.KeyPressed;
        services.PushToTalk.Released += sources.KeyReleased;
        services.PushToTalkButton.Pressed += sources.ButtonPressed;
        services.PushToTalkButton.Released += sources.ButtonReleased;

        sources.Pressed += () => gate.KeyDown(DateTimeOffset.Now, PttTarget.Core);
        sources.Released += () => gate.KeyUp(PttTarget.Core);

        // Cancel, on press and once (#221).
        host.Listener.CancelButton.Pressed += () => host.CancelNow();

        // That d47 is listening, said both ways.
        gate.Started += () => host.Voice.EnterState(Core.Audio.LoopState.Listening);
        gate.Started += () => host.RunPlayer.Pause(StoryRunPause.PushToTalk);
        gate.Started += () => host.BookPlayer.Pause(StoryRunPause.PushToTalk);
        gate.Started += () => host.Video.Pause(VideoPause.PushToTalk);

        // Only the discarded case.
        gate.Ended += reason =>
        {
            if (reason == UtteranceEnd.TooShort)
            {
                host.Voice.EnterState(Core.Audio.LoopState.Idle);
            }
        };

        // The audio folder, which the Commander can add to while d47 is running.
        host._reloadAudio = () => host.RebuildAudio(paths, services.DropsLogger, services.CueLogger);
        host._audioWatch = new AudioFolderWatch(
            paths.Audio,
            host._reloadAudio,
            loggerFactory.CreateLogger<AudioFolderWatch>());

        Directory.CreateDirectory(paths.Books);
        host._bookWatch = new AudioFolderWatch(
            paths.Books,
            () => host._booksHost?.NotifyFilesChanged(),
            loggerFactory.CreateLogger<AudioFolderWatch>());

        if (Directory.Exists(paths.MusicPack))
        {
            host._musicPackWatch = new AudioFolderWatch(
                paths.MusicPack,
                host._reloadAudio,
                loggerFactory.CreateLogger<AudioFolderWatch>());
        }

        host.MusicPack = new MusicPackStore(
            paths.MusicPack,
            () => host.Settings.Current.Ui.MusicLibrary,
            () => host.MusicRejects.Rows,
            new MusicPackDisk(),
            MusicPackStore.CreateClient(),
            loggerFactory.CreateLogger<MusicPackStore>());
        host.MusicPack.Landed += host._reloadAudio;
        var podcasts = new PodcastStore(
            paths.Podcasts,
            () => host.Settings.Current.Podcasts.FeedUris(),
            files,
            PodcastStore.CreateClient(),
            loggerFactory.CreateLogger<PodcastStore>());
        host.Podcasts = podcasts;
        var episodeClient = HttpRangeStream.CreateClient();
        var episodeDecoder = new MediaFoundationDecoder();
        var podcastPlayer = new Core.Podcasts.PodcastPlayer(
            host.Audio,
            host.Music,
            episode => HttpRangeStream.Episode(episode.Title, episode.Enclosure, episodeClient, episodeDecoder),
            files,
            paths.PodcastListening,
            loggerFactory.CreateLogger<Core.Podcasts.PodcastPlayer>(),
            playFor: feed => host.Settings.Current.Podcasts.PlayFor(feed));
        host.PodcastPlayer = podcastPlayer;
        host.BookPlayer.TakesTurnsWith(podcastPlayer);
        host.Video.TakesTurnsWith(podcastPlayer);
        var podcastSearch = new PodcastSearchClient(PodcastStore.CreateClient(), loggerFactory.CreateLogger<PodcastSearchClient>());
        host.PodcastSearch = podcastSearch;
        host.PodcastDesk = new Core.Podcasts.PodcastDesk(
            podcastPlayer,
            () => podcasts.Shows,
            podcasts.RefreshAllAsync,
            podcastSearch.SearchAsync,
            feed => podcasts.AddAsync(feed, host.Settings),
            feed => host.Settings.Current.Podcasts.PlayFor(feed),
            (feed, continuous, order) => host.Settings.Replace(
                "a podcast show's autoplay or order was set",
                current => current with { Podcasts = current.Podcasts.WithPlay(feed, continuous, order) }));
        host.Music.Played += track => _ = host.MusicPack.Played(track);
        host.MusicRejectDeleter = new MusicRejectDeleter(
            paths.MusicPack,
            host.MusicRejects,
            files,
            () => MusicPublishToken.Resolve(
                host.Secrets.TryGet(MusicPublishToken.SecretName, out var stored) ? stored : null, Environment.GetEnvironmentVariable),
            Environment.GetEnvironmentVariable,
            () => MusicRejectDeleter.TempZip(new MusicPackDisk()),
            loggerFactory.CreateLogger<MusicRejectDeleter>());

        return host;
    }

    private static void RegisterHostTicks(AppHost host, FoundationParts foundations, StoreParts stores, LoopParts loop, ServiceParts services, CapabilityParts registry, CrewParts crew, LateBound late)
    {
        var settings = foundations.Settings;
        var adventureBook = stores.AdventureBook;
        var gameState = stores.GameState;
        var feed = loop.Feed;
        var tick = loop.Tick;
        var reconciler = services.Reconciler;
        var shipPlans = services.ShipPlans;

        // Hands-free listening uploads and bills on a hosted hearing, model or voice, so it stops while away.
        services.Gate.VoiceOpeningStopped = () =>
            host.PaidCallsStopped
            && (SttProviderCatalog.Selected(settings.Current.Listening.Provider).Hosted
                || host.Turns.Provider is { RunsOnThisMachine: false }
                || (host.Speech.Speaker(VoiceGroup.Aboard) is { } aboard && TtsProviderCatalog.Selected(aboard.Id).Billed));

        // Push-to-talk, sampled here rather than hooked.
        tick.Add("push-to-talk", context =>
        {
            services.PushToTalk.Poll();
            host.Listener.CommsKey.Poll();

            // And the stick, on the same tick (Phase 53).
            Listener.PollTheStick(services.SampledControllers, services.PushToTalkButton, host.Listener.CommsButton, host.Listener.CancelButton, host.ActionButtons, host._logger, host.ControllerButtons.Poll(context.Now));

            // Whether the device is actually delivering audio, which only it knows and which is half of what
            // the panel's microphone indicator says.
            services.Gate.Capturing = services.Microphone.IsCapturing;

            // Where the hands-free gate opens and closes.
            services.Gate.Poll(context.Now);
        });

        // After "journal", for this tick's events.
        tick.Add("presence", context => host.Presence.Tick(
            context.Now, feed.Arrived, services.SampledControllers.Poll(), settings.Current.Presence.AwayMinutes));

        // Windows moves its own default endpoint silently; nothing else notices while d47 holds a device
        // open, so this asks (#67).
        tick.Add("default-audio-devices", context =>
        {
            host.FollowOutputDevice(context.Now);
            host.Listener.FollowInputDevice(context.Now);
        });

        // The async half of a synchronous tick.
        tick.Add("macros", _ => services.Macros.Poll(() => PhrasesAlreadyTaken(registry.Capabilities, registry.OtherDynamicCommands())));

        host._bindingConflicts = new BindingConflictWatch(
            () => settings.Current,
            () => [.. settings.Sections.SelectMany(section => section.Rows)],
            () => services.Switches.Switches,
            () => services.Binds.Current,
            () => services.SampledControllers.IsSettled,
            services.SampledControllers.Poll);

        host._bindingErrors = new BindingErrorsWatch(
            foundations.Files,
            BindsResolver.DefaultBindingsDirectory(),
            () => services.EliteWindow.StartedAt,
            foundations.LoggerFactory.CreateLogger<BindingErrorsWatch>());

        // Reads and writes files, so never on the tick.
        void KeepBindingsCopy() => _ = Task.Run(() => services.BindingProfiles.KeepAutomaticCopy(DateTimeOffset.Now));

        KeepBindingsCopy();

        // Same shape, same reason: a file Elite owns, re-read only when it moves.
        tick.Add("binds", context =>
        {
            host._bindingErrors.Poll(context.Now);

            if (services.Binds.Poll())
            {
                KeepBindingsCopy();
                host.BindsChanged?.Invoke();
            }

            // The Transcript tab's notice follows the conflicts whether or not the callout is on.
            if (host._bindingConflicts.Poll())
            {
                var count = host._bindingConflicts.Current?.Count ?? 0;
                Avalonia.Threading.Dispatcher.UIThread.Post(() => host.Panel.BindingConflictCount = count);
            }
        });

        // The switch path, in the tick's own shape: read the file if it changed, read the hardware, decide.
        tick.Add("switches", context =>
        {
            services.Switches.Poll();

            // One snapshot for both fields, so the pages and the one showing were true together.
            var panel = host.PanelRouting.Snapshot;

            reconciler.Poll(
                new SwitchTick
                {
                    Now = context.Now,
                    Readings = services.SampledControllers.PollWithPresses(),
                    Status = stores.Status.Current,
                    Binds = late.Binds!(),

                    // Gated by key injection as well as by its own row.
                    Enabled = settings.Current.Actions.Keyboard && settings.Current.Actions.Switches,

                    // Their own rows alone: neither sends to Elite.
                    HeadsetEnabled = settings.Current.Actions.HeadsetView,
                    ChordsEnabled = settings.Current.Actions.SwitchChords,
                    Destinations = panel.Destinations,
                    Showing = panel.Showing,
                },
                services.Switches.Switches);

            // The annunciator, on whichever surfaces are up.
            host.ShowSwitches(SwitchCapability.Annunciator(reconciler.States));
        });

        // The first thing d47 does that nothing external triggers (Phase 24).
        if (services.TimersAndAlarms is { } clocks)
        {
            tick.Add("reminders", context =>
            {
                clocks.Alarms.Poll();
                host.Announcer.SoundReminders(clocks.Timekeeper.Poll(context.Now));
            });
        }

        // Ship builds are hand-editable, and buying a hull the Commander had planned for offers to adopt the
        // plan onto it rather than making them re-point it (Phase 26).
        tick.Add("ships", context =>
        {
            stores.ShipBuilds.Poll();
            services.OnFootBuilds.Poll();

            // Before adoption, so a sale and a purchase reusing its id in one batch are taken in that order.
            shipPlans.DropGone(feed.Arrived);

            if (settings.Current.Checklists.RemoveFulfilled)
            {
                shipPlans.DropMetSlots();
            }

            // Both halves of the same offer.
            var announce = !context.IsFirst && !gameState.IsOffDuty;

            foreach (var adopted in shipPlans.Observe(feed.Arrived, announce).Concat(services.OnFootPlans.Observe(feed.Arrived)))
            {
                host.Panel.Append($"{adopted}{Environment.NewLine}");
                _ = host.Voice.AnnounceAsync(adopted);
            }
        });

        // The cores the Commander wrote, on the tick like every other store.
        tick.Add("own cores", _ => services.OwnPersonas.Poll());

        // After "journal"; the move and a possible first's read-out are posted to the UI thread, so the tick does not wait.
        tick.Add("codex entry page", context =>
        {
            var commander = gameState.Active;
            var seen = context.IsFirst ? null : D47.Core.Journal.CodexFirstSeen.Newest(feed.Arrived, commander?.CodexLedger, D47.Core.Knowledge.CodexCatalogue.Table);

            host.PanelRouting.OpenDiscovered(feed.Arrived, context.IsFirst, settings.Current.Ui.OpenNewCodexEntries, seen);

            if (seen is not null)
            {
                var body = seen is { SystemAddress: { } address, BodyId: { } bodyId } ? commander?.Scans.For(address, bodyId)?.BodyName : null;

                Avalonia.Threading.Dispatcher.UIThread.Post(() => host.Panel.ShowRegionFirst(seen, body));
            }
        });

        tick.Add("core absences", context => host.Absences.Observe(feed.Arrived, context.IsFirst, host.Personas.Current.Id));

        // After "journal"; a command in the backlog never runs, and the turn is posted, so the tick does not wait.
        tick.Add("chat-box commands", context =>
        {
            if (context.IsFirst)
            {
                return;
            }

            foreach (var command in ChatBoxCommands.Read(feed.Arrived))
            {
                host.ChatBoxCommand?.Invoke(command);
            }
        });

        // A core per ship (Phase 35).
        tick.Add("ship cores", context =>
        {
            services.ShipCoreStore.Poll();

            if (services.ShipCores.Observe(context.Since) is { } due)
            {
                host.PutCoreAboard(due);
            }
        });

        // What d47 remembers, on the tick like every other store (Phase 31).
        var expiry = new MemoryExpiryPacing(ExpiryEvery);

        tick.Add("memory", context =>
        {
            stores.Memories.Poll();

            if (!settings.Current.Memory.Enabled)
            {
                // Off means no new writes and nothing reaching the prompt.
                host.ApplyRecall(null);
                return;
            }

            if (!gameState.IsOffDuty)
            {
                stores.MemoryObserver.Observe(gameState.Active, context.Now);
                stores.MemoryObserver.Touch(gameState.Active, context.Now);
            }

            // Once at startup and then rarely.
            if (expiry.TryBegin(context.Now, out var firstPass))
            {
                host.ReportExpiredMemories(
                    stores.MemoryBook.Expire(context.Now, MemoryCapability.ExpiryOf(settings.Current.Memory)),
                    firstPass);
            }

            host.ApplyRecall(stores.MemoryBook.Recall());
        });

        // The arcs, on the tick because goals.json is hand-editable, so a removed list or a mined mark edited
        // by hand is live without a restart.
        tick.Add("goals", _ => stores.Goals.Poll());

        // The adventures file is hand-editable and polled like the others. When a stamp has moved - Begin, Begin
        // again, a hand edit - the walk the book asked for is started here, reading up to where the journal tail has
        // read, and run on the pool; the book holds live events until a later tick adopts the walk's result.
        var storyWaking = new D47.Core.Stories.StoryWaking(crew.StoryDirector, stores.StoryStore, adventureBook, gameState, new StoryWakingVoice(host));
        var walked = new System.Collections.Concurrent.ConcurrentQueue<D47.Core.Adventures.AdventureWalkResult>();

        tick.Add("adventures", context =>
        {
            stores.AdventureStore.Poll();

            while (walked.TryDequeue(out var result))
            {
                adventureBook.Adopt(result);
            }

            if (adventureBook.StartWalk(stores.JournalDirectory, stores.Journal.Mark) is { } walk)
            {
                _ = Task.Run(() => walked.Enqueue(walk.Run()));
            }

            storyWaking.Tick(feed.Arrived, context.Now);
        });

        tick.Add("callout-drain", _ => host.Announcer.SpeakPending());

        // Ambience follows Elite's music track where its folder has tracks, and otherwise the situation
        // Status.json states, sampled on the tick after the journal has been read. It follows the game only while
        // Elite runs; the process check lists processes while Elite is down, so it runs every two seconds.
        var eliteCheckedAt = DateTimeOffset.MinValue;

        tick.Add("ambience", context =>
        {
            if (context.Now - eliteCheckedAt >= TimeSpan.FromSeconds(2))
            {
                eliteCheckedAt = context.Now;
                var running = host.Elite.IsRunning;
                gameState.GameRunning(running);
                host.Music.GameRunning(running);
                host.Voice.GameRunning = running;
            }

            host.Music.Follow(
                stores.Status.Current,
                feed.EliteMusic.Track,
                context.Now,
                feed.Arrived,
                feed.Settlement.Held,
                feed.Settlement.InGroundConflict);
        });

        // Reads no game state; registered after the journal poll all the same. Only queues a save.
        tick.Add("podcast", context => host.PodcastPlayer?.Tick(context.Now));

        // After ambience, so it reads this tick's running state.
        var viewState = foundations.ViewState;
        var bgsTickSource = new D47.Knowledge.InfomancerBgsTickSource(
            foundations.LoggerFactory.CreateLogger<D47.Knowledge.InfomancerBgsTickSource>());
        var galNetSource = new D47.Knowledge.FrontierGalNetSource(
            foundations.LoggerFactory.CreateLogger<D47.Knowledge.FrontierGalNetSource>());
        var serverStatusSource = new D47.Knowledge.FrontierServerStatusSource(
            foundations.LoggerFactory.CreateLogger<D47.Knowledge.FrontierServerStatusSource>());
        var colonisationPlanService = new D47.Knowledge.RavenColonialPlanService(
            foundations.LoggerFactory.CreateLogger<D47.Knowledge.RavenColonialPlanService>());
        host._feedSources.AddRange([bgsTickSource, galNetSource, serverStatusSource, loop.Eddn, colonisationPlanService]);
        var watchStore = new D47.Core.Watches.WatchStore(
            foundations.Paths.WatchesFile,
            foundations.Files,
            foundations.LoggerFactory.CreateLogger<D47.Core.Watches.WatchStore>());
        var bgsTick = host.BgsTick = new BgsTickWatch(
            bgsTickSource,
            () => gameState.IsGameRunning || watchStore.Watches.Any(watch => watch is { Enabled: true, Kind: not D47.Core.Watches.WatchKind.NextSystem }),
            () => viewState.Load().BgsTickLast,
            last => viewState.Save(viewState.Load() with { BgsTickLast = last }),
            foundations.LoggerFactory.CreateLogger<BgsTickWatch>());

        tick.Add("bgs-tick", context => bgsTick.Poll(context.Now));

        var galNet = host.GalNet = new GalNetWatch(
            galNetSource,
            new GalNetArchive(
                foundations.Paths.GalNet,
                foundations.Files,
                foundations.LoggerFactory.CreateLogger<GalNetArchive>()),
            foundations.LoggerFactory.CreateLogger<GalNetWatch>());

        tick.Add("galnet", context => galNet.Poll(context.Now));

        // After bgs-tick, so a new tick is seen on the poll it arrives.
        var campaignFronts = host.CampaignFronts = new D47.Core.Campaigns.CampaignFrontsWatch(
            (faction, refresh, cancellationToken) => services.Galaxy.FactionAsync(faction, cancellationToken, refresh),
            () => gameState.Active,
            stores.Campaigns,
            stores.SquadronFactions,
            () => bgsTick.Last,
            stores.CampaignSystems,
            foundations.LoggerFactory.CreateLogger<D47.Core.Campaigns.CampaignFrontsWatch>());

        D47.Core.Campaigns.CampaignFrontsSnapshot? secretSeen = null;

        tick.Add(
            "campaign-fronts",
            context =>
            {
                campaignFronts.Poll(context.Now);

                // A Nemesis named before its secret could be written gets one once a report is computed.
                if (!ReferenceEquals(campaignFronts.Snapshot, secretSeen))
                {
                    secretSeen = campaignFronts.Snapshot;
                    host.WriteArcSecret();
                }

                // Reads the fronts that poll computed.
                stores.CampaignFocus.Poll();
            });

        var powerplayOrders = host.PowerplayOrders = new D47.Core.Powerplay.PowerplayOrdersWatch(
            services.StarSystems.ControlledSystemsAsync,
            services.StarSystems.AcquiredNearAsync,
            services.StarSystems.RivalSystemsNearAsync,
            () => gameState.Active,
            foundations.LoggerFactory.CreateLogger<D47.Core.Powerplay.PowerplayOrdersWatch>());

        tick.Add("powerplay-orders", context => powerplayOrders.Poll(context.Now));

        // After bgs-tick, so it reads this tick's BGS tick.
        var watches = host.Watches = new D47.Core.Watches.WatchRunner(
            watchStore,
            services.TradePlanner,
            () => bgsTick.Last,
            () => galNet.Arrived,
            foundations.LoggerFactory.CreateLogger<D47.Core.Watches.WatchRunner>())
        {
            Audible = () => settings.Current.Callouts is { Enabled: true, Watches: true },

            // Null while Elite is closed, so the last system in an old journal is not taken for an arrival.
            CurrentSystem = () => gameState.IsGameRunning ? gameState.Active?.Location.StarSystem : null,
            Galaxy = () => services.Galaxy,
            Route = () => host.Route,
        };

        tick.Add("watches", context => watches.Poll(context.Now));

        // Elite's HUD matrix is a file, so it is read on the pool at start and when the theme changes, never in the subscriber.
        var hud = new System.Runtime.CompilerServices.StrongBox<D47.Core.Interface.GuiColourMatrix?>();
        void ReadHud() => _ = Task.Run(() => hud.Value = settings.Current.Ui.Theme == D47.Core.Interface.ThemeCatalog.ElitePaletteId
            ? D47.Core.Interface.ElitePalette.Read(foundations.Files, D47.Core.Interface.ElitePalette.DefaultPath())
            : null);
        ReadHud();
        settings.Changed += change =>
        {
            if (change.Key.Equals(InterfaceCapability.ThemeKey, StringComparison.OrdinalIgnoreCase))
            {
                ReadHud();
            }
        };

        var snapshotStores = new D47.Core.Web.WebSnapshotStores
        {
            Checklists = stores.Checklists.List,
            Goals = stores.GoalBook,
            Watches = watchStore,
            RoutePlans = stores.PlanBook,
        };
        var webSnapshots = host._webSnapshots = new D47.Core.Web.WebSnapshotUpload(
            () => settings.Current,
            () => gameState.Active,
            (state, now) => D47.Core.Web.WebSnapshotBuilder.Build(state, snapshotStores, settings.Current.Ui.Theme, hud.Value, TimeZoneInfo.Local, now),
            registry.WebApp,
            registry.WebAppClient,
            canSend: !foundations.Paths.IsTestDrive,
            TimeProvider.System,
            foundations.LoggerFactory.CreateLogger<D47.Core.Web.WebSnapshotUpload>());

        tick.Add("web-snapshot", context => webSnapshots.Tick(context.Now));

        host.WatchesDesk = new D47.App.Panel.WatchesDesk(
            watchStore,
            new D47.Core.Watches.WatchSetup(
                watchStore,
                services.Galaxy,
                services.TradePlanner),
            services.StarSystems is { } starSystems ? starSystems.PrefixNamesAsync : null,
            () => services.Galaxy);

        var serverStatus = host.ServerStatus = new ServerStatusWatch(
            serverStatusSource,
            foundations.LoggerFactory.CreateLogger<ServerStatusWatch>());

        tick.Add("server-status", context => serverStatus.Poll(context.Now));

        var colonisationPlans = host.ColonisationPlans = new ColonisationPlans(
            colonisationPlanService,
            () => gameState.Active,
            foundations.LoggerFactory.CreateLogger<ColonisationPlans>());

        tick.Add("colonisation-plans", context => colonisationPlans.Poll(context.Now));

        // One writer per secret name for the session: a send in flight keeps the key it was built over.
        var colonisationProgress = host.ColonisationProgress = new ColonisationProgress(
            secretName =>
            {
                if (!host._colonisationPlanWriters.TryGetValue(secretName, out var writer))
                {
                    host._colonisationPlanWriters[secretName] = writer = new D47.Knowledge.RavenColonialPlanWriter(
                        () => foundations.Secrets.TryGet(secretName, out var key) ? key : null);
                }

                return writer;
            },
            colonisationPlans,
            () => settings.Current,
            foundations.Secrets.Has,
            foundations.Secrets.Move,
            foundations.LoggerFactory.CreateLogger<PlanWriteQueue>());

        settings.Changed += change =>
        {
            if (change.Key == ColonisationCapability.KeyRow)
            {
                colonisationProgress.KeyChanged();
            }
        };

        tick.Add("colonisation-progress", context => colonisationProgress.Tick(
            context.IsFirst,
            gameState.IsOffDuty,
            gameState.Active?.Identity.Name,
            gameState.Active?.Identity.FrontierId,
            feed.Arrived,
            marketId => gameState.Active?.Colonisation.All.FirstOrDefault(site => site.MarketId == marketId)?.StarSystem,
            context.Now));

        // NPC voices are scoped to the system, so something has to notice the system changing.
        tick.Add("voice-scope", _ => host.FollowSystemForVoices(feed.Arrived));

        // After the journal, the adventures and voice-scope, which clears the roster on a new system.
        tick.Add("comms-channels", _ => host.FeedCommsChannels());

        // After the callouts, so a honk that reports why it did not fire is spoken in the same order it was
        // decided relative to everything else this tick.
        tick.Add("autonomous-drain", _ => host._actions.CarryOutPendingActions(stores.Autonomous, services.GameInput, host.GameState.IsOffDuty));

        // After the autonomous drain and for the same reason it exists: the tick is synchronous and a key
        // press is not.
        tick.Add("switch-drain", _ => host._actions.CarryOutReconciles(
            reconciler, services.GameInput, services.HeadsetKey, services.Chords, host.GameState.IsOffDuty, host.PanelRouting.Show));

        // Drained every tick, so page updates do not fill the shared inbox and push out module lines.
        tick.Add("module-pages", _ => host._modules?.TakeResourceUpdates());

        var moduleAudio = new D47.Core.Modules.ModuleAudio(
            host.Audio, host.Music, () => host._modules?.Host.AnyPlaying ?? false, busy => host._modules?.Host.TellBusy(busy));

        tick.Add("module-audio", context => moduleAudio.Tick(context.Now));
        tick.Add("module-media", _ => host.ModuleMedia.Tick(host.Audio.OwnMediaPlays));
    }

    private static void StartRunning(AppHost host, FoundationParts foundations, LoopParts loop, ServiceParts services, bool startTicking)
    {
        var loggerFactory = foundations.LoggerFactory;
        var settings = foundations.Settings;

        // Last, so every subscriber registered during composition is in place before the first timer-driven
        // tick — and so a failure in an earlier stage happens against a loop that never started rather than one already
        // running against half-built state.
        host._modelCatalog = new ModelCatalogRefresher(
            foundations.ModelCatalog, settings, loggerFactory.CreateLogger<ModelCatalogRefresher>());

        if (startTicking)
        {
            host.Voice.Held = FirstRun.IsNeeded(
                LlmProviderCatalog.Selected(settings.Current.Llm.Provider),
                foundations.Secrets.Has);

            host._modelCatalog.Start();
            host.MusicPack?.Start();
            host._controllerSampler = services.SampledControllers.Start();

            host._modules = new ModuleRunning(foundations.Files, foundations.Paths.Modules, settings, loggerFactory);
            host._modules.Start();

            CarryStoredControllerIds(services, settings, loggerFactory.CreateLogger<AppHost>());

            host._ticking = StartupTimer.Time(
                "tick driver", () => new TickDriver(loop.Tick, loggerFactory.CreateLogger<TickDriver>()).Start());
        }
    }

    /// <summary>Moves stored <c>NonRoamableId</c>s to HID identities once the controllers have settled; off the tick.</summary>
    private static void CarryStoredControllerIds(ServiceParts services, SettingsService settings, Microsoft.Extensions.Logging.ILogger logger)
    {
        var switches = services.Switches;

        switches.Poll();

        if (D47.Core.Hotas.StoredIdCarryOver.LegacyIds(switches.Switches, settings.Current).Count == 0)
        {
            return;
        }

        var sampled = services.SampledControllers;

        _ = Task.Run(async () =>
        {
            try
            {
                using var raw = new HotasControllers(Microsoft.Extensions.Logging.Abstractions.NullLogger<HotasControllers>.Instance);
                var give = System.Diagnostics.Stopwatch.StartNew();

                while (give.Elapsed < TimeSpan.FromMinutes(2))
                {
                    if (D47.Core.Hotas.StoredIdCarryOver.Run(raw, sampled, switches, settings, logger))
                    {
                        return;
                    }

                    await Task.Delay(TimeSpan.FromSeconds(1)).ConfigureAwait(false);
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Could not carry stored controller ids to HID identities");
            }
        });
    }

    /// <summary>Values composition reads through a closure before the stage that sets them has run.</summary>
    private sealed class LateBound
    {
        /// <summary>The resolved bindings, set by <see cref="ComposeServices"/>.</summary>
        public Func<EliteBinds>? Binds { get; set; }

        /// <summary>Whether Elite is the window in front, set by <see cref="ComposeServices"/>.</summary>
        public Func<bool>? Foreground { get; set; }

        /// <summary>The engineer solver, set by <see cref="ComposeServices"/>.</summary>
        public D47.Core.Engineers.EngineerPlanService? Unlocks { get; set; }

        /// <summary>Whether a story's opening is still to be said, set by <see cref="ComposeHost"/>.</summary>
        public Func<string?, bool>? StoryOpening { get; set; }

        /// <summary>The registry spoken help answers from, set straight after it is built.</summary>
        public CapabilityRegistry? Registry { get; set; }

        /// <summary>The router whose phrase book find_phrase reads (#229), set straight after it is built.</summary>
        public KeywordRouter? Router { get; set; }

        /// <summary>The host, for what is built before it: the voice list, the headset report, the cue library.</summary>
        public AppHost? Host { get; set; }
    }

    private sealed record FoundationParts
    {
        public required DiskFileSystem Files { get; init; }

        public required D47Settings Loaded { get; init; }

        public required IDisposable LoadingStores { get; init; }

        public required ILogger<AppHost> Logger { get; init; }

        public string Data(string file) => Path.Combine(Paths.Data, file);

        public ILogger<T> Log<T>() => LoggerFactory.CreateLogger<T>();

        public required SerilogLoggerFactory LoggerFactory { get; init; }

        public required ModelCatalogCache ModelCatalog { get; init; }

        public required AppPaths Paths { get; init; }

        public required SecretStore Secrets { get; init; }

        public required SettingsService Settings { get; init; }

        public required long StartedLogging { get; init; }

        public required string? StartupError { get; init; }

        public required SerilogVerbosityControl Verbosity { get; init; }

        public required string Version { get; init; }

        public required ViewStateStore ViewState { get; init; }
    }

    private sealed record StoreParts
    {
        public required D47.Core.Activities.ActivityLedger Activities { get; init; }

        public required D47.Core.Adventures.ActivityBars ActivityBars { get; init; }

        public required D47.Core.Adventures.AdventureBook AdventureBook { get; init; }

        public required D47.Core.Adventures.AdventureStore AdventureStore { get; init; }

        public required AutonomousActionRunner Autonomous { get; init; }

        public required Action BackfillGoals { get; init; }

        public required BookmarkStore Bookmarks { get; init; }

        public required D47.Core.Knowledge.PinStore Pins { get; init; }

        public required SurfaceMarks SurfaceMarks { get; init; }

        public required D47.Core.Knowledge.SavedSearchStore SavedSearches { get; init; }

        public required D47.Core.Knowledge.SearchHistory SearchHistory { get; init; }

        public required D47.Core.Knowledge.SquadronFactions SquadronFactions { get; init; }

        public required D47.Core.Campaigns.CampaignStore Campaigns { get; init; }

        public required D47.Core.Campaigns.FactionSystemsSeen CampaignSystems { get; init; }

        public required D47.Core.Campaigns.CampaignFocus CampaignFocus { get; init; }

        public required CalloutEngine Callouts { get; init; }

        public required D47.Core.Knowledge.BestCargoBoard CargoBoard { get; init; }

        public required CartographyLedger Cartography { get; init; }

        public required ChecklistService Checklists { get; init; }

        public required D47.Core.Knowledge.CommodityBoard CommodityBoard { get; init; }

        public required CommodityLedger CommodityLedger { get; init; }

        public required D47.Core.Knowledge.CommunityGoalSearch CommunityGoalSearch { get; init; }

        public required OutstandingCrimes Crimes { get; init; }

        public required DebriefBook DebriefBook { get; init; }

        public required ExobiologyLedger Exobiology { get; init; }

        public required NearbyFight Fight { get; init; }

        public required D47.Core.Knowledge.GalaxySearchBoard GalaxySearchBoard { get; init; }

        public required GameStateStore GameState { get; init; }

        public required D47.Core.Goals.GoalBook GoalBook { get; init; }

        public required D47.Core.Goals.GoalStore Goals { get; init; }

        public required HandInOffer HandInOffer { get; init; }

        public required NeutronOffer NeutronOffer { get; init; }

        public required PassengerStopOffer PassengerStop { get; init; }

        public required MissionStopOffer MissionStop { get; init; }

        public required HeardNamesStore HeardNames { get; init; }

        public required HistoryBackfill History { get; init; }

        public required JournalSpine Journal { get; init; }

        public required string JournalDirectory { get; init; }

        public required D47.Core.Reminders.JournalReminderStore JournalReminders { get; init; }

        public required D47.Core.CaptainsLog.CaptainsLogStore CaptainsLog { get; init; }

        public required KitStore Kit { get; init; }

        public required LastFoundSystem LastFoundSystem { get; init; }

        public required LearnedPhrasesStore LearnedPhrases { get; init; }

        public required LoadoutStore Loadouts { get; init; }

        public required LoreBook Lore { get; init; }

        public required LoreVisits LoreVisits { get; init; }

        public required MailLedger Mail { get; init; }

        public required D47.Core.Journal.RegionFirstBook RegionFirsts { get; init; }

        public required D47.Core.Journal.SignalSightings SignalSightings { get; init; }

        public required D47.Core.Journal.TraderSightings TraderSightings { get; init; }

        public required D47.Core.Journal.CommanderLog CommanderLog { get; init; }

        public required D47.Core.Journal.CommanderErases CommanderErases { get; init; }

        public required D47.Core.Journal.FriendRoster Friends { get; init; }

        public required D47.Core.Conversation.CommsChannels CommsChannels { get; init; }

        public required D47.Core.Journal.TravelLog TravelLog { get; init; }

        public required D47.Core.Journal.FullyFoundSystems FullyFound { get; init; }

        public required D47.Core.Journal.HullHistory Hulls { get; init; }

        public required D47.Core.Knowledge.GuardianLogStore GuardianLogs { get; init; }

        public required D47.Core.Powerplay.PowerplayAssignmentStore PowerplayAssignments { get; init; }

        public required D47.Core.Powerplay.PowerplayOrderStore PowerplayOrderStore { get; init; }

        public required D47.Core.Journal.OwnScanIndex OwnScans { get; init; }

        public required D47.Core.Knowledge.MarketBook MarketBook { get; init; }

        public required D47.Core.Knowledge.MarketReader Markets { get; init; }

        public required MemoryStore Memories { get; init; }

        public required MemoryBook MemoryBook { get; init; }

        public required MemoryObserver MemoryObserver { get; init; }

        public required D47.Core.Messages.MessageStore MessageStore { get; init; }

        public required D47.Core.Mining.MiningTargetStore MiningTargets { get; init; }

        public required ModulePowerReader ModulePower { get; init; }

        public required D47.Core.Knowledge.RoutePlanBook PlanBook { get; init; }

        public required D47.Core.Knowledge.SavedRouteBook SavedRoutes { get; init; }

        public required D47.Core.Knowledge.ExpeditionBook Expeditions { get; init; }

        public required D47.Core.Knowledge.MissionRouteBook MissionRoutes { get; init; }

        public required NavRouteReader Route { get; init; }

        public required SamplingStore Sampling { get; init; }

        public required SceneTracker Scenes { get; init; }

        public required ShipBuildStore ShipBuilds { get; init; }

        public required D47.Core.Knowledge.SourcingBoard SourcingBoard { get; init; }

        public required StandingWarnings StandingWarnings { get; init; }

        public required GameStatusReader Status { get; init; }

        public required D47.Core.Stories.StoryChapterArchive StoryArchive { get; init; }

        /// <summary>Null unless D47_STORY_BENCH was 1 at startup.</summary>
        public required D47.Core.Stories.StoryBench? StoryBench { get; init; }

        public required Func<D47.Core.Stories.StoryCatalog> StoryCatalog { get; init; }

        public required D47.Core.Stories.StoryClueCallout StoryClue { get; init; }

        public required StoryDownloader StoryDownloads { get; init; }

        public required D47.Core.Stories.StoryReactionCallout StoryReaction { get; init; }

        public required StoryRatingClient StoryRatings { get; init; }

        public required D47.Core.Stories.StoryStore StoryStore { get; init; }
    }

    private sealed record LoopParts
    {
        public required JournalTick Feed { get; init; }

        public required TickLoop Tick { get; init; }

        public required D47.Knowledge.EddnUploader Eddn { get; init; }

        public required EliteWindow EliteWindow { get; init; }
    }

    private sealed record ServiceParts
    {
        public required D47.Core.Knowledge.ICommunityBiology CommunityBiology { get; init; }

        public required D47.Core.Knowledge.IRegionFirstReport RegionFirstReport { get; init; }

        public required D47.Core.Knowledge.EarlierFinds EarlierFinds { get; init; }

        public required D47.Core.Knowledge.SurveyedBiology SurveyedBiology { get; init; }

        public required D47.Core.Capabilities.Builtin.AdventureCapability.AdventureDesk AdventureDesk { get; init; }

        public required AudioArbiter Audio { get; init; }

        public required WasapiAudioSink AudioSink { get; init; }

        public required VoiceAuditions Auditions { get; init; }

        public required D47.Core.Capabilities.Builtin.AdventureCapability.BeatRefusal BeatRefusal { get; init; }

        public required BindingProfiles BindingProfiles { get; init; }

        public required BindsWatch Binds { get; init; }

        public required BuildTalk BuildTalk { get; init; }

        public required IDisposable BuildingRegistry { get; init; }

        public required TurnCancellation Cancellation { get; init; }

        public required DesktopClipboard Clipboard { get; init; }

        public required ClipboardOffer ClipboardOffer { get; init; }

        public required HidControllers Controllers { get; init; }

        public required Coverage.CoverageRecorder? Coverage { get; init; }

        public required ILogger<CueLibrary> CueLogger { get; init; }

        public required CueLibrary Cues { get; init; }

        public required CustomVoices CustomVoices { get; init; }

        public required ILogger<FolderAudioSource> DropsLogger { get; init; }

        public required EchoCanceller Echo { get; init; }

        public required EliteWindow EliteWindow { get; init; }

        public required D47.Core.Capabilities.Builtin.AdventureCapability.EndingAnswer EndingAnswer { get; init; }

        public required D47.Core.Capabilities.Builtin.AdventureCapability.StoryRecapper StoryRecapper { get; init; }

        public required D47.Core.Knowledge.GalaxySearchNames Galaxy { get; init; }

        public required OffDutyGameInput GameInput { get; init; }

        public required ListenGate Gate { get; init; }

        public required HeadsetViewKey HeadsetKey { get; init; }

        public required ChordSender Chords { get; init; }

        public required System.Runtime.CompilerServices.StrongBox<DateTimeOffset?> HeardAt { get; init; }

        public required ScancodeInjector Injector { get; init; }

        public required Diagnostics.InputTraceWriter? InputTrace { get; init; }

        public required LlmAvailabilityState LlmAvailability { get; init; }

        public required D47.Core.Logbook.LogbookBook Logbook { get; init; }

        public required MacroStore Macros { get; init; }

        public required WasapiMicrophone Microphone { get; init; }

        public required HttpModelStore Models { get; init; }

        public required D47.Core.Capabilities.Builtin.AdventureCapability.ObjectiveMark ObjectiveMark { get; init; }

        public required OfferWindow Offers { get; init; }

        public required D47.Core.Loadout.OnFootBuildStore OnFootBuilds { get; init; }

        public required D47.Core.Loadout.OnFootPlanService OnFootPlans { get; init; }

        public required OwnPersonaStore OwnPersonas { get; init; }

        public required OwnVoice OwnVoice { get; init; }

        public required PersonaHost Personas { get; init; }

        public required PushToTalkKey PushToTalk { get; init; }

        public required BoundButton PushToTalkButton { get; init; }

        public required SwitchReconciler Reconciler { get; init; }

        public required Recording.AudioRecorder? Recording { get; init; }

        public required D47.Knowledge.SpanshRouteService RoutePlanner { get; init; }

        public required ControllerSampler SampledControllers { get; init; }

        public required HeadsetEyeCapture ScreenCapture { get; init; }

        public required ShipCoreStore ShipCoreStore { get; init; }

        public required ShipCoreService ShipCores { get; init; }

        public required ShipPlanService ShipPlans { get; init; }

        public required PushToTalkSources Sources { get; init; }

        public required SpeechClients Speech { get; init; }

        public required SpendTracker Spend { get; init; }

        public required SpendLedger SpendLedger { get; init; }

        public required D47.Knowledge.SpanshStarSystemService StarSystems { get; init; }

        public required VisitedStarsBook VisitedStars { get; init; }

        public required D47.App.Panel.SignalIndexStore SignalIndexStore { get; init; }

        public required D47.App.Panel.RareIndexStore RareIndexStore { get; init; }

        public required D47.App.Panel.CommodityIndexStore CommodityIndexStore { get; init; }

        public required D47.Core.Capabilities.Builtin.AdventureCapability.StorySwitch StorySwitch { get; init; }

        public required D47.Core.Capabilities.Builtin.AdventureCapability.StoryChoice StoryChoice { get; init; }

        public required D47.Core.Capabilities.Builtin.AdventureCapability.ObjectiveCourse ObjectiveCourse { get; init; }

        public required D47.Core.Capabilities.Builtin.AdventureCapability.ObjectiveSteps ObjectiveSteps { get; init; }

        public required SwitchStore Switches { get; init; }

        public required Timekeeping.TimersAndAlarms? TimersAndAlarms { get; init; }

        public required D47.Knowledge.SpanshTradePlanService TradePlanner { get; init; }

        public required LocalTranscriber Transcriber { get; init; }

        public required D47.Core.Engineers.EngineerPlanService Unlocks { get; init; }

        public required VoicePipeline Voice { get; init; }

        public required WakeWordGate Wake { get; init; }

        public required LearnedWording Wording { get; init; }
    }

    private sealed record CapabilityParts
    {
        public required ActionSurface ActionSurface { get; init; }

        public required CapabilityRegistry Capabilities { get; init; }

        public required UpdateInstaller Installer { get; init; }

        public required Func<IEnumerable<DynamicCommand>> OtherDynamicCommands { get; init; }

        public required KeywordRouter Router { get; init; }

        public required UpdateChecker Updates { get; init; }

        public required D47.Core.Web.WebAppLink WebApp { get; init; }

        public required D47.App.Web.WebAppClient WebAppClient { get; init; }
    }

    private sealed record CrewParts
    {
        public required D47.Core.Adventures.AdventureGenerator AdventureGenerator { get; init; }

        public required VoicePairer Pairing { get; init; }

        public required D47.Core.Stories.StoryDirector StoryDirector { get; init; }

        public required TurnLoop Turns { get; init; }
    }

    /// <summary>Where the Anthropic key lives in the secret store.</summary>
    public const string AnthropicApiKeySecret = "anthropic.apiKey";

    /// <summary>
    /// Rebuilds everything downstream of the language model settings: the provider itself, the pinned
    /// model, the standing About Me text, and whether the model capability is on at all.
    /// </summary>
    /// <param name="changedKey">The settings key whose change caused this, or null at startup.</param>
    private void ApplyLlmSettings(string? changedKey = null)
    {
        var current = Settings.Current;
        var selected = LlmProviderCatalog.Selected(current.Llm.Provider);

        ILlmProvider? provider = null;
        string? reason = null;

        if (selected.Id == LlmProviderCatalog.NoneId)
        {
            reason = "No language model is selected — that is a setting, not a fault.";
        }
        else
        {
            // The key may legitimately be absent.
            var resolved = ResolveKey(selected);

            provider = LlmProviderFactory.Create(selected, resolved?.Key, current.Llm.Endpoint);

            if (provider is null)
            {
                reason = LlmProviderFactory.ReasonForNoClient(selected);
            }
            else
            {
                _logger.LogInformation(
                    "{Provider} configured from {Source}, endpoint {Endpoint}",
                    selected.Name,
                    resolved?.Source ?? "no key, which this provider does not require",
                    current.Llm.Endpoint ?? selected.DefaultEndpoint ?? "(provider default)");
            }
        }

        RefreshEndpointModels(
            selected,
            provider,
            current.Llm.Endpoint,
            keyChanged: string.Equals(changedKey, ConversationCapability.KeyRowFor(selected), StringComparison.OrdinalIgnoreCase));

        // Unprompted calls stop while the Commander is away.
        Turns.Provider = provider is null ? null : AwayGate.Wrap(provider, () => PaidCallsStopped);
        Turns.Model = current.Llm.Model;

        // Resolved once, here, rather than at each of the eight call sites (Phase 54).
        Turns.BackgroundModel = BackgroundModels.Resolve(current);
        Turns.HighModel = HighModels.Resolve(current);

        // What the Commander will pay for, kept apart from what the router thinks they asked for.
        Turns.EffortFloor = current.Llm.EffortFloor;
        Turns.EffortCeiling = current.Llm.EffortCeiling;

        // What the transcriber gets wrong, put right before anything reads the sentence (#134).
        Turns.Heard = Wording.HeardAsMeant;

        // What this Commander's own wording means, put right after (#169).
        Turns.LearnedPhraseFor = Wording.LearnedPhraseFor;
        Turns.CommanderId = () => Flying is { Length: > 0 } fid ? fid : null;
        Turns.HiddenStory = () => Writer.HiddenStory(VoiceRole.ShipAi);
        Turns.LearnPhrase = Wording.LearnPhrase;

        // Position 3.5, and asked of the client that will speak rather than of the settings, so the prompt
        // describes the voice a Commander will actually hear.
        Turns.CanBeDirected = () => !Personas.Current.Stock && Speech.DirectableIn(VoiceGroup.Aboard);
        Turns.HumorFor = Writer.HumorFor;

        // Position 4, both halves: the turn path is cached above the breakpoint, so the story's thirteen
        // hundred tokens are paid once per edit rather than per turn (Phase 43).
        Turns.AboutMe = CommanderStory.Compose(current.Llm.CharacterSheet, current.Llm.AboutMe, withStory: true);
        Turns.Scenario = current.Llm.Scenario;
        Turns.ScenarioAudience = current.Llm.ScenarioAudience;

        // Position 3 of the assembled prompt, and null when personality is off.
        ApplyPersonaBlock();

        LlmAvailability.SetProviderConfigured(provider is not null, reason);
    }

    /// <summary>
    /// Puts the recall block into the prompt, and only when it has actually changed (Phase 31 , "Recall
    /// arrives above the cache breakpoint").
    /// </summary>
    private void ApplyRecall(string? recall)
    {
        if (string.Equals(Turns.Recall, recall, StringComparison.Ordinal))
        {
            return;
        }

        Turns.Recall = recall;

        _logger.LogInformation(
            "Recall block {State} ({Bytes} characters)",
            recall is null ? "cleared" : "changed",
            recall?.Length ?? 0);
    }

    /// <summary>
    /// Says what an expiry took, when it took something worth saying (Phase 31, "Forgetting is said out
    /// loud when it matters").
    /// </summary>
    /// <param name="priming">True for the first expiry pass since launch.</param>
    private void ReportExpiredMemories(IReadOnlyList<MemoryEntry> expired, bool priming)
    {
        var told = expired.Where(entry => entry.Tier == MemoryTier.Stated).ToArray();

        if (told.Length == 0)
        {
            return;
        }

        var line = told.Length == 1
            ? $"I have forgotten something you told me, because it was past its expiry: {told[0].Fact}"
            : $"I have forgotten {told.Length} things you told me, because they were past their expiry. "
              + $"The oldest was: {told[^1].Fact}";

        Panel.Append($"{line}{Environment.NewLine}");

        if (!priming)
        {
            _ = Voice.AnnounceAsync(line);
        }
    }

    /// <summary>The model ids the endpoint reported when last asked.</summary>
    internal IReadOnlyList<string> EndpointModelIds => _endpointModels;

    /// <summary>
    /// Asks the endpoint what it serves, on the pool, if it is the kind of thing that can be asked and has
    /// not been asked already with this key (Phase 29).
    /// </summary>
    private void RefreshEndpointModels(LlmProviderInfo selected, ILlmProvider? provider, string? endpoint, bool keyChanged)
    {
        var asking = LlmProviderFactory.ModelLister(provider);

        var address = $"{provider?.Id}|{endpoint}";

        if (asking is null)
        {
            _endpointModels = [];
            _endpointModelsFor = null;
            Interlocked.Increment(ref _endpointModelsAsked);
            ModelCatalogSource.Shared.List(selected.Id, []);
            return;
        }

        if (!keyChanged && string.Equals(_endpointModelsFor, address, StringComparison.Ordinal))
        {
            return;
        }

        _endpointModels = [];
        _endpointModelsFor = address;
        var ask = Interlocked.Increment(ref _endpointModelsAsked);

        _ = Task.Run(async () =>
        {
            try
            {
                var models = await asking(CancellationToken.None).ConfigureAwait(false);

                // Only if nothing has been asked since.
                if (Volatile.Read(ref _endpointModelsAsked) == ask)
                {
                    _endpointModels = models.Ids;
                    ModelCatalogSource.Shared.List(selected.Id, models.Listed);
                }

                _logger.LogInformation(
                    "The endpoint answered {Reach} with {Count} models{Detail}",
                    models.Reach,
                    models.Ids.Count,
                    models.Detail is { Length: > 0 } said ? $": {said}" : string.Empty);
            }
            catch (Exception ex)
            {
                // No list is a capability being partly off rather than a failure: the model row still accepts
                // a name typed in, which is what it did before there was anybody to ask.
                _logger.LogWarning(ex, "Could not ask the endpoint which models it serves");
            }
        });
    }

    /// <summary>The Frontier id of the Commander flying, or empty before it is known.</summary>
    private string Flying => GameState.Active?.Identity.FrontierId ?? string.Empty;

    /// <summary>How often the memory store is checked for entries past their expiry (Phase 31).</summary>
    private static readonly TimeSpan ExpiryEvery = TimeSpan.FromMinutes(10);

    /// <summary>When each core last left the ship.</summary>
    public CoreAbsences Absences { get; }

    /// <summary>
    /// Puts the core the Commander bound to this ship aboard (Phase 35, "Switching ships switches the
    /// core").
    /// </summary>
    public void PutCoreAboard(ShipCoreSwitch due)
    {
        var cause = due.Announce ? PersonaSwitch.Ship : PersonaSwitch.Adopted;
        var applied = BoardCore(due.Core, cause);

        _logger.LogInformation(
            "Ship {ShipId} asks for {Core}: {Status} ({Cause})",
            due.ShipId,
            due.Core,
            applied.Status,
            cause);
    }

    /// <summary>Writes the persona setting as the ship binding, then applies it with <paramref name="cause"/> once it has been saved.</summary>
    private SettingApplyResult BoardCore(string core, PersonaSwitch cause)
    {
        var applied = Settings.Apply(PersonaCapability.PersonaKey, core, SettingsCaller.ShipBinding);

        if (applied.Status == SettingApplyStatus.Applied)
        {
            ApplyPersonaSettings(cause);
        }

        return applied;
    }

    /// <summary>What a new Commander logging in actually changes (Phase 44).</summary>
    public void OnCommanderChanged(CommanderSwitch change)
    {
        if (change.Priming || change.IsAdoption)
        {
            _logger.LogInformation(
                "Commander {Name} ({Fid}) is flying — {How}, nothing discarded",
                change.Current.Name,
                change.Current.FrontierId,
                change.Priming ? "met in the backlog" : "adopted");

            // An adoption hands over the conversation held before anybody was shown, as the same list.
            lock (_personaGate)
            {
                Turns.UseTranscript(Personas.Transcript);
            }

            return;
        }

        // A pick keeps the session; the conversation is the picked Commander's, and the one they left is kept.
        if (change.Cause == CommanderSwitchCause.Picked)
        {
            _logger.LogInformation(
                "Commander {Current} picked in place of {Previous}: core re-resolved, their conversation resumed",
                change.Current.Name,
                change.Previous!.Name);

            // Hands the loop the picked Commander's transcript; a turn already running keeps the one it started with.
            lock (_personaGate)
            {
                Turns.UseTranscript(Personas.Transcript);
            }

            ShipCores.Reset();
            BeginDirections();

            Noted?.Invoke($"Showing Commander {change.Current.Name}");
            return;
        }

        _logger.LogInformation(
            "Commander {Previous} logged out and {Current} logged in: new transcript, core re-resolved, greeting due",
            change.Previous!.Name,
            change.Current.Name);

        // Every core's transcript, and the loop pointed at the fresh one — the handover is by reference, so a
        // discard the loop was not told about would leave it appending to the old Commander's conversation.
        Personas.ForgetTranscripts();
        Turns.UseTranscript(Personas.Transcript);

        // The ship they are in is adopted afresh on the next tick, silently, as the ship d47 found them in —
        // which re-resolves the core through the store now keyed per Commander.
        ShipCores.Reset();

        // Once per session rather than once per run: the greeting is the new ship AI's first words.
        Continuity?.Rearm();

        // The debrief too, and in this order for a reason: the session that just ended was the previous
        // Commander's, so it is filed under their id — named rather than asked for, because the game state is
        // already pointed at whoever logged in (#162).
        Debrief?.Run(change.Previous.FrontierId);

        // And the directions are re-latched, because they are one person's and the person changed.
        BeginDirections();

        // On the panel, so the transcript says why the next line starts from nothing.
        Noted?.Invoke($"Commander {change.Current.Name} logged in");
    }

    /// <summary>Puts the persona settings into effect. Called from the settings thread and the tick thread.</summary>
    private void ApplyPersonaSettings(PersonaSwitch cause)
    {
        lock (_personaGate)
        {
            var outgoing = Personas.Current;

            Absences.Leaving(outgoing.Id, GameState.Active?.Session ?? SessionSummary.Empty);

            var incoming = Personas.Cores.Admit(PersonaCatalog.Resolve(Settings.Current.Persona.Id));
            var (away, delta) = Absences.Returning(incoming.Id, GameState.Active);

            if (!Personas.Apply(Settings.Current.Persona, away, delta, cause))
            {
                // The name may still have changed underneath an unchanged core, and that is part of the persona
                // block, so the prompt is rebuilt either way.
                ApplyPersonaBlock();
                return;
            }

            Absences.Switched(outgoing.Id);

            // Each core owns its transcript, handed over by reference so the turns land in it directly.
            Turns.UseTranscript(Personas.Transcript);
            ApplyPersonaBlock();
        }
    }

    /// <summary>The story waking's voice: the host's narration, announcer and core boarding, read on each call.</summary>
    private sealed class StoryWakingVoice(AppHost host) : D47.Core.Stories.IStoryWakingVoice
    {
        public bool IsNarratingScan => host.Narration.IsNarratingScan;

        public bool IsSayingOpening => host.Narration.IsSayingOpening;

        public void NarrateStart(D47.Core.Stories.StoryOpeningDue? opening, D47.Core.Stories.StoryScanDue? scan, string? commander) =>
            host.Narration.NarrateStart(opening, scan, commander);

        public void PostEndingIfDue(string? commander) => host.Narration.PostEndingIfDue(commander);

        public void CoresWoke(CoreWaking waking, D47.Core.Persona.Persona? storyCore) => host.OnCoresWoke(waking, storyCore);

        public void ReadmitIfTheHoldChanged() => host.ReadmitIfTheHoldChanged();

        public void SayAside(string line) => host.Announcer.SayAside(line);
    }

    /// <summary>Puts the chosen core aboard again, or the stock core in its place, when the story's hold on the cores changes.</summary>
    private void ReadmitIfTheHoldChanged()
    {
        var held = (int)Personas.Cores.Hold.Cores;

        if (Interlocked.Exchange(ref _heldCores, held) != held)
        {
            ApplyPersonaSettings(PersonaSwitch.Selected);
            CoreHoldChanged?.Invoke();
        }
    }

    /// <summary>
    /// Brings the story's core aboard when its beacon scan lifts the hold on the cores, then says the one line, also
    /// posted to Messages. Called on the tick thread.
    /// </summary>
    private void OnCoresWoke(CoreWaking waking, D47.Core.Persona.Persona? storyCore)
    {
        if (storyCore is not null)
        {
            BoardCore(storyCore.Id, PersonaSwitch.Adopted);
        }

        var line = GuardianCores.Line(waking, storyCore, ShipFacts.Of(GameState.Active));

        var storyId = Stories?.Stories.Current(GameState.Active?.Identity.FrontierId)?.Id;
        var from = Personas.Current.Id;
        var sent = DateTimeOffset.Now;

        _ = Task.Run(async () =>
        {
            D47.Core.Messages.D47Message? posted = null;

            try
            {
                posted = Messages?.Post(
                    from,
                    "Guardian cores",
                    line,
                    sent,
                    storyId is null ? null : D47.Core.Stories.StoryLines.Key(storyId));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "The Guardian cores waking could not be posted");
            }

            await Announcer.InTurnAsync(async () =>
            {
                try
                {
                    await Pairing.EnsureVoiceForCurrentPersonaAsync().ConfigureAwait(false);
                    Records.Keep(posted, await Announcer.SayAsync(new Announcement($"persona.cores.{waking}", line)).ConfigureAwait(false));
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "The Guardian cores waking could not be spoken");
                }
            }).ConfigureAwait(false);
        });
    }

    /// <summary>The new core, saying it is here.</summary>
    private void OnPersonaChanged(PersonaChanged change)
    {
        Panel.CoreId = change.Current.Id;
        AvatarClipStore.Want(change.Current.Id);

        // The ship's voice is the core aboard's, so it has to be re-read when the core changes.
        Speech.Apply();

        // And what d47 answers to, for the same reason and with the same failure if it is skipped: the wake
        // word defaults to the ship's AI name, so a core switch that did not re-read it would leave a
        // Commander calling the new core by the old one's name.
        Listener.ApplyWakeWords();

        _logger.LogInformation(
            "Persona changed from {Previous} to {Current} ({Arrival})",
            change.Previous?.Name ?? "(none)",
            change.Current.Name,
            change.Arrival);

        // Ahead of the line the new core is about to say, and outside the task below, so the transcript reads
        // in the order it happened: the switch, then the first thing said after it.
        Noted?.Invoke($"Switched to {change.Current.Name}");

        // A quiet arrival is a real switch with nothing to say (Phase 35).
        if (change.Arrival == PersonaArrival.Quiet)
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            // The Commander chose a core on a settings row and nothing has happened yet: the voice has to be
            // fetched and, on a gap, a model has to be asked for a line.
            PersonaSettling?.Invoke(true);

            string? line = change.Current.Intro;

            // What the ship can prove about itself, for the guard on both branches below (#338).
            var facts = ShipFacts.Of(GameState.Active);

            try
            {
                // Before a word is spoken, because the first thing a core says is the thing most worth
                // hearing in its own voice.
                await Pairing.EnsureVoiceForCurrentPersonaAsync().ConfigureAwait(false);

                if (change is { Arrival: PersonaArrival.Gap, Gap: { } gap })
                {
                    var instruction =
                        "You have just been switched back on after "
                        + $"{TelemetryDelta.Spoken(gap.Away)} of not running. Say one or two sentences "
                        + "reacting to the missing time, exactly as your character would. Do not greet "
                        + "the Commander formally and do not offer a list of what you can do.";

                    // Named because #338's retry asks the same question again with the contradiction
                    // appended, and only the instruction differs.
                    async Task<string?> AskAsync(string ask) => (await FlavourTurn.AskForAsync(
                        Turns.Provider,
                        Turns.BackgroundModel,
                        Personas.RenderBlock(Settings.Current.Llm.PersonalityEnabled),

                        // The sheet and not the story: a core reacting to lost time is speaking to somebody
                        // it knows by name, and this is a one-off with no index to choose a story call by.
                        CommanderStory.Compose(
                            Settings.Current.Llm.CharacterSheet, Settings.Current.Llm.AboutMe, withStory: false),
                        ask,
                        gap.TelemetryDelta,
                        Spend,
                        PriceTable.Default,
                        _logger,
                        purpose: SpendPurposes.CoreGreeting,
                        humor: Writer.HumorFor(HumorGroup.Cores, canBeDirected: false),
                        hiddenStory: Writer.HiddenStory(VoiceRole.ShipAi)).ConfigureAwait(false)).Whole;

                    // A stock core says its authored line and asks no model.
                    var generated = change.Current.Stock ? null : await AskAsync(instruction).ConfigureAwait(false);

                    // Checked rather than merely non-null: a rewording brief answered with the model talking
                    // about itself is not a line this core said (GitHub issue 46).
                    line = await ContradictedClaims.SayableAsync(
                               generated,
                               facts,
                               contradiction => AskAsync($"{instruction} {contradiction.Correction}"),
                               _logger,
                               "persona.return",
                               instruction).ConfigureAwait(false)
                           ?? ContradictedClaims.Sayable(
                               change.Current.Return, facts, _logger, "persona.return");
                }
                else if (!change.Current.Stock
                         && FlavourBriefs.Introducing(
                             change.Current.Intro,
                             Settings.Current.Llm.PersonalityEnabled) is { } brief)
                {
                    // The authored intro is a sample of how this core sounds rather than the script it reads,
                    // so it goes through the model like everything else d47 says in character.
                    async Task<string?> AskAsync(string ask) => (await FlavourTurn.AskForAsync(
                        Turns.Provider,
                        Turns.BackgroundModel,
                        Personas.RenderBlock(brief.NeedsPersona),
                        Writer.StoryFor(brief),
                        ask,
                        gameState: null,
                        Spend,
                        PriceTable.Default,
                        _logger,
                        purpose: SpendPurposes.CoreGreeting,
                        humor: Writer.HumorFor(HumorGroup.Cores, canBeDirected: false),
                        scenario: Writer.ScenarioFor(brief, VoiceRole.ShipAi),
                        hiddenStory: Writer.HiddenStory(VoiceRole.ShipAi)).ConfigureAwait(false)).Whole;

                    var generated = await AskAsync(brief.Instruction).ConfigureAwait(false);

                    // Checked rather than merely non-null: a rewording brief answered with the model talking
                    // about itself is not a line this core said (GitHub issue 46).
                    line = await ContradictedClaims.SayableAsync(
                               generated,
                               facts,
                               contradiction => AskAsync($"{brief.Instruction} {contradiction.Correction}"),
                               _logger,
                               "persona.intro",
                               brief.Instruction).ConfigureAwait(false)
                           ?? ContradictedClaims.Sayable(
                               change.Current.Intro, facts, _logger, "persona.intro");
                }
            }
            finally
            {
                // Cleared before the line is said rather than after it has been spoken aloud: what the row
                // was waiting for is d47 having something to say, and a row still marked busy while the core
                // is talking is a row describing the wrong thing.
                PersonaSettling?.Invoke(false);
            }

            // Both the model's line and the authored one contradicted the ship, and there is nothing true
            // left to say (#338).
            if (line is null)
            {
                return;
            }

            // Anything d47 says without a turn behind it still belongs in the transcript, so that what was
            // heard and what can be read back are the same set.
            Said?.Invoke(line);

            await Voice.AcknowledgePersonaAsync(line).ConfigureAwait(false);
        });
    }

    /// <summary>Re-reads <c>data/audio/</c> and replaces <see cref="Cues"/>. Runs on the thread pool.</summary>
    private void RebuildAudio(AppPaths paths, ILogger<FolderAudioSource> dropsLogger, ILogger<CueLibrary> logger)
    {
        var cues = LoadCues(paths, Files, Settings.Current.Ui.MusicLibrary, dropsLogger, logger);

        var replaced = Interlocked.Exchange(ref _cues, cues);

        replaced.Retire();

        _logger.LogInformation(
            "Reloaded the audio folder: {Count} file(s) picked up, {Skipped} skipped",
            cues.CustomCount,
            cues.Skipped.Count);

        // The row saying what was found has no other way to know.
        AudioReloaded?.Invoke();

        CheckMusic(cues);
    }

    /// <summary>Checks the music headers of <paramref name="cues"/> on the thread pool, then refreshes the audio rows if any file was dropped.</summary>
    private void CheckMusic(CueLibrary cues) => _ = Task.Run(() =>
    {
        try
        {
            if (cues.CheckMusic() > 0 && ReferenceEquals(_cues, cues))
            {
                AudioReloaded?.Invoke();
            }
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Checking the music files failed");
        }
    });

    /// <summary>The shipped cues, the music library while it is on, then the Commander's own files.</summary>
    private static CueLibrary LoadCues(
        AppPaths paths, IFileSystem files, bool musicLibrary, ILogger<FolderAudioSource> dropsLogger, ILogger<CueLibrary> logger)
    {
        var drops = new FolderAudioSource(paths.Audio, files, dropsLogger, new MediaFoundationDecoder());
        var embedded = new EmbeddedCueSource(typeof(CueLibrary).Assembly);

        return musicLibrary
            ? CueLibrary.Load(logger, embedded, new FolderAudioSource(paths.MusicPack, files, dropsLogger, new MediaFoundationDecoder(), musicPack: true), drops)
            : CueLibrary.Load(logger, embedded, drops);
    }

    /// <summary>On, the library on disk plays and the download starts; off, the music restarts without it.</summary>
    private void MusicLibraryChanged() => _ = Task.Run(() =>
    {
        try
        {
            _reloadAudio?.Invoke();

            if (Settings.Current.Ui.MusicLibrary)
            {
                MusicPack?.Start();
            }
            else
            {
                Music.Restart();
            }
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Applying the music library setting failed");
        }
    });

    /// <summary>Applies the speech settings, then the retry policy and the output device.</summary>
    private void ApplySpeechSettings()
    {
        Speech.Apply();
        Turns.Retry = SpeechCapability.RetryFrom(Settings.Current.Speech);
        ApplyOutputDevice();
    }

    private void ApplyOutputDevice()
    {
        var device = Settings.Current.Speech.OutputDevice;

        if (string.Equals(Interlocked.Exchange(ref _openDevice, device), device, StringComparison.Ordinal))
        {
            return;
        }

        try
        {
            _audioSink.Reopen(device);
        }
        catch (Exception ex)
        {
            // A device that has gone away between being chosen and being opened.
            _logger.LogError(ex, "Could not move audio output to {Device}", device);
        }
    }

    /// <summary>
    /// Follows the Windows Default Device for audio output while it is left on "system default". Waits for
    /// the arbiter to go idle unless the open device has disappeared (#67).
    /// </summary>
    private void FollowOutputDevice(DateTimeOffset now)
    {
        var speech = Settings.Current.Speech;

        var outputMove = _outputFollow.Poll(
            now,
            followingDefault: string.IsNullOrEmpty(speech.OutputDevice),
            configuredDeviceId: speech.OutputDevice,
            isBusy: () => Audio.IsSpeaking,
            interrupt: Audio.Silence);

        if (outputMove is { Error: { } outputError })
        {
            _logger.LogError(outputError, "Could not follow the Default Device for audio output");
        }
        else if (outputMove is { } output)
        {
            _logger.LogInformation(
                "The Default Device moved output from {Old} to {New}",
                output.OldDeviceName ?? "(none)",
                output.NewDeviceName ?? "(none)");
        }
    }

    /// <summary>Opens the keyboard on "System to plot", holding <paramref name="initial"/>.</summary>
    private void SpellSystem(string initial) => PanelRouting.OnPromptSurface(prompts =>
        prompts.Enter(
            SpellSystemEntry.Request(initial),
            value => _ = PlotSpelledAsync(value.Trim())));

    /// <summary>Asks whether to spell the system a plot found no route to.</summary>
    private void OfferSpelling(string system) => PanelRouting.OnPromptSurface(prompts =>
        prompts.Choose(
            new Core.Interface.ChoiceRequest(
                "spell-offer",
                "Spell",
                "Spell it?",
                $"No route appeared for {system}.",
                [new Core.Interface.ChoiceOption("yes", "Yes"), new Core.Interface.ChoiceOption("no", "No")],
                null,
                Core.Interface.ChoiceSurface.Page),
            option =>
            {
                if (option.Key == "yes")
                {
                    SpellSystem(system);
                }
            }));

    private async Task PlotSpelledAsync(string system)
    {
        var result = await Capabilities.InvokeAsync(
            "plot_course",
            new ToolArguments(new Dictionary<string, string>(StringComparer.Ordinal) { ["system"] = system }),
            CancellationToken.None).ConfigureAwait(false);

        await Announcer.SayAsync(new Announcement("action.spelled-system", result.Spoken)).ConfigureAwait(false);
    }

    private readonly Core.Help.Walkthrough _walkthrough = new();

    /// <summary>
    /// The next line of a feature walkthrough, queued to speak, or for "stop" with the voice silenced — or
    /// null when the phrase was not a walkthrough phrase, which falls through to the turn (#577).
    /// </summary>
    public string? Walk(string spoken)
    {
        if (_walkthrough.Take(spoken, DateTimeOffset.Now) is not { } line)
        {
            return null;
        }

        // "Stop" cuts off the step being spoken rather than queuing a reply behind it.
        if (line == Core.Help.Walkthrough.Stopped)
        {
            Audio.Silence();
            return line;
        }

        _ = Voice.AnnounceAsync(line);
        return line;
    }

    /// <summary>The plotted route, for proper-noun biasing.</summary>
    private Func<NavRoute>? _route;

    /// <summary>The plotted route for the panels: the file, or only Elite's target once the route was changed in-game.</summary>
    public NavRoute Route => LiveRoute is { } live ? live.Shown(_route?.Invoke() ?? NavRoute.None) : _route?.Invoke() ?? NavRoute.None;

    /// <summary>The route file checked against Elite's route targets; set during composition.</summary>
    public LiveRoute? LiveRoute { get; private set; }

    /// <summary>Set during composition, like <see cref="_route"/> and for the same reason.</summary>
    private Func<ModulePower>? _modulePower;

    /// <summary>What Elite says each module in the ship being flown draws (Phase 38).</summary>
    public ModulePower ModulePower => GameState.IsOffDuty ? ModulePower.None : _modulePower?.Invoke() ?? ModulePower.None;

    private void PlayOwnVoice(AudioClip clip)
    {
        Audio.DropGroup(OwnVoiceRecording.PlaybackGroup);
        Audio.Enqueue(OwnVoiceRecording.Playback(clip));
    }

    /// <summary>The group a message's kept clip plays in, so Play on another message stops the first.</summary>
    internal const string MessagePlaybackGroup = "message-playback";

    /// <summary>
    /// Plays the clip a spoken message kept, on the speech channel and captioned with its text. Returns why it
    /// cannot, or null once it is queued. Reads the file, so call it off the UI thread.
    /// </summary>
    public string? PlayMessage(D47.Core.Messages.D47Message message)
    {
        ArgumentNullException.ThrowIfNull(message);

        if (Messages?.ClipOf(message) is not { } clip)
        {
            return message.Clip is null
                ? "That message was not spoken."
                : "Its recording could not be read on this PC.";
        }

        RunPlayer.Stop();
        Audio.DropGroup(MessagePlaybackGroup);
        Audio.Enqueue(new AudioRequest
        {
            Channel = AudioChannel.Speech,
            Clip = SpeechLeveller.Apply(clip),
            Group = MessagePlaybackGroup,
            Caption = message.Body,
            Picture = D47.Core.Interface.SpeakerPictures.OfMessage(message),
        });

        return null;
    }

    /// <summary>Whether <paramref name="voiceId"/> is the Commander's own or custom voice and has been deleted.</summary>
    private bool ForgottenVoice(string voiceId) =>
        string.Equals(voiceId, D47.Core.Audio.OwnVoice.VoiceId, StringComparison.OrdinalIgnoreCase)
            ? !OwnVoice.Exists
            : D47.Core.Audio.CustomVoices.IsId(voiceId) && CustomVoices.List().All(voice => voice.Id != voiceId);

    /// <summary>The clip a story run's record kept for a line, in the standard format, or null. Reads the file.</summary>
    private AudioClip? RunLineClip(D47.Core.Stories.Story run, D47.Core.Stories.StoryRunLine line) =>
        Stories?.Records?.Clip(GameState.Active?.Identity.FrontierId, run, line) is { } clip ? PcmConverter.ToStandard(clip) : null;

    /// <summary>Puts what the microphone is doing in front of the Commander, on both surfaces.</summary>
    private void ShowSwitches(string? against) => Panel.SwitchesText = against;

    /// <summary>Says out loud that settings or the model are unusable, if there is a voice to say it with.</summary>
    /// <param name="setupShown">Whether the first-run wizard was offered, which already covers a missing model.</param>
    public async Task AnnounceStartupProblemsAsync(bool setupShown = false)
    {
        if (StartupProblems.Say(
                StartupError is not null, setupShown, LlmAvailability.CanAttemptModelTurn, LlmAvailability.Reason) is not { } problem)
        {
            return;
        }

        // The detail of a settings error carries a settings.json path and, for a kept unknown key, its full
        // name; neither belongs in speech. It stays on screen and in the log.
        Voice.EnterState(problem.State);
        await Voice.AnnounceAsync(problem.Text).ConfigureAwait(false);
    }

    private TickDriver? _ticking;

    private D47.Core.Web.WebSnapshotUpload? _webSnapshots;

    private ControllerSampler? _controllerSampler;

    /// <summary>Sets the voice of the character <paramref name="key"/> names, or with null returns it to the story's own.</summary>
    internal void ChooseCastVoice(string key, string? providerId, string? voiceId, string? voiceName)
    {
        Speech.ForgetCastVoiceFailure(key);

        if (providerId is null || voiceId is null)
        {
            Settings.Replace("a story character's voice was reset", current => current with
            {
                StoryVoices = current.StoryVoices.Where(pair => pair.Key != key).ToDictionary(StringComparer.Ordinal),
            });
            return;
        }

        var member = Stories?.CastMember(key);
        var choice = new StoryVoiceChoice(providerId, voiceId) { Story = member?.Title, Character = member?.Shown.Name, VoiceName = voiceName };

        Settings.Replace("a story character's voice was chosen", current => current with
        {
            StoryVoices = new Dictionary<string, StoryVoiceChoice>(current.StoryVoices, StringComparer.Ordinal) { [key] = choice },
        });

        if (string.Equals(providerId, D47.Core.Audio.TtsProviderCatalog.KokoroId, StringComparison.OrdinalIgnoreCase)
            && D47.Core.Speech.KokoroAssets.JapaneseVoice(voiceId) is not null)
        {
            Speech.FetchJapaneseVoice(voiceId);
        }
    }

    private D47.Core.Characters.CharacterStore? _characters;

    /// <summary>Every Commander's characters and carrier notes, read on first use, with any crew seats made characters first.</summary>
    public D47.Core.Characters.CharacterStore Characters
    {
        get
        {
            if (_characters is null)
            {
                var characters = new D47.Core.Characters.CharacterStore(Paths.CharactersFile, Files, _loggerFactory.CreateLogger<D47.Core.Characters.CharacterStore>());
                characters.Poll();

                D47.Core.Characters.SeatMigration.Run(
                    Files,
                    Paths.CrewSeatsFile,
                    characters,
                    D47.Core.Audio.VoiceGroups.ProviderFor(Settings.Current.Speech, D47.Core.Audio.VoiceGroup.Aboard),
                    D47.Core.Characters.SeatMigration.RoleVoices(Settings.Current.Speech),
                    _loggerFactory.CreateLogger(typeof(D47.Core.Characters.SeatMigration)));

                _characters = characters;
            }

            return _characters;
        }
    }

    private D47.App.Panel.CharactersHost? _charactersHost;

    /// <summary>What Commander › Assets › Characters reads, shared by the window and the headset.</summary>
    public D47.App.Panel.CharactersHost CharactersHost => _charactersHost ??= new D47.App.Panel.CharactersHost(
        () => Characters,
        Settings,
        RunningCast,
        GatedDistance(Settings, () => Galaxy),
        CastVoices);

    private D47.App.Panel.MusicHost? _musicHost;

    /// <summary>What Media › Music reads and does, shared by the window and the headset.</summary>
    public D47.App.Panel.MusicHost MusicHost => _musicHost ??= new D47.App.Panel.MusicHost(
        Settings,
        action => Music.Control(action),
        () => _ = SayThumbsDownMusicAsync(),
        Music.Progress,
        Music.Seek);

    private D47.App.Panel.PodcastsHost? _podcastsHost;

    /// <summary>What Media › Podcasts reads and does, shared by the window and the headset; null before the podcast player is built.</summary>
    public D47.App.Panel.PodcastsHost? PodcastsHost
    {
        get
        {
            if (_podcastsHost is null && Podcasts is { } store && PodcastPlayer is { } player)
            {
                var search = PodcastSearch;

                _podcastsHost = new D47.App.Panel.PodcastsHost(
                    Settings,
                    player,
                    () => store.Shows,
                    () => Settings.Current.Podcasts.FeedUris(),
                    store.RefreshAllAsync,
                    words => search is null
                        ? Task.FromResult(new D47.Core.Podcasts.PodcastSearchOutcome([], "Podcast search is not available."))
                        : search.SearchAsync(words),
                    async feed =>
                    {
                        var read = await store.RefreshAsync(feed).ConfigureAwait(false);

                        if (read.Show is not null)
                        {
                            Settings.Replace("a podcast feed was added", current => current with { Podcasts = current.Podcasts.WithFeed(feed) });
                        }

                        return read;
                    },
                    feed =>
                    {
                        Settings.Replace("a podcast feed was removed", current => current with { Podcasts = current.Podcasts.WithoutFeed(feed) });
                        player.Forget(feed);
                    },
                    feed => Settings.Current.Podcasts.PlayFor(feed),
                    (feed, continuous, order) => Settings.Replace(
                        "a podcast show's autoplay or order was set",
                        current => current with { Podcasts = current.Podcasts.WithPlay(feed, continuous, order) }),
                    feed => PodcastDesk is { } desk
                        ? desk.PlayFeed(feed)
                        : Task.FromResult("Podcasts are not available."));
                store.Changed += _podcastsHost.RaiseChanged;

                var shown = Settings.Current.Podcasts.Shows;

                Settings.Changed += change =>
                {
                    var now = change.Settings.Podcasts.Shows;

                    if (!ReferenceEquals(now, shown))
                    {
                        shown = now;
                        _podcastsHost?.RaiseChanged();
                    }
                };
            }

            return _podcastsHost;
        }
    }

    private D47.Core.Books.BookDesk? _bookDesk;

    /// <summary>What the book voice commands act on.</summary>
    public D47.Core.Books.BookDesk BookDesk => _bookDesk ??= new D47.Core.Books.BookDesk(
        () => Books.Books,
        BookPlayer.Play,
        () => BookPlayer.Now?.ToBookNow(),
        () => BookPlayer.Pause(StoryRunPause.Commander),
        BookPlayer.Resume,
        BooksHost.NextChapter,
        BooksHost.BackAParagraph,
        () => BookPlayer.StoryPlaying);

    private D47.Core.Viewing.WatchDesk? _watchDesk;

    /// <summary>What the video voice commands act on.</summary>
    public D47.Core.Viewing.WatchDesk WatchDesk => _watchDesk ??= new D47.Core.Viewing.WatchDesk(
        () => [.. WatchHost.YourList().Select(row => row.Title)],
        () => [.. WatchHost.CarryOn().Select(row => row.Title)],
        (query, cancellationToken) => WatchHost.SearchAsync(query, new D47.Core.Viewing.VideoFilters(Order: D47.Core.Viewing.VideoOrder.Relevance), 1, cancellationToken),
        title => WatchHost.Play(title),
        () => WatchHost.Now,
        WatchHost.Pause,
        WatchHost.Resume,
        by => Video.Skip(by),
        title => WatchStore.Add(title.Source, title.Id, DateTimeOffset.UtcNow, title),
        () => Video.StoryPlaying,
        WatchHost.SetFullScreen);

    private D47.App.Panel.BooksHost? _booksHost;

    /// <summary>What Media › Books reads and does, shared by the window and the headset.</summary>
    public D47.App.Panel.BooksHost BooksHost => _booksHost ??= new D47.App.Panel.BooksHost(
        Books,
        BookPlayer,
        () => Settings.Current.Books,
        change => Settings.Replace("the book voice was changed", current => current with { Books = change(current.Books) }),
        Speech.LocalInstalled,
        (providerId, cancellationToken) => Speech.LocalClient(providerId) is { } provider
            ? provider.ListVoicesAsync(cancellationToken)
            : Task.FromResult(D47.Core.Audio.VoiceCatalogue.Unreachable($"{D47.Core.Audio.TtsProviderCatalog.Selected(providerId).Name} is not installed.")),
        BookFiles,
        BookCatalogue,
        BookDownloads,
        (providerId, voiceId, token) => Auditions?.AuditionBookVoiceAsync(providerId, voiceId, token)
            ?? Task.CompletedTask);

    private D47.App.Panel.CastVoiceSurface? _castVoices;

    /// <summary>What the panel may do about a story character's voice, shared by the window and the headset.</summary>
    public D47.App.Panel.CastVoiceSurface CastVoices => _castVoices ??= new D47.App.Panel.CastVoiceSurface(
        key => Stories?.CastMember(key),
        ChooseCastVoice,
        Speech.CastVoicesAsync,
        PlayCastSample,
        Speech.CastVoiceFailure,
        () => Settings.Current,
        Settings.HoldsSecret,
        (providerId, voiceId, token) => Auditions?.AuditionCastPreviewAsync(providerId, voiceId, token)
            ?? Task.CompletedTask,
        Pairing.PairStoryCastAsync);

    /// <summary>The story store, for the cast the running story has introduced.</summary>
    public D47.Core.Stories.StoryStore? StoryStore { get; set; }

    private D47.App.Panel.RunningCast? RunningCast(string? frontierId)
    {
        if (Stories is not { } director || StoryStore?.Current(frontierId) is not { State: D47.Core.Stories.StoryState.Running, IsOff: false } story)
        {
            return null;
        }

        return new D47.App.Panel.RunningCast(story.Id, story.Title, director.IntroducedCast(frontierId));
    }

    /// <summary>The line a story character's Play sample speaks after its name.</summary>
    internal const string CastSampleSentence = "This is the voice you will hear me speak in.";

    /// <summary><see cref="CastSampleSentence"/> in Japanese, for a voice that speaks Japanese and no English.</summary>
    internal const string CastSampleSentenceJapanese = "これが、私の話す声です。";

    /// <summary>
    /// Speaks the character's name and <see cref="CastSampleSentence"/> in <paramref name="voice"/>, with their picture, on the pool;
    /// in Japanese, captioned in English, for a voice that speaks no English.
    /// </summary>
    internal void PlayCastSample(D47.Core.Stories.StorySpeakerShown shown, D47.Core.Stories.PinnedVoice voice) =>
        _ = Task.Run(async () =>
        {
            try
            {
                var provider = D47.Core.Audio.TtsProviderCatalog.Selected(voice.ProviderId);
                var english = $"{shown.Name}. {CastSampleSentence}";
                var japanese = !provider.SpeaksIn(null, voice.VoiceId) && provider.SpeaksIn(D47.Core.Audio.SpokenLanguage.Japanese, voice.VoiceId);

                await Voice.AnnounceAsync(new Announcement("story-cast-sample", japanese ? $"{shown.Name}。{CastSampleSentenceJapanese}" : english)
                {
                    Voice = VoiceRole.Crew,
                    Speaker = shown.Name,
                    Pinned = voice,
                    Picture = SpeakerPictures.For(shown),
                    Language = japanese ? D47.Core.Audio.SpokenLanguage.Japanese : null,
                    Translation = japanese ? english : null,
                }).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not play a story character's voice sample");
            }
        });

    /// <summary>Posts the ship's message naming what a story's cast needs before it can speak, on the pool.</summary>
    private void PostVoicesNotReady(string title, string message)
    {
        var from = Personas.Current.Id;
        var sent = DateTimeOffset.Now;

        _ = Task.Run(() =>
        {
            try
            {
                Messages?.Post(from, title, message, sent);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "The message naming the voices a story needs could not be posted");
            }
        });
    }

    /// <summary>What the language-model endpoint last said it serves (Phase 29).</summary>
    private volatile IReadOnlyList<string> _endpointModels = [];

    /// <summary>Which provider and address that list came from, so it is asked once each.</summary>
    private volatile string? _endpointModelsFor;

    /// <summary>How many times an endpoint has been asked, so only the latest answer is kept.</summary>
    private int _endpointModelsAsked;

    /// <summary>The last <c>Status.json</c> the tick read.</summary>
    public Core.Journal.GameStatus LiveStatus => Writer.LiveStatus();

    /// <summary>Whether a web lookup could actually be run right now.</summary>
    private bool CanSearch =>
        Settings.Current.Llm.WebSearch && Turns.Provider is not null && SearchReachesTheWeb;

    /// <summary>
    /// The endpoint half on its own — whether the provider and model in use offer a server-side search
    /// at all, ignoring whether the Commander has asked for one.
    /// </summary>
    private bool SearchReachesTheWeb =>
        Turns.Provider is not { } provider
        || provider.CapabilitiesFor(Turns.Model ?? provider.DefaultModel).SupportsWebSearch;

    /// <summary>Whether the model in use reads pictures; true while there is no provider to ask.</summary>
    private bool ReadsPictures =>
        Turns.Provider is not { } provider
        || provider.CapabilitiesFor(Turns.Model ?? provider.DefaultModel).SupportsImages;

    /// <summary>Why no picture of the screen is ever taken, when the model in use cannot read one.</summary>
    internal string? PictureNote =>
        Turns.Provider is { } provider && !ReadsPictures
            ? ConversationCapability.PictureNote(Turns.Model ?? provider.DefaultModel)
            : null;

    /// <summary>Why the model in use is offered fewer tools, when its context is known to be small (#423).</summary>
    internal string? ContextNote
    {
        get
        {
            if (Turns.Provider is not { } provider
                || provider.CapabilitiesFor(Turns.Model ?? provider.DefaultModel) is not { OffersShortToolList: true, ContextTokens: { } context } capabilities)
            {
                return null;
            }

            var mode = Turns.ToolContext?.Invoke() ?? D47.Core.Input.ControlContext.None;
            var actions = Turns.ActionsEnabled?.Invoke() ?? false;

            return ConversationCapability.ContextNote(
                context,
                ToolSurface.Compact(Capabilities, mode, actions).Tools.Count,
                ToolSurface.ForMode(Capabilities, mode, actions).Tools.Count,
                capabilities.ContextNeededTokens);
        }
    }

    /// <summary>
    /// One web search about a system, for the notes window — the same call the arrival lookup makes, so
    /// a note is corroborated by exactly what a Commander would have heard.
    /// </summary>
    private Task<string?> SearchForAsync(string systemName, CancellationToken cancellationToken) =>
        FlavourTurn.AskAsync(
            Turns.Provider,
            Turns.BackgroundModel,
            persona: null,
            aboutMe: null,
            LoreLookup.Instruction(systemName),
            gameState: null,
            Spend,
            PriceTable.Default,
            _logger,
            purpose: SpendPurposes.WebLookup,
            cancellationToken,
            webSearch: true,

            // Cold, and the reason lives beside the instruction in Core (#98).
            sampling: LoreLookup.Sampling,
            underway: true);

    /// <summary>The NPC whose hail was spoken since the last feed, selected once the roster that holds them is pushed.</summary>
    private string? _hailedBy;

    /// <summary>
    /// Pushes the active Commander's carrier, target, roster, story, crew and characters to the comms channels, selects a
    /// hailer, and pushes the selection to the panel.
    /// </summary>
    private void FeedCommsChannels()
    {
        if (CommsChannels is not { } channels)
        {
            return;
        }

        var active = GameState.Active;
        var fid = active?.Identity.FrontierId;

        _commsSelection?.Follow(fid);

        channels.Update(D47.App.Voice.CommsFeed.Inputs(active, Announcer.NpcsHere.Present, RunningCast(fid), Characters.CharactersOf(fid),
            Settings.Current.Speech.NarratorFourthWall));

        if (Interlocked.Exchange(ref _hailedBy, null) is { } hailer)
        {
            channels.Hailed(hailer);
        }

        Panel.Comms = D47.App.Panel.CommsIndicatorState.Of(channels, active?.Target);
    }

    private string? _voiceScopeSystem;

    /// <summary>Opens and closes NPC voice scopes from this tick's journal events, and on a change of system.</summary>
    private void FollowSystemForVoices(IReadOnlyList<JournalEvent> arrived)
    {
        // The Commander's own name, so their own messages are not read back to them.
        if (GameState.Active?.Identity.Name is { Length: > 0 } commander)
        {
            foreach (var callout in Callouts.Callouts.OfType<IncomingMessages>())
            {
                callout.CommanderName = commander;
            }

            Voice.CommanderName = commander;
        }

        // And their own carrier, so its traffic comes in the tower's voice (#28).
        if (GameState.Active?.Carrier is { } carrier)
        {
            foreach (var callout in Callouts.Callouts.OfType<IncomingMessages>())
            {
                callout.CarrierName = carrier.Name;
                callout.CarrierCallSign = carrier.CallSign;

                // The third key, and the one that is known before the dock (#109).
                callout.CarrierDisplayName = carrier.DisplayName;
            }
        }

        Speech.Casting.Observe(arrived);

        var system = GameState.Active?.Location.StarSystem;

        if (system is null || string.Equals(system, _voiceScopeSystem, StringComparison.Ordinal))
        {
            return;
        }

        // Not on the first sample. A change no event carried, such as another Commander shown, still clears.
        if (_voiceScopeSystem is not null)
        {
            if (!string.Equals(system, Speech.Casting.System, StringComparison.Ordinal))
            {
                Speech.Casting.EnteredSystem(system);
            }

            Announcer.NpcsHere.EnteredSystem();
        }
        else if (Speech.Casting.System is null)
        {
            Speech.Casting.InSystem(system);
        }

        _voiceScopeSystem = system;
    }

    /// <summary>A cast member's answer, posted to Messages and its story run's record with the clip it was spoken in, once the turn has been spoken.</summary>
    public void NoteCastReply(TurnEvent.Addressed addressed, string asked, TurnResult? result, SpokenClip? kept)
    {
        if (addressed.Cast is { } castId && result is { Outcome: TurnOutcome.Answered, Text.Length: > 0 })
        {
            Records.RecordCastReply(castId, asked, result.Text, kept);
        }
    }

    /// <summary>The picture name of the core aboard.</summary>
    public string ShipPicture => D47.Core.Interface.SpeakerPictures.Core(Personas.Current.Id);

    /// <summary>The picture name of the Commander flying, or null before their Frontier id is known.</summary>
    public string? CommanderPicture => Flying is { Length: > 0 } fid ? D47.Core.Interface.SpeakerPictures.Commander(fid) : null;

    /// <summary>One exchange, written to the debrief and filed against any story it was about (asked for 2026-08-22).</summary>
    public void NoteTurn(string? asked, string? answered)
    {
        Debrief?.NoteTurn(asked, answered);
        Adventures?.Book.FileAsides(GameState.Active?.Identity.FrontierId, asked, answered, DateTimeOffset.Now);
    }

    /// <summary>
    /// Opens a directions session over what the file says right now, and puts the block into the prompt
    /// (#162).
    /// </summary>
    public void BeginDirections()
    {
        if (Debrief is not { } debrief)
        {
            return;
        }

        debrief.Begin();

        Turns.Directions = debrief.Directions.Block();

        // Position 3 is rebuilt too, because a per-core direction rides in the persona block: the overlay
        // lives beside the Commander's other data and the pack is never touched (#162).
        ApplyPersonaBlock();

        _logger.LogInformation(
            "Standing directions latched: {Count} adopted, {Bytes} characters at position 6",
            debrief.Directions.Latched.Count,
            Turns.Directions?.Length ?? 0);
    }

    /// <summary>
    /// Has the model reword the proposals earlier sessions drafted, once each, on the pool (#677).
    /// </summary>
    public void RewordProposals()
    {
        if (Debrief is not { } debrief
            || !LlmAvailability.CanAttemptModelTurn
            || Turns.Provider is not { } provider)
        {
            return;
        }

        _ = debrief.Reword(DebriefRewording.Asker(
            provider,
            Turns.Model,
            Spend,
            PriceTable.Default,
            _logger));
    }

    private int _writingLegends;

    /// <summary>
    /// Has the model write the Chronicler's passage for every chronicle entry without one, once each, on the pool. One run
    /// at a time; an entry the model fails is asked again at the next launch or the next resolved front.
    /// </summary>
    public void WriteLegends()
    {
        if (Campaigns is not { } campaigns
            || GameState.Active is not { } state
            || state.Identity.FrontierId is not { Length: > 0 } fid
            || D47.Core.Campaigns.CampaignLegend.Pending(campaigns.For(fid).Chronicle).Count == 0
            || !LlmAvailability.CanAttemptModelTurn
            || Turns.Provider is not { } provider
            || campaigns.For(fid).FactionOr(SquadronFactionResolver.Resolve(state, SquadronFactions)) is not { } faction
            || Interlocked.Exchange(ref _writingLegends, 1) == 1)
        {
            return;
        }

        var ask = D47.Core.Campaigns.CampaignLegend.Asker(provider, Turns.Model, Spend, PriceTable.Default, _logger);
        var seed = D47.Core.Campaigns.CampaignArcs.SeedKey(state.Squadron.Key, faction);

        _ = Task.Run(async () =>
        {
            try
            {
                await D47.Core.Campaigns.CampaignLegend.RunAsync(campaigns, fid, faction, seed, ask, _logger, CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Could not write the chronicle passages");
            }
            finally
            {
                Interlocked.Exchange(ref _writingLegends, 0);
            }
        });
    }

    private int _writingSecret;

    private string? _secretAskedFor;

    /// <summary>
    /// Has the model write the Nemesis arc's secret when the arc has none, on the pool, once per arc per launch. Waits for a
    /// computed faction report, whose systems the secret may not name.
    /// </summary>
    public void WriteArcSecret()
    {
        if (Campaigns is not { } campaigns
            || GameState.Active is not { } state
            || state.Identity.FrontierId is not { Length: > 0 } fid
            || campaigns.For(fid) is not { Arc: { } arc, Secret: null } campaign
            || CampaignFronts?.Snapshot is not { Report: { } report } held
            || !string.Equals(held.FrontierId, fid, StringComparison.Ordinal)
            || !LlmAvailability.CanAttemptModelTurn
            || Turns.Provider is not { } provider
            || campaign.FactionOr(SquadronFactionResolver.Resolve(state, SquadronFactions)) is not { } faction)
        {
            return;
        }

        var key = $"{fid}|{arc.Rival}|{arc.Since:O}";

        if (string.Equals(Volatile.Read(ref _secretAskedFor), key, StringComparison.Ordinal)
            || Interlocked.Exchange(ref _writingSecret, 1) == 1)
        {
            return;
        }

        Volatile.Write(ref _secretAskedFor, key);

        var ask = D47.Core.Campaigns.CampaignSecrets.Asker(provider, Turns.Model, Spend, PriceTable.Default, _logger);
        var seed = D47.Core.Campaigns.CampaignArcs.SeedKey(state.Squadron.Key, faction);
        string[] places = [.. report.Systems.Select(system => system.Name), .. held.Fronts.Select(front => front.System)];

        _ = Task.Run(async () =>
        {
            try
            {
                // A secret refused while the Commander is away is asked for again at the next chance.
                if (!await D47.Core.Campaigns.CampaignSecrets.RunAsync(campaigns, fid, faction, seed, places, ask, _logger, CancellationToken.None).ConfigureAwait(false)
                    && PaidCallsStopped
                    && !provider.RunsOnThisMachine)
                {
                    Interlocked.CompareExchange(ref _secretAskedFor, null, key);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Could not write the Nemesis arc's secret");
            }
            finally
            {
                Interlocked.Exchange(ref _writingSecret, 0);
            }
        });
    }

    /// <summary>
    /// Asks the model once, on the pool, whether a journal condition would tick a line typed into an Add
    /// box, and records any it names as a proposal (#1058).
    /// </summary>
    public void AskForWatch(string fid, ChecklistItem line)
    {
        if (!LlmAvailability.CanAttemptModelTurn || Turns.Provider is not { } provider)
        {
            return;
        }

        var ask = TypedLineWatch.Asker(provider, Turns.Model, Spend, PriceTable.Default);

        _ = Task.Run(async () =>
        {
            try
            {
                await TypedLineWatch.RunAsync(Checklists, fid, line, ask, _logger, CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _logger.LogWarning(ex, "Could not record a watch proposal for a typed checklist line");
            }
        });
    }

    /// <summary>Position 3, with this core's overlay behind it (#162).</summary>
    private void ApplyPersonaBlock()
    {
        lock (_personaGate)
        {
            var rendered = Personas.RenderBlock(Settings.Current.Llm.PersonalityEnabled);

            Turns.Persona = Debrief is { } debrief ? debrief.Directions.PersonaBlock(rendered, Personas.Current.Id) : rendered;
        }
    }

    private string? _openDevice;

    private void OnSettingsChanged(SettingsChanged change)
    {
        // Which subsystem a key reaches is decided in Core, where every row can be asserted against the one
        // it is supposed to re-apply.
        var fanout = SettingsFanout.For(change.Key);

        switch (fanout.Subsystem)
        {
            case SettingsSubsystem.LanguageModel:
                ApplyLlmSettings(change.Key);
                break;

            case SettingsSubsystem.Speech:
                ApplySpeechSettings();
                Speech.FetchPickedVoice(change.Key);
                break;

            case SettingsSubsystem.Audio:
                // Straight onto the arbiter, which re-levels whatever is already playing.
                Audio.Mix = Settings.Current.Audio;

                Music.MuteChanged(Settings.Current.Audio.Music.Muted);

                if (change.Key == AudioCapability.MusicLibraryKey)
                {
                    MusicLibraryChanged();
                }

                break;

            case SettingsSubsystem.Callouts:
                ShippedCallouts.Apply(Callouts, Settings, DateTimeOffset.Now);
                break;

            case SettingsSubsystem.Listening:
                Listener.ApplyListeningSettings();
                break;

            case SettingsSubsystem.Persona:
                if (change.Caller != SettingsCaller.ShipBinding)
                {
                    ApplyPersonaSettings(PersonaSwitch.Selected);
                }

                break;

            default:
                break;
        }

        if (change.Key == PodcastCapability.FeedsKey)
        {
            _ = Podcasts?.RefreshNewAsync();
            _podcastsHost?.RaiseChanged();
        }

        // On every change, since a batch write can move a button under another key; unchanged slots are left alone.
        ActionButtons.Bind(change.Settings);

        // After the apply, as it was when this was an if/else chain.
        if (fanout.ChooseVoiceForCoreAboard)
        {
            _ = Pairing.EnsureVoiceForCurrentPersonaAsync();
        }
    }

    /// <summary>How long a key check waits for the provider.</summary>
    internal static readonly TimeSpan KeyCheckBudget = TimeSpan.FromSeconds(20);

    /// <summary>
    /// Tries the stored language-model key for real (Phase 16, "a key is verified, not merely stored").
    /// </summary>
    private async Task<SecretCheck> VerifyLanguageModelKeyAsync(string providerId, CancellationToken cancellationToken)
    {
        var selected = LlmProviderCatalog.Selected(providerId);

        var resolved = ResolveKey(selected);

        if (selected.NeedsKey && resolved is null)
        {
            return SecretCheck.Rejected($"No {selected.Name} key is stored.");
        }

        return await LlmKeyCheck.RunAsync(
            selected,
            resolved?.Key,
            Settings.Current.Llm.Endpoint,
            KeyCheckBudget,
            cancellationToken).ConfigureAwait(false);
    }

    /// <summary>The secret store is the real home for a key.</summary>
    private (string Key, string Source)? ResolveKey(LlmProviderInfo provider)
    {
        if (provider.KeySecretName is not { } name)
        {
            return null;
        }

        return LlmKeyResolution.Resolve(
            Paths.IsTestDrive,
            provider.Id,
            Secrets.TryGet(name, out var stored) ? stored : null,
            Environment.GetEnvironmentVariable);
    }

    private static Func<string, string, CancellationToken, Task<double?>> GatedDistance(
        SettingsService settings, Func<D47.Core.Knowledge.IGalaxyService?> galaxy) =>
        (from, to, cancellationToken) => galaxy() is { } service
            ? service.DistanceAsync(from, to, cancellationToken)
            : Task.FromResult<double?>(null);

    internal static void OpenWithShell(string target) =>
        System.Diagnostics.Process.Start(
            new System.Diagnostics.ProcessStartInfo(target) { UseShellExecute = true });

    internal static string? Join(params string?[] parts) =>
        parts.Any(part => part is not null)
            ? string.Join(Environment.NewLine + Environment.NewLine, parts.Where(part => part is not null))
            : null;

    /// <summary>The plain recap for a launch at <paramref name="launch"/>, or null for none.</summary>
    private static string? ComposeRecap(IFileSystem fileSystem, DateTimeOffset launch, bool gameRunning, IReadOnlyList<string> files, ILoggerFactory loggerFactory)
    {
        try
        {
            return RecapCallout.ComposeAt(fileSystem, launch, files, loggerFactory, gameRunning);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            loggerFactory.CreateLogger<RecapCallout>().LogWarning(ex, "Could not read the journals for the last session recap");
            return null;
        }
    }

    private static IReadOnlyList<string> JournalsOnDisk(IFileSystem files, string directory, Microsoft.Extensions.Logging.ILogger logger)
    {
        try
        {
            return Directory.Exists(directory)
                ? D47.Core.Journal.JournalFolder.Ordered(files, directory)
                : [];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Could not list the journals in {Directory}", directory);
            return [];
        }
    }

    /// <summary>
    /// The phrases a new macro or heard name may not take (#319, #134): the phrase book, less the
    /// spoken-only keywords.
    /// </summary>
    private static IReadOnlyList<string> PhrasesAlreadyTaken(
        CapabilityRegistry? registry, IEnumerable<DynamicCommand> dynamicCommands) =>
        registry is null
            ? []
            : [
                .. PhraseBook.From(registry, dynamicCommands).Entries
                    .Where(entry => entry.Source != PhraseSource.SpokenKeyword)
                    .Select(entry => entry.Phrase),
            ];

    /// <summary>Where Elite might be installed, for the shipped control presets.</summary>
    private static IReadOnlyList<string> EliteInstallations()
    {
        var candidates = new List<string?>
        {
            Environment.GetEnvironmentVariable("D47_ELITE_DIR"),
        };

        foreach (var root in (ReadOnlySpan<Environment.SpecialFolder>)
                 [Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.ProgramFiles])
        {
            var folder = Environment.GetFolderPath(root);

            if (folder.Length == 0)
            {
                continue;
            }

            candidates.Add(Path.Combine(folder, "Steam", "steamapps", "common", "Elite Dangerous"));
            candidates.Add(Path.Combine(folder, "Frontier", "EDLaunch", "Products"));
            candidates.Add(Path.Combine(folder, "Epic Games", "EliteDangerous"));
        }

        return [.. candidates.Where(path => !string.IsNullOrWhiteSpace(path) && Directory.Exists(path))!];
    }

    /// <summary>
    /// The real Elite Dangerous journal folder, unless overridden — useful for developing and testing
    /// d47 without needing a live game session.
    /// </summary>
    private static string ResolveJournalDirectory()
    {
        var overridePath = Environment.GetEnvironmentVariable("D47_JOURNAL_DIR");
        return string.IsNullOrWhiteSpace(overridePath) ? JournalFolder.DefaultPath() : overridePath;
    }

    /// <summary>Why d47 is stopping, for the shutdown line (remediation.md 10, item 7).</summary>
    public string StoppingBecause { get; set; } = "the process is ending";

    /// <summary>
    /// What this build is, what it is pointed at, and what came up — written once, at the moment
    /// everything that can answer has (remediation.md 10, item 7).
    /// </summary>
    public void RecordStartup()
    {
        var current = Settings.Current;

        _logger.LogInformation(
            "d47 {Version} started, {Seconds} seconds after the process did. Model: {Provider}/{Model}. "
            + "Speech: {Speech}. Hearing: {Whisper}, {Listening}. Headset: {Vr}. Data: {Data}",
            Version,
            Math.Round(StartupTimer.SinceProcessStart.TotalSeconds, 1),
            LlmProviderCatalog.Selected(current.Llm.Provider)?.Name ?? current.Llm.Provider,

            // A provider with no model chosen is the state on a fresh install, and "Anthropic/null" is a line
            // that reads as a fault rather than as a setting nobody has set yet.
            current.Llm.Model is { Length: > 0 } model ? model : "no model chosen",
            current.Speech.Provider,
            SttProviderCatalog.Selected(current.Listening.Provider) is { Hosted: true } hosted
                ? hosted.Id
                : current.Listening.Model,
            current.Listening.Mode,
            Vr is { } headset
                ? $"{headset.State}{(current.Vr.Enabled ? string.Empty : " (switched off)")}"
                : "not started",
            Paths.Data);

        if (StartupError is { Length: > 0 } failure)
        {
            _logger.LogWarning("Settings did not load cleanly at startup: {Problem}", failure);
        }
    }

    public void Dispose()
    {
        // First, so the reason survives whatever the teardown below does.
        _logger.LogInformation("d47 {Version} is stopping: {Why}", Version, StoppingBecause);

        // Before anything stops the video, so the place it was left at is kept.
        WatchHost.Flush();
        WatchHost.Dispose();

        foreach (var source in _videoSources.OfType<IDisposable>())
        {
            source.Dispose();
        }

        // First of the teardown: a walk that has not started never will, and one under way stops at the end
        // of the journal file it is on. Its result is dropped, because the tick that would adopt it is gone.
        // Waited for, because the teardown below closes what it logs through (#148).
        _warming.Cancel();
        StopWarmingUp();

        // Before the debrief below files this session's proposals, which are reworded at the next launch.
        Debrief?.CancelRewording();

        CoverageRecorder?.Save();
        UsageReporter?.Save();
        UsageReporter?.Dispose();

        // The debrief, over what this session sounded like (#162).
        Debrief?.Run();

        Absences.Exiting(Personas.Current.Id);

        Settings.Changed -= OnSettingsChanged;
        Personas.Changed -= OnPersonaChanged;
        GameState.CommanderChanged -= OnCommanderChanged;

        // The loop stops before anything it polls is torn down, so a tick cannot land on a disposed sink or a
        // closed file handle on the way out.
        _ticking?.Dispose();
        _controllerSampler?.Dispose();

        // After the tick, so no document is built while the last one is sent.
        _webSnapshots?.SendWaiting(TimeSpan.FromSeconds(3));

        // Ends every module's process.
        _modules?.Dispose();

        (Controllers as IDisposable)?.Dispose();

        // After the tick and the hotkeys, so no step comes after the last write.
        _commsSelection?.Dispose();
        _audioWatch?.Dispose();
        _bookWatch?.Dispose();
        _musicPackWatch?.Dispose();
        _modelCatalog?.Dispose();
        foreach (var source in _feedSources)
        {
            source.Dispose();
        }

        foreach (var writer in _colonisationPlanWriters.Values)
        {
            writer.Dispose();
        }

        // And then let go of the game (#206).
        _gameInput.Dispose();

        // After the tick, so a serve cannot land on a destroyed overlay handle.
        Vr?.Dispose();
        Announcer.Dispose();

        // After the tick has stopped, so a poll cannot land on a disposed capture device.
        _customVoiceDraft.Dispose();
        _ownVoiceRecording.Dispose();
        Listener.Dispose();
        (Models as IDisposable)?.Dispose();

        // Before the arbiter and the sink it is subscribed to, and before the last clip stops being writable.
        AudioRecorder?.Dispose();

        // The same reasoning one line up: the last lines of a trace are the ones an attempt that ended badly
        // left behind, so the queue is drained rather than dropped (#365).
        InputTrace?.Dispose();
        ScreenCapture?.Dispose();

        // After the tick, and while the arbiter can still say where the episode is.
        PodcastPlayer?.SaveNow();

        // Stop making noise before tearing anything down.
        Audio.Silence();
        Audio.StopMusic();
        Audio.Dispose();
        _audioSink.Dispose();
        Speech.Dispose();

        _warming.Dispose();
        Debrief?.Dispose();

        // Before the factory that owns the sink it writes to.
        _logger.LogInformation("d47 stopped cleanly");

        _loggerFactory.Dispose();
        Log.CloseAndFlush();
    }
}
