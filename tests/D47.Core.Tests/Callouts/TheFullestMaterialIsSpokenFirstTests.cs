using D47.Core.Callouts;
using D47.Core.Journal;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Callouts;

/// <summary>Material lines that arrive within two seconds of each other are said fullest first (#3050).</summary>
public class TheFullestMaterialIsSpokenFirstTests
{
    private static readonly DateTimeOffset Start = new(3311, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly GameStateStore _store = new();
    private readonly Dictionary<string, int> _capacities = new(StringComparer.OrdinalIgnoreCase);
    private readonly MaterialMilestoneCallout _callout;
    private readonly List<(double At, string Text)> _said = [];

    public TheFullestMaterialIsSpokenFirstTests()
    {
        _callout = new MaterialMilestoneCallout
        {
            Capacity = name => _capacities.TryGetValue(name, out var capacity) ? capacity : null,
        };

        _store.Apply(Event("""{"timestamp":"3311-01-01T00:00:00Z","event":"Commander","FID":"F1","Name":"Jameson"}"""));
    }

    [Fact]
    public void LinesOnSeparateTicksAreSaidFullestFirst()
    {
        Holding(("iron", 24, 100), ("nickel", 99, 100), ("carbon", 49, 100));

        Tick(0, ("iron", 1));
        Tick(0.7, ("nickel", 1));
        Tick(1.4, ("carbon", 1));
        Quiet(1.5, 3);

        Assert.Equal(
            ["nickel is full. 100 of 100.", "carbon at 50 percent. 50 of 100.", "iron at 25 percent. 25 of 100."],
            Texts);
    }

    [Fact]
    public void TheOrderIsByShareOfCapacityAndNotByCount()
    {
        Holding(("iron", 60, 250), ("nickel", 70, 100));

        Tick(0, ("iron", 40));
        Tick(0.5, ("nickel", 5));
        Quiet(0.6, 3);

        Assert.Equal(["nickel at 75 percent. 75 of 100.", "iron at 25 percent. 100 of 250."], Texts);
    }

    [Fact]
    public void AFirstUnitIsPlacedByItsOwnShareAndComesDirectlyBeforeItsMilestone()
    {
        Holding(("iron", 24, 100), ("nickel", 0, 100), ("carbon", 0, 100), ("sulphur", 49, 100));

        Tick(0, ("carbon", 1));
        Tick(0.3, ("iron", 1));
        Tick(0.6, ("nickel", 30));
        Tick(0.9, ("sulphur", 1));
        Quiet(1, 3);

        Assert.Equal(
            [
                "sulphur at 50 percent. 50 of 100.",
                "First nickel.",
                "nickel at 25 percent. 30 of 100.",
                "iron at 25 percent. 25 of 100.",
                "First carbon.",
            ],
            Texts);
    }

    [Fact]
    public void AMaterialOfUnknownCapacityComesLastAndTiesKeepJournalOrder()
    {
        Holding(("iron", 24, 100), ("nickel", 49, 200), ("carbon", 0, 300));

        Tick(0, ("mystery", 3), ("riddle", 200));
        Tick(0.5, ("nickel", 1), ("carbon", 1), ("iron", 1));
        Quiet(0.6, 3);

        Assert.Equal(
            [
                "nickel at 25 percent. 50 of 200.",
                "iron at 25 percent. 25 of 100.",
                "First carbon.",
                "First mystery.",
                "First riddle.",
            ],
            Texts);
    }

    [Fact]
    public void OnlyTheHigherOfTwoMilestonesCrossedDuringTheWaitIsSaid()
    {
        Holding(("iron", 24, 100));

        Tick(0, ("iron", 1));
        Tick(1, ("iron", 25));
        Quiet(1.1, 4);

        Assert.Equal(["iron at 50 percent. 50 of 100."], Texts);
    }

    [Fact]
    public void TheWaitIsFixedFromTheFirstLineAndALaterLineStartsItsOwn()
    {
        Holding(("iron", 24, 100), ("nickel", 49, 100), ("carbon", 99, 100));

        Tick(0, ("iron", 1));
        Quiet(0.1, 1.8);
        Tick(1.9, ("nickel", 1));
        Tick(2);
        Tick(2.5, ("carbon", 1));
        Quiet(2.6, 6);

        Assert.Equal(
            [
                (2.0, "nickel at 50 percent. 50 of 100."),
                (2.0, "iron at 25 percent. 25 of 100."),
                (4.5, "carbon is full. 100 of 100."),
            ],
            _said);
    }

    [Fact]
    public void PrimingClearsWhatIsWaitingAndSaysNothing()
    {
        Holding(("iron", 24, 100), ("nickel", 49, 100));

        Tick(0, ("iron", 1));
        Examine(0.1, priming: true, ("nickel", 1));
        Quiet(0.2, 4);

        Assert.Empty(_said);
    }

    [Theory]
    [InlineData(1.8)]
    [InlineData(3)]
    [InlineData(60)]
    public void LinesWaitingWhileTheCalloutWasOffAreDroppedAndNewOnesAreSaid(double backOnAt)
    {
        Holding(("iron", 24, 100), ("nickel", 49, 100));

        Tick(0, ("iron", 1));
        Tick(backOnAt, ("nickel", 1));
        Quiet(backOnAt + 0.1, backOnAt + 3);

        Assert.Equal(["nickel at 50 percent. 50 of 100."], Texts);
    }

    private IEnumerable<string> Texts => _said.Select(line => line.Text);

    private void Holding(params (string Name, int Count, int Capacity)[] materials)
    {
        foreach (var (name, _, capacity) in materials)
        {
            _capacities[name] = capacity;
        }

        var raw = string.Join(",", materials
            .Where(material => material.Count > 0)
            .Select(material => $$"""{"Name":"{{material.Name}}","Name_Localised":"{{material.Name}}","Count":{{material.Count}}}"""));

        _store.Apply(Event(
            $$"""{"timestamp":"3311-01-01T00:00:00Z","event":"Materials","Raw":[{{raw}}],"Manufactured":[],"Encoded":[]}"""));
    }

    private void Tick(double at, params (string Name, int Count)[] collected) => Examine(at, priming: false, collected);

    /// <summary>Ticks with nothing on them, a tenth of a second apart, both ends included.</summary>
    private void Quiet(double from, double to)
    {
        for (var tenth = (int)Math.Round(from * 10); tenth <= (int)Math.Round(to * 10); tenth++)
        {
            Tick(tenth / 10.0);
        }
    }

    private void Examine(double at, bool priming, params (string Name, int Count)[] collected)
    {
        var events = collected
            .Select(pickup => Event(
                $$"""{"timestamp":"3311-01-01T00:00:01Z","event":"MaterialCollected","Category":"Raw","Name":"{{pickup.Name}}","Name_Localised":"{{pickup.Name}}","Count":{{pickup.Count}}}"""))
            .ToArray();

        foreach (var journalEvent in events)
        {
            _store.Apply(journalEvent);
        }

        var context = new CalloutContext(
            Start.AddSeconds(at), priming, _store.Active, GameStatus.Unknown, NavRoute.None, events);

        _said.AddRange(_callout.Examine(context).Select(line => (at, line.Text)));
    }

    private static JournalEvent Event(string json)
    {
        Assert.True(JournalEvent.TryParse(json, NullLogger.Instance, out var journalEvent));
        return journalEvent!;
    }
}
