using D47.Core.Storage;
using Microsoft.Extensions.Logging;

namespace D47.Core.Input;

/// <summary>The Commander's bindings, re-read when Elite rewrites them (remediation.md 16, item 2).</summary>
public sealed class BindsWatch
{
    /// <summary>What a tick that could not read the files reports.</summary>
    private const string Unreadable = "unreadable";

    private readonly IFileSystem _fileSystem;
    private readonly string _bindingsDirectory;
    private readonly IReadOnlyList<string> _gameDirectories;
    private readonly ILogger _logger;
    private readonly Lock _gate = new();

    /// <summary>
    /// How many consecutive polls will retry a read that could not be made, before the watcher stops
    /// asking and waits for the files to move again.
    /// </summary>
    private const int RetryPolls = 30;

    private EliteBinds _current;

    /// <summary>The presets whose files are watched. Touched only by <see cref="Poll"/>.</summary>
    private IReadOnlyList<ActivePreset> _presets;

    private string _stamp;
    private int _retries;

    /// <summary>A resolve has been dispatched and its result not yet adopted. Touched only by <see cref="Poll"/>.</summary>
    private bool _resolving;

    /// <summary>The finished resolve, written by the dispatched work and taken by <see cref="Poll"/>.</summary>
    private Resolved? _resolved;

    /// <summary>The <see cref="ProfileLoads"/> count the adopted bindings include.</summary>
    private int _loadsSeen;

    private readonly PresetFallbackTracker _fallback;

    /// <summary>Resolves once, immediately, so the first caller sees the same thing it always did.</summary>
    public BindsWatch(IFileSystem fileSystem, string bindingsDirectory, IEnumerable<string> gameDirectories, ILogger logger)
    {
        _bindingsDirectory = bindingsDirectory;
        _gameDirectories = [.. gameDirectories];
        _logger = logger;
        _fileSystem = fileSystem;

        var active = BindsResolver.Resolve(_fileSystem, _bindingsDirectory, _gameDirectories, logger);

        _current = active.Binds;
        _presets = active.Presets;

        // An unreadable stamp matches no later one, so the first poll reads the files again.
        _stamp = active.Unreadable ? Unreadable : Stamp(_presets);
        _fallback = new PresetFallbackTracker(_bindingsDirectory, active.Presets, logger);
    }

    /// <summary>Runs a resolve off the calling thread; the tick polls and must not walk the game folders.</summary>
    public Action<Action> Dispatch { get; init; } = work => _ = Task.Run(work);

    /// <summary>
    /// A count that moves before and after d47 writes a profile's files, and so is odd during the write. A change made
    /// then is not taken for Elite's.
    /// </summary>
    public Func<int> ProfileLoads { get; init; } = () => 0;

    /// <summary>The saved profile names, read with the bindings off the tick.</summary>
    public Func<IReadOnlyList<string>> SavedProfiles { get; init; } = () => [];

    /// <summary>Whether the named profile has exactly the current files, asked off the tick.</summary>
    public Func<string, bool> HoldsCurrentSet { get; init; } = _ => false;

    /// <summary>Elite's change from a preset of the Commander's to a shipped one while it is in effect, or null.</summary>
    public PresetFallback? Fallback => _fallback.Current;

    /// <summary>What is bound right now.</summary>
    public EliteBinds Current
    {
        get
        {
            lock (_gate)
            {
                return _current;
            }
        }
    }

    /// <summary>
    /// Starts a re-read through <see cref="Dispatch"/> if a watched file moved, and adopts a finished one; true when
    /// the bindings were replaced. One re-read runs at a time, and <see cref="Current"/> holds the previous bindings
    /// until a later poll adopts the new ones.
    /// </summary>
    public bool Poll()
    {
        if (!_resolving)
        {
            // Read before the stamp, which then covers whatever these loads wrote.
            var loads = ProfileLoads();
            var now = Stamp(_presets);

            // An unreadable stamp says nothing about whether the files moved; the next poll looks again.
            if (string.Equals(now, Unreadable, StringComparison.Ordinal))
            {
                return false;
            }

            if (string.Equals(now, _stamp, StringComparison.Ordinal))
            {
                MarkSeen(loads);
                return false;
            }

            _resolving = true;
            Dispatch(() => Volatile.Write(ref _resolved, Resolve(now)));
        }

        if (Interlocked.Exchange(ref _resolved, null) is not { } resolved)
        {
            return false;
        }

        _resolving = false;

        return Adopt(resolved);
    }

    /// <summary>Runs off the tick. Never throws: a failure is an unreadable result.</summary>
    private Resolved Resolve(string startedAt)
    {
        try
        {
            var active = BindsResolver.Resolve(_fileSystem, _bindingsDirectory, _gameDirectories, _logger);

            var loads = ProfileLoads();
            var saved = SavedProfiles();
            var copies = PresetFallback.CopiesBefore(saved, HoldsCurrentSet);

            // Taken from the files resolved, which a preset switch changes.
            return new Resolved(active, startedAt, Stamp(active.Presets), loads, PresetFallback.Named(saved), copies);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "The bindings could not be resolved");

            return new Resolved(
                new ResolvedBinds(EliteBinds.None, [], Unreadable: true),
                startedAt,
                startedAt,
                Loads: 0,
                Profiles: [],
                Copies: 0);
        }
    }

    private bool Adopt(Resolved resolved)
    {
        // **A read that failed never replaces one that worked** (#24).
        if (resolved.Active.Unreadable)
        {
            if (_retries < RetryPolls)
            {
                _retries++;

                // The stamp is not advanced, so the next poll starts another re-read.
                _logger.LogWarning(
                    "The bindings could not be re-read this time; keeping the {Count} already "
                    + "loaded and trying again ({Attempt} of {Limit})",
                    _current.Bindings.Count,
                    _retries,
                    RetryPolls);

                return false;
            }

            // Out of attempts until a file moves, the one that could not be read included.
            if (resolved.Active.Presets.Count > 0)
            {
                _presets = resolved.Active.Presets;
                _stamp = resolved.Stamp;
            }
            else
            {
                _stamp = resolved.StartedAt;
            }

            _retries = 0;

            _logger.LogWarning(
                "The bindings still could not be read after {Limit} attempts; keeping the "
                + "{Count} already loaded",
                RetryPolls,
                _current.Bindings.Count);

            return false;
        }

        _retries = 0;
        _stamp = resolved.Stamp;
        _presets = resolved.Active.Presets;
        FollowPreset(resolved);

        lock (_gate)
        {
            _current = resolved.Active.Binds;
        }

        // The preset is named because the two changes read very differently in a log: a rebind keeps the name
        // and moves one key, and a preset switch can move all of them.
        _logger.LogInformation(
            "The bindings file changed; re-read {Count} bindings from preset {Preset}",
            resolved.Active.Binds.Bindings.Count,
            resolved.Active.Binds.PresetsInUse ?? "none");

        return true;
    }

    private static bool IsLoading(int loads) => loads % 2 != 0;

    /// <summary>A load still being written is not seen until it has finished.</summary>
    private void MarkSeen(int loads)
    {
        if (!IsLoading(loads))
        {
            _loadsSeen = loads;
        }
    }

    private void FollowPreset(Resolved resolved)
    {
        var loadedByD47 = IsLoading(resolved.Loads) || resolved.Loads != _loadsSeen;
        MarkSeen(resolved.Loads);

        _fallback.Follow(resolved.Active.Presets, loadedByD47, resolved.Profiles, resolved.Copies);
    }

    /// <summary>What the watched files look like right now, as one comparable string.</summary>
    private string Stamp(IReadOnlyList<ActivePreset> presets)
    {
        var parts = new List<string>();

        try
        {
            if (Directory.Exists(_bindingsDirectory))
            {
                foreach (var start in Directory
                             .EnumerateFiles(_bindingsDirectory, "StartPreset*")
                             .Order(StringComparer.OrdinalIgnoreCase))
                {
                    parts.Add(Of(start));
                }
            }
            else
            {
                // Recorded rather than skipped: an absent folder becoming a present one is Elite being
                // installed or run for the first time, and is worth a re-read.
                parts.Add("no bindings folder");
            }

            parts.AddRange(presets
                .Select(preset => preset.SourceFile)
                .OfType<string>()
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Select(Of));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A file being written as it is asked about is the normal case here — Elite saves bindings while
            // d47 is polling.
            return Unreadable;
        }

        return string.Join("|", parts);

        static string Of(string path)
        {
            var info = new FileInfo(path);

            return info.Exists
                ? $"{path}@{info.LastWriteTimeUtc.Ticks}:{info.Length}"
                : $"{path}@gone";
        }
    }

    /// <param name="StartedAt">The stamp that prompted the re-read.</param>
    /// <param name="Stamp">The stamp taken just after it, of the files it landed on.</param>
    /// <param name="Loads">The profile load count, read after the files and before the stamp.</param>
    /// <param name="Profiles">The saved profiles the Commander named.</param>
    /// <param name="Copies">How many automatic copies were made before the set that was read.</param>
    private sealed record Resolved(
        ResolvedBinds Active,
        string StartedAt,
        string Stamp,
        int Loads,
        IReadOnlyList<string> Profiles,
        int Copies);
}
