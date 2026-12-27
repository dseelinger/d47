using D47.Core.Knowledge;
using Xunit;

namespace D47.Core.Tests.Knowledge;

/// <summary>The material dialog's How to obtain steps, best first, ending in the table's other origins (#472).</summary>
public class HowToObtainLeadsWithTheFastestSiteTests
{
    private static IReadOnlyList<string> Steps(string symbol) =>
        [.. FarmingAdvice.HowToObtain(MaterialCatalogue.Find(symbol)!).Select(step => step.Text)];

    [Fact]
    public void PoloniumLeadsWithItsShardSite()
    {
        var steps = Steps("polonium");

        Assert.StartsWith("Shards — HIP 36601 C 1 a, -57.4599, 126.9543.", steps[0], StringComparison.Ordinal);
        Assert.Contains("Longest jump on the confirmed route: 45.74 ly.", steps[0], StringComparison.Ordinal);
    }

    [Fact]
    public void ASiteStepCarriesItsSiteAndOtherStepsCarryNone()
    {
        var steps = FarmingAdvice.HowToObtain(MaterialCatalogue.Find("polonium")!);

        Assert.Equal("HIP 36601", steps[0].Site?.System);
        Assert.Contains(steps.Skip(1), step => step.Text.StartsWith("Otherwise: ", StringComparison.Ordinal));
        Assert.All(steps.Where(step => step.Text.StartsWith("Otherwise: ", StringComparison.Ordinal)), step => Assert.Null(step.Site));
    }

    [Fact]
    public void SeleniumLeadsWithItsBrainTrees()
    {
        Assert.StartsWith("Brain trees — HR 3230 3 a a", Steps("selenium")[0], StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("polonium")]
    [InlineData("ruthenium")]
    [InlineData("tellurium")]
    [InlineData("technetium")]
    [InlineData("yttrium")]
    [InlineData("antimony")]
    [InlineData("selenium")]
    public void EveryGradeFourRawLeadsWithAFarmingSite(string symbol)
    {
        var material = MaterialCatalogue.Find(symbol)!;
        var site = FarmingSites.FastestFor(material.Line)!;

        Assert.Equal(symbol, site.MaterialSymbol);
        Assert.Contains($"{site.System} {site.Body}", Steps(symbol)[0], StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("manganese", "HIP 36601 C 1 d", "Trade down: 1 Ruthenium for 9 Manganese.")]
    [InlineData("zirconium", "Outotz LS-K d8-3 B 5 c", "Trade down: 1 Antimony for 9 Zirconium.")]
    public void ARawTheBrainTreesYieldLeadsWithThemThenTheGroupsShards(string symbol, string shards, string trade)
    {
        var steps = Steps(symbol);

        Assert.Equal("Brain trees — HR 3230 3 a a, 45.66, -30.49. No relog needed to fill up on Selenium.", steps[0]);
        Assert.StartsWith("Shards — " + shards, steps[1], StringComparison.Ordinal);
        Assert.Equal(trade, steps[2]);
        Assert.StartsWith("Otherwise: ", steps[3], StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("manganese")]
    [InlineData("zirconium")]
    public void FindMaterialNamesTheBrainTreesFirstAndOffersThemForCopyThat(string symbol)
    {
        var (report, system) = FarmingAdvice.For(MaterialCatalogue.Find(symbol)!, null);
        var lines = report.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        Assert.StartsWith("General: ", lines[0], StringComparison.Ordinal);
        Assert.StartsWith("Fastest: HR 3230 3 a a, brain trees", lines[1], StringComparison.Ordinal);
        Assert.Contains("Farm ", lines[2], StringComparison.Ordinal);
        Assert.Equal("HR 3230", system);
    }

    private const string NearerTechnetium =
        "Nearer, for a small amount: HR 3230 3 a a, brain trees, -11.1265, 60.382. Slower to collect than the shards.";

    [Fact]
    public void TechnetiumLeadsWithTheShardsThenTheNearerBrainTrees()
    {
        var steps = FarmingAdvice.HowToObtain(MaterialCatalogue.Find("technetium")!);

        Assert.StartsWith("Shards — HIP 36601 C 5 a", steps[0].Text, StringComparison.Ordinal);
        Assert.Equal(NearerTechnetium, steps[1].Text);
        Assert.Equal("HR 3230", steps[1].Site?.System);
        Assert.Equal("-11.1265, 60.382", steps[1].Site?.Coordinates);
    }

    [Fact]
    public void FindMaterialNamesTheNearerTechnetiumSiteAndStillCopiesTheFastest()
    {
        var (report, system) = FarmingAdvice.For(MaterialCatalogue.Find("technetium")!, null);
        var lines = report.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        Assert.StartsWith("Fastest: HIP 36601 C 5 a", lines[1], StringComparison.Ordinal);
        Assert.Equal(NearerTechnetium, lines[2]);
        Assert.Equal("HIP 36601", system);
    }

    [Fact]
    public void NoOtherMaterialNamesANearerSite()
    {
        Assert.All(
            MaterialCatalogue.All.Where(entry => entry.Symbol != "technetium"),
            entry =>
            {
                Assert.DoesNotContain("Nearer, ", FarmingAdvice.For(entry, null).Report, StringComparison.Ordinal);
                Assert.DoesNotContain(FarmingAdvice.HowToObtain(entry), step => step.Text.StartsWith("Nearer, ", StringComparison.Ordinal));
            });
    }

    [Fact]
    public void ALowerRawNamesTheSiteThenTheTradeDown()
    {
        var steps = Steps("mercury");

        Assert.Contains("HIP 36601 C 1 a", steps[0], StringComparison.Ordinal);
        Assert.StartsWith("Trade down: ", steps[1], StringComparison.Ordinal);
        Assert.Contains("Polonium for", steps[1], StringComparison.Ordinal);
        Assert.EndsWith("Mercury.", steps[1], StringComparison.Ordinal);
    }

    [Fact]
    public void AManufacturedMaterialLeadsWithWhatToSearchFor()
    {
        Assert.Equal(
            "High Grade Emission — search for Independent or Alliance · War or Civil War, listed as active · population over 1,000,000 · 10 or more bodies · furthest body at least 20,000 ls · reported in the last 3 days.",
            Steps("militarygradealloys")[0]);
    }

    [Fact]
    public void AMaterialFoundByAllegianceAloneNamesNoReportAge()
    {
        Assert.Equal(
            "High Grade Emission — search for Empire · population over 1,000,000 · 10 or more bodies · furthest body at least 20,000 ls.",
            Steps("imperialshielding")[0]);
    }

    [Fact]
    public void DavsHopeComesAfterTheTradeDown()
    {
        var lower = MaterialCatalogue.InLine(MaterialCatalogue.Find("militarygradealloys")!.Line)
            .First(entry => entry.Grade == 3);

        var steps = Steps(lower.Symbol);

        Assert.StartsWith("High Grade Emission", steps[0], StringComparison.Ordinal);
        Assert.StartsWith("Trade down: ", steps[1], StringComparison.Ordinal);
        Assert.StartsWith("Dav's Hope — Hyades Sector DR-V c2-23 A 5", steps[2], StringComparison.Ordinal);
    }

    [Fact]
    public void AManufacturedLineNoEmissionCarriesHasNoEmissionStep()
    {
        var uncarried = MaterialCatalogue.All
            .Where(entry => entry.Category == "Manufactured" && entry.Line is not null)
            .GroupBy(entry => entry.Line)
            .First(line => EmissionRules.Holding(line.OrderByDescending(entry => entry.Grade).First().Symbol) is null)
            .First();

        Assert.DoesNotContain(Steps(uncarried.Symbol), step => step.Contains("High Grade Emission", StringComparison.Ordinal));
    }

    [Fact]
    public void EveryEncodedMaterialLeadsWithJamesonCrashSite()
    {
        var encoded = MaterialCatalogue.All.Where(entry => entry.Category == "Encoded" && entry.Line is not null);

        Assert.All(encoded, entry =>
            Assert.StartsWith("Jameson crash site — HIP 12099 1 b", Steps(entry.Symbol)[0], StringComparison.Ordinal));
    }

    [Fact]
    public void TheTablesOtherOriginsComeLast()
    {
        Assert.Equal("Otherwise: Surface prospecting, Mission reward", Steps("polonium")[^1]);
    }
}
