using D47.Core.Audio;
using D47.Core.Tests.Audio;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Modules;

/// <summary>What counts as d47 speaking, during which a module's caption is ignored (#3053).</summary>
public sealed class D47SpeakingIncludesTheGapBetweenLinesTests
{
    private readonly RecordingAudioSink _sink = new();
    private readonly AudioArbiter _audio;

    public D47SpeakingIncludesTheGapBetweenLinesTests() =>
        _audio = new AudioArbiter(_sink, NullLogger<AudioArbiter>.Instance).Start();

    private static AudioRequest On(AudioChannel channel, string name, string? caption = null) =>
        new()
        {
            Channel = channel,
            Clip = new AudioClip(name, new byte[AudioFormat.Standard.SampleRate / 5 * 2], AudioFormat.Standard),
            Group = name,
            Caption = caption,
        };

    [Fact]
    public void ALineAndTheGapBeforeTheNextOneAreSpeaking()
    {
        Assert.False(_audio.Speaking);

        _audio.Enqueue(On(AudioChannel.Speech, "first", "Docking granted."));
        _audio.Enqueue(On(AudioChannel.Speech, "second", "Pad nine."));

        // The first line, the gap and the second line.
        for (var playing = 0; playing < 3; playing++)
        {
            Assert.True(_audio.Speaking);
            Assert.Equal(playing != 1, _audio.Activity.Caption is not null);
            _sink.CompleteCurrent();
        }

        Assert.False(_audio.Speaking);
    }

    [Fact]
    public void OnlyACaptionedCueIsSpeaking()
    {
        _audio.Enqueue(On(AudioChannel.Cue, "listening"));
        Assert.NotNull(_audio.Activity.Channel);
        Assert.False(_audio.Speaking);
        _sink.CompleteCurrent();

        _audio.Enqueue(On(AudioChannel.Cue, "alarm", "[heat alarm]"));
        Assert.True(_audio.Speaking);
    }
}
