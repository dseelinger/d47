using System.IO.Pipelines;
using System.Net;
using System.Net.Http.Headers;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace D47.Tts.Tests;

/// <summary>
/// Stands in for OpenAI's Realtime API, in memory. Connection <c>n</c> is answered with the events of reading
/// <c>n</c>, and any connection past the last with the last reading.
/// </summary>
internal sealed class RealtimeService(params string[][] readings) : HttpMessageHandler
{
    private readonly List<Connection> _connections = [];

    public sealed class Connection(Uri uri, string? authorization)
    {
        public Uri Uri { get; } = uri;

        public string? Authorization { get; } = authorization;

        /// <summary>What the client sent, in order.</summary>
        public List<JsonElement> Sent { get; } = [];

        public JsonElement Session => Sent[0].GetProperty("session");

        public string? Line => Sent[1].GetProperty("item").GetProperty("content")[0].GetProperty("text").GetString();
    }

    public IReadOnlyList<Connection> Connections
    {
        get
        {
            lock (_connections)
            {
                return [.. _connections];
            }
        }
    }

    /// <summary>Whether the events are sent on connecting and the connection then closed, as a refused key is answered.</summary>
    public bool AnswersAtOnce { get; init; }

    /// <summary>Awaited by each connection before it is answered.</summary>
    public Func<Task>? BeforeAnswering { get; init; }

    /// <summary>The events of a completed reading, the audio in two parts that split a sample.</summary>
    public static string[] Reads(string transcript, byte[] pcm)
    {
        var split = Math.Min(pcm.Length, 3);

        return
        [
            """{"type":"session.created","session":{}}""",
            Delta(pcm[..split]),
            Delta(pcm[split..]),
            JsonSerializer.Serialize(new { type = "response.output_audio_transcript.done", transcript }),
            """{"type":"response.done","response":{"status":"completed"}}""",
        ];
    }

    /// <summary>A completed reading with a second of silence.</summary>
    public static string[] Reads(string transcript) => Reads(transcript, new byte[24_000 * 2]);

    public static string[] Refuses(string message, string? code = null, string? param = null) =>
        [JsonSerializer.Serialize(new { type = "error", error = new { type = "invalid_request_error", code, message, param } })];

    private static string Delta(byte[] pcm) =>
        JsonSerializer.Serialize(new { type = "response.output_audio.delta", delta = Convert.ToBase64String(pcm) });

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var connection = new Connection(request.RequestUri!, request.Headers.Authorization?.ToString());
        string[] events;

        lock (_connections)
        {
            events = readings[Math.Min(_connections.Count, readings.Length - 1)];
            _connections.Add(connection);
        }

        var toClient = new Pipe();
        var toService = new Pipe();

        _ = AnswerAsync(
            connection, new Duplex(toService.Reader.AsStream(), toClient.Writer.AsStream()), events);

        return Task.FromResult(Accepted(request, new Duplex(toClient.Reader.AsStream(), toService.Writer.AsStream())));
    }

    private async Task AnswerAsync(Connection connection, Stream stream, string[] events)
    {
        using var socket = WebSocket.CreateFromStream(stream, new WebSocketCreationOptions { IsServer = true });

        if (!AnswersAtOnce)
        {
            await TakeAsync(socket, connection.Sent);
        }

        if (BeforeAnswering is { } before)
        {
            await before();
        }

        await SendAsync(socket, events);

        if (AnswersAtOnce)
        {
            await socket.CloseOutputAsync(WebSocketCloseStatus.PolicyViolation, null, CancellationToken.None);
        }
    }

    /// <summary>Receives until the client has asked for a response.</summary>
    public static async Task TakeAsync(WebSocket socket, List<JsonElement> sent)
    {
        var buffer = new byte[64 * 1024];

        do
        {
            var length = 0;
            ValueWebSocketReceiveResult received;

            do
            {
                received = await socket.ReceiveAsync(buffer.AsMemory(length), CancellationToken.None);
                length += received.Count;
            }
            while (!received.EndOfMessage);

            sent.Add(JsonDocument.Parse(buffer.AsMemory(0, length)).RootElement.Clone());
        }
        while (sent[^1].GetProperty("type").GetString() != "response.create");
    }

    public static async Task SendAsync(WebSocket socket, IEnumerable<string> events)
    {
        foreach (var sent in events)
        {
            await socket.SendAsync(Encoding.UTF8.GetBytes(sent), WebSocketMessageType.Text, true, CancellationToken.None);
        }
    }

    private static HttpResponseMessage Accepted(HttpRequestMessage request, Stream stream)
    {
        var key = request.Headers.GetValues("Sec-WebSocket-Key").Single();
        var response = new HttpResponseMessage(HttpStatusCode.SwitchingProtocols) { Content = new DuplexContent(stream) };

        response.Headers.Connection.Add("Upgrade");
        response.Headers.Upgrade.Add(new ProductHeaderValue("websocket"));
        response.Headers.Add(
            "Sec-WebSocket-Accept",
            Convert.ToBase64String(SHA1.HashData(Encoding.ASCII.GetBytes(key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11"))));

        return response;
    }

    private sealed class DuplexContent(Stream stream) : HttpContent
    {
        protected override Stream CreateContentReadStream(CancellationToken cancellationToken) => stream;

        protected override Task<Stream> CreateContentReadStreamAsync() => Task.FromResult(stream);

        protected override Task SerializeToStreamAsync(Stream target, TransportContext? context) =>
            throw new NotSupportedException();

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }

    /// <summary>One end of a pair of pipes.</summary>
    private sealed class Duplex(Stream incoming, Stream outgoing) : Stream
    {
        public override bool CanRead => true;

        public override bool CanWrite => true;

        public override bool CanSeek => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override int Read(byte[] buffer, int offset, int count) => incoming.Read(buffer, offset, count);

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            incoming.ReadAsync(buffer, cancellationToken);

        public override void Write(byte[] buffer, int offset, int count) => outgoing.Write(buffer, offset, count);

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) =>
            outgoing.WriteAsync(buffer, cancellationToken);

        public override void Flush() => outgoing.Flush();

        public override Task FlushAsync(CancellationToken cancellationToken) => outgoing.FlushAsync(cancellationToken);

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                incoming.Dispose();
                outgoing.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
