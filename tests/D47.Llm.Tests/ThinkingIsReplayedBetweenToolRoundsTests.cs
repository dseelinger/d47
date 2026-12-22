using System.Text.Json;
using System.Text.Json.Nodes;
using D47.Core.Capabilities;
using D47.Core.Conversation;
using D47.Llm.OpenAi;
using Microsoft.Extensions.Logging;
using Xunit;

namespace D47.Llm.Tests;

/// <summary>
/// A turn of several tool rounds sends each round's thinking back on the rounds after it, and each round's
/// request begins with the whole of the one before, so the block is not refused or dropped. Every other block of
/// the round goes back too, as it was streamed.
/// </summary>
[Collection(nameof(EndpointDemotionCollection))]
public class ThinkingIsReplayedBetweenToolRoundsTests
{
    private const string Operator = "claude-opus-5-5";

    private const string Folding = "claude-sonnet-5";

    private const string FirstThought = "The Commander wants a distance.";

    private const string FirstSignature = "c2lnbmF0dXJlLW9uZQ+/==";

    public ThinkingIsReplayedBetweenToolRoundsTests() => EndpointDemotionsReset.Run();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static string[] CallingRound(string model, bool redacted = false) =>
    [
        Recordings.MessageStart(model),
        .. redacted
            ? (string[])[Recordings.RedactedThinkingBlockStart("ZW5jcnlwdGVk", index: 0)]
            :
            [
                Recordings.ThinkingBlockStart(index: 0),
                Recordings.ThinkingDelta(FirstThought, index: 0),
                Recordings.SignatureDelta(FirstSignature, index: 0),
            ],
        Recordings.BlockStop(index: 0),
        Recordings.ToolUseBlockStart("toolu_1", "look_up_distance", index: 1),
        Recordings.InputJsonDelta("""{"system":"Sol"}""", index: 1),
        Recordings.BlockStop(index: 1),
        Recordings.MessageDelta("tool_use"),
        Recordings.MessageStop(),
    ];

    private static string[] AnsweringRound(string model) =>
    [
        Recordings.MessageStart(model),
        Recordings.ThinkingBlockStart(index: 0),
        Recordings.ThinkingDelta("Sol is here.", index: 0),
        Recordings.SignatureDelta("c2lnbmF0dXJlLXR3bw==", index: 0),
        Recordings.BlockStop(index: 0),
        Recordings.TextBlockStart(index: 1),
        Recordings.TextDelta("Sol is right here.", index: 1),
        Recordings.BlockStop(index: 1),
        Recordings.MessageDelta("end_turn"),
        Recordings.MessageStop(),
    ];

    /// <summary>A two-round turn whose tool changes the recall and, when asked, the game state.</summary>
    private static async Task<(JsonElement First, JsonElement Second, IReadOnlyList<ConversationMessage> Transcript)> TwoRoundsAsync(
        string model,
        bool stateChanges,
        int maxToolRounds = 8,
        bool redacted = false)
    {
        var (requests, transcript) = await RequestsAsync(model, stateChanges, maxToolRounds, redacted, followUp: null);

        Assert.Equal(2, requests.Count);

        return (requests[0], requests[1], transcript);
    }

    /// <summary>
    /// The two-round turn, then, when <paramref name="followUp"/> is given, a one-round turn asking it.
    /// </summary>
    private static async Task<(IReadOnlyList<JsonElement> Requests, IReadOnlyList<ConversationMessage> Transcript)> RequestsAsync(
        string model,
        bool stateChanges,
        int maxToolRounds,
        bool redacted,
        string? followUp)
    {
        string[][] rounds = followUp is null
            ? [CallingRound(model, redacted), AnsweringRound(model)]
            : [CallingRound(model, redacted), AnsweringRound(model), AnsweringRound(model)];

        var (requests, transcript, _, _) = await RunAsync(model, stateChanges, rounds, maxToolRounds, followUp);

        return (requests, transcript);
    }

    /// <summary>A turn answered by <paramref name="rounds"/>, then a turn asking <paramref name="followUp"/> when it is given.</summary>
    private static async Task<(IReadOnlyList<JsonElement> Requests, IReadOnlyList<ConversationMessage> Transcript, string Spoken, IReadOnlyList<string> Logged)> RunAsync(
        string model,
        bool stateChanges,
        string[][] rounds,
        int maxToolRounds = 8,
        string? followUp = null)
    {
        using var endpoint = RecordedEndpoint.StreamingEach(rounds);

        var logger = new ListLogger();
        var spoken = new System.Text.StringBuilder();
        var state = "Docked at Jameson Memorial.";
        TurnLoop? loop = null;

        var registry = CapabilityRegistry.Build(
        [
            new CapabilityDescriptor
            {
                Id = "galaxy",
                Group = "Knowledge",
                Name = "Galaxy",
                Summary = "Looks things up in the galaxy.",
                Tools =
                [
                    new ToolDefinition
                    {
                        Name = "look_up_distance",
                        Description = "How far one system is from another.",
                        Parameters =
                        [
                            new ToolParameter
                            {
                                Name = "system",
                                Type = ToolParameterType.String,
                                Description = "The system to measure to.",
                                Required = true,
                            },
                        ],
                        Handler = (_, _) =>
                        {
                            loop!.Recall = "The Commander has just been told something new.";

                            if (stateChanges)
                            {
                                state = "Undocked from Jameson Memorial.";
                            }

                            return Task.FromResult(ToolResult.Ok("Sol is 0 light years away."));
                        },
                    },
                ],
            },
        ]);

        loop = new TurnLoop(
            registry,
            new KeywordRouter(registry),
            new LlmAvailabilityState(true),
            new SpendTracker(),
            PriceTable.Default,
            logger,
            new AnthropicLlmProvider("test-key", endpoint.BaseUrl),
            model)
        {
            Retry = RetryPolicy.Default with { Attempts = 1 },
            MaxToolRounds = maxToolRounds,
            Persona = "You are the ship's computer.",
            Recall = "The Commander flies a Python.",
            LiveGameState = () => state,
        };
        var transcript = new List<ConversationMessage>();
        loop.UseTranscript(transcript);

        await foreach (var turnEvent in loop.RunAsync("how far is Sol", cancellationToken: Token))
        {
            if (turnEvent is TurnEvent.TextDelta text)
            {
                spoken.Append(text.Text);
            }
        }

        if (followUp is not null)
        {
            await foreach (var _ in loop.RunAsync(followUp, cancellationToken: Token))
            {
            }
        }

        return ([.. endpoint.Requests.Select(Parse)], transcript, spoken.ToString(), logger.Lines);
    }

    private sealed class ListLogger : ILogger<TurnLoop>
    {
        public List<string> Lines { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) => Lines.Add(formatter(state, exception));
    }

    private static JsonElement Parse(string body) => JsonDocument.Parse(body).RootElement.Clone();

    private static string[] Raw(JsonElement array) => [.. array.EnumerateArray().Select(element => element.GetRawText())];

    /// <summary>Each element's JSON with every <c>cache_control</c> removed.</summary>
    private static string[] Unmarked(JsonElement array) =>
        [.. array.EnumerateArray().Select(element => Unmarked(JsonNode.Parse(element.GetRawText())!).ToJsonString())];

    private static JsonNode Unmarked(JsonNode node)
    {
        switch (node)
        {
            case JsonObject members:
                members.Remove("cache_control");

                foreach (var (_, member) in members)
                {
                    if (member is not null)
                    {
                        Unmarked(member);
                    }
                }

                break;

            case JsonArray items:
                foreach (var item in items)
                {
                    if (item is not null)
                    {
                        Unmarked(item);
                    }
                }

                break;
        }

        return node;
    }

    private static bool Marked(JsonElement block) =>
        block.TryGetProperty("cache_control", out var control) && control.ValueKind == JsonValueKind.Object;

    /// <summary>Every content block of every message that has a block list, in order.</summary>
    private static JsonElement[] Blocks(JsonElement messages) =>
    [
        .. messages
            .EnumerateArray()
            .Where(message => message.GetProperty("content").ValueKind == JsonValueKind.Array)
            .SelectMany(message => message.GetProperty("content").EnumerateArray()),
    ];

    [Trait("Category", "Integration")]
    [Theory]
    [InlineData(Operator)]
    [InlineData(Folding)]
    public async Task EachRoundBeginsWithTheWholeOfTheLast(string model)
    {
        var (first, second, _) = await TwoRoundsAsync(model, stateChanges: true);

        Assert.Equal(Raw(first.GetProperty("system")), Raw(second.GetProperty("system")));
        Assert.Equal(Raw(first.GetProperty("tools")), Raw(second.GetProperty("tools")));

        var before = Unmarked(first.GetProperty("messages"));
        var after = Unmarked(second.GetProperty("messages"));

        Assert.True(after.Length > before.Length);
        Assert.Equal(before, after[..before.Length]);

        // Round 1's question is the end of its history, so round 2 reads everything round 1 sent from cache.
        var question = Blocks(first.GetProperty("messages")).Single(Marked);
        Assert.Equal("text", question.GetProperty("type").GetString());
        Assert.EndsWith("how far is Sol", question.GetProperty("text").GetString(), StringComparison.Ordinal);

        var added = second.GetProperty("messages").EnumerateArray().Skip(before.Length).ToList();
        Assert.Equal("assistant", added[0].GetProperty("role").GetString());
        Assert.Equal("user", added[1].GetProperty("role").GetString());
        Assert.Equal("tool_result", added[1].GetProperty("content")[0].GetProperty("type").GetString());
    }

    /// <summary>
    /// The next turn's request repeats the last turn's first request up to its question, so it can read the
    /// entry that request wrote there.
    /// </summary>
    [Trait("Category", "Integration")]
    [Fact]
    public async Task TheNextTurnBeginsWithTheLastTurnsQuestion()
    {
        var (requests, _) = await RequestsAsync(
            "claude-sonnet-5-5", stateChanges: false, maxToolRounds: 8, redacted: false, followUp: "and Achenar");

        Assert.Equal(3, requests.Count);

        // The first request is the question and the game state after it.
        var firstRequest = requests[0].GetProperty("messages");
        var question = firstRequest[0];

        Assert.Equal("user", question.GetProperty("role").GetString());
        Assert.True(Marked(Blocks(firstRequest)[^1]), "the first request's question is not marked");
        Assert.Equal(Unmarked(firstRequest)[0], Unmarked(requests[2].GetProperty("messages"))[0]);
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task ARoundsThinkingGoesBackUnchangedInItsPlace()
    {
        var (first, second, _) = await TwoRoundsAsync(Operator, stateChanges: false);

        var assistant = second.GetProperty("messages")[first.GetProperty("messages").GetArrayLength()];
        var content = assistant.GetProperty("content");

        Assert.Equal("thinking", content[0].GetProperty("type").GetString());
        Assert.Equal(FirstThought, content[0].GetProperty("thinking").GetString());
        Assert.Equal(FirstSignature, content[0].GetProperty("signature").GetString());
        Assert.Equal("tool_use", content[1].GetProperty("type").GetString());
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task ARedactedBlockGoesBackAsItCame()
    {
        var (first, second, _) = await TwoRoundsAsync(Operator, stateChanges: false, redacted: true);

        var content = second.GetProperty("messages")[first.GetProperty("messages").GetArrayLength()].GetProperty("content");

        Assert.True(JsonElement.DeepEquals(
            JsonDocument.Parse("""{"type":"redacted_thinking","data":"ZW5jcnlwdGVk"}""").RootElement,
            content[0]));
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task ChangedStateFollowsTheToolResultsAndTheEarlierCopyStays()
    {
        var (first, second, _) = await TwoRoundsAsync(Operator, stateChanges: true);

        var messages = second.GetProperty("messages");
        var sentFirst = first.GetProperty("messages").GetArrayLength();

        Assert.Equal("Docked at Jameson Memorial.", messages[sentFirst - 1].GetProperty("content").GetString());
        Assert.Equal(sentFirst + 3, messages.GetArrayLength());
        var last = messages[messages.GetArrayLength() - 1];
        Assert.Equal("system", last.GetProperty("role").GetString());
        Assert.Equal("Undocked from Jameson Memorial.", last.GetProperty("content").GetString());
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task UnchangedStateIsNotSentAgain()
    {
        var (first, second, _) = await TwoRoundsAsync(Operator, stateChanges: false);

        Assert.Equal(first.GetProperty("messages").GetArrayLength() + 2, second.GetProperty("messages").GetArrayLength());
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task TheLastRoundKeepsItsToolsAndMayNotCallThem()
    {
        var (first, second, _) = await TwoRoundsAsync(Operator, stateChanges: false, maxToolRounds: 1);

        Assert.False(first.TryGetProperty("tool_choice", out _));
        Assert.Equal(Raw(first.GetProperty("tools")), Raw(second.GetProperty("tools")));
        Assert.Equal("none", second.GetProperty("tool_choice").GetProperty("type").GetString());
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task TheTranscriptKeepsNoThinking()
    {
        var (_, _, transcript) = await TwoRoundsAsync(Operator, stateChanges: true);

        var parts = transcript.SelectMany(message => message.Content).ToList();

        Assert.Contains(parts, part => part is ConversationContent.ToolUse);
        Assert.DoesNotContain(parts, part => part is ConversationContent.ThinkingBlock or ConversationContent.TrailingState);
    }

    private const string Search =
        """{"type":"server_tool_use","id":"srvtoolu_1","name":"web_search","input":{"query":"distance to Sol"},"caller":{"type":"direct"}}""";

    private const string SearchResult =
        """{"type":"web_search_tool_result","tool_use_id":"srvtoolu_1","content":[{"type":"web_search_result","url":"https://example.com/sol","title":"Sol","encrypted_content":"RW5jcnlwdGVk+/==","page_age":null}],"caller":{"type":"direct"}}""";

    private const string Citation =
        """{"type":"web_search_result_location","url":"https://example.com/sol","title":"Sol","encrypted_index":"SW5kZXg+/==","cited_text":"Sol is the home system."}""";

    private const string Call =
        """{"type":"tool_use","id":"toolu_1","name":"look_up_distance","input":{"system":"Sol"},"caller":{"type":"direct"}}""";

    private static string Thought(string thinking, string signature) =>
        $$"""{"type":"thinking","thinking":"{{thinking}}","signature":"{{signature}}"}""";

    /// <summary>A call as it streams: the block with an empty input, then the input in two pieces.</summary>
    private static string[] StreamedCall(string block, int index)
    {
        var start = JsonNode.Parse(block)!.AsObject();
        var input = start["input"]!.ToJsonString();
        start["input"] = new JsonObject();

        return
        [
            Recordings.BlockStart(start.ToJsonString(), index),
            Recordings.InputJsonDelta(input[..5], index),
            Recordings.InputJsonDelta(input[5..], index),
            Recordings.BlockStop(index),
        ];
    }

    private static string[] StreamedThought(string thinking, string signature, int index) =>
    [
        Recordings.ThinkingBlockStart(index),
        Recordings.ThinkingDelta(thinking, index),
        Recordings.SignatureDelta(signature, index),
        Recordings.BlockStop(index),
    ];

    private static string[] StreamedText(string text, int index) =>
    [
        Recordings.TextBlockStart(index),
        Recordings.TextDelta(text, index),
        Recordings.BlockStop(index),
    ];

    private static string[] Whole(string block, int index) => [Recordings.BlockStart(block, index), Recordings.BlockStop(index)];

    /// <summary>A web search and its result, thinking on both sides, cited text, and a call to a d47 tool.</summary>
    private static string[] SearchingRound(string model) =>
    [
        Recordings.MessageStart(model),
        .. StreamedThought(FirstThought, FirstSignature, 0),
        .. StreamedText("Let me look. ", 1),
        .. StreamedCall(Search, 2),
        .. Whole(SearchResult, 3),
        .. StreamedThought("Now the instruments.", "c2lnbmF0dXJlLXR3bw==", 4),
        .. StreamedText("According to the web, ", 5),
        Recordings.BlockStart("""{"type":"text","text":"","citations":[]}""", 6),
        Recordings.CitationsDelta(Citation, 6),
        Recordings.TextDelta("Sol is ", 6),
        Recordings.TextDelta("home.\n", 6),
        Recordings.BlockStop(6),
        .. StreamedCall(Call, 7),
        Recordings.MessageDelta("tool_use", webSearches: 1),
        Recordings.MessageStop(),
    ];

    /// <summary>The assistant messages of a request, each as its content.</summary>
    private static JsonElement[] AssistantContents(JsonElement request) =>
    [
        .. request.GetProperty("messages").EnumerateArray()
            .Where(message => message.GetProperty("role").GetString() == "assistant")
            .Select(message => message.GetProperty("content")),
    ];

    private static void AssertBlocks(JsonElement content, params string[] expected)
    {
        var blocks = content.EnumerateArray().ToList();

        Assert.Equal(expected.Select(block => Parse(block).GetProperty("type").GetString()), blocks.Select(block => block.GetProperty("type").GetString()));
        Assert.All(expected.Zip(blocks), pair => Assert.True(
            JsonElement.DeepEquals(Parse(pair.First), pair.Second),
            $"expected {pair.First} but sent {pair.Second.GetRawText()}"));
    }

    [Trait("Category", "Integration")]
    [Theory]
    [InlineData(Operator)]
    [InlineData(Folding)]
    public async Task AWebSearchAndItsCitedTextGoBackAsTheyWereStreamed(string model)
    {
        var (requests, _, _, _) = await RunAsync(model, stateChanges: false, [SearchingRound(model), AnsweringRound(model)]);

        Assert.Equal(2, requests.Count);
        AssertBlocks(
            Assert.Single(AssistantContents(requests[1])),
            Thought(FirstThought, FirstSignature),
            """{"type":"text","text":"Let me look. "}""",
            Search,
            SearchResult,
            Thought("Now the instruments.", "c2lnbmF0dXJlLXR3bw=="),
            """{"type":"text","text":"According to the web, "}""",
            $$"""{"type":"text","text":"Sol is home.\n","citations":[{{Citation}}]}""",
            Call);
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task TheCodeAroundASearchGoesBackAsItWasStreamedAndInItsContainer()
    {
        const string Code =
            """{"type":"server_tool_use","id":"srvtoolu_0","name":"code_execution","input":{"code":"print(await web_search('Sol'))"},"caller":{"type":"direct"}}""";
        const string Nested =
            """{"type":"server_tool_use","id":"srvtoolu_1","name":"web_search","input":{"query":"Sol"},"caller":{"type":"code_execution_20260120","tool_id":"srvtoolu_0"}}""";
        const string NestedResult =
            """{"type":"web_search_tool_result","tool_use_id":"srvtoolu_1","content":[{"type":"web_search_result","url":"https://example.com/sol","title":"Sol","encrypted_content":"RW5jcnlwdGVk+/==","page_age":null}],"caller":{"type":"code_execution_20260120","tool_id":"srvtoolu_0"}}""";
        const string CodeResult =
            """{"type":"code_execution_tool_result","tool_use_id":"srvtoolu_0","content":{"type":"encrypted_code_execution_result","encrypted_stdout":"U3Rkb3V0+/==","stderr":"","return_code":0,"content":[]}}""";

        string[] round =
        [
            Recordings.MessageStart(Operator),
            .. StreamedThought(FirstThought, FirstSignature, 0),
            .. StreamedCall(Code, 1),
            .. Whole(Nested, 2),
            .. Whole(NestedResult, 3),
            .. Whole(CodeResult, 4),
            .. StreamedCall(Call, 5),
            Recordings.MessageDeltaInContainer("tool_use", "container_1"),
            Recordings.MessageStop(),
        ];

        var (requests, _, _, logged) = await RunAsync(Operator, stateChanges: false, [round, AnsweringRound(Operator)]);

        Assert.Equal(2, requests.Count);
        AssertBlocks(
            Assert.Single(AssistantContents(requests[1])),
            Thought(FirstThought, FirstSignature),
            Code,
            Nested,
            NestedResult,
            CodeResult,
            Call);

        Assert.False(requests[0].TryGetProperty("container", out var none) && none.ValueKind != JsonValueKind.Null);
        Assert.Equal("container_1", requests[1].GetProperty("container").GetString());
        Assert.Contains("Model searched the web in round 1 for \"Sol\"", logged);
    }

    /// <summary>
    /// The search waits on the tool's result, and any other content in the message after it is refused. The state
    /// that changed meanwhile goes out on the round after.
    /// </summary>
    [Trait("Category", "Integration")]
    [Theory]
    [InlineData(Operator)]
    [InlineData(Folding)]
    public async Task ASearchWithNoResultYetIsFollowedByToolResultsAlone(string model)
    {
        string[] waiting =
        [
            Recordings.MessageStart(model),
            .. StreamedCall(Search, 0),
            .. StreamedCall(Call, 1),
            Recordings.MessageDelta("tool_use"),
            Recordings.MessageStop(),
        ];

        var again = Call.Replace("toolu_1", "toolu_2", StringComparison.Ordinal).Replace("Sol", "Achenar", StringComparison.Ordinal);

        string[] resumed =
        [
            Recordings.MessageStart(model),
            .. Whole(SearchResult, 0),
            .. StreamedCall(again, 1),
            Recordings.MessageDelta("tool_use"),
            Recordings.MessageStop(),
        ];

        var (requests, _, _, _) = await RunAsync(model, stateChanges: true, [waiting, resumed, AnsweringRound(model)]);

        Assert.Equal(3, requests.Count);

        var second = requests[1].GetProperty("messages");
        var last = second[second.GetArrayLength() - 1];

        AssertBlocks(Assert.Single(AssistantContents(requests[1])), Search, Call);
        Assert.Equal("user", last.GetProperty("role").GetString());
        Assert.Equal("tool_result", Assert.Single(last.GetProperty("content").EnumerateArray()).GetProperty("type").GetString());
        Assert.DoesNotContain("Undocked", second.GetRawText(), StringComparison.Ordinal);

        AssertBlocks(AssistantContents(requests[2])[1], SearchResult, again);
        Assert.Equal(Unmarked(second), Unmarked(requests[2].GetProperty("messages"))[..second.GetArrayLength()]);

        var third = requests[2].GetProperty("messages");
        Assert.Contains("Undocked", third[third.GetArrayLength() - 1].GetRawText(), StringComparison.Ordinal);
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task TheSpokenAndStoredTextOfATurnThatSearchedIsProse()
    {
        var (_, transcript, spoken, logged) = await RunAsync(
            Operator, stateChanges: false, [SearchingRound(Operator), AnsweringRound(Operator)]);

        Assert.Equal("Let me look. According to the web, Sol is home.\n Sol is right here.", spoken);
        Assert.Contains("Model searched the web in round 1 for \"distance to Sol\"", logged);

        Assert.Collection(
            transcript[1].Content,
            part => Assert.Equal(new ConversationContent.Text("Let me look."), part),
            part => Assert.Equal(new ConversationContent.Text("According to the web, Sol is home."), part),
            part => Assert.Equal(new ConversationContent.ToolUse("toolu_1", "look_up_distance", """{"system":"Sol"}"""), part));
        Assert.Equal(new ConversationContent.Text("Sol is right here."), Assert.Single(transcript[^1].Content));
        Assert.DoesNotContain(
            transcript.SelectMany(message => message.Content),
            part => part is ConversationContent.ServerToolBlock or ConversationContent.ThinkingBlock);
    }

    /// <summary>Anthropic answers a replayed empty text block with a 400, and accepts one of only whitespace.</summary>
    [Trait("Category", "Integration")]
    [Fact]
    public async Task AnEmptyTextBlockIsNotSentBackAndABlankOneIs()
    {
        string[] calling =
        [
            Recordings.MessageStart(Operator),
            .. StreamedThought(FirstThought, FirstSignature, 0),
            Recordings.TextBlockStart(1),
            Recordings.BlockStop(1),
            .. StreamedText("\n\n", 2),
            .. StreamedCall(Call, 3),
            Recordings.MessageDelta("tool_use"),
            Recordings.MessageStop(),
        ];

        var (requests, _, _, _) = await RunAsync(Operator, stateChanges: false, [calling, AnsweringRound(Operator)]);

        AssertBlocks(
            Assert.Single(AssistantContents(requests[1])),
            Thought(FirstThought, FirstSignature),
            """{"type":"text","text":"\n\n"}""",
            Call);
    }

    /// <summary>A search cut off by the output limit ends the turn as any other cut-off answer does.</summary>
    [Trait("Category", "Integration")]
    [Fact]
    public async Task ACallCutOffPartWayIsNotAnError()
    {
        using var endpoint = RecordedEndpoint.Streaming(
            Recordings.MessageStart(Operator),
            Recordings.BlockStart("""{"type":"server_tool_use","id":"srvtoolu_1","name":"web_search"}""", 0),
            Recordings.InputJsonDelta("""{"query":"dist""", 0),
            Recordings.BlockStop(0),
            Recordings.MessageDelta("max_tokens"),
            Recordings.MessageStop());

        var events = await Recordings.DrainAsync(endpoint, Recordings.Request(Operator), Token);

        var completed = Assert.IsType<LlmStreamEvent.Completed>(events[^1]);
        Assert.Equal(LlmStopReason.MaxTokens, completed.StopReason);
        Assert.True(completed.ServerCallPending);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ASearchIsReplayedWhetherOrNotAToolIsDeferred(bool deferred)
    {
        var messages = Parse(JsonSerializer.Serialize(new AnthropicLlmProvider("test-key").BuildParameters(new LlmRequest
        {
            Model = Operator,
            Effort = ThinkingEffort.Medium,
            Sampling = LlmSampling.Conversation,
            Prompt = new PromptAssembly
            {
                Tools = [new ToolAdvertisement("look_up_distance", "Measures.", """{"type":"object"}""", deferred)],
                History =
                [
                    new ConversationMessage(ConversationRole.User, "how far is Sol"),
                    new ConversationMessage(
                        ConversationRole.Assistant,
                        [
                            new ConversationContent.ServerToolBlock("anthropic", Search),
                            new ConversationContent.ServerToolBlock("anthropic", SearchResult),
                            new ConversationContent.ServerToolBlock("openai", Search),
                            new ConversationContent.ToolUse("toolu_1", "look_up_distance", """{"system":"Sol"}""")
                            {
                                Block = new ProviderBlock("anthropic", Call),
                            },
                        ]),
                    new ConversationMessage(ConversationRole.User, [new ConversationContent.ToolResult("toolu_1", "0", IsError: false)]),
                ],
            },
        }).Messages));

        AssertBlocks(messages[1].GetProperty("content"), Search, SearchResult, Call);
    }

    [Trait("Category", "Integration")]
    [Theory]
    [InlineData("messages.1.content.0: `thinking` or `redacted_thinking` blocks in the latest assistant message cannot be modified. These blocks must remain as they were in the original response.")]
    [InlineData("messages.1.content.0: Invalid `signature` in `thinking` block")]
    [InlineData("messages.1.content.4: Invalid `signature` in `thinking` block. The block is bound to a different conversation. Remove the block, or set `thinking.block_binding.prefix_mismatch_behavior` to \"drop_block\". The first difference is a tool_search_tool_result block.")]
    public async Task ARefusedThinkingBlockDemotesNothingAndIsNotSentAgain(string message)
    {
        using var endpoint = RecordedEndpoint.Failing(400, JsonSerializer.Serialize(new
        {
            type = "error",
            error = new { type = "invalid_request_error", message },
        }));

        var events = await Recordings.DrainAsync(endpoint, Recordings.Request(Operator), Token);

        Assert.IsType<LlmStreamEvent.Failed>(Assert.Single(events));
        Assert.Single(endpoint.Requests);
        Assert.Empty(EndpointDemotions.RefusedBy(endpoint.BaseUrl, Operator));
    }

    [Theory]
    [InlineData(Operator)]
    [InlineData(Folding)]
    public void StateAnEarlierRoundSentIsRenderedAsItWasSent(string model)
    {
        var provider = new AnthropicLlmProvider("test-key");

        Assert.Equal(
            Anthropic(provider, model, History(sent: false, thinking: false), "Docked."),
            Anthropic(provider, model, History(sent: true, thinking: false), trailing: null));
    }

    [Fact]
    public void TheOpenAiProtocolsSendNoThinkingAndStateWhereItWasSent()
    {
        using var chat = new ChatCompletionsLlmProvider(apiKey: null, endpoint: null);
        using var responses = new ResponsesLlmProvider("sk-test", endpoint: null);

        Func<LlmRequest, ReadOnlyMemory<byte>>[] builders = [chat.BuildBody, responses.BuildBody];

        foreach (var build in builders)
        {
            Assert.Equal(
                OpenAi(build, History(sent: false, thinking: false), "Docked."),
                OpenAi(build, History(sent: true, thinking: true), trailing: null));
        }
    }

    /// <summary>An exchange and a question, with the state already on the question when it was sent.</summary>
    private static List<ConversationMessage> History(bool sent, bool thinking)
    {
        ConversationContent[] reasoning = thinking
            ?
            [
                new ConversationContent.ThinkingBlock("anthropic", """{"type":"thinking","thinking":"x","signature":"y"}"""),
                new ConversationContent.ServerToolBlock("anthropic", Search),
            ]
            : [];
        ConversationContent[] state = sent ? [new ConversationContent.TrailingState("Docked.")] : [];

        return
        [
            new ConversationMessage(ConversationRole.User, "where am I"),
            new ConversationMessage(ConversationRole.Assistant, [.. reasoning, new ConversationContent.Text("Shinrarta Dezhra.")]),
            new ConversationMessage(ConversationRole.User, [new ConversationContent.Text("how far is Sol"), .. state]),
        ];
    }

    private static string Anthropic(AnthropicLlmProvider provider, string model, List<ConversationMessage> history, string? trailing) =>
        JsonSerializer.Serialize(provider.BuildParameters(new LlmRequest
        {
            Model = model,
            Effort = ThinkingEffort.Medium,
            Sampling = LlmSampling.Conversation,
            Prompt = new PromptAssembly { History = history, LiveGameState = trailing },
        }).Messages);

    private static string OpenAi(Func<LlmRequest, ReadOnlyMemory<byte>> build, List<ConversationMessage> history, string? trailing) =>
        System.Text.Encoding.UTF8.GetString(build(OpenAiRecordings.Ask() with
        {
            Prompt = new PromptAssembly { History = history, LiveGameState = trailing },
        }).Span);
}
