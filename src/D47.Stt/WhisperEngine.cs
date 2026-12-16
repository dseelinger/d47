using System.Text;
using D47.Core.Listening;
using Microsoft.Extensions.Logging;
using Whisper.net;
using Whisper.net.LibraryLoader;
using Whisper.net.Logger;

namespace D47.Stt;

/// <summary>Whisper, loaded from a local ggml file.</summary>
internal sealed class WhisperEngine : ILocalEngine
{
    private readonly ILogger<WhisperEngine> _logger;

    /// <summary>
    /// The last things Whisper.net said, kept so a failed load can replay them at a level that reaches
    /// the log file.
    /// </summary>
    private readonly Queue<string> _recentNativeLog = new();
    private const int RecentNativeLogLines = 48;

    /// <summary>The Whisper.net log subscription, held so <see cref="Dispose"/> can unhook it.</summary>
    private readonly IDisposable _nativeLogSubscription;

    private WhisperFactory? _factory;
    private WhisperProcessor? _processor;

    /// <summary>The names the current processor was built to expect, or null for none.</summary>
    private string? _prompt;

    public WhisperEngine(ILogger<WhisperEngine> logger)
    {
        _logger = logger;

        // Whisper.net logs through its own sink.
        _nativeLogSubscription = LogProvider.AddLogger((level, message) =>
        {
            var line = message?.TrimEnd();

            lock (_recentNativeLog)
            {
                _recentNativeLog.Enqueue($"{level}: {line}");

                while (_recentNativeLog.Count > RecentNativeLogLines)
                {
                    _recentNativeLog.Dequeue();
                }
            }

            _logger.Log(
                level switch
                {
                    WhisperLogLevel.Error => LogLevel.Error,
                    WhisperLogLevel.Warning => LogLevel.Warning,
                    WhisperLogLevel.Info => LogLevel.Debug,
                    _ => LogLevel.Trace,
                },
                "whisper: {Message}",
                line);
        });
    }

    public SpeechRuntime Runtime => SpeechRuntime.Whisper;

    public string? Load(string path, string modelId, bool useGpu)
    {
        if (!File.Exists(path))
        {
            return $"The model file {Path.GetFileName(path)} is not on disk.";
        }

        lock (_recentNativeLog)
        {
            // Emptied so a failure's replay is this load's story, not a previous call's.
            _recentNativeLog.Clear();
        }

        try
        {
            // Which native libraries may load, named rather than left to the default order, which also
            // lists CUDA and OpenVino this build does not ship (#187).
            RuntimeOptions.RuntimeLibraryOrder = [RuntimeLibrary.Vulkan, RuntimeLibrary.Cpu];

            _factory = WhisperFactory.FromPath(path, new WhisperFactoryOptions
            {
                UseGpu = useGpu,
            });

            _processor = Processor(_factory, prompt: null);
            _prompt = null;

            // From the runtime library Whisper.net reports having loaded, never from the flag alone (#187).
            var usingGpu = RunsOnGpu(useGpu, RuntimeOptions.LoadedLibrary);

            _logger.LogInformation(
                "Loaded speech model {Model} on {Device}", modelId, usingGpu ? "the GPU" : "the CPU");

            if (useGpu && !usingGpu)
            {
                // The load that succeeds on the wrong device: no Vulkan-capable driver, so the loader
                // fell through to the CPU library and whisper loaded on it without error.
                _logger.LogWarning(
                    "The GPU was asked for, but the native runtime that loaded is {Library} — "
                    + "inference is on the CPU.",
                    RuntimeOptions.LoadedLibrary?.ToString() ?? "unknown");
            }

            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Could not load {Model}", modelId);

            string[] replay;

            lock (_recentNativeLog)
            {
                replay = [.. _recentNativeLog];
            }

            if (replay.Length > 0)
            {
                // At Error, deliberately: these lines went out at Debug and below as they happened, which
                // the log file does not keep by default — and when a load fails, which paths the native
                // loader actually probed is the diagnosis.
                _logger.LogError(
                    "What Whisper.net reported while {Model} failed to load:\n{Replay}",
                    modelId,
                    string.Join('\n', replay));
            }

            Unload();

            // A throw here is the model or the file, not the device: a machine with no usable GPU falls
            // through to the CPU library and succeeds, which is handled above rather than here.
            return useGpu
                ? $"The model could not be loaded on the GPU: {ex.Message} "
                  + "Turn GPU off in Settings to run it on the CPU."
                : $"The model could not be loaded: {ex.Message}";
        }
    }

    /// <summary>
    /// Whether a successful load is actually on the GPU: it was asked for, and the native library that
    /// loaded is one that puts inference there (#187).
    /// </summary>
    internal static bool RunsOnGpu(bool requested, RuntimeLibrary? loaded) =>
        requested && loaded is RuntimeLibrary.Cuda or RuntimeLibrary.Cuda12 or RuntimeLibrary.Vulkan;

    /// <summary>One processor, optionally primed with the names to expect (remediation.md 10, item 17).</summary>
    internal static WhisperProcessor Processor(WhisperFactory factory, string? prompt, string language = "en")
    {
        var builder = factory.CreateBuilder()
            .WithLanguage(language)

            // Or whisper.cpp uses four (#182).
            .WithThreads(LocalTranscriber.ThreadsFor(Environment.ProcessorCount))

            // One segment callback per utterance is what d47 wants; token timestamps and per-token
            // probabilities are work with nothing reading them.
            .WithProbabilities();

        if (prompt is { Length: > 0 })
        {
            builder = builder.WithPrompt(prompt);
        }

        return builder.Build();
    }

    /// <summary>
    /// The prompt that points the processor at the names this utterance might contain, within the
    /// budget the hosted transcriber keeps (remediation.md 10, item 17).
    /// </summary>
    internal static string? Vocabulary(IReadOnlyList<string> properNouns) =>
        OpenAiCompatibleTranscriber.Prompt(properNouns);

    private void Prime(IReadOnlyList<string> properNouns)
    {
        if (_factory is not { } factory)
        {
            return;
        }

        var wanted = Vocabulary(properNouns);

        if (string.Equals(wanted, _prompt, StringComparison.Ordinal))
        {
            return;
        }

        var replacement = Processor(factory, wanted);

        _processor?.Dispose();
        _processor = replacement;
        _prompt = wanted;

        _logger.LogDebug(
            "Biasing transcription towards {Count} names", properNouns.Count);
    }

    public async Task<Transcription> TranscribeAsync(
        Utterance utterance,
        IReadOnlyList<string> properNouns,
        CancellationToken cancellationToken)
    {
        // Before the processor is read, because it is what may replace it.
        Prime(properNouns);

        if (_processor is not { } processor)
        {
            return new Transcription(string.Empty);
        }

        var text = new StringBuilder();

        // The model's own confidence, kept as the worst segment rather than the average (Phase 25, "Say
        // it, or type it").
        var confidence = 1d;

        await foreach (var segment in processor
                           .ProcessAsync(utterance.Samples, cancellationToken)
                           .ConfigureAwait(false))
        {
            text.Append(segment.Text);
            confidence = Math.Min(confidence, segment.Probability);
        }

        return new Transcription(Clean(text.ToString())) { Confidence = confidence };
    }

    /// <summary>
    /// Whisper emits leading spaces on every segment, and emits bracketed annotations —
    /// "[BLANK_AUDIO]", "(wind blowing)" — for stretches with no speech in them.
    /// </summary>
    internal static string Clean(string text)
    {
        var trimmed = text.Trim();

        if (trimmed.Length == 0)
        {
            return string.Empty;
        }

        // A transcript that is *entirely* an annotation is silence.
        if ((trimmed.StartsWith('[') && trimmed.EndsWith(']')) ||
            (trimmed.StartsWith('(') && trimmed.EndsWith(')') && !trimmed.AsSpan(1).Contains(')')))
        {
            return string.Empty;
        }

        return trimmed;
    }

    public void Unload()
    {
        _processor?.Dispose();
        _processor = null;

        // Or the next processor built for the same names would be skipped as already primed.
        _prompt = null;

        _factory?.Dispose();
        _factory = null;
    }

    public void Dispose()
    {
        Unload();
        _nativeLogSubscription.Dispose();
    }
}
