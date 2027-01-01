using D47.Core.Storage;
using D47.Core.Actions;
using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Conversation;
using D47.Core.Input;
using D47.Core.Journal;
using D47.Core.Knowledge;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Input;

/// <summary>Named sequences the Commander authored.</summary>
[Trait("Category", "Integration")]
public class MacroTests
{
    private readonly MemoryFileSystem _files = new();

    private readonly string _root = Path.Combine(
        MemoryInstall.FakeRoot, "d47-macro-tests", Guid.NewGuid().ToString("N"));

    private string File => Path.Combine(_root, "macros.json");

    private MacroStore Store() => new(File, _files, NullLogger<MacroStore>.Instance);

    private void Write(string json) => _files.WriteText(File, json);

    private static EliteBinds Binds(params (string Action, string Key)[] entries) => new()
    {
        PresetName = "Test",
        SourceFile = "Test.binds",
        Bindings = [.. entries.Select(e => new EliteBinding(e.Action, "Primary", "Keyboard", e.Key))],
    };

    private static ActionSurface Actions(EliteBinds binds, RecordingGameInput input, StatusFlags flags = StatusFlags.None) => new()
    {
        Binds = () => binds,
        Status = () => new GameStatus { Flags = StatusFlags.InMainShip | flags, ReadAt = DateTimeOffset.UnixEpoch },
        Input = input,
        Enabled = () => true,
    };

    [Fact]
    public void AGoodMacroLoads()
    {
        Write("""
        { "macros": [
          { "name": "docking prep",
            "steps": [
              { "action": "landing_gear", "state": "on", "pauseMs": 200 },
              { "action": "lights", "state": "on" }
            ] } ] }
        """);

        var store = Store();
        Assert.True(store.Poll([]));

        var macro = Assert.Single(store.Macros);
        Assert.Equal("docking prep", macro.Name);
        Assert.Equal(2, macro.Steps.Count);
        Assert.Empty(store.Problems);
    }

    [Fact]
    public void AnUnknownActionIsRefusedByName()
    {
        Write("""
        { "macros": [ { "name": "bad", "steps": [ { "action": "self_destruct" } ] } ] }
        """);

        var store = Store();
        store.Poll([]);

        Assert.Empty(store.Macros);
        Assert.Contains("self_destruct", Assert.Single(store.Problems).Reason, StringComparison.Ordinal);
    }

    [Fact]
    public void AMacroCannotFireWeapons()
    {
        // The catalogue carries the fire groups for the arrival honk.
        Write("""
        { "macros": [ { "name": "shoot", "steps": [ { "action": "primary_fire" } ] } ] }
        """);

        var store = Store();
        store.Poll([]);

        Assert.Empty(store.Macros);
        Assert.Contains("weapons", Assert.Single(store.Problems).Reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void AMacroCannotTakeAPhraseThatAlreadyMeansSomething()
    {
        // Otherwise the Commander has two things answering to "gear down" and no way to tell which one ran.
        Write("""
        { "macros": [ { "name": "gear down", "steps": [ { "action": "lights" } ] } ] }
        """);

        var store = Store();
        store.Poll(["gear down"]);

        Assert.Empty(store.Macros);
        Assert.Contains("already a command", Assert.Single(store.Problems).Reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void AMacroCannotTakeAPhraseADynamicCommandAlreadyClaims()
    {
        // PhrasesAlreadyTaken must include the phrases claimed by dynamic commands, like the Community Goal search's "cg search".
        Write("""
        { "macros": [ { "name": "cg search", "steps": [ { "action": "lights" } ] } ] }
        """);

        var search = new CommunityGoalSearch();
        var reserved = search.Phrases().Select(phrase => phrase.Phrase).ToArray();

        var store = Store();
        store.Poll(reserved);

        Assert.Empty(store.Macros);
        Assert.Contains("already a command", Assert.Single(store.Problems).Reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void OneBadMacroDoesNotCostTheCommanderTheirGoodOnes()
    {
        Write("""
        { "macros": [
          { "name": "good", "steps": [ { "action": "lights" } ] },
          { "name": "bad", "steps": [ { "action": "nope" } ] } ] }
        """);

        var store = Store();
        store.Poll([]);

        Assert.Single(store.Macros);
        Assert.Single(store.Problems);
    }

    [Fact]
    public void AnUnreadableFileIsOneNamedProblemRatherThanAThrow()
    {
        Write("{ this is not json");

        var store = Store();
        store.Poll([]);

        Assert.Empty(store.Macros);
        Assert.Single(store.Problems);
    }

    [Fact]
    public void AMissingFileIsNormalRatherThanAProblem()
    {
        var store = Store();
        store.Poll([]);

        Assert.Empty(store.Macros);
        Assert.Empty(store.Problems);
    }

    [Fact]
    public void AnAbsurdPauseIsRefused()
    {
        // A macro is held input, and an extra zero would leave d47 driving the ship for hours.
        Write("""
        { "macros": [ { "name": "slow", "steps": [ { "action": "lights", "pauseMs": 3600000 } ] } ] }
        """);

        var store = Store();
        store.Poll([]);

        Assert.Empty(store.Macros);
    }

    [Fact]
    public void SavingAndReloadingRoundTrips()
    {
        var store = Store();
        store.Save([new Macro { Name = "combat", Steps = [new MacroStep("hardpoints", DesiredState.On)] }]);
        store.Poll([]);

        Assert.Equal("combat", Assert.Single(store.Macros).Name);
    }

    [Fact]
    public async Task AMacroPutsTheHardpointsOutInsideANoFireZone()
    {
        var store = Store();
        store.Save([new Macro { Name = "combat", Steps = [new MacroStep("hardpoints", DesiredState.On)] }]);
        store.Poll([]);

        var input = new RecordingGameInput();
        var surface = Actions(Binds(("DeployHardpointToggle", "Key_U")), input) with
        {
            NoFireZone = new NoFireZoneWarning { InZone = () => true },
        };

        await CapabilityRegistry.Build([MacroCapability.Create(store, surface)]).InvokeAsync(
            "run_macro",
            new ToolArguments(new Dictionary<string, string> { ["name"] = "combat" }),
            TestContext.Current.CancellationToken);

        Assert.Single(input.Steps, step => step.Kind == InputStepKind.KeyDown);
    }

    [Fact]
    public async Task RunningAMacroPressesEveryStepInOrder()
    {
        Write("""
        { "macros": [ { "name": "prep", "steps": [
            { "action": "landing_gear", "state": "on", "pauseMs": 0 },
            { "action": "lights", "state": "on", "pauseMs": 0 } ] } ] }
        """);

        var store = Store();
        store.Poll([]);

        var input = new RecordingGameInput();
        var registry = CapabilityRegistry.Build([
            MacroCapability.Create(store, Actions(
                Binds(("LandingGearToggle", "Key_L"), ("ShipSpotLightToggle", "Key_Insert")), input))]);

        var result = await registry.InvokeAsync(
            "run_macro",
            new ToolArguments(new Dictionary<string, string> { ["name"] = "prep" }),
            TestContext.Current.CancellationToken);

        Assert.False(result.IsError);

        var pressed = input.Steps.Where(s => s.Kind == InputStepKind.KeyDown).Select(s => s.Code).ToArray();
        Assert.Equal([0x4Cu, 0x2Du], pressed);
    }

    [Fact]
    public async Task AnUnreachableStepStopsTheWholeMacroBeforeAnythingIsPressed()
    {
        // A macro that pressed three keys and then found the fourth unreachable would leave the ship
        // half-configured in a state the Commander did not ask for.
        Write("""
        { "macros": [ { "name": "prep", "steps": [
            { "action": "landing_gear" }, { "action": "hardpoints" } ] } ] }
        """);

        var store = Store();
        store.Poll([]);

        var input = new RecordingGameInput();
        var registry = CapabilityRegistry.Build([
            MacroCapability.Create(store, Actions(Binds(("LandingGearToggle", "Key_L")), input))]);

        var result = await registry.InvokeAsync(
            "run_macro",
            new ToolArguments(new Dictionary<string, string> { ["name"] = "prep" }),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsError);
        Assert.Empty(input.Steps);
    }

    [Fact]
    public async Task AStepAlreadyInTheAskedForStateIsSkipped()
    {
        Write("""
        { "macros": [ { "name": "prep", "steps": [ { "action": "landing_gear", "state": "on" } ] } ] }
        """);

        var store = Store();
        store.Poll([]);

        var input = new RecordingGameInput();
        var registry = CapabilityRegistry.Build([
            MacroCapability.Create(store, Actions(
                Binds(("LandingGearToggle", "Key_L")), input, StatusFlags.LandingGearDown))]);

        var result = await registry.InvokeAsync(
            "run_macro",
            new ToolArguments(new Dictionary<string, string> { ["name"] = "prep" }),
            TestContext.Current.CancellationToken);

        Assert.False(result.IsError);
        Assert.Empty(input.Steps);
    }

    [Fact]
    public void AMacroNameIsSayableWithoutAModel()
    {
        Write("""
        { "macros": [ { "name": "docking prep", "steps": [ { "action": "lights" } ] } ] }
        """);

        var store = Store();
        store.Poll([]);

        var registry = CapabilityRegistry.Build([
            MacroCapability.Create(store, ActionSurface.Inert)]);

        var router = new KeywordRouter(registry, () => MacroCapability.Phrases(store));

        foreach (var utterance in new[] { "docking prep", "run docking prep" })
        {
            var match = router.MatchToolCommand(utterance);

            Assert.NotNull(match);
            Assert.Equal("run_macro", match.ToolName);
            Assert.Equal("docking prep", match.Arguments.Values["name"]);
        }
    }

    [Fact]
    public void AMacroAddedAfterStartupIsSayableWithoutARestart()
    {
        // The reason the router takes these from a function: descriptors are registered once and never
        // mutated, and the Commander authors these at runtime.
        var store = Store();
        store.Poll([]);

        var registry = CapabilityRegistry.Build([MacroCapability.Create(store, ActionSurface.Inert)]);
        var router = new KeywordRouter(registry, () => MacroCapability.Phrases(store));

        Assert.Null(router.MatchToolCommand("docking prep"));

        Write("""
        { "macros": [ { "name": "docking prep", "steps": [ { "action": "lights" } ] } ] }
        """);
        store.Poll([]);

        Assert.NotNull(router.MatchToolCommand("docking prep"));
    }

    [Fact]
    public void TheSchemaDoesNotMoveWhenTheCommanderAddsAMacro()
    {
        // Macro names change whenever the file is edited.
        var store = Store();
        store.Poll([]);
        var before = CapabilityRegistry.Build([MacroCapability.Create(store, ActionSurface.Inert)]);

        Write("""
        { "macros": [ { "name": "docking prep", "steps": [ { "action": "lights" } ] } ] }
        """);
        store.Poll([]);
        var after = CapabilityRegistry.Build([MacroCapability.Create(store, ActionSurface.Inert)]);

        Assert.Equal(before.All[0].ToolSchemas, after.All[0].ToolSchemas);
    }

    private static readonly KeyChord Paste = new("Key_V", ChordModifiers.Ctrl);

    private MacroStore ChordStore()
    {
        var store = Store();
        store.Save([
            new Macro { Name = "paste it", Steps = [new MacroStep("lights", DesiredState.On, 0), new MacroStep(Chord: Paste, PauseMs: 100), new MacroStep("lights", DesiredState.On, 0)] },
            new Macro { Name = "plain", Steps = [new MacroStep("lights", DesiredState.On, 0)] },
        ]);
        store.Poll([]);
        return store;
    }

    private static ToolArguments Named(string name) => new(new Dictionary<string, string> { ["name"] = name });

    [Fact]
    public void AStepWithAnActionAndAChordIsRefused()
    {
        var macro = new Macro { Name = "both", Steps = [new MacroStep("lights", Chord: Paste)] };

        Assert.Contains("both an action and a key chord", MacroValidation.Problem(macro, []), StringComparison.Ordinal);
    }

    [Fact]
    public void AStepWithARefusedChordIsRefused()
    {
        var macro = new Macro { Name = "close", Steps = [new MacroStep(Chord: new KeyChord("Key_F4", ChordModifiers.Alt))] };

        Assert.Contains("closes the window", MacroValidation.Problem(macro, []), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AMacroOfAnActionAChordAndAPauseSendsThemInOrder()
    {
        var store = ChordStore();
        var input = new RecordingGameInput();
        var registry = CapabilityRegistry.Build([
            MacroCapability.Create(store, Actions(Binds(("ShipSpotLightToggle", "Key_Insert")), input))]);

        var result = await registry.InvokeAsync(
            MacroCapability.KeyMacroTool, Named("paste it"), TestContext.Current.CancellationToken);

        Assert.False(result.IsError);

        var light = InputSequence.Tap(new EliteBinding("ShipSpotLightToggle", "Primary", "Keyboard", "Key_Insert"));
        InputStep[] expected = [.. light, .. Paste.Steps(), InputStep.Wait(TimeSpan.FromMilliseconds(100)), .. light];
        Assert.Equal(expected, input.Steps);
    }

    [Fact]
    public async Task RunMacroRefusesAChordMacroAndSendsNothing()
    {
        var store = ChordStore();
        var input = new RecordingGameInput();
        var registry = CapabilityRegistry.Build([
            MacroCapability.Create(store, Actions(Binds(("ShipSpotLightToggle", "Key_Insert")), input))]);

        var result = await registry.InvokeAsync(
            "run_macro", Named("paste it"), caller: ToolCaller.Model, cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(result.IsError);
        Assert.Contains("presses keys outside Elite's bindings, so the Commander runs it by saying its name", result.Content, StringComparison.Ordinal);
        Assert.Empty(input.Steps);
    }

    [Fact]
    public async Task OnlyTheCommanderRunsAKeyMacro()
    {
        var store = ChordStore();
        var input = new RecordingGameInput();
        var registry = CapabilityRegistry.Build([
            MacroCapability.Create(store, Actions(Binds(("ShipSpotLightToggle", "Key_Insert")), input))]);

        var refused = await registry.InvokeAsync(
            MacroCapability.KeyMacroTool, Named("paste it"), caller: ToolCaller.Model, cancellationToken: TestContext.Current.CancellationToken);

        Assert.True(refused.IsError);
        Assert.Empty(input.Steps);

        var ran = await registry.InvokeAsync(
            MacroCapability.KeyMacroTool, Named("paste it"), caller: ToolCaller.Commander, cancellationToken: TestContext.Current.CancellationToken);

        Assert.False(ran.IsError);
        Assert.NotEmpty(input.Steps);
    }

    [Fact]
    public void SayingAChordMacroReachesTheKeyMacroTool()
    {
        var store = ChordStore();
        var registry = CapabilityRegistry.Build([MacroCapability.Create(store, ActionSurface.Inert)]);
        var router = new KeywordRouter(registry, () => MacroCapability.Phrases(store));

        foreach (var utterance in new[] { "paste it", "run paste it" })
        {
            Assert.Equal(MacroCapability.KeyMacroTool, router.MatchToolCommand(utterance)?.ToolName);
        }

        Assert.Equal("run_macro", router.MatchToolCommand("plain")?.ToolName);
    }

    [Fact]
    public void TheLiveBlockLeavesChordMacrosOut()
    {
        var live = MacroCapability.Live(ChordStore());

        Assert.Contains("plain", live, StringComparison.Ordinal);
        Assert.DoesNotContain("paste it", live, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AChordStepSurvivesSavingAndTheListNamesIt()
    {
        var store = ChordStore();
        var registry = CapabilityRegistry.Build([MacroCapability.Create(store, ActionSurface.Inert)]);

        Assert.Equal(Paste, Assert.Single(store.Macros, macro => macro.Name == "paste it").Steps[1].Chord);

        var list = await registry.InvokeAsync("list_macros", ToolArguments.Empty, TestContext.Current.CancellationToken);

        Assert.Contains("paste it: lights on, Ctrl+V, lights on", list.Content, StringComparison.Ordinal);
    }
}
