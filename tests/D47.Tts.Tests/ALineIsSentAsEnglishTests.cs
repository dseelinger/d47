using System.Net;
using System.Text.Json;
using D47.Core.Audio;
using D47.Tts;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Tts.Tests;

/// <summary>Every provider that takes a language is told English.</summary>
public class ALineIsSentAsEnglishTests
{
    private static readonly DateTimeOffset Noon = new(2026, 10, 26, 12, 0, 0, TimeSpan.Zero);

    private static async Task<JsonElement> ElevenLabsBodyAsync(string text)
    {
        var capture = new Capture();

        using var http = new HttpClient(capture);
        using var provider = new ElevenLabsTtsProvider(
            () => "sk_test", NullLogger<ElevenLabsTtsProvider>.Instance, http, model: () => null);

        await provider.SynthesizeAsync(
            text,
            new VoiceSelection("voice-1"),
            TestContext.Current.CancellationToken);

        return JsonDocument.Parse(capture.Body!).RootElement.Clone();
    }

    private static async Task<JsonElement> CartesiaBodyAsync()
    {
        var capture = new Capture();

        using var provider = new CartesiaTtsProvider(
            () => "sk-test", NullLogger<CartesiaTtsProvider>.Instance, capture);

        await provider.SynthesizeAsync(
            "Docking granted.",
            new VoiceSelection("a0e99841-438c-4a64-b679-ae501e7d6091"),
            TestContext.Current.CancellationToken);

        return JsonDocument.Parse(capture.Body!).RootElement.Clone();
    }

    [Fact]
    public async Task ElevenLabsIsToldEnglishAndGivenTheNumeralsSpelledOut()
    {
        var sent = await ElevenLabsBodyAsync("Bay 3 by 12.");

        Assert.Equal("en", sent.GetProperty("language_code").GetString());
        Assert.DoesNotContain("3", sent.GetProperty("text").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task CartesiaIsToldEnglish()
    {
        Assert.Equal("en", (await CartesiaBodyAsync()).GetProperty("language").GetString());
    }

    [Theory]
    [InlineData("en-GB-SoniaNeural")]
    [InlineData("ja-JP-NanamiNeural")]
    public void EdgeTagsEveryLineAsEnglish(string voice)
    {
        var ssml = EdgeProtocol.SsmlRequest("Docking granted.", voice, 1.0, "req", Noon);

        Assert.Contains("xml:lang='en-US'", ssml, StringComparison.Ordinal);
    }

    private sealed class Capture : HttpMessageHandler
    {
        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            if (request.Content is { } content)
            {
                Body = await content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(new byte[24_000 * 2]),
            };
        }
    }
}
