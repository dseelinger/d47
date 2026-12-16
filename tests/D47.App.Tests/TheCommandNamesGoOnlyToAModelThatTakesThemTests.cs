using System.Runtime.CompilerServices;
using D47.App.Input;
using D47.App.Panel;
using D47.App.Voice;
using D47.Audio;
using D47.Core.Audio;
using D47.Core.Hotas;
using D47.Core.Input;
using D47.Core.Listening;
using D47.Core.Storage;
using D47.Stt;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.App.Tests;

/// <summary>The names of the game actions are offered to a Whisper model and left out for the Nano.</summary>
[Trait("Category", "Integration")]
public class TheCommandNamesGoOnlyToAModelThatTakesThemTests
{
    [Theory]
    [InlineData("base.en", true)]
    [InlineData(SpeechModels.CohereNanoId, false)]
    public async Task TheLoadedModelDecides(string model, bool commands)
    {
        var (settings, _, paths, _, secrets) = TestSurface.CreateFull();

        var arbiter = new AudioArbiter(new SilentSink(), NullLogger<AudioArbiter>.Instance).Start();
        var voice = new VoicePipeline(arbiter, CueLibrary.Load, NullLoggerFactory.Instance);
        var gate = new ListenGate(WasapiMicrophone.SampleRate, NullLogger<ListenGate>.Instance);
        var echo = new EchoCanceller(
            gate, new SilentTap(), WasapiMicrophone.SampleRate, NullLogger<EchoCanceller>.Instance);
        var asked = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        using var models = new HttpModelStore(paths, NullLogger<HttpModelStore>.Instance);
        using var listener = new Listener(
            settings,
            secrets,
            NullLoggerFactory.Instance,
            voice,
            said: _ => { },
            prompted: _ => false,
            properNouns: withCommands =>
            {
                asked.TrySetResult(withCommands);
                return [];
            },
            recorder: () => null,
            shipName: () => "Test",
            withheld: _ => false,
            panel: new PanelViewModel(),
            gate,
            echo,
            new WasapiMicrophone(echo, NullLogger<WasapiMicrophone>.Instance),
            new Loaded(model),
            new WhisperNoSpeechProbe(NullLogger<WhisperNoSpeechProbe>.Instance),
            models,
            new BindsWatch(new DiskFileSystem(), TestSurface.BindingsFolder(paths), [], NullLogger.Instance),
            new PushToTalkKey(NullLogger<PushToTalkKey>.Instance),
            new BoundButton(),
            new WakeWordGate(),
            new StrongBox<DateTimeOffset?>(null),
            new TranscriptionSpend());

        listener.TranscribeAsync(new Utterance([.. Enumerable.Repeat(0.1f, 16000)], 16000));

        Assert.Equal(
            commands, await asked.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
    }

    private sealed class Loaded(string model) : ILocalTranscriber
    {
        public string? Model => model;

        public bool IsReady => true;

        public bool IsLoading => false;

        public Task Ready => Task.CompletedTask;

        public Task<bool> LoadAsync(SpeechModel wanted, string path, bool useGpu) => Task.FromResult(true);

        public Task<Transcription> TranscribeAsync(
            Utterance utterance,
            IReadOnlyList<string> properNouns,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new Transcription(string.Empty));

        public void Unload()
        {
        }

        public void Dispose()
        {
        }
    }
}
