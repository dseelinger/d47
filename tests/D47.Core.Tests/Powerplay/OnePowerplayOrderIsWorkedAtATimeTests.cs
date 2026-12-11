using D47.Core.Campaigns;
using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Conversation;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Powerplay;
using D47.Core.Storage;
using D47.Core.Tests.Journal;
using D47.TestSupport;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Powerplay;

/// <summary>The Commander takes, advances and drops one Powerplay order; the choice outlasts a restart and ends with the cycle.</summary>
public sealed class OnePowerplayOrderIsWorkedAtATimeTests
{
    private const string Me = "Edmund Mahon";

    private const string Rival = "Aisling Duval";

    private static readonly DateTimeOffset Now = new(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);

    private readonly MemoryFileSystem _files = new();

    private readonly PowerplayOrderStore _store;

    private DateTimeOffset _clock = Now;

    private CommanderGameState? _state = JournalScript.Commander("F7", "Fixture", Pledge(Me));

    private PowerplayOrdersSnapshot? _snapshot;

    public OnePowerplayOrderIsWorkedAtATimeTests()
    {
        _store = new PowerplayOrderStore("powerplay-order.json", _files, NullLogger<PowerplayOrderStore>.Instance);
        _snapshot = Snapshot(Me, Order(OrderKind.Defend, "Deciat"), Order(OrderKind.Contest, "Wolf 359"), Order(OrderKind.Acquire, "Sol"));
    }

    private static string Pledge(string power) =>
        $$"""{"timestamp":"2026-12-11T09:00:00Z","event":"Powerplay","Power":"{{power}}","Rank":8,"Merits":100}""";

    private static PowerplayOrder Order(OrderKind kind, string system) =>
        new(kind, system, system.Length, $"Reason for {system}.", null, Now.AddHours(-2), false);

    private static PowerplayOrdersSnapshot Snapshot(string power, params PowerplayOrder[] orders) =>
        new("F7", power, "Sol", [], [], Now.AddHours(-1), orders, Now.AddHours(-1), null, null);

    private ToolResult Call(string name, params (string Key, string Value)[] arguments) =>
        Tools().Single(tool => tool.Name == name)
            .Handler(new ToolArguments(arguments.ToDictionary(pair => pair.Key, pair => pair.Value)), CancellationToken.None)
            .GetAwaiter().GetResult();

    private IReadOnlyList<ToolDefinition> Tools() =>
        PowerplayCapability.Create(() => _state, now: () => _clock, orders: () => _snapshot, orderStore: _store).Tools;

    private PowerplayOrderStore Restarted()
    {
        var reloaded = new PowerplayOrderStore("powerplay-order.json", _files, NullLogger<PowerplayOrderStore>.Instance);
        reloaded.Load();

        return reloaded;
    }

    [Fact]
    public void TakingWithNoSystemTakesTheTopOrderAndSaysItsKindSystemAndReason()
    {
        var answer = Call(PowerplayCapability.TakeOrderTool);

        Assert.Equal("Taken: Defend Deciat. Reason for Deciat.", answer.Content);
        Assert.Equal("Deciat", _store.Taken("F7", Me, PowerplayCapability.CycleStart(Now))!.System);
    }

    [Fact]
    public void TakingWithASystemTakesThatOrder()
    {
        var answer = Call(PowerplayCapability.TakeOrderTool, ("system", "wolf 359"));

        Assert.Equal("Taken: Contest Wolf 359. Reason for Wolf 359.", answer.Content);
    }

    [Fact]
    public void TakingWithASystemThatHasNoOrderSaysSoAndChangesNothing()
    {
        Call(PowerplayCapability.TakeOrderTool);

        var answer = Call(PowerplayCapability.TakeOrderTool, ("system", "Lave"));

        Assert.Equal("There is no Powerplay order in Lave, so nothing is taken.", answer.Content);
        Assert.Equal("Deciat", _store.Taken("F7", Me, PowerplayCapability.CycleStart(Now))!.System);
    }

    [Fact]
    public void WithNoOrdersTakeAndNextSayThereIsNone()
    {
        _snapshot = Snapshot(Me);

        Assert.Equal("There are no Powerplay orders to take.", Call(PowerplayCapability.TakeOrderTool).Content);
        Assert.Equal("There are no Powerplay orders to take.", Call(PowerplayCapability.NextOrderTool).Content);
        Assert.Null(_store.Taken("F7", Me, PowerplayCapability.CycleStart(Now)));
    }

    [Fact]
    public void AnUnpledgedCommanderIsToldSo()
    {
        _state = JournalScript.Commander("F7", "Fixture", Pledge(Me), """{"timestamp":"2026-12-11T09:30:00Z","event":"PowerplayLeave","Power":"Edmund Mahon"}""");

        Assert.Contains("not pledged", Call(PowerplayCapability.TakeOrderTool).Content, StringComparison.Ordinal);
        Assert.Contains("not pledged", Call(PowerplayCapability.NextOrderTool).Content, StringComparison.Ordinal);
    }

    [Fact]
    public void NextTakesTheOrderAfterTheOneTakenAndWrapsToTheTop()
    {
        Assert.Equal("Taken: Defend Deciat. Reason for Deciat.", Call(PowerplayCapability.NextOrderTool).Content);
        Assert.Equal("Taken: Contest Wolf 359. Reason for Wolf 359.", Call(PowerplayCapability.NextOrderTool).Content);
        Assert.Equal("Taken: Acquire Sol. Reason for Sol.", Call(PowerplayCapability.NextOrderTool).Content);
        Assert.Equal("Taken: Defend Deciat. Reason for Deciat.", Call(PowerplayCapability.NextOrderTool).Content);
    }

    [Fact]
    public void DropRemovesTheOrderAndSaysWhenThereIsNone()
    {
        Call(PowerplayCapability.TakeOrderTool);

        Assert.Equal("Dropped the Defend order in Deciat.", Call(PowerplayCapability.DropOrderTool).Content);
        Assert.Equal("No Powerplay order is taken.", Call(PowerplayCapability.DropOrderTool).Content);
    }

    [Fact]
    public void TheOrderTakenSurvivesARestart()
    {
        Call(PowerplayCapability.TakeOrderTool, ("system", "Sol"));

        var taken = Restarted().Taken("F7", Me, PowerplayCapability.CycleStart(Now))!;

        Assert.Equal((OrderKind.Acquire, "Sol", Now), (taken.Kind, taken.System, taken.Taken));
    }

    [Fact]
    public void ARecordFromAnEarlierCycleIsNotTakenButStaysInTheFileUntilTheNextTake()
    {
        Call(PowerplayCapability.TakeOrderTool);
        _clock = Now.AddDays(7);
        _snapshot = Snapshot(Me, Order(OrderKind.Defend, "Deciat"));

        Assert.Null(Restarted().Taken("F7", Me, PowerplayCapability.CycleStart(_clock)));
        Assert.Contains("Deciat", _files.ReadText("powerplay-order.json"), StringComparison.Ordinal);
        Assert.DoesNotContain("The order you have taken", Call(PowerplayCapability.OrdersTool).Content, StringComparison.Ordinal);
        Assert.Equal("Taken: Defend Deciat. Reason for Deciat.", Call(PowerplayCapability.NextOrderTool).Content);
    }

    [Fact]
    public void ARecordForAnotherPowerIsNotTaken()
    {
        Call(PowerplayCapability.TakeOrderTool);

        Assert.Null(_store.Taken("F7", Rival, PowerplayCapability.CycleStart(Now)));
    }

    [Fact]
    public void ARecordForAnotherPowerIsLeftOutOfTheOrdersAnswer()
    {
        Call(PowerplayCapability.TakeOrderTool);
        _state = JournalScript.Commander("F7", "Fixture", Pledge(Rival));
        _snapshot = Snapshot(Rival, Order(OrderKind.Defend, "Deciat"));

        Assert.DoesNotContain("The order you have taken", Call(PowerplayCapability.OrdersTool).Content, StringComparison.Ordinal);
        Assert.Equal("No Powerplay order is taken.", Call(PowerplayCapability.DropOrderTool).Content);
    }

    [Fact]
    public void TheOrdersAnswerNamesTheOrderTakenFirst()
    {
        Call(PowerplayCapability.TakeOrderTool, ("system", "Wolf 359"));

        var answer = Call(PowerplayCapability.OrdersTool);

        Assert.StartsWith("The order you have taken is Contest Wolf 359: Reason for Wolf 359.", answer.Spoken, StringComparison.Ordinal);
        Assert.StartsWith("The order you have taken is Contest Wolf 359: Reason for Wolf 359.", answer.Content, StringComparison.Ordinal);
        Assert.Contains("2. Contest Wolf 359 (taken):", answer.Content, StringComparison.Ordinal);
    }

    [Fact]
    public void AnOrderTakenThatIsNoLongerRankedStaysTakenAndIsSaidToBeGone()
    {
        Call(PowerplayCapability.TakeOrderTool, ("system", "Wolf 359"));
        _snapshot = Snapshot(Me, Order(OrderKind.Defend, "Deciat"));

        var answer = Call(PowerplayCapability.OrdersTool);

        Assert.StartsWith("The order you have taken, Contest Wolf 359, is not among the current orders.", answer.Spoken, StringComparison.Ordinal);
        Assert.NotNull(_store.Taken("F7", Me, PowerplayCapability.CycleStart(Now)));
    }

    [Fact]
    public void ABrokenFileIsNotWrittenOver()
    {
        _files.WriteText("powerplay-order.json", "{ not json");
        var broken = Restarted();

        Assert.False(broken.Take("F7", new TakenOrder(Me, OrderKind.Defend, "Deciat", 6, Now, PowerplayCapability.CycleStart(Now))));
        Assert.Equal("{ not json", _files.ReadText("powerplay-order.json"));
    }

    [Fact]
    public async Task TheToolsAreProtectedWithARefusalExampleAndEachHasAnExercise()
    {
        foreach (var name in new[] { PowerplayCapability.TakeOrderTool, PowerplayCapability.NextOrderTool, PowerplayCapability.DropOrderTool })
        {
            var tool = Tools().Single(candidate => candidate.Name == name);

            Assert.True(tool.Protected);
            Assert.False(string.IsNullOrWhiteSpace(tool.RefusalExample));
            Assert.False(string.IsNullOrWhiteSpace(tool.Exercise));

            var refused = await CapabilityRegistry.Build([PowerplayCapability.Create(() => _state, now: () => _clock, orders: () => _snapshot, orderStore: _store)])
                .InvokeAsync(name, ToolArguments.Empty, TestContext.Current.CancellationToken, ToolCaller.Model);

            Assert.True(refused.IsError);
            Assert.Contains($"Say \"{tool.RefusalExample}\"", refused.Content, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void ThePhrasesReachTheToolsAndLeaveTheCampaignsPhrasesAlone()
    {
        var registry = CapabilityRegistry.Build(
        [
            PowerplayCapability.Create(() => _state, now: () => _clock, orders: () => _snapshot, orderStore: _store),
            CampaignCapability.Create(new CampaignStore("campaigns.json", _files, NullLogger<CampaignStore>.Instance), () => _state),
        ]);
        var router = new KeywordRouter(registry, () => PowerplayCapability.Phrases(() => _state, () => _snapshot));

        Assert.Equal(PowerplayCapability.TakeOrderTool, router.MatchToolCommand("take the order")?.ToolName);
        Assert.Equal(PowerplayCapability.NextOrderTool, router.MatchToolCommand("next order")?.ToolName);
        Assert.Equal(PowerplayCapability.DropOrderTool, router.MatchToolCommand("drop the order")?.ToolName);
        Assert.Equal(CampaignCapability.NextFrontTool, router.MatchToolCommand("next front")?.ToolName);
        Assert.Equal(CampaignCapability.DropFrontTool, router.MatchToolCommand("drop the front")?.ToolName);
        Assert.NotEqual(PowerplayCapability.TakeOrderTool, router.MatchToolCommand("take it")?.ToolName);

        var named = router.MatchToolCommand("take the order in Wolf 359");

        Assert.Equal(PowerplayCapability.TakeOrderTool, named?.ToolName);
        Assert.True(named!.Arguments.TryGetString("system", out var system));
        Assert.Equal("Wolf 359", system);
        Assert.Equal(3, PowerplayCapability.Phrases(() => _state, () => _snapshot).Count());
    }

    [Fact]
    public void TakeTheOrderInASystemReachesAnUndermineOrder()
    {
        _snapshot = Snapshot(Me, Order(OrderKind.Defend, "Deciat"), Order(OrderKind.Undermine, "Ross 128"));
        var router = new KeywordRouter(
            CapabilityRegistry.Build([PowerplayCapability.Create(() => _state, now: () => _clock, orders: () => _snapshot, orderStore: _store)]),
            () => PowerplayCapability.Phrases(() => _state, () => _snapshot));

        var named = router.MatchToolCommand("take the order in Ross 128");

        Assert.Equal(PowerplayCapability.TakeOrderTool, named?.ToolName);
        Assert.True(named!.Arguments.TryGetString("system", out var system));
        Assert.Equal("Taken: Undermine Ross 128. Reason for Ross 128.", Call(PowerplayCapability.TakeOrderTool, ("system", system)).Content);
        Assert.Equal(OrderKind.Undermine, _store.Taken("F7", Me, PowerplayCapability.CycleStart(Now))!.Kind);
    }

    [Fact]
    public void NoOrderPhraseIsOfferedToAnUnpledgedCommander()
    {
        _state = JournalScript.Commander("F7", "Fixture", Pledge(Me), """{"timestamp":"2026-12-11T09:30:00Z","event":"PowerplayLeave","Power":"Edmund Mahon"}""");

        Assert.Empty(PowerplayCapability.Phrases(() => _state, () => _snapshot));
    }
}
