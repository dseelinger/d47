using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Conversation;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Storage;
using D47.Core.Tests.Journal;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Knowledge;

public class AnExpeditionIsFlownByVoiceTests
{
    private static readonly DateTimeOffset At = new(2026, 12, 11, 9, 0, 0, TimeSpan.Zero);

    private readonly MemoryFileSystem _files = new();

    private readonly RecordingClipboard _clipboard = new();

    private string _frontierId = "F1";

    private CommanderGameState? _commander = JournalScript.State(
    [
        """{"timestamp":"2026-12-11T08:00:00Z","event":"Commander","FID":"F1","Name":"Jameson"}""",
        """{"timestamp":"2026-12-11T08:00:01Z","event":"Location","StarSystem":"Sol","SystemAddress":1,"StarPos":[0,0,0]}""",
    ]);

    private sealed class RecordingClipboard : IClipboard
    {
        public List<string> Texts { get; } = [];

        public Task<bool> SetTextAsync(string text, CancellationToken cancellationToken = default)
        {
            Texts.Add(text);

            return Task.FromResult(true);
        }
    }

    private ExpeditionBook Book() =>
        new("expeditions.json", _files, NullLogger<ExpeditionBook>.Instance, () => _frontierId);

    private CapabilityRegistry Registry(ExpeditionBook book, bool withNavigation = true) =>
        CapabilityRegistry.Build(
        [
            ExpeditionCapability.Create(
                book,
                () => _frontierId,
                () => _commander,
                () => At,
                navigation: withNavigation
                    ? new NavigationSurface
                    {
                        Clipboard = _clipboard,
                        Actions = ActionSurface.Inert,
                        AutoPlotEnabled = () => false,
                        WatchRoute = () => new FixedPlotWatch(null),
                        AwaitGalaxyMap = (_, _) => Task.FromResult<bool?>(null),
                    }
                    : null),
        ]);

    private static Task<ToolResult> RunAs(CapabilityRegistry registry, string tool, ToolCaller caller) =>
        registry.InvokeAsync(
            tool,
            new ToolArguments(new Dictionary<string, string>(StringComparer.Ordinal)),
            TestContext.Current.CancellationToken,
            caller: caller);

    private static Task<ToolResult> Run(CapabilityRegistry registry, string tool) =>
        RunAs(registry, tool, ToolCaller.Commander);

    private static ExpeditionStop Stop(string system, double? lightYearsOut = null) =>
        new(system) { Position = lightYearsOut is { } far ? new StarPosition(0, 0, far) : null };

    private Expedition Flight(ExpeditionBook book, params ExpeditionStop[] stops)
    {
        var expedition = book.Create("Run", At, "F1");

        foreach (var stop in stops)
        {
            book.AddStop(expedition.Id, stop, At, null, frontierId: "F1");
        }

        return book.Active("F1")!;
    }

    [Fact]
    public async Task StatusGivesTheNextStopAndTheDistanceLeftThroughEveryOpenStop()
    {
        var book = Book();
        var expedition = Flight(book, Stop("Alpha", 10), Stop("Beta", 30), Stop("Gamma", 60));
        book.SetSkipped(expedition.Id, 1, true, "F1");

        var result = await Run(Registry(book), ExpeditionCapability.GetTool);

        Assert.False(result.IsError);
        Assert.Equal(
            "\"Run\": 0 of 3 stops arrived, 1 skipped. Next is stop 1, Alpha, 10.0 light years away. "
            + "60.0 light years left through the open stops.",
            result.Content);
    }

    [Fact]
    public async Task StatusLeavesOutADistanceThatNeedsAMissingPosition()
    {
        var book = Book();
        Flight(book, Stop("Alpha", 10), Stop("Beta"), Stop("Gamma", 60));

        var result = await Run(Registry(book), ExpeditionCapability.GetTool);

        Assert.Equal(
            "\"Run\": 0 of 3 stops arrived. Next is stop 1, Alpha, 10.0 light years away.", result.Content);
        Assert.DoesNotContain("left", result.Content);
    }

    [Fact]
    public async Task StatusLeavesOutEveryDistanceWhenTheCommandersPositionIsUnknown()
    {
        var book = Book();
        Flight(book, Stop("Alpha", 10));
        _commander = JournalScript.State(
        [
            """{"timestamp":"2026-12-11T08:00:00Z","event":"Commander","FID":"F1","Name":"Jameson"}""",
        ]);

        var result = await Run(Registry(book), ExpeditionCapability.GetTool);

        Assert.Equal("\"Run\": 0 of 1 stops arrived. Next is stop 1, Alpha.", result.Content);
    }

    [Fact]
    public async Task StatusSaysTheExpeditionIsCompleteWhenNoStopIsOpen()
    {
        var book = Book();
        var expedition = Flight(book, Stop("Alpha", 10), Stop("Beta", 30));
        book.SetSkipped(expedition.Id, 0, true, "F1");
        book.SetSkipped(expedition.Id, 1, true, "F1");

        var result = await Run(Registry(book), ExpeditionCapability.GetTool);

        Assert.Equal("\"Run\": 0 of 2 stops arrived, 2 skipped. The expedition is complete.", result.Content);
    }

    [Fact]
    public async Task PlottingTheNextStopPlotsItAndSaysWhichStopItIs()
    {
        var book = Book();
        var expedition = Flight(book, Stop("Alpha", 10), Stop("Beta", 30), Stop("Gamma", 60));
        book.SetSkipped(expedition.Id, 0, true, "F1");

        var result = await Run(Registry(book), ExpeditionCapability.PlotNextTool);

        Assert.False(result.IsError);
        Assert.Equal(["Beta"], _clipboard.Texts);
        Assert.EndsWith(" Stop 2 of 3.", result.Content);
    }

    [Fact]
    public async Task PlottingWithNoStopLeftPlotsNothingAndSaysSo()
    {
        var book = Book();
        var expedition = Flight(book, Stop("Alpha", 10));
        book.SetSkipped(expedition.Id, 0, true, "F1");

        var result = await Run(Registry(book), ExpeditionCapability.PlotNextTool);

        Assert.Equal("No stop is left on \"Run\". There is nothing to plot.", result.Content);
        Assert.Empty(_clipboard.Texts);
    }

    [Fact]
    public async Task SkippingNamesTheStopSkippedAndTheNewNextStop()
    {
        var book = Book();
        Flight(book, Stop("Alpha", 10), Stop("Beta", 30));

        var result = await Run(Registry(book), ExpeditionCapability.SkipTool);

        Assert.Equal("Skipped stop 1, Alpha. The next stop is 2, Beta.", result.Content);
        Assert.True(book.Active("F1")!.Stops[0].Skipped);
    }

    [Fact]
    public async Task SkippingTheLastOpenStopSaysNoStopIsLeftAndAnotherSkipSaysSo()
    {
        var book = Book();
        Flight(book, Stop("Alpha", 10));
        var registry = Registry(book);

        var first = await Run(registry, ExpeditionCapability.SkipTool);
        var second = await Run(registry, ExpeditionCapability.SkipTool);

        Assert.Equal("Skipped stop 1, Alpha. No stop is left.", first.Content);
        Assert.Equal("No stop is left on \"Run\" to skip.", second.Content);
    }

    [Fact]
    public async Task RestoringOpensEverySkippedStopAndCountsThem()
    {
        var book = Book();
        var expedition = Flight(book, Stop("Alpha", 10), Stop("Beta", 30), Stop("Gamma", 60));
        book.SetSkipped(expedition.Id, 0, true, "F1");
        book.SetSkipped(expedition.Id, 2, true, "F1");
        var registry = Registry(book);

        var result = await Run(registry, ExpeditionCapability.RestoreTool);
        var again = await Run(registry, ExpeditionCapability.RestoreTool);

        Assert.Equal("Restored 2 skipped stops of \"Run\".", result.Content);
        Assert.All(book.Active("F1")!.Stops, stop => Assert.False(stop.Skipped));
        Assert.Equal("No stop of \"Run\" is skipped.", again.Content);
    }

    [Fact]
    public async Task RestartingClearsEveryArrivalAndSkip()
    {
        var book = Book();
        var expedition = Flight(book, new ExpeditionStop("Sol"), Stop("Alpha", 10), Stop("Beta", 30));
        book.SetSkipped(expedition.Id, 2, true, "F1");
        book.Activate(expedition.Id, At, _commander!.Location, "F1");
        Assert.NotNull(book.Active("F1")!.Stops[0].ArrivedAt);

        var result = await Run(Registry(book), ExpeditionCapability.RestartTool);

        Assert.False(result.IsError);
        Assert.Contains("Restarted \"Run\"", result.Content);
        Assert.All(book.Active("F1")!.Stops, stop => Assert.False(stop.Skipped));

        // Restarting where the Commander stands ticks the first stop again, as Restart documents.
        Assert.Equal(["Alpha", "Beta"], book.Active("F1")!.Stops.Where(stop => stop.IsOpen).Select(stop => stop.System));
    }

    [Fact]
    public async Task TheModelIsRefusedRestartingAndTheCommanderIsNot()
    {
        var book = Book();
        var expedition = Flight(book, Stop("Alpha", 10));
        book.SetSkipped(expedition.Id, 0, true, "F1");
        var registry = Registry(book);

        var refused = await RunAs(registry, ExpeditionCapability.RestartTool, ToolCaller.Model);

        Assert.True(refused.IsError);
        Assert.True(book.Active("F1")!.Stops[0].Skipped);

        var allowed = await RunAs(registry, ExpeditionCapability.RestartTool, ToolCaller.Commander);

        Assert.False(allowed.IsError);
        Assert.False(book.Active("F1")!.Stops[0].Skipped);
    }

    [Theory]
    [InlineData(ExpeditionCapability.GetTool)]
    [InlineData(ExpeditionCapability.SkipTool)]
    [InlineData(ExpeditionCapability.RestoreTool)]
    [InlineData(ExpeditionCapability.PlotNextTool)]
    public async Task TheModelMayCallEveryToolExceptRestart(string tool)
    {
        var book = Book();
        Flight(book, Stop("Alpha", 10));

        var result = await RunAs(Registry(book), tool, ToolCaller.Model);

        Assert.False(result.IsError);
    }

    [Theory]
    [InlineData(ExpeditionCapability.GetTool)]
    [InlineData(ExpeditionCapability.PlotNextTool)]
    [InlineData(ExpeditionCapability.SkipTool)]
    [InlineData(ExpeditionCapability.RestoreTool)]
    [InlineData(ExpeditionCapability.RestartTool)]
    public async Task WithNoActiveExpeditionEachToolRefusesInOneSentence(string tool)
    {
        var result = await Run(Registry(Book()), tool);

        Assert.True(result.IsError);
        Assert.Equal(ExpeditionCapability.NoneActive, result.Content);
    }

    [Theory]
    [InlineData(ExpeditionCapability.GetTool)]
    [InlineData(ExpeditionCapability.PlotNextTool)]
    [InlineData(ExpeditionCapability.SkipTool)]
    [InlineData(ExpeditionCapability.RestoreTool)]
    [InlineData(ExpeditionCapability.RestartTool)]
    public async Task WithNobodyFlyingEachToolRefusesInOneSentence(string tool)
    {
        _frontierId = string.Empty;

        var result = await Run(Registry(Book()), tool);

        Assert.True(result.IsError);
        Assert.Equal(ExpeditionCapability.NoCommander, result.Content);
    }

    [Fact]
    public void EachNewPhraseIsOnItsTool()
    {
        var phrases = Registry(Book()).All.SelectMany(capability => capability.Descriptor.Tools)
            .ToDictionary(tool => tool.Name, tool => tool.Commands.Select(command => command.Phrase).ToArray());

        Assert.Equal(
            ["expedition status", "how is my expedition going", "what is my next expedition stop"],
            phrases[ExpeditionCapability.GetTool]);
        Assert.Equal(["plot next expedition stop"], phrases[ExpeditionCapability.PlotNextTool]);
        Assert.Equal(["skip the next expedition stop"], phrases[ExpeditionCapability.SkipTool]);
        Assert.Equal(["restore skipped expedition stops"], phrases[ExpeditionCapability.RestoreTool]);
        Assert.Equal(["restart the expedition"], phrases[ExpeditionCapability.RestartTool]);
    }
}
