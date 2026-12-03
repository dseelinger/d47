using D47.App.Voice;
using D47.Core.Audio;
using D47.Core.Conversation;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.App.Tests;

/// <summary>A spoken phrase answered without a turn leaves no turn in flight, so a podcast paused for it plays again.</summary>
public class ASpokenPhraseAnsweredWithoutATurnEndsItsTurnTests
{
    private static (VoicePipeline Voice, AudioArbiter Arbiter) Build()
    {
        var arbiter = new AudioArbiter(new SilentSink(), NullLogger<AudioArbiter>.Instance).Start();
        return (new VoicePipeline(arbiter, CueLibrary.Load, NullLoggerFactory.Instance) { CuesEnabled = false }, arbiter);
    }

    private static string? Route(string phrase) => phrase == "route" ? "Showing Route." : null;

    [Fact]
    public void ASpokenPhraseAnsweredHereLeavesNoTurnInFlight()
    {
        var (voice, arbiter) = Build();
        var answered = new AnsweredWithoutATurn(voice, () => false, _ => null, Route);
        voice.EnterState(LoopState.Transcribing);

        var said = answered.Phrase("route", InputSource.Spoken);

        Assert.Equal("Showing Route.", said);
        Assert.False(arbiter.TurnInFlight);
    }

    [Fact]
    public void ASpokenPhraseNothingAnswersStaysInFlightForItsTurn()
    {
        var (voice, arbiter) = Build();
        var answered = new AnsweredWithoutATurn(voice, () => false, Route);
        voice.EnterState(LoopState.Transcribing);

        var said = answered.Phrase("where am I", InputSource.Spoken);

        Assert.Null(said);
        Assert.True(arbiter.TurnInFlight);
    }

    [Fact]
    public void ASpokenPhraseAnsweredDuringARunningTurnLeavesThatTurnInFlight()
    {
        var (voice, arbiter) = Build();
        var answered = new AnsweredWithoutATurn(voice, () => true, Route);
        voice.EnterState(LoopState.Transcribing);

        var said = answered.Phrase("route", InputSource.Spoken);

        Assert.Equal("Showing Route.", said);
        Assert.True(arbiter.TurnInFlight);
    }

    [Theory]
    [InlineData(InputSource.Typed)]
    [InlineData(InputSource.ChatBox)]
    public void APhraseThatWasNotSpokenLeavesTheLoopAlone(InputSource source)
    {
        var (voice, arbiter) = Build();
        var answered = new AnsweredWithoutATurn(voice, () => false, Route);
        voice.EnterState(LoopState.Listening);

        var said = answered.Phrase("route", source);

        Assert.Equal("Showing Route.", said);
        Assert.True(arbiter.TurnInFlight);
    }

    [Fact]
    public void TheFirstAnswerWins()
    {
        var (voice, _) = Build();
        var answered = new AnsweredWithoutATurn(voice, () => false, _ => "The next step.", Route);

        Assert.Equal("The next step.", answered.Phrase("route", InputSource.Typed));
    }

    [Fact]
    public void ASpokenInterruptionOutsideATurnLeavesNoTurnInFlight()
    {
        var (voice, arbiter) = Build();
        var answered = new AnsweredWithoutATurn(voice, () => false);
        voice.EnterState(LoopState.Transcribing);

        answered.Ended(InputSource.Spoken);

        Assert.False(arbiter.TurnInFlight);
    }
}
