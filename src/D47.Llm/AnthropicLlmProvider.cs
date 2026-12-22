using System.Text.Json;
using System.Text.Json.Nodes;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Models.Messages;
using Anthropic.Models.Models;
using D47.Core.Catalog;
using D47.Core.Conversation;
using D47.Llm.OpenAi;
using CoreConversation = D47.Core.Conversation;

namespace D47.Llm;

/// <summary>The Anthropic implementation of <see cref="ILlmProvider"/>.</summary>
public sealed class AnthropicLlmProvider : ILlmProvider
{
    /// <summary>The failure when the endpoint refuses tool search.</summary>
    internal const string ToolSearchRefused =
        "Anthropic refused tool search for this model, so it will be sent the mode's tool list.";

    // ---- No temperature goes to Anthropic, and that is the finding rather than an omission ---- #98 opened
    // by saying "Anthropic's path takes temperature too, but interacts with effort/thinking, so the omission
    // rules Phase 54 already wrote apply here".

    /// <summary>The ceiling on searches in one turn.</summary>
    private const long MaxWebSearchesPerTurn = 3;

    /// <summary>How many content blocks may pass before an intermediate cache breakpoint is spent.</summary>
    private const int BlocksPerBreakpoint = 15;

    /// <summary>The per-request breakpoint budget.</summary>
    private const int MaxBreakpoints = 4;

    private readonly AnthropicClient _client;

    private readonly ModelCatalogSource _catalog;

    /// <summary>Whether this is Anthropic's own endpoint rather than a gateway.</summary>
    private readonly bool _ownEndpoint;

    /// <summary>The address demotions are recorded against.</summary>
    private readonly string _endpoint;

    /// <summary>
    /// <paramref name="baseUrl"/> is null for Anthropic's own endpoint; <paramref name="catalog"/> is null for
    /// <see cref="ModelCatalogSource.Shared"/>.
    /// </summary>
    public AnthropicLlmProvider(string apiKey, string? baseUrl = null, ModelCatalogSource? catalog = null)
    {
        _catalog = catalog ?? ModelCatalogSource.Shared;
        _ownEndpoint = string.IsNullOrWhiteSpace(baseUrl);
        _endpoint = string.IsNullOrWhiteSpace(baseUrl) ? "https://api.anthropic.com" : baseUrl;

        // Still testing baseUrl rather than the field just set from it: the null analysis follows
        // IsNullOrWhiteSpace and does not follow a bool that happens to mean the same.
        _client = string.IsNullOrWhiteSpace(baseUrl)
            ? new AnthropicClient { ApiKey = apiKey }
            : new AnthropicClient { ApiKey = apiKey, BaseUrl = baseUrl };
    }

    public string Id => "anthropic";

    public string DefaultModel => _catalog.Current.DefaultFor(Id) ?? string.Empty;

    public LlmProviderCapabilities CapabilitiesFor(string model)
    {
        var traits = Traits(model);

        return new()
        {
            SupportsPromptCaching = true,

            // Both halves, and in this order: what is known, then what has been learned.
            SupportsThinkingEffort =
                !traits.LegacyThinking
                && EndpointDemotions.Allows(_endpoint, Demotable.AdaptiveThinking, model),

            SupportsOperatorSystemMessages = traits.OperatorSystemMessages,
            MinimumCacheablePrefixTokens = traits.MinimumCacheablePrefix,
            SupportsToolCalls = true,
            SupportsWebSearch = _ownEndpoint,
            SupportsToolSearch =
                _ownEndpoint
                && traits.ToolSearch
                && EndpointDemotions.Allows(_endpoint, Demotable.ToolSearch, model),
            SupportsImages = traits.Images,
        };
    }

    private ModelTraits Traits(string model) => _catalog.TraitsFor(Id, model);

    public async IAsyncEnumerable<LlmStreamEvent> StreamAsync(
        LlmRequest request,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var usage = LlmUsage.None;
        var stopReason = LlmStopReason.Completed;

        // A block arrives as a content_block_start, a run of deltas and a content_block_stop. Every one goes back
        // on the turn's later rounds exactly as it came.
        var building = new Dictionary<long, PendingBlock>();

        // What each call Anthropic runs itself searched for, by the call's id.
        var queries = new Dictionary<string, string>(StringComparer.Ordinal);

        // The calls Anthropic runs itself that have no result yet.
        var unanswered = new HashSet<string>(StringComparer.Ordinal);
        string? container = null;

        var before = EndpointDemotions.RefusedBy(_endpoint, request.Model);
        var stream = _client.Messages.CreateStreaming(BuildParameters(request), cancellationToken)
            .GetAsyncEnumerator(cancellationToken);

        // How many events have come off the stream, and whether this turn has already spent its one demotion.
        var advanced = 0;
        var demoted = false;

        while (true)
        {
            // The enumerator is advanced by hand: C# forbids yielding from a catch block, and every transport
            // and API failure has to leave here as a Failed event rather than as an exception crossing the
            // seam.
            var finished = false;
            RawMessageStreamEvent streamEvent = default!;
            string? failureMessage = null;
            var failureTransient = false;
            Demotable? refused = null;

            try
            {
                finished = !await stream.MoveNextAsync().ConfigureAwait(false);
                if (!finished)
                {
                    streamEvent = stream.Current;
                }

                advanced++;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                failureMessage = Describe(ex);
                failureTransient = IsTransient(ex);

                // Read from the exception's own text rather than from Describe's, which replaces the body
                // with one of d47's sentences for the cases it recognises.
                refused = ex is AnthropicBadRequestException or AnthropicUnprocessableEntityException
                    ? WhatWasRejected(ex.Message)
                    : null;
            }

            if (failureMessage is not null)
            {
                // Not retried here: the provider holds only the deferred list, and the mode's list is TurnLoop's
                // to build on the next turn.
                if (refused == Demotable.ToolSearch)
                {
                    if (advanced == 0 && request.Prompt.Tools.Any(tool => tool.Deferred))
                    {
                        EndpointDemotions.Demote(_endpoint, Demotable.ToolSearch, request.Model);
                        failureMessage = ToolSearchRefused;
                    }
                }

                // Advertise, then demote (Phase 29, ported here by Phase 54).
                // A refused "thinking off" says nothing about whether the model takes adaptive thinking.
                else if (advanced == 0 && !demoted && refused is { } rejected
                    && !(rejected == Demotable.AdaptiveThinking && TurnsThinkingOff(request))
                    && EndpointDemotions.DemoteSent(_endpoint, rejected, before, request.Model))
                {
                    demoted = true;

                    await stream.DisposeAsync().ConfigureAwait(false);

                    // Rebuilt rather than amended: CapabilitiesFor reads the demotion just recorded, so the
                    // second request is assembled by the same code that will assemble every request after it.
                    stream = _client.Messages.CreateStreaming(BuildParameters(request), cancellationToken)
                        .GetAsyncEnumerator(cancellationToken);

                    continue;
                }

                yield return new LlmStreamEvent.Failed(failureMessage, failureTransient);
                yield break;
            }

            if (finished)
            {
                break;
            }

            if (streamEvent.TryPickContentBlockDelta(out var blockDelta))
            {
                var pending = building.GetValueOrDefault(blockDelta!.Index);

                if (blockDelta.Delta.TryPickText(out var text))
                {
                    pending?.Text.Append(text!.Text);

                    yield return new LlmStreamEvent.TextDelta(text!.Text);
                }
                else if (blockDelta.Delta.TryPickThinking(out var thinking))
                {
                    pending?.Text.Append(thinking!.Thinking);

                    yield return new LlmStreamEvent.ThinkingDelta(thinking!.Thinking);
                }
                else if (blockDelta.Delta.TryPickSignature(out var signature))
                {
                    pending?.Signature.Append(signature!.Signature);
                }
                else if (blockDelta.Delta.TryPickInputJson(out var inputJson))
                {
                    pending?.Input.Append(inputJson!.PartialJson);
                }
                else if (blockDelta.Delta.TryPickCitations(out var cited)
                         && cited!.RawData.TryGetValue("citation", out var citation))
                {
                    pending?.Citations.Add(citation);
                }
            }
            else if (streamEvent.TryPickContentBlockStart(out var blockStart))
            {
                building[blockStart!.Index] = new PendingBlock(blockStart.ContentBlock.Json);
            }
            else if (streamEvent.TryPickContentBlockStop(out var blockStop))
            {
                if (!building.Remove(blockStop!.Index, out var block))
                {
                    continue;
                }

                var json = block.Serialize();

                switch (block.Type)
                {
                    case "text":
                        // Anthropic refuses an empty text block sent back, and accepts one of only whitespace.
                        if (block.Field("text") is { Length: > 0 } || block.Text.Length > 0)
                        {
                            yield return new LlmStreamEvent.TextBlock(json);
                        }

                        break;

                    case "thinking" or "redacted_thinking":
                        yield return new LlmStreamEvent.ThinkingBlock(json);
                        break;

                    case "tool_use":
                        yield return new LlmStreamEvent.ToolUse(
                            block.Field("id") ?? string.Empty,
                            block.Field("name") ?? string.Empty,
                            block.InputJson)
                        {
                            BlockJson = json,
                        };
                        break;

                    case "server_tool_use":
                        var query = QueryIn(json);

                        if (block.Field("id") is { } id)
                        {
                            queries[id] = query;
                            unanswered.Add(id);
                        }

                        if (IsToolSearch(block))
                        {
                            yield return new LlmStreamEvent.Opaque(json);
                            break;
                        }

                        yield return new LlmStreamEvent.ServerToolBlock(json);

                        if (block.Field("name") == "web_search")
                        {
                            yield return new LlmStreamEvent.WebSearched(query);
                        }

                        break;

                    default:
                        var answered = block.Field("tool_use_id") ?? string.Empty;
                        unanswered.Remove(answered);

                        if (block.Type == "tool_search_tool_result")
                        {
                            yield return new LlmStreamEvent.Opaque(json);
                            yield return new LlmStreamEvent.ToolSearched(
                                queries.GetValueOrDefault(answered, string.Empty),
                                ToolsFound(block.Start));
                            break;
                        }

                        yield return new LlmStreamEvent.ServerToolBlock(json);
                        break;
                }
            }
            else if (streamEvent.TryPickStart(out var start))
            {
                usage = Merge(usage, start!.Message.Usage);
                container = start.Message.Container?.ID;

                yield return new LlmStreamEvent.Started(
                    new LlmUsage(usage.InputTokens, 0, usage.CacheCreationInputTokens, usage.CacheReadInputTokens));
            }
            else if (streamEvent.TryPickDelta(out var messageDelta))
            {
                usage = Merge(usage, messageDelta!.Usage);
                container = messageDelta.Delta.Container?.ID ?? container;
                stopReason = messageDelta.Delta.StopReason is { } reason ? Translate(reason) : LlmStopReason.Completed;
            }
        }

        await stream.DisposeAsync().ConfigureAwait(false);

        yield return new LlmStreamEvent.Completed(usage, stopReason)
        {
            ServerCallPending = unanswered.Count > 0,
            ContainerId = container,
        };
    }

    internal MessageCreateParams BuildParameters(LlmRequest request)
    {
        var prompt = request.Prompt;
        var capabilities = CapabilitiesFor(request.Model);
        var deferring = prompt.Tools.Any(tool => tool.Deferred);

        var messages = new List<MessageParam>();

        // Each cache breakpoint walks back at most 20 content blocks looking for a prior entry, and one
        // agentic turn produces a tool_use and a tool_result per call, so a long tool exchange spends
        // intermediate breakpoints to keep the last cache entry within that lookback.
        var blocksSinceBreakpoint = 0;

        // The system block and the end of the history each hold one.
        var breakpointsSpent = 2;

        // Another provider's blocks are not sent, and nor are this provider's tool search blocks on a request
        // that defers no tool: a replayed tool_reference to a tool the request does not declare is a 400.
        List<ConversationContent> Sent(ConversationMessage turn) => turn.Content
            .Where(part => part switch
            {
                ConversationContent.Opaque opaque => opaque.ProviderId == Id && deferring,
                ConversationContent.ThinkingBlock thinking => thinking.ProviderId == Id,
                ConversationContent.ServerToolBlock call => call.ProviderId == Id,
                ConversationContent.TrailingState => false,
                _ => true,
            })
            .ToList();

        // The end of the history is cached, ahead of the live game state, so each tool round reads what the
        // round before it sent. Never a thinking block, which cannot carry a breakpoint.
        var endOfHistory = prompt.History
            .Select(Sent)
            .LastOrDefault(parts => parts.Count > 0)?
            .LastOrDefault(part => part is ConversationContent.Text
                                   or ConversationContent.ToolUse
                                   or ConversationContent.ToolResult);

        // The blocks the last message was built from.
        List<ContentBlockParam> lastBlocks = [];

        foreach (var turn in prompt.History)
        {
            var role = turn.Role == ConversationRole.Assistant ? Role.Assistant : Role.User;
            var parts = Sent(turn);

            if (parts.Count == 0)
            {
                continue;
            }

            // Always a block list, never a plain string, so a message has the same form on every request
            // it is sent in, whether or not it carries the breakpoint.
            var blocks = new List<ContentBlockParam>();

            foreach (var part in parts)
            {
                blocksSinceBreakpoint++;
                var marked = ReferenceEquals(part, endOfHistory) ? new CacheControlEphemeral() : null;

                switch (part)
                {
                    // As it came. The end of the history is the user's on the turn that produced it, so it is
                    // never one of these.
                    case ConversationContent.Text { Block: { } sent } when sent.ProviderId == Id && marked is null:
                        blocks.Add(Block(sent.Json));
                        break;

                    case ConversationContent.ToolUse { Block: { } sent } when sent.ProviderId == Id && marked is null:
                        blocks.Add(Block(sent.Json));
                        break;

                    case ConversationContent.Text text:
                        blocks.Add(new TextBlockParam { Text = text.Value, CacheControl = marked });
                        break;

                    case ConversationContent.ToolUse call:
                        blocks.Add(new ToolUseBlockParam
                        {
                            ID = call.Id,
                            Name = call.Name,
                            Input = Parse(call.InputJson),
                            CacheControl = marked,
                        });
                        break;

                    case ConversationContent.ToolResult result:
                        // An intermediate breakpoint goes on a tool result, because tool results are what
                        // make a turn long enough to need one.
                        var spendHere = blocksSinceBreakpoint >= BlocksPerBreakpoint
                                        && breakpointsSpent < MaxBreakpoints
                                        && marked is null
                                        && ReferenceEquals(part, parts[^1]);

                        blocks.Add(new ToolResultBlockParam
                        {
                            ToolUseID = result.ToolUseId,
                            Content = ResultContent(result, capabilities.SupportsImages),
                            IsError = result.IsError,
                            CacheControl = spendHere ? new CacheControlEphemeral() : marked,
                        });

                        if (spendHere)
                        {
                            breakpointsSpent++;
                            blocksSinceBreakpoint = 0;
                        }

                        break;

                    case ConversationContent.Opaque opaque:
                        blocks.Add(Block(opaque.Json));
                        break;

                    case ConversationContent.ThinkingBlock thinking:
                        blocks.Add(Block(thinking.Json));
                        break;

                    case ConversationContent.ServerToolBlock call:
                        blocks.Add(Block(call.Json));
                        break;
                }
            }

            messages.Add(new MessageParam { Role = role, Content = blocks });
            lastBlocks = blocks;
            AttachSentState(turn);
        }

        // Live game state goes after the cached history either way, and state an earlier round of this turn sent
        // goes where that round put it, so that each round's request begins with the whole of the last one.
        void AttachSentState(ConversationMessage turn)
        {
            foreach (var sent in turn.Content.OfType<ConversationContent.TrailingState>())
            {
                AttachState(sent.Value);
            }
        }

        void AttachState(string? state)
        {
            if (string.IsNullOrWhiteSpace(state))
            {
                return;
            }

            if (capabilities.SupportsOperatorSystemMessages)
            {
                messages.Add(new MessageParam { Role = Role.System, Content = state });
            }
            else if (messages.Count > 0)
            {
                // Folded into the last message rather than added after it: a message of its own would be a
                // second user turn in a row, and in the middle of a tool round it would stand between a
                // tool_use and the result answering it. After the blocks rather than before them, because a
                // user message carrying tool results has to open with them, and the breakpoint stays on the
                // last history block.
                var last = messages[^1];
                lastBlocks = [.. lastBlocks, new TextBlockParam { Text = $"<system-reminder>\n{state}\n</system-reminder>" }];
                messages[^1] = new MessageParam { Role = last.Role, Content = lastBlocks };
            }
        }

        AttachState(prompt.TrailingState);

        // Position 1, serialised before everything else.
        // The search tool first when any tool is deferred, because it is the one that loads them.
        List<ToolUnion> tools =
        [
            .. deferring ? [new ToolUnion(ToolSearchTool())] : Array.Empty<ToolUnion>(),
            .. prompt.Tools.Select(Translate),
            .. WebSearchTool(request),
        ];

        return new MessageCreateParams
        {
            Model = request.Model,
            MaxTokens = request.MaxOutputTokens,
            Tools = tools,

            // The tools stay declared when calls are not allowed, so the prefix does not change.
            ToolChoice = !request.ToolCallsAllowed && tools.Count > 0 ? new ToolChoice(new ToolChoiceNone()) : null,

            // The first cache breakpoint.
            System = new List<TextBlockParam>
            {
                new()
                {
                    Text = prompt.RenderCachedSystemBlock(),
                    CacheControl = new CacheControlEphemeral(),
                },
            },

            // Adaptive rather than a token budget: budget_tokens is removed on Opus 5 and returns a 400.
            // Effort is still sent with thinking off, because it also sets how long the answer runs.
            Thinking = !capabilities.SupportsThinkingEffort ? (ThinkingConfigParam?)null
                : TurnsThinkingOff(request) ? new ThinkingConfigDisabled()
                : new ThinkingConfigAdaptive { Display = Display.Summarized },
            OutputConfig = capabilities.SupportsThinkingEffort
                ? new OutputConfig { Effort = Translate(request.Effort) }
                : null,
            Messages = messages,
            Container = request.ContainerId,
        };
    }

    /// <summary>
    /// Whether this request is sent with thinking disabled: asked for, and accepted by the model at the
    /// request's effort. A current model sent no <c>thinking</c> field still thinks.
    /// </summary>
    private bool TurnsThinkingOff(LlmRequest request) =>
        !request.ThinkingAllowed
        && Traits(request.Model).CanDisableThinking
        && request.Effort <= CoreConversation.ThinkingEffort.High;

    /// <summary>The result's text, followed by its picture where the model reads one.</summary>
    private static ToolResultBlockParamContent ResultContent(ConversationContent.ToolResult result, bool readsImages)
    {
        if (result.Image is not { } image)
        {
            return result.Content;
        }

        if (!readsImages)
        {
            return ImageText.WithoutPicture(result.Content);
        }

        var source = new Dictionary<string, System.Text.Json.JsonElement>(StringComparer.Ordinal)
        {
            ["type"] = System.Text.Json.JsonSerializer.SerializeToElement("base64"),
            ["media_type"] = System.Text.Json.JsonSerializer.SerializeToElement(image.MediaType),
            ["data"] = System.Text.Json.JsonSerializer.SerializeToElement(Convert.ToBase64String(image.Data)),
        };

        return new List<Block>
        {
            new TextBlockParam { Text = result.Content },
            new ImageBlockParam { Source = Base64ImageSource.FromRawUnchecked(source) },
        };
    }

    /// <summary>A block kept as JSON, as the SDK sends it.</summary>
    private static ContentBlockParam Block(string json)
    {
        using var document = System.Text.Json.JsonDocument.Parse(json);

        return new ContentBlockParam(document.RootElement.Clone());
    }

    /// <summary>The web search declaration, or nothing.</summary>
    private IEnumerable<ToolUnion> WebSearchTool(LlmRequest request)
    {
        if (!request.WebSearch)
        {
            yield break;
        }

        yield return Traits(request.Model).BasicWebSearchOnly
            ? new ToolUnion(new WebSearchTool20250305 { MaxUses = MaxWebSearchesPerTurn })
            : new ToolUnion(new WebSearchTool20260318 { MaxUses = MaxWebSearchesPerTurn });
    }

    /// <summary>A content block being assembled from the stream.</summary>
    private sealed class PendingBlock(JsonElement start)
    {
        public JsonElement Start { get; } = start;

        public string? Type => Field("type");

        /// <summary>The text of a text block, or the thinking of a thinking block.</summary>
        public System.Text.StringBuilder Text { get; } = new();

        public System.Text.StringBuilder Signature { get; } = new();

        public System.Text.StringBuilder Input { get; } = new();

        public List<JsonElement> Citations { get; } = [];

        /// <summary>A call's arguments: the deltas, or the start's own input when there were none.</summary>
        public string InputJson =>
            Input.Length > 0 ? Input.ToString()
            : Start.TryGetProperty("input", out var input) ? input.GetRawText()
            : "{}";

        public string? Field(string name) =>
            Start.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

        /// <summary>The whole block: the start with the deltas applied.</summary>
        public string Serialize()
        {
            var block = JsonNode.Parse(Start.GetRawText())!.AsObject();

            switch (Type)
            {
                case "text":
                    block["text"] = Field("text") + Text;

                    if (Citations.Count > 0)
                    {
                        block["citations"] = new JsonArray(
                        [
                            .. (block["citations"] as JsonArray ?? []).Select(citation => citation?.DeepClone()),
                            .. Citations.Select(citation => JsonNode.Parse(citation.GetRawText())),
                        ]);
                    }

                    break;

                case "thinking":
                    block["thinking"] = Field("thinking") + Text;
                    block["signature"] = Field("signature") + Signature;
                    break;

                case "tool_use" or "server_tool_use":
                    block["input"] = CompleteInput();
                    break;
            }

            return block.ToJsonString();
        }

        /// <summary><see cref="InputJson"/>, or an empty object for a call that was cut off part-way.</summary>
        private JsonNode CompleteInput()
        {
            try
            {
                return JsonNode.Parse(InputJson) ?? new JsonObject();
            }
            catch (JsonException)
            {
                return new JsonObject();
            }
        }
    }

    /// <summary>The BM25 tool search declaration.</summary>
    private static ToolSearchToolBm25_20251119 ToolSearchTool() =>
        ToolSearchToolBm25_20251119.FromRawUnchecked(Parse(
            """{"type":"tool_search_tool_bm25_20251119","name":"tool_search_tool_bm25"}"""));

    /// <summary>The advertisement as the API wants it. A deferred tool carries no <c>cache_control</c>.</summary>
    private static ToolUnion Translate(ToolAdvertisement tool) => new Tool
    {
        Name = tool.Name,
        Description = tool.Description,
        InputSchema = InputSchema.FromRawUnchecked(Parse(tool.InputSchemaJson)),
        DeferLoading = tool.Deferred ? true : null,
    };

    /// <summary>Whether a server_tool_use is a tool search rather than another server tool.</summary>
    private static bool IsToolSearch(PendingBlock call) =>
        call.Field("name")?.StartsWith("tool_search_tool", StringComparison.Ordinal) == true;

    /// <summary>The query a server tool call was made with, or an empty string.</summary>
    private static string QueryIn(string blockJson)
    {
        using var document = JsonDocument.Parse(blockJson);

        return document.RootElement.TryGetProperty("input", out var input)
               && input.ValueKind == JsonValueKind.Object
               && input.TryGetProperty("query", out var query)
               && query.ValueKind == JsonValueKind.String
            ? query.GetString() ?? string.Empty
            : string.Empty;
    }

    /// <summary>The tool names a search result references.</summary>
    private static List<string> ToolsFound(JsonElement block)
    {
        if (!block.TryGetProperty("content", out var content)
            || content.ValueKind != System.Text.Json.JsonValueKind.Object
            || !content.TryGetProperty("tool_references", out var references)
            || references.ValueKind != System.Text.Json.JsonValueKind.Array)
        {
            return [];
        }

        return
        [
            .. references.EnumerateArray()
                .Where(reference => reference.ValueKind == System.Text.Json.JsonValueKind.Object)
                .Select(reference => reference.TryGetProperty("tool_name", out var name) ? name.GetString() : null)
                .OfType<string>(),
        ];
    }

    /// <summary>A JSON object as the SDK's raw property bag, preserving the order it was written in.</summary>
    private static Dictionary<string, System.Text.Json.JsonElement> Parse(string json)
    {
        var properties = new Dictionary<string, System.Text.Json.JsonElement>(StringComparer.Ordinal);

        using var document = System.Text.Json.JsonDocument.Parse(json);

        if (document.RootElement.ValueKind == System.Text.Json.JsonValueKind.Object)
        {
            foreach (var property in document.RootElement.EnumerateObject())
            {
                // Cloned because the document is disposed on the way out of this method, and an un-cloned
                // JsonElement is a window onto buffers that go with it.
                properties[property.Name] = property.Value.Clone();
            }
        }

        return properties;
    }

    /// <summary>Which optional field the endpoint refused, if it named one (Phase 54).</summary>
    internal static Demotable? WhatWasRejected(string? detail)
    {
        if (string.IsNullOrWhiteSpace(detail))
        {
            return null;
        }

        var said = detail.ToLowerInvariant();

        // The refusal is of a thinking block sent back, not of the thinking setting. Read first, because the
        // message can go on to name the block or the tool that changed.
        if (said.Contains("bound to a different conversation", StringComparison.Ordinal)
            || said.Contains("cannot be modified", StringComparison.Ordinal)
            || said.Contains("signature", StringComparison.Ordinal))
        {
            return null;
        }

        if (said.Contains("tool_search", StringComparison.Ordinal)
            || said.Contains("tool search", StringComparison.Ordinal)
            || said.Contains("defer_loading", StringComparison.Ordinal)
            || said.Contains("tool_reference", StringComparison.Ordinal))
        {
            return Demotable.ToolSearch;
        }

        return said.Contains("output_config", StringComparison.Ordinal)
               || said.Contains("thinking", StringComparison.Ordinal)
               || said.Contains("effort", StringComparison.Ordinal)
            ? Demotable.AdaptiveThinking
            : null;
    }

    private static Effort Translate(CoreConversation.ThinkingEffort effort) => effort switch
    {
        CoreConversation.ThinkingEffort.Low => Effort.Low,
        CoreConversation.ThinkingEffort.Medium => Effort.Medium,
        CoreConversation.ThinkingEffort.High => Effort.High,

        // Straight through: the pinned SDK's Effort is { Low, Medium, High, Xhigh, Max }.
        CoreConversation.ThinkingEffort.Xhigh => Effort.Xhigh,
        CoreConversation.ThinkingEffort.Max => Effort.Max,
        _ => Effort.High,
    };

    /// <summary><c>pause_turn</c> is here because it was silently absent.</summary>
    private static LlmStopReason Translate(StopReason stopReason) => stopReason switch
    {
        StopReason.Refusal => LlmStopReason.Refusal,
        StopReason.MaxTokens => LlmStopReason.MaxTokens,
        StopReason.ToolUse => LlmStopReason.ToolUse,
        StopReason.PauseTurn => LlmStopReason.Paused,

        // The context window filling is a truncation like any other.
        StopReason.ModelContextWindowExceeded => LlmStopReason.MaxTokens,

        // EndTurn, StopSequence, and anything a later SDK adds.
        _ => LlmStopReason.Completed,
    };

    // Usage arrives split across message_start and message_delta, and the two events carry different types
    // for it.

    private static LlmUsage Merge(LlmUsage current, Usage? incoming) =>
        incoming is null
            ? current
            : new LlmUsage(
                Math.Max(current.InputTokens, (int)incoming.InputTokens),
                Math.Max(current.OutputTokens, (int)incoming.OutputTokens),
                Math.Max(current.CacheCreationInputTokens, (int)(incoming.CacheCreationInputTokens ?? 0)),
                Math.Max(current.CacheReadInputTokens, (int)(incoming.CacheReadInputTokens ?? 0)))
            {
                WebSearchRequests = Math.Max(
                    current.WebSearchRequests,
                    (int)(incoming.ServerToolUse?.WebSearchRequests ?? 0)),
            };

    private static LlmUsage Merge(LlmUsage current, MessageDeltaUsage? incoming) =>
        incoming is null
            ? current
            : new LlmUsage(
                Math.Max(current.InputTokens, (int)(incoming.InputTokens ?? 0)),
                Math.Max(current.OutputTokens, (int)incoming.OutputTokens),
                Math.Max(current.CacheCreationInputTokens, (int)(incoming.CacheCreationInputTokens ?? 0)),
                Math.Max(current.CacheReadInputTokens, (int)(incoming.CacheReadInputTokens ?? 0)))
            {
                WebSearchRequests = Math.Max(
                    current.WebSearchRequests,
                    (int)(incoming.ServerToolUse?.WebSearchRequests ?? 0)),
            };

    /// <summary>Asks the endpoint for its Claude models, every page. Free: it runs no completion.</summary>
    public async Task<EndpointModels> ListModelsAsync(CancellationToken cancellationToken)
    {
        try
        {
            var page = await _client.Models.List(new ModelListParams(), cancellationToken).ConfigureAwait(false);
            var listed = new List<ListedModel>();

            await foreach (var model in page.Paginate(cancellationToken).ConfigureAwait(false))
            {
                if (model.ID.StartsWith("claude-", StringComparison.Ordinal))
                {
                    listed.Add(new ListedModel(model.ID, model.DisplayName, model.CreatedAt)
                    {
                        AdaptiveThinking = model.Capabilities?.Thinking?.Types?.Adaptive?.Supported,
                    });
                }
            }

            return new EndpointModels(
                EndpointReach.Answered,
                [.. listed.Select(model => model.Id).Order(StringComparer.Ordinal)],
                null)
            {
                Listed = listed,
            };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return IsTransient(ex) || ex is not AnthropicApiException
                ? EndpointModels.Unreachable(Describe(ex))
                : EndpointModels.Refused(Describe(ex));
        }
    }

    /// <summary>Transient means "the same request may work shortly".</summary>
    private static bool IsTransient(Exception ex) => ex switch
    {
        AnthropicRateLimitException => true,
        Anthropic5xxException => true,
        AnthropicIOException => true,
        TimeoutException => true,
        _ => false,
    };

    private static string Describe(Exception ex) => ex switch
    {
        AnthropicRateLimitException => "Rate limited by Anthropic; it should clear shortly.",
        Anthropic5xxException => "Anthropic reported a server error; it should clear shortly.",
        AnthropicIOException => "Could not reach Anthropic — check the network connection.",
        AnthropicUnauthorizedException => "The Anthropic API key was rejected. Check it in settings.",
        AnthropicForbiddenException => "This Anthropic key is not permitted to use that model.",
        AnthropicNotFoundException => "Anthropic does not recognise that model name.",
        _ => ex.Message,
    };
}
