using System.Runtime.Intrinsics.X86;

namespace D47.Core.Listening;

/// <summary>The runtime in <c>D47.Stt</c> that loads a model's file.</summary>
public enum SpeechRuntime
{
    /// <summary>whisper.cpp, through Whisper.net.</summary>
    Whisper,

    /// <summary>CrispASR's library, on the CPU only.</summary>
    CrispAsr,

    /// <summary>ONNX Runtime, on the CPU, for <see cref="SpeechModels.VoiceDetector"/>.</summary>
    OnnxRuntime,
}

/// <summary>One speech-to-text model the Commander can choose (Phase 6, "STT Model Choice").</summary>
/// <param name="Id">The settings value — "base.en".</param>
/// <param name="ApproximateMegabytes">
/// For the settings row only, so a Commander comparing options sees the order of magnitude before
/// choosing.
/// </param>
/// <param name="Sha256">
/// The hash this file is expected to have, pinned here rather than taken from whatever the host says on
/// the day (#124).
/// </param>
public sealed record SpeechModel(
    string Id,
    string Label,
    int ApproximateMegabytes,
    string? Sha256 = null)
{
    public required SpeechRuntime Runtime { get; init; }

    /// <summary>The file's name in the repository and in the models folder.</summary>
    public required string FileName { get; init; }

    /// <summary>The repository on <see cref="SpeechModels.Host"/> that serves the file.</summary>
    public required string Repository { get; init; }

    /// <summary>The commit the file is taken from, or null for the head of the main branch.</summary>
    public string? Revision { get; init; }

    /// <summary>Whether d47 uses the model in English only.</summary>
    public required bool EnglishOnly { get; init; }

    /// <summary>How fast it is beside the others — "slower than Tiny".</summary>
    public required string Speed { get; init; }

    /// <summary>Whether it can run on the GPU.</summary>
    public bool CanUseGpu => Runtime == SpeechRuntime.Whisper;

    /// <summary>Whether the names of the game actions are among the names it is offered.</summary>
    public bool TakesCommandNames => Runtime == SpeechRuntime.Whisper;

    /// <summary>
    /// Whether <see cref="INoSpeechProbe"/> runs beside it. The Nano returned no words for coughs, clicks and
    /// silence (#2898), so it does not wait for the probe.
    /// </summary>
    public bool NeedsNoSpeechProbe => Runtime == SpeechRuntime.Whisper;

    public string DownloadUrl =>
        $"https://{SpeechModels.Host}/{Repository}/resolve/{Revision ?? "main"}/{FileName}";

    /// <summary>The API endpoint that reports the real size and content hash of each file in the repository.</summary>
    public string MetadataUrl => Revision is null
        ? $"https://{SpeechModels.Host}/api/models/{Repository}?blobs=true"
        : $"https://{SpeechModels.Host}/api/models/{Repository}/revision/{Revision}?blobs=true";
}

/// <summary>The local models d47 offers, and where they come from.</summary>
public static class SpeechModels
{
    /// <summary>The host every model is downloaded from.</summary>
    public const string Host = "huggingface.co";

    /// <summary>The value meaning "do not transcribe".</summary>
    public const string NoneId = "none";

    public const string CohereNanoId = "cohere-nano";

    public const string BaseId = "base.en";

    /// <summary>In the order the settings row lists them.</summary>
    public static IReadOnlyList<SpeechModel> All { get; } =
    [
        Whisper("tiny.en", "Tiny (English only) — fastest, least accurate", 75, "fastest",
            "921e4cf8686fdd993dcd081a5da5b6c365bfde1162e72b08d75ac75289920b1f"),
        Whisper(BaseId, "Base (English only) — more accurate than Tiny, slower", 142, "slower than Tiny",
            "a03779c86df3323075f5e796cb2ce5029f00ec8869eee3fdfb897afe36c6d002"),
        Whisper("small.en", "Small (English only) — more accurate, slower", 466, "slower than Base",
            "c6138d6d58ecc8322097e0f987c32f1be8bb0a18532a3f88f734d1bbf9c41e5d"),
        Whisper("medium.en", "Medium (English only) — the most accurate, and wants a GPU", 1463, "slower than Small",
            "cc37e93478338ec7700281a7ac30a10128929eb8f427dda2e865faa8f6da4356"),
        new(CohereNanoId, "Cohere Nano (English only) — the usual choice, fast, no GPU needed", 481,
            "190d17c4cc5eb57cea55d4b8dae41ec1c033c6f7e8a7bd1efcd526d0cc4e9037")
        {
            Runtime = SpeechRuntime.CrispAsr,
            FileName = "cohere-transcribe-2-nano-q8_0.gguf",
            Repository = "cstr/cohere-transcribe-2.0-nano-GGUF",
            Revision = "e6ea048e799a67d0d41085ccb48d72f34a6aaecb",
            EnglishOnly = true,
            Speed = "faster than Base",
        },
    ];

    /// <summary>
    /// ISSEN VAD, which decides when the Commander is talking in the hands-free modes. Not a choice in the settings
    /// row: it is fetched when a hands-free mode is selected.
    /// </summary>
    public static SpeechModel VoiceDetector { get; } =
        new("issen-vad", "ISSEN VAD", 18, "4554d039090ef096d79fa9f156790b94285aa1a5517b56f6a30dc4f7ba33a9ae")
        {
            Runtime = SpeechRuntime.OnnxRuntime,
            FileName = "issen-vad.onnx",
            Repository = "isseninc/issen-vad",
            Revision = "494930745576c2d01cf38e7574e106301e36e5ac",
            EnglishOnly = false,
            Speed = "40 ms a frame",
        };

    /// <summary>
    /// Whether this processor has AVX2 and FMA. CrispASR's build is compiled for both with no fallback, and an
    /// unsupported instruction ends the process.
    /// </summary>
    public static bool ProcessorRunsCrispAsr => Avx2.IsSupported && Fma.IsSupported;

    /// <summary>
    /// The multilingual models, retired on 2026-08-30, and what a Commander who had one selected gets
    /// instead (#187's corpus).
    /// </summary>
    private static readonly Dictionary<string, string> Retired = new(StringComparer.Ordinal)
    {
        ["tiny"] = "tiny.en",
        ["base"] = BaseId,
        ["small"] = "small.en",
        ["medium"] = "medium.en",
    };

    /// <summary>
    /// What a stored model id becomes now, which is itself for everything this build still offers on this
    /// processor.
    /// </summary>
    public static string? AdoptedId(string? id) => AdoptedId(id, ProcessorRunsCrispAsr);

    /// <summary>The same, for a processor that does or does not run CrispASR.</summary>
    public static string? AdoptedId(string? id, bool runsCrispAsr) =>
        id is not null && Retired.TryGetValue(id, out var replacement) ? replacement
        : !runsCrispAsr && Find(id) is { Runtime: SpeechRuntime.CrispAsr } ? DefaultFor(runsCrispAsr)
        : id;

    /// <summary>What a fresh install selects on this processor, and downloads without asking.</summary>
    public static string DefaultId => DefaultFor(ProcessorRunsCrispAsr);

    /// <summary>The same, for a processor that does or does not run CrispASR.</summary>
    public static string DefaultFor(bool runsCrispAsr) => runsCrispAsr ? CohereNanoId : BaseId;

    /// <summary>
    /// The model the Commander has chosen but has not got, or null when there is nothing outstanding.
    /// </summary>
    public static SpeechModel? AwaitingDownload(string? selected, IModelStore store) =>
        Find(selected) is { } model && !store.IsInstalled(model) ? model : null;

    public static SpeechModel? Find(string? id) =>
        id is null ? null : All.FirstOrDefault(model => model.Id == id);

    /// <summary>The selected model when it is on disk, which writes video captions; null otherwise.</summary>
    public static SpeechModel? ForCaptions(string? selected, IModelStore store) =>
        Find(AdoptedId(selected)) is { } model && store.IsInstalled(model) ? model : null;

    /// <summary>The choices the settings row offers on this processor.</summary>
    public static IReadOnlyList<string> Ids => IdsFor(ProcessorRunsCrispAsr);

    /// <summary>The choices for a processor that does or does not run CrispASR.</summary>
    public static IReadOnlyList<string> IdsFor(bool runsCrispAsr) =>
    [
        NoneId,
        .. All.Where(model => runsCrispAsr || model.Runtime != SpeechRuntime.CrispAsr).Select(model => model.Id),
    ];

    public static string LabelOf(string id) =>
        id == NoneId ? "None — do not transcribe" : Find(id)?.Label ?? id;

    /// <summary>An English ggml model from the repository whisper.cpp itself downloads from.</summary>
    private static SpeechModel Whisper(string id, string label, int megabytes, string speed, string sha256) =>
        new(id, label, megabytes, sha256)
        {
            Runtime = SpeechRuntime.Whisper,
            FileName = $"ggml-{id}.bin",
            Repository = "ggerganov/whisper.cpp",
            EnglishOnly = true,
            Speed = speed,
        };
}
