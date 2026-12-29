using D47.Core.Adventures;
using D47.Core.Conversation;
using D47.Core.Persona;
using D47.Core.Stories;
using D47.Core.Tests.Adventures;
using D47.Core.Tests.Conversation;
using Xunit;
using static D47.Core.Tests.Stories.StoryFixtures;

namespace D47.Core.Tests.Stories;

/// <summary>The ship clue comes from the introduced cast member who last spoke in the chapter, or the first introduced, never from the core or the Narrator.</summary>
public sealed class AShipClueIsGivenByAnIntroducedCharacterTests
{
    private const string Clue = "What ship to bring: Bring a ship that can fight: you need it after Ossen's Lantern.";

    private static StorySpeaker Member(string id) => new() { Id = id, Name = id, Who = "Someone.", Provider = StorySpeaker.Kokoro, Voice = "af_heart" };

    private static StoryFixtures Picked(params string[] introduced)
    {
        var fixtures = new StoryFixtures(
            new RoundScriptedLlmProvider(RoundScriptedLlmProvider.Saying(Lines())),
            Secret with { Cast = [Member("mara"), Member("ren"), Member("tape") with { Recorded = true }, Member("yui") with { Language = "ja" }] });

        Assert.Null(fixtures.Director.PickAsync("F1", Id, Now, CancellationToken.None).GetAwaiter().GetResult());

        foreach (var id in introduced)
        {
            fixtures.Director.Introduced("F1", Id, id);
        }

        return fixtures;
    }

    /// <summary>A chapter opened and then on its second objective, each spoken by the ids given.</summary>
    private static AdventureStanding Chapter(string? opening, string? first, string? introduces = null)
    {
        var route = AdventureFixtures.LanternRoute(AdventureFixtures.Accepted);
        var chapter = route with
        {
            StoryId = Id,
            OpeningLines = [new AdventureLine { Text = "One.", Speaker = opening, Introduces = introduces }],
            Beats = [route.Beats[0] with { Lines = [new AdventureLine { Text = "Two.", Speaker = first }] }, .. route.Beats.Skip(1)],
        };

        return AdventureFold.Apply(AdventureFold.Start(chapter), AdventureFixtures.Jump(AdventureFixtures.Lantern, AdventureFixtures.Accepted.AddMinutes(1)));
    }

    [Theory]
    [InlineData("mara", "ren", "ren")]
    [InlineData("ren", null, "ren")]
    [InlineData(null, null, "mara")]
    [InlineData("ren", "tape", "ren")]
    [InlineData("ren", "yui", "ren")]
    [InlineData(StorySpeaker.Narrator, StorySpeaker.Ship, "mara")]
    public void TheLastToSpeakGivesItOrElseTheFirstIntroduced(string? opening, string? first, string expected)
    {
        using var fixtures = Picked("tape", "yui", "mara", "ren");

        Assert.Equal(expected, fixtures.Director.ShipClueCharacter("F1", Chapter(opening, first))?.Shown.Id);
    }

    [Fact]
    public void NobodyGivesItBeforeAnyoneIsIntroduced()
    {
        using var fixtures = Picked();

        Assert.Null(fixtures.Director.ShipClueCharacter("F1", Chapter("mara", "ren")));
    }

    [Fact]
    public void AMemberTheOpeningJustIntroducedCanGiveIt()
    {
        using var fixtures = Picked();
        var chapter = Chapter("mara", null, introduces: "mara");

        Assert.Null(fixtures.Director.ShipClueCharacter("F1", chapter));
        Assert.Equal("mara", fixtures.Director.ShipClueCharacter("F1", chapter, said: -1)?.Shown.Id);
    }

    [Fact]
    public void AnotherStorysChapterHasNobodyToGiveIt()
    {
        using var fixtures = Picked("mara");
        var chapter = Chapter("mara", null);

        Assert.Null(fixtures.Director.ShipClueCharacter("F1", chapter with { Adventure = chapter.Adventure with { StoryId = null } }));
        Assert.Null(fixtures.Director.ShipClueCharacter("F1", chapter with { Adventure = chapter.Adventure with { StoryId = "the-other-story" } }));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ACastMemberAskedKnowsTheClueInTheCockpitOrOutOfIt(bool inCockpit)
    {
        var line = new CastLine(
            _ => new AdventureSpeaker("mara", "Mara Quell", "A salvager."), () => null, inCockpit: _ => inCockpit, objective: () => $"Now: go. {Clue}", ship: () => Clue);

        var decision = await line.RouteAsync(OnComms.Cast("mara", "Mara Quell"), "What ship should I bring?", TestContext.Current.CancellationToken);
        var speaker = Assert.IsType<LineDecision.Taken>(decision).Speaker;

        Assert.Equal(inCockpit, speaker.Brief.Contains(Clue, StringComparison.Ordinal));
        Assert.Equal(!inCockpit, speaker.LiveState?.Invoke()?.Contains(Clue, StringComparison.Ordinal) == true);
    }
}
