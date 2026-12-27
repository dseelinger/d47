using System.Diagnostics.CodeAnalysis;
using System.Threading.Channels;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace D47.Modules;

/// <summary>
/// A transport that gives one notification method to <paramref name="handler"/> in the order received, and everything
/// else to the client. <see cref="McpClient"/> runs its own handlers concurrently, so two quick notifications can
/// swap. <paramref name="handler"/> must not block.
/// </summary>
internal sealed class InOrderTransport(IClientTransport inner, string method, Action<JsonRpcNotification> handler) : IClientTransport
{
    public string Name => inner.Name;

    public async Task<ITransport> ConnectAsync(CancellationToken cancellationToken = default) =>
        new Session(await inner.ConnectAsync(cancellationToken).ConfigureAwait(false), method, handler);

    private sealed class Session(ITransport inner, string method, Action<JsonRpcNotification> handler) : ITransport
    {
        public string? SessionId => inner.SessionId;

        public ChannelReader<JsonRpcMessage> MessageReader { get; } = new Reader(inner.MessageReader, method, handler);

        public Task SendMessageAsync(JsonRpcMessage message, CancellationToken cancellationToken = default) =>
            inner.SendMessageAsync(message, cancellationToken);

        public ValueTask DisposeAsync() => inner.DisposeAsync();
    }

    private sealed class Reader(ChannelReader<JsonRpcMessage> inner, string method, Action<JsonRpcNotification> handler)
        : ChannelReader<JsonRpcMessage>
    {
        public override Task Completion => inner.Completion;

        public override bool TryRead([MaybeNullWhen(false)] out JsonRpcMessage item)
        {
            while (inner.TryRead(out item))
            {
                if (item is not JsonRpcNotification notification || notification.Method != method)
                {
                    return true;
                }

                handler(notification);
            }

            return false;
        }

        public override ValueTask<bool> WaitToReadAsync(CancellationToken cancellationToken = default) =>
            inner.WaitToReadAsync(cancellationToken);
    }
}
