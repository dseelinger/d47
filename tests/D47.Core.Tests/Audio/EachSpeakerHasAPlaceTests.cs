using D47.Core.Audio;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Audio;

public class EachSpeakerHasAPlaceTests
{
    [Theory]
    [InlineData(VoiceRole.ShipAi)]
    [InlineData(VoiceRole.Narrator)]
    public void TheCoreAndTheNarratorAreInTheCentre(VoiceRole role)
    {
        Assert.Equal(0f, VoicePlace.Of(role, "Ilse Bruhn", "voice-1", inCabin: false));
        Assert.Equal(0f, VoicePlace.Of(role, null, null, inCabin: true));
    }

    [Fact]
    public void TheTowerIsOnTheRightAndTheCarrierCaptainOnTheLeft()
    {
        Assert.Equal(1f, VoicePlace.Of(VoiceRole.TowerControl, null, null, false));
        Assert.Equal(-1f, VoicePlace.Of(VoiceRole.CarrierCaptain, null, null, false));
    }

    [Fact]
    public void CrewAndComingFromTheCabinSitHalfwayOut()
    {
        Assert.Equal(0.5f, Math.Abs(VoicePlace.Of(VoiceRole.Crew, "Tamsin", null, false)));
        Assert.Equal(0.5f, Math.Abs(VoicePlace.Of(VoiceRole.Comms, "Tamsin", null, inCabin: true)));
    }

    [Fact]
    public void ARadioVoiceSitsAtTheEdge() =>
        Assert.Equal(1f, Math.Abs(VoicePlace.Of(VoiceRole.Comms, "Tamsin", null, false)));

    [Fact]
    public void ANameLandsOnBothSides()
    {
        var places = Enumerable.Range(0, 200).Select(i => VoicePlace.Of(VoiceRole.Comms, $"Pilot {i}", null, false)).ToList();

        Assert.InRange(places.Count(p => p > 0), 80, 120);
        Assert.InRange(places.Count(p => p < 0), 80, 120);
    }

    [Fact]
    public void ANameInTwoCasesIsOnePlace() =>
        Assert.Equal(
            VoicePlace.Of(VoiceRole.Comms, "Ilse Bruhn", null, false),
            VoicePlace.Of(VoiceRole.Comms, "ILSE BRUHN", null, false));

    [Fact]
    public void WithNoNameTheVoiceDecidesAndWithNeitherTheCentreDoes()
    {
        Assert.Equal(
            VoicePlace.Of(VoiceRole.Comms, "voice-7", null, false),
            VoicePlace.Of(VoiceRole.Comms, null, "voice-7", false));
        Assert.Equal(VoicePlace.Of(VoiceRole.Comms, "voice-7", null, false), VoicePlace.Of(VoiceRole.Comms, " ", "voice-7", false));
        Assert.Equal(0f, VoicePlace.Of(VoiceRole.Comms, null, null, false));
        Assert.Equal(0f, VoicePlace.Of(VoiceRole.Crew, "", "", false));
    }

    [Theory]
    [InlineData(1f, 0.35f)]
    [InlineData(-1f, -0.35f)]
    [InlineData(0.5f, 0.175f)]
    [InlineData(-0.5f, -0.175f)]
    [InlineData(0f, 0f)]
    public async Task APipelinePutsItsPlaceOnEveryLineItQueues(float place, float pan)
    {
        var sink = new RecordingAudioSink();
        var arbiter = new AudioArbiter(sink, NullLogger<AudioArbiter>.Instance).Start();
        await using var pipeline = new SpeechPipeline(
            arbiter, new FakeTtsProvider(), VoiceSelection.Default, "turn-1", NullLogger.Instance, place: place);

        pipeline.Push("One line. Another line. ");
        await pipeline.CompleteAsync();

        Assert.NotEmpty(sink.Started);
        Assert.All(sink.Started, request => Assert.Equal(pan, request.Pan, 4));
    }
}
