using D47.Core.Audio;
using D47.Core.Storage;
using D47.Core.Configuration;
using D47.Core.Stories;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using static D47.Core.Tests.Stories.StoryFixtures;

namespace D47.Core.Tests.Stories;

/// <summary>
/// A voice the Commander chose for a cast member, keyed by story and character, is the one they speak in, with the member's
/// own voice on the ship's provider behind it; with no key their own voice speaks (#737).
/// </summary>
public sealed class TheCommandersCastVoiceIsTheOneSpokenTests
{
    private const string Ren = $"{Id}.dock-hand";

    private static readonly ShipSpeech Ship = new(
        TtsProviderCatalog.KokoroId,
        new Dictionary<string, StoryVoiceChoice> { [Ren] = new StoryVoiceChoice(TtsProviderCatalog.KokoroId, "bm_george") });

    private static readonly PinnedVoice Own = new(TtsProviderCatalog.KokoroId, "bm_george");

    private static Dictionary<string, StoryVoiceChoice> Chose(string key, string provider, string voice) =>
        new(StringComparer.Ordinal) { [key] = new StoryVoiceChoice(provider, voice) { Story = Card.Title, Character = "Ren" } };

    [Fact]
    public void AChosenElevenLabsVoiceSpeaksWithTheMembersOwnVoiceBehindIt()
    {
        var voice = StoryVoices.Voice(
            StorySpeakerShown.Of(Id, Written.Member(DockHand)!), null, Chose(Ren, TtsProviderCatalog.ElevenLabsId, "JBFqnCBsd6RMkjVDRZzb"), Ship);

        Assert.Equal(new PinnedVoice(TtsProviderCatalog.ElevenLabsId, "JBFqnCBsd6RMkjVDRZzb") { Key = Ren, Fallback = Own }, voice);
    }

    [Fact]
    public void WithNoKeyTheMembersOwnVoiceSpeaks()
    {
        var voice = StoryVoices.Voice(StorySpeakerShown.Of(Id, Written.Member(DockHand)!), null, new Dictionary<string, StoryVoiceChoice>(), Ship);

        Assert.Equal(Own, voice);
    }

    [Fact]
    public void TheChoiceSurvivesARestart()
    {
        var install = new MemoryInstall();

        new SettingsStore(install.Paths, install.Files, NullLogger<SettingsStore>.Instance).Save(D47Settings.Defaults with
        {
            StoryVoices = Chose(Ren, TtsProviderCatalog.ElevenLabsId, "JBFqnCBsd6RMkjVDRZzb"),
        });

        var loaded = new SettingsStore(install.Paths, install.Files, NullLogger<SettingsStore>.Instance).Load();

        Assert.Equal(new StoryVoiceChoice(TtsProviderCatalog.ElevenLabsId, "JBFqnCBsd6RMkjVDRZzb") { Story = Card.Title, Character = "Ren" }, loaded.StoryVoices[Ren]);
    }

    [Fact]
    public void TheDirectorSpeaksTheChoiceAndUseTheDefaultBringsTheMembersOwnVoiceBack()
    {
        using var fixtures = new StoryFixtures();
        fixtures.Director.Ship = () => Ship;

        IReadOnlyDictionary<string, StoryVoiceChoice> choices = Chose(Ren, TtsProviderCatalog.ElevenLabsId, "JBFqnCBsd6RMkjVDRZzb");
        fixtures.Director.Choices = () => choices;

        Assert.Equal(TtsProviderCatalog.ElevenLabsId, fixtures.Director.CastMember(Ren)!.Speaks.ProviderId);

        choices = new Dictionary<string, StoryVoiceChoice>();

        Assert.Equal(Own, fixtures.Director.CastMember(Ren)!.Speaks);
    }
}
