using D47.Core.Knowledge;
using Xunit;

namespace D47.Core.Tests.Knowledge;

public class AModuleFrontierRemovedKeepsItsNameButNoEngineeringTests
{
    private static readonly string[] KillWarrantScanners =
        [.. Enumerable.Range(1, 5).Select(rating => $"hpt_crimescanner_size0_class{rating}")];

    private static HashSet<string> RemovedNames() =>
        [.. EliteSpecifications.Modules
            .GroupBy(module => module.Name, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.All(module => module.Entitlement == "removed"))
            .Select(group => group.Key)];

    [Fact]
    public void EveryKillWarrantScannerIsRemovedAndStillNamed()
    {
        var scanners = EliteSpecifications.Modules
            .Where(module => module.Symbol.StartsWith("hpt_crimescanner_", StringComparison.OrdinalIgnoreCase))
            .ToList();

        Assert.Equal(5, scanners.Count);
        Assert.All(scanners, module => Assert.Equal("removed", module.Entitlement));
        Assert.Contains("Kill Warrant Scanner", EliteSpecifications.ModuleName("hpt_crimescanner_size0_class5"));
    }

    [Fact]
    public void NoBlueprintIsForARemovedModule()
    {
        var removed = RemovedNames();

        Assert.Contains("Kill Warrant Scanner", removed);
        Assert.DoesNotContain(
            BlueprintCatalogue.All,
            blueprint => removed.Contains(blueprint.Module));
    }

    [Fact]
    public void NoEngineerListsARemovedModule()
    {
        var removed = RemovedNames();

        Assert.DoesNotContain(
            EngineerDirectory.All.SelectMany(engineer => engineer.Specialities),
            speciality => removed.Contains(speciality.Kind));
    }

    [Fact]
    public void TheFreeBasicDiscoveryScannerIsNotRemoved()
    {
        Assert.NotEqual("removed", EliteSpecifications.Module("int_stellarbodydiscoveryscanner_standard_free")?.Entitlement);
    }
}
