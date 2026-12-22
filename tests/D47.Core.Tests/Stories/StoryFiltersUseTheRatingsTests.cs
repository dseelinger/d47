using D47.Core.Configuration;
using D47.Core.Storage;
using D47.Core.Stories;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Stories;

public sealed class StoryFiltersUseTheRatingsTests
{
    private static StoryCard Card(string id) => new()
    {
        Id = id,
        Title = id,
        Genre = "drama",
        Core = "covas",
        Blurb = "-",
        InYourWords = "-",
    };

    private static readonly StoryRatings Ratings = StoryRatings.Empty
        .With("three-seven", new StoryRating(3.7, 50))
        .With("three-seventy-five", new StoryRating(3.75, 10))
        .With("four-few", new StoryRating(4.0, 2))
        .With("four-many", new StoryRating(4.0, 40))
        .With("five", new StoryRating(4.9, 1));

    private static readonly StoryCard[] Catalogue =
        [Card("unrated-a"), Card("three-seven"), Card("four-few"), Card("unrated-b"), Card("five"), Card("four-many"), Card("three-seventy-five")];

    private static string[] Kept(StoryFilter filter) => [.. Catalogue.Where(card => filter.Matches(card, Ratings)).Select(card => card.Id)];

    [Fact]
    public void FourStarsAndUpKeepsAThreeSeventyFiveAverageAndDropsAThreeSevenOne()
    {
        var kept = Kept(new StoryFilter(MinStars: 4));

        Assert.Contains("three-seventy-five", kept);
        Assert.DoesNotContain("three-seven", kept);
    }

    [Fact]
    public void AStoryWithNoVotesFailsEveryMinimum()
    {
        foreach (var least in new[] { 1, 2, 3, 4 })
        {
            Assert.DoesNotContain("unrated-a", Kept(new StoryFilter(MinStars: least)));
        }
    }

    [Fact]
    public void AStoryDrawnWithFourStarsAlwaysPassesFourStarsAndUp()
    {
        var filter = new StoryFilter(MinStars: 4);

        foreach (var card in Catalogue.Where(card => Ratings.Get(card.Id) is { Stars: >= 4 }))
        {
            Assert.True(filter.Matches(card, Ratings));
        }
    }

    [Fact]
    public void TheDefaultFilterKeepsEveryCard()
    {
        Assert.Equal(Catalogue.Length, Kept(new StoryFilter()).Length);
        Assert.Equal(Catalogue.Length, Catalogue.Count(new StoryFilter().Matches));
    }

    [Fact]
    public void ALeastRatingOrASettingMakesTheFilterNotTheDefault()
    {
        Assert.True(new StoryFilter().IsDefault);
        Assert.False(new StoryFilter(MinStars: 3).IsDefault);
        Assert.False(new StoryFilter(InTheBlack: true).IsDefault);
    }

    [Theory]
    [InlineData(""" "level": ["new", "endgame"], "compare": 1, "length": "1-week", "sort": 1, """)]
    [InlineData(""" "level": "endgame", "compare": 0, "sort": 0, """)]
    [InlineData("")]
    public void ASavedFilterWithALevelALengthOrASortKeepsItsRatingAndSetting(string older)
    {
        var paths = new AppPaths(MemoryInstall.FakeRoot);
        var files = new MemoryFileSystem();
        files.WriteText(paths.ViewStateFile, $$"""{ "storyFilter": { {{older}} "minStars": 3, "inTheBlack": true } }""");

        var store = new ViewStateStore(paths, files, NullLogger<ViewStateStore>.Instance);

        Assert.Equal(new StoryFilter(3, true), store.Load().StoryFilter);

        store.Save(store.Load());

        Assert.Equal(new StoryFilter(3, true), store.Load().StoryFilter);
        Assert.DoesNotContain("level", files.ReadText(paths.ViewStateFile)!, StringComparison.Ordinal);
    }
}
