using D47.Core.Capabilities.Builtin;
using D47.Core.Configuration;
using D47.Core.Listening;
using Xunit;

namespace D47.Core.Tests.Listening;

public class TheIssenVadDownloadIsDisclosedTests
{
    private static EgressEntry Entry(string mode, string provider, string model) =>
        EgressDisclosure.Entry(
            EgressDisclosure.SpeechModels,
            D47Settings.Defaults with
            {
                Listening = D47Settings.Defaults.Listening with { Mode = mode, Provider = provider, Model = model },
            },
            llmKeyPresent: false);

    private static string Hosted =>
        SttProviderCatalog.GroqId;

    [Theory]
    [InlineData(ListeningCapability.ContinuousMode)]
    [InlineData(ListeningCapability.WakeMode)]
    public void HandsFreeWithAHostedProviderNamesTheHostAndTheDetector(string mode)
    {
        var entry = Entry(mode, Hosted, SpeechModels.DefaultId);

        Assert.True(entry.Active);
        Assert.Equal(SpeechModels.Host, entry.Destination);
        Assert.Contains("ISSEN VAD", entry.What, StringComparison.Ordinal);
        Assert.DoesNotContain("no request is made", entry.What, StringComparison.Ordinal);
    }

    [Fact]
    public void HandsFreeWithNoSpeechModelNamesTheHostAndTheDetector()
    {
        var entry = Entry(ListeningCapability.ContinuousMode, SttProviderCatalog.LocalId, SpeechModels.NoneId);

        Assert.True(entry.Active);
        Assert.Equal(SpeechModels.Host, entry.Destination);
        Assert.Contains("ISSEN VAD", entry.What, StringComparison.Ordinal);
        Assert.DoesNotContain("no request is made", entry.What, StringComparison.Ordinal);
    }

    [Fact]
    public void HandsFreeWithALocalModelNamesTheModelAndTheDetector()
    {
        var entry = Entry(ListeningCapability.WakeMode, SttProviderCatalog.LocalId, SpeechModels.DefaultId);

        Assert.True(entry.Active);
        Assert.Contains(SpeechModels.AdoptedId(SpeechModels.DefaultId) ?? "", entry.What, StringComparison.Ordinal);
        Assert.Contains("ISSEN VAD", entry.What, StringComparison.Ordinal);
        Assert.Contains("ISSEN VAD", entry.Summary, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(ListeningCapability.HoldMode)]
    [InlineData(ListeningCapability.ToggleMode)]
    public void PushToTalkAndToggleDoNotMentionTheDetector(string mode)
    {
        Assert.DoesNotContain("ISSEN", Entry(mode, Hosted, SpeechModels.DefaultId).What, StringComparison.Ordinal);
        Assert.DoesNotContain("ISSEN", Entry(mode, SttProviderCatalog.LocalId, SpeechModels.NoneId).What, StringComparison.Ordinal);
        Assert.DoesNotContain("ISSEN", Entry(mode, SttProviderCatalog.LocalId, SpeechModels.DefaultId).What, StringComparison.Ordinal);
        Assert.False(Entry(mode, Hosted, SpeechModels.DefaultId).Active);
    }
}
