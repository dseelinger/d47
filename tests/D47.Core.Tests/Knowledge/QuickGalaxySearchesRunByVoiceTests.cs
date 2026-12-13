using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Configuration;
using D47.Core.Conversation;
using D47.Core.Knowledge;
using Xunit;

namespace D47.Core.Tests.Knowledge;

/// <summary>The fixed quick searches: phrases, baked arguments and the tools that run them (#812).</summary>
public class QuickGalaxySearchesRunByVoiceTests
{
    private sealed class FakeGalaxy : StubGalaxyService
    {
        public int Searches { get; private set; }

        public override Task<GalaxySearchResult> SearchAsync(GalaxyQuery query, CancellationToken cancellationToken)
        {
            Searches++;

            return Task.FromResult(new GalaxySearchResult("Sol", 0, []));
        }

        public override Task<StationSearchResult> FindStationsAsync(StationQuery query, CancellationToken cancellationToken)
        {
            Searches++;

            return Task.FromResult(new StationSearchResult("Sol", 0, []));
        }
    }

    private static CapabilityRegistry Build(MemoryInstall install, FakeGalaxy galaxy)
    {
        var settings = TestSurface.For(install).Settings;


        return CapabilityRegistry.Build([GalaxyCapability.Create(galaxy, () => "Sol", settings)]);
    }

    [Theory]
    [InlineData("pioneer supplies search", "search_stations", "services", "Pioneer Supplies")]
    [InlineData("nearest record cleaner", "search_stations", "services", "Record Cleaner")]
    [InlineData("nearest black market", "search_stations", "services", "Black Market")]
    [InlineData("run the anarchy outbreak search", "search_systems", "government", "Anarchy")]
    [InlineData("find the nearest raw material trader", "search_stations", "material_trader", "Raw")]
    public void ASpokenQuickSearchReachesItsToolWithItsArguments(string said, string tool, string key, string value)
    {
        var install = new MemoryInstall();
        var router = new KeywordRouter(TestSurface.For(install).Registry, QuickSearches.Phrases);

        var match = router.MatchToolCommand(said);

        Assert.NotNull(match);
        Assert.Equal(GalaxyCapability.Id, match.CapabilityId);
        Assert.Equal(tool, match.ToolName);
        Assert.Equal(value, match.Arguments.Values[key]);
    }

    [Fact]
    public void ARemovedServiceIsNotAQuickSearch()
    {
        var router = new KeywordRouter(TestSurface.For(new MemoryInstall()).Registry, QuickSearches.Phrases);

        Assert.Null(router.MatchToolCommand("interstellar factors search"));
    }

    [Fact]
    public void AnarchyOutbreakSetsTheGovernmentAndTheState()
    {
        var search = Assert.Single(QuickSearches.All, candidate => candidate.Name == "anarchy outbreak");

        Assert.Equal(["government", "state"], search.Arguments.Keys.Order(StringComparer.Ordinal));
        Assert.Equal("Outbreak", search.Arguments["state"]);
    }

    [Fact]
    public void EveryQuickSearchHasFourPhrasesAndNoNear()
    {
        Assert.Equal(QuickSearches.All.Count * 4, QuickSearches.Phrases().Count());
        Assert.All(QuickSearches.All, search => Assert.False(search.Arguments.ContainsKey("near")));
    }

    [Fact]
    public async Task EveryQuickSearchPassesItsToolsValidation()
    {
        var install = new MemoryInstall();
        var galaxy = new FakeGalaxy();
        var registry = Build(install, galaxy);

        foreach (var search in QuickSearches.All)
        {
            var before = galaxy.Searches;

            var result = await registry.InvokeAsync(
                search.Tool,
                new ToolArguments(search.Arguments),
                TestContext.Current.CancellationToken);

            Assert.False(result.IsError, $"{search.Name}: {result.Content}");
            Assert.Equal(before + 1, galaxy.Searches);
        }
    }

    [Fact]
    public void NoQuickSearchPhraseIsAlreadyInThePhraseBook()
    {
        var install = new MemoryInstall();

        var taken = PhraseBook.From(TestSurface.For(install).Registry, [])
            .Entries
            .Select(entry => entry.Phrase)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        Assert.DoesNotContain(QuickSearches.Phrases().Select(command => command.Phrase), taken.Contains);
    }
}
