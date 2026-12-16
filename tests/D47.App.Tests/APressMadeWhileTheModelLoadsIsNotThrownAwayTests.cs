using D47.Core.Listening;
using D47.Stt;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.App.Tests;

/// <summary>The Ready seam: a load runs off the caller's thread and a capture waits for it (#147).</summary>
public class APressMadeWhileTheModelLoadsIsNotThrownAwayTests
{
    [Fact]
    public async Task AnUtteranceCapturedWhileTheModelLoadsWaitsForIt()
    {
        using var held = new ManualResetEventSlim();
        var entered = new TaskCompletionSource();

        using var transcriber = New(new FakeEngine(_ =>
        {
            entered.TrySetResult();
            held.Wait();
            return false;
        }));

        var loading = transcriber.LoadAsync(Model(), "ggml-medium.en.bin", useGpu: false);
        await entered.Task;

        Assert.True(transcriber.IsLoading);
        Assert.False(transcriber.Ready.IsCompleted);

        var transcribing = transcriber.TranscribeAsync(
            Silence(), properNouns: [], TestContext.Current.CancellationToken);

        // Still waiting, rather than answered with an empty transcription because the load had not finished.
        Assert.NotSame(transcribing, await Task.WhenAny(
            transcribing, Task.Delay(250, TestContext.Current.CancellationToken)));

        held.Set();

        await loading;
        await transcribing;

        Assert.False(transcriber.IsLoading);
        Assert.True(transcriber.Ready.IsCompleted);
    }

    [Fact]
    public async Task ASecondRequestSupersedesTheFirstAndLoadsAfterIt()
    {
        using var held = new ManualResetEventSlim();
        var entered = new TaskCompletionSource();
        var asked = new List<string>();

        using var transcriber = New(new FakeEngine(path =>
        {
            lock (asked)
            {
                asked.Add(path);
            }

            if (path == "first")
            {
                entered.TrySetResult();
                held.Wait();
            }

            return true;
        }));

        var first = transcriber.LoadAsync(Model(), "first", useGpu: false);
        await entered.Task;

        var second = transcriber.LoadAsync(Model(), "second", useGpu: false);
        held.Set();

        // The first load ran to the end and its result was discarded; the second's is the one that counts.
        Assert.False(await first);
        Assert.True(await second);

        string[] order;

        lock (asked)
        {
            order = [.. asked];
        }

        Assert.Equal(["first", "second"], order);

        // Ready follows the second request, not the first.
        Assert.False(transcriber.IsLoading);
        Assert.True(transcriber.Ready.IsCompleted);
    }

    [Fact]
    public async Task AFailedLoadLetsTheUtteranceThroughAsEmpty()
    {
        using var transcriber = new LocalTranscriber(NullLoggerFactory.Instance);

        Assert.False(await transcriber.LoadAsync(Model(), @"C:\nowhere\ggml-none.bin", useGpu: false));

        Assert.False(transcriber.IsLoading);
        Assert.True(transcriber.Ready.IsCompleted);
        Assert.NotNull(transcriber.Unavailable);

        Assert.Equal(string.Empty, (await transcriber.TranscribeAsync(
                Silence(), properNouns: [], TestContext.Current.CancellationToken)).Text);
    }

    [Fact]
    public async Task UnloadingReleasesWhateverIsWaitingOnAPendingLoad()
    {
        using var held = new ManualResetEventSlim();
        var entered = new TaskCompletionSource();

        using var transcriber = New(new FakeEngine(_ =>
        {
            entered.TrySetResult();
            held.Wait();
            return true;
        }));

        var loading = transcriber.LoadAsync(Model(), "ggml-medium.en.bin", useGpu: false);
        await entered.Task;

        // Off the calling thread: Unload waits for the load to let go of the semaphore, but releases Ready
        // before it does.
        var unloading = Task.Run(transcriber.Unload, TestContext.Current.CancellationToken);

        var ready = transcriber.Ready;
        Assert.Same(ready, await Task.WhenAny(ready, Task.Delay(2000, TestContext.Current.CancellationToken)));

        held.Set();

        await loading;
        await unloading;

        Assert.False(transcriber.IsReady);
    }

    /// <summary>The semaphore does not serve waiters in order, so the superseded load could otherwise run last and stay.</summary>
    [Fact]
    public async Task ARequestSupersededWhileItWaitsIsNeverLoaded()
    {
        using var held = new ManualResetEventSlim();
        var entered = new TaskCompletionSource();
        var asked = new System.Collections.Concurrent.ConcurrentQueue<string>();

        using var transcriber = New(new FakeEngine(path =>
        {
            asked.Enqueue(path);

            if (path == "first")
            {
                entered.TrySetResult();
                held.Wait();
            }

            return true;
        }));

        var first = transcriber.LoadAsync(Model(), "first", useGpu: false);
        await entered.Task;

        var second = transcriber.LoadAsync(Model("small.en"), "second", useGpu: false);

        // Long enough for the second to be waiting behind the first.
        await Task.Delay(100, TestContext.Current.CancellationToken);

        var third = transcriber.LoadAsync(Model("base.en"), "third", useGpu: false);
        held.Set();

        Assert.False(await first);
        Assert.False(await second);
        Assert.True(await third);

        Assert.Equal(["first", "third"], asked);
        Assert.Equal("base.en", transcriber.Model);
    }

    [Fact]
    public async Task LoadingAModelOfAnotherRuntimeUnloadsTheFirst()
    {
        var whisper = new FakeEngine(_ => true);
        var other = new FakeEngine(_ => true, OtherRuntime);
        using var transcriber = New(whisper, other);

        Assert.True(await transcriber.LoadAsync(Model("base.en"), "one", useGpu: false));
        Assert.True(whisper.Loaded);

        Assert.True(await transcriber.LoadAsync(
            Model("small.en") with { Runtime = OtherRuntime }, "two", useGpu: false));

        Assert.False(whisper.Loaded);
        Assert.True(other.Loaded);
        Assert.Equal("small.en", transcriber.Model);

        var heard = await transcriber.TranscribeAsync(
            Silence(), properNouns: [], TestContext.Current.CancellationToken);

        Assert.Equal(OtherRuntime.ToString(), heard.Text);
        Assert.Equal("small.en", heard.Model);
    }

    /// <summary>Every listening.* change asks for the selected model again.</summary>
    [Fact]
    public async Task AskingForTheLoadedModelAgainDoesNotReloadIt()
    {
        var loads = 0;

        using var transcriber = New(new FakeEngine(_ =>
        {
            loads++;
            return true;
        }));

        Assert.True(await transcriber.LoadAsync(Model(), "one", useGpu: false));
        Assert.True(await transcriber.LoadAsync(Model(), "one", useGpu: false));
        Assert.Equal(1, loads);

        Assert.True(await transcriber.LoadAsync(Model(), "one", useGpu: true));
        Assert.Equal(2, loads);
    }

    /// <summary>A runtime with no value of its own in <see cref="SpeechRuntime"/>.</summary>
    private const SpeechRuntime OtherRuntime = (SpeechRuntime)int.MaxValue;

    private static LocalTranscriber New(params ILocalEngine[] engines) =>
        new(engines, NullLogger<LocalTranscriber>.Instance);

    private static SpeechModel Model(string id = "medium.en") => SpeechModels.Find(id)!;

    /// <summary>Loads by calling <paramref name="loads"/> with the path, and transcribes everything as its runtime's name.</summary>
    private sealed class FakeEngine(Func<string, bool> loads, SpeechRuntime runtime = SpeechRuntime.Whisper) : ILocalEngine
    {
        public bool Loaded { get; private set; }

        public SpeechRuntime Runtime => runtime;

        public string? Load(string path, string modelId, bool useGpu)
        {
            Loaded = loads(path);
            return Loaded ? null : "It did not load.";
        }

        public Task<Transcription> TranscribeAsync(
            Utterance utterance,
            IReadOnlyList<string> properNouns,
            CancellationToken cancellationToken) =>
            Task.FromResult(new Transcription(runtime.ToString()));

        public void Unload() => Loaded = false;

        public void Dispose() => Unload();
    }

    /// <summary>One second of it, which is what the selftest presses with.</summary>
    private static Utterance Silence() => new(new float[16000], 16000);
}
