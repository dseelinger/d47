using System.Diagnostics;
using D47.Core.Listening;
using Microsoft.Extensions.Logging;

namespace D47.Stt;

/// <summary>
/// Transcribes on this machine with one engine per <see cref="SpeechRuntime"/>, at most one of which has a
/// model loaded. Loads, transcriptions and unloads run one at a time.
/// </summary>
public sealed class LocalTranscriber : ILocalTranscriber
{
    private readonly IReadOnlyList<ILocalEngine> _engines;
    private readonly ILogger<LocalTranscriber> _logger;
    private readonly SemaphoreSlim _one = new(1, 1);

    /// <summary>Guards the pending load: the generation counter and the completion behind <see cref="Ready"/>.</summary>
    private readonly Lock _loadGate = new();

    /// <summary>Non-null while a load is pending.</summary>
    private TaskCompletionSource? _pending;

    /// <summary>Bumped by every request, so an older one can tell it has been superseded.</summary>
    private int _generation;

    /// <summary>The engine whose model is loaded, or null for none.</summary>
    private volatile ILocalEngine? _current;

    /// <summary>The file and the GPU flag the current load was asked with.</summary>
    private (string Path, bool UseGpu)? _loaded;

    private bool _disposed;

    public LocalTranscriber(ILoggerFactory loggers)
        : this(
            [
                new WhisperEngine(loggers.CreateLogger<WhisperEngine>()),
                new CrispAsrEngine(AppContext.BaseDirectory, loggers.CreateLogger<CrispAsrEngine>()),
            ],
            loggers.CreateLogger<LocalTranscriber>())
    {
    }

    /// <summary>Takes ownership of <paramref name="engines"/>, one per runtime.</summary>
    internal LocalTranscriber(IReadOnlyList<ILocalEngine> engines, ILogger<LocalTranscriber> logger)
    {
        _engines = engines;
        _logger = logger;
    }

    /// <summary>The id of the loaded model, or null.</summary>
    public string? Model { get; private set; }

    public bool IsReady => _current is not null;

    /// <summary>Why it is not ready, when it is not.</summary>
    public string? Unavailable { get; private set; }

    public bool IsLoading
    {
        get
        {
            lock (_loadGate)
            {
                return _pending is not null;
            }
        }
    }

    public Task Ready
    {
        get
        {
            lock (_loadGate)
            {
                return _pending?.Task ?? Task.CompletedTask;
            }
        }
    }

    /// <summary>How many threads inference gets, from how many the machine has (#182).</summary>
    internal static int ThreadsFor(int processors) => Math.Clamp(processors - 4, 4, 16);

    public Task<bool> LoadAsync(SpeechModel model, string path, bool useGpu)
    {
        if (_disposed)
        {
            Unavailable = "The transcriber has been shut down.";
            return Task.FromResult(false);
        }

        int mine;

        lock (_loadGate)
        {
            mine = ++_generation;
            _pending ??= new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        return Task.Run(() =>
        {
            try
            {
                if (Superseded(mine))
                {
                    return false;
                }

                var loaded = Load(mine, model, path, useGpu);

                return !Superseded(mine) && loaded;
            }
            finally
            {
                Settle(mine);
            }
        });
    }

    /// <summary>Whether a newer request has arrived since this one was made.</summary>
    private bool Superseded(int generation)
    {
        lock (_loadGate)
        {
            return _generation != generation;
        }
    }

    /// <summary>Completes <see cref="Ready"/>, but only for the request that is still the current one.</summary>
    private void Settle(int generation)
    {
        TaskCompletionSource? pending;

        lock (_loadGate)
        {
            if (_generation != generation)
            {
                return;
            }

            pending = _pending;
            _pending = null;
        }

        pending?.TrySetResult();
    }

    /// <summary>Supersedes any pending load and releases whatever is waiting on <see cref="Ready"/>.</summary>
    private void CancelPending()
    {
        TaskCompletionSource? pending;

        lock (_loadGate)
        {
            _generation++;
            pending = _pending;
            _pending = null;
        }

        pending?.TrySetResult();
    }

    /// <summary>Loads a model file, replacing whatever was loaded before, in any runtime.</summary>
    private bool Load(int generation, SpeechModel model, string path, bool useGpu)
    {
        _one.Wait();

        try
        {
            // Asked again: the semaphore does not serve waiters in order, so a newer request may have run first.
            if (Superseded(generation))
            {
                return false;
            }

            if (_current is not null && _loaded == (path, useGpu))
            {
                return true;
            }

            UnloadCore();

            var engine = _engines.Single(candidate => candidate.Runtime == model.Runtime);

            Unavailable = engine.Load(path, model.Id, useGpu);

            if (Unavailable is not null)
            {
                return false;
            }

            Model = model.Id;
            _loaded = (path, useGpu);
            _current = engine;

            return true;
        }
        finally
        {
            _one.Release();
        }
    }

    public async Task<Transcription> TranscribeAsync(
        Utterance utterance,
        IReadOnlyList<string> properNouns,
        CancellationToken cancellationToken = default)
    {
        // Before the engine is read: a press made while the model is still loading is answered by that
        // model, not by the absence of one (#147).
        await Ready.ConfigureAwait(false);

        if (_current is null)
        {
            return new Transcription(string.Empty);
        }

        // One at a time.
        await _one.WaitAsync(cancellationToken).ConfigureAwait(false);

        var stopwatch = Stopwatch.StartNew();

        try
        {
            if (_current is not { } engine)
            {
                return new Transcription(string.Empty);
            }

            var heard = await engine
                .TranscribeAsync(utterance, properNouns, cancellationToken)
                .ConfigureAwait(false);

            _logger.LogInformation(
                "Transcribed {Seconds:0.#}s of audio in {Elapsed}ms with {Nouns} name hints on {Threads} threads",
                utterance.Duration.TotalSeconds,
                stopwatch.ElapsedMilliseconds,
                properNouns.Count,
                ThreadsFor(Environment.ProcessorCount));

            return heard with { Elapsed = stopwatch.Elapsed, Model = Model };
        }
        catch (OperationCanceledException)
        {
            return new Transcription(string.Empty) { Elapsed = stopwatch.Elapsed, Model = Model };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Transcription failed");
            return new Transcription(string.Empty) { Elapsed = stopwatch.Elapsed, Model = Model };
        }
        finally
        {
            _one.Release();
        }
    }

    public void Unload()
    {
        if (_disposed)
        {
            return;
        }

        CancelPending();

        _one.Wait();

        try
        {
            UnloadCore();
        }
        finally
        {
            _one.Release();
        }
    }

    private void UnloadCore()
    {
        var engine = _current;

        _current = null;
        _loaded = null;
        Model = null;

        engine?.Unload();
    }

    /// <summary>Teardown, once, at the end of the process.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        CancelPending();

        _one.Wait();

        try
        {
            UnloadCore();

            foreach (var engine in _engines)
            {
                engine.Dispose();
            }
        }
        finally
        {
            _one.Release();
            _one.Dispose();
        }
    }
}
