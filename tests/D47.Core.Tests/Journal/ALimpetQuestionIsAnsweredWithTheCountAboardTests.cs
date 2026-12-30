using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Conversation;
using D47.Core.Journal;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Journal;

public class ALimpetQuestionIsAnsweredWithTheCountAboardTests
{
    private static CapabilityRegistry Registry(CargoHold hold)
    {
        var gameState = new GameStateStore();

        foreach (var json in new[]
                 {
                     """{"timestamp":"2026-09-05T10:00:00Z","event":"Commander","FID":"F1","Name":"Jameson"}""",
                     """{"timestamp":"2026-09-05T10:01:00Z","event":"Loadout","Ship":"CobraMkIII","ShipID":3,"ShipName":"Fixture Runner","CargoCapacity":44,"Modules":[]}""",
                     """{"timestamp":"2026-09-05T10:05:00Z","event":"Loadout","Ship":"Anaconda","ShipID":7,"ShipName":"Bold Endeavour","CargoCapacity":128,"Modules":[]}""",
                 })
        {
            Assert.True(JournalEvent.TryParse(json, NullLogger.Instance, out var parsed));
            gameState.Apply(parsed!);
        }

        gameState.Active!.Hold = hold;

        return CapabilityRegistry.Build([JournalCapability.Create(gameState)]);
    }

    private static CargoHold Hold(string vessel, params CargoItem[] items) => new()
    {
        Vessel = vessel,
        Items = items,
        Count = items.Sum(item => item.Count),
        ReadAt = DateTimeOffset.UnixEpoch,
    };

    private static async Task<string> Ask(CapabilityRegistry registry, string asked)
    {
        var match = new KeywordRouter(registry).MatchToolCommand(asked)
            ?? throw new Xunit.Sdk.XunitException("no command");

        return (await registry.InvokeAsync(match.ToolName, match.Arguments, TestContext.Current.CancellationToken)).Content;
    }

    private static async Task<string> Ship(CapabilityRegistry registry, params (string Key, string Value)[] arguments) =>
        (await registry.InvokeAsync(
            "get_ship",
            new ToolArguments(arguments.ToDictionary(a => a.Key, a => a.Value)),
            TestContext.Current.CancellationToken)).Content;

    [Theory]
    [InlineData("how many limpets do I have", 16, "16 limpets aboard.")]
    [InlineData("do I have any limpets", 16, "16 limpets aboard.")]
    [InlineData("Do I have any limpets?", 1, "1 limpet aboard.")]
    public async Task TheRouterAnswersWithTheCount(string asked, int aboard, string answer) =>
        Assert.Equal(answer, await Ask(Registry(Hold("Ship", new CargoItem("drones", aboard), new CargoItem("gold", 4))), asked));

    [Fact]
    public async Task AHoldWithoutLimpetsSaysNoneAreAboard() =>
        Assert.Equal("No limpets aboard.", await Ask(Registry(Hold("Ship", new CargoItem("gold", 4))), "do I have any limpets"));

    [Fact]
    public async Task AHoldThatIsUnreadOrTheSrvsIsNotCounted()
    {
        const string unread = "I have not read your ship's hold, so I do not know how many limpets are aboard.";

        Assert.Equal(unread, await Ask(Registry(CargoHold.Empty), "do I have any limpets"));
        Assert.Equal(unread, await Ask(Registry(Hold("SRV")), "do I have any limpets"));
    }

    [Fact]
    public async Task TheShipReportNamesTheLimpetsBesideTheCargoFigure()
    {
        Assert.Contains(
            "cargo 20/128 t including 16 limpets",
            await Ship(Registry(Hold("Ship", new CargoItem("drones", 16), new CargoItem("gold", 4)))),
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "limpet", await Ship(Registry(Hold("Ship", new CargoItem("gold", 4)))), StringComparison.Ordinal);
    }

    [Fact]
    public async Task NothingIsClaimedAboutTheLimpetsOfAShipNotBeingFlown()
    {
        var registry = Registry(Hold("Ship", new CargoItem("drones", 16)));

        var report = await Ship(registry, ("ship", "Fixture Runner"));
        Assert.Contains("cargo capacity 44 t", report, StringComparison.Ordinal);
        Assert.DoesNotContain("limpet", report, StringComparison.Ordinal);

        var answer = await Ship(registry, ("ship", "Fixture Runner"), ("limpets", "true"));
        Assert.StartsWith("I only know the hold of the ship you are flying", answer, StringComparison.Ordinal);
        Assert.Equal("16 limpets aboard.", await Ship(registry, ("ship", "Bold Endeavour"), ("limpets", "true")));
    }
}
