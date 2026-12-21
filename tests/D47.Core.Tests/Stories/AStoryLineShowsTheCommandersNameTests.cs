using System.Text.Json;
using D47.Core.Adventures;
using D47.Core.Stories;
using D47.Core.Tests.Adventures;
using Xunit;

namespace D47.Core.Tests.Stories;

/// <summary>
/// A placeholder in a spoken line shows the Commander's name on the panel, and the line is recorded and told to a model with
/// "Commander" in its place (#2974).
/// </summary>
public sealed class AStoryLineShowsTheCommandersNameTests
{
    private const string Name = "VEX ORRIN";

    [Theory]
    [InlineData("Welcome back, {commander-last}.", "Welcome back, Orrin.", "Welcome back, Commander.")]
    [InlineData("{commander} docked.", "Vex Orrin docked.", "Commander docked.")]
    [InlineData("Ready, {commander-first}?", "Ready, Vex?", "Ready, Commander?")]
    [InlineData("Commander {commander-last}, hold.", "Commander Orrin, hold.", "Commander, hold.")]
    [InlineData("{commander-first} {commander-last} again.", "Vex Orrin again.", "Commander again.")]
    [InlineData("It is {commander}'s ship.", "It is Vex Orrin's ship.", "It is Commander's ship.")]
    public void APlaceholderIsTheNameOnThePanelAndCommanderInTheVoice(string written, string shown, string said)
    {
        Assert.Equal(shown, CommanderPlaceholders.Shown(written, Name));
        Assert.Equal(said, CommanderPlaceholders.Said(written));
    }

    [Theory]
    [InlineData("{commander}")]
    [InlineData("{commander-first}")]
    [InlineData("{commander-last}")]
    public void ANameOfOneWordIsShownWholeByEveryPlaceholder(string placeholder) =>
        Assert.Equal("Hi, Vex.", CommanderPlaceholders.Shown($"Hi, {placeholder}.", "VEX"));

    [Fact]
    public void ANameWithSmallLettersIsShownAsTheJournalHasIt() =>
        Assert.Equal("Hi, vex McOrrin.", CommanderPlaceholders.Shown("Hi, {commander}.", "vex McOrrin"));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void WithNoNameThePanelShowsCommander(string? name)
    {
        Assert.Equal("Welcome back, Commander.", CommanderPlaceholders.Shown("Welcome back, {commander-last}.", name));
        Assert.Equal("Commander, hold.", CommanderPlaceholders.Shown("Commander {commander-last}, hold.", name));
    }

    private static WrittenStory Built(string document)
    {
        var read = StoryDocument.Parse(document);

        Assert.Empty(read.Faults);

        return read.Story;
    }

    private static readonly string Named = WrittenStories.With("core: C1 starts", "core: Welcome back, {commander-last}.");

    [Fact]
    public void TheLineIsRecordedWithCommanderAndKeepsItsPlaceholders()
    {
        var story = Built(Named);
        var line = story.Chapters[0].OpeningLines[2];
        var plain = Built(WrittenStories.With("core: C1 starts", "core: Welcome back, Commander.")).Chapters[0].OpeningLines[2];

        Assert.Equal(("Welcome back, Commander.", "Welcome back, {commander-last}.", "Welcome back, Commander."), (line.Text, line.WithName, line.Words));
        Assert.Equal(plain.Id, line.Id);
        Assert.Contains("\"words\": \"Welcome back, Commander.\"", StoryDocument.LinesJson(story), StringComparison.Ordinal);
        Assert.DoesNotContain("{commander", StoryDocument.LinesJson(story), StringComparison.Ordinal);
    }

    [Fact]
    public void SayStillDecidesWhatTheVoiceReads()
    {
        var line = Built(WrittenStories.With("core: C1 starts", "narrator: {commander} docked.\nsay: The Commander docked.")).Chapters[0].OpeningLines[2];

        Assert.Equal(("Commander docked.", "{commander} docked.", "The Commander docked."), (line.Text, line.WithName, line.Words));
    }

    [Fact]
    public void AnOlderD47ReadsTheLineWithCommanderInIt()
    {
        using var json = JsonDocument.Parse(StoryDocument.StoryJson(Built(Named)));
        var line = json.RootElement.GetProperty("chapters")[0].GetProperty("openingLines")[2];

        Assert.Equal("Welcome back, Commander.", line.GetProperty("text").GetString());
        Assert.Equal("Welcome back, {commander-last}.", line.GetProperty("withName").GetString());
        Assert.Equal("Welcome back, {commander-last}.", WrittenStory.Read(json.RootElement.GetRawText())!.Chapters[0].OpeningLines[2].WithName);
    }

    [Fact]
    public void AStoryWithNoPlaceholderHasNoWithName()
    {
        var story = Built(WrittenStories.Document);

        Assert.DoesNotContain("withName", StoryDocument.StoryJson(story), StringComparison.Ordinal);
        Assert.DoesNotContain("withName", StoryDocument.Parse(WrittenStories.Document).ToReportJson(), StringComparison.Ordinal);
    }

    [Fact]
    public void TheReportGivesTheLineWithItsPlaceholders()
    {
        using var report = JsonDocument.Parse(StoryDocument.Parse(Named).ToReportJson());
        var line = report.RootElement.GetProperty("chapters")[0].GetProperty("lines")[2];

        Assert.Equal(("Welcome back, Commander.", "Welcome back, {commander-last}."), (line.GetProperty("text").GetString(), line.GetProperty("withName").GetString()));
    }

    [Theory]
    [InlineData("core: Hi, {commander} {x}.")]
    [InlineData("core: Hi, {Commander}.")]
    [InlineData("core: Hi, {commander-middle}.")]
    [InlineData("core: Hi, {commander.")]
    public void AnyOtherBraceInALineIsAFaultThatNamesThePlaceholders(string line)
    {
        var document = WrittenStories.With("core: C1 starts", line);
        var fault = Assert.Single(StoryDocument.Parse(document).Faults);

        Assert.Contains("cannot have { or }", fault.Text, StringComparison.Ordinal);
        Assert.Contains("{commander}, {commander-first} and {commander-last}", fault.Text, StringComparison.Ordinal);
        Assert.Equal(WrittenStories.LineOf(document, line), fault.Line);
    }

    [Fact]
    public void APlaceholderInSayIsAFault()
    {
        var document = WrittenStories.With("core: C1 starts", "core: Hi, {commander}.\nsay: Hi, {commander}.");
        var fault = Assert.Single(StoryDocument.Parse(document).Faults);

        Assert.Contains("\"say:\" cannot have { or }", fault.Text, StringComparison.Ordinal);
        Assert.Contains("{commander}, {commander-first} and {commander-last}", fault.Text, StringComparison.Ordinal);
        Assert.Equal(WrittenStories.LineOf(document, "say: Hi, {commander}."), fault.Line);
    }

    private static async Task<WrittenStoryWorld> PlayingAsync(string name = Name)
    {
        var world = new WrittenStoryWorld(Named);
        LoadGame(world, name);
        Assert.Null(await world.PickAsync());
        return world;
    }

    private static void LoadGame(WrittenStoryWorld world, string name) =>
        world.State.Apply(AdventureFixtures.Event(
            $$"""{ "timestamp":"{{AdventureFixtures.Stamp(world.Now)}}", "event":"LoadGame", "FID":"F1", "Commander":"{{name}}", "Odyssey":true, "Ship":"sidewinder", "ShipID":1, "Credits":1000 }"""));

    [Fact]
    public async Task TheLineIsShownWithTheNameAndPlaysTheRecordingOfCommander()
    {
        var world = await PlayingAsync();
        var voice = world.Director.LineVoice(WrittenStoryWorld.Commander, world.Chapter.Adventure, -1, 2)!;

        Assert.Equal("Welcome back, Orrin.", voice.Shown);
        Assert.Equal("Welcome back, Commander.", world.Chapter.Adventure.OpeningLines[2].Text);
        Assert.Equal(new StoryRecording(world.Written.Id, world.Written.Chapters[0].OpeningLines[2].Id), voice.Recording);
    }

    [Fact]
    public async Task TheLineKeepsItsRecordingAndNameAfterARestart()
    {
        var world = await PlayingAsync();
        await world.TickAsync();

        var reopened = new WrittenStoryWorld(reopening: world);
        LoadGame(reopened, Name);
        var voice = reopened.Director.LineVoice(WrittenStoryWorld.Commander, reopened.Chapter.Adventure, -1, 2)!;

        Assert.Equal("Welcome back, Orrin.", voice.Shown);
        Assert.Equal(world.Written.Chapters[0].OpeningLines[2].Id, voice.Recording!.Line);
    }

    [Fact]
    public async Task ALineWithNoPlaceholderIsShownAsItsText()
    {
        var world = await PlayingAsync();

        Assert.Null(world.Director.LineVoice(WrittenStoryWorld.Commander, world.Chapter.Adventure, -1, 0)!.Shown);
    }

    [Fact]
    public async Task AnotherCommandersNameIsNotShown()
    {
        var world = await PlayingAsync();

        Assert.Null(world.Director.LineVoice("F2", world.Chapter.Adventure, -1, 2)?.Shown);
    }

    [Fact]
    public async Task AModelIsToldCommanderAndNotTheName()
    {
        var world = await PlayingAsync();
        await world.TickAsync();

        var context = AdventureContext.Describe(
            world.Book.Audible(WrittenStoryWorld.Commander, world.Now), _ => null, world.Now, world.Director.Played(WrittenStoryWorld.Commander));
        var known = string.Join('\n', world.Director.KnownTo(WrittenStoryWorld.Commander, "pat")!);

        Assert.Contains("Welcome back, Commander.", context, StringComparison.Ordinal);
        Assert.DoesNotContain("Orrin", context, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Welcome back, Commander.", known, StringComparison.Ordinal);
        Assert.DoesNotContain("Orrin", known, StringComparison.OrdinalIgnoreCase);
    }
}
