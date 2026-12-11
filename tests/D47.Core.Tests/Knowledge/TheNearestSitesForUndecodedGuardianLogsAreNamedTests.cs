using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Knowledge;

/// <summary>The Commander asks where the remaining Guardian logs are (#2828).</summary>
public sealed class TheNearestSitesForUndecodedGuardianLogsAreNamedTests
{
    private static readonly RamTahMissions Neither = default;

    private static readonly RamTahMissions RuinsLive = new(Ruins: true, Logs: false);

    private static readonly RamTahMissions Both = new(Ruins: true, Logs: true);

    /// <summary>A body with two ruins and a Fistbump structure.</summary>
    private static readonly GuardianSite Crowded = GuardianSites.All.Single(site => site.Body == "HIP 39768 A 14 f");

    private readonly GuardianLogStore _store =
        new("guardian-logs.json", new MemoryInstall().Files, NullLogger<GuardianLogStore>.Instance);

    [Theory]
    [InlineData("where are the logs I still need", null)]
    [InlineData("nearest site for History logs", "History")]
    [InlineData("nearest site for Civil War logs", "Civil War")]
    public void ThePhraseReachesTheToolWithNoModel(string said, string? category)
    {
        var router = TestSurface.For(new MemoryInstall()).Router;

        Assert.Null(router.MatchSetting(said));
        var match = router.MatchToolCommand(said);

        Assert.NotNull(match);
        Assert.Equal(GuardianLogsCapability.NearbyTool, match.ToolName);
        Assert.Equal(category, match.Arguments.TryGetString("category", out var named) ? named : null);
    }

    [Fact]
    public async Task ABodyWithMoreThanOneSiteIsSaidOnceWithEachCount()
    {
        var said = (await Ask(Neither, Crowded.At)).Spoken;

        Assert.Equal(
            "Nearest Guardian sites with logs you have not decoded. HIP 39768, body A 14 f, 0 light years: "
            + "12 logs at one site, 8 logs at another and 2 logs at latitude -32, longitude 17 at another.",
            said);
    }

    [Fact]
    public async Task SitesAreNamedNearestFirst()
    {
        var said = (await Ask(Neither, Crowded.At, category: "Culture")).Spoken;

        var distances = Distances(said);

        Assert.Equal(0, distances[0]);
        Assert.Equal(distances.Order(), distances);
        Assert.Equal(2, distances.Count);
    }

    [Fact]
    public async Task ASiteWithEveryLogDecodedIsLeftOut()
    {
        Decode(Crowded, GuardianSiteKind.Ruin);
        Decode(Crowded, GuardianSiteKind.Structure);

        var said = (await Ask(Neither, Crowded.At)).Spoken;

        Assert.DoesNotContain("HIP 39768,", said, StringComparison.Ordinal);
        Assert.True(Distances(said)[0] > 0);
    }

    [Fact]
    public async Task ACategoryCountsOnlyItsOwnLogs()
    {
        var said = (await Ask(Neither, Crowded.At, category: "culture")).Spoken;

        Assert.StartsWith(
            "Nearest ruins with Culture logs you have not decoded. HIP 39768, body A 14 f, 0 light years: "
            + "3 logs at one site and 3 logs at another. ",
            said,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheLiveMissionDecidesTheKindUnlessOneIsNamed()
    {
        var live = (await Ask(RuinsLive, Crowded.At)).Spoken;
        var named = (await Ask(RuinsLive, Crowded.At, kind: "structures")).Spoken;

        Assert.StartsWith("Nearest ruins ", live, StringComparison.Ordinal);
        Assert.DoesNotContain("latitude", live, StringComparison.Ordinal);
        Assert.StartsWith(
            "Nearest structures with logs you have not decoded. HIP 39768, body A 14 f, 0 light years: "
            + "2 logs at latitude -32, longitude 17.",
            named,
            StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ACategoryBothKindsHaveAsksWhichWithBothOrNeitherMissionLive(bool both)
    {
        var result = await Ask(both ? Both : Neither, Crowded.At, category: "Technology");

        Assert.True(result.IsError);
        Assert.Equal("Ruins and structures both have Technology logs. Is it the ruins logs or the structure logs?", result.Content);
    }

    [Fact]
    public async Task AKindTheCategoryDoesNotHaveIsRefused()
    {
        var result = await Ask(Neither, Crowded.At, category: "Biology", kind: "structures");

        Assert.True(result.IsError);
        Assert.Equal("There are no structure Biology logs.", result.Content);
    }

    [Fact]
    public async Task WithNoPositionTheAnswerSaysSo()
    {
        var said = (await Ask(Neither, here: null)).Spoken;

        Assert.Equal("I do not know where you are, so I cannot say which site is nearest.", said);
    }

    [Fact]
    public async Task WithEveryLogDecodedTheAnswerSaysSo()
    {
        foreach (var log in GuardianLogs.All)
        {
            Assert.True(_store.Mark("F1", GuardianLogName.Of(log), decoded: true));
        }

        Assert.Equal("You have marked every Guardian log decoded.", (await Ask(Neither, Crowded.At)).Spoken);
        Assert.Equal(
            "You have marked every ruins History log decoded.",
            (await Ask(Neither, Crowded.At, category: "History")).Spoken);
    }

    [Fact]
    public async Task WithNoCommanderNothingIsNamed()
    {
        Assert.True((await Ask(Neither, Crowded.At, frontierId: string.Empty)).IsError);
    }

    private static List<double> Distances(string said) =>
        [.. System.Text.RegularExpressions.Regex.Matches(said, @"([\d.]+) light years")
            .Select(match => double.Parse(match.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture))];

    private void Decode(GuardianSite body, GuardianSiteKind kind)
    {
        var logs = GuardianLogs.Sites
            .Where(site => site.Kind == kind && site.Address == body.Address && site.Body == body.Body)
            .SelectMany(site => site.Logs)
            .ToList();

        Assert.NotEmpty(logs);

        foreach (var log in logs)
        {
            Assert.True(_store.Mark("F1", GuardianLogName.Of(log), decoded: true));
        }
    }

    private Task<ToolResult> Ask(
        RamTahMissions live,
        StarPosition? here,
        string? category = null,
        string? kind = null,
        string frontierId = "F1")
    {
        var arguments = new Dictionary<string, string>(StringComparer.Ordinal);

        if (category is not null)
        {
            arguments["category"] = category;
        }

        if (kind is not null)
        {
            arguments["kind"] = kind;
        }

        var registry = CapabilityRegistry.Build(
            [GuardianLogsCapability.Create(_store, () => frontierId, () => live, () => null, () => here)]);

        return registry.InvokeAsync(
            GuardianLogsCapability.NearbyTool, new ToolArguments(arguments), TestContext.Current.CancellationToken);
    }
}
