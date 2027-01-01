using D47.Core.Storage;
using Microsoft.Extensions.Logging;

namespace D47.Core.Input;

/// <summary>
/// Reads the <c>BindingLoadingErrors.log</c> Elite writes when a preset loads with errors. Elite leaves the file in
/// place, so one written before the running Elite started is ignored.
/// </summary>
/// <param name="eliteStarted">When the running Elite started, or null while it is not running. Called off the tick.</param>
public sealed class BindingErrorsWatch(
    IFileSystem files,
    string bindingsDirectory,
    Func<DateTimeOffset?> eliteStarted,
    ILogger logger)
{
    public const string FileName = "BindingLoadingErrors.log";

    /// <summary>How long before Elite's start the file may have been written and still count as that run's.</summary>
    public static readonly TimeSpan Margin = TimeSpan.FromSeconds(10);

    private static readonly TimeSpan Every = TimeSpan.FromSeconds(5);

    private readonly string _path = Path.Combine(bindingsDirectory, FileName);

    private DateTimeOffset? _lookedAt;
    private int _looking;
    private MissingControllers? _current;

    /// <summary>The run and the file last read. Touched only by the dispatched look.</summary>
    private (DateTimeOffset Run, FileState File)? _read;

    /// <summary>Runs a look off the calling thread; the tick polls and must not read the file.</summary>
    public Action<Action> Dispatch { get; init; } = work => _ = Task.Run(work);

    /// <summary>What the running Elite could not find, or null.</summary>
    public MissingControllers? Current => Volatile.Read(ref _current);

    /// <summary>Starts a look through <see cref="Dispatch"/> every few seconds, one at a time.</summary>
    public void Poll(DateTimeOffset now)
    {
        if (_lookedAt is { } last && now - last < Every)
        {
            return;
        }

        if (Interlocked.CompareExchange(ref _looking, 1, 0) != 0)
        {
            return;
        }

        _lookedAt = now;
        Dispatch(Look);
    }

    private void Look()
    {
        try
        {
            if (eliteStarted() is not { } run
                || files.Stat(_path) is not { } file
                || new DateTimeOffset(DateTime.SpecifyKind(file.Written, DateTimeKind.Utc)) < run - Margin)
            {
                _read = null;
                Volatile.Write(ref _current, null);
                return;
            }

            if (_read == (run, file))
            {
                return;
            }

            using var stream = files.OpenRead(_path);

            if (stream is null)
            {
                return;
            }

            using var reader = new StreamReader(stream);
            var devices = MissingControllers.Parse(reader);

            _read = (run, file);

            if (devices is not null)
            {
                logger.LogInformation("Elite could not find controllers its bindings use: {Devices}", string.Join(", ", devices));
            }

            Volatile.Write(ref _current, devices is null ? null : new MissingControllers(run, devices));
        }
        catch (Exception ex)
        {
            // Elite may have the file open; the next look tries again.
            logger.LogDebug(ex, "{File} could not be read", FileName);
        }
        finally
        {
            Volatile.Write(ref _looking, 0);
        }
    }
}
