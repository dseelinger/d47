using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;

namespace D47.Core.Configuration;

/// <summary>The settings store's whole shape.</summary>
public sealed record D47Settings
{
    /// <summary>Keys this build does not know, kept exactly as the file wrote them (#368).</summary>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; init; }

    /// <summary>Settings as they are before anyone chooses anything.</summary>
    public static readonly D47Settings Defaults = new();

    public int SchemaVersion { get; init; } = 1;

    /// <summary>The published version that last loaded this file, or null if none has.</summary>
    public string? LastVersion { get; init; }

    /// <summary>"man", "woman" or null: which version of a story's two-version character this Commander meets.</summary>
    public string? CommanderGender { get; init; }

    /// <summary>
    /// The voice the Commander chose for a story's character, keyed <c>&lt;story-id&gt;.&lt;cast-id&gt;</c>, with
    /// <c>.for-man</c> or <c>.for-woman</c> for a member with two versions. A missing key is the voice the story pinned.
    /// </summary>
    public IReadOnlyDictionary<string, StoryVoiceChoice> StoryVoices { get; init; } =
        new Dictionary<string, StoryVoiceChoice>(StringComparer.Ordinal);

    /// <summary>
    /// The voice paired with each story character the story did not pin, by voice provider, then keyed as
    /// <see cref="StoryVoices"/>. A choice in <see cref="StoryVoices"/> wins over a pairing.
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, StoryVoiceChoice>> StoryVoicePairings { get; init; } =
        new Dictionary<string, IReadOnlyDictionary<string, StoryVoiceChoice>>(StringComparer.OrdinalIgnoreCase);

    /// <summary>What the Commander chose for each module, by module id; kept after the module is removed.</summary>
    public IReadOnlyDictionary<string, ModuleSettings> Modules { get; init; } =
        new Dictionary<string, ModuleSettings>(StringComparer.Ordinal);

    public ModuleSettings ModuleFor(string id) =>
        Modules.TryGetValue(id, out var chosen) ? chosen : new ModuleSettings();

    public LoggingSettings Logging { get; init; } = new();

    public LlmSettings Llm { get; init; } = new();

    public SpeechSettings Speech { get; init; } = new();

    /// <summary>Per-category level, mute and ducking (Phase 12, "#96 Ambient audio mixer").</summary>
    public Audio.AudioMix Audio { get; init; } = new();

    public UiSettings Ui { get; init; } = new();

    public HotkeySettings Hotkeys { get; init; } = new();

    public UpdateSettings Updates { get; init; } = new();

    public ModelSettings Models { get; init; } = new();

    /// <summary>Where a donated excerpt or journal history is sent, when one is (#175).</summary>
    public DonationSettings Donation { get; init; } = new();

    public CalloutSettings Callouts { get; init; } = new();

    /// <summary>How much the Commander likes each career, for the chapter draw.</summary>
    public CareerRatingSettings CareerRatings { get; init; } = new();

    /// <summary>Whether a stock story's chapters take a step in the Goals area the Commander is furthest behind in.</summary>
    public bool RaiseWeakestAreas { get; init; }

    /// <summary>Whether a stock story's chapters may ask the Commander to sell engineer unlock goods from their fleet carrier.</summary>
    public bool StockCarrier { get; init; }

    public ListeningSettings Listening { get; init; } = new();

    public VrSettings Vr { get; init; } = new();

    public ActionSettings Actions { get; init; } = new();

    public PersonaSettings Persona { get; init; } = new();

    public KnowledgeSettings Knowledge { get; init; } = new();

    public ContributionSettings Contribution { get; init; } = new();

    /// <summary>The checklist's own settings (#255).</summary>
    public ChecklistSettings Checklists { get; init; } = new();

    /// <summary>The Trade route page's own saved values (#311), edited only from that page.</summary>
    public TradeSettings Trade { get; init; } = new();

    /// <summary>What d47 keeps about the Commander, and for how long (Phase 31).</summary>
    public MemorySettings Memory { get; init; } = new();

    /// <summary>Whether d47 debriefs itself after a session, and what it does with what it finds (#162).</summary>
    public DebriefSettings Debrief { get; init; } = new();

    /// <summary>Whether d47 converts Elite's screenshots to JPEG copies.</summary>
    public ScreenshotSettings Screenshots { get; init; } = new();

    /// <summary>How a Commander's log is written when one is asked for (Phase 33).</summary>
    public LogbookSettings Logbook { get; init; } = new();

    /// <summary>Whether d47 counts tool use and sends the counts once a day.</summary>
    public UsageSettings Usage { get; init; } = new();

    /// <summary>Whether this install is linked to the web app.</summary>
    public WebAppSettings WebApp { get; init; } = new();

    /// <summary>How long without activity counts as away.</summary>
    public PresenceSettings Presence { get; init; } = new();

    /// <summary>The podcast feeds the Commander added.</summary>
    public PodcastSettings Podcasts { get; init; } = new();

    /// <summary>The local voice books are read with.</summary>
    public BookSettings Books { get; init; } = new();

    /// <summary>The video catalogue's own settings.</summary>
    public WatchSettings Watch { get; init; } = new();

    /// <summary>
    /// What each Commander has set of the rows that are theirs rather than the installation's (Phase
    /// 44).
    /// </summary>
    public IReadOnlyList<CommanderSettings> Commanders { get; init; } = [];
}

/// <summary>How often a module may speak unprompted.</summary>
public enum ModuleInterval
{
    Own,
    TenMinutes,
    ThirtyMinutes,
    Hourly,
}

/// <summary>One module's settings; a module not yet chosen about is off.</summary>
public sealed record ModuleSettings
{
    /// <inheritdoc cref="D47Settings.Extra"/>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; init; }

    public bool Enabled { get; init; }

    /// <summary>The character the module speaks as, or null for the default.</summary>
    public string? SpeaksAs { get; init; }

    /// <summary>Silences the module's lines and, where it has a volume, its own audio.</summary>
    public bool Muted { get; init; }

    /// <summary>How loud a module with a volume plays its own audio, 0-1. Clamped where it is read.</summary>
    public double Level { get; init; } = 1;

    public ModuleInterval Interval { get; init; } = ModuleInterval.Own;
}

/// <summary>One Commander's overlay over the installation's settings (Phase 44).</summary>
public sealed record CommanderSettings
{
    /// <inheritdoc cref="D47Settings.Extra"/>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; init; }

    public required string CommanderFid { get; init; }

    /// <summary>Who that is, for a person reading a file two Commanders share.</summary>
    public string? CommanderName { get; init; }

    /// <summary>This Commander's <see cref="LlmSettings.AboutMe"/>.</summary>
    public string? AboutMe { get; init; }

    /// <summary>This Commander's <see cref="LlmSettings.CharacterSheet"/>.</summary>
    public string? CharacterSheet { get; init; }

    /// <summary>This Commander's <see cref="LlmSettings.Scenario"/>.</summary>
    public string? Scenario { get; init; }

    /// <summary>This Commander's <see cref="LlmSettings.ScenarioAudience"/>.</summary>
    public Conversation.ScenarioAudience? ScenarioAudience { get; init; }

    /// <summary>
    /// This Commander's <see cref="PersonaSettings.ShipCoreShip"/> — a ship id, which only means
    /// something for the Commander whose fleet it counts.
    /// </summary>
    public int? ShipCoreShip { get; init; }

    /// <summary>This Commander's <see cref="CalloutSettings.HomeSystem"/>.</summary>
    public string? HomeSystem { get; init; }

    /// <summary>This Commander's <see cref="D47Settings.CommanderGender"/>.</summary>
    public string? CommanderGender { get; init; }

    /// <summary>This Commander's <see cref="CareerRatingSettings.Combat"/>.</summary>
    public int? CombatRating { get; init; }

    /// <summary>This Commander's <see cref="CareerRatingSettings.Trading"/>.</summary>
    public int? TradingRating { get; init; }

    /// <summary>This Commander's <see cref="CareerRatingSettings.Mining"/>.</summary>
    public int? MiningRating { get; init; }

    /// <summary>This Commander's <see cref="CareerRatingSettings.Exploration"/>.</summary>
    public int? ExplorationRating { get; init; }

    /// <summary>This Commander's <see cref="CareerRatingSettings.Exobiology"/>.</summary>
    public int? ExobiologyRating { get; init; }

    /// <summary>This Commander's <see cref="CareerRatingSettings.Passengers"/>.</summary>
    public int? PassengersRating { get; init; }

    /// <summary>This Commander's <see cref="CareerRatingSettings.SearchAndRescue"/>.</summary>
    public int? SearchAndRescueRating { get; init; }

    /// <summary>This Commander's <see cref="CareerRatingSettings.Crime"/>.</summary>
    public int? CrimeRating { get; init; }

    /// <summary>This Commander's <see cref="D47Settings.RaiseWeakestAreas"/>.</summary>
    public bool? RaiseWeakestAreas { get; init; }

    /// <summary>This Commander's <see cref="D47Settings.StockCarrier"/>.</summary>
    public bool? StockCarrier { get; init; }
}

/// <summary>How much the Commander likes each career, 0 to 100.</summary>
public sealed record CareerRatingSettings
{
    public const int Default = 50;

    /// <inheritdoc cref="D47Settings.Extra"/>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; init; }

    public int Combat { get; init; } = Default;

    public int Trading { get; init; } = Default;

    public int Mining { get; init; } = Default;

    public int Exploration { get; init; } = Default;

    public int Exobiology { get; init; } = Default;

    public int Passengers { get; init; } = Default;

    public int SearchAndRescue { get; init; } = Default;

    public int Crime { get; init; } = Default;
}

/// <summary>The Commander's log (Phase 33).</summary>
public sealed record LogbookSettings
{
    /// <inheritdoc cref="D47Settings.Extra"/>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; init; }

    /// <summary>Whose voice writes it.</summary>
    public string Voice { get; init; } = "first-person";

    /// <summary>What span a log covers when nobody named one — a session, today, a week, a month.</summary>
    public string Range { get; init; } = "session";

    /// <summary>How long it runs to.</summary>
    public string Length { get; init; } = "standard";
}

/// <summary>The memory store's two settings (Phase 31, "It forgets, and can be read and emptied").</summary>
public sealed record MemorySettings
{
    /// <inheritdoc cref="D47Settings.Extra"/>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; init; }

    /// <summary>Whether d47 remembers anything at all.</summary>
    public bool Enabled { get; init; } = true;

    /// <summary>
    /// How many days an entry lives before it is forgotten. 0 is "never", which is a real choice rather
    /// than an absence.
    /// </summary>
    public int ExpiryDays { get; init; } = 90;
}

/// <summary>The debrief pass (#162).</summary>
public sealed record DebriefSettings
{
    /// <inheritdoc cref="D47Settings.Extra"/>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; init; }

    /// <summary>Whether the pass runs at the end of a session at all.</summary>
    public bool Enabled { get; init; } = true;
}

/// <summary>Elite's screenshots.</summary>
public sealed record ScreenshotSettings
{
    /// <inheritdoc cref="D47Settings.Extra"/>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; init; }

    /// <summary>Whether each Elite screenshot is copied as a JPEG into Elite's pictures folder.</summary>
    public bool Convert { get; init; } = true;

    /// <summary>Whether Elite's BMP goes to the Recycle Bin once its JPEG is saved; does nothing while <see cref="Convert"/> is off.</summary>
    public bool DeleteOriginal { get; init; } = true;
}

/// <summary>Looking things up outside this machine (Phase 14).</summary>
public sealed record KnowledgeSettings
{
    /// <inheritdoc cref="D47Settings.Extra"/>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; init; }

    /// <summary>Whether d47 may send the Commander's live colonisation progress to Raven Colonial.</summary>
    public bool ColonisationProgress { get; init; }
}

/// <summary>What d47 may send to community sites.</summary>
public sealed record ContributionSettings
{
    /// <inheritdoc cref="D47Settings.Extra"/>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; init; }

    /// <summary>Whether d47 may send the market prices the game shows to EDDN.</summary>
    public bool Eddn { get; init; }
}

/// <summary>The checklist's own settings (#255).</summary>
public sealed record ChecklistSettings
{
    /// <inheritdoc cref="D47Settings.Extra"/>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; init; }

    /// <summary>Whether a fulfilled derived item, and a ship slot whose plan is met, are removed rather
    /// than left ticked. On by default.</summary>
    public bool RemoveFulfilled { get; init; } = true;
}

/// <summary>
/// The Trade route page's own saved values (#311). Credits to trade with is never in this record —
/// it is asked for every time and never written to disk.
/// </summary>
public sealed record TradeSettings
{
    /// <inheritdoc cref="D47Settings.Extra"/>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; init; }

    /// <summary>How many legs to plan, 1 to 10.</summary>
    public int Hops { get; init; } = 5;

    /// <summary>The most jumps a single leg may take, 1 to 10.</summary>
    public int MaxJumps { get; init; } = 2;

    /// <summary>Light seconds from the entry point that a station may sit at.</summary>
    public double MaxStationDistance { get; init; } = 1_000;

    /// <summary>How stale a reported price may be, in hours; 0 is no bound.</summary>
    public int MaxPriceAgeHours { get; init; } = 72;

    /// <summary>End back where the route started.</summary>
    public bool Loop { get; init; }

    public bool LargePadOnly { get; init; }

    /// <summary>Whether the sweep includes surface stations — planetary ports, outposts, settlements.</summary>
    public bool Planetary { get; init; }

    /// <summary>Whether markets in permit-locked systems are dropped.</summary>
    public bool AvoidPermitSystems { get; init; } = true;
}

/// <summary>Which companion character is aboard (Phase 11).</summary>
public sealed record PersonaSettings
{
    /// <inheritdoc cref="D47Settings.Extra"/>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; init; }

    /// <summary>A core id from <see cref="D47.Core.Persona.PersonaCatalog"/>.</summary>
    public string Id { get; init; } = D47.Core.Persona.PersonaCatalog.DefaultId;

    /// <summary>How funny the cores may be, 0 (none) to 10.</summary>
    public int CoreHumor { get; init; }

    /// <summary>The share of the cores' lines that carry humor, 0 to 100.</summary>
    public int CoreHumorPercent { get; init; } = DefaultHumorPercent;

    /// <summary>How funny NPCs may be, 0 (none) to 10.</summary>
    public int NpcHumor { get; init; }

    /// <summary>The share of NPC lines that carry humor, 0 to 100.</summary>
    public int NpcHumorPercent { get; init; } = DefaultHumorPercent;

    /// <summary>How funny the carrier captain and tower may be, 0 (none) to 10.</summary>
    public int CarrierHumor { get; init; }

    /// <summary>The share of the carrier captain's and tower's lines that carry humor, 0 to 100.</summary>
    public int CarrierHumorPercent { get; init; } = DefaultHumorPercent;

    /// <summary>What each humor frequency starts at.</summary>
    public const int DefaultHumorPercent = 25;

    /// <summary>What the humor toggle held, read once by <see cref="SettingsStore"/> and cleared.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public bool? Humor { get; init; }

    /// <summary>The voice paired to each core, keyed by persona id (Phase 11, #33).</summary>
    public IReadOnlyDictionary<string, string> Voices { get; init; } =
        new Dictionary<string, string>();

    /// <summary>
    /// The voice the pairing pass chose for each core, keyed by persona id. Written only by the
    /// pairing pass and its repairs, never by a hand-picked choice, so a reset has something to put
    /// back (#85).
    /// </summary>
    public IReadOnlyDictionary<string, string> PairedVoices { get; init; } =
        new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>Which ship the core-binding rows are pointed at, by its <c>ShipID</c>.</summary>
    public int ShipCoreShip { get; init; }

    /// <summary>Whether the background voice pairing has run.</summary>
    public bool VoicesPaired { get; init; }

    /// <summary>Whether the pairings have been checked against the gender each core is written with.</summary>
    public bool VoicesGenderChecked { get; init; }

    /// <summary>Whether automatic pairings of a voice that is never cast have been replaced.</summary>
    public bool NotCastVoicesChecked { get; init; }

    /// <summary>Whether automatic pairings of a child voice have been replaced.</summary>
    public bool ChildVoicesChecked { get; init; }

    /// <summary>Whether an automatic COVAS voice has been re-cast as a calm British woman.</summary>
    public bool CovasRecastChecked { get; init; }
}

/// <summary>Acting on the game (Phase 10).</summary>
public sealed record ActionSettings
{
    /// <inheritdoc cref="D47Settings.Extra"/>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; init; }

    /// <summary>Whether spoken commands may send key bindings to Elite at all.</summary>
    public bool Keyboard { get; init; }

    /// <summary>Whether the discovery scanner fires by itself on arriving in a system.</summary>
    public bool HonkOnArrival { get; init; }

    /// <summary>Whether d47 may drive the galaxy map to plot a course.</summary>
    public bool AutoPlot { get; init; }

    /// <summary>Whether d47 may type into Elite's chat.</summary>
    public bool Chat { get; init; }

    /// <summary>Whether a mapped HOTAS switch may operate the ship (Phase 21).</summary>
    public bool Switches { get; init; }

    /// <summary>Whether a mapped HOTAS switch may change the headset view.</summary>
    public bool HeadsetView { get; init; }

    /// <summary>Whether a mapped HOTAS switch may press a key chord in whatever window is in front.</summary>
    public bool SwitchChords { get; init; }

    /// <summary>Whether "take us out" may walk the left panel to the launch button (Phase 52).</summary>
    public bool TakeUsOut { get; init; } = true;

    /// <summary>
    /// Whether "separate and engage" may go to full throttle and boost out of a mass lock (Phase 52).
    /// </summary>
    public bool SeparateAndEngage { get; init; } = true;

    /// <summary>The same, ending in supercruise.</summary>
    public bool SeparateAndSupercruise { get; init; } = true;

    /// <summary>Whether "request docking" may walk the left panel's contacts tab (#150).</summary>
    public bool RequestDocking { get; init; } = true;
}

/// <summary>The headset (Phase 9).</summary>
public sealed record VrSettings
{
    /// <inheritdoc cref="D47Settings.Extra"/>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; init; }

    /// <summary>
    /// On by default, which costs nothing on a machine with no headset: the runtime is looked for, not
    /// found, and the state machine reports Unavailable.
    /// </summary>
    public bool Enabled { get; init; } = true;

    /// <summary>Which content set the panel is showing: "full" or "mini".</summary>
    public string Mode { get; init; } = "mini";

    /// <summary>
    /// Whether d47 touches the motion controllers at all — the action manifest, the trigger, the grip,
    /// and the ninety-times-a-second pose read behind the aim ray (#198).
    /// </summary>
    public bool Controllers { get; init; } = true;

    /// <summary>
    /// Whether the surfaces may go through d47's OpenXR layer when Elite runs on an OpenXR runtime that is
    /// not SteamVR's.
    /// </summary>
    public bool OpenXrLayer { get; init; }

    /// <summary>Where the full panel sits and what it looks like.</summary>
    public VrSurfaceSettings Panel { get; init; } = new();

    /// <summary>And the mini one, separately.</summary>
    public VrSurfaceSettings Mini { get; init; } = VrSurfaceSettings.Mini();

    /// <summary>How solid the panel is, whichever of the two is on screen.</summary>
    public double Opacity { get; init; } = 0.95;

    /// <summary>
    /// Which revision of the shared-opacity repair this file has had — the same counter idiom as <see
    /// cref="PitchRepaired"/>, and for the same reason: a repair that ships wrong can only reach the
    /// files it already stamped if the stamp can be raised.
    /// </summary>
    public int OpacityShared { get; init; }

    /// <summary>The caption layer.</summary>
    public Vr.CaptionSettings Captions { get; init; } = new();

    /// <summary>Which revision of the panel-pitch repair this file has had.</summary>
    public int PitchRepaired { get; init; }

    /// <summary>Which revision of the mini-width repair this file has had.</summary>
    public int MiniWidened { get; init; }
}

/// <summary>The microphone and the key that opens it (Phase 6).</summary>
public sealed record ListeningSettings
{
    /// <inheritdoc cref="D47Settings.Extra"/>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; init; }

    /// <summary>The input device id, or null for the system default.</summary>
    public string? InputDevice { get; init; }

    /// <summary>Hold to talk.</summary>
    public string? PushToTalkKey { get; init; } = "Scroll";

    /// <summary>A stick button to talk with, as <c>NonRoamableId#index</c> (Phase 53).</summary>
    public string? PushToTalkButton { get; init; }

    /// <summary>Hold to talk on comms.</summary>
    public string? CommsPushToTalkKey { get; init; }

    /// <summary>A stick button to talk on comms with, as <c>NonRoamableId#index</c>.</summary>
    public string? CommsPushToTalkButton { get; init; }

    /// <summary>"hold", "toggle", "continuous" or "wake" — the gate policy (Phase 6 and 13).</summary>
    public string Mode { get; init; } = "hold";

    /// <summary>How much audio from before the key was noticed is kept, in milliseconds.</summary>
    public int PreRollMilliseconds { get; init; } = 500;

    /// <summary>Who turns speech into words: <c>local</c>, or a hosted provider's id.</summary>
    public string Provider { get; init; } = Listening.SttProviderCatalog.LocalId;

    /// <summary>Which local speech model transcribes when the provider is local.</summary>
    public string Model { get; init; } = Listening.SpeechModels.DefaultId;

    /// <summary>Run inference on the GPU.</summary>
    public bool UseGpu { get; init; }

    /// <summary>Subtract what d47 is playing from what the microphone hears (Phase 13).</summary>
    public bool EchoCancellation { get; init; } = true;

    /// <summary>Take the room out of the captured audio, which the same module does for free.</summary>
    public bool NoiseSuppression { get; init; } = true;

    /// <summary>
    /// How far above the room a sound has to be before continuous listening calls it speech, in
    /// decibels.
    /// </summary>
    public int Sensitivity { get; init; } = 9;

    /// <summary>
    /// How long the quiet after a sentence has to run before the utterance is finished, in
    /// milliseconds.
    /// </summary>
    public int SilenceMilliseconds { get; init; } = 700;

    /// <summary>What d47 answers to in wake-word mode, comma-separated.</summary>
    public string? WakeWords { get; init; }

    /// <summary>
    /// How long d47 goes on listening after answering to its name with nothing after it, in seconds.
    /// </summary>
    public int WakeWindowSeconds { get; init; } = 12;
}

/// <summary>What d47 says without being asked (Phase 8).</summary>
public sealed record CalloutSettings
{
    /// <inheritdoc cref="D47Settings.Extra"/>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; init; }

    /// <summary>Off means d47 never speaks unprompted.</summary>
    public bool Enabled { get; init; } = true;

    /// <summary>Interdiction, shields, hull, heat, a full hold.</summary>
    public bool Danger { get; init; } = true;

    /// <summary>Low fuel, and the unscoopable-next-star case that strands a Commander.</summary>
    public bool Fuel { get; init; } = true;

    /// <summary>High surface gravity or heat on a scanned body being approached.</summary>
    public bool ApproachHazard { get; init; } = true;

    /// <summary>A balance that will not cover the rebuy on the ship being flown.</summary>
    public bool Rebuy { get; init; } = true;

    /// <summary>A reminder at a crew lounge when the ship's fighter bay has no pilot posted to it.</summary>
    public bool FighterCrew { get; init; } = true;

    /// <summary>A warning when a module needed in a fight would shut down with the hardpoints out.</summary>
    public bool PowerOverdraw { get; init; } = true;

    public bool Route { get; init; } = true;

    public bool LongJump { get; init; } = true;

    /// <summary>Home, carrier, stored ships, engineering.</summary>
    public bool Arrival { get; init; } = true;

    /// <summary>The stop of the active expedition a jump arrives at.</summary>
    public bool ExpeditionStop { get; init; } = true;

    public bool Materials { get; init; } = true;

    /// <summary>
    /// Systems that might be running High Grade Emissions, and what would be in them (Phase 40).
    /// </summary>
    public bool Emissions { get; init; } = true;

    /// <summary>A reminder to buy limpets on docking somewhere that sells them (Phase 41).</summary>
    public bool Limpets { get; init; }

    /// <summary>A reminder to visit a station's material trader when trading down there returns more units than it takes.</summary>
    public bool MaterialTrader { get; init; } = true;

    /// <summary>The smallest cargo capacity worth reminding about, in tonnes.</summary>
    public int LimpetCargoFloor { get; init; } = 64;

    /// <summary>
    /// The limpet threshold, as a percentage of cargo capacity (the Commander's ruling, 2026-08-21).
    /// </summary>
    public int LimpetPercent { get; init; } = 5;

    /// <summary>An attack an NPC has announced but not yet made (Phase 15).</summary>
    public bool AnnouncedAttack { get; init; } = true;

    /// <summary>A notable kill.</summary>
    public bool Kills { get; init; } = true;

    /// <summary>A targeted Commander met in an earlier game session.</summary>
    public bool MetBefore { get; init; } = true;

    /// <summary>Flying in a rival Power's space (Phase 15).</summary>
    public bool RivalTerritory { get; init; } = true;

    /// <summary>A line pointing at the D47 Discord, once every two weeks.</summary>
    public bool Community { get; init; } = true;

    /// <summary>Which way the Powerplay merit modifier leans, on arriving in a system.</summary>
    public bool PowerplayMerits { get; init; } = true;

    /// <summary>Salvage scooped in your Power's system, on jumping away without handing it in.</summary>
    public bool PowerplaySalvage { get; init; } = true;

    /// <summary>Twelve hours before the Powerplay cycle ends, the merits earned in it.</summary>
    public bool PowerplayCycle { get; init; } = true;

    /// <summary>The Power's handler briefing the Powerplay order you take.</summary>
    public bool PowerplayHandler { get; init; } = true;

    /// <summary>The BGS tick, said when the detector reports it.</summary>
    public bool BgsTick { get; init; } = true;

    /// <summary>Work that helps a rival of the campaign faction or hurts the faction.</summary>
    public bool CampaignWarnings { get; init; } = true;

    /// <summary>Elite binding one of d47's keys or buttons too, said at start and when another appears.</summary>
    public bool BindingConflicts { get; init; } = true;

    /// <summary>Elite not finding a bound controller, or changing from the Commander's preset to a default one.</summary>
    public bool BindingLoss { get; init; } = true;

    /// <summary>The Liaison's and the Nemesis's lines about a war or civil war.</summary>
    public bool BgsWars { get; init; } = true;

    /// <summary>The Liaison's and the Nemesis's lines about an election.</summary>
    public bool BgsElections { get; init; } = true;

    /// <summary>The Liaison's and the Nemesis's lines about anything else.</summary>
    public bool BgsOther { get; init; } = true;

    /// <summary>A friend coming online, said once for a burst of arrivals.</summary>
    public bool FriendsOnline { get; init; } = true;

    /// <summary>Joining a wing, and a wingmate joining.</summary>
    public bool Wing { get; init; } = true;

    /// <summary>The headlines of new GalNet articles.</summary>
    public bool GalNet { get; init; } = true;

    /// <summary>Elite's servers going down, going offline or coming back.</summary>
    public bool ServerStatus { get; init; } = true;

    /// <summary>A background watch whose condition holds, once per BGS tick.</summary>
    public bool Watches { get; init; } = true;

    /// <summary>
    /// A checklist item the journal has just changed its mind about, the last unit a plan needed, and a
    /// watched line ticked by its event.
    /// </summary>
    public bool Checklist { get; init; } = true;

    /// <summary>What a prospector limpet found, spoken in the ring (Phase 18).</summary>
    public bool Prospector { get; init; } = true;

    /// <summary>A core asteroid (Phase 18).</summary>
    public bool CoreAsteroid { get; init; } = true;

    /// <summary>A mapped ring's hotspots (#608).</summary>
    public bool RingHotspots { get; init; } = true;

    /// <summary>A mining run's summary on docking (#609).</summary>
    public bool MiningSummary { get; init; } = true;

    /// <summary>The hold filling during a mining run (#609).</summary>
    public bool HoldFull { get; init; } = true;

    /// <summary>A warning when unsold exploration data enters danger (#638).</summary>
    public bool UnsoldDataAtRisk { get; init; } = true;

    /// <summary>An unpaid fine or bounty owed to a faction in the system arrived in (#639).</summary>
    public bool OutstandingCrimes { get; init; } = true;

    /// <summary>An unconfirmed crime, a faction turning hostile or a confirmed bounty as it happens (#2873).</summary>
    public bool CrimeCommitted { get; init; } = true;

    /// <summary>Stolen cargo picked up in the ship.</summary>
    public bool StolenCargo { get; init; } = true;

    /// <summary>A Criminal-security system on arrival, with its faction and the Commander's standing (#2876).</summary>
    public bool CriminalSystem { get; init; } = true;

    /// <summary>A locked target's unconfirmed bounty, once per lock (#2875).</summary>
    public bool TargetBounty { get; init; } = true;

    /// <summary>Organic sampling progress on the surface (Phase 18).</summary>
    public bool Sampling { get; init; } = true;

    /// <summary>Far enough from every specimen of an open set for the next sample, and too close again (#581).</summary>
    public bool SamplingRange { get; init; } = true;

    /// <summary>A set of samples lost to a specimen of a different species (#581).</summary>
    public bool SamplingAbandoned { get; init; } = true;

    /// <summary>A set of one or two samples on the body being left.</summary>
    public bool SamplingUnfinished { get; init; } = true;

    /// <summary>What is still worth doing in the system, said when the FSS closes.</summary>
    public bool FssClose { get; init; } = true;

    /// <summary>Notable stellar phenomena and Guardian or Thargoid signals, said as the FSS finds them (#2762).</summary>
    public bool UnusualSignals { get; init; } = true;

    /// <summary>What a Guardian ruin or structure holds, said on approach.</summary>
    public bool GuardianSite { get; init; } = true;

    /// <summary>A decoded ruins log marked from the obelisk scan, and said.</summary>
    public bool GuardianLog { get; init; } = true;

    /// <summary>The biology and mapping left in the system when a hyperspace jump starts.</summary>
    public bool SystemLeft { get; init; } = true;

    /// <summary>Whether the arrival star's autoscan shows up as undiscovered (#201).</summary>
    public bool Discovery { get; init; } = true;

    /// <summary>An undiscovered F or G arrival star is worth a full scan for organics.</summary>
    public bool OrganicsStars { get; init; } = true;

    /// <summary>A system targeted for a jump that Spansh has no record of, said before the jump.</summary>
    public bool UnrecordedTarget { get; init; } = true;

    /// <summary>A targeted system on record without a full scan, said before the jump.</summary>
    public bool UnscannedTarget { get; init; }

    /// <summary>The first footfall on a body (#203).</summary>
    public bool Footfall { get; init; } = true;

    /// <summary>On approach, a body with biology that nobody has walked (#581).</summary>
    public bool FootfallApproach { get; init; } = true;

    /// <summary>A body just mapped with the DSS: its estimated value and the unsold total (#527).</summary>
    public bool Mapping { get; init; } = true;

    /// <summary>A scanned body's notable traits, said on its scan.</summary>
    public bool NotableBodies { get; init; } = true;

    public bool NotableCollidingBinary { get; init; } = true;

    public bool NotableShepherdMoon { get; init; } = true;

    public bool NotableEccentricOrbit { get; init; } = true;

    public bool NotableFastRotator { get; init; } = true;

    public bool NotableWideRings { get; init; } = true;

    public bool NotablePremiumFsdInjection { get; init; } = true;

    public bool NotableLandableAtmosphere { get; init; }

    /// <summary>A planet worth at least <see cref="BodyValueThreshold"/> if mapped, said on its first scan.</summary>
    public bool BodyValue { get; init; } = true;

    /// <summary>The least value, in credits, a scanned planet is said at.</summary>
    public long BodyValueThreshold { get; init; } = 500_000;

    /// <summary>A landable body whose biology could reach <see cref="BiologyThreshold"/>, said on its scan.</summary>
    public bool Biology { get; init; } = true;

    /// <summary>A landable body's likely geological features missing from the codex for this region, said on its scan.</summary>
    public bool Geology { get; init; } = true;

    /// <summary>Every new codex entry, said as "Discovered X" when logged.</summary>
    public bool CodexDiscovered { get; init; } = true;

    /// <summary>A new organic codex entry the shipped Canonn table does not list for the region, said when logged.</summary>
    public bool RegionFirst { get; init; } = true;

    /// <summary>On arrival, the bodies Spansh has surveyed biology on that reach <see cref="BiologyThreshold"/>.</summary>
    public bool SurveyedBiology { get; init; } = true;

    /// <summary>On mapping a body with biology, the variants Canonn has earlier finds of there.</summary>
    public bool EarlierFinds { get; init; } = true;

    /// <summary>The least value, in credits, the two biology callouts say.</summary>
    public long BiologyThreshold { get; init; } = 10_000_000;

    /// <summary>
    /// Docked with a route plotted: what to buy here for the system at the end of it, with the filters saved in
    /// <see cref="TradeSettings"/>.
    /// </summary>
    public bool TradingMode { get; init; }

    /// <summary>The least free hold, in tonnes, that <see cref="TradingMode"/> speaks for, 1 to 50.</summary>
    public int TradingModeMinHold { get; init; } = 25;

    /// <summary>How often route progress is reported, in jumps. 0 silences the progress line.</summary>
    public int RouteEveryNJumps { get; init; } = 3;

    /// <summary>
    /// How long a hyperspace jump has to run before it is worth remarking on, measured from entering
    /// hyperspace rather than from the jump being initiated.
    /// </summary>
    public double LongJumpSeconds { get; init; } = 30;

    /// <summary>The Commander's home system.</summary>
    public string? HomeSystem { get; init; }

    /// <summary>
    /// In-character remarks about where the Commander is, said because nothing has happened rather than
    /// because something has (Phase 11, "Ambient Voice") — drawn as "In Ship chatter" since 2026-09-02,
    /// when the pair took the name of who is speaking rather than of the occasion.
    /// </summary>
    public bool Ambient { get; init; } = true;

    /// <summary>
    /// The shortest gap between two ambient remarks, in seconds. 0 silences them, which is the same as
    /// turning <see cref="Ambient"/> off and is offered because a Commander reaching for "less" will
    /// reach for this row rather than the switch.
    /// </summary>
    public int AmbientSeconds { get; init; } = 300;

    /// <summary>
    /// And the longest, asked for 2026-09-01 (#258): the gap between remarks varies inside the range
    /// rather than ticking like a clock, the same spread <see cref="NpcChatterMaxSeconds"/> already
    /// has.
    /// </summary>
    public int AmbientMaxSeconds { get; init; } = 600;

    /// <summary>The Narrator telling the Commander's story during a lull.</summary>
    public bool Narrator { get; init; } = true;

    /// <summary>The shortest gap between two narrations, in seconds. 0 silences them.</summary>
    public int NarratorSeconds { get; init; } = 1800;

    /// <summary>The longest gap between two narrations, in seconds.</summary>
    public int NarratorMaxSeconds { get; init; } = 3600;

    /// <summary>A stock story's primary cast reacting, once a play session, to something the Commander did.</summary>
    public bool CastReactions { get; init; } = true;

    /// <summary>The running session total after every sale of the Community Goal commodity (#296).</summary>
    public bool CommunityGoalSales { get; init; } = true;

    /// <summary>A warning when a joined community goal has eight hours or less left (#640).</summary>
    public bool CommunityGoalExpiry { get; init; } = true;

    /// <summary>The colonisation deadlines, squadron rule and haul size (#580).</summary>
    public bool Colonisation { get; init; } = true;

    /// <summary>A reminder once per session when it has run for <see cref="SessionLengthHours"/> (#641).</summary>
    public bool SessionLength { get; init; }

    /// <summary>The session length, in hours, that triggers <see cref="SessionLength"/>: 2, 3, 4 or 6.</summary>
    public int SessionLengthHours { get; init; } = 4;

    /// <summary>The hired pilot speaking when the fighter launches, docks, is lost or is rebuilt (#848).</summary>
    public bool Fighter { get; init; } = true;

    /// <summary>Where the granted pad is in a ring station, said after a docking grant (#574).</summary>
    public bool DockingPad { get; init; } = true;

    /// <summary>A station that is under attack, damaged, under repairs or abandoned, said on docking (#1060).</summary>
    public bool StationDamage { get; init; } = true;

    /// <summary>A warning, before the trip, when the station selected or named by a mission has no pad the ship fits.</summary>
    public bool PadTooSmall { get; init; } = true;

    /// <summary>A warning when the own carrier's tritium is under two full jumps (#834).</summary>
    public bool CarrierFuel { get; init; } = true;

    /// <summary>A line when a transferred ship arrives at the station it was sent to (#2031).</summary>
    public bool ShipTransfers { get; init; } = true;

    /// <summary>A line, once per Commander, that the Lynx Highliner has been free in Elite's store.</summary>
    public bool LynxHighliner { get; init; } = true;

    /// <summary>A warning when the own carrier's balance covers under four weeks of upkeep (#835).</summary>
    public bool CarrierUpkeep { get; init; } = true;

    /// <summary>The carrier captain mentioning the week's payroll on the first docking after the tick (#1184).</summary>
    public bool CarrierPayroll { get; init; } = true;

    /// <summary>Missions handed in at the station docked at or left, and their expiry warnings (#662).</summary>
    public bool Missions { get; init; } = true;

    /// <summary>Journal-triggered reminders, spoken once when their moment comes.</summary>
    public bool Reminders { get; init; } = true;

    /// <summary>A remark on the subject the core aboard pays attention to (#611). Choosing a core never changes it.</summary>
    public bool Domain { get; init; } = true;

    /// <summary>A remark when a notable ship hails nearby, once per kind per session (#1444).</summary>
    public bool NotableShips { get; init; } = true;

    /// <summary>The day the Elite week turns, UTC (#332).</summary>
    public DayOfWeek WeekBoundaryDay { get; init; } = DayOfWeek.Thursday;

    /// <summary>The hour, UTC, that day turns at.</summary>
    public int WeekBoundaryHourUtc { get; init; } = 7;

    /// <summary>
    /// Invented background chatter (#244), drawn as "NPC chatter": made-up exchanges between people who
    /// do not exist — passers-by, the dock, the occasional one-way hail.
    /// </summary>
    public bool NpcChatter { get; init; } = true;

    /// <summary>The shortest gap between two exchanges, in seconds. 0 silences them.</summary>
    public int NpcChatterSeconds { get; init; } = 300;

    /// <summary>
    /// And the longest, asked for 2026-08-31: the gap between exchanges varies inside the range rather
    /// than ticking like a clock, because a fixed cadence is the one thing overheard traffic must not
    /// have.
    /// </summary>
    public int NpcChatterMaxSeconds { get; init; } = 600;

    /// <summary>The people of a settlement the Commander is on foot at, heard reacting to what just happened.</summary>
    public bool Scenes { get; init; } = true;

    /// <summary>What this row held when it was in minutes.</summary>
    public int? AmbientMinutes { get; init; }

    /// <summary>What to say on arriving in a system d47 knows something about (Phase 23).</summary>
    public Callouts.LoreRemarks Lore { get; init; } = Callouts.LoreRemarks.Lookup;

    /// <summary>How long a system stays quiet after being remarked on (#101).</summary>
    public int LoreCooldownDays { get; init; } = 7;

    /// <summary>
    /// One line at the start of a session, picking up where the Commander left off (Phase 31, "Picking
    /// up where you left off").
    /// </summary>
    public bool Continuity { get; init; } = true;

    /// <summary>One line after the opening line, recapping the last complete session.</summary>
    public bool Recap { get; init; } = true;

    /// <summary>A beat of the Commander's adventure, said when it is reached (Phase 47).</summary>
    public bool Adventure { get; init; } = true;

    /// <summary>A reminder after a turning beat that the Backstory may no longer fit the story.</summary>
    public bool BackstoryNudge { get; init; } = true;
}

public sealed record LlmSettings
{
    /// <inheritdoc cref="D47Settings.Extra"/>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; init; }

    /// <summary>
    /// Which provider to use. "none" is a real, supported choice — every input path stays answerable
    /// through the model-free keyword router (Phase 3).
    /// </summary>
    public string Provider { get; init; } = "anthropic";

    /// <summary>Null uses the provider's own default rather than pinning a model here.</summary>
    public string? Model { get; init; }

    /// <summary>Null uses the provider's published endpoint.</summary>
    public string? Endpoint { get; init; }

    /// <summary>False is "plain answers, no persona".</summary>
    public bool PersonalityEnabled { get; init; } = true;

    /// <summary>
    /// The chance, 0-100, that a flavour line is put to the model rather than spoken as written.
    /// Clamped where it is read; ambient remarks ignore it and are always reworded (#214).
    /// </summary>
    public int RewordPercent { get; init; } = 75;

    /// <summary>The Commander's story, in their own words, kept between sessions.</summary>
    public string? AboutMe { get; init; }

    /// <summary>
    /// The Commander's character sheet — name, origin, age, accent: the few lines that are true of them
    /// in any sentence (Phase 43).
    /// </summary>
    public string? CharacterSheet { get; init; }

    /// <summary>The situation the Commander is in now, in their own words, kept until they clear it.</summary>
    public string? Scenario { get; init; }

    /// <summary>Who knows about <see cref="Scenario"/>.</summary>
    public Conversation.ScenarioAudience ScenarioAudience { get; init; }

    /// <summary>
    /// Whether the model may search the web when it decides a question needs current information.
    /// </summary>
    public bool WebSearch { get; init; }

    /// <summary>Whether the model may take a picture of the screen when the Commander asks about it.</summary>
    public bool LookAtScreen { get; init; }

    /// <summary>
    /// Which model answers the calls the Commander is not waiting on — ambient remarks, the opening
    /// brief, the gap reaction, the two lore lookups, and casting a voice (Phase 54).
    /// </summary>
    public string? BackgroundModel { get; init; }

    /// <summary>Which model answers conversations that reason across game data, such as talking through a ship's build.</summary>
    public string? HighModel { get; init; }

    /// <summary>
    /// The least effort any conversation turn may run at, or null for the router's own answer (Phase
    /// 54).
    /// </summary>
    public Conversation.ThinkingEffort? EffortFloor { get; init; }

    /// <summary>
    /// The most effort any conversation turn may run at, or null for the router's own answer (Phase
    /// 54).
    /// </summary>
    public Conversation.ThinkingEffort? EffortCeiling { get; init; }
}

/// <summary>Everything audible.</summary>
public sealed record SpeechSettings
{
    /// <inheritdoc cref="D47Settings.Extra"/>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; init; }

    /// <summary>
    /// Which voice provider, or "none". "none" is a real, supported choice: d47 stays fully usable in
    /// text with cues still audible, which is what keeps local-only operation reachable rather than
    /// theoretical (Phase 4).
    /// </summary>
    public string Provider { get; init; } = "edge";

    /// <summary>
    /// Which provider speaks for each of the other five slots, keyed by <see
    /// cref="Audio.VoiceGroupInfo.Id"/> (Phase 57).
    /// </summary>
    public IReadOnlyDictionary<string, string>? GroupProviders { get; init; }

    /// <summary>Null means the provider's own default voice rather than pinning one here.</summary>
    public string? Voice { get; init; }

    /// <summary>
    /// Which provider the stored voices were chosen from — this one's, the two named roles', and every
    /// persona pairing.
    /// </summary>
    public string? VoicesProvider { get; init; }

    /// <summary>
    /// The same fact for the carrier's two voices, which since Phase 57 can be on a different provider
    /// from the ship's.
    /// </summary>
    public string? CarrierVoicesProvider { get; init; }

    /// <summary>1.0 is the voice's natural pace.</summary>
    public double Rate { get; init; } = 1.0;

    /// <summary>Which of Kokoro's eight published ONNX builds the local voice runs on (#139).</summary>
    public string? LocalVoiceBuild { get; init; }

    /// <summary>
    /// Speaking rate per provider, keyed by provider id, overriding <see cref="Rate"/> where present
    /// (Phase 11: "Differences between providers, such as speed, is maintained on a per-provider
    /// basis").
    /// </summary>
    public IReadOnlyDictionary<string, double> ProviderRates { get; init; } =
        new Dictionary<string, double>();

    /// <summary>Which ElevenLabs model speaks, or null for the default (#291).</summary>
    public string? ElevenLabsModel { get; init; }

    /// <summary>
    /// The voices chosen while each other provider was selected, keyed by provider id (Phase 19,
    /// "Remember which voice you chose for each provider").
    /// </summary>
    public IReadOnlyDictionary<string, VoiceChoices> ProviderVoices { get; init; } =
        new Dictionary<string, VoiceChoices>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// What a thousand characters costs, in US dollars, per provider (Phase 19, "What the voices cost,
    /// beside what the model costs").
    /// </summary>
    public IReadOnlyDictionary<string, double> CharacterPrices { get; init; } =
        new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The same thing per minute of audio, for a provider whose bill is a function of that rather than
    /// of the characters handed over (#63).
    /// </summary>
    public IReadOnlyDictionary<string, double> MinutePrices { get; init; } =
        new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The voice a fleet carrier answers in, or null for the ship AI's (Phase 11, "Carrier Captain").
    /// </summary>
    public string? CarrierCaptainVoice { get; init; }

    /// <summary>And its tower, separately, because they are two people.</summary>
    public string? TowerVoice { get; init; }

    /// <summary>The Narrator's voice, from the ship's provider, or null for the first that is not the ship's.</summary>
    public string? NarratorVoice { get; init; }

    /// <summary>The campaign Liaison's voice, from the NPC voices, or null for one picked by the faction's name.</summary>
    public string? LiaisonVoice { get; init; }

    /// <summary>
    /// The Commander's own name for the carrier captain, spoken in place of "Captain" alone. Empty
    /// leaves the line as it reads today (#305).
    /// </summary>
    public string? CarrierCaptainName { get; init; }

    /// <summary>And for the tower, spoken in place of "Tower Control".</summary>
    public string? TowerName { get; init; }

    /// <summary>
    /// Whether in-game messages are spoken aloud, re-voiced (Phase 11, "Speak incoming messages in
    /// another voice").
    /// </summary>
    public bool SpeakIncomingMessages { get; init; }

    /// <summary>Whether the Narrator takes replies on the STORY channel and may address the Commander in them.</summary>
    public bool NarratorFourthWall { get; init; }

    /// <summary>The chance, 0-100, that an accented NPC line is written to suit its accent. Clamped where it is read.</summary>
    public int AccentPercent { get; init; } = 50;

    /// <summary>Whether NPC chatter is included when messages are spoken.</summary>
    public bool SpeakNpcMessages { get; init; }

    /// <summary>Whether system chat (<c>starsystem</c>) is spoken (#299).</summary>
    public bool SpeakSystemChat { get; init; } = true;

    /// <summary>Whether local chat (<c>local</c>) is spoken (#299).</summary>
    public bool SpeakLocalChat { get; init; } = true;

    /// <summary>Whether wing chat (<c>wing</c>) is spoken (#299).</summary>
    public bool SpeakWingChat { get; init; } = true;

    /// <summary>
    /// Whether squadron chat is spoken (#299), covering both <c>squadron</c> and <c>squadleaders</c> —
    /// a Commander does not know Elite writes those as two channels, so there is one switch rather than
    /// two.
    /// </summary>
    public bool SpeakSquadronChat { get; init; } = true;

    /// <summary>Whether a direct message (<c>player</c>) is spoken (#299).</summary>
    public bool SpeakDirectMessages { get; init; } = true;

    /// <summary>The output device id, or null for the system default.</summary>
    public string? OutputDevice { get; init; }

    /// <summary>The loop-state cues (Phase 5, #20).</summary>
    public bool CuesEnabled { get; init; } = true;

    /// <summary>The bed under a working turn (#18).</summary>
    public bool ThinkingBedEnabled { get; init; } = true;

    /// <summary>The loop while a page waits on a search.</summary>
    public bool WaitingBedEnabled { get; init; } = true;

    /// <summary>The Guardian voice effects, global to every core rather than per persona (#225).</summary>
    public GuardianVoiceSettings GuardianVoice { get; init; } = new();

    /// <summary>Whether the stock COVAS core speaks through its short room reverb.</summary>
    public bool CovasReverb { get; init; } = true;

    /// <summary>Cancel (Phase 5 as "Shut up"; widened by #221).</summary>
    public string? ShutUpHotkey { get; init; } = "Ctrl+Alt+X";

    /// <summary>
    /// The same act on a stick button (#221), beside the key rather than instead of it — the
    /// arrangement push-to-talk already has, for the reason it has it: a Commander who bound both said
    /// two things rather than replaced one.
    /// </summary>
    public string? CancelButton { get; init; }

    /// <summary>How many times a failing turn is tried in total. 1 disables retrying.</summary>
    public int RetryAttempts { get; init; } = 3;

    public double RetryWaitSeconds { get; init; } = 2;

    /// <summary>"sequential" or "logarithmic" (Phase 5).</summary>
    public string RetryBackoff { get; init; } = "sequential";

    /// <summary>How long an attempt may go with nothing from the model before it counts as failed.</summary>
    public double TurnTimeoutSeconds { get; init; } = 45;
}

/// <summary>Which Guardian voice effects run on the ship AI's voice, in what order and how strongly.</summary>
public sealed record GuardianVoiceSettings
{
    /// <inheritdoc cref="D47Settings.Extra"/>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; init; }

    /// <summary>
    /// Every effect in chain order. Read through <see cref="Audio.GuardianVoice.Effects"/>, which normalises
    /// it; null means every effect off, in the default order, at its default level.
    /// </summary>
    public IReadOnlyList<GuardianVoiceEffect>? Effects { get; init; }

    /// <summary>The Commander's own presets, in creation order (#237).</summary>
    public IReadOnlyList<GuardianVoicePreset>? SavedPresets { get; init; }

    /// <summary>
    /// The name of the saved preset last loaded, saved or renamed — valid only while that preset still
    /// exists (#237).
    /// </summary>
    public string? Basis { get; init; }
}

/// <summary>One of the Commander's own Guardian voice presets: a name and the chain it saves (#237).</summary>
public sealed record GuardianVoicePreset
{
    /// <inheritdoc cref="D47Settings.Extra"/>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; init; }

    public string Name { get; init; } = "";

    /// <summary>Every effect, ticked or not, in chain order — read through <see cref="Audio.GuardianVoice.Effects"/>.</summary>
    public IReadOnlyList<GuardianVoiceEffect> Effects { get; init; } = [];
}

/// <summary>One effect's place in the Guardian voice chain.</summary>
public sealed record GuardianVoiceEffect
{
    /// <inheritdoc cref="D47Settings.Extra"/>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; init; }

    /// <summary>An <see cref="Audio.GuardianEffect.Id"/>.</summary>
    public string Id { get; init; } = "";

    public bool Ticked { get; init; }

    /// <summary>1 to 20.</summary>
    public int Level { get; init; }
}

public sealed record LoggingSettings
{
    /// <inheritdoc cref="D47Settings.Extra"/>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; init; }

    /// <summary>Applies to any subsystem with no explicit entry below.</summary>
    public LogLevel Default { get; init; } = LogLevel.Information;

    /// <summary>Per-subsystem overrides, keyed by <see cref="Diagnostics.Subsystems"/> name.</summary>
    public IReadOnlyDictionary<string, LogLevel> Subsystems { get; init; } =
        new Dictionary<string, LogLevel>();
}

public sealed record UiSettings
{
    /// <inheritdoc cref="D47Settings.Extra"/>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; init; }

    /// <summary>A theme id from the shipped set.</summary>
    public string Theme { get; init; } = "elite";

    /// <summary>
    /// Whether the settings page shows every row, or only the ones most Commanders change (#60).
    /// </summary>
    public bool ShowEverySetting { get; init; }

    /// <summary>How large the panel is drawn, as a percentage (Phase 9, "Zoom the desktop window").</summary>
    public int ZoomPercent { get; init; } = Interface.ZoomLadder.Default;

    /// <summary>The mini panel on a monitor, for a Commander with no headset (Phase 48).</summary>
    public OverlaySettings Overlay { get; init; } = new();

    /// <summary>
    /// Whether d47 fetches the large hull art — the 4K picture Ship Details shows and the turntable a
    /// card plays (#289).
    /// </summary>
    public bool HullArt { get; init; } = true;

    /// <summary>Whether d47 downloads the music library into <c>data\music-pack</c> and plays it.</summary>
    public bool MusicLibrary { get; init; }

    /// <summary>Whether the hull viewer draws through OpenGL rather than on the CPU.</summary>
    public bool HullGpu { get; init; }

    /// <summary>Whether d47 fetches stock codex pictures from a GitHub release.</summary>
    public bool CodexPictures { get; init; } = true;

    /// <summary>Whether every Commander's own codex pictures are one pool.</summary>
    public bool ShareCodexPictures { get; init; }

    /// <summary>Whether a new codex entry opens its page on every panel surface.</summary>
    public bool OpenNewCodexEntries { get; init; } = true;

    /// <summary>Whether d47 fetches the avatar clips of the core aboard.</summary>
    public bool AvatarClips { get; init; } = true;

    /// <summary>Whether d47 downloads stock stories and their cast pictures from a GitHub release.</summary>
    public bool StoryDownloads { get; init; } = true;

    /// <summary>Whether d47 fetches stock stories' average ratings and sends the Commander's own stars.</summary>
    public bool StoryRatings { get; init; } = true;

    /// <summary>Whether In Ship leaves out relayed comms traffic.</summary>
    public bool HideComms { get; init; }

    /// <summary>Whether In Ship leaves out chatter d47 invented.</summary>
    public bool HideInventedChatter { get; init; }

    /// <summary>Where the panel's tabs are drawn, on both the window and the headset: "top" or "left".</summary>
    public string Tabs { get; init; } = Capabilities.Builtin.InterfaceCapability.TabsTop;
}

/// <summary>
/// The flat mini panel: a chromeless, click-through, topmost strip pinned over the game (Phase 48).
/// </summary>
public sealed record OverlaySettings
{
    /// <inheritdoc cref="D47Settings.Extra"/>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; init; }

    /// <summary>Off by default.</summary>
    public bool Enabled { get; init; }

    /// <summary>How large the strip is drawn, on <see cref="Interface.ZoomLadder"/>'s rungs.</summary>
    public int ScalePercent { get; init; } = Interface.ZoomLadder.Default;

    /// <summary>How solid it is.</summary>
    public double Opacity { get; init; } = 0.9;
}

/// <summary>Bound gestures, stored as the display form the binding UI produces ("Ctrl+Shift+S").</summary>
public sealed record HotkeySettings
{
    /// <inheritdoc cref="D47Settings.Extra"/>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; init; }

    /// <summary>Ctrl+comma, which is what VS Code, Chrome, Slack and Discord all use for settings.</summary>
    public string? OpenSettings { get; init; } = "Ctrl+OemComma";

    public string? FocusAsk { get; init; } = "Ctrl+L";

    public string? Find { get; init; } = "Ctrl+Shift+F";

    /// <summary>Shows and hides the flat mini panel (Phase 48).</summary>
    public string? ShowOverlay { get; init; } = "Ctrl+Alt+O";

    /// <summary>
    /// Puts the flat mini panel into place mode, where it briefly takes clicks so it can be dragged,
    /// and gives them back the moment it is done (Phase 48).
    /// </summary>
    public string? MoveOverlay { get; init; } = "Ctrl+Alt+M";

    /// <summary>Steps the headset panel's scale up one rung (#189).</summary>
    public string? ZoomHeadsetIn { get; init; } = "Ctrl+Alt+OemPlus";

    /// <summary>Steps the headset panel's scale down one rung (#189).</summary>
    public string? ZoomHeadsetOut { get; init; } = "Ctrl+Alt+OemMinus";

    /// <summary>Puts the headset panel's scale back to 100% (#189).</summary>
    public string? ResetHeadsetZoom { get; init; } = "Ctrl+Alt+D0";

    /// <summary>Enters or leaves resize mode in the headset (#189).</summary>
    public string? ResizeHeadsetPanel { get; init; } = "Ctrl+Alt+S";

    /// <summary>The stick button for <see cref="OpenSettings"/>, or null.</summary>
    public string? OpenSettingsButton { get; init; }

    /// <summary>The stick button for <see cref="FocusAsk"/>, or null.</summary>
    public string? FocusAskButton { get; init; }

    /// <summary>The stick button for <see cref="Find"/>, or null.</summary>
    public string? FindButton { get; init; }

    /// <summary>The stick button for <see cref="ShowOverlay"/>, or null.</summary>
    public string? ShowOverlayButton { get; init; }

    /// <summary>The stick button for <see cref="MoveOverlay"/>, or null.</summary>
    public string? MoveOverlayButton { get; init; }

    /// <summary>The stick button for <see cref="ZoomHeadsetIn"/>, or null.</summary>
    public string? ZoomHeadsetInButton { get; init; }

    /// <summary>The stick button for <see cref="ZoomHeadsetOut"/>, or null.</summary>
    public string? ZoomHeadsetOutButton { get; init; }

    /// <summary>The stick button for <see cref="ResetHeadsetZoom"/>, or null.</summary>
    public string? ResetHeadsetZoomButton { get; init; }

    /// <summary>The stick button for <see cref="ResizeHeadsetPanel"/>, or null.</summary>
    public string? ResizeHeadsetPanelButton { get; init; }

    /// <summary>Thumbs down the playing music track: recycles an own track, queues a library track with a Music publish token.</summary>
    public string? ThumbsDownMusic { get; init; }

    /// <summary>The stick button for <see cref="ThumbsDownMusic"/>, or null.</summary>
    public string? ThumbsDownMusicButton { get; init; }

    /// <summary>Opens and closes the audio player.</summary>
    public string? AudioPlayer { get; init; } = "Ctrl+Shift+P";

    /// <summary>The stick button for <see cref="AudioPlayer"/>, or null.</summary>
    public string? AudioPlayerButton { get; init; }

    public string? CommsChannelUp { get; init; }

    public string? CommsChannelDown { get; init; }

    public string? CommsSubChannelUp { get; init; }

    public string? CommsSubChannelDown { get; init; }

    /// <summary>The stick button for <see cref="CommsChannelUp"/>, or null.</summary>
    public string? CommsChannelUpButton { get; init; }

    /// <summary>The stick button for <see cref="CommsChannelDown"/>, or null.</summary>
    public string? CommsChannelDownButton { get; init; }

    /// <summary>The stick button for <see cref="CommsSubChannelUp"/>, or null.</summary>
    public string? CommsSubChannelUpButton { get; init; }

    /// <summary>The stick button for <see cref="CommsSubChannelDown"/>, or null.</summary>
    public string? CommsSubChannelDownButton { get; init; }
}

public sealed record UpdateSettings
{
    /// <inheritdoc cref="D47Settings.Extra"/>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; init; }

    /// <summary>The startup check contacts GitHub, so it is egress and is disclosed as such.</summary>
    public bool CheckOnStartup { get; init; } = true;
}

public sealed record ModelSettings
{
    /// <inheritdoc cref="D47Settings.Extra"/>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; init; }

    /// <summary>Whether the published model catalog is fetched from GitHub, which is disclosed as egress.</summary>
    public bool RefreshCatalog { get; init; } = true;
}

/// <summary>Where donations go (#175).</summary>
public sealed record DonationSettings
{
    /// <inheritdoc cref="D47Settings.Extra"/>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; init; }

    /// <summary>
    /// Where a donation is posted: Directive 47's own store, baked into the build (2026-08-31, on the
    /// Commander's instruction).
    /// </summary>
    public const string Address = "https://d47-donations.dseelinger.workers.dev";
}

/// <summary>Whether d47 counts how often each tool is used and sends the counts once a day.</summary>
public sealed record UsageSettings
{
    /// <inheritdoc cref="D47Settings.Extra"/>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; init; }

    public bool Counts { get; init; } = true;
}

/// <summary>Which episode of a show follows one that played to its end.</summary>
public enum PodcastOrder
{
    OldestFirst,
    NewestFirst,
}

/// <summary>The order a show's episodes are listed and played in, and whether it carries on to the next by itself.</summary>
public sealed record PodcastShowPlay
{
    /// <inheritdoc cref="D47Settings.Extra"/>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; init; }

    /// <summary>The feed's address, as <see cref="Uri.AbsoluteUri"/> gives it.</summary>
    public string Feed { get; init; } = string.Empty;

    /// <summary>Autoplay.</summary>
    public bool Continuous { get; init; }

    public PodcastOrder Order { get; init; } = PodcastOrder.NewestFirst;
}

/// <summary>The podcast feeds the Commander added, as RSS feed URLs, and how each show carries on.</summary>
public sealed record PodcastSettings
{
    /// <inheritdoc cref="D47Settings.Extra"/>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; init; }

    public IReadOnlyList<string> Feeds { get; init; } = [];

    /// <summary>Autoplay and order per feed; a feed with no entry, or one not in <see cref="Feeds"/>, is off and newest first.</summary>
    public IReadOnlyList<PodcastShowPlay> Shows { get; init; } = [];

    /// <summary>How <paramref name="feed"/> carries on: off and newest first unless it is added and has an entry.</summary>
    public PodcastShowPlay PlayFor(Uri feed)
    {
        ArgumentNullException.ThrowIfNull(feed);

        var plain = new PodcastShowPlay { Feed = feed.AbsoluteUri };

        if (!FeedUris().Any(added => string.Equals(added.AbsoluteUri, feed.AbsoluteUri, StringComparison.Ordinal)))
        {
            return plain;
        }

        return (Shows ?? []).FirstOrDefault(entry => string.Equals(entry?.Feed, feed.AbsoluteUri, StringComparison.Ordinal)) ?? plain;
    }

    /// <summary>These settings with the feed's autoplay and order changed where given; the same instance when the feed is not added.</summary>
    public PodcastSettings WithPlay(Uri feed, bool? continuous = null, PodcastOrder? order = null)
    {
        ArgumentNullException.ThrowIfNull(feed);

        if (!FeedUris().Any(added => string.Equals(added.AbsoluteUri, feed.AbsoluteUri, StringComparison.Ordinal)))
        {
            return this;
        }

        var current = PlayFor(feed);
        var changed = current with { Continuous = continuous ?? current.Continuous, Order = order ?? current.Order };

        return this with { Shows = [.. WithoutShow(Shows, feed.AbsoluteUri), changed] };
    }

    /// <summary>The entries for feeds in <paramref name="feeds"/>, once each.</summary>
    internal static IReadOnlyList<PodcastShowPlay> KeepFor(IReadOnlyList<PodcastShowPlay>? shows, IEnumerable<string> feeds)
    {
        var kept = feeds.ToHashSet(StringComparer.Ordinal);

        return [.. (shows ?? []).Where(entry => entry is not null && kept.Contains(entry.Feed)).DistinctBy(entry => entry.Feed, StringComparer.Ordinal)];
    }

    private static IEnumerable<PodcastShowPlay> WithoutShow(IReadOnlyList<PodcastShowPlay>? shows, string feed) =>
        (shows ?? []).Where(entry => entry is not null && !string.Equals(entry.Feed, feed, StringComparison.Ordinal));

    /// <summary>The feeds that are absolute http or https URLs, once each, in the order added.</summary>
    public IReadOnlyList<Uri> FeedUris() =>
        [.. (Feeds ?? [])
            .Select(feed => Uri.TryCreate(feed?.Trim(), UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" ? uri : null)
            .OfType<Uri>()
            .DistinctBy(uri => uri.AbsoluteUri, StringComparer.Ordinal)];

    /// <summary>These settings with <paramref name="feed"/> added at the end; the same instance when it is already added or not http or https.</summary>
    public PodcastSettings WithFeed(Uri feed)
    {
        ArgumentNullException.ThrowIfNull(feed);

        if (!feed.IsAbsoluteUri || feed.Scheme is not ("http" or "https")
            || FeedUris().Any(added => string.Equals(added.AbsoluteUri, feed.AbsoluteUri, StringComparison.Ordinal)))
        {
            return this;
        }

        return this with { Feeds = [.. Feeds ?? [], feed.AbsoluteUri], Shows = [.. WithoutShow(Shows, feed.AbsoluteUri)] };
    }

    /// <summary>These settings without <paramref name="feed"/>; the same instance when it is not added.</summary>
    public PodcastSettings WithoutFeed(Uri feed)
    {
        ArgumentNullException.ThrowIfNull(feed);

        var kept = (Feeds ?? [])
            .Where(entry => !(Uri.TryCreate(entry?.Trim(), UriKind.Absolute, out var uri)
                              && string.Equals(uri.AbsoluteUri, feed.AbsoluteUri, StringComparison.Ordinal)))
            .ToList();

        return kept.Count == (Feeds ?? []).Count ? this : this with { Feeds = kept, Shows = [.. WithoutShow(Shows, feed.AbsoluteUri)] };
    }
}

/// <summary>The video catalogue's sources, set from the catalogue page, and how a playing video yields.</summary>
public sealed record WatchSettings
{
    /// <inheritdoc cref="D47Settings.Extra"/>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; init; }

    /// <summary>The ids in <see cref="Viewing.VideoSources"/> the catalogue searches.</summary>
    public IReadOnlyList<string> Sources { get; init; } = Viewing.VideoSources.All;

    /// <summary>Whether holding push-to-talk pauses the video until D47 has answered.</summary>
    public bool PauseForPushToTalk { get; init; } = true;

    /// <summary>The known sources ticked, once each, in <see cref="Viewing.VideoSources.All"/>'s order; every source when none is ticked.</summary>
    public IReadOnlyList<string> SearchedSources()
    {
        IReadOnlyList<string> ticked = [.. Viewing.VideoSources.All.Where(source => (Sources ?? []).Contains(source, StringComparer.Ordinal))];

        return ticked.Count == 0 ? Viewing.VideoSources.All : ticked;
    }
}

/// <summary>The voice books are read with: Kokoro, Chatterbox or Edge Neural; no paid provider reads a book.</summary>
public sealed record BookSettings
{
    /// <inheritdoc cref="D47Settings.Extra"/>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; init; }

    /// <summary><c>edge</c>, <c>kokoro</c> or <c>chatterbox</c>.</summary>
    public string Provider { get; init; } = "edge";

    /// <summary>The voice id, or null for the provider's default voice.</summary>
    public string? Voice { get; init; }
}

/// <summary>Where usage counts are sent.</summary>
public static class UsageCountSettings
{
    public const string Address = "https://d47-usage.dseelinger.workers.dev";
}

/// <summary>Where story ratings are fetched and votes sent.</summary>
public static class StoryRatingSettings
{
    public const string Address = "https://d47-ratings.dseelinger.workers.dev";
}

/// <summary>Whether this install signs in to the web app and keeps a snapshot there.</summary>
public sealed record WebAppSettings
{
    /// <summary>Where the web app is: sign-in, upload and delete.</summary>
    public const string Address = "https://d47-web.dseelinger.workers.dev";

    /// <inheritdoc cref="D47Settings.Extra"/>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; init; }

    public bool Enabled { get; init; }
}

/// <summary>How long without activity from the Commander counts as away.</summary>
public sealed record PresenceSettings
{
    /// <summary>The most <see cref="AwayMinutes"/> can be.</summary>
    public const int MostAwayMinutes = 240;

    /// <inheritdoc cref="D47Settings.Extra"/>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; init; }

    /// <summary>Whole minutes; 0 is never away.</summary>
    public int AwayMinutes { get; init; } = 5;
}

/// <summary>A provider and voice chosen for one story character, with the names the egress disclosure gives it.</summary>
public sealed record StoryVoiceChoice(string Provider, string Voice)
{
    /// <inheritdoc cref="D47Settings.Extra"/>
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; init; }

    /// <summary>The story's title.</summary>
    public string? Story { get; init; }

    /// <summary>The character's name.</summary>
    public string? Character { get; init; }

    /// <summary>What the provider calls the voice, for a provider whose voice ids mean nothing to a person.</summary>
    public string? VoiceName { get; init; }
}
