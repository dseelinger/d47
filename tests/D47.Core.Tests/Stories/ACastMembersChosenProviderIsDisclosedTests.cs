using D47.Core.Audio;
using D47.Core.Configuration;
using Xunit;

namespace D47.Core.Tests.Stories;

/// <summary>A voice chosen for a cast member on a hosted provider names the character and the story in the provider's disclosure (#1072, #1084).</summary>
public sealed class ACastMembersChosenProviderIsDisclosedTests
{
    private static EgressEntry Speech(params (string Provider, string Voice)[] chosen) =>
        EgressDisclosure.Entry(
            EgressDisclosure.TextToSpeech,
            D47Settings.Defaults with
            {
                StoryVoices = chosen.ToDictionary(
                    _ => "ride-along.juno",
                    choice => new StoryVoiceChoice(choice.Provider, choice.Voice) { Story = "Ride Along", Character = "Juno" },
                    StringComparer.Ordinal),
            },
            llmKeyPresent: false);

    [Fact]
    public void AVoiceChosenOnEdgeIsNamedWithItsCharacterAndStory()
    {
        Assert.Contains("Juno in Ride Along → Edge Neural", Speech((TtsProviderCatalog.EdgeId, "en-GB-RyanNeural")).What, StringComparison.Ordinal);
    }

    [Fact]
    public void AVoiceChosenOnALocalProviderIsNotNamed()
    {
        Assert.DoesNotContain("Juno", Speech((TtsProviderCatalog.KokoroId, "af_river")).What, StringComparison.Ordinal);
    }
}
