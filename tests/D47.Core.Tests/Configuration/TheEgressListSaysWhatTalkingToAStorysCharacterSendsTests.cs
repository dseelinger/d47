using D47.Core.Audio;
using D47.Core.Configuration;
using D47.Core.Stories;
using D47.Core.Tests.Stories;
using Xunit;

namespace D47.Core.Tests.Configuration;

/// <summary>The entries say what talking to a stock story's character sends, and quote none of a story.</summary>
public class TheEgressListSaysWhatTalkingToAStorysCharacterSendsTests
{
    private static string What(string? endpoint = null)
    {
        var settings = new D47Settings();

        return EgressDisclosure.Entry(
            EgressDisclosure.LanguageModel,
            settings with { Llm = settings.Llm with { Endpoint = endpoint } },
            llmKeyPresent: true).What;
    }

    [Fact]
    public void AHostedModelIsSaidToReceiveWhatTheCharacterKnows() =>
        Assert.Contains(
            "the lines said and the objectives you completed so far in the chapters they were in, and nothing you have not reached",
            What(),
            StringComparison.Ordinal);

    [Fact]
    public void ALoopbackModelIsSaidToReceiveWhatTheCharacterKnows() =>
        Assert.Contains("what a stock story's character you talk to knows of the story", What("http://localhost:11434"), StringComparison.Ordinal);

    [Theory]
    [InlineData(null)]
    [InlineData("http://localhost:11434")]
    public void NoModelIsSaidToReceiveAHiddenStory(string? endpoint) =>
        Assert.DoesNotContain("hidden story", What(endpoint), StringComparison.OrdinalIgnoreCase);

    [Fact]
    public void AHostedModelIsSaidToReceiveACharacterMetToChooseTheirVoice() =>
        Assert.Contains(
            "Once a character's first line has played, their name and description and the list of voices the ship's voice provider offers",
            What(),
            StringComparison.Ordinal);

    [Fact]
    public void ALoopbackModelIsSaidToReceiveACharacterMet() =>
        Assert.Contains("the name and description of a character you have met and the ship's voice list", What("http://localhost:11434"), StringComparison.Ordinal);

    [Fact]
    public void TheVoiceProviderIsSaidToReceiveAnswersAndNotStoryLines()
    {
        var settings = new D47Settings();
        var what = EgressDisclosure.Entry(
            EgressDisclosure.TextToSpeech,
            settings with
            {
                Speech = settings.Speech with { Provider = TtsProviderCatalog.EdgeId },
                StoryVoices = new Dictionary<string, StoryVoiceChoice> { ["a-story.hand"] = new(TtsProviderCatalog.ElevenLabsId, "v") { Story = "A Story", Character = "Ren" } },
            },
            llmKeyPresent: false).What;

        Assert.Contains(
            "Story characters, for what they answer when you talk to them; their lines in the story are recordings and are not sent: Ren in A Story", what, StringComparison.Ordinal);
        Assert.Contains("A story character you have not chosen a voice for answers you through the ship's provider", what, StringComparison.Ordinal);
        Assert.DoesNotContain("sealed text", what, StringComparison.Ordinal);
    }

    [Trait("Category", "Integration")]
    [Fact]
    public void NoHiddenTextIsQuoted()
    {
        foreach (var what in new[] { What(), What("http://localhost:11434") })
        {
            foreach (var secret in StoryFixtures.Catalog.Secrets)
            {
                foreach (var (_, field) in secret.Texts().Where(text => text.Text.Length > 0))
                {
                    Assert.True(!what.Contains(field, StringComparison.OrdinalIgnoreCase), $"The entry quotes hidden text from {secret.Id}.");
                }
            }
        }
    }
}
