using D47.Core.Checklists;
using D47.Core.Ships;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Ships;

/// <summary>Removing the engineering from a slot's plan keeps its module, and leaves no empty plan where it names none (#3035).</summary>
public class RemovingAPlansEngineeringKeepsItsModuleTests
{
    private readonly ShipPlanService _ships;
    private readonly ChecklistService _checklists;
    private readonly string _build;

    public RemovingAPlansEngineeringKeepsItsModuleTests()
    {
        var install = new MemoryInstall();
        var files = new MemoryFileSystem();

        _checklists = new ChecklistService(
            new ChecklistStore(Path.Combine(install.Root, "checklist.json"), files, NullLogger<ChecklistStore>.Instance),
            new ChecklistProposalStore(Path.Combine(install.Root, "checklist-proposals.json"), files, NullLogger<ChecklistProposalStore>.Instance),
            () => null);

        _ships = new ShipPlanService(
            new ShipBuildStore(Path.Combine(install.Root, "ships.json"), files, NullLogger<ShipBuildStore>.Instance),
            _checklists,
            () => null);

        _build = _ships.BuildFor(12, "python", "Bad Idea").Id;
    }

    private SlotPlan? Plan(string slot) => _ships.BuildFor(12, "python").For(slot);

    [Fact]
    public void TheModuleVariantAndPriorityStay()
    {
        _ships.Plan(_build, new SlotPlan("PowerPlant", "Armoured", 3, "Thermal Spread", "Power Plant") { Variant = "int_powerplant_size7_class5", Priority = 2 });

        Assert.True(_ships.ClearEngineering(_build, "PowerPlant"));

        Assert.Equal(new SlotPlan("PowerPlant", Module: "Power Plant") { Variant = "int_powerplant_size7_class5", Priority = 2 }, Plan("PowerPlant"));
    }

    [Fact]
    public void APlanOfOnlyEngineeringGoesWhole()
    {
        _ships.Plan(_build, new SlotPlan("MainEngines", "Dirty Drive Tuning", 5));

        Assert.True(_ships.ClearEngineering(_build, "MainEngines"));

        Assert.Null(Plan("MainEngines"));
    }

    [Fact]
    public void APlanWithNoEngineeringAndASlotWithNoPlanAreLeftAlone()
    {
        _ships.Plan(_build, new SlotPlan("PowerPlant", Module: "Power Plant"));

        Assert.False(_ships.ClearEngineering(_build, "PowerPlant"));
        Assert.False(_ships.ClearEngineering(_build, "MainEngines"));
        Assert.NotNull(Plan("PowerPlant"));
    }

    [Fact]
    public void WhatTheSlotPutOnTheChecklistStays()
    {
        _ships.Plan(_build, new SlotPlan("MainEngines", "Dirty Drive Tuning", 5));
        _ships.Promote(_build);
        var before = _checklists.Document.Items.Count;

        _ships.ClearEngineering(_build, "MainEngines");

        Assert.NotEqual(0, before);
        Assert.Equal(before, _checklists.Document.Items.Count);
    }
}
