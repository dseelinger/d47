using D47.Core.Viewing;
using Xunit;

namespace D47.Core.Tests.Viewing;

/// <summary>Timed words become cues of at most two caption lines (#2897).</summary>
public class WordsWithTimesBecomeCaptionCuesTests
{
    private static TimedWord Word(string text, double start, double end) =>
        new(text, TimeSpan.FromSeconds(start), TimeSpan.FromSeconds(end));

    [Fact]
    public void NoWordsMakeNoCues() => Assert.Empty(CaptionCues.From([]));

    [Fact]
    public void ShortWordsMakeOneCueFromTheFirstStartToTheLastEnd()
    {
        var cue = Assert.Single(CaptionCues.From([Word("Hold", 1, 1.4), Word("the", 1.5, 1.7), Word("line", 1.8, 2.5)]));

        Assert.Equal("Hold the line", cue.Text);
        Assert.Equal(TimeSpan.FromSeconds(1), cue.Start);
        Assert.Equal(TimeSpan.FromSeconds(2.5), cue.End);
    }

    [Fact]
    public void ACueIsSplitAtAWordWhenItWouldPassTwoLines()
    {
        var words = Enumerable.Range(0, 40).Select(i => Word("word" + (i % 10), i * 0.3, i * 0.3 + 0.25)).ToList();

        var cues = CaptionCues.From(words);

        Assert.True(cues.Count > 1);
        Assert.All(cues, cue => Assert.True(cue.Text.Length <= CaptionCues.MostCharacters));
        Assert.Equal(words.Select(w => w.Text), cues.SelectMany(c => c.Text.Split(' ')));
        Assert.Equal(words[0].Start, cues[0].Start);
        Assert.Equal(words[^1].End, cues[^1].End);
    }

    [Fact]
    public void ASentenceEndStartsANewCue()
    {
        var cues = CaptionCues.From([Word("Go.", 0, 0.5), Word("Now", 0.6, 1.0)]);

        Assert.Equal(["Go.", "Now"], cues.Select(c => c.Text));
    }

    [Fact]
    public void APauseOfASecondStartsANewCueAndALesserOneDoesNot()
    {
        Assert.Equal(2, CaptionCues.From([Word("one", 0, 0.5), Word("two", 1.5, 2.0)]).Count);
        Assert.Single(CaptionCues.From([Word("one", 0, 0.5), Word("two", 1.4, 2.0)]));
    }

    [Fact]
    public void AWordLongerThanALineIsACueOfItsOwn()
    {
        var long_ = new string('x', CaptionCues.MostCharacters + 10);

        var cues = CaptionCues.From([Word("a", 0, 0.2), Word(long_, 0.3, 1.0), Word("b", 1.1, 1.3)]);

        Assert.Equal(["a", long_, "b"], cues.Select(c => c.Text));
    }
}
