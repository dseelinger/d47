using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json.Nodes;
using System.Threading.Channels;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

// A module for the integration tests: echo, pid, say, play, send, busy, volume, sample and touch tools, and the page d47://pages/main, over stdio.
// resume, hold, hold_too, skip, back and odd carry "d47/media", and keys lists the calls made to them.
// "--protocol <version>" makes it offer that protocol version instead of the newest; "--linger" keeps it
// running for a second and a half after its input closes; "--deaf" makes it ignore notifications/d47/busy
// and notifications/d47/volume.
const string Page = "d47://pages/main";

var heard = new ConcurrentQueue<string>();
var levels = new ConcurrentQueue<string>();
var keys = new ConcurrentQueue<string>();

McpServerTool MediaTool(string name, string key) => McpServerTool.Create(
    () =>
    {
        keys.Enqueue(name);
        return $"{name} done";
    },
    new McpServerToolCreateOptions { Name = name, Meta = new JsonObject { ["d47/media"] = key } });

var options = new McpServerOptions
{
    Handlers = new McpServerHandlers
    {
        ReadResourceHandler = (request, _) => ValueTask.FromResult(new ReadResourceResult
        {
            Contents = request.Params?.Uri == Page
                ? [new TextResourceContents { Uri = Page, MimeType = "application/json", Text = """{"parts":[{"type":"DataBlock","prose":"Fake page."}]}""" }]
                : [],
        }),
        NotificationHandlers = args.Contains("--deaf")
            ? []
            :
            [
                new("notifications/d47/busy", (notification, _) =>
                {
                    heard.Enqueue(notification.Params?["busy"]?.ToJsonString() ?? "none");
                    return ValueTask.CompletedTask;
                }),
            ],
    },
    ProtocolVersion = args is ["--protocol", var version, ..] ? version : null,
    ServerInfo = new Implementation { Name = "fake", Version = "1.0.0" },
    ToolCollection =
    [
        McpServerTool.Create((string text) => text, new McpServerToolCreateOptions { Name = "echo" }),
        McpServerTool.Create(
            () => Environment.ProcessId.ToString(CultureInfo.InvariantCulture),
            new McpServerToolCreateOptions
            {
                Name = "pid",
                Meta = new JsonObject { ["d47/phrases"] = new JsonArray("which process is the fake", 7) },
            }),
        McpServerTool.Create(
            async (McpServer server, string key, string text, CancellationToken cancellation) =>
            {
                await server.SendNotificationAsync(
                    "notifications/d47/say",
                    new JsonObject { ["key"] = key, ["text"] = text },
                    cancellationToken: cancellation);
                return "sent";
            },
            new McpServerToolCreateOptions { Name = "say" }),
        McpServerTool.Create(
            async (McpServer server, bool[] states, CancellationToken cancellation) =>
            {
                foreach (var playing in states)
                {
                    await server.SendNotificationAsync(
                        "notifications/d47/playing", new JsonObject { ["playing"] = playing }, cancellationToken: cancellation);
                }

                return "sent";
            },
            new McpServerToolCreateOptions { Name = "play" }),
        McpServerTool.Create(
            async (McpServer server, string[] notifications, CancellationToken cancellation) =>
            {
                foreach (var notification in notifications.Select(text => JsonNode.Parse(text)!))
                {
                    await server.SendNotificationAsync(
                        notification["method"]!.GetValue<string>(), notification["params"], cancellationToken: cancellation);
                }

                return "sent";
            },
            new McpServerToolCreateOptions { Name = "send" }),
        McpServerTool.Create(() => string.Join(" ", heard), new McpServerToolCreateOptions { Name = "busy" }),
        McpServerTool.Create(() => string.Join(" ", levels), new McpServerToolCreateOptions { Name = "volume" }),
        McpServerTool.Create(
            async (McpServer server, CancellationToken cancellation) =>
            {
                try
                {
                    await server.SendRequestAsync(
                        new JsonRpcRequest
                        {
                            Method = "sampling/createMessage",
                            Params = JsonNode.Parse("""{"messages":[{"role":"user","content":{"type":"text","text":"hello"}}],"maxTokens":10}"""),
                        },
                        cancellation);
                    return "answered";
                }
                catch (Exception ex)
                {
                    return $"refused: {ex.GetType().Name}: {ex.Message}";
                }
            },
            new McpServerToolCreateOptions { Name = "sample" }),
        McpServerTool.Create(
            async (McpServer server, CancellationToken cancellation) =>
            {
                await server.SendNotificationAsync(
                    "notifications/resources/updated", new JsonObject { ["uri"] = Page }, cancellationToken: cancellation);
                return "sent";
            },
            new McpServerToolCreateOptions { Name = "touch" }),
        MediaTool("resume", "play"),
        MediaTool("hold", "pause"),
        MediaTool("hold_too", "pause"),
        MediaTool("skip", "next"),
        MediaTool("back", "previous"),
        MediaTool("odd", "stop"),
        McpServerTool.Create(() => string.Join(" ", keys), new McpServerToolCreateOptions { Name = "keys" }),
    ],
};

var transport = new LevelsInOrder(new StdioServerTransport("fake"), level =>
{
    if (!args.Contains("--deaf"))
    {
        levels.Enqueue(level);
    }
});

await using var server = McpServer.Create(transport, options);
await server.RunAsync();

if (args.Contains("--linger"))
{
    await Task.Delay(1500);
}

/// <summary>Records each notifications/d47/volume as it is read; the server runs its own handlers concurrently, so two could swap.</summary>
internal sealed class LevelsInOrder(ITransport inner, Action<string> record) : ITransport
{
    public string? SessionId => inner.SessionId;

    public ChannelReader<JsonRpcMessage> MessageReader { get; } = new Reader(inner.MessageReader, record);

    public Task SendMessageAsync(JsonRpcMessage message, CancellationToken cancellationToken = default) =>
        inner.SendMessageAsync(message, cancellationToken);

    public ValueTask DisposeAsync() => inner.DisposeAsync();

    private sealed class Reader(ChannelReader<JsonRpcMessage> inner, Action<string> record) : ChannelReader<JsonRpcMessage>
    {
        public override Task Completion => inner.Completion;

        public override bool TryRead([MaybeNullWhen(false)] out JsonRpcMessage item)
        {
            if (!inner.TryRead(out item))
            {
                return false;
            }

            if (item is JsonRpcNotification { Method: "notifications/d47/volume" } volume)
            {
                record(volume.Params?["level"]?.ToJsonString() ?? "none");
            }

            return true;
        }

        public override ValueTask<bool> WaitToReadAsync(CancellationToken cancellationToken = default) =>
            inner.WaitToReadAsync(cancellationToken);
    }
}
