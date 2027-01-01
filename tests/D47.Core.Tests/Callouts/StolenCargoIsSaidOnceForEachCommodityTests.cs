using D47.Core.Callouts;
using D47.Core.Capabilities.Builtin;
using D47.Core.Journal;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Callouts;

public sealed class StolenCargoIsSaidOnceForEachCommodityTests
{
    private const string Gallite = "That gallite is stolen. A security scan with it aboard can mean a fine.";

    private static readonly DateTimeOffset Start = DateTimeOffset.Parse("3311-01-01T00:00:00Z");

    private readonly GameStateStore _store = new();
    private readonly StolenCargoCallout _callout = new();
    private DateTimeOffset _now = Start;

    public StolenCargoIsSaidOnceForEachCommodityTests() =>
        _store.Apply(Event("""{"timestamp":"3311-01-01T00:00:00Z","event":"Commander","FID":"F1","Name":"Jameson"}"""));

    private static JournalEvent Event(string json)
    {
        Assert.True(JournalEvent.TryParse(json, NullLogger.Instance, out var parsed));
        return parsed!;
    }

    private static string Scoop(string type, bool stolen = true, string? localised = null) =>
        $$"""{"timestamp":"3311-01-01T00:05:00Z","event":"CollectCargo","Type":"{{type}}",{{(localised is null ? "" : $"\"Type_Localised\":\"{localised}\",")}}"Stolen":{{(stolen ? "true" : "false")}}}""";

    private static string Accept(string name, string commodity) =>
        $$"""{"timestamp":"3311-01-01T00:01:00Z","event":"MissionAccepted","MissionID":7,"Name":"{{name}}","Commodity":"${{commodity}}_Name;","Count":4}""";

    private void Hold(string vessel, params CargoItem[] items) =>
        _store.Active!.Hold = new CargoHold
        {
            Vessel = vessel,
            Items = items,
            Count = items.Sum(item => item.Count),
            ReadAt = DateTimeOffset.UnixEpoch,
        };

    private List<string> Tick(bool priming, params string[] lines)
    {
        var events = lines.Select(Event).ToList();
        events.ForEach(journalEvent => _store.Apply(journalEvent));

        return [.. _callout
            .Examine(new CalloutContext(_now, priming, _store.Active, GameStatus.Unknown, NavRoute.None, events))
            .Select(announcement => announcement.Text)];
    }

    /// <summary>Everything said from these events until the join window has passed.</summary>
    private List<string> Said(params string[] lines)
    {
        var said = Tick(false, lines);
        _now += StolenCargoCallout.JoinWindow;
        said.AddRange(Tick(false));
        return said;
    }

    [Fact]
    public void AStolenPickupIsSaidByName() => Assert.Equal([Gallite], Said(Scoop("gallite")));

    [Fact]
    public void CargoThatIsNotStolenIsNotSaid() => Assert.Empty(Said(Scoop("gallite", stolen: false)));

    [Fact]
    public void APluralNameIsSaidAsOne() =>
        Assert.Equal(
            ["Those mineral extractors are stolen. A security scan with them aboard can mean a fine."],
            Said(Scoop("mineralextractors", localised: "Mineral Extractors")));

    [Fact]
    public void MoreOfTheSameCommodityIsNotSaidUntilTheHoldHasNoStolenCargo()
    {
        Assert.Single(Said(Scoop("gallite")));

        Hold("Ship", new CargoItem("gallite", 2) { Stolen = 1 });
        Assert.Empty(Said(Scoop("gallite")));

        Hold("Ship", new CargoItem("gallite", 1));
        Assert.Empty(Said());
        Assert.Equal([Gallite], Said(Scoop("gallite")));
    }

    [Fact]
    public void AManifestNotYetRewrittenDoesNotCountAsAnEmptyHold()
    {
        Hold("Ship");

        Assert.Single(Said(Scoop("gallite")));
        Assert.Empty(Said(Scoop("gallite")));
    }

    [Fact]
    public void TheSrvsManifestDoesNotCountAsAnEmptyHold()
    {
        Hold("Ship", new CargoItem("gallite", 1) { Stolen = 1 });
        Assert.Single(Said(Scoop("gallite")));

        Hold("SRV");
        Assert.Empty(Said());

        Hold("Ship", new CargoItem("gallite", 1) { Stolen = 1 });
        Assert.Empty(Said(Scoop("gallite")));
    }

    [Fact]
    public void ALimpetSwarmIsOneLine()
    {
        var said = new List<string>();

        foreach (var type in new[] { "aluminium", "cobalt", "cobalt", "aluminium", "cobalt" })
        {
            said.AddRange(Tick(false, Scoop(type)));
            _now += TimeSpan.FromSeconds(1);
        }

        Assert.Empty(said);
        Assert.Equal(
            ["The aluminium and cobalt you picked up are stolen. A security scan with them aboard can mean a fine."],
            Said());
    }

    [Fact]
    public void AFourthCommodityIsACount() =>
        Assert.Equal(
            ["The aluminium, cobalt, copper and 1 other commodity you picked up are stolen. A security scan with them aboard can mean a fine."],
            Said(Scoop("aluminium"), Scoop("cobalt"), Scoop("copper"), Scoop("painite")));

    [Fact]
    public void CargoGoneBeforeTheLineIsSaidIsNotSaid()
    {
        Assert.Empty(Tick(false, Scoop("gallite")));

        Hold("Ship", new CargoItem("gallite", 1) { Stolen = 1 });
        Assert.Empty(Tick(false));

        Hold("Ship");
        Assert.Empty(Said());
    }

    [Theory]
    [InlineData("Mission_Piracy")]
    [InlineData("Mission_Salvage_Illegal")]
    public void CargoAnIllegalMissionAsksForIsNotSaid(string mission)
    {
        Assert.Empty(Said(Accept(mission, "Gallite"), Scoop("gallite")));
        Assert.Single(Said(Scoop("cobalt")));
    }

    [Fact]
    public void CargoALegalMissionAsksForIsSaid() =>
        Assert.Equal([Gallite], Said(Accept("Mission_Mining", "Gallite"), Scoop("gallite")));

    [Fact]
    public void NothingIsSaidWhilePrimingOrForWhatWasAlreadyAboard()
    {
        Hold("Ship", new CargoItem("gallite", 1) { Stolen = 1 });

        Assert.Empty(Tick(true, Scoop("gallite")));
        Assert.Empty(Said(Scoop("gallite")));
        Assert.Single(Said(Scoop("cobalt")));
    }

    [Fact]
    public void APickupReplayedWhilePrimingDoesNotSilenceALaterOne()
    {
        Hold("Ship");

        Assert.Empty(Tick(true, Scoop("gallite")));
        Assert.Equal([Gallite], Said(Scoop("gallite")));
    }

    [Theory]
    [InlineData("""{"timestamp":"3311-01-01T00:02:00Z","event":"LaunchSRV","ID":4,"PlayerControlled":true}""")]
    [InlineData("""{"timestamp":"3311-01-01T00:02:00Z","event":"LaunchVessel","ID":4,"PlayerControlled":true}""")]
    public void CargoPickedUpInAnSrvIsNotSaid(string launch)
    {
        Assert.Empty(Said(launch, Scoop("gallite")));
        Assert.Equal(
            [Gallite],
            Said("""{"timestamp":"3311-01-01T00:06:00Z","event":"DockSRV","ID":4}""", Scoop("gallite")));
    }

    [Theory]
    [InlineData("hnshockmount", null, "HN shock mount")]
    [InlineData("gallite", null, "gallite")]
    [InlineData("computercomponents", "Computer Components", "computer components")]
    [InlineData("sothiscrystallinegold", null, "Sothis Crystalline Gold")]
    public void ANameIsLowerCaseExceptForAcronymsAndRareGoods(string symbol, string? localised, string said) =>
        Assert.Equal(said, StolenCargoCallout.Name(symbol, localised));

    [Fact]
    public void TheCalloutIsOnByDefaultAndItsSettingTurnsItOff()
    {
        var (engine, settings) = ShippedCatalogue.Build();
        Assert.True(engine.IsEnabled("stolen-cargo"));

        settings.Replace("test", current => current with { Callouts = current.Callouts with { StolenCargo = false } });
        ShippedCallouts.Apply(engine, settings, Start);

        Assert.False(engine.IsEnabled("stolen-cargo"));
        Assert.Contains(engine.Callouts, callout => callout is StolenCargoCallout);
    }

    [Theory]
    [InlineData("stop calling out stolen cargo", false)]
    [InlineData("start calling out stolen cargo", true)]
    public void TheCalloutIsSwitchedByVoice(string said, bool on)
    {
        var matched = TestSurface.For(new MemoryInstall()).Router.MatchSetting(said);

        Assert.NotNull(matched);
        Assert.Contains(CalloutCapability.StolenCargoKey, matched!.ToString(), StringComparison.Ordinal);
        Assert.Contains(on.ToString(), matched.ToString(), StringComparison.OrdinalIgnoreCase);
    }
}
