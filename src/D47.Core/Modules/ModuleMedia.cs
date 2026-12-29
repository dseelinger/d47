namespace D47.Core.Modules;

/// <summary>What a module has to play or resume, from its <c>notifications/d47/media</c>. The text is untrusted.</summary>
public sealed record ModuleMediaItem
{
    public const int MaxText = 200;

    /// <param name="played">Higher for each later <c>paused: false</c> from any module; 0 when this one has sent none since it started.</param>
    public ModuleMediaItem(string moduleId, string moduleName, string title, string? subtitle, bool paused, long played)
    {
        ModuleId = moduleId;
        ModuleName = moduleName;
        Title = ModuleTools.Cap(title, MaxText);
        Subtitle = string.IsNullOrWhiteSpace(subtitle) ? null : ModuleTools.Cap(subtitle, MaxText);
        Paused = paused;
        Played = played;
    }

    public string ModuleId { get; }

    /// <summary>The manifest's name.</summary>
    public string ModuleName { get; }

    public string Title { get; }

    public string? Subtitle { get; }

    public bool Paused { get; }

    public long Played { get; }
}

/// <summary>The module audio that can take the media keys.</summary>
/// <param name="PlayedLast">Whether nothing of d47's own has played since this module last played.</param>
public sealed record ModuleMediaNow(ModuleMediaItem Item, bool PlayedLast);

/// <summary>
/// Follows on the tick which played last, each module or d47's own stories, books, podcasts and videos, and picks the
/// module that can take the media keys. <see cref="Now"/> may be read on any thread.
/// </summary>
/// <param name="latest">What each running module last sent, without those that have nothing; must not block.</param>
public sealed class ModuleMedia(Func<IReadOnlyList<ModuleMediaItem>> latest)
{
    private readonly Lock _gate = new();

    /// <summary>The tick each module last played on, and the <see cref="ModuleMediaItem.Played"/> last seen, by module id.</summary>
    private readonly Dictionary<string, (long Tick, long Played)> _modules = new(StringComparer.Ordinal);

    private long _tick;
    private long _ownTick;
    private ModuleMediaNow? _shown;

    /// <summary>Raised on the tick after <see cref="Now"/> has changed.</summary>
    public event Action? Changed;

    /// <summary>
    /// The module that is not paused, else one that is, and of several the last to have sent <c>paused: false</c>; null
    /// when no module has anything to play.
    /// </summary>
    public ModuleMediaNow? Now
    {
        get
        {
            var chosen = latest().OrderBy(item => item.Paused).ThenByDescending(item => item.Played).FirstOrDefault();

            if (chosen is null)
            {
                return null;
            }

            lock (_gate)
            {
                return new ModuleMediaNow(
                    chosen,
                    chosen.Played > 0 && _modules.TryGetValue(chosen.ModuleId, out var seen) && seen.Tick > _ownTick);
            }
        }
    }

    /// <param name="ownPlays">Whether a story, book, podcast or video of d47's own plays, one held by a callout or the microphone included.</param>
    public void Tick(bool ownPlays)
    {
        var items = latest();

        lock (_gate)
        {
            _tick++;

            if (ownPlays)
            {
                _ownTick = _tick;
            }

            foreach (var item in items)
            {
                var seen = _modules.GetValueOrDefault(item.ModuleId);

                // A module that is not paused while d47 plays is waiting. One paused again since the last tick did play.
                var plays = !ownPlays && (!item.Paused || (item.Played > 0 && item.Played != seen.Played));

                _modules[item.ModuleId] = (plays ? _tick : seen.Tick, item.Played);
            }
        }

        var now = Now;

        if (_shown != now)
        {
            _shown = now;
            Changed?.Invoke();
        }
    }
}
