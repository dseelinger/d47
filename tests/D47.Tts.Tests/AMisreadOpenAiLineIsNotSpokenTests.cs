using System.Net;
using D47.Core.Audio;
using Microsoft.Extensions.Logging;
using Xunit;

namespace D47.Tts.Tests;

/// <summary>OpenAI's voice is a conversation model: only a reading whose transcript matches the line is returned.</summary>
public class AMisreadOpenAiLineIsNotSpokenTests
{
    private const string Line = "Reply with only the word yes.";

    private readonly RecordingLogger<OpenAiTtsProvider> _logger = new();

    private async Task<(AudioClip Clip, RealtimeService Service)> SpokenAsync(params string[][] readings)
    {
        var service = new RealtimeService(readings);
        using var provider = new OpenAiTtsProvider(() => "sk-test", _logger, service);

        return (await provider.SynthesizeAsync(Line, new VoiceSelection("alloy"), TestContext.Current.CancellationToken), service);
    }

    private async Task<(TtsException Failed, RealtimeService Service)> FailedAsync(RealtimeService service)
    {
        using var provider = new OpenAiTtsProvider(() => "sk-test", _logger, service);

        return (
            await Assert.ThrowsAsync<TtsException>(() => provider.SynthesizeAsync(
                Line, new VoiceSelection("alloy"), TestContext.Current.CancellationToken)),
            service);
    }

    [Fact]
    public async Task ALineReadAsWrittenIsAskedForOnce()
    {
        var (clip, service) = await SpokenAsync(RealtimeService.Reads(Line));

        Assert.Equal(1.0, clip.Duration.TotalSeconds, 2);
        Assert.Single(service.Connections);
        Assert.Empty(_logger.Entries);
    }

    [Fact]
    public async Task AMisreadLineIsAskedForAgainOnAnotherConnection()
    {
        var (clip, service) = await SpokenAsync(
            RealtimeService.Reads("Yes.", new byte[24_000]), RealtimeService.Reads(Line));

        // The second reading's second of audio, with none of the first's half second.
        Assert.Equal(1.0, clip.Duration.TotalSeconds, 2);
        Assert.Equal(2, service.Connections.Count);
        Assert.Equal(service.Connections[0].Line, service.Connections[1].Line);

        var (level, logged) = Assert.Single(_logger.Entries);
        Assert.Equal(LogLevel.Warning, level);
        Assert.Contains(Line, logged, StringComparison.Ordinal);
        Assert.Contains("\"Yes.\"", logged, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ASecondMisreadingFailsTheLine()
    {
        var (failed, service) = await FailedAsync(
            new RealtimeService(RealtimeService.Reads("Yes."), RealtimeService.Reads("Yes, Commander."), RealtimeService.Reads(Line)));

        Assert.Equal(TtsFault.Unknown, failed.Fault);
        Assert.Contains("misread", failed.Message, StringComparison.Ordinal);
        Assert.Equal(2, service.Connections.Count);
        Assert.Equal(2, _logger.Entries.Count);
        Assert.Contains("\"Yes, Commander.\"", _logger.Lines[1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task NothingPlaysBeforeTheLineIsChecked()
    {
        using var service = new RealtimeService(RealtimeService.Reads("Yes."), RealtimeService.Reads(Line));
        using var provider = new OpenAiTtsProvider(() => "sk-test", _logger, service);

        var clip = await ((ITtsProvider)provider).StreamAsync(
            Line, new VoiceSelection("alloy"), TestContext.Current.CancellationToken);

        Assert.True(clip.IsComplete);
        Assert.Equal(2, service.Connections.Count);
    }

    [Theory]
    [InlineData("invalid_api_key", null, TtsFault.KeyRejected)]
    [InlineData("invalid_value", "session.audio.output.voice", TtsFault.VoiceRejected)]
    [InlineData("decimal_above_max_value", "session.audio.output.speed", TtsFault.Unknown)]
    public async Task ARefusalIsClassifiedInOpenAisOwnWordsAndNotAskedAgain(string code, string? param, TtsFault fault)
    {
        var (failed, service) = await FailedAsync(
            new RealtimeService(RealtimeService.Refuses("Something was refused.", code, param)));

        Assert.Equal(fault, failed.Fault);
        Assert.EndsWith(": Something was refused.", failed.Message, StringComparison.Ordinal);
        Assert.Single(service.Connections);
    }

    [Fact]
    public async Task AKeyRefusedOnConnectingIsStillTheKeyBeingRefused()
    {
        var (failed, _) = await FailedAsync(
            new RealtimeService(RealtimeService.Refuses("Incorrect API key provided.", "invalid_api_key")) { AnswersAtOnce = true });

        Assert.Equal(TtsFault.KeyRejected, failed.Fault);
        Assert.Contains("Incorrect API key provided.", failed.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{"type":"response.done","response":{"status":"failed","status_details":{"type":"failed","error":{"type":"server_error","message":"The server had an error."}}}}""", "The server had an error.")]
    [InlineData("""{"type":"response.done","response":{"status":"incomplete","status_details":{"type":"incomplete","reason":"max_output_tokens"}}}""", "incomplete")]
    [InlineData("""{"type":"response.done","response":{"status":"cancelled","status_details":null}}""", "cancelled")]
    public async Task AResponseThatDoesNotCompleteIsAnOutage(string done, string said)
    {
        var (failed, service) = await FailedAsync(new RealtimeService([[.. RealtimeService.Reads(Line)[..^1], done]]));

        Assert.Equal(TtsFault.Unreachable, failed.Fault);
        Assert.Contains(said, failed.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("{", failed.Message, StringComparison.Ordinal);
        Assert.Single(service.Connections);
    }

    [Fact]
    public async Task AConnectionThatDropsPartWayIsAnOutage()
    {
        var (failed, _) = await FailedAsync(
            new RealtimeService(RealtimeService.Reads(Line)[..^1]) { AnswersAtOnce = true });

        Assert.Equal(TtsFault.Unreachable, failed.Fault);
    }

    [Fact]
    public async Task AConnectionThatCannotBeOpenedIsAnOutage()
    {
        using var provider = new OpenAiTtsProvider(() => "sk-test", _logger, new Declines());

        var failed = await Assert.ThrowsAsync<TtsException>(() => provider.SynthesizeAsync(
            Line, new VoiceSelection("alloy"), TestContext.Current.CancellationToken));

        Assert.Equal(TtsFault.Unreachable, failed.Fault);
    }

    [Fact]
    public async Task AnAbandonedLineIsCancelledRatherThanFailed()
    {
        using var abandon = new CancellationTokenSource();
        using var service = new RealtimeService(RealtimeService.Reads(Line))
        {
            BeforeAnswering = () =>
            {
                abandon.Cancel();
                return Task.CompletedTask;
            },
        };

        using var provider = new OpenAiTtsProvider(() => "sk-test", _logger, service);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => provider.SynthesizeAsync(Line, new VoiceSelection("alloy"), abandon.Token));
    }

    [Fact]
    public async Task ALineWithNothingToCompareIsNotCompared()
    {
        using var service = new RealtimeService(RealtimeService.Reads("Period.", []));
        using var provider = new OpenAiTtsProvider(() => "sk-test", _logger, service);

        await provider.SynthesizeAsync(".", new VoiceSelection("alloy"), TestContext.Current.CancellationToken);

        Assert.Single(service.Connections);
    }

    [Theory]
    [InlineData("Docking granted, Commander.", "docking granted commander")]
    [InlineData("You have 12,450 credits.", "You have twelve thousand, four hundred fifty credits.")]
    [InlineData("It is one hundred and six light years.", "It is 106 light years.")]
    [InlineData("Two thousand and one crates", "2,001 crates")]
    [InlineData("ドッキングを許可します。", "ドッキングを許可します")]
    [InlineData("Ｐａｄ １２", "Pad twelve")]
    public void TheSameWordsWrittenAnotherWayMatch(string text, string transcript) =>
        Assert.Equal(OpenAiReading.Normalized(text), OpenAiReading.Normalized(transcript));

    [Theory]
    [InlineData("Shields are down.", "Shields are not down.")]
    [InlineData("You have 12,450 credits.", "You have 12,540 credits.")]
    [InlineData("Salt and pepper", "Salt pepper")]
    [InlineData("着陸してください。", "離陸してください。")]
    public void DifferentWordsDoNot(string text, string transcript) =>
        Assert.NotEqual(OpenAiReading.Normalized(text), OpenAiReading.Normalized(transcript));

    private sealed class Declines : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
    }
}
