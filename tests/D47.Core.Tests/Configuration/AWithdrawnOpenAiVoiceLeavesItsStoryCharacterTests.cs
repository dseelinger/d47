using D47.Core.Audio;
using D47.Core.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.Core.Tests.Configuration;

public class AWithdrawnOpenAiVoiceLeavesItsStoryCharacterTests
{
    private const string Saved = """
        {
          "schemaVersion": 1,
          "storyVoices": {
            "a-story.first": { "provider": "openai", "voice": "onyx", "story": "A Story", "character": "First" },
            "a-story.second": { "provider": "openai", "voice": "cedar" },
            "a-story.third": { "provider": "kokoro", "voice": "nova" }
          },
          "storyVoicePairings": {
            "openai": {
              "a-story.fourth": { "provider": "openai", "voice": "Fable" },
              "a-story.fifth": { "provider": "openai", "voice": "ash" }
            },
            "edge": {
              "a-story.fourth": { "provider": "edge", "voice": "en-GB-RyanNeural" }
            }
          }
        }
        """;

    private static D47Settings Loaded(string saved)
    {
        var install = new MemoryInstall();
        install.Files.WriteText(install.Paths.SettingsFile, saved);

        return new SettingsStore(install.Paths, install.Files, NullLogger<SettingsStore>.Instance).Load();
    }

    [Fact]
    public void OnlyTheEntriesNamingAWithdrawnVoiceAreRemoved()
    {
        var settings = Loaded(Saved);

        Assert.Equal(["a-story.second", "a-story.third"], settings.StoryVoices.Keys.Order());
        Assert.Equal(["a-story.fifth"], settings.StoryVoicePairings["openai"].Keys);
        Assert.Equal("en-GB-RyanNeural", settings.StoryVoicePairings["edge"]["a-story.fourth"].Voice);
    }

    [Fact]
    public void AWithdrawnVoiceIsNotOffered() =>
        Assert.Empty(TtsProviderCatalog.OpenAiVoiceIds.Intersect(TtsProviderCatalog.WithdrawnOpenAiVoiceIds));
}
