using System.Buffers;
using System.Text.Json;
using D47.Core.Conversation;

namespace D47.Llm.OpenAi;

/// <summary>
/// A model on a machine the Commander controls, over Chat Completions (Phase 29, "A turn answered by a
/// machine you own").
/// </summary>
public sealed class ChatCompletionsLlmProvider : ILlmProvider, IModelLoader, IDisposable
{
    private readonly OpenAiEndpoint _endpoint;

    /// <summary>
    /// <paramref name="apiKey"/> may be null, and that is the point of this provider rather than an
    /// oversight: a model running on this machine has no account to get a key from.
    /// </summary>
    public ChatCompletionsLlmProvider(string? apiKey, string? endpoint, HttpClient? http = null)
        => _endpoint = new OpenAiEndpoint(
            string.IsNullOrWhiteSpace(endpoint) ? LlmProviderCatalog.CompatibleDefaultEndpoint : endpoint,
            apiKey,
            http);

    public string Id => LlmProviderCatalog.OpenAiCompatibleId;

    /// <summary>Empty, deliberately, and the only provider for which that is right.</summary>
    public string DefaultModel => string.Empty;

    public bool RunsOnThisMachine => _endpoint.IsLoopback;

    /// <summary>What is offered before anything has been refused.</summary>
    public LlmProviderCapabilities CapabilitiesFor(string model) => new()
    {
        SupportsPromptCaching = false,
        SupportsThinkingEffort = EndpointDemotions.Allows(_endpoint.BaseUrl, Demotable.ReasoningEffort),
        SupportsOperatorSystemMessages = false,
        MinimumCacheablePrefixTokens = int.MaxValue,
        SupportsToolCalls = EndpointDemotions.Allows(_endpoint.BaseUrl, Demotable.Tools),

        // No local server has one, and this protocol cannot reach the hosted ones' — xAI moved its search
        // tools to Responses and deprecated the Chat Completions parameter that used to carry them.
        SupportsWebSearch = false,
        ContextTokens = EndpointDemotions.ContextOf(_endpoint.BaseUrl, model),
        ContextRefused = EndpointDemotions.HasOverflowed(_endpoint.BaseUrl, model, out _),
        ContextNeededTokens = EndpointDemotions.HasOverflowed(_endpoint.BaseUrl, model, out var needed) ? needed : null,

        // Offered until the endpoint refuses a picture, and per model, because a local server swaps weights.
        SupportsImages = EndpointDemotions.Allows(_endpoint.BaseUrl, Demotable.Images, model),
    };

    /// <summary>The models this endpoint says it serves, or nothing if it will not say.</summary>
    public Task<EndpointModels> ListModelsAsync(CancellationToken cancellationToken) =>
        EndpointHandshake.ListModelsAsync(_endpoint, cancellationToken);

    /// <summary>LM Studio's report of the model's loaded context, asked only of a server on this machine.</summary>
    public async Task<LoadedContext?> LoadedContextAsync(string model, CancellationToken cancellationToken) =>
        RunsOnThisMachine
            ? (await LmStudioModels.ReadAsync(_endpoint, model, cancellationToken).ConfigureAwait(false))?.Context
            : null;

    /// <summary>Reloads the model in LM Studio with <paramref name="tokens"/> of context, only on this machine.</summary>
    public Task<ContextReload> ReloadAsync(string model, int tokens, CancellationToken cancellationToken) =>
        RunsOnThisMachine
            ? LmStudioModels.ReloadAsync(_endpoint, model, tokens, cancellationToken)
            : Task.FromResult(new ContextReload(false, null));

    public async IAsyncEnumerable<LlmStreamEvent> StreamAsync(
        LlmRequest request,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        HttpResponseMessage? response = null;

        // At most two attempts, and the second only ever happens because the endpoint named a field it would
        // not accept.
        for (var attempt = 0; ; attempt++)
        {
            Demotable[] before = [.. EndpointDemotions.RefusedBy(_endpoint.BaseUrl), .. EndpointDemotions.RefusedBy(_endpoint.BaseUrl, request.Model)];
            var sent = await SendAsync(
                    "/chat/completions",
                    request.Model,
                    BuildBody(request),
                    SendsPicture(request),
                    cancellationToken)
                .ConfigureAwait(false);

            if (sent.Refusal is { } rejected
                && attempt == 0
                && EndpointDemotions.DemoteSent(_endpoint.BaseUrl, rejected, before, rejected == Demotable.Images ? request.Model : ""))
            {
                continue;
            }

            if (sent.Failure is { } failure)
            {
                yield return failure;
                yield break;
            }

            response = sent.Response;
            break;
        }

        using (response)
        {
            // Straight through from here.
            await foreach (var step in DecodeAsync(response!, request.Model, cancellationToken).ConfigureAwait(false))
            {
                yield return step;
            }
        }
    }

    /// <summary>
    /// What one attempt at sending produced: a live response to decode, a failure to report, or a
    /// refusal naming the field the endpoint would not accept.
    /// </summary>
    private sealed record Attempt(
        HttpResponseMessage? Response,
        LlmStreamEvent.Failed? Failure,
        Demotable? Refusal);

    /// <summary>Whether the body built for <paramref name="request"/> carries a picture.</summary>
    private bool SendsPicture(LlmRequest request) =>
        EndpointDemotions.Allows(_endpoint.BaseUrl, Demotable.Images, request.Model)
        && request.Prompt.History.Any(message =>
            message.Content.Any(part => part is ConversationContent.ToolResult { Image: not null }));

    private async Task<Attempt> SendAsync(
        string path,
        string model,
        ReadOnlyMemory<byte> body,
        bool sendsPicture,
        CancellationToken cancellationToken)
    {
        HttpResponseMessage response;

        try
        {
            using var message = _endpoint.Post(path, body);
            response = await _endpoint.SendAsync(message, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Nothing answered, so nothing has an opinion about the request.
            return new Attempt(null, new LlmStreamEvent.Failed(_endpoint.DescribeUnreachable(ex), Transient: true), null);
        }

        if (response.IsSuccessStatusCode)
        {
            return new Attempt(response, null, null);
        }

        using (response)
        {
            var (detail, context, promptTokens) = await ReadDetailAsync(response, cancellationToken).ConfigureAwait(false);
            RecordContext(model, context, promptTokens);

            var (message, transient) = _endpoint.Describe(response.StatusCode, detail);

            return new Attempt(
                null,
                new LlmStreamEvent.Failed(message, transient) { ContextExceeded = context is not null, PromptTokens = promptTokens },
                sendsPicture && RefusedPicture(detail) ? Demotable.Images : WhatWasRejected(detail));
        }
    }

    /// <summary>The stream, turned into seam events.</summary>
    private async IAsyncEnumerable<LlmStreamEvent> DecodeAsync(
        HttpResponseMessage response,
        string model,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);

        var building = new SortedDictionary<int, PendingCall>();
        var usage = LlmUsage.Unreported;
        var stopReason = LlmStopReason.Completed;
        var sawToolCall = false;

        await foreach (var payload in ServerSentEvents.ReadAsync(stream, cancellationToken).ConfigureAwait(false))
        {
            JsonElement chunk;

            try
            {
                using var document = JsonDocument.Parse(payload);
                chunk = document.RootElement.Clone();
            }
            catch (JsonException)
            {
                // A frame that is not JSON.
                continue;
            }

            if (chunk.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            // An error delivered inside the stream rather than as a status code, which several servers do
            // once they have already sent 200 and started the body.
            if (chunk.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.Object)
            {
                var context = EndpointError.ContextSize(error);
                RecordContext(model, context, EndpointError.PromptTokens(error));

                yield return new LlmStreamEvent.Failed(
                    EndpointError.Describe(error, _endpoint.Host) ?? "The endpoint reported an error mid-stream.",
                    Transient: false)
                {
                    ContextExceeded = context is not null,
                    PromptTokens = EndpointError.PromptTokens(error),
                };

                yield break;
            }

            if (Usage(chunk) is { } reported)
            {
                usage = reported;
            }

            if (!chunk.TryGetProperty("choices", out var choices) || choices.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (var choice in choices.EnumerateArray())
            {
                if (Text(choice, "finish_reason") is { } finish)
                {
                    stopReason = Translate(finish);
                }

                if (!choice.TryGetProperty("delta", out var delta) || delta.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                if (Text(delta, "content") is { Length: > 0 } content)
                {
                    yield return new LlmStreamEvent.TextDelta(content);
                }

                // Not a field OpenAI sends, and one several local servers do — vLLM and Ollama both surface a
                // reasoning model's visible thinking here.
                if (Text(delta, "reasoning_content") is { Length: > 0 } reasoning)
                {
                    yield return new LlmStreamEvent.ThinkingDelta(reasoning);
                }

                if (!delta.TryGetProperty("tool_calls", out var calls) || calls.ValueKind != JsonValueKind.Array)
                {
                    continue;
                }

                sawToolCall = true;

                foreach (var call in calls.EnumerateArray())
                {
                    var index = call.TryGetProperty("index", out var at) && at.TryGetInt32(out var i) ? i : 0;

                    if (!building.TryGetValue(index, out var pending))
                    {
                        pending = new PendingCall();
                        building[index] = pending;
                    }

                    pending.Id ??= Text(call, "id");

                    if (call.TryGetProperty("function", out var function) && function.ValueKind == JsonValueKind.Object)
                    {
                        pending.Name ??= Text(function, "name");

                        if (Text(function, "arguments") is { Length: > 0 } fragment)
                        {
                            pending.Arguments.Append(fragment);
                        }
                    }
                }
            }
        }

        foreach (var (index, pending) in building)
        {
            if (pending.Name is not { Length: > 0 } name)
            {
                continue;
            }

            // Empty input is "{}", not "".
            var arguments = pending.Arguments.Length == 0 ? "{}" : pending.Arguments.ToString();

            // An id is what the answer will be matched on, and a server that streams tool calls without one
            // is common enough to be worth surviving.
            yield return new LlmStreamEvent.ToolUse(pending.Id ?? $"call_{index}", name, arguments);
        }

        // A server that asked for a tool but never sent a finish_reason.
        if (sawToolCall && stopReason == LlmStopReason.Completed)
        {
            stopReason = LlmStopReason.ToolUse;
        }

        yield return new LlmStreamEvent.Completed(usage, stopReason);
    }

    /// <summary>The request body, written a byte at a time in a fixed key order.</summary>
    internal ReadOnlyMemory<byte> BuildBody(LlmRequest request)
    {
        var buffer = new ArrayBufferWriter<byte>();

        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();
            json.WriteString("model", request.Model);

            json.WriteStartArray("messages");

            // Positions 2 through 4 — guardrails, persona, About Me — as one system message, in the order the
            // assembly fixed.
            json.WriteStartObject();
            json.WriteString("role", "system");
            var system = request.Prompt.RenderCachedSystemBlock();
            json.WriteString("content", system);
            json.WriteEndObject();

            var promptChars = system.Length;

            var readsImages = EndpointDemotions.Allows(_endpoint.BaseUrl, Demotable.Images, request.Model);

            foreach (var turn in OpenAiPrompt.Flatten(request.Prompt, operatorRoleAvailable: false))
            {
                WriteTurn(json, turn, readsImages);
                promptChars += CharactersOf(turn);
            }

            json.WriteEndArray();

            var sendsTools = request.ToolCallsAllowed
                && request.Prompt.Tools.Count > 0
                && EndpointDemotions.Allows(_endpoint.BaseUrl, Demotable.Tools);

            if (sendsTools)
            {
                promptChars += request.Prompt.Tools.Sum(tool => tool.Name.Length + tool.Description.Length + tool.InputSchemaJson.Length);
            }

            var maxOutput = EndpointDemotions.ContextOf(_endpoint.BaseUrl, request.Model) is { } context
                ? Math.Min(request.MaxOutputTokens, RoomLeft(context, promptChars))
                : request.MaxOutputTokens;

            if (EndpointDemotions.Allows(_endpoint.BaseUrl, Demotable.ModernTokenLimit))
            {
                json.WriteNumber("max_completion_tokens", maxOutput);
            }
            else
            {
                json.WriteNumber("max_tokens", maxOutput);
            }

            if (EndpointDemotions.Allows(_endpoint.BaseUrl, Demotable.ReasoningEffort))
            {
                json.WriteString("reasoning_effort", Translate(request.Effort));
            }

            // What the call class asked for (#98), where it asked for anything and the endpoint has not
            // refused the field.
            if (request.Sampling.Temperature is { } temperature
                && EndpointDemotions.Allows(_endpoint.BaseUrl, Demotable.Sampling))
            {
                json.WriteNumber("temperature", temperature);
            }

            if (request.ResponseSchema is { } schema
                && EndpointDemotions.Allows(_endpoint.BaseUrl, Demotable.ResponseFormat))
            {
                json.WriteStartObject("response_format");
                json.WriteString("type", "json_schema");
                json.WriteStartObject("json_schema");
                json.WriteString("name", schema.Name);
                json.WriteBoolean("strict", true);
                json.WritePropertyName("schema");
                json.WriteRawValue(schema.SchemaJson);
                json.WriteEndObject();
                json.WriteEndObject();
            }

            json.WriteBoolean("stream", true);

            if (EndpointDemotions.Allows(_endpoint.BaseUrl, Demotable.StreamUsage))
            {
                // Without this there is no usage block at all, and a turn priced at zero reports a paid
                // session as free.
                json.WriteStartObject("stream_options");
                json.WriteBoolean("include_usage", true);
                json.WriteEndObject();
            }

            if (sendsTools)
            {
                json.WriteStartArray("tools");

                foreach (var tool in request.Prompt.Tools)
                {
                    json.WriteStartObject();
                    json.WriteString("type", "function");
                    json.WriteStartObject("function");
                    json.WriteString("name", tool.Name);
                    json.WriteString("description", tool.Description);
                    json.WritePropertyName("parameters");
                    json.WriteRawValue(tool.InputSchemaJson, skipInputValidation: true);
                    json.WriteEndObject();
                    json.WriteEndObject();
                }

                json.WriteEndArray();
            }

            json.WriteEndObject();
        }

        return buffer.WrittenMemory;
    }

    private const double CharactersPerToken = 3.5;

    /// <summary>The context less the estimated prompt, never under a quarter of the context.</summary>
    private static int RoomLeft(int context, int promptChars) =>
        Math.Max(Math.Max(context / 4, 1), context - (int)Math.Ceiling(promptChars / CharactersPerToken));

    private static int CharactersOf(WireTurn turn) =>
        (turn.Text?.Length ?? 0)
        + turn.Results.Sum(result => result.Content.Length)
        + turn.Calls.Sum(call => call.Name.Length + call.InputJson.Length);

    private static void WriteTurn(Utf8JsonWriter json, WireTurn turn, bool readsImages)
    {
        // Tool results are messages of their own here rather than blocks inside the next user turn, and they
        // have to come first: each answers a call in the assistant message above it, and anything in between
        // is a protocol error.
        foreach (var result in turn.Results)
        {
            // There is no is_error flag in this protocol.
            var content = result.IsError ? $"ERROR: {result.Content}" : result.Content;

            json.WriteStartObject();
            json.WriteString("role", "tool");
            json.WriteString("tool_call_id", result.ToolUseId);
            json.WriteString("content", result.Image is null || readsImages ? content : ImageText.WithoutPicture(content));
            json.WriteEndObject();
        }

        // A tool message cannot carry a picture, so the round's pictures follow its tool messages as a user message.
        var pictures = readsImages ? turn.Results.Select(result => result.Image).OfType<ImageAttachment>().ToList() : [];

        if (pictures.Count > 0)
        {
            json.WriteStartObject();
            json.WriteString("role", "user");
            json.WriteStartArray("content");

            foreach (var picture in pictures)
            {
                json.WriteStartObject();
                json.WriteString("type", "image_url");
                json.WriteStartObject("image_url");
                json.WriteString("url", picture.DataUrl);
                json.WriteEndObject();
                json.WriteEndObject();
            }

            json.WriteEndArray();
            json.WriteEndObject();
        }

        if (turn.Text is null && turn.Calls.Count == 0)
        {
            return;
        }

        json.WriteStartObject();
        json.WriteString("role", turn.IsAssistant ? "assistant" : "user");

        // Null rather than omitted when an assistant turn is only tool calls.
        if (turn.Text is { } text)
        {
            json.WriteString("content", text);
        }
        else
        {
            json.WriteNull("content");
        }

        if (turn.Calls.Count > 0)
        {
            json.WriteStartArray("tool_calls");

            foreach (var call in turn.Calls)
            {
                json.WriteStartObject();
                json.WriteString("id", call.Id);
                json.WriteString("type", "function");
                json.WriteStartObject("function");
                json.WriteString("name", call.Name);

                // The arguments are a JSON *string* containing JSON, which is this protocol's one genuinely
                // awkward shape and the reason d47 carries them as text end to end.
                json.WriteString("arguments", call.InputJson);
                json.WriteEndObject();
                json.WriteEndObject();
            }

            json.WriteEndArray();
        }

        json.WriteEndObject();
    }

    /// <summary>Which optional field the endpoint refused, if it named one.</summary>
    internal static Demotable? WhatWasRejected(string? detail)
    {
        if (string.IsNullOrWhiteSpace(detail))
        {
            return null;
        }

        var said = detail.ToLowerInvariant();

        return said switch
        {
            // Named before reasoning_effort, because a server refusing sampling on a reasoning model tends to
            // say so by naming both ("temperature is not supported with reasoning_effort"), and taking the
            // wrong one off would drop the effort router's lever and leave the field that was actually
            // refused on the retry.
            _ when said.Contains("temperature", StringComparison.Ordinal)
                   || said.Contains("top_p", StringComparison.Ordinal) => Demotable.Sampling,

            _ when said.Contains("reasoning_effort", StringComparison.Ordinal) => Demotable.ReasoningEffort,
            _ when said.Contains("stream_options", StringComparison.Ordinal)
                   || said.Contains("include_usage", StringComparison.Ordinal) => Demotable.StreamUsage,
            _ when said.Contains("max_completion_tokens", StringComparison.Ordinal) => Demotable.ModernTokenLimit,

            // Before the tool arm: a refusal naming the schema format can also say "not supported" and "tool".
            _ when said.Contains("response_format", StringComparison.Ordinal)
                   || said.Contains("json_schema", StringComparison.Ordinal) => Demotable.ResponseFormat,

            // Tools are the one case with no single field name to match on, because a server that cannot call
            // them rejects "tools", "tool_choice" or "function" depending on who wrote it.
            _ when said.Contains("tool", StringComparison.Ordinal)
                   && (said.Contains("not supported", StringComparison.Ordinal)
                       || said.Contains("unsupported", StringComparison.Ordinal)
                       || said.Contains("does not support", StringComparison.Ordinal)
                       || said.Contains("unrecognized", StringComparison.Ordinal)
                       || said.Contains("unknown", StringComparison.Ordinal)) => Demotable.Tools,

            _ => null,
        };
    }

    /// <summary>Whether a refusal of a request carrying a picture is about the picture.</summary>
    internal static bool RefusedPicture(string? detail)
    {
        if (string.IsNullOrWhiteSpace(detail))
        {
            return false;
        }

        var said = detail.ToLowerInvariant();

        return said.Contains("image", StringComparison.Ordinal)
               || said.Contains("multimodal", StringComparison.Ordinal)
               || said.Contains("vision", StringComparison.Ordinal);
    }

    private void RecordContext(string model, int? context, int? promptTokens)
    {
        if (context is { } tokens)
        {
            EndpointDemotions.RecordOverflow(_endpoint.BaseUrl, model, tokens, promptTokens);
        }
    }

    /// <summary>
    /// The error body, reduced to what the endpoint actually said, and the context size it named if it
    /// refused the prompt as too long.
    /// </summary>
    internal static async Task<(string? Detail, int? Context, int? PromptTokens)> ReadDetailAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        string raw;

        try
        {
            raw = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return (null, null, null);
        }

        if (string.IsNullOrWhiteSpace(raw))
        {
            return (null, null, null);
        }

        try
        {
            using var document = JsonDocument.Parse(raw);

            if (document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("error", out var error))
            {
                if (error.ValueKind == JsonValueKind.String)
                {
                    return (EndpointError.WithoutPictures(error.GetString()), null, null);
                }

                if (error.ValueKind == JsonValueKind.Object)
                {
                    var message = Text(error, "message");
                    var param = Text(error, "param");

                    var detail = param is { Length: > 0 } && message is { Length: > 0 }
                        ? $"{message} ({param})"
                        : message ?? param;

                    return (EndpointError.WithoutPictures(detail), EndpointError.ContextSize(error), EndpointError.PromptTokens(error));
                }
            }
        }
        catch (JsonException)
        {
        // Not JSON.
        }

        return (EndpointError.WithoutPictures(raw.Length > 400 ? raw[..400] : raw), null, null);
    }

    /// <summary>Usage, if the endpoint sent any.</summary>
    private static LlmUsage? Usage(JsonElement chunk)
    {
        if (!chunk.TryGetProperty("usage", out var usage) || usage.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var cached = 0;

        if (usage.TryGetProperty("prompt_tokens_details", out var details) && details.ValueKind == JsonValueKind.Object)
        {
            cached = Number(details, "cached_tokens");
        }

        // prompt_tokens includes the cached part on this protocol, which is the opposite of the convention
        // the rest of d47 counts in.
        return LlmUsage.FromInclusiveInput(
            Number(usage, "prompt_tokens"),
            cached,

            // No cache-write count exists in this protocol on any implementation.
            cacheWriteTokens: 0,
            Number(usage, "completion_tokens"));
    }

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static int Number(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.TryGetInt32(out var number) ? number : 0;

    private static LlmStopReason Translate(string finishReason) => finishReason switch
    {
        "length" => LlmStopReason.MaxTokens,
        "tool_calls" or "function_call" => LlmStopReason.ToolUse,

        // A filtered completion is the endpoint declining, which surfaces as an unsure turn rather than an
        // error — the treatment a refusal gets on the Anthropic path.
        "content_filter" => LlmStopReason.Refusal,
        _ => LlmStopReason.Completed,
    };

    /// <summary>d47's four levels onto this protocol's.</summary>
    private static string Translate(ThinkingEffort effort) => effort switch
    {
        ThinkingEffort.Low => "low",
        ThinkingEffort.Medium => "medium",
        ThinkingEffort.High => "high",

        // Both map down rather than through.
        ThinkingEffort.Xhigh => "high",
        ThinkingEffort.Max => "high",
        _ => "medium",
    };

    private sealed class PendingCall
    {
        public string? Id { get; set; }

        public string? Name { get; set; }

        public System.Text.StringBuilder Arguments { get; } = new();
    }

    public void Dispose() => _endpoint.Dispose();
}
