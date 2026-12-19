namespace D47.Core.Conversation;

/// <summary>
/// An <see cref="ILlmProvider"/> that answers a <see cref="LlmRequest.Background"/> request with an
/// <see cref="LlmStreamEvent.Failed.Away"/> failure while <c>stopped</c> is true and the provider is not on this
/// machine, and forwards everything else unchanged.
/// </summary>
public sealed class AwayGate : ILlmProvider
{
    private readonly ILlmProvider _inner;
    private readonly Func<bool> _stopped;

    private AwayGate(ILlmProvider inner, Func<bool> stopped)
    {
        _inner = inner;
        _stopped = stopped;
    }

    public string Id => _inner.Id;

    public bool RunsOnThisMachine => _inner.RunsOnThisMachine;

    public string DefaultModel => _inner.DefaultModel;

    /// <summary>Wraps <paramref name="inner"/>.</summary>
    public static AwayGate Wrap(ILlmProvider inner, Func<bool> stopped)
    {
        ArgumentNullException.ThrowIfNull(inner);
        ArgumentNullException.ThrowIfNull(stopped);

        return new AwayGate(inner, stopped);
    }

    public LlmProviderCapabilities CapabilitiesFor(string model) => _inner.CapabilitiesFor(model);

    public IAsyncEnumerable<LlmStreamEvent> StreamAsync(LlmRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        return request.Background && !_inner.RunsOnThisMachine && _stopped()
            ? Refused()
            : _inner.StreamAsync(request, cancellationToken);
    }

    private static async IAsyncEnumerable<LlmStreamEvent> Refused()
    {
        await Task.CompletedTask.ConfigureAwait(false);

        yield return new LlmStreamEvent.Failed("not sent: the Commander is away", Transient: true) { Away = true };
    }
}
