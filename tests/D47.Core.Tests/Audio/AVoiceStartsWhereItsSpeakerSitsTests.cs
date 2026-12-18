using D47.Core.Audio;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Audio;

public class AVoiceStartsWhereItsSpeakerSitsTests
{
    private static AudioClip Clip(string name) =>
        new(name, new byte[AudioFormat.Standard.SampleRate / 5 * 2], AudioFormat.Standard);

    private static float PanOf(AudioMix mix, float? place, AudioChannel channel = AudioChannel.Speech)
    {
        var sink = new RecordingAudioSink();
        var audio = new AudioArbiter(sink, NullLogger<AudioArbiter>.Instance) { Mix = mix }.Start();

        audio.Enqueue(new AudioRequest
        {
            Channel = channel,
            Clip = Clip("line"),
            Place = place ?? 0f,
        });

        return sink.Started.Single(request => request.Name == "line").Pan;
    }

    [Theory]
    [InlineData(1f, 0.5, 0.35f)]
    [InlineData(1f, 1.0, 0.7f)]
    [InlineData(1f, 0.0, 0f)]
    [InlineData(-1f, 0.5, -0.35f)]
    [InlineData(-1f, 1.0, -0.7f)]
    [InlineData(-1f, 0.0, 0f)]
    public void PlaceTimesSpreadTimesMaxPan(float place, double spread, float expected) =>
        Assert.Equal(expected, PanOf(new AudioMix { VoiceSpread = spread }, place), 4);

    [Fact]
    public void ARequestWithNoPlaceIsCentred() => Assert.Equal(0f, PanOf(new AudioMix(), null));

    [Fact]
    public void AnAlertCarriesItsPlaceToo() =>
        Assert.Equal(0.35f, PanOf(new AudioMix(), 1f, AudioChannel.Alert), 4);

    [Fact]
    public void ASpreadOutsideZeroToOneIsClamped()
    {
        Assert.Equal(0.7f, PanOf(new AudioMix { VoiceSpread = 3 }, 1f), 4);
        Assert.Equal(0f, PanOf(new AudioMix { VoiceSpread = -2 }, 1f), 4);
    }

    [Fact]
    public void ALineAlreadyPlayingKeepsItsPan()
    {
        var sink = new RecordingAudioSink();
        var audio = new AudioArbiter(sink, NullLogger<AudioArbiter>.Instance).Start();

        audio.Enqueue(new AudioRequest { Channel = AudioChannel.Speech, Clip = Clip("first"), Place = 1f });
        audio.Mix = audio.Mix with { VoiceSpread = 1.0 };

        Assert.Equal(0.35f, sink.Started.Single(request => request.Name == "first").Pan, 4);
    }

    [Fact]
    public void ASettingsFileWithNoVoiceSpreadLoadsAsHalf()
    {
        var mix = System.Text.Json.JsonSerializer.Deserialize<AudioMix>("{}")!;

        Assert.Equal(0.5, mix.VoiceSpread);
        Assert.Contains("\"VoiceSpread\"", System.Text.Json.JsonSerializer.Serialize(mix), StringComparison.OrdinalIgnoreCase);
    }
}
