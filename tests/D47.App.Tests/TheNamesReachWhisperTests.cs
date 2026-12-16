using System.Reflection;
using D47.Stt;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.App.Tests;

/// <summary>The bias list reaches the recogniser.</summary>
public class TheNamesReachWhisperTests
{
    private static string? PromptOf(WhisperEngine engine) =>
        (string?)typeof(WhisperEngine)
            .GetField("_prompt", BindingFlags.NonPublic | BindingFlags.Instance)!
            .GetValue(engine);

    private static void Prime(WhisperEngine engine, params string[] names) =>
        typeof(WhisperEngine)
            .GetMethod("Prime", BindingFlags.NonPublic | BindingFlags.Instance)!
            .Invoke(engine, [(IReadOnlyList<string>)names]);

    /// <summary>
    /// Comma-separated, which is how an initial prompt is meant to carry a vocabulary: Whisper reads it
    /// as text that came just before the audio, and a list of names is exactly the context that makes
    /// the next name likelier.
    /// </summary>
    [Fact]
    public void TheNamesBecomeAVocabulary()
    {
        Assert.Equal(
            "Shinrarta Dezhra, Jameson Memorial, Lei Cheung",
            WhisperEngine.Vocabulary(["Shinrarta Dezhra", "Jameson Memorial", "Lei Cheung"]));
    }

    [Fact]
    public void NoNamesIsNoPrompt()
    {
        Assert.Null(WhisperEngine.Vocabulary([]));
        Assert.Null(WhisperEngine.Vocabulary(["", "   "]));
    }

    /// <summary>A Commander whose ship has no name should not spend prompt on the fact.</summary>
    [Fact]
    public void BlanksAreDroppedRatherThanJoined()
    {
        Assert.Equal("Sol, Lei Cheung", WhisperEngine.Vocabulary(["Sol", "  ", "Lei Cheung"]));
    }

    /// <summary>
    /// whisper.cpp keeps the end of an overlong prompt, and the most relevant names come first, so the
    /// local prompt stops at the hosted budget with whole names from the front.
    /// </summary>
    [Fact]
    public void AnOverlongListLosesItsLastNamesNotItsFirst()
    {
        var names = Enumerable.Range(0, 200).Select(index => $"Synthetic System {index}").ToArray();

        var prompt = WhisperEngine.Vocabulary(names)!;

        Assert.InRange(prompt.Length, 1, OpenAiCompatibleTranscriber.PromptCharacters);
        Assert.StartsWith("Synthetic System 0, Synthetic System 1, ", prompt, StringComparison.Ordinal);
        Assert.DoesNotContain("Synthetic System 199", prompt, StringComparison.Ordinal);
        Assert.Equal(OpenAiCompatibleTranscriber.Prompt(names), prompt);
    }

    /// <summary>
    /// The ordinary state on a fresh install: no model on disk, and the engine asked for a
    /// transcription anyway.
    /// </summary>
    [Fact]
    public void PrimingWithNoModelLoadedIsHarmless()
    {
        using var engine = new WhisperEngine(NullLogger<WhisperEngine>.Instance);

        Prime(engine, "Lei Cheung", "Shinrarta Dezhra");

        Assert.Null(PromptOf(engine));
    }
}
