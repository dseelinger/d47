using D47.Core.Listening;
using Xunit;

namespace D47.Core.Tests.Listening;

/// <summary>
/// The open and close rule ISSEN VAD runs on: two frames at or over 0.5 open, and a hangover that began under 0.35
/// with no frame back at or over 0.5 closes.
/// </summary>
public class TheSpeechModelOpensAndClosesOnItsProbabilitiesTests
{
    private static readonly TimeSpan Frame = TimeSpan.FromMilliseconds(40);

    /// <summary>The verdict for each probability in turn.</summary>
    private static VoiceActivity[] Run(SpeechProbabilityRule rule, params float[] probabilities) =>
        [.. probabilities.Select(rule.Consider)];

    private static SpeechProbabilityRule Rule(int hangoverFrames = 3) =>
        new(Frame) { Hangover = Frame * hangoverFrames };

    /// <summary>A run of frames at one probability.</summary>
    private static float[] Quiet(int frames, float probability = 0.1f) => [.. Enumerable.Repeat(probability, frames)];

    [Fact]
    public void TwoFramesInARowAtTheThresholdOpen()
    {
        var verdicts = Run(Rule(), 0.2f, 0.5f, 0.5f, 0.9f);

        Assert.Equal([VoiceActivity.Unchanged, VoiceActivity.Unchanged, VoiceActivity.Started, VoiceActivity.Unchanged], verdicts);
    }

    [Fact]
    public void OneFrameOverTheThresholdBetweenQuietOnesDoesNotOpen()
    {
        var rule = Rule();

        var verdicts = Run(rule, 0.9f, 0.49f, 0.9f, 0.1f, 0.99f, 0.3f);

        Assert.All(verdicts, verdict => Assert.Equal(VoiceActivity.Unchanged, verdict));
        Assert.All(Run(rule, Quiet(10)), verdict => Assert.Equal(VoiceActivity.Unchanged, verdict));
    }

    [Fact]
    public void AHangoverOfQuietFramesUnderTheLowerLineCloses()
    {
        var rule = Rule(hangoverFrames: 3);
        Run(rule, 0.9f, 0.9f);

        var verdicts = Run(rule, Quiet(3));

        Assert.Equal([VoiceActivity.Unchanged, VoiceActivity.Unchanged, VoiceActivity.Ended], verdicts);
        Assert.All(Run(rule, Quiet(10)), verdict => Assert.Equal(VoiceActivity.Unchanged, verdict));
    }

    [Fact]
    public void FramesBetweenTheTwoLinesDoNotStartTheHangover()
    {
        var rule = Rule(hangoverFrames: 3);
        Run(rule, 0.9f, 0.9f);

        var verdicts = Run(rule, Quiet(20, probability: 0.4f));

        Assert.All(verdicts, verdict => Assert.Equal(VoiceActivity.Unchanged, verdict));
        Assert.Equal(VoiceActivity.Ended, Run(rule, Quiet(3))[^1]);
    }

    [Fact]
    public void FramesBetweenTheTwoLinesCountOnceTheHangoverHasBegun()
    {
        var rule = Rule(hangoverFrames: 3);
        Run(rule, 0.9f, 0.9f);

        var verdicts = Run(rule, 0.2f, 0.4f, 0.45f);

        Assert.Equal(VoiceActivity.Ended, verdicts[^1]);
    }

    [Fact]
    public void AFrameBackAtTheThresholdCancelsTheHangover()
    {
        var rule = Rule(hangoverFrames: 3);
        Run(rule, 0.9f, 0.9f);

        var verdicts = Run(rule, 0.1f, 0.1f, 0.5f, 0.1f, 0.1f);

        Assert.All(verdicts, verdict => Assert.Equal(VoiceActivity.Unchanged, verdict));
        Assert.Equal(VoiceActivity.Ended, rule.Consider(0.1f));
    }

    [Fact]
    public void TheDefaultHangoverIsSevenHundredMilliseconds()
    {
        var rule = new SpeechProbabilityRule(Frame);
        Run(rule, 0.9f, 0.9f);

        // 17 frames are 680 ms and the 18th reaches 720.
        Assert.All(Run(rule, Quiet(17)), verdict => Assert.Equal(VoiceActivity.Unchanged, verdict));
        Assert.Equal(VoiceActivity.Ended, rule.Consider(0.1f));
    }

    [Fact]
    public void SettlingForgetsTheUtteranceWithoutReportingAnEnd()
    {
        var rule = Rule();
        Run(rule, 0.9f, 0.9f);

        rule.Settle();

        Assert.All(Run(rule, Quiet(10)), verdict => Assert.Equal(VoiceActivity.Unchanged, verdict));
        Assert.Equal([VoiceActivity.Unchanged, VoiceActivity.Started], Run(rule, 0.9f, 0.9f));
    }
}
