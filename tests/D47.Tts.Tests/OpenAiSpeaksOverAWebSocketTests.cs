using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text.Json;
using D47.Core.Audio;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Tts.Tests;

[Trait("Category", "Integration")]
public class OpenAiSpeaksOverAWebSocketTests
{
    private const string Line = "Docking granted, Commander.";

    [Fact]
    public async Task AMisreadLineIsReadAgainOnASecondConnection()
    {
        var port = FreePort();
        using var listener = new HttpListener();
        listener.Prefixes.Add($"http://localhost:{port}/");
        listener.Start();

        var serving = ServeAsync(
            listener,
            RealtimeService.Reads("Docking granted."),
            RealtimeService.Reads(Line, [.. Enumerable.Range(0, 96_000).Select(i => (byte)(i * 37))]));

        using var provider = new OpenAiTtsProvider(
            () => "sk-test", NullLogger<OpenAiTtsProvider>.Instance, new ToLoopback(port));

        var clip = await provider.SynthesizeAsync(Line, new VoiceSelection("cedar"), TestContext.Current.CancellationToken);

        Assert.Equal(2.0, clip.Duration.TotalSeconds, 2);

        var asked = await serving;

        Assert.Equal(2, asked.Count);
        Assert.All(asked, request =>
        {
            Assert.Equal("/v1/realtime?model=gpt-realtime-2.1-mini", request.Path);
            Assert.Equal("Bearer sk-test", request.Authorization);
            Assert.Equal(
                ["session.update", "conversation.item.create", "response.create"],
                request.Sent.Select(sent => sent.GetProperty("type").GetString()));
        });
    }

    private static async Task<List<(string? Path, string? Authorization, List<JsonElement> Sent)>> ServeAsync(
        HttpListener listener, params string[][] readings)
    {
        var asked = new List<(string?, string?, List<JsonElement>)>();

        foreach (var events in readings)
        {
            var context = await listener.GetContextAsync();
            var sent = new List<JsonElement>();
            asked.Add((context.Request.RawUrl, context.Request.Headers["Authorization"], sent));

            using var socket = (await context.AcceptWebSocketAsync(subProtocol: null)).WebSocket;

            await RealtimeService.TakeAsync(socket, sent);
            await RealtimeService.SendAsync(socket, events);

            // Until the client lets go, so the last events are not lost with the connection.
            try
            {
                await socket.ReceiveAsync(new byte[16], CancellationToken.None);
            }
            catch (WebSocketException)
            {
            }
        }

        return asked;
    }

    private static int FreePort()
    {
        using var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        return ((IPEndPoint)probe.LocalEndpoint).Port;
    }

    /// <summary>Sends every request to this machine in place of OpenAI.</summary>
    private sealed class ToLoopback(int port) : DelegatingHandler(new SocketsHttpHandler())
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            request.RequestUri = new Uri($"ws://localhost:{port}{request.RequestUri!.PathAndQuery}");
            return base.SendAsync(request, cancellationToken);
        }
    }
}
