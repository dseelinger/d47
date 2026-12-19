using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using D47.Core.Activities;
using D47.Core.Adventures;
using D47.Core.Audio;
using D47.Core.Engineers;
using D47.Core.Goals;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Persona;
using Microsoft.Extensions.Logging;

namespace D47.Core.Stories;

/// <summary>A story picked with a narrated beacon scan, waiting for the tick to say its scan line and wake the cores. <see cref="Line"/> is null when the entry has none.</summary>
public sealed record StoryScanDue(string StoryId, string Title, StoryLine? Line) : IStoryDue;

/// <summary>Something the tick takes once while the story it names is still running.</summary>
internal interface IStoryDue
{
    string StoryId { get; }
}

/// <summary>An objective <see cref="StoryDirector.CurrentObjective"/> returns: its standing, its story's name, and whether the stock story is paused.</summary>
public sealed record ShownObjective(AdventureStanding Standing, string StoryName, bool Paused);

/// <summary>A story picked with fixed opening lines, waiting for the tick to say them before anything else of the story.</summary>
public sealed record StoryOpeningDue(string StoryId, string Title, IReadOnlyList<StoryLine> Lines) : IStoryDue;

/// <summary>A story picked with a beacon scan on record, waiting for the tick to bring its core aboard after the opening.</summary>
public sealed record StoryRememberedDue(string StoryId, string Title) : IStoryDue;

/// <summary>
/// The current objective and the ones after it written again from the Commander's words, with the model's
/// <see cref="Reply"/>; <see cref="Exchange"/> is every round so far, this one last. <see cref="ChapterKey"/> is the
/// adventure's key; <see cref="StoryId"/>, <see cref="PickedAt"/> and <see cref="Chapters"/> are null for a short story.
/// </summary>
public sealed record ObjectiveProposal(
    string? StoryId,
    DateTimeOffset? PickedAt,
    int? Chapters,
    string ChapterKey,
    int From,
    AdventureBeat Current,
    Adventure Draft,
    string Reply,
    IReadOnlyList<AdventureRemark> Exchange,
    int Step = 0)
{
    /// <summary>The place the new objectives travel toward, when the Commander named one; saved on the story once the proposal is applied.</summary>
    public AdventureHeading? Heading { get; init; }

    /// <summary>The trigger of the step the Commander is on.</summary>
    public AdventureTrigger Trigger => Current.Steps[Math.Min(Step, Current.Steps.Count - 1)].Trigger;

    /// <summary>Whether only the step the Commander is on is replaced, because its objective has several.</summary>
    public bool ReplacesStep => Current.Steps.Count > 1 && Draft.Beats.ElementAtOrDefault(From)?.Steps.Count > 0;

    /// <summary>The objectives that would replace the current one and those after it; the one step that would replace a step of several.</summary>
    public IReadOnlyList<AdventureBeat> Beats => ReplacesStep
        ? [Draft.Beats[From] with { Steps = [Draft.Beats[From].Steps[0]] }]
        : [.. Draft.Beats.Skip(From)];
}

/// <summary>A proposal, or the refusal saying why none was written.</summary>
public sealed record ObjectiveProposalOutcome(ObjectiveProposal? Proposal, string? Refusal);

/// <summary>
/// A detour proposed for the objective the story waits on: <see cref="WaitedOn"/> is its adventure's key, <see cref="Beat"/>
/// and <see cref="Step"/> where it stood, <see cref="Interrupted"/> its trigger. <see cref="Exchange"/> is every round so far,
/// this one last, and <see cref="Questions"/> how many of them asked a question.
/// </summary>
public sealed record DetourProposal(
    string StoryId,
    DateTimeOffset PickedAt,
    string WaitedOn,
    int Beat,
    int Step,
    AdventureTrigger Interrupted,
    DetourAnswer Answer,
    IReadOnlyList<AdventureRemark> Exchange,
    int Questions)
{
    public string Reply => Answer.Reply;

    /// <summary>The Commander's words over every round, which the set-aside chapter is told.</summary>
    public string Words => string.Join(" ", Exchange.Select(round => round.Remark.Trim()));
}

/// <summary>A detour proposal, or the refusal saying why none was made.</summary>
public sealed record DetourOutcome(DetourProposal? Proposal, string? Refusal);

/// <summary>
/// Runs a stock story as a chain of adventures: Pick writes and begins chapter one, and a finished chapter has
/// the next written and begun.
/// </summary>
public sealed partial class StoryDirector(
    StoryStore stories,
    AdventureBook book,
    Func<StoryCatalog> catalog,
    Func<AdventureAsk, DateTimeOffset, CancellationToken, Task<AdventureOutcome>> write,
    Func<StarPosition?> here,
    Action<string> setBackstory,
    ILogger logger)
{
    private readonly Lock _gate = new();

    /// <summary>The galaxy search, or null while it is off; with none, a chapter's draw is not gated on stations.</summary>
    public Func<IGalaxyService?>? Galaxy { get; set; }

    /// <summary>The campaign's chosen front, or null while none is chosen; with none, no chapter draws a front objective.</summary>
    public Func<ChapterFront?>? Front { get; set; }

    /// <summary>The catalogue of notable places, or null while it is off; with none, no chapter is a sightseeing chapter.</summary>
    public Func<INotablePlacesService?>? Places { get; set; }

    /// <summary>The activity ledger, or null before it exists; with none, a comfort chapter does not look for unrun mission families.</summary>
    public Func<ActivityLedger?>? Ledger { get; set; }

    /// <summary>The tools a chapter may send the Commander to run, or null before it exists; with none, a chapter draws no event step.</summary>
    public Func<IReadOnlyList<DrawableTool>>? Tools { get; set; }

    /// <summary>The activities Commanders have changed away from often enough to bar them, or null before it exists.</summary>
    public ActivityBars? Bars { get; set; }

    /// <summary>What turns the Commander's words into a detour, or null; with none, a story objective cannot be changed.</summary>
    public DetourProposer? Detours { get; set; }

    /// <summary>The engineer route a Goals story's engineers arc reads, or null; with none, that arc gives no step.</summary>
    public Func<EngineerReport?>? Engineers { get; set; }

    /// <summary>The last walk over the Commander's journals, for the Goals arcs the game has not reported this session.</summary>
    public Func<GoalMine?>? Mine { get; set; }

    /// <summary>Commanders with a chapter being written.</summary>
    private readonly HashSet<string> _writing = new(StringComparer.Ordinal);

    /// <summary>Failed chapters whose ending is being stored on the pool, by commander and key.</summary>
    private readonly HashSet<string> _failing = new(StringComparer.Ordinal);
    private readonly Dictionary<string, StoryProgress> _progress = new(StringComparer.Ordinal);

    /// <summary>Commanders whose last chapter could not be written; the tick does not retry until WriteNextAsync is called.</summary>
    private readonly HashSet<string> _failed = new(StringComparer.Ordinal);

    /// <summary>Commanders with a replacement beat being written.</summary>
    private readonly HashSet<string> _rewriting = new(StringComparer.Ordinal);

    /// <summary>Proposed detours held for a Commander, by Commander.</summary>
    private readonly Dictionary<string, DetourProposal> _detours = new(StringComparer.Ordinal);

    /// <summary>Proposed objective changes held for a short story, by Commander and key.</summary>
    private readonly Dictionary<string, ObjectiveProposal> _adventureProposals = new(StringComparer.Ordinal);

    /// <summary>Adventures outside a story with a replacement beat being written, by Commander and key.</summary>
    private readonly HashSet<string> _rewritingAdventures = new(StringComparer.Ordinal);

    /// <summary>Narrated scans picked and not yet taken by the tick, by Commander.</summary>
    private readonly Dictionary<string, StoryScanDue> _scans = new(StringComparer.Ordinal);
    private readonly Dictionary<string, CoreWaking> _steppedWakings = new(StringComparer.Ordinal);

    /// <summary>Openings picked and not yet taken by the tick, by Commander.</summary>
    private readonly Dictionary<string, StoryOpeningDue> _openings = new(StringComparer.Ordinal);

    /// <summary>Remembered scans picked and not yet taken by the tick, by Commander.</summary>
    private readonly Dictionary<string, StoryRememberedDue> _remembered = new(StringComparer.Ordinal);

    /// <summary>Whether the story files are being swapped; the tick and journal events are skipped and every write is refused.</summary>
    private bool _switching;

    private JournalLocation _where = JournalLocation.Unknown;

    private bool? _odyssey;

    /// <summary>Why stories are off when the game runs without Odyssey: shown on the Stories page and returned as the refusal.</summary>
    public const string NeedsOdyssey =
        "Stories need Elite Dangerous: Odyssey. Most chapters use it: on-foot missions, settlements, exobiology and suits. "
        + "Your last session ran without it, so stories are off. Odyssey is a low-cost expansion from the Frontier Store, "
        + "Steam or Epic, and stories start working at the next session after it is installed.";

    /// <summary>Why no chapter is written while the story files are swapped.</summary>
    public const string Swapping = "The story files are being swapped. Try again in a moment.";

    /// <summary>Why a story with a member in two versions cannot be picked yet.</summary>
    public const string NeedsGender = "Choose whether your Commander is a man or a woman first. This story has a character written for each.";

    public StoryStore Stories => stories;

    /// <summary>Where a story's chapters go once they are neither the current chapter nor the one before it.</summary>
    public StoryChapterArchive Archive { get; set; } = StoryChapterArchive.InMemory();

    /// <summary>Each run's own record of its lines and clips, or null when none is kept.</summary>
    public StoryRunRecord? Records { get; set; }

    /// <summary>The Commander's gender as settings hold it: <see cref="CommanderGender.Man"/>, <see cref="CommanderGender.Woman"/> or null.</summary>
    public Func<string?> Gender { get; set; } = () => null;

    /// <summary>The Commander's Backstory as settings hold it.</summary>
    public Func<string?> Backstory { get; set; } = () => null;

    /// <summary>Stores the Commander's gender; a running story uses it from its next line.</summary>
    public Action<string> SetGender { get; set; } = _ => { };

    /// <summary>The core aboard, which speaks the ship's story lines unless it is stock.</summary>
    public Func<Persona.Persona?> Aboard { get; set; } = () => null;

    /// <summary>What is on this PC for a cast to speak with. Read at a pick, a resume, and every <see cref="VoiceCheck"/> while a story runs.</summary>
    public Func<CastVoicesHere> VoicesHere { get; set; } = () => CastVoicesHere.All;

    /// <summary>How often a running story checks that its cast can still speak.</summary>
    public static readonly TimeSpan VoiceCheck = TimeSpan.FromSeconds(5);

    /// <summary>When the running story's cast was last checked, by Commander.</summary>
    private readonly Dictionary<string, DateTimeOffset> _voicesChecked = new(StringComparer.Ordinal);

    /// <summary>
    /// Raised with a story's title and the ship's message when a pick is refused or a running story is paused because a
    /// cast voice is not ready.
    /// </summary>
    public event Action<string, string>? VoicesNotReady;

    /// <summary>Raised with a story's title and <see cref="WithdrawnSentence"/> when the story that was current is ended as withdrawn.</summary>
    public event Action<string, string>? Withdrew;

    /// <summary>Raised when a story starts, resumes or is switched on. A handler runs on the caller's thread and must not block.</summary>
    public event Action? Began;

    /// <summary>Raised when a cast member of the current story is introduced. A handler runs on the caller's thread and must not block.</summary>
    public event Action? CastIntroduced;

    /// <summary>The current story's hidden layer and title, or null when no story is current or its hidden layer is not on disk.</summary>
    public (StorySecret Secret, string Title)? CurrentCast(string? frontierId) =>
        stories.Current(frontierId) is { } story && Hidden(story.Id) is { } secret ? (secret, story.Title) : null;

    /// <summary>
    /// The current story's cast as a voice is paired with it, or null when there is none. Of a written story it is only the members
    /// introduced, so no other is sent to a model.
    /// </summary>
    public CastToPair? CurrentCastToPair(string? frontierId) =>
        CurrentCast(frontierId) is var (secret, title)
            ? new CastToPair(secret.Id, title, secret.Cast)
            : WrittenCastToPair(frontierId);

    /// <summary>The voices the running story pins for its cast, as the Commander meets them; empty when no story is running.</summary>
    public IReadOnlyList<Configuration.RunningStoryVoice> RunningVoices(string? frontierId)
    {
        if (stories.Current(frontierId) is not { State: StoryState.Running } story || Hidden(story.Id) is not { } secret)
        {
            return [];
        }

        var gender = Gender();

        return [.. secret.Cast
            .Select(member => member.Shown(secret.Id, gender))
            .Where(shown => shown.Pinned)
            .Select(shown => new Configuration.RunningStoryVoice(shown.Picture, story.Title, shown.Name, shown.Provider))];
    }

    /// <summary>What the cast of story <paramref name="id"/> needs and does not have here; empty when ready or when its hidden layer is not on disk.</summary>
    public IReadOnlyList<string> VoicesMissing(string id) =>
        catalog().Secret(id) is { } secret ? StoryVoices.Missing(secret, Gender(), VoicesHere(), Choices(), Ship()) : [];

    /// <summary>The provider the ship speaks through and the voices paired with the cast on it; null leaves every member in the story's voice.</summary>
    public Func<ShipSpeech?> Ship { get; set; } = () => null;

    /// <summary>Where the Commander is relative to their own fleet carrier; null with no carrier of their own.</summary>
    public Func<CarrierFix?> Carrier { get; set; } = () => null;

    /// <summary>The voices the Commander chose for story characters, keyed as <see cref="Configuration.D47Settings.StoryVoices"/>.</summary>
    public Func<IReadOnlyDictionary<string, Configuration.StoryVoiceChoice>> Choices { get; set; } =
        () => new Dictionary<string, Configuration.StoryVoiceChoice>();

    /// <summary>
    /// The primary cast of story <paramref name="id"/> as this Commander meets it, in cast order; a member with versions
    /// is left out while the Commander's gender is unset. Empty when the hidden layer is not on disk.
    /// </summary>
    public IReadOnlyList<StoryCastMember> PrimaryCast(string id)
    {
        var stories = catalog();

        if (stories.Secret(id) is not { } secret)
        {
            return [];
        }

        var gender = Gender();
        var title = stories.Find(id)?.Title ?? id;

        return [.. secret.Cast
            .Where(member => member.Primary && (member.Versions is null || CommanderGender.IsSet(gender)))
            .Select(member => Member(title, secret.Id, member, gender))];
    }

    /// <summary>
    /// The current story's introduced cast as this Commander meets it, in the order introduced, primary or not; a member
    /// with versions is left out while the Commander's gender is unset. Empty when no story is current or its hidden layer is not on disk.
    /// </summary>
    public IReadOnlyList<StoryCastMember> IntroducedCast(string? frontierId)
    {
        if (stories.Current(frontierId) is not { } story || Hidden(story.Id) is not { } secret)
        {
            return WrittenIntroducedCast(frontierId);
        }

        var gender = Gender();
        var title = catalog().Find(story.Id)?.Title ?? story.Id;

        return [.. story.Introduced
            .Select(id => secret.Cast.FirstOrDefault(member => string.Equals(member.Id, id, StringComparison.Ordinal)))
            .OfType<StorySpeaker>()
            .Where(member => member.Versions is null || CommanderGender.IsSet(gender))
            .Select(member => Member(title, secret.Id, member, gender))];
    }

    /// <summary>
    /// The cast member whose <see cref="Configuration.D47Settings.StoryVoices"/> key is <paramref name="key"/>, in any
    /// story whose hidden layer is on disk, or null.
    /// </summary>
    public StoryCastMember? CastMember(string key)
    {
        var stories = catalog();
        var gender = Gender();

        foreach (var secret in stories.Secrets)
        {
            foreach (var member in secret.Cast)
            {
                foreach (var asked in new[] { gender, CommanderGender.Man, CommanderGender.Woman })
                {
                    if (string.Equals(member.Shown(secret.Id, asked).Picture, key, StringComparison.Ordinal))
                    {
                        return Member(stories.Find(secret.Id)?.Title ?? secret.Id, secret.Id, member, asked);
                    }
                }
            }
        }

        return WrittenCastMember(key);
    }

    private StoryCastMember Member(string title, string storyId, StorySpeaker member, string? gender)
    {
        var shown = member.Shown(storyId, gender);

        var choices = Choices();
        var ship = Ship();

        return new StoryCastMember(storyId, title, shown, StoryVoices.Voice(member, shown, null, ship), StoryVoices.Voice(member, shown, choices, ship))
        {
            Role = member.Role,
            Language = member.Language,
            Recorded = member.Recorded,
            SpeaksName = choices.GetValueOrDefault(shown.Picture) is { } choice
                ? choice.VoiceName
                : shown.Pinned ? null : ship?.Pairings?.GetValueOrDefault(shown.Picture)?.VoiceName,
        };
    }

    /// <summary>Whether the cast of any story whose hidden layer is on disk speaks, in the Commander's version, through <paramref name="providerId"/>.</summary>
    public bool CastUses(string providerId)
    {
        var stories = catalog();

        return stories.Cards.Any(card => stories.Secret(card.Id) is { } secret && StoryVoices.Uses(secret, Gender(), providerId, Choices(), Ship()))
            || WrittenCastUses(providerId);
    }

    /// <summary>Whether the cast of any story whose hidden layer is on disk gives a character who speaks Japanese a Chatterbox voice.</summary>
    public bool CastSpeaksJapaneseOnChatterbox()
    {
        var stories = catalog();

        return stories.Cards.Any(card => stories.Secret(card.Id) is { } secret && StoryVoices.SpeaksJapaneseOnChatterbox(secret, Gender(), Choices(), Ship()));
    }

    /// <summary>
    /// Who speaks a line by <paramref name="speaker"/> in the current story, decided now, at <paramref name="beat"/> of the
    /// current chapter as <see cref="CastAboard(string?, int?)"/> reads it, those aboard with no seat in the current hull heard
    /// over comms; null when no story is current. Of a written story, whose lines are recordings, it is the voice a cast member
    /// answers the Commander in, and null for any other speaker.
    /// </summary>
    public StoryLineVoice? LineVoice(string? frontierId, string? speaker, int? beat = null) =>
        stories.Current(frontierId) is { } story && Hidden(story.Id) is { } secret
            ? StoryVoices.Of(
                speaker, secret, Gender(), Aboard(), Choices(), Ship(), InCockpit(frontierId, story, secret, beat), CastOnCarrier(frontierId, story, secret, beat), Carrier())
            : ReplyVoice(frontierId, speaker);

    /// <summary>
    /// The light years to the Commander's carrier when the current story's member <paramref name="castId"/> is heard over its
    /// link, as <see cref="CastLink.Away"/> decides at the last beat that fired; null otherwise.
    /// </summary>
    public double? CastCarrierAway(string? frontierId, string castId) =>
        stories.Current(frontierId) is { } story && Hidden(story.Id) is { } secret
            ? CastLink.Away(
                InCockpit(frontierId, story, secret).Contains(castId, StringComparer.Ordinal),
                CastOnCarrier(frontierId, story, secret).Contains(castId, StringComparer.Ordinal),
                Carrier())
            : null;

    /// <summary>Whether the current story's member <paramref name="castId"/> has a seat in the hull the Commander flies.</summary>
    public bool CastInCockpit(string? frontierId, string castId) =>
        stories.Current(frontierId) is { } story && Hidden(story.Id) is { } secret
            ? InCockpit(frontierId, story, secret).Contains(castId, StringComparer.Ordinal)
            : CurrentWritten(frontierId) is { } current && IsAboardNow(frontierId, current, castId);

    /// <summary>
    /// The current story's cast ids aboard the ship at <paramref name="beat"/> of its current chapter, -1 for the opening and by
    /// default the last beat that fired; for a story with no recorded chapter, those aboard by span. Empty when no story is current.
    /// </summary>
    internal IReadOnlyList<string> CastAboard(string? frontierId, Story story, StorySecret secret, int? beat = null) =>
        story.CurrentChapter is { } key && book.Store.Find(frontierId, key) is { Aboard: not null } chapter
            ? StoryAboard.At(secret, chapter, beat ?? (book.Standing(frontierId, key)?.Fired.Count ?? 0) - 1)
            : StoryAboard.BySpan(secret, story);

    /// <summary>The cast aboard the Commander's carrier at <paramref name="beat"/>, read as <see cref="CastAboard(string?, Story, StorySecret, int?)"/> reads the ship.</summary>
    private IReadOnlyList<string> CastOnCarrier(string? frontierId, Story story, StorySecret secret, int? beat = null) =>
        story.CurrentChapter is { } key && book.Store.Find(frontierId, key) is { Aboard: not null } chapter
            ? StoryAboard.OnCarrierAt(secret, story, chapter, beat ?? (book.Standing(frontierId, key)?.Fired.Count ?? 0) - 1)
            : StoryAboard.OnCarrierBySpan(secret, story);

    /// <summary>The cast aboard at <paramref name="beat"/> who have a seat in the hull the Commander flies now.</summary>
    private IReadOnlyList<string> InCockpit(string? frontierId, Story story, StorySecret secret, int? beat = null)
    {
        var aboard = CastAboard(frontierId, story, secret, beat);
        var opening = story.CurrentChapter is { } key && book.Store.Find(frontierId, key) is { Aboard: { } chapterAboard } ? chapterAboard : aboard;

        return StoryAboard.Seated(secret, aboard, opening, Game()?.Ship.Type);
    }

    /// <summary>
    /// The story with its boardings and leavings as a chapter handed <paramref name="handed"/> opens: any saved before
    /// <see cref="Story.Switched"/> carried over, the current chapter's at its opening and its fired beats folded in, then each one
    /// the stage has passed applied.
    /// </summary>
    private Story Opening(string? frontierId, Story story, StorySecret secret, IReadOnlyList<string> handed, string? hull)
    {
        story = StoryAboard.CarriedOver(story, secret);

        if (story.CurrentChapter is { } key)
        {
            if (ChapterStanding(frontierId, story, key) is { } chapter)
            {
                story = StoryAboard.Folded(story, secret, chapter.Adventure, chapter.Fired.Count);
            }
        }

        return StoryAboard.Missed(story, secret, handed, hull);
    }

    /// <summary>The Commander's notes on a story's cast member, by Frontier ID, story id and cast id; null for none.</summary>
    public Func<string?, string, string, string?> CastNotes { get; set; } = (_, _, _) => null;

    /// <summary>
    /// The current story's cast member <paramref name="castId"/> as this Commander meets them, for the Commander to answer;
    /// null when there is none, or the member has not been introduced, or the story is not running, is switched off or is
    /// without Odyssey. A written story's member is introduced by the first line of theirs that plays.
    /// </summary>
    public AdventureSpeaker? Answering(string? frontierId, string castId) =>
        stories.Current(frontierId) is { State: StoryState.Running, IsOff: false } story
        && !WithoutOdyssey(frontierId)
        && Hidden(story.Id) is { } secret
        && secret.Cast.FirstOrDefault(member => string.Equals(member.Id, castId, StringComparison.Ordinal)) is { Recorded: false } member
        && StoryIntroductions.Met(story, secret, member.Id)
            ? new AdventureSpeaker(member.Id, member.Shown(secret.Id, Gender()).Name, member.Who)
            {
                Role = member.Role,
                Language = member.Language,
                Notes = CastNotes(frontierId, secret.Id, member.Id),
            }
            : WrittenAnswering(frontierId, castId);

    /// <summary>The narrator's introduction owed before cast member <paramref name="castId"/> speaks in the current story, or null.</summary>
    public string? Introduction(string? frontierId, string? castId) =>
        stories.Current(frontierId) is { } story && Hidden(story.Id) is { } secret
            ? StoryIntroductions.Line(story, secret, Gender(), castId)
            : null;

    /// <summary>Records that the narrator said or posted the introduction of cast member <paramref name="castId"/> in story <paramref name="storyId"/>.</summary>
    public void Introduced(string? frontierId, string storyId, string castId)
    {
        var added = false;

        stories.Update(frontierId, storyId, story =>
        {
            added = story.IsCurrent && !story.Introduced.Contains(castId, StringComparer.Ordinal);

            return added ? story with { Introduced = [.. story.Introduced, castId] } : story;
        });

        if (added)
        {
            CastIntroduced?.Invoke();
        }
    }

    /// <summary>Whether the story has a cast member in two versions, so the Commander's gender must be set to pick it.</summary>
    public bool NeedsGenderFor(string id) => catalog().Secret(id) is { } secret && (secret.Parent is not null || secret.Cast.Any(speaker => speaker.Versions is not null));

    /// <summary>A cast member of story <paramref name="storyId"/>, current or not, as this Commander meets them, or null.</summary>
    public StorySpeakerShown? Speaker(string? frontierId, string storyId, string castId) =>
        catalog().Written(storyId) is { } written ? Shown(written, castId) : catalog().Secret(storyId)?.Speaker(castId, Gender());

    public StoryCatalog Catalog => catalog();

    /// <summary>The Commander's game state, for whether the ship they are in can reach the beacon.</summary>
    public Func<CommanderGameState?> Game { get; set; } = () => null;

    /// <summary>Every built-in Goals arc as it stands now, which a Goals story's clues and finale wait on; an empty list holds them.</summary>
    public Func<IReadOnlyList<GoalStanding>> Goals { get; set; } = () => [];

    /// <summary>The <see cref="Goals"/> the story with this id works: the arcs its card lists, or every arc.</summary>
    public IReadOnlyList<GoalStanding> GoalsOf(string? storyId) =>
        GoalClimb.Listed(Goals(), storyId is null ? null : catalog().Find(storyId)?.GoalArcs);

    /// <summary>How much the Commander likes each career, for the draw of a chapter's activities.</summary>
    public Func<Configuration.CareerRatingSettings?> Ratings { get; set; } = () => null;

    /// <summary>Raised as a chapter starts and stops being written, on the thread doing it.</summary>
    public event Action? WritingChanged;

    internal AdventureBook Book => book;

    /// <summary>Whether a chapter is being written for this Commander.</summary>
    public bool IsWriting(string? frontierId) => Holds(_writing, frontierId);

    /// <summary>How far the chapter being written for this Commander has got; null when none is.</summary>
    public StoryProgress? Progress(string? frontierId) => Held(_progress, frontierId);

    /// <summary>The time a replacement beat takes effect: after it is written, so events during the write do not count toward it.</summary>
    public Func<DateTimeOffset> Clock { get; set; } = () => DateTimeOffset.UtcNow;

    /// <summary>While true, <see cref="Tick"/> starts no chapter; a chapter that is due stays due.</summary>
    public Func<bool> PaidCallsStopped { get; set; } = () => false;

    /// <summary>Whether a replacement beat is being written for this Commander.</summary>
    public bool IsRewriting(string? frontierId) => Holds(_rewriting, frontierId);

    /// <summary>The beat of the running story's chapter that <see cref="RefuseBeatAsync"/> would replace, narrowed to the step it waits on, or null.</summary>
    public AdventureBeat? RefusableBeat(string? frontierId) =>
        stories.Current(frontierId) is { State: StoryState.Running, CurrentChapter: { } key }
        && book.Standing(frontierId, key) is { IsRefusable: true } standing
            ? standing.CurrentStepBeat
            : null;

    /// <summary>Raised when a LoadGame changes whether the game runs with Odyssey.</summary>
    public event Action? OdysseyChanged;

    /// <summary>
    /// Whether stories are off for want of Odyssey: the last LoadGame seen ran without it, or the current story's
    /// last one did. False before any LoadGame is seen.
    /// </summary>
    public bool WithoutOdyssey(string? frontierId)
    {
        lock (_gate)
        {
            if (_odyssey == false)
            {
                return true;
            }
        }

        return stories.Current(frontierId) is { IsWithoutOdyssey: true };
    }

    /// <summary>
    /// While the story files are swapped, skips the tick and journal events and refuses every chapter or beat write.
    /// False, and nothing held, while a chapter or a beat is being written for any Commander or another swap holds it.
    /// </summary>
    public bool HoldForSwitch()
    {
        lock (_gate)
        {
            if (_switching || _writing.Count > 0 || _rewriting.Count > 0 || _rewritingAdventures.Count > 0)
            {
                return false;
            }

            _switching = true;
            return true;
        }
    }

    /// <summary>Forgets the failed writes, narrated and remembered scans, openings and standings of the files swapped out, and ends the hold.</summary>
    public void ReleaseSwitch()
    {
        book.WalkAgain();

        lock (_gate)
        {
            _failed.Clear();
            _notStarted.Clear();
            _scans.Clear();
            _openings.Clear();
            _remembered.Clear();
            _switching = false;
        }
    }

    private bool Switching
    {
        get
        {
            lock (_gate)
            {
                return _switching;
            }
        }
    }

    /// <summary>Whether the last chapter could not be written and waits for <see cref="WriteNextAsync"/>.</summary>
    public bool WriteFailed(string? frontierId) => Holds(_failed, frontierId);

    /// <summary>
    /// Starts a story when none is current: sets the Backstory and writes chapter one, or makes its shelved run active
    /// again, paused, without writing. A written story starts chapter one as written, goes on where its shelved run was, and
    /// leaves the Backstory alone. Returns a refusal or null.
    /// </summary>
    public Task<string?> PickAsync(string? frontierId, string id, DateTimeOffset now, CancellationToken cancellationToken) =>
        PickAsync(frontierId, id, now, cancellationToken, false);

    private Task<string?> PickAsync(string? frontierId, string id, DateTimeOffset now, CancellationToken cancellationToken, bool switching)
    {
        if (catalog().Find(id) is not { } card)
        {
            return Task.FromResult<string?>("There is no story by that name.");
        }

        if (WithoutOdyssey(frontierId))
        {
            return Task.FromResult<string?>(NeedsOdyssey);
        }

        if (NeedsGenderFor(card.Id) && !CommanderGender.IsSet(Gender()))
        {
            return Task.FromResult<string?>(NeedsGender);
        }

        if (stories.Current(frontierId) is { } current)
        {
            return Task.FromResult<string?>(string.Equals(current.Id, card.Id, StringComparison.OrdinalIgnoreCase)
                ? $"{current.Title} is already your story."
                : $"{current.Title} is your story. Switch to change it.");
        }

        if (Unready(card.Id, card.Title) is { } unready)
        {
            return Task.FromResult<string?>(unready);
        }

        // The card's format decides, not the saved run's: the two can differ.
        if (card.IsWritten)
        {
            if (stories.Find(frontierId, card.Id) is { State: StoryState.Shelved, IsWritten: true } waiting)
            {
                Unshelve(frontierId, card, waiting, now);
                return Task.FromResult<string?>(null);
            }

            return PickWrittenAsync(frontierId, card, now, cancellationToken);
        }

        if (stories.Find(frontierId, card.Id) is { State: StoryState.Shelved } shelved)
        {
            Unshelve(frontierId, card, shelved, now);
            return Task.FromResult<string?>(null);
        }

        if (!switching)
        {
            stories.SetDefaultBackstory(frontierId, BackstoryBeforePick());
        }

        setBackstory(card.InYourWords);

        var narrated = card.Pacing.NarratedScan;
        var remembered = narrated ? 0 : BeaconsOnRecord(frontierId, card);
        var story = new Story
        {
            Id = card.Id,
            Title = card.Title,
            PublicLayer = card.Describe(withBeacon: remembered == 0),
            Length = card.Pacing.Key,
            PickedAt = now,
            BeaconScanAt = narrated || remembered > 0 ? now : null,
            BeaconNarrated = narrated,
            BeaconsRemembered = remembered,
            GoalsAtPick = card.Goals ? GoalClimb.Overall(GoalClimb.Listed(Goals(), card.GoalArcs)) : null,
        };

        stories.Save(frontierId, story);
        logger.LogInformation("Picked the story {Title}", card.Title);
        Began?.Invoke();

        var hidden = Hidden(card.Id);

        lock (_gate)
        {
            var who = frontierId ?? AdventureStore.NoCommander;

            if (hidden?.Opening is { Count: > 0 } opening)
            {
                _openings[who] = new StoryOpeningDue(card.Id, card.Title, opening);
            }
            else
            {
                _openings.Remove(who);
            }

            if (narrated)
            {
                _scans[who] = new StoryScanDue(card.Id, card.Title, hidden?.Scan);
            }

            if (remembered > 0)
            {
                _remembered[who] = new StoryRememberedDue(card.Id, card.Title);
            }
            else
            {
                _remembered.Remove(who);
            }
        }

        return WriteChapterAsync(frontierId, now, cancellationToken);
    }

    /// <summary>
    /// The beacon scans a story picked now would open with, 1 or 2: the most scanned in any other story of this Commander
    /// that recorded a real or remembered scan, in any state. 0 when none did, or the card sets <c>beaconTrip</c>, and the
    /// story flies to its own beacon, and 0 for a written story.
    /// </summary>
    public int BeaconsOnRecord(string? frontierId, StoryCard card) =>
        card.IsWritten || card.BeaconTrip || stories.BeaconForgotten(frontierId) ? 0 : ScansOnRecord(frontierId, card.Id);

    /// <summary>Whether any story of this Commander recorded a real or remembered scan, whether or not they asked to fly to a beacon again.</summary>
    public bool HasScanOnRecord(string? frontierId) => ScansOnRecord(frontierId, null) > 0;

    private int ScansOnRecord(string? frontierId, string? pickingId)
    {
        var most = stories.For(frontierId)
            .Where(story => !string.Equals(story.Id, pickingId, StringComparison.OrdinalIgnoreCase)
                            && (story.BeaconSystems.Count > 0 || story.BeaconsRemembered > 0))
            .Select(story => story.BeaconsScanned)
            .DefaultIfEmpty(0)
            .Max();

        return most == 0 ? 0 : Math.Clamp(most, 1, 2);
    }

    /// <summary>Whether picking this card now opens with the beacon scan behind the Commander, without a narrated scan line.</summary>
    public bool Remembers(string? frontierId, StoryCard card)
    {
        ArgumentNullException.ThrowIfNull(card);

        return !card.Pacing.NarratedScan && BeaconsOnRecord(frontierId, card) > 0;
    }

    /// <summary>Shelves the current story and picks another, or makes the other's shelved run active again.</summary>
    public Task<string?> SwitchAsync(string? frontierId, string id, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (WithoutOdyssey(frontierId))
        {
            return Task.FromResult<string?>(NeedsOdyssey);
        }

        if (NeedsGenderFor(id) && !CommanderGender.IsSet(Gender()))
        {
            return Task.FromResult<string?>(NeedsGender);
        }

        var switching = false;

        if (stories.Current(frontierId) is { } current)
        {
            if (string.Equals(current.Id, id, StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult<string?>($"{current.Title} is already your story.");
            }

            if (catalog().Find(id) is not { } card)
            {
                return Task.FromResult<string?>("There is no story by that name.");
            }

            if ((Unready(card.Id, card.Title) ?? ShelveRefusal(frontierId)) is { } refusal)
            {
                return Task.FromResult<string?>(refusal);
            }

            switching = true;
            Shelve(frontierId, current, now);

            if (card.IsWritten && !current.IsWritten)
            {
                RestoreBackstory(frontierId);
            }
        }

        return PickAsync(frontierId, id, now, cancellationToken, switching);
    }

    /// <summary>No story: shelves the current story and leaves none active. Writes files, so it never runs on the tick. Returns a refusal or null.</summary>
    public string? ShelveCurrent(string? frontierId, DateTimeOffset now)
    {
        if (stories.Current(frontierId) is not { } current)
        {
            return "No story is running.";
        }

        if (ShelveRefusal(frontierId) is { } refusal)
        {
            return refusal;
        }

        Shelve(frontierId, current, now);

        if (!current.IsWritten)
        {
            RestoreBackstory(frontierId);
        }

        return null;
    }

    /// <summary>Raised after a story is shelved, by a switch or by <see cref="ShelveCurrent"/>.</summary>
    public event Action? Shelved;

    private string? ShelveRefusal(string? frontierId) =>
        Switching ? Swapping
        : IsWriting(frontierId) || IsRewriting(frontierId) ? "A chapter is being written."
        : null;

    /// <summary>
    /// Shelves the story: drops the chapter or detour under way, leaving a marker so Resume writes that chapter again
    /// from where the Commander is, and switches the story off. A written story keeps its chapter, silent while it is off.
    /// </summary>
    private void Shelve(string? frontierId, Story story, DateTimeOffset now)
    {
        if (story.IsWritten)
        {
            stories.Update(frontierId, story.Id, saved => saved.PickedAt == story.PickedAt && saved.IsCurrent ? saved.Shelved(now) : saved);
            logger.LogInformation("{Title} is shelved", story.Title);
            Shelved?.Invoke();
            return;
        }

        var standing = WaitedOn(story) is { } key ? book.Standing(frontierId, key) : null;
        var rewrite = story.Rewrite ?? (story.Detour is { } detour
            ? new StoryRewrite(detour.Chapter, now, detour.Done)
            : standing is { IsDone: false } underWay
                ? new StoryRewrite(underWay.Adventure.Key, now, [.. underWay.Adventure.Beats.Take(underWay.Current).Select(beat => beat.Title)])
                : null);

        // Saved before the chapter is abandoned, so the tick never sees a running story with an abandoned chapter and pauses it.
        stories.Update(frontierId, story.Id, saved => saved.PickedAt == story.PickedAt && saved.IsCurrent
            ? saved.Shelved(now) with { Detour = null, Rewrite = rewrite, Backstory = saved.IsOff ? saved.Backstory : Backstory() }
            : saved);

        if (story.Detour is { } open)
        {
            book.Remove(frontierId, open.Key);
        }
        else if (rewrite is not null && standing is { Adventure.IsActive: true })
        {
            book.Abandon(frontierId, standing.Adventure.Key, now);
        }

        logger.LogInformation("{Title} is shelved", story.Title);
        Shelved?.Invoke();
    }

    /// <summary>
    /// Makes a shelved run active again, paused, and brings back the Backstory saved with it, or its card's words. A written
    /// story's runs at once, with the Backstory left alone.
    /// </summary>
    private void Unshelve(string? frontierId, StoryCard card, Story shelved, DateTimeOffset now)
    {
        if (!shelved.IsWritten)
        {
            setBackstory(shelved.Backstory ?? card.InYourWords);
        }

        stories.Update(frontierId, card.Id, saved => saved.PickedAt == shelved.PickedAt && saved.State == StoryState.Shelved
            ? saved.IsWritten ? saved.Unshelved(now).Resumed(now) : saved.Unshelved(now)
            : saved);
        logger.LogInformation("{Title} is active again", card.Title);
        Began?.Invoke();
    }

    /// <summary>Ends the current story and moves its chapters to the archive.</summary>
    public string? Abandon(string? frontierId, DateTimeOffset now)
    {
        if (stories.Current(frontierId) is not { } current)
        {
            return "No story is running.";
        }

        Stop(frontierId, current, StoryState.Ended, now, restoreBackstory: !current.IsWritten);
        return null;
    }

    /// <summary>What a run ended as withdrawn says on its page and in its message.</summary>
    public const string WithdrawnSentence = "This story was withdrawn, so it has ended.";

    /// <summary>
    /// Ends every Commander's run that is running, paused, shelved or switched off and is not of a written story. Writes
    /// files, so it never runs on the tick. Returns how many it ended.
    /// </summary>
    public int EndUnwritten(DateTimeOffset now) => EndWithdrawn(story => !story.IsWritten, now);

    /// <summary>
    /// Ends every Commander's playable run whose story is not in <paramref name="listed"/>, the ids on a list fetched
    /// this session, unless the catalog's card for it is <see cref="StoryCard.Unpublished"/>. Writes files, so it never
    /// runs on the tick. Returns how many it ended.
    /// </summary>
    public int EndUnlisted(IReadOnlyCollection<string> listed, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(listed);

        return EndWithdrawn(
            story => !listed.Contains(story.Id, StringComparer.OrdinalIgnoreCase) && catalog().Find(story.Id) is not { Unpublished: true },
            now);
    }

    private int EndWithdrawn(Func<Story, bool> withdrawn, DateTimeOffset now)
    {
        var ended = 0;

        foreach (var (frontierId, run) in stories.All().Where(pair => pair.Story.IsCurrentOrShelved && withdrawn(pair.Story)).ToList())
        {
            var held = run is { IsCurrent: true, IsOff: false, IsWritten: false };

            Stop(frontierId, run with { Withdrawn = true }, StoryState.Ended, now, restoreBackstory: held);
            ended++;

            if (run.IsCurrent)
            {
                Withdrew?.Invoke(run.Title, WithdrawnSentence);
            }
        }

        return ended;
    }

    /// <summary>The refusal for deleting the active run.</summary>
    public const string ActiveRunRefusal = "The active story's run cannot be deleted.";

    /// <summary>The refusal for deleting a shelved run.</summary>
    public const string ShelvedRunRefusal = "A shelved story can come back, so its run cannot be deleted. Abandon it first.";

    /// <summary>
    /// Deletes a finished or stopped run: its record in the story file, its folder of lines and clips, and its archived chapters.
    /// Refuses the active run and a shelved one. Writes files, so it never runs on the tick. Returns a refusal or null.
    /// </summary>
    public string? DeleteRun(string? frontierId, Story run)
    {
        ArgumentNullException.ThrowIfNull(run);

        if (stories.For(frontierId).FirstOrDefault(saved => saved.Id == run.Id && saved.PickedAt == run.PickedAt) is not { } saved)
        {
            return "That story run is no longer on file.";
        }

        if (saved.IsCurrent)
        {
            return ActiveRunRefusal;
        }

        if (saved.State == StoryState.Shelved)
        {
            return ShelvedRunRefusal;
        }

        stories.Remove(frontierId, saved);
        Records?.Delete(frontierId, saved);
        Archive.RemoveWhere(frontierId, chapter => chapter.Of(saved));
        book.Store.RemoveWhere(frontierId, adventure => saved.Chapters.Contains(adventure.Key, StringComparer.OrdinalIgnoreCase));
        logger.LogInformation("Deleted the run of {Title} picked {PickedAt}", saved.Title, saved.PickedAt);
        return null;
    }

    /// <summary>Ends a shelved run. Writes files, so it never runs on the tick. Returns a refusal or null.</summary>
    public string? AbandonShelved(string? frontierId, Story run, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(run);

        if (stories.For(frontierId).FirstOrDefault(saved => saved.Id == run.Id && saved.PickedAt == run.PickedAt) is not { State: StoryState.Shelved } shelved)
        {
            return "That story run is not shelved.";
        }

        Stop(frontierId, shelved, StoryState.Abandoned, now, restoreBackstory: false);
        return null;
    }

    /// <summary>
    /// Deletes what the Commander had before erasing their pilot data at <paramref name="erasedAt"/>: stories picked at or
    /// before it, their chapters filed and archived, and adventures accepted or written at or before it. An archived
    /// chapter with no run on record goes by its own time. Writes files,
    /// so it never runs on the tick; running it again changes nothing.
    /// </summary>
    public void ForgetErased(string frontierId, DateTimeOffset erasedAt)
    {
        ArgumentNullException.ThrowIfNull(frontierId);

        var defaultBackstory = stories.DefaultBackstory(frontierId);
        var stopped = stories.RemovePickedBy(frontierId, erasedAt);
        var kept = stories.For(frontierId);

        foreach (var run in stopped)
        {
            Records?.Delete(frontierId, run);
        }

        var adventures = book.Store.RemoveWhere(frontierId, adventure =>
            (adventure.AcceptedAt ?? adventure.Written) is not { } at
            || at <= erasedAt
            || (adventure.StoryId is { } id && !kept.Any(story => string.Equals(story.Id, id, StringComparison.OrdinalIgnoreCase))));

        var chapters = Archive.RemoveWhere(frontierId, chapter =>
            (chapter.PickedAt ?? chapter.Adventure.AcceptedAt ?? chapter.Adventure.Written) is not { } at || at <= erasedAt);

        if (stopped.FirstOrDefault(story => story.IsCurrent) is { IsWritten: false } current
            && catalog().Find(current.Id) is { } card
            && string.Equals(Backstory(), card.InYourWords, StringComparison.Ordinal))
        {
            setBackstory(defaultBackstory ?? "");
        }

        if (stopped.Count + adventures + chapters > 0)
        {
            logger.LogInformation(
                "Erased pilot data deleted {Stories} stories, {Adventures} adventures and {Chapters} archived chapters",
                stopped.Count,
                adventures,
                chapters);
        }
    }

    /// <summary>Begins a paused story's chapter again, or writes it again when it is no longer on file.</summary>
    public async Task<string?> ResumeAsync(string? frontierId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (stories.Current(frontierId) is not { State: StoryState.Paused } paused)
        {
            return "No story is paused.";
        }

        if (VoicesMissing(paused.Id) is { Count: > 0 } missing)
        {
            return StoryVoices.Paused(paused.Title, missing);
        }

        if (paused.Rewrite is not null)
        {
            stories.Save(frontierId, paused.Resumed(now));
            Began?.Invoke();
            return await WriteChapterAsync(frontierId, now, cancellationToken).ConfigureAwait(false);
        }

        if (paused.Detour is { } detour && book.Standing(frontierId, detour.Key) is { } detourStanding)
        {
            if (detourStanding.Adventure.IsAbandoned && book.Begin(frontierId, detour.Key, now) is { } detourRefusal)
            {
                return detourRefusal;
            }

            stories.Save(frontierId, paused.Resumed(now));
            Began?.Invoke();
            return null;
        }

        if (paused.Detour is not null)
        {
            stories.Save(frontierId, paused.Resumed(now));
            Began?.Invoke();
            return await WriteChapterAsync(frontierId, now, cancellationToken).ConfigureAwait(false);
        }

        if (paused.CurrentChapter is { } doneKey && book.Standing(frontierId, doneKey) is { IsDone: true, Adventure.IsActive: true })
        {
            stories.Save(frontierId, paused.Resumed(now));
            Began?.Invoke();
            return null;
        }

        if (paused.CurrentChapter is { } key && book.Store.Find(frontierId, key) is not null)
        {
            if (book.Begin(frontierId, key, now) is { } refusal)
            {
                return refusal;
            }

            stories.Save(frontierId, paused.Resumed(now));
            Began?.Invoke();
            return null;
        }

        stories.Save(frontierId, paused.Resumed(now) with { Chapters = [.. paused.Chapters.SkipLast(1)] });
        Began?.Invoke();
        return await WriteChapterAsync(frontierId, now, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Moves the current story forward so the target is due now: drops the current chapter and has the next one written
    /// at the new stage. Refused while a chapter is being written.
    /// </summary>
    public Task<string?> JumpAsync(string? frontierId, StoryJumpTarget target, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (IsWriting(frontierId))
        {
            return Task.FromResult<string?>("A chapter is being written.");
        }

        if (stories.Current(frontierId) is not { } current)
        {
            return Task.FromResult<string?>("No story is running.");
        }

        if (current.IsWritten)
        {
            return Task.FromResult<string?>("The chapters of this story cannot be skipped.");
        }

        if (StoryJump.Jump(current, target, now) is not { } jumped)
        {
            return Task.FromResult(StoryJump.Refusal(current, target));
        }

        if (jumped.CurrentChapter is { } key)
        {
            book.Remove(frontierId, key);
        }

        if (current.Detour is { } detour)
        {
            book.Remove(frontierId, detour.Key);
            jumped = jumped with { Detour = null };
        }

        jumped = jumped with { Rewrite = null };

        stories.Save(frontierId, jumped.State == StoryState.Paused ? jumped : jumped.Paused(now));
        return ResumeAsync(frontierId, now, cancellationToken);
    }

    /// <summary>Writes the chapter the running story is owed, after a failure.</summary>
    public Task<string?> WriteNextAsync(string? frontierId, DateTimeOffset now, CancellationToken cancellationToken) =>
        stories.Current(frontierId) is { State: StoryState.Running }
            ? WriteChapterAsync(frontierId, now, cancellationToken)
            : Task.FromResult<string?>("No story is running.");

    /// <summary>
    /// Replaces the beat the running story's chapter is waiting on, and every beat after it, with new ones, and remembers
    /// the activity as refused for the rest of the story. Returns a refusal or null; on a refusal the chapter is as it was.
    /// </summary>
    public Task<string?> RefuseBeatAsync(string? frontierId, CancellationToken cancellationToken) =>
        IsWrittenStory(frontierId)
            ? Task.FromResult<string?>(FixedObjectives)
            : RefuseObjectiveAsync(new ChapterObjective(this, frontierId), cancellationToken);

    /// <summary>
    /// Has the current objective of the active short story <paramref name="key"/> and the ones after it written again from the
    /// Commander's remark, and holds the result as that story's proposal. Changes nothing in the adventure.
    /// </summary>
    public Task<ObjectiveProposalOutcome> ReviseAdventureObjectiveAsync(
        string? frontierId, string key, string remark, IReadOnlyList<AdventureRemark> exchange, CancellationToken cancellationToken) =>
        ReviseAsync(new ShortStoryObjective(this, frontierId, key), remark, exchange, cancellationToken);

    /// <summary>Replaces the current objective of a short story and the ones after it with the held proposal. Returns a refusal or null; the refused proposal is dropped.</summary>
    public string? ApplyAdventureObjective(string? frontierId, string key) => Apply(new ShortStoryObjective(this, frontierId, key));

    /// <summary>Drops the proposal held for a short story.</summary>
    public void DiscardAdventureObjective(string? frontierId, string key) => new ShortStoryObjective(this, frontierId, key).Discard();

    /// <summary>
    /// Replaces the current objective of a short story and the ones after it with new ones that do not ask for the replaced
    /// activity. Returns a refusal or null; on a refusal the adventure is as it was.
    /// </summary>
    public Task<string?> RefuseAdventureBeatAsync(string? frontierId, string key, CancellationToken cancellationToken) =>
        RefuseObjectiveAsync(new ShortStoryObjective(this, frontierId, key), cancellationToken);

    /// <summary>
    /// Fires the beat the running story's chapter is waiting on as if the journal had shown it; with no story running, the
    /// one active short story's. Returns a refusal or null.
    /// </summary>
    public string? MarkObjectiveDone(string? frontierId, DateTimeOffset now)
    {
        var (key, refusal) = ObjectiveKey(
            frontierId,
            "Your story is paused. Resume it first, or press Mark done on the page of the story you mean.",
            "Press Mark done on the page of the one you mean.");

        return key is null ? refusal : MarkObjectiveDone(frontierId, key, now);
    }

    /// <summary>
    /// Sets a detour on the running story's chapter: a one-step objective of <paramref name="trigger"/> with no lines, outside
    /// the chapter count, and the chapter set aside with <paramref name="words"/> as its reason. Once the detour fires, the
    /// chapter is written again at the same number. Writes files, so it never runs on the tick. Returns a refusal or null.
    /// </summary>
    public string? SetDetour(string? frontierId, AdventureTrigger trigger, string title, string words, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(trigger);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(words);

        if (IsWrittenStory(frontierId))
        {
            return FixedObjectives;
        }

        if (Switching)
        {
            return Swapping;
        }

        if (!Claim(frontierId))
        {
            return "An objective is being written.";
        }

        try
        {
            var story = stories.Current(frontierId);
            var standing = story?.CurrentChapter is { } chapterKey ? book.Standing(frontierId, chapterKey) : null;

            if (DetourRefusal(frontierId, story, standing, trigger) is { } refusal)
            {
                return refusal;
            }

            if (BeginDetour(frontierId, story!, trigger, title, words, now) is not { } key)
            {
                return "The detour could not be saved.";
            }

            var chapter = standing!.Adventure;
            var done = chapter.Beats.Take(standing.Current).Select(beat => beat.Title).ToList();

            // The detour is saved before the chapter is set aside, so the tick never sees a set-aside chapter with no detour and writes the next one.
            stories.Save(frontierId, story! with
            {
                Detour = new StoryDetour(key, chapter.Key, words.Trim(), now, done),
                ChangedChapters = story.ChangedChapters.Contains(chapter.Key) ? story.ChangedChapters : [.. story.ChangedChapters, chapter.Key],
            });

            if (book.SetAside(frontierId, chapter.Key, words.Trim(), now) is { } setAside)
            {
                stories.Save(frontierId, story);
                book.Remove(frontierId, key);
                return setAside;
            }

            logger.LogInformation("{Title}: {Chapter} was set aside for a detour", story.Title, chapter.Name);
            return null;
        }
        finally
        {
            Release(frontierId);
        }
    }

    /// <summary>
    /// Sets the running story's current chapter aside to be written again, at the same number, from where the Commander is;
    /// during an open detour, drops the detour instead. The tick writes the chapter. Works on any objective of the chapter.
    /// Writes files, so it never runs on the tick. Returns a refusal or null.
    /// </summary>
    public string? RewriteChapter(string? frontierId, DateTimeOffset now)
    {
        if (IsWrittenStory(frontierId))
        {
            return FixedObjectives;
        }

        if (Switching)
        {
            return Swapping;
        }

        if (!Claim(frontierId))
        {
            return "An objective is being written.";
        }

        try
        {
            var story = stories.Current(frontierId);
            var standing = story is not null && WaitedOn(story) is { } waitedOn ? book.Standing(frontierId, waitedOn) : null;

            if (RewriteRefusal(frontierId, story, standing) is { } refusal)
            {
                return refusal;
            }

            if (story!.Detour is { } detour)
            {
                // The marker and the dropped detour are one save, so the tick never sees both a marker and a finished detour.
                stories.Save(frontierId, story with { Detour = null, Rewrite = new StoryRewrite(detour.Chapter, now, detour.Done) });
                book.Remove(frontierId, detour.Key);
                logger.LogInformation("{Title}: the detour was dropped to write its chapter again", story.Title);
                return null;
            }

            var chapter = standing!.Adventure;
            var done = chapter.Beats.Take(standing.Current).Select(beat => beat.Title).ToList();

            // The marker is saved before the chapter is set aside, so the tick never sees a set-aside chapter with no marker and writes the next one.
            stories.Save(frontierId, story with
            {
                Rewrite = new StoryRewrite(chapter.Key, now, done),
                ChangedChapters = story.ChangedChapters.Contains(chapter.Key) ? story.ChangedChapters : [.. story.ChangedChapters, chapter.Key],
            });

            if (book.SetAside(frontierId, chapter.Key, RewriteReason, now) is { } setAside)
            {
                stories.Save(frontierId, story);
                return setAside;
            }

            logger.LogInformation("{Title}: {Chapter} was set aside to be written again", story.Title, chapter.Name);
            return null;
        }
        finally
        {
            Release(frontierId);
        }
    }

    /// <summary>The ending reason of a chapter set aside to be written again.</summary>
    public const string RewriteReason = "The Commander asked for this chapter to be written again from where they are.";

    /// <summary>Why the running story's chapter cannot be written again now, or null.</summary>
    private string? RewriteRefusal(string? frontierId, Story? story, AdventureStanding? standing)
    {
        if (story is null)
        {
            return "No story is running.";
        }

        if (story.State != StoryState.Running)
        {
            return "Resume the story first.";
        }

        if (WithoutOdyssey(frontierId))
        {
            return NeedsOdyssey;
        }

        if (standing is not { Adventure.IsActive: true, IsDone: false, CurrentBeat: not null })
        {
            return "The story is not waiting on an objective.";
        }

        if (standing.InChoice)
        {
            return AdventureStanding.ChoiceRefusal;
        }

        if (IsWriting(frontierId))
        {
            return "A chapter is being written.";
        }

        return story.BeaconScanAt is null
            && Reach() is { InReach: false, Why: { } why }
            ? $"The ship you are in cannot reach a Guardian beacon: {why}."
            : null;
    }

    /// <summary>Whether the nearest Guardian beacon is in reach of the ship flown or any ship the Commander owns.</summary>
    private BeaconReach Reach() =>
        Game() is { } game
            ? BeaconReach.Of(here(), game.Ship, game.Carrier.Owned, game.Fleet, game.Loadouts)
            : BeaconReach.Of(here(), ShipLoadout.Unknown, false);

    /// <summary>Writes and begins a detour adventure for <paramref name="story"/>; returns its key, or null when it could not be saved.</summary>
    private string? BeginDetour(string? frontierId, Story story, AdventureTrigger trigger, string title, string words, DateTimeOffset now)
    {
        var key = UniqueKey(frontierId, story, "detour");
        var detour = new Adventure
        {
            Key = key,
            Name = title.Trim(),
            Source = AdventureSource.Generated,
            Written = now,
            StoryId = story.Id,
            Detour = true,
            Beats = [new AdventureBeat { Title = title.Trim(), Steps = [new BeatStep { Trigger = trigger, Reason = words.Trim() }] }],
        };

        if ((book.Write(frontierId, detour) ?? book.Begin(frontierId, key, now)) is { } written)
        {
            logger.LogWarning("{Title}: the detour could not be saved: {Why}", story.Title, written);
            book.Remove(frontierId, key);
            return null;
        }

        return key;
    }

    /// <summary>
    /// Replaces the open detour of the running story with a one-step objective of <paramref name="trigger"/>. The chapter
    /// it interrupted stays set aside. Writes files, so it never runs on the tick. Returns a refusal or null.
    /// </summary>
    private string? ReplaceDetour(string? frontierId, AdventureTrigger trigger, string title, string words, DateTimeOffset now)
    {
        if (!Claim(frontierId))
        {
            return "An objective is being written.";
        }

        try
        {
            if (stories.Current(frontierId) is not { State: StoryState.Running, Detour: { } open } story)
            {
                return "The story changed while the objective was being written.";
            }

            if (DetourBarred(frontierId, story, trigger) is { } barred)
            {
                return barred;
            }

            if (BeginDetour(frontierId, story, trigger, title, words, now) is not { } key)
            {
                return "The detour could not be saved.";
            }

            // The new detour is saved before the old one is removed, so the tick never finds the story's detour missing and pauses it.
            stories.Save(frontierId, story with { Detour = open with { Key = key, Words = words.Trim(), At = now } });
            book.Remove(frontierId, open.Key);
            logger.LogInformation("{Title}: the detour was replaced", story.Title);
            return null;
        }
        finally
        {
            Release(frontierId);
        }
    }

    /// <summary>Why <paramref name="trigger"/> may not be a detour of <paramref name="story"/>: an activity it refused or the Commander barred; null otherwise.</summary>
    private string? DetourBarred(string? frontierId, Story story, AdventureTrigger trigger)
    {
        if (CrimeRefused() && CrimeObjectives.Is(trigger))
        {
            return "You set Crime to 0, so a detour cannot ask you to commit a crime.";
        }

        if (!RefusedActivities.Refuses(WithBar(frontierId, story).Refused, trigger.Kind, trigger.MissionFamily, trigger.Event, RefusedActivities.ToolOf(trigger.Where)))
        {
            return null;
        }

        return RefusedActivities.Key(trigger) is { } refused
            ? $"This story no longer asks for {RefusedActivities.Phrase(refused)}, so a detour cannot either."
            : "This story no longer asks for that.";
    }

    /// <summary>The detour proposal held for this Commander, or null.</summary>
    public DetourProposal? Detour(string? frontierId) => Held(_detours, frontierId);

    /// <summary>
    /// The beat the running story waits on, narrowed to its step, when Change objective may replace it with a detour: the
    /// open detour, or a chapter objective other than the beacon scan. Null otherwise.
    /// </summary>
    public AdventureBeat? ChangeableBeat(string? frontierId) =>
        stories.Current(frontierId) is { State: StoryState.Running } story
        && WaitedOn(story) is { } key
        && book.Standing(frontierId, key) is { IsRefusable: true } standing
            ? standing.CurrentStepBeat
            : null;

    /// <summary>Whether the running story waits on a detour rather than a chapter.</summary>
    public bool OnDetour(string? frontierId) => stories.Current(frontierId)?.Detour is not null;

    /// <summary>
    /// Turns the Commander's <paramref name="words"/> into a detour for the objective the story waits on, with one small model
    /// call, and holds it as the Commander's proposal. <paramref name="earlier"/> is the held proposal when they are answering
    /// a question or saying something else. Changes nothing in the story.
    /// </summary>
    public async Task<DetourOutcome> ProposeDetourAsync(string? frontierId, string words, DetourProposal? earlier, CancellationToken cancellationToken)
    {
        if (IsWrittenStory(frontierId))
        {
            return new DetourOutcome(null, FixedObjectives);
        }

        if (string.IsNullOrWhiteSpace(words))
        {
            return new DetourOutcome(null, "Say what you would rather do.");
        }

        if (Detours is not { } detours)
        {
            return new DetourOutcome(null, "A different objective needs a language model to write it, and none is configured.");
        }

        if (Changeable(frontierId) is { Refusal: { } refusal })
        {
            return new DetourOutcome(null, refusal);
        }

        if (!Claim(frontierId))
        {
            return new DetourOutcome(null, "A different objective is already being written.");
        }

        try
        {
            if (Changeable(frontierId) is not { Story: { } story, Standing: { CurrentTrigger: { } current } standing })
            {
                return new DetourOutcome(null, "The story is not waiting on an objective.");
            }

            var trimmed = words.Trim();
            var exchange = earlier?.Exchange ?? [];
            var questions = earlier?.Questions ?? 0;
            logger.LogInformation("Objective change asked: {Remark}", trimmed);

            var answer = await detours.ProposeAsync(
                new DetourAsk(trimmed, exchange, questions, current, WithBar(frontierId, story).Refused, CrimeRefused()), cancellationToken).ConfigureAwait(false);

            var proposal = new DetourProposal(
                story.Id, story.PickedAt, standing.Adventure.Key, standing.Current, standing.CurrentStep, current, answer,
                [.. exchange, new AdventureRemark(trimmed, answer.Reply)], questions + (answer.IsQuestion ? 1 : 0));

            if (DetourMoved(frontierId, proposal) is { } moved)
            {
                return new DetourOutcome(null, moved);
            }

            lock (_gate)
            {
                _detours[frontierId ?? AdventureStore.NoCommander] = proposal;
            }

            return new DetourOutcome(proposal, null);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(ex, "Proposing a detour failed");
            return new DetourOutcome(null, "The objective could not be written. Say it again and I will try a new draft.");
        }
        finally
        {
            Release(frontierId);
        }
    }

    /// <summary>
    /// Sets the held proposal's detour, or the option at <paramref name="option"/> of its question, in place of the objective
    /// the story waits on: setting the chapter aside, or replacing the open detour. Returns a refusal or null; the proposal is
    /// dropped either way.
    /// </summary>
    public string? ApplyDetour(string? frontierId, int? option = null)
    {
        if (Detour(frontierId) is not { } proposal)
        {
            return "There is no change to apply.";
        }

        if (Switching)
        {
            return Swapping;
        }

        if (IsWriting(frontierId) || IsRewriting(frontierId))
        {
            return "An objective is being written.";
        }

        var step = option is { } index ? proposal.Answer.Options.ElementAtOrDefault(index) : proposal.Answer.Step;

        if (step is null)
        {
            return "There is no change to apply.";
        }

        DiscardDetour(frontierId);

        var words = option is null ? proposal.Words : $"{proposal.Words} {step.Title}.";
        var refusal = DetourMoved(frontierId, proposal)
            ?? (OnDetour(frontierId)
                ? ReplaceDetour(frontierId, step.Trigger, step.Title, words, Clock())
                : SetDetour(frontierId, step.Trigger, step.Title, words, Clock()));

        if (refusal is null && RefusedActivities.Key(proposal.Interrupted) is { } interrupted)
        {
            Bars?.Count(frontierId, interrupted);
        }

        return refusal;
    }

    /// <summary>Drops the held detour proposal.</summary>
    public void DiscardDetour(string? frontierId)
    {
        lock (_gate)
        {
            _detours.Remove(frontierId ?? AdventureStore.NoCommander);
        }
    }

    /// <summary>The running story and the standing it waits on, or why its objective cannot be changed now.</summary>
    private (Story? Story, AdventureStanding? Standing, string? Refusal) Changeable(string? frontierId)
    {
        var story = stories.Current(frontierId);
        var standing = story is not null && WaitedOn(story) is { } key ? book.Standing(frontierId, key) : null;

        var refusal = story is null ? "No story is running."
            : story.State != StoryState.Running ? "Resume the story first."
            : WithoutOdyssey(frontierId) ? NeedsOdyssey
            : standing is not { Adventure.IsActive: true, IsDone: false, CurrentBeat: not null, CurrentTrigger: not null } ? "The story is not waiting on an objective."
            : standing.InChoice ? AdventureStanding.ChoiceRefusal
            : !standing.IsRefusable ? "The Guardian beacon scan ends act one, so that objective cannot be changed."
            : IsWriting(frontierId) ? "A chapter is being written."
            : null;

        return refusal is null ? (story, standing, null) : (null, null, refusal);
    }

    /// <summary>Why <paramref name="proposal"/> no longer fits the objective the story waits on, or null.</summary>
    private string? DetourMoved(string? frontierId, DetourProposal proposal)
    {
        if (stories.Current(frontierId) is not { State: StoryState.Running } story
            || story.Id != proposal.StoryId
            || story.PickedAt != proposal.PickedAt
            || WaitedOn(story) != proposal.WaitedOn)
        {
            return "The story changed while the objective was being written.";
        }

        return book.Standing(frontierId, proposal.WaitedOn) is { Adventure.IsActive: true, IsDone: false, CurrentTrigger: { } trigger } standing
               && standing.Current == proposal.Beat
               && standing.CurrentStep == proposal.Step
               && trigger.Describe() == proposal.Interrupted.Describe()
            ? null
            : "The story has moved on from that objective.";
    }

    /// <summary>Why a detour cannot be set on <paramref name="story"/>'s chapter now, or null.</summary>
    private string? DetourRefusal(string? frontierId, Story? story, AdventureStanding? standing, AdventureTrigger trigger)
    {
        if (story is null)
        {
            return "No story is running.";
        }

        if (story.Detour is not null)
        {
            return "A detour is already under way.";
        }

        return story.State != StoryState.Running ? "Resume the story first."
            : WithoutOdyssey(frontierId) ? NeedsOdyssey
            : standing is not { Adventure.IsActive: true, IsDone: false, CurrentBeat: not null } ? "The story is not waiting on an objective."
            : standing.InChoice ? AdventureStanding.ChoiceRefusal
            : !standing.IsRefusable ? "The Guardian beacon scan ends act one, so that objective cannot be set aside."
            : IsWriting(frontierId) ? "A chapter is being written."
            : DetourBarred(frontierId, story, trigger);
    }

    /// <summary>
    /// The system the objective <see cref="MarkObjectiveDone(string?, DateTimeOffset)"/> would mark is in, or a refusal:
    /// no story, a paused story, several short stories, or an objective with no place.
    /// </summary>
    public (string? System, string? Refusal) ObjectiveSystem(string? frontierId)
    {
        var (key, refusal) = ObjectiveKey(
            frontierId,
            "Your story is paused. Resume it first.",
            "Say which one on its page.");

        if (key is null)
        {
            return (null, refusal);
        }

        return book.Standing(frontierId, key) is { } standing && AdventureNudge.Destination(standing) is { } system
            ? (system, null)
            : (null, "That objective has no system to go to.");
    }

    /// <summary>
    /// The objective <see cref="MarkObjectiveDone(string?, DateTimeOffset)"/> selects, but a paused stock story is returned and
    /// flagged. Null with no story, with several short stories under way, or with nothing active.
    /// </summary>
    public ShownObjective? CurrentObjective(string? frontierId)
    {
        if (stories.Current(frontierId) is { } story
            && WaitedOn(story) is { } chapter
            && book.Standing(frontierId, chapter) is { Adventure.IsActive: true, IsDone: false } standing)
        {
            return new ShownObjective(standing, story.Title, !IsRunning(frontierId));
        }

        var shortStories = book.Standings(frontierId)
            .Where(standing => standing.Adventure is { StoryId: null, IsActive: true } && !standing.IsDone)
            .ToList();

        return shortStories.Count == 1 ? new ShownObjective(shortStories[0], shortStories[0].Adventure.Name, false) : null;
    }

    /// <summary>The key of the adventure the story waits on: its open detour, otherwise its current chapter.</summary>
    private static string? WaitedOn(Story story) => story.Detour?.Key ?? story.CurrentChapter;

    private (string? Key, string? Refusal) ObjectiveKey(string? frontierId, string pausedRefusal, string severalAdvice)
    {
        if (stories.Current(frontierId) is { } story
            && WaitedOn(story) is { } chapter
            && book.Standing(frontierId, chapter) is { Adventure.IsActive: true, IsDone: false })
        {
            return IsRunning(frontierId) ? (chapter, null) : (null, pausedRefusal);
        }

        var shortStories = book.Standings(frontierId)
            .Where(standing => standing.Adventure is { StoryId: null, IsActive: true } && !standing.IsDone)
            .Select(standing => standing.Adventure)
            .ToList();

        return shortStories.Count switch
        {
            1 => (shortStories[0].Key, null),
            0 => (null, stories.Current(frontierId) is not { CurrentChapter: not null }
                ? "No story is under way."
                : IsRunning(frontierId) ? "The story is not waiting on an objective." : "Resume the story first."),
            _ => (null, $"{string.Join(", ", shortStories.SkipLast(1).Select(adventure => adventure.Name))} and {shortStories[^1].Name} are under way. "
                 + severalAdvice),
        };
    }

    /// <summary>
    /// Fires the beat the chapter or short story <paramref name="key"/> is waiting on as if the journal had shown it. With
    /// <paramref name="beat"/>, refuses when the story is no longer waiting on that beat. Returns a refusal or null.
    /// </summary>
    public string? MarkObjectiveDone(string? frontierId, string key, DateTimeOffset now, int? beat = null)
    {
        if (MarkDoneRefusal(frontierId, key) is { } refusal)
        {
            return refusal;
        }

        if (book.Standing(frontierId, key) is not { } standing)
        {
            return "There is no such story.";
        }

        if (beat is { } expected && standing.Current != expected)
        {
            return "The story has moved on from that objective.";
        }

        long? beaconAddress = null;
        if (standing is { CurrentTrigger: { Kind: TriggerKind.Beacon } beacon, Adventure.Scripted: false })
        {
            if (beacon.SystemAddress is not { } address || !GuardianCores.Beacons.ContainsKey(address))
            {
                return "The beacon beat has no beacon system to scan.";
            }

            beaconAddress = address;
        }

        if (book.Step(frontierId, key, now, AdventureFold.CommanderSource) is { } stepped)
        {
            return stepped;
        }

        if (beaconAddress is not null && RecordSteppedScan(frontierId, beaconAddress, now) is { } unrecorded)
        {
            return unrecorded;
        }

        logger.LogInformation("{Adventure}: beat {Beat} was marked done by the Commander", standing.Adventure.Name, standing.Current + 1);
        return null;
    }

    /// <summary>Whether a story is waiting on a choice the Commander can make now, for the phrases that make it.</summary>
    public bool ChoiceOpen(string? frontierId) => Choosing(frontierId) is not null;

    /// <summary>Chooses option <paramref name="option"/>, from zero, of the open choice: the running story's chapter's, or with none the one short story's.</summary>
    public AdventureChoiceOutcome Choose(string? frontierId, int option, DateTimeOffset now) =>
        Choosing(frontierId) is { } standing
            ? book.Choose(frontierId, standing.Adventure.Key, option, now)
            : AdventureChoiceOutcome.Refused(AdventureChoiceOutcome.NoChoice);

    /// <summary>The standing whose choice is open: the running story's chapter, or with none the one short story waiting on a choice; null when neither is.</summary>
    private AdventureStanding? Choosing(string? frontierId)
    {
        if (Switching)
        {
            return null;
        }

        if (stories.Current(frontierId) is { CurrentChapter: { } chapter } && IsRunning(frontierId) && !WithoutOdyssey(frontierId)
            && book.Standing(frontierId, chapter) is { OpenChoice: not null } running)
        {
            return running;
        }

        var open = book.Standings(frontierId).Where(standing => standing.Adventure.StoryId is null && standing.OpenChoice is not null).ToList();

        return open.Count == 1 ? open[0] : null;
    }

    /// <summary>Why the objective of the chapter or short story <paramref name="key"/> cannot be marked done now, or null.</summary>
    public string? MarkDoneRefusal(string? frontierId, string key)
    {
        if (book.Standing(frontierId, key) is not { } standing)
        {
            return "There is no such story.";
        }

        if (!standing.Adventure.IsActive || standing.CurrentBeat is null)
        {
            return "That story is not waiting on an objective.";
        }

        if (standing.Adventure.StoryId is not null)
        {
            if (stories.Current(frontierId) is not { } story || !string.Equals(WaitedOn(story), key, StringComparison.Ordinal))
            {
                return "That chapter is not the one your story is on.";
            }

            if (!IsRunning(frontierId))
            {
                return "Resume the story first.";
            }

            if (WithoutOdyssey(frontierId))
            {
                return NeedsOdyssey;
            }
        }

        if (Switching)
        {
            return Swapping;
        }

        if (IsWriting(frontierId) || IsRewriting(frontierId))
        {
            return "A different objective is being written.";
        }

        return null;
    }

    /// <summary>Replaces what <paramref name="standing"/> waits on from <paramref name="draft"/>: its current step when the beat has several, otherwise the beat and those after it.</summary>
    private string? Replace(string? frontierId, string key, AdventureStanding standing, Adventure draft)
    {
        var from = standing.Current;
        var setSight = standing.Adventure.Sight is not null && !(SightBeat(standing.Adventure) is { } sightBeat && sightBeat < from);

        return standing.CurrentBeat is { Steps.Count: > 1 } current && draft.Beats.ElementAtOrDefault(from) is { } replaced
            && OnlyStepMoved(current, replaced, standing.CurrentStep)
            ? book.ReplaceStep(frontierId, key, from, standing.CurrentStep, replaced.Steps[standing.CurrentStep], Clock(), draft.Sight, setSight)
            : book.ReplaceBeats(frontierId, key, from, [.. draft.Beats.Skip(from)], Clock(), draft.Sight, setSight);
    }

    /// <summary>Whether <paramref name="replaced"/> is <paramref name="current"/> with only the step at <paramref name="step"/> changed.</summary>
    private static bool OnlyStepMoved(AdventureBeat current, AdventureBeat replaced, int step) =>
        replaced.Steps.Count == current.Steps.Count
        && step < current.Steps.Count
        && current.Steps.Select((kept, index) => index == step || kept.Trigger == replaced.Steps[index].Trigger).All(same => same);

    private bool ClaimShortStory(string? frontierId, string key)
    {
        if (!Claim(frontierId))
        {
            return false;
        }

        if (!ClaimAdventure(frontierId, key))
        {
            Release(frontierId);
            return false;
        }

        return true;
    }

    /// <summary>The story with the Commander's barred activities added to what the story refused. Not saved.</summary>
    private Story WithBar(string? frontierId, Story story) =>
        Bars?.Barred(frontierId) is { Count: > 0 } barred ? story with { Refused = [.. story.Refused.Union(barred)] } : story;

    /// <summary>
    /// When the journal says the station the current beat docks at has its docks offline, says so through
    /// <see cref="Says"/> and has the beat written again on the pool, then says the new beat's hand-off. Covers the running
    /// story's chapter and every active adventure outside a story. Returns the work it started, or null. Does not block.
    /// </summary>
    public Task<string?>? DockOffline(JournalEvent journalEvent, string? frontierId)
    {
        ArgumentNullException.ThrowIfNull(journalEvent);

        if (journalEvent.Kind != "DockingDenied"
            || !string.Equals(journalEvent.String("Reason"), "DockOffline", StringComparison.OrdinalIgnoreCase)
            || journalEvent.Long("MarketID") is not { } market)
        {
            return null;
        }

        var work = new List<Func<Task<string?>>>();
        string? station = null;

        var chapter = new ChapterObjective(this, frontierId);

        if (chapter.Unrewritable() is null
            && journalEvent.Timestamp >= chapter.Story.PickedAt
            && chapter.Standing.CurrentTrigger is { Kind: TriggerKind.Dock } trigger
            && trigger.MarketId == market
            && chapter.Claim())
        {
            station = trigger.Station;
            work.Add(() => HandOffAfter(frontierId, chapter.Standing.Adventure.Key, RewriteObjectiveAsync(chapter, market, CancellationToken.None)));
        }

        foreach (var standing in book.Active(frontierId))
        {
            if (standing.Adventure is { StoryId: null, AcceptedAt: { } accepted } adventure
                && journalEvent.Timestamp >= accepted
                && standing.CurrentTrigger is { Kind: TriggerKind.Dock } beat
                && beat.MarketId == market
                && new ShortStoryObjective(this, frontierId, adventure.Key, standing) is var target
                && target.Claim())
            {
                station ??= beat.Station;
                work.Add(() => HandOffAfter(frontierId, adventure.Key, RewriteObjectiveAsync(target, market, CancellationToken.None)));
            }
        }

        if (work.Count == 0)
        {
            return null;
        }

        Says?.Invoke($"The docks at {station ?? journalEvent.String("StationName") ?? "that station"} are offline.");

        return Task.Run(async () =>
        {
            string? first = null;

            foreach (var rewrite in work)
            {
                first ??= await rewrite().ConfigureAwait(false);
            }

            return first;
        });
    }

    private readonly HashSet<(string Key, int Step, string Hull)> _padWarned = [];

    /// <summary>
    /// Says once per adventure, step and hull when the ship aboard cannot use a pad at the station of a current dock
    /// objective, for the running chapter and each active short story. Reads stored state only; does not block.
    /// </summary>
    public void WarnPadMismatch(string? frontierId, string? hull)
    {
        if (EliteSpecifications.Ship(hull) is not { Pad: { } pad } ship
            || !Enum.TryParse<PadSize>(pad, ignoreCase: true, out var needed))
        {
            return;
        }

        var chapter = Stories.Current(frontierId) is { State: StoryState.Running, CurrentChapter: { } chapterKey }
            ? chapterKey
            : null;

        foreach (var standing in book.Active(frontierId))
        {
            if (standing is not { IsDone: false, CurrentTrigger: { Kind: TriggerKind.Dock, LargestPad: { } largest } trigger }
                || largest >= needed)
            {
                continue;
            }

            var isChapter = standing.Adventure.Key == chapter;

            if ((!isChapter && standing.Adventure.StoryId is not null)
                || !_padWarned.Add((standing.Adventure.Key, standing.CurrentStep, ship.Symbol)))
            {
                continue;
            }

            var ending = isChapter && standing.Adventure.Scripted
                ? $"say \"{Capabilities.Builtin.AdventureCapability.MarkDonePhrase}\" to move on."
                : isChapter ? "say \"never ask this\" for a different objective."
                : "use Never ask this on its page.";

            Says?.Invoke(
                $"{trigger.Station ?? "That station"} has {largest.ToString().ToLowerInvariant()} pads at most, and your {ship.Name} needs a {needed.ToString().ToLowerInvariant()} one. Swap to a ship that fits, or {ending}");
        }
    }

    /// <summary>Says the hand-off of the beat that replaced the one at <paramref name="key"/>, or why none could be written.</summary>
    private async Task<string?> HandOffAfter(string? frontierId, string key, Task<string?> rewrite)
    {
        var refusal = await rewrite.ConfigureAwait(false);
        var said = refusal is null
            ? book.Standing(frontierId, key)?.CurrentObjective?.HandOff()
            : $"A different objective could not be written. {refusal}";

        if (said is not null)
        {
            Says?.Invoke(said);
        }

        return refusal;
    }

    /// <summary>Marks an adventure outside a story as having a replacement beat written; false when one already is.</summary>
    private bool ClaimAdventure(string? frontierId, string key)
    {
        lock (_gate)
        {
            return !_switching && _rewritingAdventures.Add(AdventureClaim(frontierId, key));
        }
    }

    private static string AdventureClaim(string? frontierId, string key) => $"{frontierId ?? AdventureStore.NoCommander}\n{key}";

    /// <summary>Raised with a line to say unprompted: a dock beat's station has its docks offline, then the beat that replaces it.</summary>
    public event Action<string>? Says;

    /// <summary>Marks a replacement beat as being written; false when one already is.</summary>
    private bool Claim(string? frontierId)
    {
        lock (_gate)
        {
            if (_switching || !_rewriting.Add(frontierId ?? AdventureStore.NoCommander))
            {
                return false;
            }
        }

        WritingChanged?.Invoke();
        return true;
    }

    private void Release(string? frontierId)
    {
        lock (_gate)
        {
            _rewriting.Remove(frontierId ?? AdventureStore.NoCommander);
        }

        WritingChanged?.Invoke();
    }

    private async Task<string?> RefuseObjectiveAsync(ObjectiveTarget target, CancellationToken cancellationToken)
    {
        if (target.Unrewritable() is { } refusal)
        {
            return refusal;
        }

        if (!target.Claim())
        {
            return "A different objective is already being written.";
        }

        return await RewriteObjectiveAsync(target, closedMarketId: null, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Writes the replacement a claim on <paramref name="target"/> was taken for, avoiding the closed station when
    /// <paramref name="closedMarketId"/> is set and otherwise refusing the current activity, and releases the claim.
    /// </summary>
    private async Task<string?> RewriteObjectiveAsync(ObjectiveTarget target, long? closedMarketId, CancellationToken cancellationToken)
    {
        try
        {
            var standing = target.Standing;
            var now = Clock();
            var (ask, missing) = await target.AskAsync(
                new AdventureRewrite(standing.Adventure, standing.Current, closedMarketId, Step: standing.CurrentStep), closedMarketId is null, now, cancellationToken).ConfigureAwait(false);

            if (ask is null)
            {
                return missing;
            }

            var outcome = await write(ask, now, cancellationToken).ConfigureAwait(false);
            return outcome.Draft is { } draft ? target.Replace(draft, closedMarketId) : outcome.Message ?? "Nothing came back.";
        }
        catch (Exception ex)
        {
            return target.WriteFailed(ex);
        }
        finally
        {
            target.Release();
        }
    }

    private async Task<ObjectiveProposalOutcome> ReviseAsync(
        RevisableTarget target, string remark, IReadOnlyList<AdventureRemark> exchange, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(exchange);

        if (string.IsNullOrWhiteSpace(remark))
        {
            return new ObjectiveProposalOutcome(null, "Say what you would rather do.");
        }

        if (target.Unrewritable() is { } refusal)
        {
            return new ObjectiveProposalOutcome(null, refusal);
        }

        if (!target.Claim())
        {
            return new ObjectiveProposalOutcome(null, "A different objective is already being written.");
        }

        try
        {
            var standing = target.Standing;
            var trimmed = remark.Trim();
            logger.LogInformation("Objective change asked: {Remark}", trimmed);
            var now = Clock();
            var (ask, missing) = await target.AskAsync(
                new AdventureRewrite(standing.Adventure, standing.Current, Remark: trimmed, Exchange: exchange, Step: standing.CurrentStep), false, now, cancellationToken).ConfigureAwait(false);

            if (ask is null)
            {
                return new ObjectiveProposalOutcome(null, missing);
            }

            var outcome = await write(ask, now, cancellationToken).ConfigureAwait(false);

            if (outcome.Draft is not { } draft)
            {
                return new ObjectiveProposalOutcome(null, outcome.Message ?? "Nothing came back.");
            }

            if (!target.Unchanged())
            {
                return new ObjectiveProposalOutcome(null, "The story changed while the objective was being written.");
            }

            var proposal = target.Proposal(draft, outcome.Reply ?? string.Empty, [.. exchange, new AdventureRemark(trimmed, outcome.Reply)]) with { Heading = outcome.Heading };
            target.Hold(proposal);
            return new ObjectiveProposalOutcome(proposal, null);
        }
        catch (Exception ex)
        {
            target.ReviseFailed(ex);
            return new ObjectiveProposalOutcome(null, "The objective could not be written. Say it again and I will try a new draft.");
        }
        finally
        {
            target.Release();
        }
    }

    private string? Apply(RevisableTarget target)
    {
        if (target.Held is not { } proposal)
        {
            return "There is no change to apply.";
        }

        if (Switching)
        {
            return Swapping;
        }

        if (target.Writing)
        {
            return "An objective is being written.";
        }

        var refusal = target.Changed(proposal) ?? ApplyHeld(target, proposal);

        if (refusal is not null)
        {
            target.Discard();
        }

        return refusal;
    }

    private string? ApplyHeld(RevisableTarget target, ObjectiveProposal proposal)
    {
        if (book.Standing(target.FrontierId, proposal.ChapterKey) is not { IsDone: false, CurrentBeat: { } beat, CurrentTrigger: { } trigger } standing
            || standing.Current != proposal.From
            || standing.CurrentStep != proposal.Step
            || beat.Title != proposal.Current.Title
            || trigger.Describe() != proposal.Trigger.Describe())
        {
            return "The story has moved on from that objective.";
        }

        if (target.ReplaceHeld(proposal, standing) is { } refusal)
        {
            return refusal;
        }

        if (RefusedActivities.Key(proposal.Trigger) is { } replaced)
        {
            Bars?.Count(target.FrontierId, replaced);
        }

        target.Discard();
        return null;
    }

    private ILogger Logger => logger;

    /// <summary>The chapter or short story whose current objective is written again.</summary>
    private abstract class ObjectiveTarget(StoryDirector director, string? frontierId, AdventureStanding? standing = null)
    {
        protected const string WriteAgain = "The objective could not be written. Write it again and I will try a new draft.";

        protected StoryDirector Director => director;

        public string? FrontierId => frontierId;

        /// <summary>The standing of the objective; set by <see cref="Unrewritable"/>.</summary>
        public AdventureStanding Standing { get; protected set; } = standing!;

        /// <summary>The activity the current objective asks for, or null.</summary>
        protected string? RefusedKey => Standing.CurrentTrigger is { } trigger ? RefusedActivities.Key(trigger) : null;

        /// <summary>Whether something is being written that an apply would race.</summary>
        public abstract bool Writing { get; }

        /// <summary>Why the current objective cannot be written again, or null with <see cref="Standing"/> set.</summary>
        public abstract string? Unrewritable();

        public abstract bool Claim();

        public abstract void Release();

        /// <summary>The ask that writes <paramref name="rewrite"/>, barring the current activity when <paramref name="refusing"/>, or the refusal saying why there is none.</summary>
        public abstract Task<(AdventureAsk? Ask, string? Refusal)> AskAsync(AdventureRewrite rewrite, bool refusing, DateTimeOffset now, CancellationToken cancellationToken);

        /// <summary>Replaces the objective with a rewrite's draft. Returns a refusal or null.</summary>
        public abstract string? Replace(Adventure draft, long? closedMarketId);

        /// <summary>Logs a failed rewrite and returns what to say.</summary>
        public abstract string WriteFailed(Exception exception);
    }

    /// <summary>A short story, whose current objective the Commander's words can have written again as a held proposal.</summary>
    private abstract class RevisableTarget(
        StoryDirector director, string? frontierId, Dictionary<string, ObjectiveProposal> proposals, string heldKey, AdventureStanding? standing = null)
        : ObjectiveTarget(director, frontierId, standing)
    {
        protected string HeldKey => heldKey;

        public ObjectiveProposal? Held
        {
            get
            {
                lock (Director._gate)
                {
                    return proposals.GetValueOrDefault(heldKey);
                }
            }
        }

        public void Hold(ObjectiveProposal proposal)
        {
            lock (Director._gate)
            {
                proposals[heldKey] = proposal;
            }
        }

        public void Discard()
        {
            lock (Director._gate)
            {
                proposals.Remove(heldKey);
            }
        }

        /// <summary>Whether the objective a revision was written for is still the one to change.</summary>
        public abstract bool Unchanged();

        public abstract ObjectiveProposal Proposal(Adventure draft, string reply, IReadOnlyList<AdventureRemark> exchange);

        public abstract void ReviseFailed(Exception exception);

        /// <summary>Why <paramref name="proposal"/> no longer applies before its standing is checked, or null.</summary>
        public abstract string? Changed(ObjectiveProposal proposal);

        /// <summary>Replaces the objective with the held proposal's draft. Returns a refusal or null.</summary>
        public abstract string? ReplaceHeld(ObjectiveProposal proposal, AdventureStanding standing);
    }

    /// <summary>The running story's chapter.</summary>
    private sealed class ChapterObjective(StoryDirector director, string? frontierId)
        : ObjectiveTarget(director, frontierId)
    {
        private Story _story = null!;
        private StorySecret _secret = null!;
        private IReadOnlyList<NotablePlace> _sights = [];

        /// <summary>The running story, as <see cref="Unrewritable"/> found it.</summary>
        public Story Story => _story;

        public override bool Writing => Director.IsWriting(FrontierId) || Director.IsRewriting(FrontierId);

        public override string? Unrewritable()
        {
            var story = Director.Stories.Current(FrontierId);
            var standing = story?.CurrentChapter is { } key ? Director.Book.Standing(FrontierId, key) : null;
            (_story, Standing) = (story!, standing!);

            return story is null ? "No story is running."
                : story.IsWritten ? FixedObjectives
                : story.State != StoryState.Running ? "Resume the story first."
                : Director.WithoutOdyssey(FrontierId) ? NeedsOdyssey
                : standing is not { Adventure.IsActive: true, IsDone: false, CurrentBeat: not null } ? "The story is not waiting on an objective."
                : standing.InChoice ? AdventureStanding.ChoiceRefusal
                : !standing.IsRefusable ? "The Guardian beacon scan ends act one, so that objective cannot be swapped."
                : Director.IsWriting(FrontierId) ? "A chapter is being written."
                : null;
        }

        public override bool Claim() => Director.Claim(FrontierId);

        public override void Release() => Director.Release(FrontierId);

        public override async Task<(AdventureAsk? Ask, string? Refusal)> AskAsync(
            AdventureRewrite rewrite, bool refusing, DateTimeOffset now, CancellationToken cancellationToken)
        {
            if (Director.Hidden(_story.Id) is not { } secret)
            {
                return (null, $"The hidden layer of {_story.Title} is missing from this build.");
            }

            _secret = secret;
            var refused = !refusing || RefusedKey is not { } key || _story.Refused.Contains(key) ? _story.Refused : [.. _story.Refused, key];
            var ask = await Director.RewriteAskAsync(FrontierId, _story with { Refused = refused }, secret, Standing.Adventure, rewrite, now, cancellationToken).ConfigureAwait(false);

            _sights = ask.Story?.Sights ?? [];
            return (ask, null);
        }

        public override string? Replace(Adventure draft, long? closedMarketId)
        {
            if (Director.Stories.Current(FrontierId) is not { } still || !Matches(still))
            {
                return "The story changed while the objective was being written.";
            }

            var chapter = Standing.Adventure;
            var from = Standing.Current;

            if (Director.Replace(FrontierId, chapter.Key, Standing, StoryIntroductions.Introduce(draft, still, _secret, Director.Gender(), from)) is { } refusal)
            {
                return refusal;
            }

            var refusedKey = closedMarketId is null ? RefusedKey : null;
            var moved = draft.Sight is { } sight && !string.Equals(sight, chapter.Sight, StringComparison.OrdinalIgnoreCase)
                ? _sights.FirstOrDefault(place => string.Equals(place.System, sight, StringComparison.OrdinalIgnoreCase))
                : null;
            Director.Stories.Update(FrontierId, _story.Id, current =>
            {
                current = refusedKey is null || current.Refused.Contains(refusedKey) ? current : current with { Refused = [.. current.Refused, refusedKey] };

                return moved is not null && current.DrawnSpan is { } span ? current with { DrawnSpan = DrawnSpans.MoveSight(span, moved) } : current;
            });

            Director.Logger.LogInformation(
                "{Title}: beat {Beat} of {Chapter} was replaced, {Why}", _story.Title, from + 1, chapter.Name, closedMarketId is null ? "refused" : "its docks offline");
            return null;
        }

        public override string WriteFailed(Exception exception)
        {
            Director.Logger.LogError(exception, "Writing a replacement beat failed");
            return WriteAgain;
        }

        private bool Matches(Story still) =>
            still.State == StoryState.Running && still.PickedAt == _story.PickedAt && still.Chapters.Count == _story.Chapters.Count;
    }

    /// <summary>
    /// A short story, the adventure outside a story named by its key. With <paramref name="docked"/>, the standing of its dock
    /// beat whose docks are offline: only the adventure is claimed, and a failed write is a warning.
    /// </summary>
    private sealed class ShortStoryObjective(StoryDirector director, string? frontierId, string key, AdventureStanding? docked = null)
        : RevisableTarget(director, frontierId, director._adventureProposals, AdventureClaim(frontierId, key), docked)
    {
        private readonly bool _docksOffline = docked is not null;

        public override bool Writing => Director.IsRewriting(FrontierId);

        public override string? Unrewritable()
        {
            var standing = Director.Book.Standing(FrontierId, key);
            Standing = standing!;

            return standing switch
            {
                null => "There is no such story.",
                { Adventure.StoryId: not null } => "That is a chapter of a story. Change its objective from the story.",
                { Adventure.IsBegun: false } => "That story has not begun.",
                { Adventure.IsAbandoned: true } => "That story was abandoned.",
                { Adventure.IsFailed: true } => "That story failed.",
                { IsDone: true } or { CurrentBeat: null } => "That story is done.",
                { InChoice: true } => AdventureStanding.ChoiceRefusal,
                _ => null,
            };
        }

        public override bool Claim() => _docksOffline ? Director.ClaimAdventure(FrontierId, key) : Director.ClaimShortStory(FrontierId, key);

        public override void Release()
        {
            lock (Director._gate)
            {
                Director._rewritingAdventures.Remove(HeldKey);
            }

            if (!_docksOffline)
            {
                Director.Release(FrontierId);
            }
        }

        public override Task<(AdventureAsk? Ask, string? Refusal)> AskAsync(
            AdventureRewrite rewrite, bool refusing, DateTimeOffset now, CancellationToken cancellationToken)
        {
            IReadOnlyList<string>? barred = refusing ? Director.Bars?.Barred(FrontierId) ?? [] : null;

            if (barred is not null && RefusedKey is { } replaced)
            {
                barred = [.. barred.Union([replaced])];
            }

            var ask = new AdventureAsk(
                AdventureReach.Session,
                Chapter: rewrite.Chapter.Follows is { } follows ? Director.Book.ChapterOf(FrontierId, follows) : null,
                Rewrite: rewrite,
                Barred: barred,
                CrimeRefused: Director.CrimeRefused());
            return Task.FromResult<(AdventureAsk?, string?)>((ask, null));
        }

        public override string? Replace(Adventure draft, long? closedMarketId)
        {
            if (Director.Replace(FrontierId, key, Standing, draft) is { } refusal)
            {
                return refusal;
            }

            if (closedMarketId is null)
            {
                Director.Logger.LogInformation("{Adventure}: beat {Beat} was replaced, refused", Standing.Adventure.Name, Standing.Current + 1);
            }
            else
            {
                Director.Logger.LogInformation("{Adventure}: beat {Beat} was replaced, its docks offline", Standing.Adventure.Name, Standing.Current + 1);
            }

            return null;
        }

        public override string WriteFailed(Exception exception)
        {
            if (_docksOffline)
            {
                Director.Logger.LogWarning(exception, "{Adventure}: the replacement beat could not be written", Standing.Adventure.Name);
                return "The objective could not be written.";
            }

            Director.Logger.LogError(exception, "Writing a replacement beat for a short story failed");
            return WriteAgain;
        }

        public override bool Unchanged() => WaitingOn(Standing.Current);

        public override ObjectiveProposal Proposal(Adventure draft, string reply, IReadOnlyList<AdventureRemark> exchange) =>
            new(null, null, null, key, Standing.Current, Standing.CurrentBeat!, draft, reply, exchange, Standing.CurrentStep);

        public override void ReviseFailed(Exception exception) => Director.Logger.LogError(exception, "Writing a proposed objective for a short story failed");

        public override string? Changed(ObjectiveProposal proposal) =>
            WaitingOn(proposal.From) ? null : "The story has moved on from that objective.";

        public override string? ReplaceHeld(ObjectiveProposal proposal, AdventureStanding standing)
        {
            if (Director.Replace(FrontierId, key, standing, proposal.Draft) is { } refusal)
            {
                return refusal;
            }

            Director.Logger.LogInformation("{Adventure}: beat {Beat} was changed by the Commander", proposal.Draft.Name, proposal.From + 1);
            return null;
        }

        private bool WaitingOn(int from) =>
            Director.Book.Standing(FrontierId, key) is { Adventure.IsActive: true, IsDone: false } standing && standing.Current == from;
    }

    /// <summary>The ask that writes the beats of the story's chapter from <paramref name="rewrite"/>'s index on again.</summary>
    private async Task<AdventureAsk> RewriteAskAsync(
        string? frontierId, Story story, StorySecret secret, Adventure chapter, AdventureRewrite rewrite, DateTimeOffset now, CancellationToken cancellationToken)
    {
        story = WithBar(frontierId, story);
        var refused = story.Refused;

        // The Story as it stood when this chapter was written: before the chapter itself was counted.
        var before = story with { Chapters = [.. story.Chapters.SkipLast(1)] };
        var number = story.Chapters.Count;
        var finaleChapter = story.FinaleChapter;
        var stage = finaleChapter is null ? StoryClues.Stage(before) : StoryStage.Finale;
        var laterActOne = stage == StoryStage.ActOne && before.Chapters.Count > 0;
        var beaconBeat = chapter.Beats[^1].Steps[^1].Trigger is { Kind: TriggerKind.Beacon, SystemAddress: { } address } trigger
            ? new AdventureBeacon(address, trigger.System ?? GuardianCores.Beacons.GetValueOrDefault(address) ?? string.Empty, trigger.JumpRange)
            : null;
        var reach = story.BeaconScanAt is null && beaconBeat is null
            ? Reach()
            : null;
        var game = Game();
        var previous = ChapterAt(frontierId, story, story.Chapters.Count - 2);
        var afterBeacon = story.BeaconScanAt is { } scanned && chapter.Written >= scanned;
        IReadOnlyList<NotablePlace> sights = [];

        if (afterBeacon && finaleChapter is null && SightBeat(chapter) is { } sightBeat && sightBeat >= rewrite.From && game?.Location.StarPos is { } at)
        {
            var seen = before.Chapters.Select(key => ChapterOf(frontierId, story, key)?.Sight).OfType<string>().ToList();

            if (sightBeat == rewrite.From)
            {
                seen.Add(chapter.Sight!);
            }

            var within = SpanReach.Of(game) is { } spanReach ? (story.DrawnSpan is { Kind: DrawnSpanKind.Sight } ? spanReach.LightYears : spanReach.SessionLightYears) : 0;
            var offered = await SightsAsync(at, null, seen, within, cancellationToken).ConfigureAwait(false);

            if (NotableSights.Choose(offered, ChapterDraw.SightPickSeed(story.Id, number, seen.Count)) is { } picked)
            {
                sights = [picked];
            }
        }

        var sightseeing = sights.Count > 0;
        var slots = afterBeacon
            ? await RewriteSlotsAsync(story, chapter, rewrite, game, previous, number, finaleChapter, sightseeing, cancellationToken).ConfigureAwait(false)
            : null;
        return new AdventureAsk(
            AdventureReach.Session,
            AdventureLength.Evening,
            Chapter: previous,
            Story: Asked(
                story,
                secret,
                number,
                now,
                stage,
                finaleChapter,
                beaconBeat,
                reach is { InReach: false, Why: { } why } ? new AdventureBeaconAway(reach.System, reach.LightYears, why, reach.Unarmed, reach.Carrier, reach.EasierWith) : null,
                reach?.InReach != false,
                slots,
                finaleChapter is null ? null : story.FinaleDestination,
                hull: game?.Ship.Type,
                inTheBlack: story.DrawnSpan is not null || StoryBlack.Covers(secret, StoryClues.BeatKeys(story.Pacing, stage, reach?.InReach != false, finaleChapter, laterActOne)),
                laterActOne: laterActOne,
                sights: sightseeing ? sights : null),
            Rewrite: rewrite,
            CrimeRefused: CrimeRefused());
    }

    /// <summary>The index of the chapter's first arrive, land or scan objective in its sight's system; null for a chapter with no sight.</summary>
    private static int? SightBeat(Adventure chapter)
    {
        if (chapter.Sight is not { } sight)
        {
            return null;
        }

        for (var index = 0; index < chapter.Beats.Count; index++)
        {
            if (chapter.Beats[index].Steps.Any(step => step.Trigger is { Kind: TriggerKind.Arrive or TriggerKind.Land or TriggerKind.Scan } trigger
                && string.Equals(trigger.System, sight, StringComparison.OrdinalIgnoreCase)))
            {
                return index;
            }
        }

        return null;
    }

    /// <summary>Light years around a sight span's target within which its place is looked up again.</summary>
    private const double SightLookup = 10;

    /// <summary>The place a sight span is heading for; null with no catalogue or when it is not listed.</summary>
    private async Task<NotablePlace?> SpanSightAsync(DrawnSpan span, CancellationToken cancellationToken)
    {
        if (Places?.Invoke() is not { } places)
        {
            return null;
        }

        try
        {
            return (await places.NearAsync(span.TargetAt, SightLookup, int.MaxValue, cancellationToken).ConfigureAwait(false))
                .FirstOrDefault(place => span.TargetAddress is { } address && place.SystemAddress is { } placeAddress
                    ? address == placeAddress
                    : string.Equals(place.System, span.Target, StringComparison.OrdinalIgnoreCase));
        }
        catch (GalaxyUnavailableException ex)
        {
            logger.LogWarning(ex, "The catalogue of notable places could not be reached, so the chapter is not a sightseeing chapter");
            return null;
        }
    }

    /// <summary>The sights within <paramref name="within"/> light years of <paramref name="position"/>, nearest first; empty with no catalogue, no position or an unreachable catalogue.</summary>
    private async Task<IReadOnlyList<NotablePlace>> SightsAsync(StarPosition? position, ChapterBand.Range? band, IReadOnlyCollection<string> seen, double within, CancellationToken cancellationToken)
    {
        if (Places?.Invoke() is not { } places || position is not { } at)
        {
            return [];
        }

        try
        {
            return NotableSights.Pick(await places.NearAsync(at, within, int.MaxValue, cancellationToken).ConfigureAwait(false), seen, band, at, within);
        }
        catch (GalaxyUnavailableException ex)
        {
            logger.LogWarning(ex, "The catalogue of notable places could not be reached, so the chapter is not a sightseeing chapter");
            return [];
        }
    }

    /// <summary>
    /// The drawn activities a rewritten chapter's new objectives are built on: those its objectives from the current one on hold,
    /// except the current one's when it is replaced, which is drawn again, unlike any other activity of the chapter, when the Commander
    /// refused it. Null when none is left.
    /// </summary>
    private async Task<IReadOnlyList<DrawnActivity>?> RewriteSlotsAsync(
        Story story, Adventure chapter, AdventureRewrite rewrite, CommanderGameState? game, AdventureChapter? previous, int number, int? finaleChapter,
        bool sightseeing, CancellationToken cancellationToken)
    {
        var statistics = game?.Statistics ?? CareerStatistics.Empty;
        var held = chapter.Beats
            .SelectMany((beat, index) => beat.Steps.Select(step => (Trigger: step.Trigger, Index: index)))
            .Select(step => (step.Trigger, step.Index, Row: ChapterActivities.Find(step.Trigger.Kind, step.Trigger.MissionFamily, step.Trigger.Organic)))
            .Where(slot => slot.Row is not null)
            .ToList();
        var replacing = rewrite.ClosedMarketId is null;
        var others = held
            .Where(slot => slot.Index > rewrite.From || (slot.Index == rewrite.From && !replacing))
            .Select(slot => new DrawnActivity(slot.Row!.Kind, slot.Row.Family, slot.Trigger.Count ?? slot.Row.Min) { Organic = slot.Trigger.Organic, PlaceBefore = slot.Row.PlaceBefore, Ship = slot.Trigger.Ship })
            .ToList();

        if (rewrite is { Remark: null, ClosedMarketId: null } && held.Any(slot => slot.Index == rewrite.From))
        {
            var refused = story.Refused
                .Concat(held.Where(slot => slot.Index != rewrite.From).Select(slot => RefusedActivities.Key(slot.Row!.Kind, slot.Row.Family)).OfType<string>())
                .ToList();
            var redrawn = ChapterDraw.Draw(
                Weights(statistics),
                game?.Ranks ?? RankState.Empty,
                game?.Ship ?? ShipLoadout.Unknown,
                odyssey: true,
                previous is null ? [] : AdventureGenerator.RecentActivities(previous),
                refused,
                comfort: false,
                statistics,
                FixedPlaces(story, finaleChapter) + others.Count(slot => slot.PlaceBefore) + (sightseeing ? 1 : 0),
                ChapterDraw.Seed(story.Id, number, rewrite.From),
                stationsInReach: await StationsInReachAsync(game, cancellationToken).ConfigureAwait(false),
                frontlineInReach: await FrontlineInReachAsync(game, cancellationToken).ConfigureAwait(false),
                stateFamiliesInReach: await StateFamiliesInReachAsync(game, cancellationToken).ConfigureAwait(false),
                warInReach: await WarInReachAsync(game, cancellationToken).ConfigureAwait(false),
                front: await FrontInReachAsync(game, cancellationToken).ConfigureAwait(false),
                others: DrawFleet.Others(game));

            others.AddRange(redrawn.Take(1));
        }

        return others.Count > 0 ? others : null;
    }

    /// <summary>Whether the ledger has no completion of a mission family; null while there is no ledger.</summary>
    private Func<string, bool>? NeverCompleted() =>
        Ledger?.Invoke() is { } ledger
            ? family => RefusedActivities.Key(TriggerKind.Mission, family) is { } key && ledger.LastDone(key) is null
            : null;

    private Task<bool> StationsInReachAsync(CommanderGameState? game, CancellationToken cancellationToken) =>
        DrawGates.StationsInReachAsync(Galaxy?.Invoke(), game, logger, cancellationToken);

    private Task<bool> FrontlineInReachAsync(CommanderGameState? game, CancellationToken cancellationToken) =>
        DrawGates.FrontlineInReachAsync(Galaxy?.Invoke(), game, logger, cancellationToken);

    private Task<ChapterFront?> FrontInReachAsync(CommanderGameState? game, CancellationToken cancellationToken) =>
        DrawGates.FrontInReachAsync(Front?.Invoke(), Galaxy?.Invoke(), game, logger, cancellationToken);

    private Task<bool> WarInReachAsync(CommanderGameState? game, CancellationToken cancellationToken) =>
        DrawGates.WarInReachAsync(Galaxy?.Invoke(), game, logger, cancellationToken);

    private Task<IReadOnlySet<string>> StateFamiliesInReachAsync(CommanderGameState? game, CancellationToken cancellationToken) =>
        DrawGates.StateFamiliesInReachAsync(Galaxy?.Invoke(), game, logger, cancellationToken);

    /// <summary>The place objectives a finale chapter must already have: the landing of the last one, or the stop nearer the destination.</summary>
    private static int FixedPlaces(Story story, int? finaleChapter) =>
        finaleChapter is { } finale && (finale > 1 || story.Pacing.FinaleChapters <= 1) ? 1 : 0;

    /// <summary>Whether the Commander's Crime rating is 0, so no chapter, detour or short story may ask for a crime.</summary>
    public bool CrimeRefused() => Ratings() is { Crime: <= 0 };

    /// <summary>The career weights the activity draw reads now: the Career ratings, and the Commander's statistics where they are unset.</summary>
    public CareerWeights CurrentWeights() => Weights(Game()?.Statistics ?? CareerStatistics.Empty);

    private CareerWeights Weights(CareerStatistics statistics)
    {
        var rating = Ratings();

        return CareerWeights.From(
            rating is null
                ? null
                : new Dictionary<Career, int>
                {
                    [Career.Combat] = rating.Combat,
                    [Career.Trading] = rating.Trading,
                    [Career.Mining] = rating.Mining,
                    [Career.Exploration] = rating.Exploration,
                    [Career.Exobiology] = rating.Exobiology,
                    [Career.Passengers] = rating.Passengers,
                    [Career.SearchAndRescue] = rating.SearchAndRescue,
                    [Career.Crime] = rating.Crime,
                },
            statistics);
    }

    /// <summary>
    /// Pauses a story whose chapter was abandoned or removed, starts the next chapter on the pool when one finishes,
    /// and archives a finished story's chapters on the pool. Returns the work it started, or null. Does not block.
    /// </summary>
    public Task<string?>? Tick(string? frontierId, DateTimeOffset now)
    {
        if (!Switching && StoreFailures(frontierId) is { } storing)
        {
            return storing;
        }

        if (!Switching && CurrentWritten(frontierId) is { } written)
        {
            return TickWritten(frontierId, written, now);
        }

        if (Switching || stories.Current(frontierId) is not { } story || story.CurrentChapter is not { } key)
        {
            return null;
        }

        // The write waits for RewriteChapter's claim to be released, so the chapter is set aside before it is replaced.
        if (story.Rewrite is not null)
        {
            return story.State != StoryState.Running || story.IsWithoutOdyssey || WriteFailed(frontierId) || IsWriting(frontierId) || IsRewriting(frontierId)
                ? null
                : StartChapter(frontierId, now);
        }

        if (story.Detour is { } detour)
        {
            return Detoured(frontierId, story, detour, now);
        }

        var standing = book.Standing(frontierId, key);

        if (story.State == StoryState.Running && standing is { Adventure.IsFailed: true })
        {
            return story.IsWithoutOdyssey || WriteFailed(frontierId) || IsWriting(frontierId)
                ? null
                : StartChapter(frontierId, now);
        }

        if (story.State == StoryState.Running && standing is { Adventure.IsActive: true } && LostAVoice(frontierId, story, now))
        {
            book.Abandon(frontierId, key, now);
            stories.Save(frontierId, story.Paused(now));
            return null;
        }

        if (story.State == StoryState.Running && standing is null or { Adventure.IsAbandoned: true })
        {
            stories.Save(frontierId, story.Paused(now));
            return null;
        }

        if (story.State == StoryState.Paused && standing is { Adventure.IsActive: true })
        {
            stories.Save(frontierId, story.Resumed(now));
            Began?.Invoke();
            return null;
        }

        if (story.State != StoryState.Running || story.IsWithoutOdyssey || standing is not { IsDone: true } || standing is { Reached: not null, Adventure.IsEnded: false }
            || WriteFailed(frontierId) || IsWriting(frontierId))
        {
            return null;
        }

        if (story.FinaleChapter >= story.Pacing.FinaleChapters)
        {
            if (!StoryClues.AtTheEnd(story))
            {
                return null;
            }

            stories.Save(frontierId, story with { State = StoryState.Finished, StoppedAt = now });
            logger.LogInformation("{Title} is finished", story.Title);

            return Task.Run(() =>
            {
                RestoreBackstory(frontierId);
                ArchiveChapters(frontierId);
                return (string?)null;
            });
        }

        return StartChapter(frontierId, now);
    }

    /// <summary>Starts the chapter on the pool, or null while paid calls are stopped.</summary>
    private Task<string?>? StartChapter(string? frontierId, DateTimeOffset now) =>
        PaidCallsStopped() ? null : Task.Run(() => WriteChapterAsync(frontierId, now, CancellationToken.None));

    /// <summary>
    /// <see cref="Tick"/> while a detour is open: writes the interrupted chapter again once the detour is done, and pauses
    /// and resumes on the detour as on a chapter. No chapter is written while it is open.
    /// </summary>
    private Task<string?>? Detoured(string? frontierId, Story story, StoryDetour detour, DateTimeOffset now)
    {
        var standing = book.Standing(frontierId, detour.Key);

        if (story.State == StoryState.Running && standing is { IsDone: true })
        {
            return story.IsWithoutOdyssey || WriteFailed(frontierId) || IsWriting(frontierId)
                ? null
                : StartChapter(frontierId, now);
        }

        if (story.State == StoryState.Running && standing is { Adventure.IsActive: true } && LostAVoice(frontierId, story, now))
        {
            book.Abandon(frontierId, detour.Key, now);
            stories.Save(frontierId, story.Paused(now));
            return null;
        }

        if (story.State == StoryState.Running && standing is null or { Adventure.IsAbandoned: true })
        {
            stories.Save(frontierId, story.Paused(now));
            return null;
        }

        if (story.State == StoryState.Paused && standing is { Adventure.IsActive: true })
        {
            stories.Save(frontierId, story.Resumed(now));
            Began?.Invoke();
        }

        return null;
    }

    /// <summary>Whether the story's detour has fired, or is no longer on file, so the chapter it interrupted may be written again.</summary>
    private bool DetourOver(string? frontierId, Story story) =>
        story.Detour is { } detour && book.Standing(frontierId, detour.Key) is null or { IsDone: true };

    /// <summary>Hands each chapter the fold failed or ended in an option's ending, and no ending is stored for, to the pool once; null when there is none.</summary>
    private Task<string?>? StoreFailures(string? frontierId)
    {
        var commander = frontierId ?? AdventureStore.NoCommander;
        var failing = book.Unstored(frontierId);
        List<string> keys = [];

        lock (_gate)
        {
            foreach (var standing in failing)
            {
                if (_failing.Add(AdventureClaim(frontierId, standing.Adventure.Key)))
                {
                    keys.Add(standing.Adventure.Key);
                }
            }
        }

        if (keys.Count == 0)
        {
            return null;
        }

        return Task.Run(() =>
        {
            foreach (var key in keys)
            {
                try
                {
                    if (book.StoreEnding(frontierId, key) is { } refusal)
                    {
                        logger.LogWarning("The ending of {Key} was not stored for {Commander}: {Refusal}", key, commander, refusal);
                    }
                }
                finally
                {
                    lock (_gate)
                    {
                        _failing.Remove(AdventureClaim(frontierId, key));
                    }
                }
            }

            return (string?)null;
        });
    }

    /// <summary>
    /// Counts the current story's play sessions, records the stretches the game runs without Odyssey, and records
    /// each Guardian beacon system the Commander data-links while it is current. Returns what a scan woke when it
    /// lifted the story's hold on the cores.
    /// </summary>
    public CoreWaking? Observe(JournalEvent journalEvent, string? frontierId)
    {
        ArgumentNullException.ThrowIfNull(journalEvent);

        _where = _where.Apply(journalEvent);

        if (Switching)
        {
            return null;
        }

        bool? odyssey = null;

        if (journalEvent.Kind == "LoadGame")
        {
            odyssey = SessionSummary.OdysseyOf(journalEvent);
            bool changed;

            lock (_gate)
            {
                changed = _odyssey != odyssey;
                _odyssey = odyssey;
            }

            if (changed)
            {
                OdysseyChanged?.Invoke();
            }
        }

        if (journalEvent.StartsSession
            && stories.Current(frontierId) is { } playing
            && journalEvent.Timestamp >= playing.PickedAt)
        {
            stories.Update(frontierId, playing.Id, story =>
            {
                if (story.LastSessionAt is { } last && journalEvent.Timestamp <= last)
                {
                    return story;
                }

                var counted = story with { Sessions = story.Sessions + 1, LastSessionAt = journalEvent.Timestamp };
                return odyssey is { } flag ? counted.Loaded(flag, journalEvent.Timestamp) : counted;
            });
        }

        if (!GuardianCores.IsBeaconScan(journalEvent, _where.SystemAddress)
            || _where.SystemAddress is not { } address
            || stories.Current(frontierId) is not { IsWritten: false } current
            || journalEvent.Timestamp < current.PickedAt
            || current.BeaconSystems.Contains(address))
        {
            return null;
        }

        var woke = RecordScan(frontierId, current.Id, address, journalEvent.Timestamp);

        logger.LogInformation("{Title}: the beacon in {System} was scanned", current.Title, GuardianCores.Beacons[address]);
        return woke;
    }

    /// <summary>
    /// Records the scan of the beacon at <paramref name="address"/> on the story and returns what it woke when it lifted
    /// the hold on the cores. Null when the address was already recorded.
    /// </summary>
    private CoreWaking? RecordScan(string? frontierId, string storyId, long address, DateTimeOffset at)
    {
        CoreWaking? woke = null;
        var added = false;

        stories.Update(frontierId, storyId, story =>
        {
            if (story.BeaconSystems.Contains(address))
            {
                return story;
            }

            added = true;

            var held = story.HeldCores;
            var scanned = story with
            {
                BeaconScanAt = story.BeaconScanAt ?? at,
                BeaconSystems = [.. story.BeaconSystems, address],
            };

            woke = (held, scanned.HeldCores) switch
            {
                (HeldCores.All, not HeldCores.All) => CoreWaking.Cores,
                (HeldCores.Heretic, HeldCores.None) => CoreWaking.Heretic,
                _ => null,
            };

            return scanned;
        });

        if (added)
        {
            stories.SetBeaconForgotten(frontierId, false);
        }

        return woke;
    }

    /// <summary>
    /// Records a stepped beacon beat's scan on the current story. The waking waits for <see cref="TakeSteppedWaking"/>,
    /// so only the tick wakes the cores. Returns a refusal or null.
    /// </summary>
    public string? RecordSteppedScan(string? frontierId, long? address, DateTimeOffset now)
    {
        if (address is not { } beacon || !GuardianCores.Beacons.ContainsKey(beacon))
        {
            return "The beacon beat has no beacon system to scan.";
        }

        if (stories.Current(frontierId) is not { } current)
        {
            return "There is no story to record the scan on.";
        }

        if (RecordScan(frontierId, current.Id, beacon, now) is { } waking)
        {
            lock (_gate)
            {
                _steppedWakings[frontierId ?? AdventureStore.NoCommander] = waking;
            }
        }

        logger.LogInformation("{Title}: the beacon in {System} was stepped", current.Title, GuardianCores.Beacons[beacon]);
        return null;
    }

    /// <summary>The waking a stepped beacon scan left, once; the tick adds it to the wakings.</summary>
    public CoreWaking? TakeSteppedWaking(string? frontierId) => Removed(_steppedWakings, frontierId, out var waking) ? waking : null;

    /// <summary>
    /// The narrated scan of the story just picked, once, while it is still the running story; the caller says the line
    /// and then wakes the cores. Null when none waits.
    /// </summary>
    public StoryScanDue? TakeNarratedScan(string? frontierId) => Taken(_scans, frontierId, story => story.BeaconNarrated);

    /// <summary>
    /// The remembered scan of the story just picked, once, while it is still the running story; the caller brings the
    /// story's core aboard after the opening. Null when none waits.
    /// </summary>
    public StoryRememberedDue? TakeRememberedScan(string? frontierId) => Taken(_remembered, frontierId, story => story.BeaconsRemembered > 0);

    /// <summary>
    /// The opening of the story just picked, once, while it is still the running story; the caller says its lines before
    /// the narrated scan and chapter one. Null when none waits.
    /// </summary>
    public StoryOpeningDue? TakeOpening(string? frontierId) => Taken(_openings, frontierId, _ => true);

    /// <summary>Whether an opening has been picked and not yet taken by <see cref="TakeOpening"/>.</summary>
    public bool OpeningWaits(string? frontierId) => Held(_openings, frontierId) is not null;

    /// <summary>The Guardian core the current story is written for, or null when no story is current.</summary>
    public Persona.Persona? CoreOf(string? frontierId) =>
        stories.Current(frontierId) is { } current && catalog().Find(current.Id) is { } card
            ? PersonaCatalog.Resolve(card.Core)
            : null;

    /// <summary>Switches the current story on or off. Returns a refusal or null.</summary>
    public string? SetOn(string? frontierId, bool on, DateTimeOffset now)
    {
        if (stories.Current(frontierId) is not { } current)
        {
            return "No story is running.";
        }

        if (on && current is { IsOff: true, IsWritten: false })
        {
            stories.SetDefaultBackstory(frontierId, BackstoryBeforePick());
            setBackstory(current.Backstory ?? catalog().Find(current.Id)?.InYourWords ?? "");
        }

        stories.Update(frontierId, current.Id, story => on ? story.SwitchedOn(now) : story.IsOff ? story : story.IsWritten ? story.SwitchedOff(now) : story.SwitchedOff(now) with { Backstory = Backstory() });
        logger.LogInformation("{Title} is switched {State}", current.Title, on ? "on" : "off");

        if (!on && current is { IsOff: false, IsWritten: false })
        {
            RestoreBackstory(frontierId);
        }

        if (on)
        {
            Began?.Invoke();
        }

        return null;
    }

    /// <summary>The current story's hidden layer as every speaker reads it, or null when no story is current or it is switched off.</summary>
    public string? HiddenBrief(string? frontierId) =>
        stories.Current(frontierId) is { IsOff: false } story && Hidden(story.Id) is { } secret
            ? StoryClues.Brief(story, secret)
            : null;

    /// <summary>The hidden layer as this speaker reads it, or null; a stock core's own voice never reads it.</summary>
    public string? HiddenBrief(string? frontierId, VoiceRole speaker, Persona.Persona core) =>
        StoryClues.ReadsHiddenStory(speaker, core) ? HiddenBrief(frontierId) : null;

    /// <summary>
    /// What a recap may say: of the active short story at <paramref name="adventureKey"/> when one is given; otherwise of the
    /// current stock story, or else of the active short story whose objective fired last. Null when there is none.
    /// </summary>
    public RecapFacts? Recap(string? frontierId, string? adventureKey = null)
    {
        if (adventureKey is not null)
        {
            return book.Standing(frontierId, adventureKey) is { Adventure: { StoryId: null, IsActive: true }, IsDone: false } standing
                ? StoryRecap.Of(standing)
                : null;
        }

        if (stories.Current(frontierId) is { } story)
        {
            return Recap(frontierId, story);
        }

        return book.Active(frontierId)
            .Where(standing => standing.Adventure.StoryId is null)
            .MaxBy(standing => standing.LastFiredAt ?? standing.Adventure.AcceptedAt) is { } shortStory
            ? StoryRecap.Of(shortStory)
            : null;
    }

    private RecapFacts Recap(string? frontierId, Story story)
    {
        if (story.IsWritten)
        {
            return WrittenRecap(frontierId, story);
        }

        var secret = Hidden(story.Id);
        var commander = Game()?.Identity.Name;

        string? Named(string? speaker) => speaker switch
        {
            StorySpeaker.Narrator => null,
            null or StorySpeaker.Ship => Aboard()?.Name ?? "The core",
            _ => secret?.Cast.FirstOrDefault(member => string.Equals(member.Id, speaker, StringComparison.Ordinal))?.Shown(secret.Id, Gender()).Name,
        };

        var fired = new List<RecapObjective>();

        foreach (var key in story.Chapters)
        {
            if (ChapterStanding(frontierId, story, key) is { } chapter)
            {
                fired.AddRange(StoryRecap.Fired(chapter.Adventure, chapter.Fired.Count, Named));
            }
        }

        var current = story.CurrentChapter is { } at ? book.Standing(frontierId, at) : null;

        return new RecapFacts
        {
            Title = story.Title,
            Backstory = catalog().Find(story.Id)?.InYourWords,
            Fired = fired,
            Clues = secret is null
                ? []
                : [.. Enumerable.Range(0, Math.Min(story.CluesGiven, story.Pacing.Lines))
                    .Select(index => StoryClues.Text(secret, story.Pacing, index))
                    .Where(clue => !string.IsNullOrWhiteSpace(clue))
                    .Select(clue => StorySecret.ForCommander(clue!, commander, Gender()))],
            HandOff = current is { Adventure.IsAbandoned: false, CurrentTrigger: { } trigger } ? StoryRecap.HandOff(trigger, current.Counted) : null,
            Paused = story.State == StoryState.Paused,
        };
    }

    /// <summary>Whether the current story is running and switched on.</summary>
    public bool IsRunning(string? frontierId) => stories.Current(frontierId) is { State: StoryState.Running, IsOff: false };

    /// <summary>The asides that tie mission speech to the running story; the app sets its excerpt for the active Commander.</summary>
    public StoryMissionAsides MissionAsides { get; } = new();

    /// <summary>The running story's excerpt for mission speech, or null unless it is running, switched on and played with Odyssey; null for a written story.</summary>
    public string? MissionExcerpt(string? frontierId) =>
        stories.Current(frontierId) is { State: StoryState.Running, IsOff: false, IsWithoutOdyssey: false, IsWritten: false } story
            ? catalog().Find(story.Id)?.Excerpt() ?? story.PublicLayer.Split('\n')[0].Trim()
            : null;

    /// <summary>The clue the running story owes now, or null.</summary>
    public StoryClueDue? ClueDue(string? frontierId, DateTimeOffset now) =>
        stories.Current(frontierId) is { IsOff: false, IsWithoutOdyssey: false } story && catalog().Secret(story.Id) is not null
            ? StoryClues.Due(story, now, () => GoalClimb.Overall(GoalsOf(story.Id)))
            : null;

    /// <summary>The text of a clue that is still the next one owed, or null.</summary>
    public (string Title, string Clue)? Clue(string? frontierId, StoryClueDue due)
    {
        ArgumentNullException.ThrowIfNull(due);

        return stories.Current(frontierId) is { State: StoryState.Running, IsOff: false, IsWithoutOdyssey: false } story
               && string.Equals(story.Id, due.StoryId, StringComparison.OrdinalIgnoreCase)
               && story.CluesGiven == due.Index
               && Hidden(story.Id) is { } secret
               && StoryClues.Text(secret, story.Pacing, due.Index) is { Length: > 0 } clue
            ? (story.Title, clue)
            : null;
    }

    /// <summary>Who speaks a due clue, decided now; null when it is not the clue the running story owes.</summary>
    public StoryLineVoice? ClueVoice(string? frontierId, StoryClueDue due)
    {
        ArgumentNullException.ThrowIfNull(due);

        return Clue(frontierId, due) is not null
               && stories.Current(frontierId) is { } story
               && Hidden(story.Id) is { } secret
               && StoryClues.Line(secret, story.Pacing, due.Index) is { } line
            ? StoryVoices.Of(
                line.Speaker, secret, Gender(), Aboard(), Choices(), Ship(), InCockpit(frontierId, story, secret), CastOnCarrier(frontierId, story, secret), Carrier())
            : null;
    }

    /// <summary>Records that a clue was spoken, so the next waits for its day, a new session and a finished chapter.</summary>
    public void ClueGiven(string? frontierId, StoryClueDue due)
    {
        ArgumentNullException.ThrowIfNull(due);

        stories.Update(frontierId, due.StoryId, story => story.IsCurrent && story.CluesGiven == due.Index
            ? story with { CluesGiven = due.Index + 1, ClueSession = story.Sessions, ClueChapter = story.Chapters.Count }
            : story);
    }

    /// <summary>
    /// The current story's window for cast reactions, or null unless it is running, switched on and played with Odyssey,
    /// its chapter one has begun, and it has a primary cast member this Commander meets.
    /// </summary>
    public StoryReactionWindow? ReactionWindow(string? frontierId)
    {
        if (stories.Current(frontierId) is not { State: StoryState.Running, IsOff: false, IsWithoutOdyssey: false, CurrentChapter: not null } story
            || Hidden(story.Id) is not { } secret
            || Reactors(story, secret).Count == 0)
        {
            return null;
        }

        lock (_gate)
        {
            var who = frontierId ?? AdventureStore.NoCommander;

            if (_openings.ContainsKey(who) || _scans.ContainsKey(who) || _remembered.ContainsKey(who))
            {
                return null;
            }
        }

        return new StoryReactionWindow(frontierId, story.Id, story.Sessions, story.ReactionSession == story.Sessions);
    }

    /// <summary>The primary cast, as this Commander meets them, who may give a reaction still owed; empty once it is not.</summary>
    public IReadOnlyList<StoryReactor> ReactionCast(string? frontierId, StoryReactionDue due)
    {
        ArgumentNullException.ThrowIfNull(due);

        return ReactionWindow(frontierId) is { Reacted: false } window
               && window.Due == due
               && stories.Current(frontierId) is { } story
               && Hidden(due.StoryId) is { } secret
            ? Reactors(story, secret)
            : [];
    }

    /// <summary>The primary cast this Commander meets who have been introduced or need no introduction.</summary>
    private List<StoryReactor> Reactors(Story story, StorySecret secret)
    {
        var gender = Gender();

        return [.. secret.Cast
            .Where(member => member.Primary && !member.Recorded && (member.Versions is null || CommanderGender.IsSet(gender)) && StoryIntroductions.Met(story, secret, member.Id))
            .Select(member => new StoryReactor(member.Id, member.Shown(secret.Id, gender).Name, member.Who) { Language = member.Language })];
    }

    /// <summary>Records that a reaction was spoken, so the story gives no other this session.</summary>
    public void ReactionGiven(string? frontierId, StoryReactionDue due)
    {
        ArgumentNullException.ThrowIfNull(due);

        stories.Update(frontierId, due.StoryId, story => story.IsCurrent && story.Sessions == due.Session
            ? story with { ReactionSession = due.Session }
            : story);
    }

    /// <summary>The most recently finished story the Commander has not answered, or null.</summary>
    private Story? Unanswered(string? frontierId) => stories.For(frontierId)
        .GroupBy(story => story.Id, StringComparer.OrdinalIgnoreCase)
        .Select(runs => runs.MaxBy(run => run.PickedAt)!)
        .Where(story => story is { State: StoryState.Finished, EndingChoice: null, IsWritten: false })
        .OrderByDescending(story => story.StoppedAt)
        .FirstOrDefault();

    /// <summary>The ending to post, when a story has finished and its message has not been posted.</summary>
    public StoryEndingDue? EndingDue(string? frontierId) =>
        Unanswered(frontierId) is { EndingPostedAt: null } story && Hidden(story.Id) is { } secret
            ? new StoryEndingDue(story.Id, story.Title, secret.End, secret.Options)
            : null;

    /// <summary>The title of the story whose posted ending waits for an answer, or null.</summary>
    public string? EndingTitle(string? frontierId) => Unanswered(frontierId) is { EndingPostedAt: not null } story ? story.Title : null;

    /// <summary>The id of the story whose posted ending waits for an answer, or null.</summary>
    public string? EndingStoryId(string? frontierId) => Unanswered(frontierId) is { EndingPostedAt: not null } story ? story.Id : null;

    /// <summary>Records that the ending message was posted, so it is not posted again.</summary>
    public void EndingPosted(string? frontierId, string storyId, DateTimeOffset now) =>
        stories.Update(frontierId, storyId, story => story is { State: StoryState.Finished, EndingPostedAt: null }
            ? story with { EndingPostedAt = now }
            : story);

    /// <summary>
    /// Records the Commander's answer to the ending, <paramref name="choice"/> counting from one, and returns the
    /// story's last line and the waking line of each core the option adds. Only the Commander reaches this.
    /// </summary>
    public StoryAnswer Answer(string? frontierId, int? choice)
    {
        if (Unanswered(frontierId) is not { EndingPostedAt: not null } story || Hidden(story.Id) is not { } secret)
        {
            return StoryAnswer.Refused("No ending is waiting for an answer.");
        }

        var options = secret.Options;

        if (choice is null && options.Count != 1)
        {
            return StoryAnswer.Refused($"Which ending? Choose a number from one to {options.Count}.");
        }

        var index = (choice ?? 1) - 1;

        if (index < 0 || index >= options.Count)
        {
            return StoryAnswer.Refused($"There is no option {choice}. Choose a number from one to {options.Count}.");
        }

        var picked = options[index];
        var recorded = false;

        stories.Update(frontierId, story.Id, current =>
        {
            recorded = current.EndingChoice is null;
            return recorded ? current with { EndingChoice = picked.Id } : current;
        });

        if (!recorded)
        {
            return StoryAnswer.Refused("That ending has been answered.");
        }

        logger.LogInformation("{Title}: the ending {Option} was chosen", story.Title, picked.Id);
        return new StoryAnswer(null, picked.After, [.. picked.Add.Select(StoryEnding.Waking)]);
    }

    private void Stop(string? frontierId, Story story, StoryState state, DateTimeOffset now, bool restoreBackstory)
    {
        if (WaitedOn(story) is { } key && book.Standing(frontierId, key) is { Adventure.IsActive: true, IsDone: false })
        {
            book.Abandon(frontierId, key, now);
        }

        stories.Save(frontierId, story with { State = state, StoppedAt = now });
        logger.LogInformation("{Title} is {State}", story.Title, state);

        if (restoreBackstory)
        {
            RestoreBackstory(frontierId);
        }

        ArchiveChapters(frontierId);
    }

    /// <summary>The Backstory to keep across a pick: empty when none is set or it is a catalog card's words.</summary>
    private string BackstoryBeforePick()
    {
        var current = Backstory();

        return string.IsNullOrWhiteSpace(current)
            || catalog().Cards.Any(card => string.Equals(card.InYourWords, current, StringComparison.Ordinal))
            ? ""
            : current;
    }

    private void RestoreBackstory(string? frontierId) => setBackstory(stories.DefaultBackstory(frontierId) ?? "");

    /// <summary>
    /// Moves every story chapter in the adventure file to the archive except the last two of the current story and of each
    /// shelved one, those with lines still to be said, and the current story's detour, with when each beat fired. Writes both files, so it never runs on the tick.
    /// </summary>
    public void ArchiveChapters(string? frontierId)
    {
        var commander = frontierId ?? AdventureStore.NoCommander;
        var kept = stories.For(frontierId)
            .Where(story => story.IsCurrentOrShelved)
            .SelectMany(story => story.Chapters.TakeLast(2).Append(story.Detour?.Key)
                .Concat(story.Chapters.Where(chapter => book.Standing(frontierId, chapter)?.Unsaid() is { Count: > 0 })))
            .OfType<string>()
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var moving = book.Store.For(frontierId).Where(adventure => adventure.StoryId is not null && !kept.Contains(adventure.Key)).ToList();

        foreach (var adventure in moving)
        {
            var run = stories.For(frontierId).FirstOrDefault(story =>
                string.Equals(story.Id, adventure.StoryId, StringComparison.OrdinalIgnoreCase)
                && story.Chapters.Contains(adventure.Key, StringComparer.OrdinalIgnoreCase));
            var standing = book.Standing(frontierId, adventure.Key);

            Archive.Append(new ArchivedChapter(commander, adventure.StoryId!, run?.PickedAt, adventure, standing?.Fired ?? [], standing?.FiredBy ?? []));
            book.Remove(frontierId, adventure.Key);
        }

        if (moving.Count > 0)
        {
            logger.LogInformation("Moved {Count} story chapters to the archive", moving.Count);
        }
    }

    /// <summary><see cref="ArchiveChapters(string?)"/> for every Commander with adventures on file.</summary>
    public void ArchiveChapters()
    {
        foreach (var commander in book.Store.Commanders)
        {
            ArchiveChapters(commander);
        }
    }

    /// <summary>
    /// The chapter at <paramref name="index"/> of the story's chapters in full, with every chapter before it from the
    /// adventure file or the archive; null when there is none or it is not on file.
    /// </summary>
    private AdventureChapter? ChapterAt(string? frontierId, Story story, int index)
    {
        if (index < 0 || index >= story.Chapters.Count || book.ChapterOf(frontierId, story.Chapters[index]) is not { } chapter)
        {
            return null;
        }

        return chapter with { Earlier = [.. story.Chapters.Take(index).Select(key => ChapterOf(frontierId, story, key)).OfType<Adventure>()] };
    }

    /// <summary>A chapter of this run of the story, from the adventure file or the archive.</summary>
    private Adventure? ChapterOf(string? frontierId, Story story, string key) => ChapterStanding(frontierId, story, key)?.Adventure;

    /// <summary>The standing of a chapter of this run of the story, from the adventure file or the archive.</summary>
    private AdventureStanding? ChapterStanding(string? frontierId, Story story, string key) =>
        book.Standing(frontierId, key) ?? Archive.Find(frontierId, story, key)?.Standing;

    private async Task<string?> WriteChapterAsync(string? frontierId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (IsWrittenStory(frontierId))
        {
            return await StartWrittenAsync(frontierId, cancellationToken).ConfigureAwait(false);
        }

        var commander = frontierId ?? AdventureStore.NoCommander;

        if (stories.Current(frontierId) is { IsWithoutOdyssey: true })
        {
            return NeedsOdyssey;
        }

        lock (_gate)
        {
            if (_switching)
            {
                return Swapping;
            }

            if (!_writing.Add(commander))
            {
                return "A chapter is already being written.";
            }

            _failed.Remove(commander);
            _progress[commander] = new StoryProgress(Time);
        }

        WritingChanged?.Invoke();

        try
        {
            var attempt = new Attempt(null);
            var drawing = stories.Current(frontierId) is { } running && (running.BeaconScanAt is not null || running.Chapters.Count > 0);
            var stationsInReach = drawing
                ? await StationsInReachAsync(Game(), cancellationToken).ConfigureAwait(false)
                : true;
            var frontlineInReach = drawing
                ? await FrontlineInReachAsync(Game(), cancellationToken).ConfigureAwait(false)
                : true;
            var stateFamiliesInReach = drawing
                ? await StateFamiliesInReachAsync(Game(), cancellationToken).ConfigureAwait(false)
                : null;
            var warInReach = drawing
                ? await WarInReachAsync(Game(), cancellationToken).ConfigureAwait(false)
                : true;
            var front = drawing
                ? await FrontInReachAsync(Game(), cancellationToken).ConfigureAwait(false)
                : null;

            for (var draft = 1; draft <= Drafts; draft++)
            {
                if (draft > 1)
                {
                    logger.LogInformation("Writing draft {Draft} of {Drafts} of a story chapter", draft, Drafts);
                    Progress(frontierId)?.NextDraft();
                    WritingAgain?.Invoke(WritingAgainLine(draft, attempt.Detail is not null));
                }

                // A throw counts as a failure, so the tick does not start another paid write on every pass.
                try
                {
                    attempt = await WriteAsync(frontierId, now, draft, attempt.Detail, attempt.Plan, stationsInReach, frontlineInReach, stateFamiliesInReach, warInReach, front, cancellationToken).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Writing a story chapter failed");
                    attempt = new Attempt(AdventureOutcome.NotWritten, Retry: !cancellationToken.IsCancellationRequested, Plan: attempt.Plan);
                }

                if (!attempt.Retry)
                {
                    break;
                }
            }

            var refusal = attempt.Retry ? NoDraftStood : attempt.Refusal;

            if (refusal is null)
            {
                Progress(frontierId)?.Done();
            }

            if (refusal is not null)
            {
                lock (_gate)
                {
                    _failed.Add(commander);
                }

                logger.LogWarning("A story chapter was not written: {Refusal}", refusal);
            }

            return refusal;
        }
        finally
        {
            lock (_gate)
            {
                _writing.Remove(commander);
                _progress.Remove(commander);
            }

            WritingChanged?.Invoke();
        }
    }

    /// <summary>How many drafts a chapter gets before the write stops and waits for the Commander.</summary>
    public const int Drafts = 3;

    /// <summary>The refusal once every draft has failed.</summary>
    public static readonly string NoDraftStood =
        $"The chapter could not be written in {Drafts.ToString(CultureInfo.InvariantCulture)} drafts. Write it again and I will try {Drafts.ToString(CultureInfo.InvariantCulture)} more.";

    /// <summary>The clock the progress of a chapter write runs on.</summary>
    public TimeProvider Time { get; init; } = TimeProvider.System;

    /// <summary>Raised with the line to say before each draft after the first, on the thread doing the write.</summary>
    public event Action<string>? WritingAgain;

    private static readonly string[] Ordinals = ["first", "second", "third", "fourth", "fifth"];

    /// <summary>What is said before <paramref name="draft"/>; <paramref name="told"/> is whether that draft is told what went wrong.</summary>
    public static string WritingAgainLine(int draft, bool told)
    {
        var failed = Ordinals[Math.Clamp(draft - 2, 0, Ordinals.Length - 1)];
        var opening = draft == 2
            ? $"The {failed} draft of the chapter could not be used, so I am writing another."
            : $"The {failed} draft could not be used either, so I am writing {(draft == Drafts ? "a final one" : "another")}.";

        return opening + (told
            ? " The new draft is told what was wrong with the one before, so it can avoid the same mistake."
            : " No draft came back that time, and a fault like that does not usually repeat.");
    }

    /// <summary>One draft's result: the refusal or null, whether another draft may succeed, what to tell it, and the plan every later draft keeps.</summary>
    private sealed record Attempt(string? Refusal, bool Retry = false, string? Detail = null, ChapterPlan? Plan = null);

    private async Task<Attempt> WriteAsync(
        string? frontierId, DateTimeOffset now, int draftNumber, string? lastDraftRefused, ChapterPlan? plan, bool stationsInReach, bool frontlineInReach, IReadOnlySet<string>? stateFamiliesInReach, bool warInReach, ChapterFront? front, CancellationToken cancellationToken)
    {
        if (stories.Current(frontierId) is not { State: StoryState.Running } story)
        {
            return new("No story is running.");
        }

        if (Hidden(story.Id) is not { } secret)
        {
            return new($"The hidden layer of {story.Title} is missing from this build.");
        }

        if (story.Detour is not null && !DetourOver(frontierId, story))
        {
            return new("A detour is under way.");
        }

        var rewriting = story.Rewrite is { } marker && marker.Chapter == story.CurrentChapter;
        var setAside = rewriting || (story.Detour is not null && story.CurrentChapter is { } asideKey && book.Store.Find(frontierId, asideKey) is { IsSetAside: true });
        var replacing = setAside || (story.CurrentChapter is { } failedKey && book.Store.Find(frontierId, failedKey) is { IsFailed: true });
        var rewrites = replacing ? story.Rewrites + 1 : 0;

        if (!replacing && story.FinaleChapter >= story.Pacing.FinaleChapters)
        {
            return new($"{story.Title} has had its last chapter.");
        }

        story = WithBar(frontierId, story);
        var number = replacing ? story.Chapters.Count : story.Chapters.Count + 1;
        AdventureChapter? previous = null;
        AdventureChapter? failed = null;

        if (replacing)
        {
            failed = ChapterAt(frontierId, story, story.Chapters.Count - 1);
            previous = ChapterAt(frontierId, story, story.Chapters.Count - 2);

            if (failed is null || (story.Chapters.Count > 1 && previous is null))
            {
                return new("The chapter before is no longer on file.");
            }
        }
        else if (story.CurrentChapter is not null
            && (previous = ChapterAt(frontierId, story, story.Chapters.Count - 1)) is null)
        {
            return new("The chapter before is no longer on file.");
        }

        var engineerReport = Engineers?.Invoke();
        var span = replacing || story.DrawnSpan is not { } open
            ? story.DrawnSpan
            : DrawnSpans.Next(
                open, Game()?.Location.StarPos, story.Chapters, story.ChangedChapters, Weights(Game()?.Statistics ?? CareerStatistics.Empty).Weight(Career.Exploration),
                engineerReport is not null && GoalBook.NextEngineer(engineerReport)?.Engineer.IsFarFromTheBubble == true);

        if (!replacing && span is { Phase: DrawnSpanPhase.Out } outward && Game() is { Location.StarPos: { } from } current && SpanReach.Of(current) is { } outReach
            && !await PlacesOnTheWayAsync(from, outward.TargetAt, outReach.LightYears, cancellationToken).ConfigureAwait(false))
        {
            span = DrawnSpans.NothingOut(outward, from);
        }

        var spanClosedAt = !replacing && story.DrawnSpan is not null && span is null ? number - 1 : story.SpanClosedAt;
        var finaleFrom = replacing ? story.FinaleFrom : story.FinaleFrom ?? (FinaleDue(story, now) && span is null && !StillTravelling(secret, story, Game()?.Location.StarPos) ? number : null);
        var finaleChapter = number - finaleFrom + 1;
        var keptDestination = rewriting && finaleChapter == 1 ? story.FinaleDestination : null;
        var stage = finaleChapter is null ? StoryClues.Stage(story) : StoryStage.Finale;
        var laterActOne = stage == StoryStage.ActOne && story.Chapters.Count - (replacing ? 1 : 0) > 0;
        var reach = story.BeaconScanAt is null
            ? Reach()
            : null;

        var game = Game();
        var sinceBeacon = SinceBeacon(frontierId, story) + (replacing ? 0 : 1);
        var beaconChapter = reach is { InReach: true };
        var authored = StoryBlack.Covers(secret, StoryClues.BeatKeys(story.Pacing, stage, reach?.InReach != false, finaleChapter, laterActOne));
        var inTheBlack = authored || span is not null;
        var leg = authored && story.BeaconScanAt is not null ? StoryBlack.Leg(secret, StoryClues.BeatKeys(story.Pacing, stage, reach?.InReach != false, finaleChapter, laterActOne), story.TowardLegs, game?.Location.StarPos) : null;
        var toward = leg?.To.System;
        var pulled = finaleChapter is null && !beaconChapter && ChapterPull.Pulls(leg?.To.Position, game?.Location.StarPos);
        var home = inTheBlack ? null : HomeLeg.Next(story.HomeTarget, game?.Location.StarPos, replacing ? story.Chapters.SkipLast(1).ToList() : story.Chapters, story.ChangedChapters, finaleChapter is not null || beaconChapter);
        var chosen = story.ChosenDestination;
        var ordinary = finaleChapter is null && !beaconChapter && toward is null;

        if (chosen is not null && Reached(chosen, game))
        {
            chosen = null;
        }

        var heading = ordinary ? chosen : null;
        var homeLeg = heading is null ? home : null;
        var spanTravels = span is { Phase: DrawnSpanPhase.Out or DrawnSpanPhase.Back } travelsOn && number > travelsOn.Opened;

        var statistics = game?.Statistics ?? CareerStatistics.Empty;
        IReadOnlyList<NotablePlace> sights = [];
        DrawnSpan? sightSpan = null;
        var position = game?.Location.StarPos;
        var sightReach = game is null ? null : SpanReach.Of(game);

        if (span is { Kind: DrawnSpanKind.Sight, Phase: DrawnSpanPhase.Out } sightOut && number > sightOut.Opened && position is { } here && sightReach is { } sightOutReach)
        {
            if (await SpanSightAsync(sightOut, cancellationToken).ConfigureAwait(false) is { } target && DrawnSpans.ChaptersOut(target.DistanceFrom(here), sightOutReach.LightYears) == 1)
            {
                sights = [target];
            }
        }
        else if (story.BeaconScanAt is not null
            && finaleChapter is null
            && homeLeg is null
            && heading is null
            && !pulled
            && span is null
            && position is { } at
            && sightReach is { } reachOfSpans
            && ChapterDraw.Sightsee(Weights(statistics), previous?.Previous.Sight is not null, ChapterDraw.SightSeed(story.Id, number, rewrites)))
        {
            var earlier = (replacing ? story.Chapters.SkipLast(1) : story.Chapters).Select(chapterKey => ChapterOf(frontierId, story, chapterKey)?.Sight).OfType<string>().ToList();
            var offered = await SightsAsync(at, inTheBlack ? null : ChapterBand.Of(at), earlier, DrawnSpans.SightRadius(story.Pacing, reachOfSpans.LightYears), cancellationToken).ConfigureAwait(false);

            if (NotableSights.Choose(offered, ChapterDraw.SightPickSeed(story.Id, number, rewrites)) is { } chosenSight)
            {
                if (chosenSight.DistanceFrom(at) <= reachOfSpans.SessionLightYears)
                {
                    sights = [chosenSight];
                }
                else if (!replacing)
                {
                    sightSpan = DrawnSpans.OpenSight(story.Id, number, story.Pacing, chosenSight, at);

                    // A span one chapter out reaches its sight in the chapter that opens it.
                    if (DrawnSpans.ChaptersOut(chosenSight.DistanceFrom(at), reachOfSpans.LightYears) == 1)
                    {
                        sights = [chosenSight];
                    }
                }
            }
        }

        var sightseeing = sights.Count > 0;
        IReadOnlyList<GoalClimbStep> goals = [];
        Engineer? farEngineer = null;

        if (story.BeaconScanAt is not null && finaleChapter is null && catalog().Find(story.Id) is { Goals: true } goalsCard)
        {
            var listed = GoalClimb.Listed(GoalClimb.Standings(game, Mine?.Invoke()), goalsCard.GoalArcs);

            IReadOnlyList<GoalClimbStep> Climb(EngineerSteps offered) =>
                GoalClimb.Steps(
                    listed,
                    game,
                    engineerReport,
                    row => ChapterDraw.Drawable(row, DrawFleet.Of(game).Held, stationsInReach, story.Refused, frontlineInReach, stateFamiliesInReach, warInReach, front is not null),
                    offered);

            var travellingToEngineer = span is { Kind: DrawnSpanKind.Engineers, Phase: DrawnSpanPhase.Out or DrawnSpanPhase.Back };

            // A far engineer is never carried plainly; a long enough story opens a span for them below.
            goals = Climb(travellingToEngineer ? EngineerSteps.None : EngineerSteps.NotFarAway);
            farEngineer = travellingToEngineer ? null : GoalClimb.FarEngineer(Climb(EngineerSteps.All), engineerReport, position);
        }

        var weights = Weights(statistics);
        var fixedPlaces = FixedPlaces(story, finaleChapter) + (finaleChapter is null && (ChapterBand.ReservesAPlace(game?.Location.StarPos, inTheBlack) || homeLeg is not null || heading is not null || pulled || spanTravels) ? 1 : 0) + (sightseeing ? 1 : 0)
            + (span is { } first && first.Opened == number ? 1 : 0);
        IReadOnlyList<Func<DrawableActivity, bool>> limits = span is { } later && number > later.Opened
            ? [DrawnSpans.FirstSlot, .. GoalClimb.Limits(goals).Skip(1)]
            : GoalClimb.Limits(goals);

        IReadOnlyList<DrawnActivity>? Drawn(int places) =>
            ChapterDraw.Draw(
                weights,
                game?.Ranks ?? RankState.Empty,
                game?.Ship ?? ShipLoadout.Unknown,
                odyssey: true,
                previous is null ? [] : AdventureGenerator.RecentActivities(previous),
                story.Refused,
                ChapterFit.IsComfortChapter(sinceBeacon),
                statistics,
                places,
                ChapterDraw.Seed(story.Id, number, replacing ? -rewrites : null),
                sinceBeacon / ChapterFit.ComfortEvery,
                stationsInReach,
                NeverCompleted(),
                Tools is null ? null : StepEventCatalogue.Default,
                Tools?.Invoke(),
                GoalClimb.Slots(goals),
                limits,
                frontlineInReach,
                stateFamiliesInReach,
                warInReach,
                front,
                DrawFleet.Others(game)) is { Count: > 0 } drawn
                ? drawn
                : null;

        var slots = Draws(story.BeaconScanAt is not null, number, finaleChapter, reach) ? Drawn(fixedPlaces) : null;
        var spanReach = game is null ? null : SpanReach.Of(game);
        var gates = new DrawnSpanGates
        {
            NewChapter = !replacing,
            BeaconScanned = story.BeaconScanAt is not null,
            Finale = finaleChapter is not null,
            AuthoredSpan = authored,
            SpanOpen = span is not null || sightSpan is not null || sights.Count > 0,
            Heading = home is not null || chosen is not null,
            ExplorationWeight = weights.Weight(Career.Exploration),
            Reach = spanReach,
            At = game?.Location.StarPos,
        };

        // A span that reaches its sight in this chapter has the sight for its stop; one farther out keeps a place for the stop it travels to.
        if (sightSpan is not null && slots is not null)
        {
            if (sights.Count > 0)
            {
                span = sightSpan;
                inTheBlack = true;
            }
            else if (Drawn(fixedPlaces + 1) is { } sightTravelling
                && await PlacesOnTheWayAsync(sightSpan.StartAt, sightSpan.TargetAt, spanReach!.LightYears, cancellationToken).ConfigureAwait(false))
            {
                span = sightSpan;
                slots = sightTravelling;
                inTheBlack = true;
            }
        }

        // The engineer span opens in place of the objective, whatever the Exploration weight; a second draw keeps a place for its travel stop.
        var engineerOpened = false;

        if (slots is not null
            && farEngineer is not null
            && !authored
            && !sightseeing
            && span is null
            && gates.HoldsWithoutWeight
            && gates is { At: { } engineerFrom }
            && DrawnSpans.OpenEngineer(number, story.Pacing, farEngineer, engineerFrom) is { } engineerSpan
            && Drawn(fixedPlaces + 1) is { } engineerTravelling
            && await PlacesOnTheWayAsync(engineerSpan.StartAt, engineerSpan.TargetAt, spanReach!.LightYears, cancellationToken).ConfigureAwait(false))
        {
            span = engineerSpan;
            slots = engineerTravelling;
            inTheBlack = true;
            engineerOpened = true;
        }

        // The second draw keeps a place for the stop the span travels to.
        if (slots is not null
            && !engineerOpened
            && gates.Hold
            && Drawn(fixedPlaces + 1) is { } travelling
            && DrawnSpans.Explores(travelling)
            && DrawnSpans.Open(story.Id, number, story.Pacing, gates, spanClosedAt == number - 1) is { } opened
            && await PlacesOnTheWayAsync(opened.StartAt, opened.TargetAt, spanReach!.LightYears, cancellationToken).ConfigureAwait(false))
        {
            span = opened;
            slots = travelling;
            inTheBlack = true;
        }

        // A limited draw that fell back to the whole table works no arc.
        goals = GoalClimb.Worked(goals, slots);

        var opening = Opening(frontierId, story, secret, StoryClues.BeatKeys(story.Pacing, stage, reach?.InReach != false, finaleChapter, laterActOne), game?.Ship.Type);

        var ask = new AdventureAsk(
            span is { Phase: DrawnSpanPhase.There } && heading is null ? AdventureReach.Session
            : homeLeg is not null || heading is not null || pulled || span is not null ? AdventureReach.Anywhere : AdventureReach.Session,
            AdventureLength.Evening,
            Chapter: previous,
            Story: Asked(
                opening,
                secret,
                number,
                now,
                stage,
                finaleChapter,
                reach is { InReach: true } ? new AdventureBeacon(reach.Address, reach.System, reach.EasierWith, reach.SwapTo) { SwapHull = reach.SwapHull, SwapSystem = reach.SwapSystem } : null,
                reach is { InReach: false, Why: { } why } ? new AdventureBeaconAway(reach.System, reach.LightYears, why, reach.Unarmed, reach.Carrier, reach.EasierWith) : null,
                reach?.InReach != false,
                slots,
                finaleChapter > 1 ? story.FinaleDestination : keptDestination,
                homeLeg,
                goals.Count > 0 ? goals : null,
                game?.Ship.Type,
                inTheBlack,
                sightseeing ? sights : null,
                toward,
                heading,
                towardAt: leg?.To.Position,
                laterActOne: laterActOne,
                span: span,
                spanReach: spanReach),
            LastDraftRefused: lastDraftRefused,
            Progress: Progress(frontierId),
            Draft: draftNumber,
            Failed: setAside ? null : failed,
            SetAside: setAside && failed is not null ? SetAsideAsk(story, failed, game?.Location.StarSystem) : null,
            CrimeRefused: CrimeRefused(),
            Plan: plan);

        var outcome = await write(ask, now, cancellationToken).ConfigureAwait(false);

        if (outcome.Draft is not { } draft)
        {
            return outcome.Internal
                ? new(outcome.Message, Retry: outcome.Redraftable, Detail: outcome.ForNextDraft, Plan: outcome.Plan)
                : new(outcome.Message ?? "Nothing came back.");
        }

        // The story may have been switched or abandoned while the model wrote.
        if (stories.Current(frontierId) is not { State: StoryState.Running } still || still.PickedAt != story.PickedAt || still.Chapters.Count != story.Chapters.Count)
        {
            return new("The story changed while its chapter was being written.");
        }

        var key = UniqueKey(frontierId, still, draft.Key);

        // The opening and the narrated scan are said before chapter one, introducing whoever speaks in them.
        var saidFirst = number == 1 && !replacing ? (secret.Opening ?? []).Append(secret.Scan).OfType<StoryLine>().Select(line => line.Speaker) : [];
        draft = StoryIntroductions.Introduce(draft, still with { Introduced = [.. still.Introduced, .. saidFirst] }, secret, Gender());

        if ((book.Write(frontierId, draft with { Key = key, StoryId = story.Id }) ?? book.Begin(frontierId, key, now)) is { } refusal)
        {
            return new(refusal);
        }

        stories.Save(frontierId, still with
        {
            Chapters = [.. replacing ? still.Chapters.SkipLast(1) : still.Chapters, key],
            Switched = opening.Switched,
            Boarded = null,
            Left = null,
            AwaitingSeat = [.. opening.AwaitingSeat, .. Unseated(ask.Story?.Due, draft, opening.AwaitingSeat)],
            FinaleFrom = finaleFrom,
            FinaleDestination = finaleChapter == 1 && keptDestination is null ? outcome.Destination : still.FinaleDestination,
            HomeTarget = home,
            DrawnSpan = span,
            SpanClosedAt = spanClosedAt,
            ChosenDestination = chosen,
            TowardLegs = leg is null ? still.TowardLegs : new Dictionary<int, int>(still.TowardLegs) { [leg.Span] = leg.Leg },
            Detour = setAside ? null : still.Detour,
            Rewrite = null,
            Rewrites = rewrites,
            ChangedChapters = setAside ? [.. still.ChangedChapters, key] : still.ChangedChapters,
        });
        logger.LogInformation("{Title}: chapter {Number}, {Name}, begins", story.Title, number, draft.Name);

        if (failed is not null)
        {
            ArchiveFailed(frontierId, still, failed.Previous);
        }

        if (setAside && story.Detour is { } detour)
        {
            book.Remove(frontierId, detour.Key);
        }

        ArchiveChapters(frontierId);
        return new(null);
    }

    /// <summary>The set-aside chapter handed to the writer: from the rewrite marker when there is one, otherwise from the detour.</summary>
    private static AdventureSetAside SetAsideAsk(Story story, AdventureChapter chapter, string? here) =>
        story.Rewrite is { } rewrite
            ? new AdventureSetAside(chapter, rewrite.Done, null, here)
            : new AdventureSetAside(chapter, story.Detour?.Done ?? [], story.Detour?.Words, here);

    /// <summary>The members of the boardings handed with no seat that the chapter does not place and the list does not already hold.</summary>
    private static IEnumerable<string> Unseated(IReadOnlyList<StorySwitch>? due, Adventure chapter, IReadOnlyList<string> waiting)
    {
        var placed = chapter.OpeningBoards.Concat(chapter.Beats.SelectMany(beat => beat.Boards)).ToHashSet(StringComparer.Ordinal);

        return (due ?? [])
            .Where(entry => entry.Seats is not null && !placed.Contains(entry.Id) && !waiting.Contains(entry.Id, StringComparer.Ordinal))
            .Select(entry => entry.Id)
            .Distinct(StringComparer.Ordinal);
    }

    /// <summary>Moves a failed chapter the replacement has taken the place of to the archive under this run, and off the adventure file.</summary>
    private void ArchiveFailed(string? frontierId, Story story, Adventure failed)
    {
        var commander = frontierId ?? AdventureStore.NoCommander;
        var standing = book.Standing(frontierId, failed.Key);

        Archive.Append(new ArchivedChapter(commander, story.Id, story.PickedAt, failed, standing?.Fired ?? [], standing?.FiredBy ?? []));
        book.Remove(frontierId, failed.Key);
    }

    private AdventureStory Asked(
        Story story,
        StorySecret secret,
        int number,
        DateTimeOffset now,
        StoryStage stage,
        int? finaleChapter,
        AdventureBeacon? beacon,
        AdventureBeaconAway? away,
        bool beaconInReach,
        IReadOnlyList<DrawnActivity>? slots,
        AdventureDestination? destination,
        string? home = null,
        IReadOnlyList<GoalClimbStep>? goals = null,
        string? hull = null,
        bool inTheBlack = false,
        IReadOnlyList<NotablePlace>? sights = null,
        string? toward = null,
        AdventureHeading? chosen = null,
        StarPosition? towardAt = null,
        bool laterActOne = false,
        DrawnSpan? span = null,
        SpanReach? spanReach = null)
    {
        var card = catalog().Find(story.Id);

        return new AdventureStory(
            story.Id,
            story.Title,
            story.PublicLayer,
            StoryClues.Brief(story, secret),
            number,
            Math.Max(0, (now - story.PickedAt).Days),
            story.SinceBeacon(now)?.Days,
            beacon,
            card?.Level,
            StoryClues.StageName(stage),
            StoryClues.Beats(secret.Beats, story.Pacing, stage, beaconInReach, finaleChapter, laterActOne),
            finaleChapter,
            away,
            story.Pacing.Name,
            story.Pacing.FinaleChapters,
            card?.Genre,
            card?.Genre is { } genre ? ChapterFit.Elements.GetValueOrDefault(genre) : null,
            ChapterFit.Size(story.Pacing),
            slots,
            destination,
            story.Refused,
            [.. secret.Cast.Select(member => new AdventureSpeaker(member.Id, member.Shown(secret.Id, Gender()).Name, member.Who) { Role = member.Role, OnCarrier = member.OnCarrier })],
            Aboard()?.Name,
            Aboard()?.Stock == true,
            home,
            story.BeaconsRemembered > 0,
            goals,
            StoryAboard.BySpan(secret, story),
            StoryAboard.Due(secret, story, StoryClues.BeatKeys(story.Pacing, stage, beaconInReach, finaleChapter, laterActOne), hull),
            sights)
        {
            OnComms = StoryAboard.Seatless(secret, StoryAboard.BySpan(secret, story), StoryAboard.BySpan(secret, story), hull),
            OnCarrier = StoryAboard.OnCarrierBySpan(secret, story),
            InTheBlack = inTheBlack,
            Toward = toward,
            TowardAt = towardAt,
            Chosen = chosen,
            Span = span,
            SpanReach = spanReach,
        };
    }

    /// <summary>Whether the Commander is in <paramref name="chosen"/>'s system, or on the way home within <see cref="HomeLeg.Home"/> of Sol or Colonia.</summary>
    private static bool Reached(AdventureHeading chosen, CommanderGameState? game) =>
        game?.Location is { } location
        && (location.SystemAddress == chosen.SystemAddress || (chosen.Home && location.StarPos is { } at && at.DistanceTo(chosen.Position) <= HomeLeg.Home));

    private Task<bool> PlacesOnTheWayAsync(StarPosition start, StarPosition target, double reach, CancellationToken cancellationToken) =>
        DrawGates.PlacesOnTheWayAsync(Galaxy?.Invoke(), start, target, reach, logger, cancellationToken);

    /// <summary>Whether the story's current stage lies in a span whose destination the Commander has not reached.</summary>
    private static bool StillTravelling(StorySecret secret, Story story, StarPosition? at) =>
        ChapterPull.Pulls(StoryBlack.Leg(secret, StoryClues.BeatKeys(story.Pacing, StoryClues.Stage(story), true, null), story.TowardLegs, at)?.To.Position, at);

    private bool FinaleDue(Story story, DateTimeOffset now) =>
        StoryClues.FinaleDue(story, now, story.GoalsAtPick is not null && GoalClimb.AllDone(GoalsOf(story.Id)));

    /// <summary>
    /// Whether chapter <paramref name="number"/> draws activities: every chapter after the beacon scan, and before it an act-one
    /// chapter from chapter two on whose beacon is out of reach. Chapter one and a chapter that ends on the beacon travel.
    /// </summary>
    internal static bool Draws(bool scanned, int number, int? finaleChapter, BeaconReach? reach) =>
        scanned || (finaleChapter is null && number > 1 && reach is { InReach: false });

    /// <summary>The story's chapters written since the beacon scan; none before it.</summary>
    private int SinceBeacon(string? frontierId, Story story) => story.BeaconScanAt is { } scanned
        ? story.Chapters.Count(key => ChapterOf(frontierId, story, key) is { } chapter && chapter.Written >= scanned)
        : 0;

    /// <summary>The refusal for a story whose cast cannot speak yet, raising <see cref="VoicesNotReady"/>; null when it can.</summary>
    private string? Unready(string id, string title)
    {
        if (VoicesMissing(id) is not { Count: > 0 } missing)
        {
            return null;
        }

        var message = StoryVoices.CannotStart(title, missing);
        logger.LogInformation("{Title} was not picked: {Count} voice prerequisite(s) missing", title, missing.Count);
        VoicesNotReady?.Invoke(title, message);
        return message;
    }

    /// <summary>
    /// Whether the running story's cast has lost a voice, raising <see cref="VoicesNotReady"/> when it has. Checked at
    /// most once every <see cref="VoiceCheck"/>.
    /// </summary>
    private bool LostAVoice(string? frontierId, Story story, DateTimeOffset now)
    {
        var commander = frontierId ?? AdventureStore.NoCommander;

        lock (_gate)
        {
            if (_voicesChecked.TryGetValue(commander, out var last) && now >= last && now - last < VoiceCheck)
            {
                return false;
            }

            _voicesChecked[commander] = now;
        }

        if (VoicesMissing(story.Id) is not { Count: > 0 } missing)
        {
            return false;
        }

        logger.LogInformation("{Title} is paused: {Count} voice prerequisite(s) missing", story.Title, missing.Count);
        VoicesNotReady?.Invoke(story.Title, StoryVoices.Paused(story.Title, missing));
        return true;
    }

    /// <summary>The hidden layer with every name token resolved for this Commander.</summary>
    private StorySecret? Hidden(string id) => catalog().Secret(id)?.For(Gender());

    /// <summary>A key used by no adventure on file, no chapter of any run of the Commander's stories and no archived chapter of the story.</summary>
    private string UniqueKey(string? frontierId, Story story, string wanted)
    {
        var existing = book.Store.For(frontierId).Select(adventure => adventure.Key)
            .Concat(story.Chapters)
            .Concat(stories.For(frontierId).SelectMany(run => run.Chapters))
            .Concat(Archive.For(frontierId)
                .Where(chapter => string.Equals(chapter.StoryId, story.Id, StringComparison.OrdinalIgnoreCase))
                .Select(chapter => chapter.Adventure.Key))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return AdventureKeys.Unique(wanted, "chapter", existing.Contains);
    }

    /// <summary>Whether <paramref name="set"/> holds this Commander, read under the gate.</summary>
    private bool Holds(HashSet<string> set, string? frontierId)
    {
        lock (_gate)
        {
            return set.Contains(frontierId ?? AdventureStore.NoCommander);
        }
    }

    /// <summary>This Commander's entry in <paramref name="map"/>, read under the gate; null for none.</summary>
    private T? Held<T>(Dictionary<string, T> map, string? frontierId)
        where T : class
    {
        lock (_gate)
        {
            return map.GetValueOrDefault(frontierId ?? AdventureStore.NoCommander);
        }
    }

    /// <summary>Removes this Commander's entry from <paramref name="map"/> under the gate.</summary>
    private bool Removed<T>(Dictionary<string, T> map, string? frontierId, [MaybeNullWhen(false)] out T value)
    {
        lock (_gate)
        {
            return map.Remove(frontierId ?? AdventureStore.NoCommander, out value);
        }
    }

    /// <summary>
    /// This Commander's due, removed under the gate, when the running story is still the one it was picked with and
    /// <paramref name="stillHolds"/> holds for it; null otherwise.
    /// </summary>
    private T? Taken<T>(Dictionary<string, T> due, string? frontierId, Func<Story, bool> stillHolds)
        where T : class, IStoryDue =>
        Removed(due, frontierId, out var taken)
        && stories.Current(frontierId) is { State: StoryState.Running } story
        && stillHolds(story)
        && string.Equals(story.Id, taken.StoryId, StringComparison.OrdinalIgnoreCase)
            ? taken
            : null;
}
