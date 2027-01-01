using D47.Core.Actions;
using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Conversation;
using D47.Core.Input;
using D47.Core.Journal;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Input;

public class HardpointsInANoFireZoneAreAskedForTwiceTests
{
    private const string Entered = "\"event\":\"ReceiveText\",\"Channel\":\"npc\",\"Message\":\"$STATION_NoFireZone_entered;\"";
    private const string EnteredDeployed = "\"event\":\"ReceiveText\",\"Channel\":\"npc\",\"Message\":\"$STATION_NoFireZone_entered_deployed;\"";
    private const string Exited = "\"event\":\"ReceiveText\",\"Channel\":\"npc\",\"Message\":\"$STATION_NoFireZone_exited;\"";

    private readonly CommanderGameState _state = new(new CommanderIdentity("F1", "Tester"));
    private readonly RecordingGameInput _input = new();
    private readonly ManualTime _time = new();
    private readonly CapabilityRegistry _registry;
    private readonly KeywordRouter _router;
    private StatusFlags _flags = StatusFlags.InMainShip;

    public HardpointsInANoFireZoneAreAskedForTwiceTests()
    {
        var binds = new EliteBinds
        {
            PresetName = "Test",
            SourceFile = "Test.binds",
            Bindings = [new EliteBinding("DeployHardpointToggle", "Primary", "Keyboard", "Key_U")],
        };

        var surface = new ActionSurface
        {
            Binds = () => binds,
            Status = () => new GameStatus { Flags = _flags, ReadAt = DateTimeOffset.UnixEpoch },
            Input = _input,
            Enabled = () => true,
            NoFireZone = new NoFireZoneWarning { InZone = () => _state.NoFireZone.Inside, Time = _time },
        };

        _registry = CapabilityRegistry.Build(ActionCapabilities.All(surface));
        _router = new KeywordRouter(_registry);
    }

    private int Presses => _input.Steps.Count(step => step.Kind == InputStepKind.KeyDown);

    private void Fold(params string[] bodies)
    {
        foreach (var body in bodies)
        {
            Assert.True(JournalEvent.TryParse("{\"timestamp\":\"2026-12-20T10:00:00Z\"," + body + "}", NullLogger.Instance, out var parsed));
            _state.Apply(parsed!);
        }
    }

    private static string At(string kind, string stationType) =>
        "\"event\":\"" + kind + "\",\"StationName\":\"Test Port\",\"StationType\":\"" + stationType + "\"";

    private async Task<ToolResult> Say(string phrase)
    {
        var match = _router.MatchToolCommand(phrase);
        Assert.NotNull(match);

        return await _registry.InvokeAsync(match.ToolName, match.Arguments, TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData(Entered)]
    [InlineData(EnteredDeployed)]
    public void AnEnteredNoticeSetsTheZoneAndAnExitedOneClearsIt(string entered)
    {
        Assert.False(_state.NoFireZone.Inside);

        Fold(entered);
        Assert.True(_state.NoFireZone.Inside);

        Fold(Exited);
        Assert.False(_state.NoFireZone.Inside);
    }

    [Theory]
    [InlineData("Coriolis")]
    [InlineData("Outpost")]
    [InlineData("CraterPort")]
    [InlineData("SurfaceStation")]
    [InlineData("FleetCarrier")]
    public void UndockingLeavesTheShipInsideTheZone(string stationType)
    {
        Fold(At("Docked", stationType), At("Undocked", stationType));
        Assert.True(_state.NoFireZone.Inside);

        Fold(Exited);
        Assert.False(_state.NoFireZone.Inside);
    }

    [Theory]
    [InlineData("OnFootSettlement")]
    [InlineData("PlanetaryConstructionDepot")]
    [InlineData("SpaceConstructionDepot")]
    public void DockingWhereThereIsNoZoneDoesNotSetIt(string stationType)
    {
        Fold(At("Docked", stationType));

        Assert.False(_state.NoFireZone.Inside);
    }

    [Fact]
    public void ASessionThatStartsDockedStartsInTheZone()
    {
        Fold("\"event\":\"LoadGame\"", At("Location", "Orbis") + ",\"Docked\":true");

        Assert.True(_state.NoFireZone.Inside);
    }

    [Theory]
    [InlineData("FSDJump")]
    [InlineData("SupercruiseEntry")]
    [InlineData("Died")]
    [InlineData("LoadGame")]
    public void AJumpSupercruiseDyingAndANewSessionClearTheZone(string kind)
    {
        Fold(Entered, "\"event\":\"" + kind + "\"");

        Assert.False(_state.NoFireZone.Inside);
    }

    [Fact]
    public void AnotherPlayerTypingTheNoticeChangesNothing()
    {
        Fold(Entered.Replace("npc", "local", StringComparison.Ordinal));

        Assert.False(_state.NoFireZone.Inside);
    }

    [Fact]
    public async Task TheFirstRequestInTheZoneIsNotPressedAndTheRepeatIs()
    {
        Fold(Entered);

        var first = await Say("hardpoints out");

        Assert.Equal("We are in the no-fire zone. Say it again and I'll deploy them.", first.Spoken);
        Assert.True(first.Relayed);
        Assert.Equal(0, Presses);

        _time.Advance(TimeSpan.FromSeconds(15));
        await Say("deploy hardpoints");
        Assert.Equal(1, Presses);

        Assert.Equal(NoFireZoneWarning.Line, (await Say("hardpoints out")).Spoken);
        Assert.Equal(1, Presses);
    }

    [Fact]
    public async Task ARepeatAfterFifteenSecondsIsAskedForAgain()
    {
        Fold(Entered);
        await Say("hardpoints out");

        _time.Advance(TimeSpan.FromSeconds(16));

        Assert.Equal(NoFireZoneWarning.Line, (await Say("hardpoints out")).Spoken);
        Assert.Equal(0, Presses);
    }

    [Fact]
    public async Task AToggleIsAskedAboutOnlyWhenItWouldDeploy()
    {
        Fold(Entered);

        Assert.Equal(NoFireZoneWarning.Line, (await Say("toggle hardpoints")).Spoken);
        Assert.Equal(0, Presses);

        _flags |= StatusFlags.HardpointsDeployed;
        _time.Advance(TimeSpan.FromMinutes(1));
        await Say("toggle hardpoints");
        Assert.Equal(1, Presses);
    }

    [Fact]
    public async Task PuttingThemAwayIsNeverQuestioned()
    {
        Fold(Entered);
        _flags |= StatusFlags.HardpointsDeployed;

        await Say("hardpoints in");

        Assert.Equal(1, Presses);
    }

    [Fact]
    public async Task OutsideTheZoneTheFirstRequestIsPressed()
    {
        await Say("hardpoints out");

        Assert.Equal(1, Presses);
    }
}
