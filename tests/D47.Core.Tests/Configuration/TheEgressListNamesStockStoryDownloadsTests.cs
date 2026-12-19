using D47.Core.Configuration;
using Xunit;

namespace D47.Core.Tests.Configuration;

public class TheEgressListNamesStockStoryDownloadsTests
{
    private static EgressEntry Entry() =>
        EgressDisclosure.Entry(EgressDisclosure.StockStories, new D47Settings(), llmKeyPresent: true);

    [Fact]
    public void OnItNamesTheListTheTextTheMediaFileAndThePicturesAndSendsNothingElse()
    {
        var entry = Entry();

        Assert.True(entry.Active);
        Assert.Equal("Stock stories", entry.Name);
        Assert.Equal(EgressDisclosure.GitHubReleasesEndpoint, entry.Destination);
        Assert.Contains("the list of stock stories when the Stories page first opens in a session", entry.What, StringComparison.Ordinal);
        Assert.Contains("the covers and cast pictures it names, kept on disk", entry.What, StringComparison.Ordinal);
        Assert.Contains("A story's own two files, its text and its media file with the recordings and pictures of its lines, are requested when you open its page or pick it", entry.What, StringComparison.Ordinal);
        Assert.Contains("a story's text and media file when you open its page", entry.Summary, StringComparison.Ordinal);
        Assert.Contains("no key, no Commander name, no position and nothing from your journal", entry.What, StringComparison.Ordinal);
    }

    [Fact]
    public void TheEntryIsInTheFixedList() => Assert.Contains(EgressDisclosure.StockStories, EgressDisclosure.Ids);
}
