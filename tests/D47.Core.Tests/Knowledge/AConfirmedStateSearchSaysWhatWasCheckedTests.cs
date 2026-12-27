using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Knowledge;
using Xunit;

namespace D47.Core.Tests.Knowledge;

/// <summary>confirmed_state needs a state, and its answers claim no more than was checked (#3046).</summary>
public sealed class AConfirmedStateSearchSaysWhatWasCheckedTests
{
    private const string Limit = "Only the first 300 matches were checked.";

    private sealed class Galaxy(GalaxySearchResult result) : StubGalaxyService
    {
        public GalaxyQuery? Asked { get; private set; }

        public override Task<GalaxySearchResult> SearchAsync(GalaxyQuery query, CancellationToken cancellationToken)
        {
            Asked = query;
            return Task.FromResult(result);
        }
    }

    private static GalaxySearchResult Found(int shown, int total, bool more = false, int? checkedOnly = null) =>
        new("Sol", total, [.. Enumerable.Range(1, shown).Select(n => new SystemSummary { Name = $"System {n}", Distance = n })])
        {
            Uncounted = true,
            More = more,
            CheckedOnly = checkedOnly,
        };

    private static async Task<(ToolResult Said, Galaxy Galaxy)> Ask(
        string tool, GalaxySearchResult result, params (string Name, string Value)[] arguments)
    {
        var galaxy = new Galaxy(result);
        var registry = CapabilityRegistry.Build(
            [GalaxyCapability.Create(galaxy, () => "Sol", TestSurface.For(new MemoryInstall()).Settings)]);

        var said = await registry.InvokeAsync(
            tool,
            new ToolArguments(arguments.ToDictionary(pair => pair.Name, pair => pair.Value, StringComparer.Ordinal)),
            TestContext.Current.CancellationToken);

        return (said, galaxy);
    }

    private static async Task<string> Confirmed(GalaxySearchResult result, int page = 1)
    {
        var (said, _) = await Ask(
            "search_systems",
            result,
            ("state", "Boom"), ("confirmed_state", "true"), ("limit", "5"), ("page", page.ToString(System.Globalization.CultureInfo.InvariantCulture)));

        Assert.False(said.IsError, said.Content);

        return said.Content;
    }

    [Fact]
    public async Task WithoutAStateItIsRefusedWithTheReason()
    {
        var (said, galaxy) = await Ask("search_systems", Found(1, 1), ("confirmed_state", "true"));

        Assert.True(said.IsError);
        Assert.StartsWith("confirmed_state needs state", said.Content, StringComparison.Ordinal);
        Assert.Null(galaxy.Asked);
    }

    [Theory]
    [InlineData("search_stations")]
    [InlineData("find_body")]
    public async Task AnotherSearchKindRefusesIt(string tool)
    {
        var (said, _) = await Ask(tool, Found(1, 1), ("confirmed_state", "true"));

        Assert.True(said.IsError);
        Assert.Contains("confirmed_state", said.Content, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(GalaxySearchKind.Stations)]
    [InlineData(GalaxySearchKind.Bodies)]
    public void AnotherKindsFiltersRefuseIt(GalaxySearchKind kind)
    {
        Assert.False(GalaxyCriteria.TryParse(
            kind, new Dictionary<string, string> { ["confirmed_state"] = "true" }, out _, out var failure));
        Assert.Contains("confirmed_state", failure, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheQueryNamesTheStatesToConfirmOnlyWhenAsked()
    {
        var (_, asked) = await Ask("search_systems", Found(1, 1), ("state", "war, Civil War"), ("confirmed_state", "true"));
        var (_, off) = await Ask("search_systems", Found(1, 1), ("state", "War"), ("confirmed_state", "false"));

        Assert.Equal(["War", "Civil War"], asked.Asked!.ConfirmedStates);
        Assert.Null(off.Asked!.ConfirmedStates);
    }

    [Fact]
    public async Task WithMoreToReadTheTotalIsTheNumberFoundSoFar()
    {
        Assert.StartsWith(
            "8 systems found so far; here are the nearest 5, measured from Sol.",
            await Confirmed(Found(5, 8, more: true)),
            StringComparison.Ordinal);
        Assert.StartsWith(
            "Systems 6 to 10 of 11 found so far, measured from Sol.",
            await Confirmed(Found(5, 11, more: true), page: 2),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task WithEveryMatchReadTheTotalIsExact()
    {
        var said = await Confirmed(Found(2, 2));

        Assert.StartsWith("2 systems matched, measured from Sol.", said, StringComparison.Ordinal);
        Assert.DoesNotContain("checked", said, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task AtTheLimitTheAnswerSaysOnlyTheFirst300WereChecked(int page)
    {
        var said = await Confirmed(Found(2, ((page - 1) * 5) + 2, checkedOnly: 300), page);

        Assert.Contains("found so far", said, StringComparison.Ordinal);
        Assert.EndsWith(Limit, said, StringComparison.Ordinal);
        Assert.DoesNotContain("last of them", said, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(1, "No system I checked lists Boom as active. " + Limit)]
    [InlineData(2, "No further system I checked lists Boom as active. " + Limit)]
    public async Task AtTheLimitWithNothingKeptItDoesNotSayNothingMatched(int page, string expected)
    {
        Assert.Equal(expected, await Confirmed(Found(0, 0, checkedOnly: 300), page));
    }

    [Fact]
    public async Task TheMaterialGuideAsksForAConfirmedStateAndSaysWhenItReachedTheLimit()
    {
        var some = new Galaxy(new GalaxySearchResult("Sol", 1, [new SystemSummary { Name = "Cubeo", Population = 20_000_000 }]) { CheckedOnly = 300 });
        var none = new Galaxy(Found(0, 0, checkedOnly: 300));
        var empire = new Galaxy(Found(0, 0));

        var found = await MaterialGuide.NearestAsync("protolightalloys", null, some, TestContext.Current.CancellationToken, near: "Sol");
        var missed = await MaterialGuide.NearestAsync("protolightalloys", null, none, TestContext.Current.CancellationToken, near: "Sol");
        await MaterialGuide.NearestAsync("imperialshielding", null, empire, TestContext.Current.CancellationToken, near: "Sol");

        Assert.Equal(["Boom"], some.Asked!.ConfirmedStates);
        Assert.Null(empire.Asked!.ConfirmedStates);
        Assert.StartsWith(Limit + " Nearest systems reported ", found.Heading, StringComparison.Ordinal);
        Assert.StartsWith(Limit + " None of them is ", missed.Message, StringComparison.Ordinal);
        Assert.Contains("controlling faction in Boom, listed as active,", missed.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void ALaterPagesLimitReachesTheAnswerOnTheBoard()
    {
        var board = new GalaxySearchBoard();
        var arguments = new Dictionary<string, string> { ["state"] = "Boom", ["confirmed_state"] = "true" };

        GalaxySearchPosting Page(int page, GalaxySearchResult result) =>
            new(GalaxySearchKind.Systems, arguments, "Sol", result, string.Empty, DateTimeOffset.UnixEpoch) { Pages = page, More = result.More };

        board.Post(Page(1, Found(5, 6, more: true)));

        Assert.True(board.Extend(Page(2, Found(2, 7, checkedOnly: 300))));

        var held = Assert.IsType<GalaxySearchResult>(board.Last(GalaxySearchKind.Systems)!.Result);
        Assert.Equal(7, held.Systems.Count);
        Assert.True(held.Uncounted);
        Assert.Equal(300, held.CheckedOnly);
    }
}
