using D47.Core.Audio;

namespace D47.Core.Modules;

/// <summary>
/// Follows on the tick whether d47 is using the speakers or the microphone, for the modules to be told, and whether a
/// module plays audio of its own, which ambient music and overheard chatter give way to.
/// </summary>
/// <param name="anyPlaying">Whether any module says it is playing.</param>
/// <param name="tellBusy">Given each change of the busy state; must not block.</param>
public sealed class ModuleAudio(AudioArbiter audio, AmbientMusic music, Func<bool> anyPlaying, Action<bool> tellBusy)
{
    /// <summary>How long d47 has to be quiet before the modules are told, longer than the gap between two queued lines.</summary>
    public static readonly TimeSpan Settle = TimeSpan.FromMilliseconds(500);

    private bool _busy;
    private bool _playing;

    /// <summary>When d47 went quiet while the modules were last told it was busy, or null.</summary>
    private DateTimeOffset? _quietSince;

    public void Tick(DateTimeOffset now)
    {
        FollowBusy(now);
        FollowPlaying();
    }

    private void FollowBusy(DateTimeOffset now)
    {
        if (audio.InUse)
        {
            _quietSince = null;
            Tell(true);
        }
        else if (_busy && now - (_quietSince ??= now) >= Settle)
        {
            Tell(false);
        }
    }

    private void Tell(bool busy)
    {
        if (_busy != busy)
        {
            _busy = busy;
            tellBusy(busy);
        }
    }

    private void FollowPlaying()
    {
        var playing = anyPlaying();

        if (_playing != playing)
        {
            _playing = playing;
            audio.ModulePlays(playing);
            music.Yield(MusicYield.Module, playing);
        }
    }
}
