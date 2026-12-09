using D47.Core.Checklists;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Loadout;
using D47.Core.Ships;
using D47.Core.Tests.Conversation;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Ships;

public class ARemovedModuleIsKeptByNameButNeverOfferedTests
{
    private const string Scanner = "hpt_crimescanner_size0_class5";
    private const string Sentence = "Frontier removed the Kill Warrant Scanner from the game, so I left it out.";

    private static readonly SlotPlan Planned =
        new("TinyHardpoint1", Module: "Kill Warrant Scanner") { Variant = Scanner };

    private static ShipBuild Python(params SlotPlan[] plans)
    {
        var install = new MemoryInstall();
        var checklists = new ChecklistService(
            new ChecklistStore(Path.Combine(install.Root, "checklist.json"), new MemoryFileSystem(), NullLogger<ChecklistStore>.Instance),
            new ChecklistProposalStore(
                Path.Combine(install.Root, "checklist-proposals.json"),
                new MemoryFileSystem(),
                NullLogger<ChecklistProposalStore>.Instance),
            () => (CommanderGameState?)null);
        var ships = new ShipPlanService(
            new ShipBuildStore(Path.Combine(install.Root, "ships.json"), new MemoryFileSystem(), NullLogger<ShipBuildStore>.Instance),
            checklists,
            () => (CommanderGameState?)null);
        var build = ships.Intend("python")!;

        foreach (var plan in plans)
        {
            ships.Plan(build.Id, plan);
        }

        return ships.Store.Find(build.Id)!;
    }

    private static (ShipPlanAdvisor Advisor, ScriptedReplies Model) Advisor(params string[] replies)
    {
        var model = new ScriptedReplies(replies);

        return (new ShipPlanAdvisor(() => model, () => "high-model", () => null, () => null, () => null, null, null, NullLogger.Instance), model);
    }

    [Fact]
    public void NoSlotOfAnyHullOffersIt()
    {
        var utility = EliteSpecifications.Ships
            .SelectMany(ship => EliteSpecifications.Slots(ship.Symbol))
            .Where(slot => slot.Kind == ShipSlotKind.Utility)
            .ToList();

        Assert.NotEmpty(utility);
        Assert.All(utility, slot => Assert.DoesNotContain(
            EliteSpecifications.ModulesFor(slot),
            module => module.Symbol.StartsWith("hpt_crimescanner_", StringComparison.OrdinalIgnoreCase)));
    }

    [Fact]
    public void AStoredPlanStillNamesItAndBuysNothingForIt()
    {
        var build = Python(Planned);

        var purchases = ShipPlanService.ToBuy(build, null);

        Assert.Contains("Kill Warrant Scanner", build.For("TinyHardpoint1")!.Describe(), StringComparison.Ordinal);
        Assert.DoesNotContain(purchases.Items, purchase => purchase.Slot is not null);
        Assert.Equal("Kill Warrant Scanner", Assert.Single(purchases.Removed));
        Assert.Equal(
            ShipPurchasePrice.Of(ShipPlanService.ToBuy(Python(), null)).Total,
            ShipPurchasePrice.Of(purchases).Total);
    }

    [Fact]
    public void APlanWithOnlyTheNameIsLeftOutToo()
    {
        var purchases = ShipPlanService.ToBuy(Python(new SlotPlan("TinyHardpoint1", Module: "Kill Warrant Scanner")), null);

        Assert.DoesNotContain(purchases.Items, purchase => purchase.Slot is not null);
        Assert.Equal("Kill Warrant Scanner", Assert.Single(purchases.Removed));
    }

    [Theory]
    [InlineData(Scanner)]
    [InlineData(null)]
    public void ItsLineIsNotCopiedToAnotherSlot(string? variant)
    {
        var from = EliteSpecifications.Slot("python", "TinyHardpoint1")!;
        var to = EliteSpecifications.Slot("python", "TinyHardpoint2")!;

        Assert.Null(SlotCopy.Resolve(Planned with { Variant = variant }, from, to));
    }

    [Fact]
    public void ItsSlotCostsNoBlueprint()
    {
        var build = Python(Planned with { Blueprint = "Long Range", Grade = 5 });

        var report = PlanGap.Of([build], [], null);

        Assert.Equal(0, report.Plans);
        Assert.Empty(report.Ledgers);
    }

    [Fact]
    public async Task TheCostAnswerSaysItWasLeftOutOncePerModule()
    {
        var (advisor, model) = Advisor("""{"kind":"question","reply":"Nothing for it."}""");
        var build = Python(Planned, Planned with { Slot = "TinyHardpoint2" });

        await advisor.AdviseAsync(build, [], "what will this cost", TestContext.Current.CancellationToken);

        Assert.Equal(2, model.Requests[0].Split(Sentence).Length);
    }

    [Fact]
    public async Task AMustHaveNamingItIsDroppedAsRemovedFromTheGame()
    {
        var (advisor, _) = Advisor(
            """{"kind":"goal","goal":{"mode":"only","target":"exploration","mustHaves":["Kill Warrant Scanner"]}}""",
            """{"reply":"Range is up."}""");

        var advice = await advisor.AdviseAsync(Python(), [], "range, with a kill warrant scanner", TestContext.Current.CancellationToken);

        Assert.Empty(advice.Goal!.MustHaves);
        Assert.Equal("Kill Warrant Scanner", Assert.Single(advice.Dropped));
        Assert.Contains(Sentence, advice.Reply, StringComparison.Ordinal);
        Assert.DoesNotContain("not in my module table", advice.Reply, StringComparison.Ordinal);
    }
}
