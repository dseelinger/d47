using System.Collections.Concurrent;

namespace D47.Llm;

/// <summary>
/// Which optional parts of a request an endpoint has refused, and the context size it has reported, this
/// session (Phase 29).
/// </summary>
internal static class EndpointDemotions
{
    /// <summary>One endpoint, one model.</summary>
    private readonly record struct Key(string Endpoint, string Model);

    private sealed class KeyComparer : IEqualityComparer<Key>
    {
        public static readonly KeyComparer Instance = new();

        public bool Equals(Key x, Key y) =>
            StringComparer.OrdinalIgnoreCase.Equals(x.Endpoint, y.Endpoint)
            && StringComparer.Ordinal.Equals(x.Model, y.Model);

        public int GetHashCode(Key key) => HashCode.Combine(
            StringComparer.OrdinalIgnoreCase.GetHashCode(key.Endpoint),
            StringComparer.Ordinal.GetHashCode(key.Model));
    }

    private static readonly ConcurrentDictionary<Key, ConcurrentDictionary<Demotable, bool>> Refused =
        new(KeyComparer.Instance);

    private static readonly ConcurrentDictionary<Key, int> Contexts = new(KeyComparer.Instance);

    /// <summary>Models whose endpoint has refused a request for size; the value is the tokens it needed, 0 when it did not say.</summary>
    private static readonly ConcurrentDictionary<Key, int> Overflows = new(KeyComparer.Instance);

    /// <summary>
    /// Whether <paramref name="what"/> may still be sent to <paramref name="endpoint"/> for <paramref
    /// name="model"/>.
    /// </summary>
    public static bool Allows(string endpoint, Demotable what, string model = "") =>
        !Refused.TryGetValue(new Key(endpoint, model), out var refused) || !refused.ContainsKey(what);

    /// <summary>Records a refusal.</summary>
    public static bool Demote(string endpoint, Demotable what, string model = "") =>
        Refused.GetOrAdd(new Key(endpoint, model), _ => new ConcurrentDictionary<Demotable, bool>()).TryAdd(what, true);

    /// <summary>
    /// Records a refusal; true when <paramref name="what"/> was not demoted in <paramref name="before"/>, taken as the
    /// request was built, so the request carried it and a retry without it is worth sending.
    /// </summary>
    public static bool DemoteSent(string endpoint, Demotable what, IReadOnlyCollection<Demotable> before, string model = "") =>
        Demote(endpoint, what, model) || !before.Contains(what);

    /// <summary>Everything this endpoint has refused, for the settings surface to explain.</summary>
    public static IReadOnlyCollection<Demotable> RefusedBy(string endpoint, string model = "") =>
        Refused.TryGetValue(new Key(endpoint, model), out var refused) ? [.. refused.Keys] : [];

    /// <summary>Records a context size read from the server, which is not a refusal.</summary>
    public static void RecordContext(string endpoint, string model, int tokens) =>
        Contexts[new Key(endpoint, model)] = tokens;

    /// <summary>Records the context size a refusal for size named, and the tokens the refused request needed when it said.</summary>
    public static void RecordOverflow(string endpoint, string model, int context, int? promptTokens)
    {
        var key = new Key(endpoint, model);
        Contexts[key] = context;
        Overflows[key] = promptTokens ?? 0;
    }

    /// <summary>Whether the endpoint has refused a request for this model for size; <paramref name="needed"/> is the tokens it needed, or null when unknown.</summary>
    public static bool HasOverflowed(string endpoint, string model, out int? needed)
    {
        if (Overflows.TryGetValue(new Key(endpoint, model), out var tokens))
        {
            needed = tokens > 0 ? tokens : null;
            return true;
        }

        needed = null;
        return false;
    }

    /// <summary>The context size recorded for this endpoint and model, or null when none has been.</summary>
    public static int? ContextOf(string endpoint, string model) =>
        Contexts.TryGetValue(new Key(endpoint, model), out var tokens) ? tokens : null;
}

/// <summary>The parts of a request that can be dropped and still leave a turn worth having.</summary>
internal enum Demotable
{
    /// <summary>Tool definitions.</summary>
    Tools,

    /// <summary><c>reasoning_effort</c>.</summary>
    ReasoningEffort,

    /// <summary><c>stream_options.include_usage</c>.</summary>
    StreamUsage,

    /// <summary>
    /// <c>max_completion_tokens</c>, which replaced <c>max_tokens</c> and which older compatible
    /// servers have never heard of.
    /// </summary>
    ModernTokenLimit,

    /// <summary><c>temperature</c> (#98).</summary>
    Sampling,

    /// <summary><c>response_format</c>.</summary>
    ResponseFormat,

    /// <summary>
    /// Anthropic's <c>thinking</c> and <c>output_config.effort</c>, which are one entry because they
    /// are one capability: both arrived with the 4.6 generation and a model that rejects either rejects
    /// both.
    /// </summary>
    AdaptiveThinking,

    /// <summary>Anthropic's tool search tool and <c>defer_loading</c>, refused for one model.</summary>
    ToolSearch,

    /// <summary>A picture on a tool result, refused for one model.</summary>
    Images,
}
