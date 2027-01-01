using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Conversation;
using D47.Core.Journal;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Journal;

public sealed class AStolenCargoQuestionIsAnsweredFromTheManifestTests
{
    private const string Unread = "I have not read your ship's hold, so I do not know whether any of your cargo is stolen.";

    private static CargoHold Hold(string vessel, params CargoItem[] items) => new()
    {
        Vessel = vessel,
        Items = items,
        Count = items.Sum(item => item.Count),
        ReadAt = DateTimeOffset.UnixEpoch,
    };

    private static async Task<string> Ask(CargoHold hold, string asked = "is any of my cargo stolen")
    {
        var gameState = new GameStateStore();
        Assert.True(JournalEvent.TryParse(
            """{"timestamp":"2026-09-05T10:00:00Z","event":"Commander","FID":"F1","Name":"Jameson"}""",
            NullLogger.Instance,
            out var parsed));
        gameState.Apply(parsed!);
        gameState.Active!.Hold = hold;

        var registry = CapabilityRegistry.Build([JournalCapability.Create(gameState)]);
        var match = new KeywordRouter(registry).MatchToolCommand(asked)
            ?? throw new Xunit.Sdk.XunitException("no command");

        return (await registry.InvokeAsync(match.ToolName, match.Arguments, TestContext.Current.CancellationToken)).Content;
    }

    [Theory]
    [InlineData("is any of my cargo stolen")]
    [InlineData("Is any of my cargo stolen?")]
    [InlineData("do I have any stolen cargo")]
    public async Task TheStolenTonnesAreNamedAndTheRestIsNot(string asked) =>
        Assert.Equal(
            "Stolen cargo aboard: 4 tonnes of computer components and 1 tonne of gold.",
            await Ask(
                Hold(
                    "Ship",
                    new CargoItem("gold", 20) { Stolen = 1 },
                    new CargoItem("computercomponents", 100) { DisplayName = "Computer Components", Stolen = 4 },
                    new CargoItem("aluminium", 8)),
                asked));

    [Fact]
    public async Task OneCommodityListedTwiceIsAddedUp() =>
        Assert.Equal(
            "Stolen cargo aboard: 5 tonnes of gold.",
            await Ask(Hold("Ship", new CargoItem("gold", 2) { Stolen = 2 }, new CargoItem("gold", 3) { Stolen = 3 })));

    [Fact]
    public async Task AfterThreeCommoditiesTheRestIsACount() =>
        Assert.Equal(
            "Stolen cargo aboard: 9 tonnes of gold, 8 tonnes of cobalt, 7 tonnes of copper and 3 tonnes of 2 other commodities.",
            await Ask(Hold(
                "Ship",
                new CargoItem("gold", 9) { Stolen = 9 },
                new CargoItem("cobalt", 8) { Stolen = 8 },
                new CargoItem("copper", 7) { Stolen = 7 },
                new CargoItem("indite", 2) { Stolen = 2 },
                new CargoItem("gallite", 1) { Stolen = 1 })));

    [Fact]
    public async Task AHoldWithNoStolenCargoSaysNoneIs() =>
        Assert.Equal("None of your cargo is stolen.", await Ask(Hold("Ship", new CargoItem("gold", 4))));

    [Fact]
    public async Task AHoldThatIsUnreadOrTheSrvsIsNotKnown()
    {
        Assert.Equal(Unread, await Ask(CargoHold.Empty));
        Assert.Equal(Unread, await Ask(Hold("SRV")));
    }
}
