using D47.Core.Listening;
using Microsoft.Extensions.Logging;
using Whisper.net;

namespace D47.Stt;

/// <summary>
/// The no-speech probe (#196): tiny.en, promptless, with a semaphore of its own so it can run beside the
/// prompted pass. Its answer is the smallest <c>NoSpeechProbability</c> across the clip's segments.
/// </summary>
public sealed class WhisperNoSpeechProbe(ILogger<WhisperNoSpeechProbe> logger) : INoSpeechProbe
{
    /// <summary>The file the probe runs on, looked for in the models folder.</summary>
    private const string FileName = "ggml-tiny.en.bin";

    private readonly SemaphoreSlim _one = new(1, 1);

    private WhisperFactory? _factory;
    private WhisperProcessor? _processor;
    private string? _loadedFrom;
    private bool _missingSaid;
    private bool _disposed;

    public async Task<double?> NoSpeechAsync(
        Utterance utterance,
        string modelsFolder,
        CancellationToken cancellationToken = default)
    {
        if (_disposed)
        {
            return null;
        }

        await _one.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            if (_disposed || !EnsureLoaded(modelsFolder))
            {
                return null;
            }

            var noSpeech = 1d;
            var segments = 0;

            await foreach (var segment in _processor!
                               .ProcessAsync(utterance.Samples, cancellationToken)
                               .ConfigureAwait(false))
            {
                noSpeech = Math.Min(noSpeech, segment.NoSpeechProbability);
                segments++;
            }

            return segments == 0 ? null : noSpeech;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "The no-speech probe failed; the utterance is taken at its word");
            return null;
        }
        finally
        {
            _one.Release();
        }
    }

    /// <summary>Loads tiny.en from <paramref name="folder"/> on the first call for that folder.</summary>
    private bool EnsureLoaded(string folder)
    {
        var path = Path.Combine(folder, FileName);

        if (_processor is not null && string.Equals(_loadedFrom, path, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        Unload();

        if (!File.Exists(path))
        {
            if (!_missingSaid)
            {
                _missingSaid = true;
                logger.LogInformation(
                    "No {File} in the models folder, so a word hallucinated from silence goes unchecked (#196)",
                    FileName);
            }

            return false;
        }

        // Four threads flat: the probe's cost is already ~350 ms on tiny weights, and it runs beside the main
        // pass, which is the one the thread budget was measured for.
        _factory = WhisperFactory.FromPath(path, new WhisperFactoryOptions());
        _processor = _factory.CreateBuilder().WithLanguage("en").WithThreads(4).WithProbabilities().Build();
        _loadedFrom = path;

        logger.LogInformation("No-speech probe loaded from {File}", FileName);

        return true;
    }

    private void Unload()
    {
        _processor?.Dispose();
        _processor = null;
        _factory?.Dispose();
        _factory = null;
        _loadedFrom = null;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        // Set before the wait, so it stops new callers and the wait is at most one probe finishing.
        _disposed = true;

        _one.Wait();

        try
        {
            Unload();
        }
        finally
        {
            _one.Release();
            _one.Dispose();
        }
    }
}
