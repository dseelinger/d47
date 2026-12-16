using D47.Core.Audio;
using D47.Core.Persona;
using D47.Tts;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Tts.Tests;

public class ACoreCanBeCastTests
{
    private const string Reads =
        "You are a text-to-speech engine. You are given one script line at a time and you read it aloud exactly as "
        + "written, word for word, in its own language, adding nothing and leaving nothing out.";

    private const string Performs =
        Reads + "\n\nHow the voice should sound, which changes the delivery only and never the words: ";

    private static async Task<string?> InstructionsAsync(Func<string?>? direction)
    {
        using var service = new RealtimeService(RealtimeService.Reads("Course laid in."));
        using var provider = new OpenAiTtsProvider(
            () => "sk-not-a-real-key",
            NullLogger<OpenAiTtsProvider>.Instance,
            service,
            direction);

        await provider.SynthesizeAsync("Course laid in.", new VoiceSelection("cedar"), TestContext.Current.CancellationToken);

        return Assert.Single(service.Connections).Session.GetProperty("instructions").GetString();
    }

    [Fact]
    public async Task TheDirectionReachesTheWire()
    {
        Assert.Equal(
            Performs + "Speak as Warden. A steady, unhurried older man.",
            await InstructionsAsync(() => "Speak as Warden. A steady, unhurried older man."));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task NothingToPerformLeavesOnlyTheInstructionToRead(string? nothing)
    {
        Assert.Equal(Reads, await InstructionsAsync(() => nothing));
    }

    [Fact]
    public async Task AProviderBuiltWithoutADirectionIsOnlyToldToRead()
    {
        Assert.Equal(Reads, await InstructionsAsync(direction: null));
    }

    [Fact]
    public async Task TheDirectionIsAskedEveryTimeRatherThanCapturedOnce()
    {
        var core = "Speak as Warden.";

        using var service = new RealtimeService(RealtimeService.Reads("Course laid in."));
        using var provider = new OpenAiTtsProvider(
            () => "sk-not-a-real-key",
            NullLogger<OpenAiTtsProvider>.Instance,
            service,
            () => core);

        await provider.SynthesizeAsync("Course laid in.", new VoiceSelection("cedar"), TestContext.Current.CancellationToken);

        core = "Speak as Archivist.";

        await provider.SynthesizeAsync("Course laid in.", new VoiceSelection("cedar"), TestContext.Current.CancellationToken);

        Assert.Equal(
            [Performs + "Speak as Warden.", Performs + "Speak as Archivist."],
            service.Connections.Select(connection => connection.Session.GetProperty("instructions").GetString()));
    }

    [Fact]
    public void TheDirectionIsTheCataloguesOwnVoiceHint()
    {
        foreach (var persona in PersonaCatalog.All)
        {
            var direction = VoiceDirection.For(persona);

            Assert.NotNull(direction);
            Assert.Contains(persona.Name, direction!, StringComparison.Ordinal);
            Assert.Contains(persona.VoiceHint.Description.Trim(), direction, StringComparison.Ordinal);
            Assert.True(direction.Length <= VoiceDirection.MaximumCharacters);
        }
    }

    [Fact]
    public void WithNoCoreThereIsNothingToPerform()
    {
        Assert.Null(VoiceDirection.For(null));
    }
}
