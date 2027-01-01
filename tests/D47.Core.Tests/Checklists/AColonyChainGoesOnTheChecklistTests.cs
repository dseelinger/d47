using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Checklists;
using D47.Core.Journal;
using D47.Core.Tests.Journal;
using D47.Core.Tests.Knowledge;
using Xunit;

namespace D47.Core.Tests.Checklists;

/// <summary>A colony chain proposes one line per claim, each ticked by that system's primary port (#3093).</summary>
public class AColonyChainGoesOnTheChecklistTests
{
    private const string Commander =
        """{"timestamp":"2026-10-01T09:00:00Z","event":"Commander","FID":"F1","Name":"Jameson"}""";

    private readonly MemoryInstall _install = new();

    private readonly SphereGalaxy _galaxy = new();

    [Fact]
    public async Task AChainMakesOneProposalWithALineAndAWatchPerClaimInOrder()
    {
        AddLine();
        var (game, checklists) = Started();

        var said = await AskAsync(game, checklists, add: true);

        var waiting = Assert.Single(checklists.Proposals.Pending);
        Assert.Equal("Add 2 colony claims to the custom list, each ticked when the primary port is finished", waiting.Summary);
        Assert.Contains(waiting.Summary + "? Say \"accept the proposal\"", said, StringComparison.Ordinal);

        checklists.Accept();

        Assert.Equal(
            [
                ("Claim Mine from Home and finish its primary port", ChecklistWatchKind.PrimaryPort, "Mine"),
                ("Claim Target from Mine and finish its primary port", ChecklistWatchKind.PrimaryPort, "Target"),
            ],
            checklists.Document.Items.Select(item => (item.Text, item.Watch!.Kind, item.Watch.Subject)));
        Assert.All(checklists.Document.Items, item => Assert.Equal(ChecklistScope.Universal, item.Scope));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(null)]
    public async Task WithoutTheFlagNothingIsProposed(bool? add)
    {
        AddLine();
        var (game, checklists) = Started();

        await AskAsync(game, checklists, add);

        Assert.Empty(checklists.Proposals.Pending);
    }

    [Fact]
    public async Task WhereNoChainIsFoundNothingIsProposed()
    {
        var (game, checklists) = Started();

        await AskAsync(game, checklists, add: true);

        Assert.Empty(checklists.Proposals.Pending);
    }

    [Fact]
    public void ALineStaysOpenAfterTheClaimAndTicksWhenItsPortIsFinished()
    {
        var (game, checklists) = Started();
        Accept(checklists, "Home", "Mine", "Target");

        Apply(game, checklists, Claim("Mine"));
        Apply(game, checklists, Arrive("Mine"));
        Apply(game, checklists, Depot(complete: false));
        Assert.All(checklists.Document.Items, item => Assert.Equal(ChecklistState.Open, item.State));

        Apply(game, checklists, Depot(complete: true));

        Assert.Equal([ChecklistState.Done, ChecklistState.Open], checklists.Document.Items.Select(item => item.State));
        Assert.Equal(
            "Ticked \"Claim Mine from Home and finish its primary port\": the primary port in Mine is finished.",
            Assert.Single(checklists.Drain()).Text);
    }

    [Fact]
    public void AFinishedPortInAnotherSystemDoesNotTickTheLine()
    {
        var (game, checklists) = Started();
        Accept(checklists, "Home", "Col 285 Sector AB-C d1-23");

        // The same letters and digits with the hyphen moved.
        Apply(game, checklists, Arrive("Col 285 Sector AB-C d12-3"));
        Apply(game, checklists, Depot(complete: true));

        Assert.Equal(ChecklistState.Open, Assert.Single(checklists.Document.Items).State);
    }

    [Fact]
    public void APortTicksALineThatSpellsItsSystemWithSpaces()
    {
        var (game, checklists) = Started();
        Accept(checklists, "Home", "col 285 sector ab c d1 23");

        Apply(game, checklists, Arrive("Col 285 Sector AB-C d1-23"));
        Apply(game, checklists, Depot(complete: true));

        Assert.Equal(ChecklistState.Done, Assert.Single(checklists.Document.Items).State);
    }

    [Fact]
    public void APortFinishedWhileD47WasClosedTicksFromHistoryAfterASaveAndALoad()
    {
        var (_, before) = Started();
        Accept(before, "Home", "Mine");

        var history = JournalScript.State(Commander, Claim("Mine"), Arrive("Mine"), Depot(complete: true)).Colonisation;
        var (_, after) = Started(new GameStateStore { RestoreColonisation = _ => history });

        Assert.Empty(after.List.Problems);
        var line = Assert.Single(after.Document.Items);
        Assert.Equal(ChecklistWatchKind.PrimaryPort, line.Watch!.Kind);
        Assert.Equal("Mine", line.Watch.Subject);
        Assert.Equal(ChecklistState.Done, line.State);
    }

    [Fact]
    public void AWatchSurvivesASaveAndALoad()
    {
        var (_, before) = Started();
        Accept(before, "Home", "Mine");

        var (_, after) = Started();

        var line = Assert.Single(after.Document.Items);
        Assert.Equal(Assert.Single(before.Document.Items).Watch, line.Watch);
        Assert.Equal(ChecklistState.Open, line.State);
    }

    [Fact]
    public void ASystemWhoseLineIsOpenIsNotProposedAgain()
    {
        var (_, checklists) = Started();
        Accept(checklists, "Home", "Mine");

        var said = checklists.ProposeColonyChain("Home", ["mine", "Target"]);

        Assert.Equal(
            "Claim Target from mine and finish its primary port",
            Assert.Single(Assert.Single(checklists.Proposals.Pending).Items).Text);
        Assert.EndsWith(" 1 claim is already open on the list.", said, StringComparison.Ordinal);

        checklists.Accept();

        Assert.Equal(
            "Every claim in this chain is already open on your checklist.",
            checklists.ProposeColonyChain("Home", ["Mine", "Target"]));
        Assert.Empty(checklists.Proposals.Pending);
    }

    [Fact]
    public void ATickedLineIsProposedAgain()
    {
        var (_, checklists) = Started();
        Accept(checklists, "Home", "Mine");
        checklists.Complete(Assert.Single(checklists.Document.Items).Id);

        checklists.ProposeColonyChain("Home", ["Mine"]);

        Assert.Single(checklists.Proposals.Pending);
    }

    [Fact]
    public void TheFirstTwentyAreProposedAndTheRestAreCounted()
    {
        var (_, checklists) = Started();
        string[] chain = [.. Enumerable.Range(1, 23).Select(link => $"Link {link}")];

        var said = checklists.ProposeColonyChain("Home", chain);

        var waiting = Assert.Single(checklists.Proposals.Pending);
        Assert.Equal(chain.Take(20), waiting.Items.Select(item => item.Watch!.Subject));
        Assert.StartsWith("Add the first 20 of 23 colony claims to the custom list", waiting.Summary, StringComparison.Ordinal);
        Assert.EndsWith(" I propose at most 20 at a time, so the last 3 were left off.", said, StringComparison.Ordinal);

        checklists.Accept();
        checklists.ProposeColonyChain("Home", chain);

        Assert.Equal(
            "Claim Link 21 from Link 20 and finish its primary port",
            Assert.Single(checklists.Proposals.Pending).Items[0].Text);
    }

    [Theory]
    [InlineData(3, null)]
    [InlineData(null, "Sol")]
    public void APrimaryPortTakesNoPlaceOrQuantity(int? quantity, string? place)
    {
        var watch = new ChecklistWatch(ChecklistWatchKind.PrimaryPort, "Mine")
        {
            Quantity = quantity,
            Place = place,
            Since = DateTimeOffset.UnixEpoch,
        };

        Assert.Contains(
            "neither",
            ChecklistValidation.WatchProblem("The line", ChecklistItemKind.Authored, watch) ?? string.Empty,
            StringComparison.Ordinal);
    }

    [Fact]
    public void TheLineSaysWhatItWaitsFor() =>
        Assert.Equal(
            "Ticks when the primary port in Mine is finished",
            ChecklistWatching.Describe(new ChecklistWatch(ChecklistWatchKind.PrimaryPort, "Mine")));

    /// <summary>Only the chain sets this watch, so the model cannot name it.</summary>
    [Fact]
    public async Task TheModelCannotSetThisWatchOnALine()
    {
        var surface = TestSurface.For(_install);

        var result = await surface.Registry.InvokeAsync(
            "add_to_checklist",
            new ToolArguments(new Dictionary<string, string>
            {
                ["text"] = "Finish the port",
                ["tick_when"] = "primary_port",
                ["subject"] = "Mine",
            }),
            TestContext.Current.CancellationToken);

        Assert.True(result.IsError);
        Assert.Empty(surface.ChecklistService.Proposals.Pending);
        Assert.Null(TypedLineWatch.Read("primary_port | Mine"));
    }

    /// <summary>Home, then Mine, then Target, each 14 light years from the last.</summary>
    private void AddLine()
    {
        _galaxy.Add("Home", 0, population: 1_000);
        _galaxy.Add("Mine", 14);
        _galaxy.Add("Target", 28);
    }

    private async Task<string> AskAsync(GameStateStore game, ChecklistService checklists, bool? add)
    {
        var arguments = new Dictionary<string, string>(StringComparer.Ordinal) { ["to"] = "Target" };

        if (add is { } wanted)
        {
            arguments["add_to_checklist"] = wanted ? "true" : "false";
        }

        var result = await CapabilityRegistry
            .Build([ColonisationCapability.Create(() => game.Active, _galaxy, checklists: checklists)])
            .InvokeAsync(
                ColonisationCapability.PlanChainTool,
                new ToolArguments(arguments),
                TestContext.Current.CancellationToken);

        Assert.False(result.IsError, result.Content);
        return result.Content;
    }

    private static void Accept(ChecklistService checklists, string start, params string[] claims)
    {
        checklists.ProposeColonyChain(start, claims);
        checklists.Accept();
        Assert.Equal(claims.Length, checklists.Document.Items.Count);
    }

    private (GameStateStore Game, ChecklistService Checklists) Started(GameStateStore? store = null)
    {
        var game = store ?? new GameStateStore();
        game.Apply(JournalScript.Parse(Commander));
        var checklists = TestSurface.Checklists(_install.Paths, game);
        checklists.Poll(announce: false);
        return (game, checklists);
    }

    private static void Apply(GameStateStore game, ChecklistService checklists, string json)
    {
        var journalEvent = JournalScript.Parse(json);
        game.Apply(journalEvent);
        checklists.Poll(events: [journalEvent]);
    }

    private static string Claim(string system) =>
        $$"""{"timestamp":"2026-10-01T12:00:00Z","event":"ColonisationSystemClaim","StarSystem":"{{system}}","SystemAddress":2}""";

    private static string Arrive(string system) =>
        $$"""{"timestamp":"2026-10-01T12:30:00Z","event":"Location","StarSystem":"{{system}}","SystemAddress":2,"Docked":false}""";

    private static string Depot(bool complete) =>
        $$"""
        {"timestamp":"2026-10-02T12:00:00Z","event":"ColonisationConstructionDepot","MarketID":77,"ConstructionProgress":0.5,
         "ConstructionComplete":{{(complete ? "true" : "false")}},"ConstructionFailed":false,"ResourcesRequired":[]}
        """;
}
