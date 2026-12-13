using D47.Core.Checklists;
using D47.Core.Journal;
using D47.Core.Ships;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Ships;

/// <summary>An owned ship's plan carries the name the journal last gave that ship.</summary>
public class ARenamedShipRenamesItsPlanTests
{
    private const int Ship = 12;

    private readonly MemoryFileSystem _files = new();

    private readonly string _root = new MemoryInstall().Root;

    private (GameStateStore Game, ShipPlanService Ships) Set(string? name)
    {
        var game = new GameStateStore();

        game.Apply(Event("""{"timestamp":"2026-08-18T09:00:00Z","event":"Commander","FID":"F1","Name":"Jameson"}"""));
        game.Apply(Loadout(name));

        var root = _root;
        var checklists = new ChecklistService(
            new ChecklistStore(Path.Combine(root, "checklist.json"), _files, NullLogger<ChecklistStore>.Instance),
            new ChecklistProposalStore(
                Path.Combine(root, "checklist-proposals.json"),
                _files,
                NullLogger<ChecklistProposalStore>.Instance),
            () => game.Active);

        var ships = new ShipPlanService(
            new ShipBuildStore(Path.Combine(root, "ships.json"), _files, NullLogger<ShipBuildStore>.Instance),
            checklists,
            () => game.Active);

        ships.BuildFor(Ship, "python", name);
        return (game, ships);
    }

    [Fact]
    public void ARenameInGameIsSavedOnTheBuild()
    {
        var (game, ships) = Set("Mule");

        game.Apply(Event($$"""{"timestamp":"2026-08-18T09:10:00Z","event":"SetUserShipName","ShipID":{{Ship}},"UserShipName":"Packhorse","UserShipId":"PK-01"}"""));
        ships.DropGone([]);

        Assert.Equal("Packhorse", ships.ForShip(Ship)!.Name);
        Assert.Contains("Packhorse (", ships.ForShip(Ship)!.Describe());
        Assert.Contains("Packhorse", _files.ReadText(Path.Combine(_root, "ships.json")));
    }

    [Fact]
    public void AStaleNameIsCorrectedWithNoNewEvent()
    {
        var (game, ships) = Set("Mule");

        game.Apply(Loadout("Packhorse"));
        ships.DropGone([]);

        Assert.Equal("Packhorse", ships.ForShip(Ship)!.Name);
    }

    [Fact]
    public void AClearedNameClearsThePlansName()
    {
        var (game, ships) = Set("Mule");

        game.Apply(Event($$"""{"timestamp":"2026-08-18T09:10:00Z","event":"SetUserShipName","ShipID":{{Ship}},"UserShipName":"","UserShipId":"PK-01"}"""));
        ships.DropGone([]);

        Assert.Null(ships.ForShip(Ship)!.Name);
    }

    [Fact]
    public void AShipWithNoLoadoutSeenKeepsTheNameItWasGiven()
    {
        var (_, ships) = Set("Mule");
        var game = new GameStateStore();

        game.Apply(Event("""{"timestamp":"2026-08-18T09:00:00Z","event":"Commander","FID":"F1","Name":"Jameson"}"""));

        var other = new ShipPlanService(ships.Store, new ChecklistService(
            new ChecklistStore("c.json", _files, NullLogger<ChecklistStore>.Instance),
            new ChecklistProposalStore("p.json", _files, NullLogger<ChecklistProposalStore>.Instance),
            () => game.Active), () => game.Active);

        other.DropGone([]);

        Assert.Equal("Mule", other.ForShip(Ship)!.Name);
    }

    private static JournalEvent Loadout(string? name) => Event(
        $$"""{"timestamp":"2026-08-18T09:05:00Z","event":"Loadout","Ship":"python","ShipID":{{Ship}},"ShipName":"{{name}}","Modules":[{"Slot":"MainEngines","Item":"int_engine_size5_class5","On":true}]}""");

    private static JournalEvent Event(string json)
    {
        Assert.True(JournalEvent.TryParse(json, NullLogger.Instance, out var parsed));
        return parsed!;
    }
}
