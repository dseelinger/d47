using D47.Core.Audio;
using D47.Core.Modules;
using D47.Core.Tests.Audio;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Modules;

/// <summary>Modules are told when d47 uses the speakers or the microphone, and a playing module keeps music and chatter out (#3048).</summary>
public sealed class AModuleAndD47ShareTheSpeakersTests
{
    private static readonly TimeSpan Step = TimeSpan.FromMilliseconds(100);

    private readonly RecordingAudioSink _sink = new();
    private readonly AudioArbiter _audio;
    private readonly AmbientMusic _music;
    private readonly ModuleAudio _modules;
    private readonly List<bool> _told = [];
    private DateTimeOffset _now = new(2026, 12, 27, 12, 0, 0, TimeSpan.Zero);
    private bool _playing;

    public AModuleAndD47ShareTheSpeakersTests()
    {
        _audio = new AudioArbiter(_sink, NullLogger<AudioArbiter>.Instance).Start();
        _music = new AmbientMusic(_audio, () => CueLibrary.Load());
        _modules = new ModuleAudio(_audio, _music, () => _playing, _told.Add);
    }

    private static AudioRequest On(AudioChannel channel, string name, string? group = null) =>
        new()
        {
            Channel = channel,
            Clip = new AudioClip(name, new byte[AudioFormat.Standard.SampleRate / 5 * 2], AudioFormat.Standard),
            Group = group,
        };

    private static MusicTrack Track(string name) => new(name, () => throw new NotSupportedException());

    private void Ticks(int count)
    {
        for (var i = 0; i < count; i++)
        {
            _modules.Tick(_now);
            _now += Step;
        }
    }

    public static TheoryData<string> Uses => ["microphone", "turn", "speech", "story", "book", "podcast", "video"];

    private void Use(string what, bool on)
    {
        switch (what)
        {
            case "microphone":
                _audio.Listening = on;
                break;
            case "turn":
                _audio.TurnInFlight = on;
                break;
            case "speech" when on:
                _audio.Enqueue(On(AudioChannel.Speech, "line"));
                break;
            case "speech":
                _sink.PlayOutAll();
                break;
            case "story" when on:
                _audio.HoldSpeechFor("story");
                break;
            case "story":
                _audio.EndPlayback("story");
                break;
            case "book":
                _audio.MediaPlays(on);
                break;
            case "podcast" when on:
                _audio.PlayPodcast(Track("episode"), TimeSpan.Zero);
                break;
            case "podcast":
                _audio.StopPodcast();
                break;
            case "video":
                _audio.VideoPlays(on);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(what), what, null);
        }
    }

    [Theory]
    [MemberData(nameof(Uses))]
    public void EachUseIsToldOnceAndItsEndHalfASecondLater(string what)
    {
        Ticks(3);
        Assert.Empty(_told);

        Use(what, on: true);
        Ticks(10);
        Assert.Equal([true], _told);

        Use(what, on: false);
        Ticks(5);
        Assert.Equal([true], _told);

        Ticks(5);
        Assert.Equal([true, false], _told);
    }

    [Fact]
    public void AGapShorterThanHalfASecondIsNotTold()
    {
        _audio.TurnInFlight = true;
        Ticks(1);
        _audio.TurnInFlight = false;
        Ticks(4);
        _audio.Enqueue(On(AudioChannel.Speech, "next line"));
        Ticks(1);
        _sink.PlayOutAll();
        Ticks(4);

        Assert.Equal([true], _told);

        Ticks(2);
        Assert.Equal([true, false], _told);
    }

    [Fact]
    public void AmbientMusicAndAPlayingModuleDoNotCount()
    {
        _audio.PlayMusic(Track("berth"));
        _playing = true;
        Ticks(10);

        Assert.Empty(_told);
    }

    [Fact]
    public void AStoryOrPodcastTheCommanderPausedDoesNotCount()
    {
        _audio.HoldSpeechFor("story");
        _audio.PausePlayback();
        _audio.PlayPodcast(Track("episode"), TimeSpan.Zero);
        _audio.PausePodcast();
        Ticks(10);

        Assert.Empty(_told);
    }

    [Fact]
    public void AmbientMusicWaitsWhileAModulePlaysAndComesBackAfter()
    {
        _audio.PlayMusic(Track("berth"));
        var berth = Assert.Single(_sink.Started).Id;

        _playing = true;
        Ticks(2);

        Assert.True(_audio.MusicHeld);
        Assert.Contains(berth, _sink.Held);
        Assert.Equal("Ambient music waits while a module plays.", _music.Control(MusicAction.Next));
        Assert.Equal("Ambient music waits while a module plays.", _music.Control(MusicAction.Resume));

        _playing = false;
        Ticks(1);

        Assert.NotEqual("Ambient music waits while a module plays.", _music.Control(MusicAction.Next));
    }

    [Fact]
    public void ChatterIsRefusedWhileAModulePlaysAndCalloutsAreNot()
    {
        _playing = true;
        Ticks(1);

        _audio.Enqueue(On(AudioChannel.Overheard, "chatter"));
        Assert.Empty(_sink.Started);

        _audio.Enqueue(On(AudioChannel.Speech, "callout"));
        Assert.Equal("callout", Assert.Single(_sink.Started).Name);
        _sink.PlayOutAll();

        _playing = false;
        Ticks(1);
        _audio.Enqueue(On(AudioChannel.Overheard, "chatter"));
        Assert.Equal("chatter", _sink.Started[^1].Name);
    }

    [Fact]
    public void ABookEndingDoesNotEndTheModulesHold()
    {
        _playing = true;
        Ticks(1);
        _audio.MediaPlays(true);
        _music.Yield(MusicYield.Book, yielding: true);
        Assert.Equal("Ambient music waits while a book is read.", _music.Control(MusicAction.Next));

        _audio.MediaPlays(false);
        _music.Yield(MusicYield.Book, yielding: false);
        Ticks(1);

        _audio.Enqueue(On(AudioChannel.Overheard, "chatter"));
        Assert.Empty(_sink.Started);
        Assert.Equal("Ambient music waits while a module plays.", _music.Control(MusicAction.Next));
    }
}
