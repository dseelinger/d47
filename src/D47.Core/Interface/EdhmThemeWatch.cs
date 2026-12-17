using D47.Core.Storage;
using Microsoft.Extensions.Logging;

namespace D47.Core.Interface;

/// <summary>
/// The Commander's current EDHM theme, re-read when EDHM rewrites it. A read that fails never replaces one that
/// worked, and a file that goes missing leaves the last theme read.
/// </summary>
public sealed class EdhmThemeWatch(IFileSystem fileSystem, string path, ILogger logger)
{
    /// <summary>How long a poll waits before reading again a file whose last read failed and which has not moved since.</summary>
    public static readonly TimeSpan RetryEvery = TimeSpan.FromSeconds(2);

    private readonly Lock _reading = new();

    private EdhmTheme? _current;

    /// <summary>The stamp of the last good read, boxed so the tick can read it without a lock.</summary>
    private Seen? _read;

    private FileState? _failedStamp;

    private int _busy;

    /// <summary>Touched only by <see cref="Poll"/>.</summary>
    private FileState? _triedStamp;

    /// <summary>Touched only by <see cref="Poll"/>.</summary>
    private DateTimeOffset _triedAt;

    public string Path => path;

    /// <summary>Runs a read off the calling thread; the tick polls and must not parse the file.</summary>
    public Action<Action> Dispatch { get; init; } = work => _ = Task.Run(work);

    /// <summary>The last theme read; null until one has been.</summary>
    public EdhmTheme? Current => Volatile.Read(ref _current);

    /// <summary>
    /// Starts a read through <see cref="Dispatch"/> when the file has moved since the last good read, and calls
    /// <paramref name="changed"/> from that read when it replaced <see cref="Current"/>. A read that failed is tried
    /// again after <see cref="RetryEvery"/>, or at once when the file moves again. Never blocks.
    /// </summary>
    public void Poll(DateTimeOffset now, Action changed)
    {
        if (Volatile.Read(ref _busy) == 1)
        {
            return;
        }

        var stamp = Stamp();

        if (stamp is null || stamp == Volatile.Read(ref _read)?.Stamp)
        {
            return;
        }

        if (stamp == _triedStamp && (now - _triedAt).Duration() < RetryEvery)
        {
            return;
        }

        _triedStamp = stamp;
        _triedAt = now;
        Volatile.Write(ref _busy, 1);

        Dispatch(() =>
        {
            try
            {
                if (Read())
                {
                    changed();
                }
            }
            finally
            {
                Volatile.Write(ref _busy, 0);
            }
        });
    }

    /// <summary>Reads the file now, on the calling thread; true when <see cref="Current"/> was replaced. Never throws.</summary>
    public bool Read()
    {
        lock (_reading)
        {
            var stamp = Stamp();

            if (stamp is null)
            {
                return false;
            }

            EdhmTheme? theme;

            try
            {
                theme = EdhmTheme.Read(fileSystem, path);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "The EDHM theme at {Path} could not be read", path);
                theme = null;
            }

            if (theme is null)
            {
                if (stamp != _failedStamp)
                {
                    _failedStamp = stamp;
                    logger.LogWarning(
                        "The EDHM theme at {Path} could not be read; keeping the colours in use and trying again", path);
                }

                return false;
            }

            _failedStamp = null;
            Volatile.Write(ref _read, new Seen(stamp.Value));
            Volatile.Write(ref _current, theme);
            logger.LogInformation("Read the EDHM theme at {Path}", path);

            return true;
        }
    }

    private FileState? Stamp()
    {
        try
        {
            return fileSystem.Stat(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private sealed record Seen(FileState Stamp);
}
