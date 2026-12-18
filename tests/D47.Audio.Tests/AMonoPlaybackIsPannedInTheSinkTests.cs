using D47.Core.Audio;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Audio.Tests;

public class AMonoPlaybackIsPannedInTheSinkTests
{
    private const short Sample = 16_384;
    private const float Source = Sample / 32_768f;

    private static AudioClip Mono() => new("mono", PcmOf(Sample, Sample), new AudioFormat(48_000, 1));

    private static AudioClip Stereo() => new("stereo", PcmOf(Sample, -Sample), new AudioFormat(48_000, 2));

    private static byte[] PcmOf(params short[] samples)
    {
        var pcm = new byte[samples.Length * 2];
        Buffer.BlockCopy(samples, 0, pcm, 0, pcm.Length);
        return pcm;
    }

    private static float[] Render(PlaybackRequest request)
    {
        var output = new RenderedByHand();
        using var sink = new WasapiAudioSink(
            NullLogger<WasapiAudioSink>.Instance, new FakeEndpointEnumerator(), _ => output);

        sink.Open();
        sink.Play(request);
        output.Render(16);
        return output.LastRendered;
    }

    private static PlaybackRequest Request(AudioClip clip, float pan) =>
        new(1, clip, Loop: false, Gain: 1f) { Pan = pan };

    [Fact]
    public void ACentredMonoClipIsTheSameOnBothChannels()
    {
        var samples = Render(Request(Mono(), 0f));

        Assert.Equal(4, samples.Length);
        Assert.All(samples, sample => Assert.Equal(Source, sample, 5));
    }

    [Theory]
    [InlineData(0.7f, 0.330f, 1.375f)]
    [InlineData(-0.7f, 1.375f, 0.330f)]
    public void AMonoClipIsWeightedByTheLaw(float pan, float left, float right)
    {
        var samples = Render(Request(Mono(), pan));

        Assert.Equal(Source * left, samples[0], 2);
        Assert.Equal(Source * right, samples[1], 2);
    }

    [Theory]
    [InlineData(5f, 1f)]
    [InlineData(-5f, -1f)]
    public void APanOutsideTheRangeIsClamped(float pan, float clamped)
    {
        Assert.Equal(Render(Request(Mono(), clamped)), Render(Request(Mono(), pan)));
    }

    [Fact]
    public void ThePowerIsTheSameAtEveryPan()
    {
        foreach (var pan in new[] { -1f, -0.4f, 0f, 0.3f, 1f })
        {
            var samples = Render(Request(Mono(), pan));
            var power = (samples[0] * samples[0]) + (samples[1] * samples[1]);

            Assert.Equal(2 * Source * Source, power, 5);
        }
    }

    [Fact]
    public void AStereoClipIgnoresThePan()
    {
        Assert.Equal(Render(Request(Stereo(), 0f)), Render(Request(Stereo(), 0.8f)));
    }

    [Fact]
    public void AClipStillArrivingIsPannedTheSame()
    {
        var arriving = new ArrivingClip("arriving");
        arriving.Append(PcmOf(Sample, Sample));
        arriving.Complete();

        var samples = Render(new PlaybackRequest(1, Clip: null, Loop: false, Gain: 1f) { Arriving = arriving, Pan = 0.7f });

        Assert.Equal(Source * 0.330f, samples[0], 2);
        Assert.Equal(Source * 1.375f, samples[1], 2);
    }
}
