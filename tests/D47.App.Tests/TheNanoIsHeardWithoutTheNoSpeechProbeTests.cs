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

/// <summary>A Whisper model waits for the no-speech probe, and the Nano is heard without it (#2898).</summary>
[Trait("Category", "Integration")]
public class TheNanoIsHeardWithoutTheNoSpeechProbeTests
{
    [Theory]
    [InlineData("base.en", 1)]
    [InlineData(SpeechModels.CohereNanoId, 0)]
    public async Task TheLoadedModelDecides(string model, int probes)
    {
        var (settings, _, paths, _, secrets) = TestSurface.CreateFull();

        var arbiter = new AudioArbiter(new SilentSink(), NullLogger<AudioArbiter>.Instance).Start();
        var voice = new VoicePipeline(arbiter, CueLibrary.Load, NullLoggerFactory.Instance);
        var gate = new ListenGate(WasapiMicrophone.SampleRate, NullLogger<ListenGate>.Instance);
        var echo = new EchoCanceller(
            gate, new SilentTap(), WasapiMicrophone.SampleRate, NullLogger<EchoCanceller>.Instance);
        var heard = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var probe = new CountedProbe();

        using var models = new HttpModelStore(paths, NullLogger<HttpModelStore>.Instance);
        using var listener = new Listener(
            settings,
            secrets,
            NullLoggerFactory.Instance,
            voice,
            said: _ => { },
            prompted: _ => false,
            properNouns: _ => [],
            recorder: () => null,
            shipName: () => "Test",
            withheld: _ => false,
            panel: new PanelViewModel(),
            gate,
            echo,
            new WasapiMicrophone(echo, NullLogger<WasapiMicrophone>.Instance),
            new Loaded(model),
            probe,
            models,
            new BindsWatch(new DiskFileSystem(), TestSurface.BindingsFolder(paths), [], NullLogger.Instance),
            new PushToTalkKey(NullLogger<PushToTalkKey>.Instance),
            new BoundButton(),
            new WakeWordGate(),
            new StrongBox<DateTimeOffset?>(null),
            new TranscriptionSpend());

        listener.Heard += (text, _) => heard.TrySetResult(text);
        listener.TranscribeAsync(new Utterance([.. Enumerable.Repeat(0.1f, 16000)], 16000));

        Assert.Equal(
            "where am I", await heard.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
        Assert.Equal(probes, probe.Asked);
    }

    private sealed class CountedProbe : INoSpeechProbe
    {
        public int Asked { get; private set; }

        public Task<double?> NoSpeechAsync(
            Utterance utterance, string modelsFolder, CancellationToken cancellationToken = default)
        {
            Asked++;
            return Task.FromResult<double?>(0.1);
        }

        public void Dispose()
        {
        }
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
            Task.FromResult(new Transcription("where am I"));

        public void Unload()
        {
        }

        public void Dispose()
        {
        }
    }
}
