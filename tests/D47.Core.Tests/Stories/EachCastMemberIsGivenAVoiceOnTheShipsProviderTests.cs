using D47.Core.Audio;
using D47.Core.Configuration;
using D47.Core.Conversation;
using D47.Core.Stories;
using D47.Core.Tests.Conversation;
using Xunit;
using static D47.Core.Tests.Stories.StoryFixtures;
using VoiceGender = D47.Core.Persona.VoiceGender;

namespace D47.Core.Tests.Stories;

/// <summary>
/// Each cast member of a story is given a voice from the ship's provider's list, kept per provider and never shared within
/// the story or with the ship or the Narrator.
/// </summary>
public sealed class EachCastMemberIsGivenAVoiceOnTheShipsProviderTests
{
    private const string Eleven = TtsProviderCatalog.ElevenLabsId;

    private const string Ren = $"{Id}.dock-hand";

    private static readonly IReadOnlyList<VoiceInfo> ElevenVoices =
    [
        new("v-ship", "Ship", "en-GB", "male"),
        new("v-narrator", "Narrator", "en-GB", "female"),
        new("v-adam", "Adam", "en-US", "male"),
        new("v-bella", "Bella", "en-US", "female"),
        new("v-carl", "Carl", "en-GB", "male"),
        new("v-dora", "Dora", "en-GB", "female"),
    ];

    private static readonly WrittenMember OneMember = Written.Member(DockHand)!;

    private static readonly IReadOnlyList<WrittenMember> ThreeMembers =
    [
        OneMember,
        new() { Id = "medic", Name = "Ama", Role = "the medic", Who = "A ship's medic, calm." },
        new() { Id = "pilot", Name = "Jo", Role = "a wing pilot", Who = "A wing pilot, quick." },
    ];

    private static Task<IReadOnlyDictionary<string, StoryVoiceChoice>> Choose(
        IReadOnlyList<WrittenMember> members,
        D47Settings? settings = null,
        IEnumerable<string>? taken = null,
        IReadOnlyList<VoiceInfo>? voices = null,
        ILlmProvider? llm = null,
        SpendTracker? spend = null) =>
        StoryCastPairing.ChooseAsync(
            new CastToPair(Id, Card.Title, members),
            Eleven,
            settings ?? new D47Settings(),
            taken ?? ["v-ship", "v-narrator"],
            voices ?? ElevenVoices,
            llm,
            llm is null ? null : "claude-opus-5",
            spend,
            prices: null,
            logger: null,
            new Random(7),
            TestContext.Current.CancellationToken);

    [Fact]
    public async Task EachMemberIsPairedOnTheShipsProviderUnderItsPictureKey()
    {
        var paired = await Choose([OneMember]);

        var pairing = Assert.Single(paired);
        Assert.Equal(Ren, pairing.Key);
        Assert.Equal(Eleven, pairing.Value.Provider);
        Assert.Equal("Ren", pairing.Value.Character);
        Assert.Equal(Card.Title, pairing.Value.Story);
    }

    [Fact]
    public async Task NoTwoMembersShareAVoiceAndNoneTakesTheShipsOrTheNarrators()
    {
        var paired = await Choose(ThreeMembers);
        var voices = paired.Values.Select(choice => choice.Voice).ToList();

        Assert.Equal(3, voices.Count);
        Assert.Equal(voices.Count, voices.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.DoesNotContain("v-ship", voices);
        Assert.DoesNotContain("v-narrator", voices);
    }

    [Fact]
    public async Task AVoiceAlreadyHeldByAMemberOfTheStoryIsNotHandedToAnother()
    {
        var settings = new D47Settings
        {
            StoryVoices = new Dictionary<string, StoryVoiceChoice> { [$"{Id}.medic"] = new(Eleven, "v-bella") },
        };

        var paired = await Choose(ThreeMembers, settings);

        Assert.DoesNotContain("v-bella", paired.Values.Select(choice => choice.Voice));
    }

    [Fact]
    public async Task AMemberAlreadyPairedOnTheProviderIsNotPairedAgain()
    {
        var settings = StoryCastPairing.WithPairings(
            new D47Settings(), Eleven, new Dictionary<string, StoryVoiceChoice> { [Ren] = new(Eleven, "v-adam") });

        Assert.Empty(await Choose([OneMember], settings));
    }

    [Fact]
    public async Task APairingOnAnotherProviderLeavesTheMemberToBePairedOnThisOne()
    {
        var settings = StoryCastPairing.WithPairings(
            new D47Settings(), TtsProviderCatalog.OpenAiId, new Dictionary<string, StoryVoiceChoice> { [Ren] = new(TtsProviderCatalog.OpenAiId, "onyx") });

        Assert.Equal(Eleven, (await Choose([OneMember], settings))[Ren].Provider);
    }

    [Fact]
    public void SwitchingBackToAProviderFindsItsEarlierPairing()
    {
        var settings = StoryCastPairing.WithPairings(
            new D47Settings(), TtsProviderCatalog.OpenAiId, new Dictionary<string, StoryVoiceChoice> { [Ren] = new(TtsProviderCatalog.OpenAiId, "onyx") });
        settings = StoryCastPairing.WithPairings(
            settings, Eleven, new Dictionary<string, StoryVoiceChoice> { [Ren] = new(Eleven, "v-adam") });

        var ship = new ShipSpeech(TtsProviderCatalog.OpenAiId, StoryCastPairing.On(settings, TtsProviderCatalog.OpenAiId));

        Assert.Equal("onyx", ship.VoiceFor(Ren));
    }

    [Fact]
    public void APairingIsWrittenToTheSettingsFileAndReadBack()
    {
        var settings = StoryCastPairing.WithPairings(
            new D47Settings(), Eleven, new Dictionary<string, StoryVoiceChoice> { [Ren] = new(Eleven, "v-adam") { Character = "Ren" } });

        var read = System.Text.Json.JsonSerializer.Deserialize<D47Settings>(
            System.Text.Json.JsonSerializer.Serialize(settings, SettingsStore.Json), SettingsStore.Json)!;

        Assert.Equal("v-adam", StoryCastPairing.On(read, Eleven)![Ren].Voice);
        Assert.Null(read.Extra);
    }

    [Fact]
    public void ACommandersChoiceWinsOverAPairing()
    {
        var pairings = new Dictionary<string, StoryVoiceChoice> { [Ren] = new(Eleven, "v-adam") };
        var choices = new Dictionary<string, StoryVoiceChoice> { [Ren] = new(Eleven, "v-carl") };

        var voice = StoryVoices.Voice(StorySpeakerShown.Of(Id, OneMember), null, choices, new ShipSpeech(Eleven, pairings));

        Assert.Equal("v-carl", voice.VoiceId);
    }

    [Fact]
    public async Task TheModelIsGivenEachMembersNameAndWho()
    {
        var llm = FakeLlmProvider.Answering("cast1 = v-carl");

        var paired = await Choose([OneMember], llm: llm);

        var asked = string.Join(
            ' ',
            llm.LastRequest!.Prompt.History
                .SelectMany(message => message.Content.OfType<ConversationContent.Text>())
                .Select(part => part.Value));

        Assert.Contains("Ren: A tired dock hand, short words.", asked, StringComparison.Ordinal);
        Assert.Equal("v-carl", paired[Ren].Voice);
    }

    [Fact]
    public async Task TheModelsSpendIsRecorded()
    {
        var spend = new SpendTracker();
        var llm = FakeLlmProvider.Answering("cast1 = v-carl", new LlmUsage(100, 10, 0, 0));

        await Choose([OneMember], llm: llm, spend: spend);

        Assert.Equal(1, spend.TurnCount);
    }
}
