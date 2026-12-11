using D47.Core.Knowledge;
using Xunit;

namespace D47.Core.Tests.Knowledge;

public class TheGuardianLogsAreReadForEachSiteTests
{
    private const string LogsTable = "# a comment\n"
        + "kind\tcategory\tnumber\tfirst\tsecond\n"
        + "ruin\tHistory\t9\tancientcasket\tancientcasket\n"
        + "structure\tBody Protectorate\t2\tancientorb\t\n";

    private const string SitesTable = "# a comment\n"
        + "kind\taddress\tbody\tlatitude\tlongitude\ttype\tlogs\n"
        + "ruin\t100\tExample 1 a\t10\t20\tBeta\tHistory 9;Language 4\n"
        + "ruin\t100\tExample 1 a\t10.04\t20\tAlpha\t\n"
        + "structure\t100\tExample 1 a\t-5.5\t179.99\tBowl\tBody Protectorate 2\n"
        + "ruin\t100\tExample 2 a\t-5.5\t179.99\tGamma\t\n";

    private static IReadOnlyList<GuardianLog> Logs() => GuardianLogs.Parse(new StringReader(LogsTable));

    private static IReadOnlyList<GuardianLogSite> Sites() => GuardianLogs.Parse(new StringReader(SitesTable), Logs());

    [Fact]
    public void ALogReadsItsKindAndItems()
    {
        Assert.Equal(
            [
                new GuardianLog(GuardianSiteKind.Ruin, "History", 9, "ancientcasket", "ancientcasket"),
                new GuardianLog(GuardianSiteKind.Structure, "Body Protectorate", 2, "ancientorb", null),
            ],
            Logs());
    }

    [Fact]
    public void ASiteReadsItsPositionTypeAndTheLogsTheTableHas()
    {
        var sites = Sites();

        Assert.Equal(4, sites.Count);
        Assert.Equal(("Beta", 10d, 20d), (sites[0].Type, sites[0].Latitude, sites[0].Longitude));
        Assert.Equal(Logs()[0], Assert.Single(sites[0].Logs));
        Assert.Empty(sites[1].Logs);
        Assert.Equal(GuardianSiteKind.Structure, sites[2].Kind);
        Assert.Equal(Logs()[1], Assert.Single(sites[2].Logs));
    }

    [Theory]
    [InlineData(10.015, "Beta")]
    [InlineData(10.025, "Alpha")]
    public void TheNearerOfTwoSitesOnOneBodyIsTheOneFound(double latitude, string type)
    {
        var found = GuardianLogs.Nearest(Sites(), GuardianSiteKind.Ruin, 100, "EXAMPLE 1 A", latitude, 20);

        Assert.Equal(type, found?.Type);
    }

    [Fact]
    public void APositionMoreThanThreeHundredthsOfADegreeFromEverySiteIsAtNone()
    {
        Assert.Null(GuardianLogs.Nearest(Sites(), GuardianSiteKind.Ruin, 100, "Example 1 a", 9.969, 20));
        Assert.NotNull(GuardianLogs.Nearest(Sites(), GuardianSiteKind.Ruin, 100, "Example 1 a", 9.971, 20));
    }

    [Fact]
    public void ASiteOfAnotherKindBodyOrSystemIsNotFound()
    {
        Assert.Null(GuardianLogs.Nearest(Sites(), GuardianSiteKind.Ruin, 100, "Example 1 a", -5.5, 179.99));
        Assert.Null(GuardianLogs.Nearest(Sites(), GuardianSiteKind.Structure, 100, "Example 1 b", -5.5, 179.99));
        Assert.Null(GuardianLogs.Nearest(Sites(), GuardianSiteKind.Ruin, 100, "Example 1 b", 10, 20));
        Assert.Null(GuardianLogs.Nearest(Sites(), GuardianSiteKind.Ruin, 101, "Example 1 a", 10, 20));
    }

    [Theory]
    [InlineData(-4.51, true)]
    [InlineData(-6.49, true)]
    [InlineData(-4.49, false)]
    [InlineData(-6.51, false)]
    public void AStructureIsFoundWithinOneDegreeAndNotBeyondIt(double latitude, bool found)
    {
        var site = GuardianLogs.Nearest(Sites(), GuardianSiteKind.Structure, 100, "Example 1 a", latitude, 179.99);

        Assert.Equal(found ? "Bowl" : null, site?.Type);
    }

    [Fact]
    public void NoTwoShippedStructureRowsOnABodyAreWithinTwoDegrees()
    {
        var structures = GuardianLogs.Sites.Where(site => site.Kind == GuardianSiteKind.Structure).ToList();

        Assert.All(structures, site => Assert.All(
            structures.Where(other => other != site && other.Address == site.Address
                && other.Body.Equals(site.Body, StringComparison.OrdinalIgnoreCase)),
            other => Assert.True(Apart(site, other) > 2, $"{site.Body} has two structure rows {Apart(site, other)} degrees apart")));
    }

    [Fact]
    public void ASiteAcrossTheDateLineIsFound()
    {
        var found = GuardianLogs.Nearest(Sites(), GuardianSiteKind.Ruin, 100, "Example 2 a", -5.5, -179.99);

        Assert.Equal("Gamma", found?.Type);
    }

    [Fact]
    public void EveryShippedSiteIsFoundAtItsOwnPosition()
    {
        Assert.NotEmpty(GuardianLogs.Sites);
        Assert.All(GuardianLogs.Sites, site =>
            Assert.Same(site, GuardianLogs.SiteAt(site.Kind, site.Address, site.Body, site.Latitude, site.Longitude)));
    }

    [Fact]
    public void EveryShippedSiteIsOnABodyTheGuardianSitesTableHas()
    {
        var bodies = GuardianSites.All.Select(site => (site.Address, site.Body)).ToHashSet();

        Assert.All(GuardianLogs.Sites, site => Assert.Contains((site.Address, site.Body), bodies));
    }

    [Fact]
    public void EveryShippedLogAndSiteLineIsARow()
    {
        Assert.Equal(Lines("D47.Core.GuardianLogs").Count, GuardianLogs.All.Count);

        var lines = Lines("D47.Core.GuardianLogSites");

        Assert.Equal(lines.Count, GuardianLogs.Sites.Count);
        Assert.Equal(
            lines.Sum(line => line.Split('\t')[6].Split(';', StringSplitOptions.RemoveEmptyEntries).Length),
            GuardianLogs.Sites.Sum(site => site.Logs.Count));
    }

    [Fact]
    public void EveryItemAShippedLogNeedsIsAMaterial()
    {
        var symbols = MaterialCatalogue.All.Select(material => material.Symbol).ToHashSet(StringComparer.OrdinalIgnoreCase);

        Assert.All(GuardianLogs.All, log =>
        {
            Assert.Contains(log.First, symbols);
            Assert.True(log.Second is null || symbols.Contains(log.Second), log.Second);
        });
    }

    private static double Apart(GuardianLogSite one, GuardianLogSite other)
    {
        var (first, second) = (double.DegreesToRadians(one.Latitude), double.DegreesToRadians(other.Latitude));
        var cosine = (Math.Sin(first) * Math.Sin(second))
            + (Math.Cos(first) * Math.Cos(second) * Math.Cos(double.DegreesToRadians(other.Longitude - one.Longitude)));

        return double.RadiansToDegrees(Math.Acos(Math.Clamp(cosine, -1, 1)));
    }

    private static List<string> Lines(string resource)
    {
        using var stream = typeof(GuardianLogs).Assembly.GetManifestResourceStream(resource)!;
        using var reader = new StreamReader(stream);

        return [.. reader.ReadToEnd().Split('\n').Where(line => line.Length > 0 && line[0] != '#' && !line.StartsWith("kind\t", StringComparison.Ordinal))];
    }
}
