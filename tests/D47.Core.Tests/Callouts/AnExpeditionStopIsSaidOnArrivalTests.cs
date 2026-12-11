using System.Globalization;
using D47.Core.Callouts;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Callouts;

public class AnExpeditionStopIsSaidOnArrivalTests
{
    private const string Fid = "F1";

    private static readonly DateTimeOffset Start = new(2026, 12, 11, 9, 0, 0, TimeSpan.Zero);

    private static readonly Dictionary<string, (long Address, StarPosition Position)> Places = new()
    {
        ["Sol"] = (10477373803, new StarPosition(0, 0, 0)),
        ["Maia"] = (1458309141194, new StarPosition(-81.78125, -149.4375, -343.375)),
        ["Colonia"] = (3238296097059, new StarPosition(-9530.5, -910.28125, 19808.125)),
    };

    private readonly ExpeditionBook _book;

    private readonly ExpeditionStopCallout _callout;

    public AnExpeditionStopIsSaidOnArrivalTests()
    {
        _book = new("e.json", new MemoryFileSystem(), NullLogger<ExpeditionBook>.Instance, () => Fid);
        _callout = new(_book);
    }

    private static DateTimeOffset At(int minute) => Start.AddMinutes(minute);

    private static JournalEvent Event(int minute, string system, string kind = "FSDJump")
    {
        var (address, position) = Places[system];
        var fields = FormattableString.Invariant($", \"SystemAddress\":{address}, \"StarPos\":[{position.X},{position.Y},{position.Z}]");
        var line = $$"""{ "timestamp":"{{At(minute):yyyy-MM-ddTHH:mm:ssZ}}", "event":"{{kind}}", "StarSystem":"{{system}}"{{fields}} }""";

        return JournalEvent.TryParse(line, NullLogger.Instance, out var parsed)
            ? parsed!
            : throw new InvalidOperationException("bad journal fixture");
    }

    /// <summary>An active expedition; a stop has a position when <paramref name="placed"/> names it.</summary>
    private Expedition Written(string? firstNote, string[] systems, params string[] placed)
    {
        var expedition = _book.Create("Run", Start);

        for (var i = 0; i < systems.Length; i++)
        {
            var stop = new ExpeditionStop(systems[i])
            {
                Position = placed.Contains(systems[i]) ? Places[systems[i]].Position : null,
                Note = i == 0 ? firstNote : null,
            };

            expedition = _book.AddStop(expedition.Id, stop, Start, null)!;
        }

        return expedition;
    }

    private List<string> Tick(bool priming, params JournalEvent[] events)
    {
        _book.Apply(events, Fid);

        return [.. _callout.Examine(new CalloutContext(At(60), priming, null, GameStatus.Unknown, NavRoute.None, events)).Select(a => a.Text)];
    }

    [Fact]
    public void AJumpToAStopSaysWhichStopItIsItsNoteAndTheNextStop()
    {
        Written("Refuel here", ["Maia", "Sol", "Colonia"]);

        Assert.Equal("Stop 1 of 3. Refuel here. Next is Sol.", Assert.Single(Tick(false, Event(5, "Maia"))));
    }

    [Fact]
    public void TheNextStopSaysItsDistanceFromTheStopJustReached()
    {
        Written(null, ["Sol", "Colonia"], "Sol", "Colonia");
        var light = Math.Round(Places["Sol"].Position.DistanceTo(Places["Colonia"].Position)).ToString("N0", CultureInfo.InvariantCulture);

        Assert.Equal($"Stop 1 of 2. Next is Colonia, {light} light years.", Assert.Single(Tick(false, Event(5, "Sol"))));
    }

    [Fact]
    public void ADistanceNeedingAMissingPositionIsLeftOut()
    {
        Written(null, ["Sol", "Colonia"], "Sol");

        Assert.Equal("Stop 1 of 2. Next is Colonia.", Assert.Single(Tick(false, Event(5, "Sol"))));
    }

    [Fact]
    public void TheLastOpenStopSaysTheExpeditionIsComplete()
    {
        Written(null, ["Maia", "Sol"]);

        Tick(false, Event(5, "Maia"));

        Assert.Equal("Stop 2 of 2. That completes the expedition.", Assert.Single(Tick(false, Event(9, "Sol"))));
    }

    [Fact]
    public void ANoteThatEndsInAFullStopIsNotGivenAnother()
    {
        Written("Scoop up.", ["Maia", "Sol"]);

        Assert.Equal("Stop 1 of 2. Scoop up. Next is Sol.", Assert.Single(Tick(false, Event(5, "Maia"))));
    }

    [Fact]
    public void WhilePrimingItSaysNothingAndDoesNotSayItLater()
    {
        Written(null, ["Maia", "Sol"]);

        Assert.Empty(Tick(true, Event(5, "Maia")));
        Assert.Empty(Tick(false));
    }

    [Fact]
    public void AStopTickedByALoginIsNotSaid()
    {
        Written(null, ["Maia", "Sol"]);

        Assert.Empty(Tick(false, Event(5, "Maia", "Location")));
    }

    [Fact]
    public void ACarrierJumpIsSaidLikeAJump()
    {
        Written(null, ["Maia", "Sol"]);

        Assert.Single(Tick(false, Event(5, "Maia", "CarrierJump")));
    }

    [Fact]
    public void AStopIsSaidOnce()
    {
        Written(null, ["Maia", "Sol"]);
        var jump = Event(5, "Maia");

        Assert.Single(Tick(false, jump));
        Assert.Empty(Tick(false, jump));
    }

    [Fact]
    public void ActivatingAnExpeditionWhereTheCommanderStandsSaysNothing()
    {
        var expedition = _book.Create("Run", Start);
        _book.AddStop(expedition.Id, new ExpeditionStop("Maia"), Start, null);
        _book.Activate(expedition.Id, At(3), new JournalLocation("Maia", null, false, null) { SystemAddress = Places["Maia"].Address });

        Assert.Empty(Tick(false));
    }

    [Fact]
    public void TheRowIsOnByDefaultAndSwitchesTheCallout()
    {
        var (engine, settings) = ShippedCatalogue.Build();

        Assert.True(engine.IsEnabled("expedition-stop"));

        settings.Replace("test", s => s with { Callouts = s.Callouts with { ExpeditionStop = false } });
        ShippedCallouts.Apply(engine, settings, At(60));

        Assert.False(engine.IsEnabled("expedition-stop"));
    }
}
