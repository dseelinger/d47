using System.Net;
using D47.Core.Audio;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Tts.Tests;

/// <summary><c>StreamAsync</c> on Cartesia against a handler standing in for the service.</summary>
public class CartesiaStreamsTheSameRequestTests
{
    private static readonly byte[] Body = [.. Enumerable.Range(0, 2001).Select(i => (byte)(i * 37))];

    [Fact]
    public async Task TheRequestIsTheSameAsAWholeRequest()
    {
        var handler = new Answering(HttpStatusCode.OK, Body);
        using var provider = Provider(handler);
        var token = TestContext.Current.CancellationToken;

        await provider.SynthesizeAsync("Docking granted.", new VoiceSelection("voice-1"), token);
        var clip = await provider.StreamAsync("Docking granted.", new VoiceSelection("voice-1"), token);
        await clip.Whole;

        Assert.Equal(handler.Uris[0], handler.Uris[1]);
        Assert.Equal(handler.Bodies[0], handler.Bodies[1]);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task ARefusalRaisesTheSameExceptionAsAWholeRequest(HttpStatusCode status)
    {
        const string Said = """{"error":{"message":"Something was refused.","param":"voice"}}""";
        using var provider = Provider(new Answering(status, System.Text.Encoding.UTF8.GetBytes(Said)));
        var token = TestContext.Current.CancellationToken;

        var whole = await Assert.ThrowsAsync<TtsException>(
            () => provider.SynthesizeAsync("Docking granted.", new VoiceSelection("voice-1"), token));
        var streamed = await Assert.ThrowsAsync<TtsException>(
            () => provider.StreamAsync("Docking granted.", new VoiceSelection("voice-1"), token));

        Assert.Equal(whole.Message, streamed.Message);
        Assert.Equal(whole.Fault, streamed.Fault);
    }

    [Fact]
    public async Task ABodyInOddChunksUpsamplesToTheSameBytesAsTheWholeBody()
    {
        using var provider = Provider(new Answering(HttpStatusCode.OK, Body, chunks: [1, 3, 7, 2, 513, 5, 1]));

        var clip = await provider.StreamAsync(
            "Docking granted.", new VoiceSelection("voice-1"), TestContext.Current.CancellationToken);

        Assert.Equal(PcmUpsample.Double(Body), (await clip.Whole).Pcm.ToArray());
    }

    [Fact]
    public async Task ABodyThatFailsPartWayFailsTheClip()
    {
        using var provider = Provider(new Answering(HttpStatusCode.OK, Body, chunks: [400], failAfter: 1));

        var clip = await provider.StreamAsync(
            "Docking granted.", new VoiceSelection("voice-1"), TestContext.Current.CancellationToken);

        var failed = await Assert.ThrowsAsync<TtsException>(() => clip.Whole);
        Assert.Equal(TtsFault.Unreachable, failed.Fault);
    }

    [Fact]
    public async Task AnEmptyBodyFailsTheClip()
    {
        using var provider = Provider(new Answering(HttpStatusCode.OK, []));

        var clip = await provider.StreamAsync(
            "Docking granted.", new VoiceSelection("voice-1"), TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<TtsException>(() => clip.Whole);
    }

    private static CartesiaTtsProvider Provider(HttpMessageHandler handler) =>
        new(() => "sk_test", NullLogger<CartesiaTtsProvider>.Instance, handler);

    /// <summary>Answers every request with one status and body, sent in the chunk sizes given.</summary>
    private sealed class Answering(HttpStatusCode status, byte[] body, int[]? chunks = null, int? failAfter = null)
        : HttpMessageHandler
    {
        public List<string> Uris { get; } = [];

        public List<string> Bodies { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Uris.Add(request.RequestUri!.ToString());
            Bodies.Add(await request.Content!.ReadAsStringAsync(cancellationToken));

            return new HttpResponseMessage(status)
            {
                Content = new StreamContent(new ChunkedStream(body, chunks ?? [Math.Max(body.Length, 1)], failAfter)),
            };
        }
    }
}
