using System.Diagnostics.CodeAnalysis;
using System.Threading.Channels;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace D47.Modules;

/// <summary>
/// A transport that gives the notifications named in <paramref name="handlers"/> to their handlers in the order received,
/// and everything else to the client. <see cref="McpClient"/> runs its own handlers concurrently, so two quick
/// notifications can swap. A handler must not block.
/// </summary>
internal sealed class InOrderTransport(
    IClientTransport inner, IReadOnlyDictionary<string, Action<JsonRpcNotification>> handlers) : IClientTransport
{
    public string Name => inner.Name;

    public async Task<ITransport> ConnectAsync(CancellationToken cancellationToken = default) =>
        new Session(await inner.ConnectAsync(cancellationToken).ConfigureAwait(false), handlers);

    private sealed class Session(ITransport inner, IReadOnlyDictionary<string, Action<JsonRpcNotification>> handlers) : ITransport
    {
        public string? SessionId => inner.SessionId;

        public ChannelReader<JsonRpcMessage> MessageReader { get; } = new Reader(inner.MessageReader, handlers);

        public Task SendMessageAsync(JsonRpcMessage message, CancellationToken cancellationToken = default) =>
            inner.SendMessageAsync(message, cancellationToken);

        public ValueTask DisposeAsync() => inner.DisposeAsync();
    }

    private sealed class Reader(
        ChannelReader<JsonRpcMessage> inner, IReadOnlyDictionary<string, Action<JsonRpcNotification>> handlers)
        : ChannelReader<JsonRpcMessage>
    {
        public override Task Completion => inner.Completion;

        public override bool TryRead([MaybeNullWhen(false)] out JsonRpcMessage item)
        {
            while (inner.TryRead(out item))
            {
                if (item is not JsonRpcNotification notification || !handlers.TryGetValue(notification.Method, out var handler))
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
