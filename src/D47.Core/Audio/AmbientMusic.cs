using D47.Core.Journal;

namespace D47.Core.Audio;

/// <summary>What the Commander can do to the ambient music by hand.</summary>
public enum MusicAction
{
    Pause,
    Resume,
    Next,
    Previous,
}

/// <summary>What a thumbs down said, and the path of the own track it deleted, or null when it deleted none.</summary>
public sealed record ThumbsDownReply(string Said, string? Deleted = null);

/// <summary>What ambient music steps aside for.</summary>
public enum MusicYield
{
    Podcast,
    Book,
    Video,
    Module,
}

/// <summary>What the audio player tool does to the player.</summary>
public enum AudioPlayerAction
{
    Open,
    Close,
    Toggle,
}

/// <summary>
/// What the transport controls show: the track, whether it is playing, whether the Commander paused it, and
/// whether it faded out with nothing happening.
/// </summary>
/// <summary>
/// What the ambience is doing. <paramref name="Startable"/>: nothing plays, Elite is closed and the music is not muted,
/// so play or next starts the folder in <paramref name="Folder"/>.
/// </summary>
public sealed record MusicState(string? Track, bool Playing, bool Paused, bool Idle = false, string? Folder = null, bool Startable = false);

/// <summary>
/// The ambience layer and its transport: follows the situation, starts the next track, and holds the
/// Commander's pause. Pause is session state; the mute setting is separate and saved. While Elite is not running
/// nothing starts on its own; play, next and previous start the last folder that played, and that music carries on
/// until Elite starts or exits. A one-shot folder plays one cue that keeps the
/// slot to its end, then hands back to the situation current at that moment.
/// After <see cref="IdleWatch.Threshold"/> with nothing happening the track fades out and is held, and it
/// fades back in on the next activity.
/// </summary>
public sealed class AmbientMusic(
    AudioArbiter audio,
    Func<CueLibrary> library,
    Random? shuffle = null,
    MusicRejects? rejects = null,
    Func<string, bool>? deleteFile = null,
    string? lastFolder = null)
{
    public static readonly TimeSpan IdleFadeOut = TimeSpan.FromSeconds(10);

    public static readonly TimeSpan WakeFadeIn = TimeSpan.FromSeconds(3);

    private readonly Lock _gate = new();

    private Ambience? _drawn;
    private readonly HashSet<string> _deletedOwn = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<MusicTrack> _played = [];
    private MusicTrack? _current;

    /// <summary>The track that last ended or was skipped, which the next draw avoids repeating.</summary>
    private MusicTrack? _left;
    private bool _paused;
    private bool _running;
    private string? _cue;
    private string? _spent;
    private GameStatus? _status;
    private string? _track;
    private bool _atSettlement;
    private bool _inGroundConflict;
    private readonly IdleWatch _watch = new();
    private string? _target;
    private bool _idle;
    private string? _lastFolder = lastFolder;

    /// <summary>True while music the Commander started with Elite closed is playing or paused.</summary>
    private bool _byCommander;

    /// <summary>What holds the slot's music: nothing starts while any does, and the live track stays held.</summary>
    private readonly HashSet<MusicYield> _yieldingTo = [];

    /// <summary>True while a podcast or a book holds the slot's music.</summary>
    private bool _yielding;

    /// <summary>How long the live track takes to fade out when a podcast or a book starts.</summary>
    public static readonly TimeSpan YieldFadeOut = TimeSpan.FromSeconds(2);

    /// <summary>The last situation folder a track played from, skipping one-shot folders; null before any has.</summary>
    public string? LastFolder
    {
        get
        {
            lock (_gate)
            {
                return _lastFolder;
            }
        }
    }

    /// <summary>1 when a voice turn or a transport key happened since the last <see cref="Follow"/>.</summary>
    private int _stirred;

    /// <summary>Raised after the track or the paused state changes, outside any lock.</summary>
    public event Action<MusicState>? Changed;

    /// <summary>
    /// Raised outside any lock when a library track has been played: it ended, or was skipped or thumbed down. A
    /// track that is shelved, held by a pause or the idle fade, restarted by Previous, or stopped by a mute is not.
    /// </summary>
    public event Action<MusicTrack>? Played;

    public MusicState State
    {
        get
        {
            lock (_gate)
            {
                return Snapshot();
            }
        }
    }

    /// <summary>
    /// Points the ambience at the current situation, at the tick's time, given this tick's journal events. A
    /// change of folder shelves the old track and continues the new folder's shelved track, or starts its next
    /// one. A one-shot folder plays one track instead, and a change during it waits for it to end. Only the
    /// tick calls it, and it is the only source of time for going idle. <paramref name="atSettlement"/> and
    /// <paramref name="inGroundConflict"/> are <see cref="SettlementVisit"/>'s state.
    /// </summary>
    public void Follow(
        GameStatus status,
        string? musicTrack,
        DateTimeOffset now = default,
        IReadOnlyList<JournalEvent>? events = null,
        bool atSettlement = false,
        bool inGroundConflict = false)
    {
        lock (_gate)
        {
            if (!_running)
            {
                return;
            }

            _status = status;
            _track = musicTrack;
            _atSettlement = atSettlement;
            _inGroundConflict = inGroundConflict;
            audio.DropStaleMusic(now);

            var target = Situations.For(status, musicTrack, library(), atSettlement, inGroundConflict);
            var oneShot = Situations.OneShot.Contains(target);
            var changed = Idle(target, events ?? [], now);

            if (_yielding)
            {
                return;
            }

            if (!oneShot)
            {
                _spent = null;
            }

            if (_cue is not null)
            {
                if (oneShot && !string.Equals(target, _cue, StringComparison.OrdinalIgnoreCase))
                {
                    StartCue(target, now);
                    changed = true;
                }
                else
                {
                    return;
                }
            }

            if (oneShot
                && _cue is null
                && !string.Equals(target, _spent, StringComparison.OrdinalIgnoreCase)
                && StartCue(target, now))
            {
                changed = true;
            }
            else if (_cue is null && Change(oneShot ? Situations.For(status, library(), atSettlement, inGroundConflict) : target, now))
            {
                changed = true;
            }

            if (!changed)
            {
                return;
            }
        }

        Raise();
    }

    /// <summary>Feeds the idle watch and fades out when idle starts or back in when it ends. True when either happened.</summary>
    private bool Idle(string target, IReadOnlyList<JournalEvent> events, DateTimeOffset now)
    {
        if (Interlocked.Exchange(ref _stirred, 0) == 1)
        {
            _watch.Stir(now);
        }

        _watch.Observe(events, now);

        if (!string.Equals(target, _target, StringComparison.OrdinalIgnoreCase))
        {
            _target = target;
            _watch.Stir(now);
        }

        var idle = _watch.IsIdle(now);

        if (idle == _idle || _cue is not null)
        {
            return false;
        }

        if (_yielding)
        {
            _idle = idle;
            return false;
        }

        if (idle)
        {
            _idle = true;

            if (!_paused && !audio.FadeOutMusic(IdleFadeOut) && !audio.Activity.MusicPlaying)
            {
                _current = null;
            }
        }
        else
        {
            Wake();
        }

        return true;
    }

    /// <summary>Ends idle, fading the held track back in, or starting one when none is held. A pause stays.</summary>
    private void Wake()
    {
        _idle = false;

        if (_paused || audio.Mix.Music.Muted)
        {
            return;
        }

        if (audio.MusicHeld)
        {
            audio.ResumeMusic(WakeFadeIn);
        }
        else if (!audio.Activity.MusicPlaying)
        {
            Continue(WakeFadeIn);
        }
    }

    /// <summary>
    /// A podcast or a book started or ended. While anything is yielded to, the live track fades out and is held, and
    /// nothing starts it or another; once nothing is, the held track continues, or one starts for the situation now,
    /// unless paused, idle, muted or not playing.
    /// </summary>
    public void Yield(MusicYield to, bool yielding)
    {
        lock (_gate)
        {
            if (yielding)
            {
                _yieldingTo.Add(to);
            }
            else
            {
                _yieldingTo.Remove(to);
            }

            var held = _yieldingTo.Count > 0;

            if (held == _yielding)
            {
                return;
            }

            _yielding = held;

            if (held)
            {
                if (!_paused && !_idle && !audio.FadeOutMusic(YieldFadeOut) && !audio.Activity.MusicPlaying)
                {
                    _current = null;
                }
            }
            else if (Plays && !_paused && !_idle && !audio.Mix.Music.Muted)
            {
                if (audio.MusicHeld)
                {
                    audio.ResumeMusic(WakeFadeIn);
                }
                else if (!audio.Activity.MusicPlaying)
                {
                    if (_running)
                    {
                        CurrentAmbience.Enter(Underlying());
                    }

                    Continue(WakeFadeIn);
                }
            }
        }

        Raise();
    }

    /// <summary>A voice turn started. Safe from any thread; the next <see cref="Follow"/> counts it.</summary>
    public void TurnStarted() => Interlocked.Exchange(ref _stirred, 1);

    private bool Change(string situation, DateTimeOffset now)
    {
        if (!CurrentAmbience.Enter(situation)
            || string.Equals(CurrentAmbience.Folder(library()), audio.MusicFolder, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var from = audio.MusicFolder;
        var to = CurrentAmbience.Folder(library());
        var faded = audio.ShelveMusic(now, from is null ? null : Crossfade.Between(from, to));
        _current = null;

        if (!_paused)
        {
            Continue(faded ? Crossfade.Between(from!, to) : null);
        }

        return true;
    }

    /// <summary>Plays one track of a one-shot folder, replacing the live one. False when muted or paused.</summary>
    private bool StartCue(string folder, DateTimeOffset now)
    {
        _spent = folder;

        if (_paused || audio.Mix.Music.Muted || CurrentAmbience.Draw(folder, library(), _left) is not { } track)
        {
            return false;
        }

        var from = audio.MusicFolder;
        var length = from is null ? (TimeSpan?)null : Crossfade.Between(from, folder);
        var faded = audio.ShelveMusic(now, length);
        audio.PlayMusic(track, folder, afterGap: false, faded ? length : null);
        _current = track;
        _cue = folder;
        return true;
    }

    /// <summary>Hands the slot back to the situation current now, continuing its shelved track if it has one.</summary>
    private void EndCue()
    {
        _cue = null;
        CurrentAmbience.Enter(Underlying());
        _current = null;

        if (!_paused && !_yielding)
        {
            Continue(null);
        }
    }

    /// <summary>Drops a live cue without playing anything; the stopped track is the caller's.</summary>
    private void LeaveCue()
    {
        if (_cue is not null)
        {
            _cue = null;
            CurrentAmbience.Enter(Underlying());
        }
    }

    /// <summary>The situation for the last status and track, skipping a one-shot folder.</summary>
    private string Underlying()
    {
        var status = _status ?? new GameStatus();
        var target = Situations.For(status, _track, library(), _atSettlement, _inGroundConflict);
        return Situations.OneShot.Contains(target) ? Situations.For(status, library(), _atSettlement, _inGroundConflict) : target;
    }

    /// <summary>A track ended on its own.</summary>
    public void TrackFinished()
    {
        lock (_gate)
        {
            Leave(_current);
            _current = null;

            if (_cue is not null)
            {
                EndCue();
            }
            else if (Plays && !_paused && !_idle && !_yielding)
            {
                StartNext(afterGap: true);
            }
        }

        Raise();
    }

    /// <summary>The mute setting changed: muting stops every track, unmuting starts one unless paused.</summary>
    public void MuteChanged(bool muted)
    {
        lock (_gate)
        {
            if (muted)
            {
                audio.StopMusic();
                _current = null;
                LeaveCue();
            }
            else if (Plays && !_paused && !_idle && !_yielding && !audio.Activity.MusicPlaying)
            {
                StartNext();
            }
        }

        Raise();
    }

    /// <summary>
    /// The library lost tracks: stops every track, held ones included, and starts the next one from the
    /// library as it is now unless paused, idle, muted, or Elite is not running and the Commander started nothing.
    /// </summary>
    public void Restart()
    {
        lock (_gate)
        {
            audio.StopMusic();
            _current = null;
            LeaveCue();

            if (Plays && !_paused && !_idle && !_yielding && !audio.Mix.Music.Muted)
            {
                StartNext();
            }
        }

        Raise();
    }

    /// <summary>
    /// Whether Elite is running. Stopping stops every track and keeps <see cref="LastFolder"/>; starting leaves the next
    /// <see cref="Follow"/> to start or crossfade to the situation it finds.
    /// </summary>
    public void GameRunning(bool running)
    {
        lock (_gate)
        {
            if (running == _running)
            {
                return;
            }

            _running = running;
            _byCommander = false;
            _watch.Reset();
            _target = null;
            _idle = false;

            if (!running)
            {
                audio.StopMusic();
                _current = null;
                _cue = null;
                _spent = null;
                _drawn = null;
            }
        }

        Raise();
    }

    /// <summary>Whether a finished track or an unmute starts the next one.</summary>
    private bool Plays => _running || _byCommander;

    /// <summary>With Elite closed, points the ambience at the last folder and lets the music carry on.</summary>
    private void StartByCommander()
    {
        if (_running)
        {
            return;
        }

        if (!_byCommander)
        {
            CurrentAmbience.Enter(_lastFolder ?? Situations.General);
        }

        _byCommander = true;
    }

    private Ambience CurrentAmbience => _drawn ??= new Ambience(shuffle, IsRejected);

    private bool IsRejected(MusicTrack track) =>
        IsRejected(rejects, track) || (track.OwnPath is { } path && _deletedOwn.Contains(path));

    private static bool IsRejected(MusicRejects? rejects, MusicTrack track) =>
        rejects is not null
        && track is { PackFolder: { } folder, PackFile: { } file }
        && rejects.Contains(folder, file);

    /// <summary>
    /// Moves the playing track from the Commander's own folder to the Recycle Bin and skips it. A library
    /// track is queued for deletion and skipped when <paramref name="queueLibrary"/> is true, and refused
    /// otherwise.
    /// </summary>
    public ThumbsDownReply ThumbsDown(bool queueLibrary)
    {
        ThumbsDownReply reply;

        lock (_gate)
        {
            var live = _current is not null && audio.Activity.MusicPlaying && !_yielding;

            if (!live)
            {
                return new("No music is playing.");
            }

            if (_current is { OwnPath: { } own } ownTrack)
            {
                reply = DeleteOwn(ownTrack.Name, own);
            }
            else if (!queueLibrary || rejects is null)
            {
                return new("Thumbs down on library tracks is for the library's maintainer.");
            }
            else if (_current is { PackFolder: { } folder, PackFile: { } file })
            {
                var added = rejects.Add(folder, file);
                var queued = rejects.Count;

                Interlocked.Exchange(ref _stirred, 1);
                _idle = false;
                var next = Skip();

                reply = new($"{(added ? "Queued" : "Already queued")} {Path.GetFileNameWithoutExtension(file)}. "
                       + $"{queued} track{(queued == 1 ? " is" : "s are")} queued for deletion. {next}");
            }
            else
            {
                return new("Thumbs down is not available for this track.");
            }
        }

        Raise();
        return reply;
    }

    private ThumbsDownReply DeleteOwn(string name, string path)
    {
        Interlocked.Exchange(ref _stirred, 1);
        _idle = false;
        audio.SkipMusic();
        _deletedOwn.Add(path);

        var deleted = false;

        try
        {
            deleted = deleteFile?.Invoke(path) == true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Reported below as a file that could not be deleted.
        }

        if (!deleted)
        {
            _deletedOwn.Remove(path);
        }

        var next = Skip();
        return deleted
            ? new($"Deleted {name} and moved it to the Recycle Bin. {next}", path)
            : new($"Could not delete {name}; it may be locked or read-only. {next}");
    }

    /// <summary>
    /// How far the live track has played and how long it is; see <see cref="AudioArbiter.MusicProgress"/>. Null while
    /// a podcast or a book holds the music.
    /// </summary>
    public TrackProgress? Progress()
    {
        lock (_gate)
        {
            return _yielding ? null : audio.MusicProgress();
        }
    }

    /// <summary>
    /// Moves the live track to <paramref name="to"/>, counted as Commander activity; see <see cref="AudioArbiter.SeekMusic"/>.
    /// False while a podcast or a book holds the music.
    /// </summary>
    public bool Seek(TimeSpan to)
    {
        lock (_gate)
        {
            if (_yielding)
            {
                return false;
            }

            Interlocked.Exchange(ref _stirred, 1);
            return audio.SeekMusic(to);
        }
    }

    /// <summary>Carries out one transport action and says what happened. Any action ends idle.</summary>
    public string Control(MusicAction action)
    {
        string said;

        lock (_gate)
        {
            if (_yielding && action != MusicAction.Pause)
            {
                return _yieldingTo.Contains(MusicYield.Podcast) ? "Ambient music waits while a podcast plays."
                    : _yieldingTo.Contains(MusicYield.Video) ? "Ambient music waits while a video plays."
                    : _yieldingTo.Contains(MusicYield.Book) ? "Ambient music waits while a book is read."
                    : "Ambient music waits while a module plays.";
            }

            Interlocked.Exchange(ref _stirred, 1);
            var waking = _idle;
            _idle = false;

            said = action switch
            {
                MusicAction.Pause => Pause(),
                MusicAction.Resume => Resume(waking ? WakeFadeIn : null),
                MusicAction.Previous => Back(),
                _ => Skip(),
            };
        }

        Raise();
        return said;
    }

    private string Pause()
    {
        if (_paused)
        {
            return "The music is already paused.";
        }

        _paused = true;
        audio.PauseMusic();
        return "Music paused.";
    }

    private string Resume(TimeSpan? fadeIn)
    {
        StartByCommander();

        _paused = false;

        if (audio.Mix.Music.Muted)
        {
            return "Ambient music is muted in the Audio mixer.";
        }

        if (audio.MusicHeld)
        {
            audio.ResumeMusic(fadeIn);
            return "Music resumed.";
        }

        if (audio.Activity.MusicPlaying)
        {
            return "The music is already playing.";
        }

        return Continue(fadeIn) ? "Music resumed." : NothingToPlay;
    }

    private string Skip()
    {
        StartByCommander();

        _paused = false;

        if (audio.Mix.Music.Muted)
        {
            return "Ambient music is muted in the Audio mixer.";
        }

        audio.SkipMusic();
        Leave(_current);
        _current = null;
        LeaveCue();
        return StartNext() ? "Next track." : NothingToPlay;
    }

    private string Back()
    {
        StartByCommander();

        _paused = false;

        if (audio.Mix.Music.Muted)
        {
            return "Ambient music is muted in the Audio mixer.";
        }

        var inCue = _cue is not null;
        var folder = audio.MusicFolder ?? CurrentAmbience.Playing;
        audio.SkipMusic();

        if (inCue)
        {
            Leave(_current);
            _left = null;
            _current = null;
            LeaveCue();
            return Continue() ? "Previous track." : NothingToPlay;
        }

        _left = null;

        // The library deletes a track once it has played, so a library track restarts rather than stepping back.
        if (_current is { PackFolder: not null } pack)
        {
            audio.PlayMusic(pack, folder, afterGap: false, fadeIn: null);
            return "Restarted this track.";
        }

        var (track, restarted) = CurrentAmbience.Previous(library(), _current);
        _current = track;

        if (track is null)
        {
            return NothingToPlay;
        }

        audio.PlayMusic(track, CurrentAmbience.Playing, afterGap: false, fadeIn: null);
        return restarted ? "Restarted this track." : "Previous track.";
    }

    private const string NothingToPlay = "There is no music to play. Drop tracks into data\\audio\\music.";

    /// <summary>Continues the folder's shelved track, or starts its next one. False when nothing plays.</summary>
    private bool Continue(TimeSpan? fadeIn = null)
    {
        if (audio.Mix.Music.Muted)
        {
            return false;
        }

        if (audio.UnshelveMusic(CurrentAmbience.Folder(library()), fadeIn) is { } shelved)
        {
            _current = shelved;
            return true;
        }

        return StartNext(fadeIn: fadeIn);
    }

    /// <summary>
    /// Starts the next track unless muted, after <see cref="AudioArbiter.MusicGap"/> when it follows a
    /// finished one. False when there is nothing to play.
    /// </summary>
    private bool StartNext(bool afterGap = false, TimeSpan? fadeIn = null)
    {
        if (audio.Mix.Music.Muted)
        {
            return false;
        }

        _current = CurrentAmbience.Next(library(), _left);

        if (_current is null)
        {
            return false;
        }

        audio.PlayMusic(_current, CurrentAmbience.Playing, afterGap, fadeIn);
        return true;
    }

    /// <summary>Asks the arbiter too, since "stop" silences the track without passing through here.</summary>
    private MusicState Snapshot()
    {
        var live = _current is not null && audio.Activity.MusicPlaying;
        var idle = live && _idle && !_paused;

        if (live && audio.MusicFolder is { } folder && !Situations.OneShot.Contains(folder))
        {
            _lastFolder = folder;
        }

        var startable = !live && !_running && !audio.Mix.Music.Muted;
        var shown = live ? audio.MusicFolder : startable ? _lastFolder ?? Situations.General : null;
        return new MusicState(live ? _current!.Name : null, live && !_paused && !_idle && !_yielding, _paused, idle, shown, startable);
    }

    /// <summary>Records that <paramref name="track"/> has played; a library track is reported by the next <see cref="Raise"/>.</summary>
    private void Leave(MusicTrack? track)
    {
        if (track is null)
        {
            return;
        }

        _left = track;

        if (track.PackFolder is not null)
        {
            _played.Add(track);
            CurrentAmbience.Spend(track);
        }
    }

    private void Raise()
    {
        MusicState state;
        MusicTrack[] played;

        lock (_gate)
        {
            state = Snapshot();
            played = [.. _played];
            _played.Clear();
        }

        Changed?.Invoke(state);

        foreach (var track in played)
        {
            Played?.Invoke(track);
        }
    }
}
