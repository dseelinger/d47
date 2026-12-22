namespace D47.Core.Conversation;

/// <summary>What the active endpoint can actually do.</summary>
public sealed record LlmProviderCapabilities
{
    public required bool SupportsPromptCaching { get; init; }

    public required bool SupportsThinkingEffort { get; init; }

    /// <summary>
    /// Whether a <c>{"role":"system"}</c> message can be appended to the message list to carry live
    /// game state with operator authority.
    /// </summary>
    public required bool SupportsOperatorSystemMessages { get; init; }

    /// <summary>Below this, a prefix silently will not cache — no error, just no cache entry.</summary>
    public required int MinimumCacheablePrefixTokens { get; init; }

    /// <summary>
    /// Whether this endpoint can be sent tool definitions and have its <c>tool_use</c> replies executed
    /// and fed back.
    /// </summary>
    public bool SupportsToolCalls { get; init; }

    /// <summary>
    /// Whether this endpoint can run a web search on the model's behalf and hand the results back
    /// inside the same turn.
    /// </summary>
    public bool SupportsWebSearch { get; init; }

    /// <summary>
    /// Whether this endpoint can be sent every tool deferred, with a search tool that loads the ones the
    /// model finds. When false, a turn advertises its mode's tool list.
    /// </summary>
    public bool SupportsToolSearch { get; init; }

    /// <summary>The model's whole context in tokens, prompt and reply together, or null when unknown.</summary>
    public int? ContextTokens { get; init; }

    /// <summary>Whether the endpoint has refused a request for this model as larger than its context.</summary>
    public bool ContextRefused { get; init; }

    /// <summary>The tokens the refused request needed, or null when the refusal did not say.</summary>
    public int? ContextNeededTokens { get; init; }

    /// <summary>
    /// Whether the short tool list is sent: the endpoint has refused a request for size and the context has not
    /// been recorded as large enough since. An unknown need keeps the short list.
    /// </summary>
    public bool OffersShortToolList =>
        ContextRefused && ContextTokens is { } context && (ContextNeededTokens is not { } needed || context < needed);

    /// <summary>Whether the model reads a picture on a tool result.</summary>
    public bool SupportsImages { get; init; }
}

public sealed record LlmUsage(
    int InputTokens,
    int OutputTokens,
    int CacheCreationInputTokens,
    int CacheReadInputTokens)
{
    public static readonly LlmUsage None = new(0, 0, 0, 0);

    /// <summary>
    /// A turn whose provider reported no usage at all, which is not the same as a turn that used
    /// nothing (Phase 29).
    /// </summary>
    public static readonly LlmUsage Unreported = new(0, 0, 0, 0) { Reported = false };

    /// <summary>Whether these numbers came from the provider.</summary>
    public bool Reported { get; init; } = true;

    /// <summary>How many web searches the provider ran for this turn.</summary>
    public int WebSearchRequests { get; init; }

    /// <summary>Uncached input is only part of the prompt — the rest was written to or read from cache.</summary>
    public int TotalInputTokens => InputTokens + CacheCreationInputTokens + CacheReadInputTokens;

    /// <summary>
    /// Usage from a provider whose input count includes the cached part, converted to the convention
    /// above.
    /// </summary>
    /// <param name="promptTokens">The provider's inclusive input count.</param>
    /// <param name="cachedInputTokens">How much of it was read from cache.</param>
    /// <param name="cacheWriteTokens">How much of it was written to cache.</param>
    /// <param name="outputTokens">
    /// Completion tokens, which no convention disagrees about.
    /// </param>
    public static LlmUsage FromInclusiveInput(
        int promptTokens,
        int cachedInputTokens,
        int cacheWriteTokens,
        int outputTokens)
    {
        var prompt = Math.Max(promptTokens, 0);
        var read = Math.Clamp(cachedInputTokens, 0, prompt);
        var written = Math.Clamp(cacheWriteTokens, 0, prompt - read);

        return new LlmUsage(prompt - read - written, Math.Max(outputTokens, 0), written, read);
    }
}

public enum LlmStopReason
{
    Completed,
    MaxTokens,

    /// <summary>The model declined.</summary>
    Refusal,

    /// <summary>The provider stopped a long server-side turn part-way and is willing to resume it.</summary>
    Paused,

    /// <summary>The model stopped because it wants a tool run.</summary>
    ToolUse,
}

/// <summary>One event from a streamed completion.</summary>
public abstract record LlmStreamEvent
{
    private LlmStreamEvent()
    {
    }

    /// <summary>
    /// The input and cache counts known when the response begins, with no output. Optional: a provider that
    /// reports usage only at the end does not send it.
    /// </summary>
    public sealed record Started(LlmUsage Usage) : LlmStreamEvent;

    /// <summary>A fragment of the reply.</summary>
    public sealed record TextDelta(string Text) : LlmStreamEvent;

    /// <summary>A fragment of summarised reasoning, when the endpoint returns any.</summary>
    public sealed record ThinkingDelta(string Text) : LlmStreamEvent;

    /// <summary>The model has asked for a tool, with its arguments fully assembled.</summary>
    public sealed record ToolUse(string Id, string Name, string InputJson) : LlmStreamEvent
    {
        /// <summary>The whole block, when it must go back to this provider unchanged on the turn's later rounds.</summary>
        public string? BlockJson { get; init; }
    }

    /// <summary>
    /// The text since the last block is finished, and goes back to this provider as this block on the turn's
    /// later rounds. Optional: without it the text goes back as prose.
    /// </summary>
    public sealed record TextBlock(string Json) : LlmStreamEvent;

    /// <summary>A content block that must go back to this provider unchanged, in its place in the reply.</summary>
    public sealed record Opaque(string Json) : LlmStreamEvent;

    /// <summary>A finished reasoning block, which must go back to this provider unchanged on the turn's later rounds.</summary>
    public sealed record ThinkingBlock(string Json) : LlmStreamEvent;

    /// <summary>
    /// A call the provider ran itself, or its result, which must go back to this provider unchanged on the
    /// turn's later rounds.
    /// </summary>
    public sealed record ServerToolBlock(string Json) : LlmStreamEvent;

    /// <summary>The provider searched the deferred tools, for the log. Its blocks arrive as <see cref="Opaque"/>.</summary>
    public sealed record ToolSearched(string Query, IReadOnlyList<string> Found) : LlmStreamEvent;

    /// <summary>The model searched the web, for the log. Its blocks arrive as <see cref="ServerToolBlock"/>.</summary>
    public sealed record WebSearched(string Query) : LlmStreamEvent;

    public sealed record Completed(LlmUsage Usage, LlmStopReason StopReason) : LlmStreamEvent
    {
        /// <summary>
        /// A call the provider runs itself has no result yet, so the next user message may hold only tool results.
        /// </summary>
        public bool ServerCallPending { get; init; }

        /// <summary>The provider's container the response ran code in, for <see cref="LlmRequest.ContainerId"/>.</summary>
        public string? ContainerId { get; init; }
    }

    /// <summary>
    /// <paramref name="Transient"/> separates "retry later" (rate limited, overloaded, network) from
    /// "this will not work until something changes" (no key, bad key, unknown model).
    /// </summary>
    public sealed record Failed(string Message, bool Transient) : LlmStreamEvent
    {
        /// <summary>The endpoint refused the prompt as larger than the model's context.</summary>
        public bool ContextExceeded { get; init; }

        /// <summary>The prompt size the refusal named, when it named one.</summary>
        public int? PromptTokens { get; init; }

        /// <summary>d47's own stall timeout fired; the provider reported nothing.</summary>
        public bool TimedOut { get; init; }

        /// <summary>Not sent: a <see cref="LlmRequest.Background"/> request while the Commander is away.</summary>
        public bool Away { get; init; }
    }
}

public sealed record LlmRequest
{
    public required string Model { get; init; }

    public required PromptAssembly Prompt { get; init; }

    public required ThinkingEffort Effort { get; init; }

    /// <summary>How adventurous the sampler may be for this call (#98).</summary>
    public required LlmSampling Sampling { get; init; }

    /// <summary>A cockpit reply is a few sentences.</summary>
    public int MaxOutputTokens { get; init; } = 8192;

    /// <summary>Whether the provider may search the web for this turn.</summary>
    public bool WebSearch { get; init; }

    /// <summary>Whether the model may call a tool. When false the tools are still declared, but not callable.</summary>
    public bool ToolCallsAllowed { get; init; } = true;

    /// <summary>
    /// Whether the model may think before answering. When false, a model that cannot run without
    /// thinking thinks as usual.
    /// </summary>
    public bool ThinkingAllowed { get; init; } = true;

    /// <summary>The provider's container an earlier round of this turn ran code in, or null.</summary>
    public string? ContainerId { get; init; }

    /// <summary>The JSON shape the reply must match. Only Chat Completions endpoints honour it.</summary>
    public LlmResponseSchema? ResponseSchema { get; init; }

    /// <summary>Whether nobody started this call or waits on it; such a call is not sent while the Commander is away.</summary>
    public bool Background { get; init; }
}

/// <summary>A named JSON schema for a reply, as a JSON string.</summary>
public sealed record LlmResponseSchema(string Name, string SchemaJson);

/// <summary>The seam.</summary>
public interface ILlmProvider
{
    /// <summary>Stable identifier used by the price table — "anthropic", "openai".</summary>
    string Id { get; }

    /// <summary>
    /// Whether this provider is pointed at an address on the Commander's own machine (Phase 29).
    /// </summary>
    bool RunsOnThisMachine => false;

    string DefaultModel { get; }

    LlmProviderCapabilities CapabilitiesFor(string model);

    IAsyncEnumerable<LlmStreamEvent> StreamAsync(LlmRequest request, CancellationToken cancellationToken);
}
