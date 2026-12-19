using D47.Core.Configuration;
using D47.Core.Messages;
using D47.Core.Stories;
using Microsoft.Extensions.Logging;
using Xunit;

namespace D47.Core.Tests.Stories;

/// <summary>Files that hold a removed setting, the beacon checkbox or the answers of an ending load, and everything else in them is read.</summary>
public sealed class AValueSavedByARemovedStoryControlStillLoadsTests
{
    private readonly MemoryInstall _install = new();

    private readonly Faults _faults = new();

    private string Saved(string name, string text)
    {
        var path = Path.Combine(_install.Paths.Data, name);
        _install.Files.WriteText(path, text);

        return path;
    }

    [Fact]
    public void ASettingsFileWithTheRemovedStorySettingsLoads()
    {
        _install.Files.WriteText(_install.Paths.SettingsFile, """
            {"callouts":{"castReactions":false,"backstoryNudge":false,"narrator":true,"narratorSeconds":1800,"narratorMaxSeconds":3600,
              "ambientSeconds":77},
             "speech":{"narratorFourthWall":true,"narratorVoice":"en-GB-RyanNeural"}}
            """);

        var settings = new SettingsStore(_install.Paths, _install.Files, _faults.For<SettingsStore>()).Load();

        Assert.Equal(77, settings.Callouts.AmbientSeconds);
        Assert.Equal("en-GB-RyanNeural", settings.Speech.NarratorVoice);
        Assert.Empty(_faults.Logged);
    }

    [Fact]
    public void AStoryFileWithTheBeaconCheckboxTickedLoads()
    {
        var path = Saved("story.json", """
            {"commanders":[{"frontierId":"F1","beaconForgotten":true,"stories":[
              {"id":"tide","title":"The Long Tide","publicLayer":"A test.","pickedAt":"2026-10-01T12:00:00Z","state":"Finished","chapters":["one"]}]}]}
            """);

        var story = Assert.Single(StoryStore.Open(path, _install.Files, _faults.For<StoryStore>()).For("F1"));

        Assert.Equal("tide", story.Id);
        Assert.Equal(["one"], story.Chapters);
        Assert.Empty(_faults.Logged);
    }

    [Fact]
    public void AnEndingMessageWithItsAnswersLoads()
    {
        var path = Saved("messages.json", """
            [{"key":"m1","from":"narrator","subject":"The Long Tide","body":"Keep her or let her go?","sent":"2026-10-01T12:00:00Z",
              "adventureKey":"story.ending.tide","answers":[{"id":"keep","label":"Keep her"}]}]
            """);

        var message = Assert.Single(new MessageStore(path, _install.Files, _faults.For<MessageStore>()).All);

        Assert.Equal("Keep her or let her go?", message.Body);
        Assert.Empty(_faults.Logged);
    }

    /// <summary>Every error a store logged.</summary>
    private sealed class Faults
    {
        public List<string> Logged { get; } = [];

        public ILogger<T> For<T>() => new Recorder<T>(Logged);

        private sealed class Recorder<T>(List<string> logged) : ILogger<T>
        {
            public IDisposable? BeginScope<TState>(TState state)
                where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                if (logLevel >= LogLevel.Error)
                {
                    logged.Add(formatter(state, exception));
                }
            }
        }
    }
}
