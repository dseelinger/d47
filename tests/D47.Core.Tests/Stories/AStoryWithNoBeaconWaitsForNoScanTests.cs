using D47.Core.Adventures;
using D47.Core.Journal;
using D47.Core.Persona;
using D47.Core.Stories;
using D47.Core.Tests.Conversation;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using static D47.Core.Tests.Stories.StoryFixtures;

namespace D47.Core.Tests.Stories;

/// <summary>
/// A story whose card has no beacon keeps the Commander's core aboard, holds none back, and ends act one with chapter one,
/// whatever its number of chapters.
/// </summary>
public sealed class AStoryWithNoBeaconWaitsForNoScanTests
{
    /// <summary>The fixture card with no beacon, and the core that publishing adds for older versions.</summary>
    private static readonly StoryCard Plain = Card with { Beacon = null };

    private static StorySecret Hidden(StoryPacing pacing) =>
        Paced(pacing) with { Options = [new StoryOption { Id = "keep", Label = "Keep her", After = "She stays." }] };

    private static StoryFixtures Fixtures(StoryPacing? pacing = null, int picks = 1) => new(
        new RoundScriptedLlmProvider([.. Enumerable.Range(0, picks).SelectMany(_ => new[]
        {
            RoundScriptedLlmProvider.Saying(Lines()),
            RoundScriptedLlmProvider.Saying(NothingObjected),
        })]),
        Hidden(pacing ?? StoryPacing.ThreeMonths),
        Plain);

    private static async Task<StoryFixtures> PickedAsync(StoryPacing? pacing = null, int picks = 1)
    {
        var fixtures = Fixtures(pacing, picks);

        Assert.Null(await fixtures.Director.PickAsync("F1", Id, Now, CancellationToken.None));

        return fixtures;
    }

    private static Story OnRecord() => new()
    {
        Id = Other.Id,
        Title = Other.Title,
        PublicLayer = Other.Describe(),
        ClueCount = StoryPacing.OneYear.Clues,
        State = StoryState.Finished,
        PickedAt = Now.AddDays(-200),
        BeaconScanAt = Now.AddDays(-199),
        BeaconSystems = [BeaconAddress],
        StoppedAt = Now.AddDays(-1),
    };

    public static TheoryData<int> ClueCounts => [.. StoryPacing.All.Select(pacing => pacing.Clues)];

    [Theory]
    [MemberData(nameof(ClueCounts))]
    public async Task ChapterOneIsActOneWithNoBeaconAtEveryLength(int clues)
    {
        var pacing = StoryPacing.ForClues(clues)!;
        using var fixtures = await PickedAsync(pacing);

        var story = fixtures.Stories.Current("F1")!;
        var ask = Assert.Single(fixtures.Asks).Story!;
        var chapter = fixtures.Book.Store.Find("F1", story.CurrentChapter!)!;

        Assert.True(story.NoBeacon);
        Assert.Null(story.BeaconScanAt);
        Assert.Equal("Act one", ask.Stage);
        Assert.Equal(StoryClues.BeatKeys(pacing, StoryStage.ActOne, true, null), ask.StageBeats!.Select(beat => beat.Key));
        Assert.Null(ask.Beacon);
        Assert.Null(ask.BeaconAway);
        Assert.DoesNotContain(chapter.Beats.SelectMany(beat => beat.Steps), step => step.Trigger.Kind is TriggerKind.Beacon or TriggerKind.Reach);
    }

    [Theory]
    [MemberData(nameof(ClueCounts))]
    public async Task ThePickHoldsNoCoreBackAndWakesNone(int clues)
    {
        using var fixtures = await PickedAsync(StoryPacing.ForClues(clues));
        var voice = new SilentVoice();
        var waking = new StoryWaking(fixtures.Director, fixtures.Stories, fixtures.Book, new GameStateStore(), voice);
        var cores = fixtures.Cores("F1");

        waking.Tick([], Now);
        waking.Tick([], Now.AddMinutes(1));

        Assert.Equal(CoreHold.None, cores.Hold);
        Assert.All(PersonaCatalog.All, persona => Assert.True(cores.IsAwake(persona)));
        Assert.Empty(voice.Woke);
        Assert.Null(fixtures.Director.CoreOf("F1"));
        Assert.Null(fixtures.Director.TakeNarratedScan("F1"));
        Assert.Null(fixtures.Director.TakeRememberedScan("F1"));
    }

    [Fact]
    public async Task FinishingChapterOneEndsActOneAndGivesNoClue()
    {
        using var fixtures = await PickedAsync(picks: 2);
        var one = fixtures.Stories.Current("F1")!.CurrentChapter!;

        fixtures.Finish("F1", one, Now);

        Assert.True(fixtures.Book.Standing("F1", one)!.IsDone);
        Assert.Null(fixtures.Director.ClueDue("F1"));
        Assert.Null(await fixtures.Director.Tick("F1", Now.AddHours(1))!);

        Assert.Equal("Break into Two", fixtures.Asks[^1].Story!.Stage);

        fixtures.Finish("F1", fixtures.Stories.Current("F1")!.CurrentChapter!, Now.AddHours(2));

        Assert.Equal(new StoryClueDue(Id, 0), fixtures.Director.ClueDue("F1"));
    }

    [Fact]
    public async Task ThePromptNamesNoScanAndNoCoreToCome()
    {
        using var fixtures = await PickedAsync();
        var prompt = fixtures.Provider.Requests[0].Prompt.History[0].Text;

        Assert.Contains("No premise, objective, reason or line sends the Commander to a Guardian beacon", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("not yet scanned", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("already happened", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("came aboard", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("The core aboard once", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("Archivist", prompt, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARealScanWakesNothingLeavesTheStageAndCountsForALaterStory()
    {
        using var fixtures = await PickedAsync(picks: 2);
        var before = fixtures.Stories.Current("F1")!;

        Assert.Null(fixtures.ScanBeacon("F1", BeaconAddress, Now.AddHours(1)));

        var after = fixtures.Stories.Current("F1")!;

        Assert.Equal(StoryClues.Stage(before), StoryClues.Stage(after));
        Assert.Equal(before.ClueChapter, after.ClueChapter);
        Assert.Null(after.BeaconScanAt);
        Assert.Equal(HeldCores.None, after.HeldCores);
        Assert.Equal([BeaconAddress], after.BeaconSystems);

        Assert.Null(fixtures.Director.Abandon("F1", Now.AddDays(1)));
        Assert.True(fixtures.Director.Remembers("F1", Other));
        Assert.Null(await fixtures.Director.PickAsync("F1", Other.Id, Now.AddDays(2), CancellationToken.None));
        Assert.Equal(1, fixtures.Stories.Current("F1")!.BeaconsRemembered);
    }

    [Fact]
    public async Task AScanOnRecordIsNotRemembered()
    {
        using var fixtures = Fixtures();
        fixtures.Stories.Save("F1", OnRecord());

        Assert.False(fixtures.Director.Remembers("F1", Plain));
        Assert.Null(await fixtures.Director.PickAsync("F1", Id, Now, CancellationToken.None));

        Assert.Equal(0, fixtures.Stories.Current("F1")!.BeaconsRemembered);
        Assert.False(fixtures.Asks[0].Story!.Remembered);
    }

    [Fact]
    public async Task FlyingAgainStaysTickedThroughAStoryWithNoBeacon()
    {
        using var fixtures = Fixtures();
        fixtures.Stories.Save("F1", OnRecord());
        fixtures.Stories.SetBeaconForgotten("F1", true);

        Assert.Null(await fixtures.Director.PickAsync("F1", Id, Now, CancellationToken.None));
        Assert.Null(fixtures.Asks[0].Story!.Beacon);
        Assert.Null(fixtures.ScanBeacon("F1", SecondBeaconAddress, Now.AddHours(1)));

        Assert.True(fixtures.Stories.BeaconForgotten("F1"));
    }

    [Fact]
    public async Task AJumpStampsNoScan()
    {
        using var fixtures = await PickedAsync();

        var jumped = StoryJump.Jump(fixtures.Stories.Current("F1")!, StoryJumpTarget.AtClue(1), Now.AddHours(1))!;

        Assert.Null(jumped.BeaconScanAt);
        Assert.Equal(HeldCores.None, jumped.HeldCores);
        Assert.Equal(jumped.Pacing.Stages[1], StoryClues.Stage(jumped));
    }

    [Fact]
    public async Task TheRunIsReadBackWithNoBeacon()
    {
        using var fixtures = await PickedAsync();

        var reopened = StoryStore.Open(fixtures.StoryPath, fixtures.Files, NullLogger<StoryStore>.Instance).Current("F1")!;

        Assert.True(reopened.NoBeacon);
        Assert.Equal(HeldCores.None, reopened.HeldCores);
        Assert.False(reopened.AwaitsBeacon);
    }

    [Fact]
    public void ARunPickedWhileTheCardHadABeaconStillBringsItsCoreAboard()
    {
        using var fixtures = Fixtures();
        fixtures.Stories.Save("F1", new Story { Id = Id, Title = Card.Title, PublicLayer = Card.Describe(), PickedAt = Now });

        Assert.Equal(HeldCores.All, fixtures.Stories.Current("F1")!.HeldCores);
        Assert.Equal(CoreWaking.Cores, fixtures.ScanBeacon("F1", BeaconAddress, Now.AddHours(1)));
        Assert.Equal("archivist", fixtures.Director.CoreOf("F1")!.Id);
    }

    [Theory]
    [MemberData(nameof(ClueCounts))]
    public void ACardWithNoBeaconHasNoFaultAtAnyLength(int clues)
    {
        var pacing = StoryPacing.ForClues(clues)!;
        var beats = Secret.Beats.All.Where(beat => pacing.BeatKeys.Contains(beat.Key, StringComparer.Ordinal)).ToDictionary(beat => beat.Key, beat => beat.Line);
        var hidden = Hidden(pacing) with { Beats = System.Text.Json.JsonSerializer.Deserialize<StoryBeats>(System.Text.Json.JsonSerializer.Serialize(beats), System.Text.Json.JsonSerializerOptions.Web)! };

        Assert.Empty(StoryCatalog.Faults(Plain, hidden));
        Assert.Empty(StoryCatalog.Faults(Plain with { Core = null }, hidden));
        Assert.Empty(StoryCatalog.Faults(Plain with { Beacon = " ", Core = "nobody" }, hidden));
    }

    [Fact]
    public void AScanABeaconTripAndACoreAddedAreFaults()
    {
        var scanned = Hidden(StoryPacing.OneYear) with { Scan = new("The data link completes.", StorySpeaker.Narrator) };

        Assert.Equal([$"{Id}: scan is set, and the card has no beacon."], StoryCatalog.Faults(Plain, scanned));
        Assert.Equal([$"{Id}: beaconTrip is set, and the card has no beacon."], StoryCatalog.Faults(Plain with { BeaconTrip = true }, Hidden(StoryPacing.OneYear)));
        Assert.Equal([$"{Id}: options[0].add is not empty, and the card has no beacon."], StoryCatalog.Faults(Plain, Secret));
    }

    [Fact]
    public void ACardWithABeaconStillNeedsItsCore() =>
        Assert.Contains(StoryCatalog.Faults(Card with { Core = null }, Secret), fault => fault.Contains("the core is missing", StringComparison.Ordinal));

    [Fact]
    public void ASpanMayTravelBeforeBreakIntoTwo()
    {
        var hidden = Hidden(StoryPacing.OneYear) with { Black = [new StoryBlackSpan("setUp", "midpoint", "Sol")] };

        Assert.Empty(StoryCatalog.Faults(Plain, hidden));
        Assert.Contains(StoryCatalog.Faults(Card, hidden), fault => fault.Contains("starts before breakIntoTwo", StringComparison.Ordinal));
    }

    private sealed class SilentVoice : IStoryWakingVoice
    {
        public List<CoreWaking> Woke { get; } = [];

        public bool IsNarratingScan => false;

        public bool IsSayingOpening => false;

        public void NarrateStart(StoryOpeningDue? opening, StoryScanDue? scan, string? commander) => Assert.Null(scan);

        public void PostEndingIfDue(string? commander)
        {
        }

        public void CoresWoke(CoreWaking waking, D47.Core.Persona.Persona? storyCore) => Woke.Add(waking);

        public void ReadmitIfTheHoldChanged()
        {
        }

        public void SayAside(string line)
        {
        }
    }
}
