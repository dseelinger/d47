using D47.Core.Callouts;
using D47.Core.Capabilities.Builtin;
using D47.Core.Configuration;
using D47.Core.Journal;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Callouts;

public sealed class ACommanderWithoutALynxHighlinerIsToldOnceTests
{
    private const string Line =
        "The Lynx Highliner has been free in Elite's store, and I don't see one in your fleet. If it is still offered, you can claim it there.";

    private static readonly DateTimeOffset Start = new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly HullHistory _hulls = new(new MemoryFileSystem(), NullLogger.Instance);

    private readonly List<string> _told = [];

    private CommanderGameState _state = new(new CommanderIdentity("F1", "Jameson"));

    private LynxHighlinerCallout _callout;

    public ACommanderWithoutALynxHighlinerIsToldOnceTests() => _callout = Callout();

    private LynxHighlinerCallout Callout() => new(_hulls) { Told = _told.Contains, RememberTold = _told.Add };

    private static JournalEvent Event(string body)
    {
        Assert.True(JournalEvent.TryParse("{\"timestamp\":\"2027-01-01T12:00:00Z\"," + body + "}", NullLogger.Instance, out var parsed));
        return parsed!;
    }

    private static JournalEvent Login(string ship = "Python", string fid = "F1") =>
        Event($"\"event\":\"LoadGame\",\"FID\":\"{fid}\",\"Commander\":\"Jameson\",\"Ship\":\"{ship}\",\"ShipID\":1");

    private static JournalEvent Stored(string ship = "\"ShipType\":\"asp\"") =>
        Event("\"event\":\"StoredShips\",\"StarSystem\":\"Sol\",\"StationName\":\"Galileo\",\"ShipsHere\":[{\"ShipID\":2," + ship + "}],\"ShipsRemote\":[]");

    private void HistoryIsRead(params string[] lines)
    {
        _hulls.Fold(lines);
        _hulls.FoldHistory([], TestContext.Current.CancellationToken);
    }

    private List<Announcement> Tick(params JournalEvent[] events) => Tick(priming: false, events);

    private List<Announcement> Tick(bool priming, params JournalEvent[] events)
    {
        foreach (var journalEvent in events)
        {
            _state.Apply(journalEvent);
        }

        _hulls.Apply(events);

        return [.. _callout.Examine(new CalloutContext(Start, priming, _state, GameStatus.Unknown, NavRoute.None, events))];
    }

    [Fact]
    public void TheLineIsSaidAtTheStartOfASession()
    {
        HistoryIsRead();
        Assert.Empty(Tick(priming: true, Stored()));

        Assert.Equal(Line, Assert.Single(Tick(Login())).Text);
        Assert.Equal(["F1"], _told);
    }

    [Fact]
    public void TheLineIsSaidOnceEverForACommander()
    {
        HistoryIsRead();
        Tick(priming: true, Stored());
        Assert.Single(Tick(Login()));

        Assert.Empty(Tick());
        Assert.Empty(Tick(Login()));

        _callout = Callout();
        Tick(priming: true, Stored());
        Assert.Empty(Tick(Login()));

        _state = new CommanderGameState(new CommanderIdentity("F2", "Another"));
        Tick(priming: true, Stored());
        Assert.Single(Tick(Login(fid: "F2")));
    }

    [Theory]
    [InlineData("\"ShipType\":\"mediumtransport01\"")]
    [InlineData("\"ShipType\":\"mediumtransport01\",\"ShipType_Localised\":\"Lynx Highliner\"")]
    public void AStoredLynxHighlinerKeepsItSilent(string ship)
    {
        HistoryIsRead();
        Tick(priming: true, Stored(ship));

        Assert.Empty(Tick(Login()));
        Assert.Empty(_told);
    }

    [Fact]
    public void AFlownLynxHighlinerKeepsItSilent()
    {
        HistoryIsRead();
        Tick(priming: true, Stored());

        Assert.Empty(Tick(Login("MediumTransport01")));
    }

    [Theory]
    [InlineData("\"event\":\"ShipyardRedeem\",\"ShipType\":\"mediumtransport01\",\"BundleID\":1")]
    [InlineData("\"event\":\"ShipRedeemed\",\"ShipType\":\"mediumtransport01\",\"NewShipID\":9")]
    [InlineData("\"event\":\"ShipyardBuy\",\"ShipType\":\"mediumtransport01\",\"ShipPrice\":1")]
    [InlineData("\"event\":\"ShipyardBuy\",\"ShipType\":\"asp\",\"ShipPrice\":1,\"SellOldShip\":\"MediumTransport01\"")]
    [InlineData("\"event\":\"ShipyardSell\",\"ShipType\":\"mediumtransport01\",\"SellShipID\":9")]
    public void AnEarlierJournalWithOneKeepsItSilentForThatCommanderOnly(string body)
    {
        HistoryIsRead(
            "{\"timestamp\":\"2026-05-01T00:00:00Z\",\"event\":\"LoadGame\",\"FID\":\"F1\",\"Ship\":\"asp\"}",
            "{\"timestamp\":\"2026-05-01T00:01:00Z\"," + body + "}");
        Tick(priming: true, Stored());

        Assert.Empty(Tick(Login()));
        Assert.True(_hulls.Contains("F1", LynxHighlinerCallout.Symbol));
        Assert.False(_hulls.Contains("F2", LynxHighlinerCallout.Symbol));
    }

    [Fact]
    public void AFleetFirstListedDuringASessionWaitsForTheNextOne()
    {
        HistoryIsRead();

        Assert.Empty(Tick(Login()));
        Assert.Empty(Tick(Stored()));
        Assert.Empty(Tick());

        Assert.Single(Tick(Login()));
    }

    [Fact]
    public void NothingIsSaidUntilTheOlderJournalsAreRead()
    {
        Tick(priming: true, Stored());
        Assert.Empty(Tick(Login()));

        HistoryIsRead();

        Assert.Single(Tick());
    }

    [Fact]
    public void ASessionAlreadyOpenWhenD47StartsCounts()
    {
        HistoryIsRead();
        Assert.Empty(Tick(priming: true, Stored(), Login()));

        Assert.Single(Tick());
    }

    [Fact]
    public void ItWaitsForAThreatToPass()
    {
        HistoryIsRead();
        Tick(priming: true, Stored());

        Assert.Empty(Tick(Login(), Event("\"event\":\"UnderAttack\",\"Target\":\"You\"")));
        Assert.Single(Tick());
    }

    [Fact]
    public void TheShippedCalloutIsOnAndItsSettingTurnsItOff()
    {
        var (engine, settings) = ShippedCatalogue.Build();
        Assert.Contains(engine.Callouts, callout => callout is LynxHighlinerCallout);
        Assert.True(engine.IsEnabled("lynx-highliner"));

        settings.Replace("test", current => current with { Callouts = current.Callouts with { LynxHighliner = false } });
        ShippedCallouts.Apply(engine, settings, Start);

        Assert.False(engine.IsEnabled("lynx-highliner"));
    }

    [Fact]
    public void WhoWasToldIsReadBackAfterARestart()
    {
        var (engine, _) = ShippedCatalogue.Build();
        var shipped = engine.Callouts.OfType<LynxHighlinerCallout>().Single();

        shipped.RememberTold("F1");

        Assert.True(shipped.Told("F1"));
        Assert.False(shipped.Told("F2"));

        var install = new MemoryInstall();
        new ViewStateStore(install.Paths, install.Files, NullLogger<ViewStateStore>.Instance)
            .Save(new ViewState { LynxHighlinerTold = ["F1"] });

        Assert.Equal(
            ["F1"],
            new ViewStateStore(install.Paths, install.Files, NullLogger<ViewStateStore>.Instance).Load().LynxHighlinerTold);
    }

    [Theory]
    [InlineData("stop calling out the Lynx Highliner", false)]
    [InlineData("start calling out the Lynx Highliner", true)]
    public void TheCalloutIsSwitchedByVoice(string said, bool on)
    {
        var matched = TestSurface.For(new MemoryInstall()).Router.MatchSetting(said);

        Assert.NotNull(matched);
        Assert.Contains(CalloutCapability.LynxHighlinerKey, matched!.ToString(), StringComparison.Ordinal);
        Assert.Contains(on.ToString(), matched.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("ShipRedeemed", "\"ShipType\":\"mediumtransport01\"", "Redeemed a Lynx Highliner")]
    [InlineData("ShipyardRedeem", "\"ShipType\":\"mediumtransport01\",\"ShipType_Localised\":\"Lynx Highliner\"", "Redeemed a Lynx Highliner")]
    [InlineData("ShipRedeemed", "\"ShipType\":\"mandalay\"", "Redeemed a Mandalay")]
    [InlineData("ShipRedeemed", "\"ShipType\":\"asp\",\"ShipType_Localised\":\"Asp Explorer\"", "Redeemed an Asp Explorer")]
    [InlineData("ShipRedeemed", "\"NewShipID\":3", "Redeemed a ship")]
    public void TheRedeemedSentenceNamesTheShip(string kind, string fields, string sentence) =>
        Assert.Equal(sentence, JournalSentence.For(Event($"\"event\":\"{kind}\",{fields}")));
}
