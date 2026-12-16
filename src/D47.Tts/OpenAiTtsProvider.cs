using System.Net.WebSockets;
using System.Text;
using D47.Core.Audio;
using D47.Core.Capabilities.Builtin;
using D47.Core.Catalog;
using Microsoft.Extensions.Logging;

namespace D47.Tts;

/// <summary>
/// OpenAI's voices, over its Realtime API. The model is a conversation model, so each line is collected whole and
/// returned only when OpenAI's transcript of it matches the text.
/// </summary>
public sealed class OpenAiTtsProvider : ITtsProvider, IDisposable
{
    private const string RealtimeUrl = "wss://api.openai.com/v1/realtime";

    public const string ProviderId = "openai";

    /// <summary>The same secret the language-model provider uses, on purpose (Phase 58).</summary>
    public const string KeySecretName = "openai.apiKey";

    /// <summary>Spoken with where the catalog in use names no realtime model.</summary>
    private const string BuiltInModel = "gpt-realtime-2.1-mini";

    public static string DefaultModel =>
        ModelCatalogSource.Shared.Current.RealtimeSpeechDefaultFor(ProviderId) ?? BuiltInModel;

    /// <summary>The bounds of <c>speed</c>; OpenAI refuses a value outside them.</summary>
    public const double MinimumSpeed = 0.25;

    /// <inheritdoc cref="MinimumSpeed"/>
    public const double MaximumSpeed = 1.5;

    /// <summary>In flight at once.</summary>
    private const int MaxConcurrent = 4;

    /// <summary>How many times a line is asked for before it is given up as misread.</summary>
    private const int MaxReadings = 2;

    /// <summary>How long one reading may take, connection included.</summary>
    private static readonly TimeSpan ReadingBudget = TimeSpan.FromSeconds(60);

    private readonly SemaphoreSlim _inFlight = new(MaxConcurrent, MaxConcurrent);

    /// <summary>Every voice the service offers.</summary>
    private static readonly IReadOnlyList<VoiceInfo> Catalogue =
        [.. TtsProviderCatalog.OpenAiVoiceIds.Select(id => new VoiceInfo(id, char.ToUpperInvariant(id[0]) + id[1..], "multilingual"))];

    private readonly Func<string?> _key;

    /// <summary>How the core aboard should be performed, or null where nothing is being performed.</summary>
    private readonly Func<string?>? _direction;
    private readonly ILogger<OpenAiTtsProvider> _logger;

    /// <summary>What connections are opened through, or null for the socket's own transport.</summary>
    private readonly HttpMessageInvoker? _transport;

    /// <param name="direction">
    /// How the core aboard should be performed, asked at the moment of synthesis (#49).
    /// </param>
    public OpenAiTtsProvider(
        Func<string?> key,
        ILogger<OpenAiTtsProvider> logger,
        HttpMessageHandler? handler = null,
        Func<string?>? direction = null)
    {
        _key = key;
        _logger = logger;
        _direction = direction;
        _transport = handler is null ? null : new HttpMessageInvoker(handler);
    }

    public string Id => ProviderId;

    public string Name => "OpenAI";

    /// <summary>The same ten, key or no key.</summary>
    public Task<VoiceCatalogue> ListVoicesAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(new VoiceCatalogue(Catalogue, VoiceListing.Listed));

    public async Task<AudioClip> SynthesizeAsync(
        string text,
        VoiceSelection voice,
        CancellationToken cancellationToken = default)
    {
        if (_key() is not { Length: > 0 } key)
        {
            throw new TtsException(
                "No OpenAI API key is stored. Add one in Settings.",
                fault: TtsFault.KeyRejected,
                settingKey: SpeechCapability.KeyRowFor(TtsProviderCatalog.Selected(ProviderId)));
        }

        voice = await this.OrFirstListedAsync(voice, cancellationToken).ConfigureAwait(false);

        if (voice.VoiceId is not { Length: > 0 } voiceId)
        {
            throw new TtsException("No OpenAI voice has been chosen. Pick one in Settings.", fault: TtsFault.NoVoice, settingKey: SpeechCapability.VoiceKey);
        }

        var messages = OpenAiReading.Messages(text, voiceId, SpeedFor(voice.Rate), _direction?.Invoke());

        // Queued rather than refused.
        await _inFlight.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            for (var asked = 1; asked <= MaxReadings; asked++)
            {
                var reading = await ReadAsync(key, text, messages, cancellationToken).ConfigureAwait(false);

                if (reading.SaysTheLine)
                {
                    return ClipOf(text, reading);
                }

                _logger.LogWarning(
                    "OpenAI misread a line, attempt {Asked} of {Readings}: the text is \"{Text}\" and it read \"{Transcript}\"",
                    asked,
                    MaxReadings,
                    text,
                    reading.Transcript);
            }

            throw new TtsException($"OpenAI misread \"{Excerpt(text)}\" twice, so it was not spoken.");
        }
        finally
        {
            _inFlight.Release();
        }
    }

    private static AudioClip ClipOf(string text, OpenAiReading reading)
    {
        var pcm = reading.Pcm;

        // A line with no letter or digit in it, such as the key check's, may be read as silence.
        if (pcm.Length == 0 && OpenAiReading.HasWords(text))
        {
            throw new TtsException($"OpenAI returned no audio for \"{Excerpt(text)}\".");
        }

        return new AudioClip(text, PcmUpsample.Double(pcm), AudioFormat.Standard);
    }

    /// <summary>One reading, on a connection of its own.</summary>
    private async Task<OpenAiReading> ReadAsync(
        string key,
        string text,
        IReadOnlyList<string> messages,
        CancellationToken cancellationToken)
    {
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        budget.CancelAfter(ReadingBudget);

        using var socket = new ClientWebSocket();
        var sending = Task.CompletedTask;

        try
        {
            socket.Options.SetRequestHeader("Authorization", $"Bearer {key}");

            await socket
                .ConnectAsync(new Uri($"{RealtimeUrl}?model={Uri.EscapeDataString(DefaultModel)}"), _transport, budget.Token)
                .ConfigureAwait(false);

            // Sent while receiving: a refused key is answered before anything is sent, and the socket may close.
            sending = SendAsync(socket, messages, budget.Token);

            return await ReceiveAsync(socket, text, budget.Token).ConfigureAwait(false);
        }
        catch (TtsException ex)
        {
            _logger.LogWarning("OpenAI did not speak a line ({Fault}): {Because}", ex.Fault, ex.Message);
            throw;
        }
        catch (Exception ex)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var because = budget.IsCancellationRequested
                ? $"it did not answer within {ReadingBudget.TotalSeconds:0} seconds."
                : ex.Message;

            throw new TtsException($"OpenAI could not speak \"{Excerpt(text)}\": {because}", ex, TtsFault.Unreachable);
        }
        finally
        {
            socket.Abort();
            await sending.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    private static async Task SendAsync(
        ClientWebSocket socket, IReadOnlyList<string> messages, CancellationToken cancellationToken)
    {
        foreach (var message in messages)
        {
            await socket
                .SendAsync(Encoding.UTF8.GetBytes(message), WebSocketMessageType.Text, endOfMessage: true, cancellationToken)
                .ConfigureAwait(false);
        }
    }

    private async Task<OpenAiReading> ReceiveAsync(
        ClientWebSocket socket, string text, CancellationToken cancellationToken)
    {
        var reading = new OpenAiReading(text);
        var buffer = new byte[16 * 1024];
        using var message = new MemoryStream();

        while (!reading.Ended)
        {
            message.SetLength(0);
            ValueWebSocketReceiveResult received;

            do
            {
                received = await socket.ReceiveAsync(buffer.AsMemory(), cancellationToken).ConfigureAwait(false);

                if (received.MessageType == WebSocketMessageType.Close)
                {
                    _logger.LogWarning(
                        "OpenAI closed the connection before a line was read: {Status} {Description}",
                        socket.CloseStatus,
                        socket.CloseStatusDescription);

                    throw new TtsException(
                        $"OpenAI could not speak \"{Excerpt(text)}\": the connection closed before the line was read.",
                        fault: TtsFault.Unreachable);
                }

                message.Write(buffer, 0, received.Count);
            }
            while (!received.EndOfMessage);

            reading.Take(message.GetBuffer().AsMemory(0, (int)message.Length));
        }

        return reading;
    }

    /// <summary>d47's normalised rate to this provider's <c>speed</c>.</summary>
    private static double SpeedFor(double rate) => Math.Clamp(rate, MinimumSpeed, MaximumSpeed);

    internal static string Excerpt(string text) =>
        text.Length <= 40 ? text : text[..40] + "…";

    public void Dispose() => _transport?.Dispose();
}
