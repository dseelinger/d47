using D47.Core.Audio;
using D47.Core.Callouts;
using D47.Core.Catalog;
using D47.Core.Configuration;
using D47.Core.Conversation;
using D47.Core.Journal;
using D47.Core.Lore;
using D47.Core.Persona;
using D47.Core.Ships;
using D47.Core.Ticking;
using D47.Core.Utilities;
using Microsoft.Extensions.Logging;

namespace D47.App.Voice;

/// <summary>Writes, with the model, the lines d47 says unasked: rewordings, invented chatter and story lines.</summary>
internal sealed class LineWriter
{
    private readonly ILogger _logger;
    private readonly Rewording _rewording;

    private SettingsService Settings { get; }

    private PersonaHost Personas { get; }

    private GameStateStore GameState { get; }

    private TurnLoop Turns { get; }

    private SpendTracker Spend { get; }

    private D47.Core.Stories.StoryDirector Stories { get; }

    private D47.Core.Adventures.AdventureBook Adventures { get; }

    private Func<D47.Core.Knowledge.IGalaxyService?> Galaxy { get; }

    private NearbyFight Fight { get; }

    private SceneTracker Scenes { get; }

    internal Func<GameStatus> LiveStatus { get; }

    private Func<VoiceGroup, bool> DirectableIn { get; }

    private Func<string, ITtsProvider?> CastClient { get; }

    private Func<Announcement, VoiceCast> CastFor { get; }

    private Func<bool> CanSearch { get; }

    private Func<D47.Core.Stories.StorySpeakerShown?, string?> PictureOf { get; }

    private D47.Core.Stories.StoryReactionCallout Reactions { get; }

    private ChatterMemory Chatter { get; }

    internal LineWriter(
        SettingsService settings,
        PersonaHost personas,
        GameStateStore gameState,
        TurnLoop turns,
        SpendTracker spend,
        ILogger logger,
        D47.Core.Stories.StoryDirector stories,
        D47.Core.Adventures.AdventureBook adventures,
        Func<D47.Core.Knowledge.IGalaxyService?> galaxy,
        NearbyFight fight,
        SceneTracker scenes,
        Func<GameStatus> liveStatus,
        Func<VoiceGroup, bool> directableIn,
        Func<string, ITtsProvider?> castClient,
        Func<Announcement, VoiceCast> castFor,
        Func<bool> canSearch,
        Func<D47.Core.Stories.StorySpeakerShown?, string?> pictureOf,
        D47.Core.Stories.StoryReactionCallout reactions,
        ChatterMemory chatter)
    {
        Settings = settings;
        Personas = personas;
        GameState = gameState;
        Turns = turns;
        Spend = spend;
        _logger = logger;
        Stories = stories;
        Adventures = adventures;
        Galaxy = galaxy;
        Fight = fight;
        Scenes = scenes;
        LiveStatus = liveStatus;
        DirectableIn = directableIn;
        CastClient = castClient;
        CastFor = castFor;
        CanSearch = canSearch;
        PictureOf = pictureOf;
        Reactions = reactions;
        Chatter = chatter;
        _rewording = new Rewording(new RewordChance(), logger);
    }

    /// <summary>Whether the next carrier exchange may make his owning it the subject (#88).</summary>
    private readonly NpcChatterOwnershipSpotlight _carrierSpotlight = new();

    /// <summary>Decides, line by line, which model-written lines get humor.</summary>
    private readonly HumorRoll _humor = new();

    /// <summary>The delivery notes each speaker used lately.</summary>
    private readonly RecentDelivery _delivery = new();

    /// <summary>The voice a line is heard as: the ship's AI by persona, a cast member by id, anyone else by role.</summary>
    private string SpeakerOf(VoiceRole role, string? cast = null) =>
        cast is { Length: > 0 } ? $"cast:{cast}"
        : role == VoiceRole.ShipAi ? $"persona:{Personas.Current.Id}"
        : $"role:{role}";

    private string? Noted(string speaker, bool directed) => directed ? _delivery.Describe(speaker) : null;

    private string? Remember(string speaker, bool directed, string? line)
    {
        if (directed && line is not null)
        {
            _delivery.Record(speaker, line);
        }

        return line;
    }

    /// <summary>Decides, line by line, which accented NPC lines are written to suit the accent.</summary>
    private readonly AccentRoll _accent = new();

    /// <summary>The humor instruction for one line from a group, or null on a miss.</summary>
    internal string? HumorFor(HumorGroup group, bool canBeDirected) =>
        _humor.ForLine(Humor.DialFor(Settings.Current.Persona, group, Personas.Current.Stock), canBeDirected);

    /// <summary>
    /// The same announcement, said in character, when there is a model to ask and it is one of the
    /// lines the checklist wants varied (Phase 11: "with varied LLM arrival and departure responses").
    /// </summary>
    internal Task<Announcement?> VaryAsync(Announcement announcement)
    {
        return _rewording.VaryAsync(
            announcement,
            hasModel: Turns.Provider is not null,
            Settings.Current.Llm.PersonalityEnabled,
            Settings.Current.Llm.RewordPercent,
            () => ShipFacts.Of(GameState.Active),
            GameState.Active?.Identity.Name,
            (brief, ask, token) =>
            {
                // Against the slot this line will be spoken in, not the ship's.
                var directed = DirectableIn(VoiceGroups.Of(announcement.Voice, announcement.CommsChannel));
                var speaker = SpeakerOf(announcement.Voice, announcement.Cast);

                return RememberingAsync(speaker, directed, FlavourTurn.AskForAsync(
                    Turns.Provider,
                    Turns.BackgroundModel,
                    brief.NeedsPersona
                        ? Personas.RenderBlock(personalityEnabled: true)
                        : SpeakerAccent.Join(
                            brief.Speaker,
                            SpeakerAccent.For(CastFor(announcement), announcement, _accent, Settings.Current.Speech.AccentPercent)),
                    StoryFor(brief, announcement.Voice),
                    ask,
                    brief.NeedsGameState ? Turns.LiveGameState?.Invoke() : null,
                    Spend,
                    PriceTable.Default,
                    _logger,
                    purpose: SpendPurposes.RewordedCallout,
                    token,
                    canBeDirected: directed,
                    humor: FlavourBriefs.HumorGroupOf(announcement, brief) is { } group
                        ? HumorFor(group, directed)
                        : null,
                    scenario: ScenarioFor(brief, announcement.Voice),
                    hiddenStory: brief.NeedsPersona ? HiddenStory(VoiceRole.ShipAi)
                        : announcement.Voice == VoiceRole.Narrator ? HiddenStory(VoiceRole.Narrator)
                        : null,
                    maxOutputTokens: Rewording.IsNarration(announcement) ? FlavourTurn.ComposedCeiling : null,
                    thinking: Rewording.IsNarration(announcement),
                    recentDelivery: Noted(speaker, directed)));
            },
            stockCoreAboard: () => Personas.Current.Stock,
            fight: () => GameState.Active is { } active
                ? CarrierFight.Describe(Fight.Snapshot, active.Location.StarSystem, active.Carrier, D47.Core.SystemWallClock.Instance.UtcNow)
                : null,
            location: () => GameState.Active?.Location);
    }

    /// <summary>How long a stock of ship control acknowledgements may spend being written.</summary>
    private static readonly TimeSpan AcknowledgementsBudget = TimeSpan.FromSeconds(30);

    /// <summary>The core whose model may write ship control acknowledgements, or null when none may.</summary>
    internal string? AcknowledgementWriter =>
        Turns.Provider is not null && Settings.Current.Llm.PersonalityEnabled && !Personas.Current.Stock
            ? Personas.Current.Id
            : null;

    /// <summary>Writes a stock of ship control acknowledgements in the core's voice, off the calling thread.</summary>
    internal Task WriteAcknowledgementsAsync(string core, D47.Core.Actions.Acknowledgements stock) => Task.Run(async () =>
    {
        string? reply = null;

        try
        {
            if (AcknowledgementWriter == core)
            {
                using var budget = new CancellationTokenSource(AcknowledgementsBudget);

                reply = (await FlavourTurn.AskForAsync(
                    Turns.Provider,
                    Turns.BackgroundModel,
                    Personas.RenderBlock(personalityEnabled: true),
                    null,
                    D47.Core.Actions.Acknowledgements.Instruction,
                    gameState: null,
                    Spend,
                    PriceTable.Default,
                    _logger,
                    purpose: SpendPurposes.RewordedCallout,
                    budget.Token).ConfigureAwait(false)).FullLines;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "The ship control acknowledgements could not be written");
        }

        stock.Supply(core, reply);
    });

    private async Task<FlavourReply> RememberingAsync(string speaker, bool directed, Task<FlavourReply> ask)
    {
        var reply = await ask.ConfigureAwait(false);
        Remember(speaker, directed, reply.Line);

        return reply;
    }

    /// <summary>The sex recorded for an NPC heard in this system, or unlabelled; set once the announcer exists.</summary>
    internal Func<string, D47.Core.Audio.VoiceGender> SexOfHeard { get; set; } = _ => D47.Core.Audio.VoiceGender.Unlabelled;

    /// <summary>The cast invented chatter is voiced from.</summary>
    internal VoiceCast NpcCast =>
        CastFor(new Announcement(NpcChatter.LineKey, string.Empty) { Voice = VoiceRole.Comms, CommsChannel = "npc" });

    /// <summary>How long an exchange may spend being written.</summary>
    private static readonly TimeSpan ChatterBudget = TimeSpan.FromSeconds(15);

    /// <summary>
    /// The invented exchange a chatter marker asked for (#244), as one announcement per parsed line.
    /// </summary>
    internal async Task<IReadOnlyList<Announcement>> ComposeNpcChatterAsync(Announcement marker)
    {
        if (Turns.Provider is null || !Settings.Current.Llm.PersonalityEnabled)
        {
            return [];
        }

        var kind = NpcChatter.KindOf(marker.Key);

        if (kind is not NpcChatterKind.Hail && Settings.Current.Audio.Overheard.Muted)
        {
            return [];
        }

        // A scene is written from its beat and the scenario, and without a scenario there is no scene.
        var scene = kind == NpcChatterKind.Scene ? marker.Scene : null;
        var scenario = Settings.Current.Llm.Scenario;

        if (kind == NpcChatterKind.Scene
            && (scene is null || string.IsNullOrWhiteSpace(scenario) || !SceneCallout.IsStillHappening(scene, Scenes.Snapshot)))
        {
            return [];
        }

        var location = GameState.Active?.Location;
        var docked = location?.Docked ?? false;

        // A combat marker is made in normal space; a Commander who has since docked, landed or entered
        // supercruise has left the fight behind.
        if (kind == NpcChatterKind.Combat
            && AmbientLines.Situate(LiveStatus()) != AmbientSituation.NormalSpace)
        {
            return [];
        }

        // A jump started charging, or the ship is in hyperspace, since the marker was made.
        var live = LiveStatus();

        if (live.Has(StatusFlags.FsdJump) || live.Has(StatusFlags.FsdCharging))
        {
            return [];
        }

        // The kind was picked from the Docked flag when the marker was made; the exchange is composed
        // later. A controller needs a dock to be at — one lifted off in between is worse than silence
        // (#43).
        if (kind == NpcChatterKind.Controller && !docked)
        {
            return [];
        }

        var carrier = scene is null ? NpcChatterCarrier.Of(GameState.Active?.Carrier, location) : NpcChatterCarrier.None;
        var spotlight = scene is null && _carrierSpotlight.Claim(carrier.Present);

        // The voices are cast before the exchange is written, so each line can be written for its accent (#415).
        var npcs = NpcCast;
        var posts = CastFor(new Announcement(NpcChatter.LineKey, string.Empty) { Voice = VoiceRole.TowerControl, CommsChannel = "npc" });

        var roster = NpcChatterRoster.Cast(
            npcs,
            kind,
            marker.Variant ?? 0,
            location?.StarSystem,
            docked ? location?.StationAllegiance : null,
            posts.AccentOf(posts.For(VoiceRole.TowerControl).VoiceId),
            posts.AccentOf(posts.For(VoiceRole.CarrierCaptain).VoiceId),
            Fight.Snapshot.Dead,
            SexOfHeard,

            // A ship scene is written about the Commander's attackers, so there they may speak.
            scene?.Place == ScenePlace.Ship ? null : Fight.Snapshot.Hostile).Rolled(_accent, Settings.Current.Speech.AccentPercent);

        var supercruise = live.Has(StatusFlags.Supercruise);
        var situation = Chatter.Draw(kind, marker.Variant ?? 0, docked, supercruise, location);

        using var budget = new CancellationTokenSource(ChatterBudget);

        var directed = DirectableIn(VoiceGroup.Npcs);

        var script = (await FlavourTurn.AskForAsync(
            Turns.Provider,
            Turns.BackgroundModel,
            NpcChatter.Speaker,
            null,
            NpcChatter.WithHumor(
                scene is null
                    ? NpcChatter.Instruction(kind, carrier, docked, spotlight, marker.Variant ?? 0, location?.StationType, roster, Fight.Snapshot,
                        NpcChatter.ScenarioFor(Settings.Current.Llm.ScenarioAudience, scenario), location,
                        supercruise, situation, Chatter.Names)
                    : NpcChatter.SceneInstruction(
                        scene,
                        scenario!,
                        roster,
                        marker.Variant ?? 0,
                        scene.Place == ScenePlace.Mission ? Stories.MissionAsides.Take(scene.Missions ?? []) : null,
                        location,
                        Chatter.Names),
                carrier,
                Settings.Current.Persona,
                _humor,
                directed),
            OffShipKnowledge.Of(location),
            Spend,
            PriceTable.Default,
            _logger,
            purpose: SpendPurposes.NpcChatter,
            budget.Token,
            maxOutputTokens: FlavourTurn.ComposedCeiling,
            canBeDirected: directed,
            hiddenStory: scene is null ? null : HiddenStory(VoiceRole.Comms),
            recentDelivery: Noted("group:npc", directed)).ConfigureAwait(false)).FullLines;

        Remember("group:npc", directed, script);

        // Checked again once written: the Commander may have left the scene while the model was writing.
        if (scene is not null && !SceneCallout.IsStillHappening(scene, Scenes.Snapshot))
        {
            return [];
        }

        var facts = ShipFacts.Of(GameState.Active);
        var heard = new List<Announcement>();
        var exchange = marker.Variant ?? 0;

        var lines = NpcChatter.Parse(script, kind, carrier, roster);
        Chatter.Invented(lines, roster);

        foreach (var line in lines)
        {
            var accent = roster.IsFlavoured(line)
                ? SpeakerAccent.Sentence(line.Role is { } post
                    ? posts.AccentOf(posts.For(post).VoiceId)
                    : npcs.AccentOf(line.VoiceId))
                : null;

            // **Per line rather than per exchange** (#338).
            var said = ContradictedClaims.AboutTheCommandersShip(line.Text)
                ? await ContradictedClaims.SayableAsync(
                    line.Text,
                    facts,
                    async contradiction => NpcChatter.Rewritten(
                        (await FlavourTurn.AskForAsync(
                            Turns.Provider,
                            Turns.BackgroundModel,
                            SpeakerAccent.Join(NpcChatter.Speaker, accent),
                            null,
                            ContradictedClaims.Rewrite(line.Text, contradiction),
                            Turns.LiveGameState?.Invoke(),
                            Spend,
                            PriceTable.Default,
                            _logger,
                            purpose: SpendPurposes.NpcChatter,
                            budget.Token,
                            canBeDirected: DirectableIn(VoiceGroup.Npcs)).ConfigureAwait(false)).Whole,
                        line.Role,
                        carrier),
                    _logger,
                    NpcChatter.LineKey).ConfigureAwait(false)
                : line.Text;

            if (said is null)
            {
                continue;
            }

            // The slot's voice, whatever name the model gave it.
            if (line.VoiceId is { } voice)
            {
                npcs.Keep(line.Name, voice);
            }

            heard.Add(new Announcement(NpcChatter.LineKey, said)
            {
                Urgency = CalloutUrgency.Routine,
                Origin = AnnouncementOrigin.InventedChatter,
                Voice = line.Role ?? D47.Core.Audio.VoiceRole.Comms,
                Speaker = line.Name,
                SpeakerIsPlayer = false,
                CommsChannel = "npc",
                Overheard = kind is not NpcChatterKind.Hail,
                Invented = new NpcChatterHeard(line with { Text = said }, exchange, kind is NpcChatterKind.Hail),
            });
        }

        return heard;
    }

    /// <summary>The running stock story's hidden layer as this speaker reads it, or null.</summary>
    internal string? HiddenStory(VoiceRole speaker) =>
        Stories.HiddenBrief(GameState.Active?.Identity.FrontierId, speaker, Personas.Current);

    /// <summary>
    /// A due clue, written by the model as its speaker says it, or said as the story has it when no line came back; null
    /// once the clue is no longer owed.
    /// </summary>
    internal async Task<Announcement?> ComposeClueAsync(Announcement marker, D47.Core.Stories.StoryClueDue due)
    {
        var commander = GameState.Active?.Identity.FrontierId;

        if (Stories.Clue(commander, due) is not var (_, clue) || Stories.ClueVoice(commander, due) is not { } voice)
        {
            return null;
        }

        var brief = voice.Cast is { } cast
            ? D47.Core.Stories.StoryClues.Speaking(clue, cast.Name, voice.Who)
            : D47.Core.Stories.StoryClues.Speaking(clue, voice.Narrated);
        var directed = voice.Pinned is { } pinned ? CastClient(pinned.ProviderId)?.ReadsAudioTags == true : (bool?)null;

        Announcement? written;

        if (voice.Cast is not null && !SpokenLanguage.IsEnglish(voice.Language))
        {
            written = await ComposeBilingualStoryLineAsync(brief, voice.Language!, voice.Role, marker.CommsChannel, marker.Key, directed, voice.Cast.Id).ConfigureAwait(false) is var (spoken, english)
                ? marker with { Text = spoken, Translation = english, Language = voice.Language }
                : null;
        }
        else
        {
            written = await ComposeStoryLineAsync(brief, voice.Role, marker.CommsChannel, marker.Key, directed, voice.Cast?.Id).ConfigureAwait(false) is { } said
                ? marker with { Text = said }
                : null;
        }

        if (Stories.Clue(commander, due) is null)
        {
            return null;
        }

        if (written is null)
        {
            _logger.LogInformation("No line came back for {Key}, so it is said as the story has it", marker.Key);
            written = marker with { Text = D47.Core.Stories.StorySecret.ForCommander(clue, GameState.Active?.Identity.Name, Stories.Gender()) };
        }

        return Voiced(written, voice);
    }

    /// <summary>
    /// A cast member's reaction to the newest notable thing the Commander did, written by the model as the member it
    /// chose, or null when no line came back or it named someone outside the primary cast. The key gains the member's id.
    /// </summary>
    internal async Task<Announcement?> ComposeReactionAsync(Announcement marker, D47.Core.Stories.StoryReactionDue due)
    {
        var commander = GameState.Active?.Identity.FrontierId;

        if (Reactions.Newest(commander, due) is not { } notable || Stories.ReactionCast(commander, due) is not { Count: > 0 } cast)
        {
            return null;
        }

        var voices = cast.Select(member => Stories.LineVoice(commander, member.Id)).ToList();
        var directed = voices.All(voice => voice?.Pinned is { } pinned
            ? CastClient(pinned.ProviderId)?.ReadsAudioTags == true
            : DirectableIn(VoiceGroups.Of(VoiceRole.Crew, marker.CommsChannel)));

        if (await ComposeStoryLineAsync(D47.Core.Stories.StoryReactions.Asking(notable, cast), VoiceRole.Crew, marker.CommsChannel, marker.Key, directed)
                .ConfigureAwait(false) is not { } reply
            || D47.Core.Stories.StoryReactions.Parse(reply, cast) is not var (castId, line)
            || Stories.LineVoice(commander, castId) is not { Cast: not null } chosen)
        {
            return null;
        }

        var reaction = marker with { Key = D47.Core.Stories.StoryReactionCallout.Key(due, castId), Text = line };

        if (SpokenLanguage.IsEnglish(chosen.Language))
        {
            return Voiced(reaction, chosen);
        }

        var (spoken, english) = BilingualReply.Split(line);

        return spoken.Length > 0 && english is not null
            ? Voiced(reaction with { Text = spoken, Translation = english, Language = chosen.Language }, chosen)
            : null;
    }

    /// <summary>A story line as its speaker says it: the role, and for a cast member the name and the pinned voice.</summary>
    internal Announcement Voiced(Announcement line, D47.Core.Stories.StoryLineVoice voice) => line with
    {
        Voice = voice.Role,
        Speaker = voice.Cast?.Name,
        Cast = voice.Cast?.Id,
        Pinned = voice.Pinned,
        Picture = PictureOf(voice.Cast),
    };

    /// <summary>
    /// A beat of a story chapter whose line is not the ship's own, voiced by its speaker and said as written; null for
    /// any other announcement, and for a line the core aboard speaks, which is reworded as every beat is.
    /// </summary>
    internal Announcement? StoryVoiced(Announcement announcement)
    {
        var commander = GameState.Active?.Identity.FrontierId;

        if (D47.Core.Adventures.AdventureCallout.Spoken(announcement.Key) is not var (key, beat, line)
            || Adventures.Store.Find(commander, key) is not { StoryId: not null } chapter
            || Stories.LineVoice(commander, chapter.SpeakerOf(beat, line), beat) is not { } voice
            || voice.Role == VoiceRole.ShipAi)
        {
            return null;
        }

        return Voiced(announcement, voice);
    }

    /// <summary>A chapter's ship clue as the character it names says it, word for word; null when that character can no longer be found.</summary>
    private Announcement? ShipClueVoiced(Announcement clue) =>
        clue.Cast is { } castId
        && Stories.LineVoice(GameState.Active?.Identity.FrontierId, castId, clue.Variant) is { Cast: not null } voice
            ? Voiced(clue, voice)
            : null;

    /// <summary>
    /// The narrator's introduction to say before a story line by a cast member not yet introduced; empty for any other line.
    /// The member is marked introduced once it is said.
    /// </summary>
    internal IReadOnlyList<Announcement> Introducing(Announcement line)
    {
        var commander = GameState.Active?.Identity.FrontierId;

        if (line.Cast is not { } castId
            || Stories.CurrentCast(commander) is not var (secret, _)
            || Stories.Introduction(commander, castId) is not { } introduction
            || Stories.LineVoice(commander, D47.Core.Stories.StorySpeaker.Narrator) is not { } narrator)
        {
            return [];
        }

        return [Voiced(line with { Key = D47.Core.Stories.StoryIntroductions.Key(secret.Id, castId), Text = introduction, Language = null, Translation = null }, narrator)];
    }

    /// <summary>
    /// Whether a chapter line leaves its speaker's introduction to the chapter: the chapter holds one for them, or they
    /// spoke earlier in the same beat. A chapter written before introductions were stored holds none.
    /// </summary>
    private bool IntroducedInChapter(Announcement announcement)
    {
        if (D47.Core.Adventures.AdventureCallout.Spoken(announcement.Key) is not var (key, beat, line)
            || Adventures.Store.Find(GameState.Active?.Identity.FrontierId, key) is not { } chapter
            || chapter.SpeakerOf(beat, line) is not { } speaker)
        {
            return true;
        }

        var lines = (beat < 0 ? chapter.OpeningLines : chapter.Beats.ElementAtOrDefault(beat)?.Lines) ?? [];

        return chapter.OpeningLines.Concat(chapter.Beats.SelectMany(each => each.Lines)).Any(each => each.Introduces == speaker)
               || lines.Take(line).Any(each => each.Speaker == speaker);
    }

    /// <summary>
    /// A story line the model writes from the brief in the given voice, or null when no line came back. The ship's lines
    /// are written by the core aboard; every other speaker's by the brief's own speaker.
    /// </summary>
    internal async Task<string?> ComposeStoryLineAsync(FlavourBrief brief, VoiceRole voice, string? channel, string key, bool? canBeDirected = null, string? cast = null) =>
        (await WriteStoryLineAsync(brief, null, voice, channel, key, canBeDirected, cast).ConfigureAwait(false))?.Spoken;

    /// <summary>
    /// A story line a cast member speaks in <paramref name="language"/>, with its English: the model is asked for both, and
    /// the claims screen reads the English. Null when no line came back or the English is missing.
    /// </summary>
    internal async Task<(string Spoken, string Translation)?> ComposeBilingualStoryLineAsync(
        FlavourBrief brief, string language, VoiceRole voice, string? channel, string key, bool? canBeDirected, string cast) =>
        await WriteStoryLineAsync(brief, language, voice, channel, key, canBeDirected, cast).ConfigureAwait(false) is { Translation: { } english } written
            ? (written.Spoken, english)
            : null;

    private async Task<(string Spoken, string? Translation)?> WriteStoryLineAsync(
        FlavourBrief brief, string? language, VoiceRole voice, string? channel, string key, bool? canBeDirected, string? cast)
    {
        if (Turns.Provider is null || !Settings.Current.Llm.PersonalityEnabled)
        {
            return null;
        }

        var ship = voice == VoiceRole.ShipAi;
        var directed = canBeDirected ?? DirectableIn(VoiceGroups.Of(voice, channel));

        using var budget = new CancellationTokenSource(TimeSpan.FromSeconds(15));

        var speaker = SpeakerOf(voice, cast);

        async Task<string?> AskAsync(string ask)
        {
            var reply = await AskForAsync(ask).ConfigureAwait(false);

            // A bilingual reply ends with the English, so one that was cut off is incomplete whatever it holds.
            return Remember(speaker, directed, voice == VoiceRole.Narrator && language is null ? reply.FullSentences : reply.Whole);
        }

        Task<FlavourReply> AskForAsync(string ask) => FlavourTurn.AskForAsync(
            Turns.Provider,
            Turns.BackgroundModel,
            ship ? Personas.RenderBlock(personalityEnabled: true) : brief.Speaker,
            StoryFor(brief, voice),
            ask,
            brief.NeedsGameState ? Turns.LiveGameState?.Invoke() : null,
            Spend,
            PriceTable.Default,
            _logger,
            purpose: SpendPurposes.StoryLines,
            budget.Token,
            canBeDirected: directed,
            scenario: ScenarioFor(brief, voice),
            hiddenStory: cast is null ? HiddenStory(voice) : D47.Core.Stories.StoryClues.ForCast(HiddenStory(voice)),
            recentDelivery: Noted(speaker, directed));

        var facts = ShipFacts.Of(GameState.Active);

        var instruction = language is null ? brief.Instruction : $"{brief.Instruction} {BilingualReply.Shape(SpokenLanguage.NameOf(language))}";
        string? spoken = null;

        async Task<string?> AskScreenedAsync(string ask)
        {
            var reply = await AskAsync(ask).ConfigureAwait(false);

            if (language is null || reply is null)
            {
                spoken = reply;
                return reply;
            }

            var (said, translation) = BilingualReply.Split(reply);

            spoken = translation is null || said.Length == 0 ? null : said;

            return spoken is null ? null : translation;
        }

        return await ContradictedClaims.SayableAsync(
            await AskScreenedAsync(instruction).ConfigureAwait(false),
            facts,
            contradiction => AskScreenedAsync($"{instruction} {contradiction.Correction}"),
            _logger,
            key,
            instruction).ConfigureAwait(false) is { } screened && spoken is not null
            ? (FlavourBriefs.Unquoted(spoken), language is null ? null : screened)
            : null;
    }

    /// <summary>The Narrator's recap, written in one model call that carries no hidden layer; null when no line came back.</summary>
    internal async Task<string?> ComposeRecapAsync(D47.Core.Stories.RecapFacts facts, CancellationToken cancellationToken)
    {
        if (Turns.Provider is null || !Settings.Current.Llm.PersonalityEnabled)
        {
            return null;
        }

        var ask = D47.Core.Stories.StoryRecap.Ask(facts, CommanderStory.SheetOrName(Settings.Current.Llm.CharacterSheet, GameState.Active?.Identity.Name));

        using var budget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        budget.CancelAfter(TimeSpan.FromSeconds(15));

        return (await FlavourTurn.AskForAsync(
            Turns.Provider,
            Turns.Model,
            ask.Speaker,
            ask.AboutMe,
            ask.Instruction,
            null,
            Spend,
            PriceTable.Default,
            _logger,
            purpose: SpendPurposes.StoryLines,
            budget.Token,
            canBeDirected: DirectableIn(VoiceGroups.Of(VoiceRole.Narrator, null)),
            underway: true).ConfigureAwait(false)).FullSentences;
    }

    /// <summary>
    /// Position 4 for a flavour line, to the depth the brief asked for (Phase 43). The Narrator, given no
    /// character sheet, names the Commander from the journal.
    /// </summary>
    internal string? StoryFor(FlavourBrief brief, VoiceRole speaker = VoiceRole.ShipAi) =>
        brief.NeedsAboutMe
            ? CommanderStory.Compose(
                speaker == VoiceRole.Narrator
                    ? CommanderStory.SheetOrName(Settings.Current.Llm.CharacterSheet, GameState.Active?.Identity.Name)
                    : Settings.Current.Llm.CharacterSheet,
                Settings.Current.Llm.AboutMe,
                withStory: brief.NeedsStory)
            : null;

    /// <summary>The Commander's scenario for a flavour line, or null when the brief or the audience leaves it out.</summary>
    internal string? ScenarioFor(FlavourBrief brief, VoiceRole speaker) =>
        FlavourBriefs.ScenarioFor(brief, Settings.Current.Llm.ScenarioAudience, speaker, Settings.Current.Llm.Scenario);

    /// <summary>The lines one queued callout is spoken as, in order; none when there is nothing true or authored to say.</summary>
    internal async Task<IReadOnlyList<Announcement>> WriteAsync(Announcement announcement)
    {
        // A lore remark owed a second part that cannot come says so in its first sentence (Phase 23).
        return [.. (await ComposeAsync(announcement).ConfigureAwait(false)).Select(Owing)];
    }

    /// <summary>
    /// Whether <see cref="ComposeAsync"/> hands the line to a model or a galaxy lookup: a chatter marker, a clue, a
    /// reaction marker or a narrator line. A story chapter line said as written is not composed.
    /// </summary>
    internal static bool IsComposed(Announcement announcement) =>
        announcement.Key.StartsWith(NpcChatter.KeyPrefix, StringComparison.Ordinal)
        || D47.Core.Stories.StoryClueCallout.Parse(announcement.Key) is not null
        || D47.Core.Stories.StoryReactionCallout.Parse(announcement.Key) is ({ } _, null)
        || announcement.Key.StartsWith(NarratorCallout.KeyPrefix, StringComparison.Ordinal);

    private async Task<IReadOnlyList<Announcement>> ComposeAsync(Announcement announcement)
    {
        // Invented chatter is composed rather than varied (#244): the marker carries no text of its
        // own, and the exchange arrives back as one announcement per line, each in an invented voice.
        if (announcement.Key.StartsWith(NpcChatter.KeyPrefix, StringComparison.Ordinal))
        {
            return await ComposeNpcChatterAsync(announcement).ConfigureAwait(false);
        }

        // A clue is written from the hidden layer, which never rides on the marker.
        if (D47.Core.Stories.StoryClueCallout.Parse(announcement.Key) is { } clue)
        {
            return await ComposeClueAsync(announcement, clue).ConfigureAwait(false) is { } told ? [.. Introducing(told), told] : [];
        }

        // A reaction is written from the notable event the callout kept, which the marker never carries.
        if (D47.Core.Stories.StoryReactionCallout.Parse(announcement.Key) is ({ } reaction, null))
        {
            return await ComposeReactionAsync(announcement, reaction).ConfigureAwait(false) is { } said ? [said] : [];
        }

        if (announcement.Key.StartsWith(D47.Core.Adventures.AdventureCallout.ShipPrefix, StringComparison.Ordinal))
        {
            return ShipClueVoiced(announcement) is { } clued ? [clued] : [];
        }

        // A story chapter's line for the narrator or a cast member is said as written, in that speaker's voice.
        if (StoryVoiced(announcement) is { } voiced)
        {
            return IntroducedInChapter(announcement) ? [voiced] : [.. Introducing(voiced), voiced];
        }

        var varied = await VaryAsync(await RoutedAsync(announcement).ConfigureAwait(false)).ConfigureAwait(false);

        // Nothing true left to say (#338): the model's line and the authored one both contradicted
        // what the ship knows about itself, and both were logged on the way out.
        if (varied is null)
        {
            return [];
        }

        // An ambient remark or a narration the model did not write is not spoken (#245), nor a line with no text.
        if (string.IsNullOrWhiteSpace(varied.Text)
            || (ReferenceEquals(varied, announcement)
                && (announcement.Key.StartsWith(AmbientCallout.KeyPrefix, StringComparison.Ordinal)
                    || announcement.Key.StartsWith(NarratorCallout.KeyPrefix, StringComparison.Ordinal))))
        {
            return [];
        }

        return [varied];
    }

    /// <summary>The same lore remark, told that nothing further is coming when nothing further can.</summary>
    internal Announcement Owing(Announcement announcement) =>
        LoreCallout.AddressOf(announcement.Key) is not null
        && Settings.Current.Callouts.Lore == LoreRemarks.Lookup
        && !CanSearch()
            ? announcement with { Text = $"{announcement.Text} {LoreLookup.CannotSearch}" }
            : announcement;

    /// <summary>A nudge with the route distance to the adventure's next beat added, when it can be found.</summary>
    internal async Task<Announcement> RoutedAsync(Announcement announcement)
    {
        if (D47.Core.Callouts.NarratorCallout.Nudged(announcement.Key) is not { } key
            || Adventures.Standing(GameState.Active?.Identity.FrontierId, key) is not { } standing)
        {
            return announcement;
        }

        double? distance = null;

        if (Galaxy() is { } galaxy
            && GameState.Active?.Location.StarSystem is { Length: > 0 } here
            && D47.Core.Adventures.AdventureNudge.Destination(standing) is { } there)
        {
            try
            {
                using var budget = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                distance = string.Equals(here, there, StringComparison.OrdinalIgnoreCase)
                    ? 0
                    : await galaxy.DistanceAsync(here, there, budget.Token).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogInformation("No route distance for the nudge toward {Name}: {Reason}", standing.Adventure.Name, ex.Message);
            }
        }

        return announcement with { Text = D47.Core.Adventures.AdventureNudge.Facts(standing, distance) };
    }
}
