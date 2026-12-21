using D47.Core.Adventures;
using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Configuration;
using D47.Core.Stories;
using D47.TestSupport;
using Xunit;

namespace D47.Core.Tests.Stories;

/// <summary>An objective that is done when a d47 setting has the value its author names, whoever set it (#2977).</summary>
public sealed class AStoryCanWaitForASettingTests
{
    private const string Commander = WrittenStoryWorld.Commander;

    private const string Home = CalloutCapability.HomeSystemKey;

    private const string HomeIsTionisla = "do: setting\nkey: callouts.homeSystem\nvalue: Tionisla\ntask: set Tionisla as your home system";

    private readonly TestSurface _surface = TestSurface.For(new MemoryInstall());

    public AStoryCanWaitForASettingTests() => Settings.UseCommander(Commander);

    private SettingsService Settings => _surface.Settings;

    private static string Asking(string objective) => WrittenStories.With("do: bounty\ncount: 3", objective);

    private WrittenStoryWorld World(string objective = HomeIsTionisla)
    {
        var world = new WrittenStoryWorld(Asking(objective));

        world.Director.HasSetting = Settings.Has;
        return world;
    }

    private void Set(string? value, string key = Home) => Assert.True(Settings.Apply(key, value, SettingsCaller.Panel).Ok);

    private static async Task TicksAsync(WrittenStoryWorld world, int count = 4)
    {
        for (var tick = 0; tick < count; tick++)
        {
            await world.TickAsync();
        }
    }

    /// <summary>The story picked and its first objective, which waits on the setting, told.</summary>
    private async Task<WrittenStoryWorld> Waiting(string objective = HomeIsTionisla)
    {
        var world = World(objective);

        Assert.Null(await world.PickAsync());
        await TicksAsync(world);
        Assert.Equal(0, world.Chapter.Current);

        return world;
    }

    [Fact]
    public async Task TheObjectiveIsDoneWhenTheCommanderSetsIt()
    {
        var world = await Waiting();

        Assert.Equal("set Tionisla as your home system", world.Chapter.NextTrigger());

        Set("Sol");
        await TicksAsync(world);
        Assert.Equal(0, world.Chapter.Current);

        Set("tionisla");
        await TicksAsync(world);
        Assert.Equal(1, world.Chapter.Current);
        Assert.Equal(AdventureFold.SettingSource, Assert.Single(world.Chapter.FiredBy));
        Assert.Contains("O1 ends", world.Said);
    }

    [Fact]
    public async Task TheObjectiveIsDoneWhenTheModelSetsIt()
    {
        var world = await Waiting();

        var result = await _surface.Registry.InvokeAsync(
            "set_setting", ToolArguments.FromJson($$"""{"key":"{{Home}}","value":"Tionisla"}"""), caller: ToolCaller.Model, cancellationToken: TestContext.Current.CancellationToken);

        Assert.False(result.IsError);
        await TicksAsync(world);
        Assert.Equal(1, world.Chapter.Current);
    }

    [Fact]
    public async Task ASettingThatHasTheValueAlreadyFinishesItAfterItsOpeningLines()
    {
        Set("Tionisla");

        var untold = World();
        untold.Records = false;
        Assert.Null(await untold.PickAsync());
        await TicksAsync(untold);
        Assert.Equal(0, untold.Chapter.Current);

        var world = World();
        Assert.Null(await world.PickAsync());
        await TicksAsync(world);

        Assert.Equal(1, world.Chapter.Current);
        Assert.Equal(["story starts", "B1 starts", "C1 starts", "O1 starts", "O1 ends", "O2 starts"], world.Said);
    }

    [Theory]
    [InlineData("on")]
    [InlineData("TRUE")]
    public async Task OnMatchesAToggleThatIsOn(string value)
    {
        Set("off", "callouts.arrival");
        var world = await Waiting($"do: setting\nkey: Callouts.Arrival\nvalue: {value}\ntask: turn Arrivals on");

        Set("on", "callouts.arrival");
        await TicksAsync(world);
        Assert.Equal(1, world.Chapter.Current);
    }

    [Fact]
    public async Task WithNoValueAnyValueButTheDefaultDoes()
    {
        var world = await Waiting("do: setting\nkey: callouts.homeSystem\ntask: set a home system");

        Set("Sol");
        await TicksAsync(world);
        Assert.Equal(1, world.Chapter.Current);
    }

    [Fact]
    public async Task AChangeMadeOnAnotherCommanderDoesNotCount()
    {
        var world = await Waiting();

        Settings.UseCommander("F2");
        Set("Tionisla");
        await TicksAsync(world);
        Settings.UseCommander(Commander);
        await TicksAsync(world);

        Assert.Equal(0, world.Chapter.Current);
    }

    [Fact]
    public async Task ASwitchedOffStoryDoesNotMoveOnUntilItIsOnAgain()
    {
        var world = await Waiting();

        Assert.Null(world.Director.SetOn(Commander, false, world.Now));
        Set("Tionisla");
        await TicksAsync(world);
        Assert.Equal(0, world.Chapter.Current);

        Assert.Null(world.Director.SetOn(Commander, true, world.Now));
        await TicksAsync(world);
        Assert.Equal(1, world.Chapter.Current);
    }

    [Fact]
    public async Task AFinishedObjectiveStaysFinishedAfterARestart()
    {
        var world = await Waiting();
        Set("Tionisla");
        await TicksAsync(world);
        Set(null);

        var reopened = new WrittenStoryWorld(reopening: world);

        Assert.Equal(1, reopened.Chapter.Current);
        Assert.Equal(AdventureFold.SettingSource, Assert.Single(reopened.Chapter.FiredBy));
    }

    [Fact]
    public async Task NothingIsDoneWhileTheJournalWalkIsOwed()
    {
        var world = await Waiting();

        world.Book.WalkAgain();
        Set("Tionisla");
        await TicksAsync(world);
        Assert.Equal(0, world.Chapter.Current);

        world.Book.Adopt(world.Book.StartWalk(world.Folder, null)!.Run());
        await TicksAsync(world);
        Assert.Equal(1, world.Chapter.Current);
    }

    [Fact]
    public async Task TheCommanderCanMarkItDone()
    {
        var world = await Waiting();

        await world.MarkDoneAsync();

        Assert.Equal(1, world.Chapter.Current);
        Assert.Equal(AdventureFold.CommanderSource, Assert.Single(world.Chapter.FiredBy));
    }

    [Fact]
    public void AStoredKeyAndAReadOnlyRowHaveNoValue()
    {
        Assert.False(Settings.Has(Commander, "llm.anthropic.apiKey", null));
        Assert.False(Settings.Has(Commander, "about.version", TestSurface.Version));
        Assert.False(Settings.Has(Commander, "no.such.setting", "on"));
    }

    [Theory]
    [InlineData("do: setting\nkey: no.such\ntask: t", "names the setting \"no.such\", which d47 does not have")]
    [InlineData("do: setting\nkey: llm.anthropic.apiKey\ntask: t", "a stored key")]
    [InlineData("do: setting\nkey: about.changelog\ntask: t", "a button or something d47 reports")]
    [InlineData("do: setting\nkey: callouts.arrival\nvalue: loud\ntask: t", "it takes on or off")]
    [InlineData("do: setting\nkey: callouts.tradingModeMinHold\nvalue: 200\ntask: t", "it takes a number from 1 to 50")]
    [InlineData("do: setting\nkey: callouts.biologyThreshold\nvalue: lots\ntask: t", "it takes a number of 0 or more")]
    [InlineData("do: setting\nkey: ui.tabs\nvalue: right\ntask: t", "it takes top, left")]
    [InlineData("do: setting\nvalue: on\ntask: t", "gives no key to name it")]
    [InlineData("do: setting\nkey: callouts.homeSystem", "gives no task to describe it")]
    public void TheCheckReportsASettingAStoryCannotWaitFor(string objective, string words)
    {
        var document = Asking(objective);
        var fault = Assert.Single(StoryDocument.Parse(document).Faults);

        Assert.StartsWith("The objective ", fault.Text, StringComparison.Ordinal);
        Assert.Contains(words, fault.Text, StringComparison.Ordinal);
        Assert.Equal(WrittenStories.LineOf(document, "do: setting"), fault.Line);
    }

    [Theory]
    [InlineData("callouts.arrival", "Off")]
    [InlineData("persona.id", "Covas")]
    [InlineData("speech.voice", "a voice on one PC")]
    [InlineData("CALLOUTS.HOMESYSTEM", "Tionisla")]
    public void TheCheckAcceptsAValueTheSettingTakes(string key, string value) =>
        Assert.Empty(StoryDocument.Parse(Asking($"do: setting\nkey: {key}\nvalue: {value}\ntask: t")).Faults);
}
