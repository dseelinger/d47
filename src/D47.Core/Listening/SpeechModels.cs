namespace D47.Core.Listening;

/// <summary>The runtime in <c>D47.Stt</c> that loads a model's file.</summary>
public enum SpeechRuntime
{
    /// <summary>whisper.cpp, through Whisper.net.</summary>
    Whisper,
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

    /// <summary>In the order the settings row lists them.</summary>
    public static IReadOnlyList<SpeechModel> All { get; } =
    [
        Whisper("tiny.en", "Tiny (English only) — fastest, least accurate", 75, "fastest",
            "921e4cf8686fdd993dcd081a5da5b6c365bfde1162e72b08d75ac75289920b1f"),
        Whisper("base.en", "Base (English only) — the usual choice", 142, "slower than Tiny",
            "a03779c86df3323075f5e796cb2ce5029f00ec8869eee3fdfb897afe36c6d002"),
        Whisper("small.en", "Small (English only) — more accurate, slower", 466, "slower than Base",
            "c6138d6d58ecc8322097e0f987c32f1be8bb0a18532a3f88f734d1bbf9c41e5d"),
        Whisper("medium.en", "Medium (English only) — the most accurate, and wants a GPU", 1463, "slower than Small",
            "cc37e93478338ec7700281a7ac30a10128929eb8f427dda2e865faa8f6da4356"),
    ];

    /// <summary>
    /// The multilingual models, retired on 2026-08-30, and what a Commander who had one selected gets
    /// instead (#187's corpus).
    /// </summary>
    private static readonly Dictionary<string, string> Retired = new(StringComparer.Ordinal)
    {
        ["tiny"] = "tiny.en",
        ["base"] = "base.en",
        ["small"] = "small.en",
        ["medium"] = "medium.en",
    };

    /// <summary>
    /// What a stored model id becomes now, which is itself for everything this build still offers.
    /// </summary>
    public static string? AdoptedId(string? id) =>
        id is not null && Retired.TryGetValue(id, out var replacement) ? replacement : id;

    /// <summary>What a fresh install selects.</summary>
    public const string DefaultId = "base.en";

    /// <summary>
    /// The model the Commander has chosen but has not got, or null when there is nothing outstanding.
    /// </summary>
    public static SpeechModel? AwaitingDownload(string? selected, IModelStore store) =>
        Find(selected) is { } model && !store.IsInstalled(model) ? model : null;

    public static SpeechModel? Find(string? id) =>
        id is null ? null : All.FirstOrDefault(model => model.Id == id);

    public static IReadOnlyList<string> Ids => [NoneId, .. All.Select(model => model.Id)];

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
