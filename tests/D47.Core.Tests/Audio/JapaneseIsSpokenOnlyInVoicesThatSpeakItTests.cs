using D47.Core.Audio;
using Xunit;

namespace D47.Core.Tests.Audio;

public sealed class JapaneseIsSpokenOnlyInVoicesThatSpeakItTests
{
    [Fact]
    public void EveryProviderSpeaksJapanese()
    {
        Assert.True(TtsProviderCatalog.Kokoro.CanSpeak("ja"));
        Assert.True(TtsProviderCatalog.Chatterbox.CanSpeak("ja"));
        Assert.True(TtsProviderCatalog.Edge.CanSpeak("ja"));
        Assert.True(TtsProviderCatalog.ElevenLabs.CanSpeak("ja"));
        Assert.True(TtsProviderCatalog.OpenAi.CanSpeak("ja"));
        Assert.True(TtsProviderCatalog.Cartesia.CanSpeak("ja"));
    }

    [Fact]
    public void EveryProviderSpeaksEnglish()
    {
        Assert.All(TtsProviderCatalog.All.Where(provider => provider.Speaks), provider => Assert.True(provider.CanSpeak(null)));
    }

    [Fact]
    public void EdgeSpeaksJapaneseOnlyInAJapaneseVoice()
    {
        Assert.True(TtsProviderCatalog.Edge.SpeaksIn("ja", "ja-JP-KeitaNeural"));
        Assert.False(TtsProviderCatalog.Edge.SpeaksIn("ja", "en-US-AriaNeural"));
    }

    [Fact]
    public void KokoroSpeaksJapaneseOnlyInAJapaneseVoice()
    {
        Assert.True(TtsProviderCatalog.Kokoro.SpeaksIn("ja", "jf_alpha"));
        Assert.True(TtsProviderCatalog.Kokoro.SpeaksIn("ja", "jm_kumo"));
        Assert.False(TtsProviderCatalog.Kokoro.SpeaksIn("ja", "af_river"));
        Assert.False(TtsProviderCatalog.Kokoro.SpeaksIn(null, "jf_alpha"));
        Assert.False(TtsProviderCatalog.Kokoro.CanSpeak("fr"));
    }

    [Fact]
    public void EveryChatterboxVoiceSpeaksJapanese()
    {
        Assert.False(TtsProviderCatalog.Chatterbox.LanguageFollowsVoice);
        Assert.True(TtsProviderCatalog.Chatterbox.SpeaksIn("ja", "marlow"));
        Assert.True(TtsProviderCatalog.Chatterbox.SpeaksIn("ja", OwnVoice.VoiceId));
        Assert.True(TtsProviderCatalog.Chatterbox.SpeaksIn("ja", "my-0123abcd"));
        Assert.True(TtsProviderCatalog.Chatterbox.SpeaksIn(null, "marlow"));
        Assert.False(TtsProviderCatalog.Chatterbox.CanSpeak("fr"));
    }
}
