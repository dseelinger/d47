using D47.Core.Audio;
using Microsoft.Extensions.Logging.Abstractions;
using NAudio.MediaFoundation;
using NAudio.Wave;
using Xunit;

namespace D47.Audio.Tests;

/// <summary>A recording in a story's media file is an MP3, which is decoded from its bytes (#2940).</summary>
[Trait("Category", "Integration")]
public sealed class AStorysMp3IsDecodedFromMemoryTests
{
    private static readonly MediaFoundationClipCompressor Decoder = new(NullLogger<MediaFoundationClipCompressor>.Instance);

    private static byte[] Mp3(int seconds)
    {
        var format = new WaveFormat(24_000, 16, 1);
        var pcm = new byte[format.AverageBytesPerSecond * seconds];

        for (var at = 0; at < pcm.Length / 2; at++)
        {
            BitConverter.TryWriteBytes(pcm.AsSpan(at * 2), (short)(8000 * Math.Sin(at * 2 * Math.PI * 440 / format.SampleRate)));
        }

        MediaFoundationApi.Startup();

        using var input = new RawSourceWaveStream(new MemoryStream(pcm), format);
        using var output = new MemoryStream();
        MediaFoundationEncoder.EncodeToMp3(input, output, 96_000);
        return output.ToArray();
    }

    [Fact]
    public void AnMp3BecomesAClipInTheStandardFormat()
    {
        var clip = Decoder.Decompress(Mp3(2), "line");

        Assert.NotNull(clip);
        Assert.Equal(AudioFormat.Standard, clip.Format);
        Assert.InRange(clip.Duration.TotalSeconds, 1.9, 2.3);
        Assert.Contains(clip.Pcm.ToArray(), sample => sample != 0);
    }
}
