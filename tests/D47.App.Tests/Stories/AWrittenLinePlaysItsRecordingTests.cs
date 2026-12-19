using System.Text;
using D47.App.Voice;
using D47.Core;
using D47.Core.Adventures;
using D47.Core.Audio;
using D47.Core.Callouts;
using D47.Core.Conversation;
using D47.Core.Interface;
using D47.Core.Journal;
using D47.Core.Messages;
using D47.Core.Persona;
using D47.Core.Storage;
using D47.Core.Stories;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.App.Tests.Stories;

/// <summary>
/// A written story's lines play the story's recordings, through the real chain from the callout to the arbiter, with no
/// voice provider and no model asked; a line with none that plays is shown all the same (#2940).
/// </summary>
[Trait("Category", "Integration")]
public sealed class AWrittenLinePlaysItsRecordingTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 14, 12, 0, 0, TimeSpan.Zero);

    private static readonly string Id = StoryReleaseFixture.Id;

    private static readonly WrittenStory Written = StoryReleaseFixture.Written with
    {
        Core = "kex",
        Cast = [new WrittenMember { Id = "pat", Name = "Pat Sample", Role = "sample mechanic", Who = "A sample person.", Link = 0.6 }],
        Chapters =
        [
            StoryReleaseFixture.Written.Chapters[0] with
            {
                OpeningLines =
                [
                    new WrittenLine { Id = "a", Speaker = WrittenStory.Narrator, Text = "Narrator line.", Words = "Spoken another way." },
                    new WrittenLine { Id = "b", Speaker = WrittenStory.CoreSpeaker, Text = "Core line." },
                    new WrittenLine { Id = "c", Speaker = "pat", Text = "Cast line.", Picture = "door" },
                ],
            },
        ],
    };

    /// <summary>The whole chain for one story just picked, with its opening lines owed.</summary>
    private sealed record Rig(
        Announcer Announcer,
        LineWriter Writer,
        StoryNarration Narration,
        MessageStore Messages,
        AdventureBook Book,
        StoryDirector Director,
        VoicePipeline Voice,
        SteppedSink Sink,
        ScriptedReplies Model,
        SpendTracker Spend,
        RecordingLogger Log)
    {
        /// <summary>The speech requests played to their end, in order.</summary>
        public List<AudioRequest> Played { get; } = [];

        /// <summary>What the Conversation page was given.</summary>
        public List<(string Text, string Speaker, string? Picture)> Shown { get; } = [];

        public IEnumerable<string> Names => Played.Select(request => request.Clip!.Name);

        /// <summary>Writes and plays every line owed, as the Announcer's speaking loop does.</summary>
        public async Task SayOwedAsync()
        {
            var lines = new List<Announcement>();

            foreach (var line in new AdventureCallout(Book) { Settle = TimeSpan.Zero }
                .Examine(new CalloutContext(Now.AddMinutes(1), false, null, GameStatus.Unknown, NavRoute.None, [])).ToList())
            {
                lines.AddRange(await Writer.WriteAsync(line));
            }

            await Announcer.SpeakLinesAsync(lines);
            FinishAll();
        }

        public void FinishAll()
        {
            for (var each = 0; each < 30; each++)
            {
                Sink.FinishCurrent();
            }
        }

        /// <summary>Waits for work started on the pool.</summary>
        public static async Task UntilAsync(Func<bool> done)
        {
            for (var tries = 0; tries < 500 && !done(); tries++)
            {
                await Task.Delay(10, TestContext.Current.CancellationToken);
            }

            Assert.True(done());
        }
    }

    /// <summary>The folder an unpublished story is read from, with the recordings of every line but <c>without</c> built into it.</summary>
    private static UnpublishedStory FolderOf(IFileSystem files, AppPaths paths, string? without, bool picture)
    {
        var build = Path.Combine(paths.Data, "story-folder", StoryFolder.BuildFolder);
        var story = new UnpublishedStory(StoryReleaseFixture.Card with { Unpublished = true }, Written, build);

        foreach (var line in new[] { "a", "b", "c" }.Where(line => line != without))
        {
            files.WriteBytes(story.RecordingFile(line), Encoding.ASCII.GetBytes("recording"));
        }

        if (picture)
        {
            files.WriteBytes(story.PictureFiles(Id + ".door")[0], [1]);
        }

        return story;
    }

    private static async Task<Rig> BuildAsync(
        string aboard = "covas", bool speechOff = false, string? unreadable = null, bool unpublished = false, string? without = null, bool picture = false)
    {
        var paths = new AppPaths(TestSurface.MemoryFolder("d47-recorded-lines"));
        var files = TestSurface.FilesFor(paths);
        var surface = AdventureFixture.Surface(paths);
        var catalog = new StoryCatalog([StoryReleaseFixture.Card], () => [], [Written]);
        var folder = unpublished ? FolderOf(files, paths, without, picture) : null;
        catalog = folder is null ? catalog : catalog.With(folder);
        var personas = new PersonaHost(PersonaCatalog.Resolve(aboard));
        var director = new StoryDirector(
            StoryStore.Open(Path.Combine(paths.Data, "story.json"), files, NullLogger<StoryStore>.Instance),
            surface.Book,
            () => catalog,
            surface.Generator.GenerateAsync,
            () => null,
            _ => { },
            NullLogger.Instance)
        {
            Aboard = () => personas.Current,
            Clock = () => Now,
        };
        Assert.Null(await director.PickAsync(null, Id, Now, CancellationToken.None));

        if (!unpublished)
        {
            files.WriteBytes(
                Path.Combine(paths.Stories, Id + StoryMedia.Extension),
                StoryRelease.Media([.. new[] { "a", "b", "c" }.Select(line => (line + ".mp3", Encoding.ASCII.GetBytes(line == unreadable ? "broken" : "recording")))]));
        }

        var (settings, _, _, registry, _) = TestSurface.CreateFull();
        var gameState = new GameStateStore();
        var messages = new MessageStore(Path.Combine(paths.Data, "messages.json"), new MemoryFileSystem(), NullLogger<MessageStore>.Instance);
        var reactions = new StoryReactionCallout(new NearbyFight());
        var pictures = new SpeakerPictures(files, paths) { UnpublishedFiles = catalog.UnpublishedPictureFiles };
        files.WriteBytes(pictures.Default(Id + ".pat"), [1]);
        var sink = new SteppedSink();
        var audio = new AudioArbiter(sink, NullLogger<AudioArbiter>.Instance).Start();
        var model = new ScriptedReplies();
        var spend = new SpendTracker();
        var log = new RecordingLogger();
        var turns = new TurnLoop(
            registry, new KeywordRouter(registry), new LlmAvailabilityState(providerConfigured: true), spend, PriceTable.Default, NullLogger<TurnLoop>.Instance, model);
        var writer = new LineWriter(
            settings,
            personas,
            gameState,
            turns,
            spend,
            NullLogger.Instance,
            director,
            surface.Book,
            () => null,
            new NearbyFight(),
            new SceneTracker(),
            () => GameStatus.Unknown,
            _ => false,
            _ => null,
            _ => throw new InvalidOperationException("No crew are looked up for a story line."),
            () => false,
            pictures.For,
            reactions);
        var records = new StoryRecords(messages, director, surface.Book, personas, gameState, pictures.For, reactions);
        var voice = new VoicePipeline(audio, CueLibrary.Load, NullLoggerFactory.Instance)
        {
            SpeakerFor = _ => throw new InvalidOperationException("A voice provider was asked for a recorded line."),
            PinnedFor = _ => throw new InvalidOperationException("A voice provider was asked for a recorded line."),
            CuesEnabled = false,
            BedEnabled = false,
            SpeechOff = () => speechOff,
        };
        var announcer = new Announcer(
            voice,
            audio,
            CueLibrary.Load,
            turns,
            personas,
            gameState,
            () => NavRoute.None,
            NullLoggerFactory.Instance,
            _ => throw new InvalidOperationException("A voice was chosen for a recorded line."),
            _ => D47.Core.Audio.VoiceGender.Unlabelled,
            _ => { },
            settings,
            spend,
            new CalloutEngine(NullLogger<CalloutEngine>.Instance),
            writer,
            records,
            _ => { },
            () => false)
        {
            RecordingOf = new StoryRecordings(files, paths.Stories, Decode, log, catalog.Unpublished).Read,
            IsUnpublished = id => catalog.Unpublished(id) is not null,
        };

        writer.HasPicture = LineWriter.HasFileFor(() => catalog, pictures);

        var rig = new Rig(
            announcer,
            writer,
            new StoryNarration(announcer, writer, records, null!, director, messages, personas, gameState, settings, pictures, log),
            messages,
            surface.Book,
            director,
            voice,
            sink,
            model,
            spend,
            log);

        audio.Played += request =>
        {
            if (request.Channel == AudioChannel.Speech)
            {
                rig.Played.Add(request);
            }
        };
        announcer.CalloutSaid += (text, speaker, _, picture, _, _) => rig.Shown.Add((text, speaker, picture));
        return rig;
    }

    /// <summary>A tone named after its line; null for bytes that are not a recording.</summary>
    private static AudioClip? Decode(byte[] bytes, string name) =>
        bytes.AsSpan().SequenceEqual("recording"u8) ? new AudioClip(name, TestTone.Pcm(4_800), AudioFormat.Standard) : null;

    /// <summary>The cast line is over a link, which the radio treatment adds to its name.</summary>
    private static string[] All => [$"{Id}/a", $"{Id}/b", $"{Id}/c (radio)"];

    [Fact]
    public async Task EachLinePlaysItsOwnRecordingInOrderAndNothingIsSpent()
    {
        var rig = await BuildAsync();

        await rig.SayOwedAsync();

        Assert.Equal(All, rig.Names);
        Assert.All(rig.Played, request => Assert.Equal(AudioChannel.Speech, request.Channel));
        Assert.Empty(rig.Model.Requests);
        Assert.Equal(0m, rig.Spend.RunningTotalDollars);
        Assert.Equal(0, rig.Spend.TurnCount);
    }

    [Theory]
    [InlineData("covas")]
    [InlineData("kex")]
    public async Task EachLineIsShownWithItsTextUnderItsSpeakersNameAndPicture(string aboard)
    {
        var rig = await BuildAsync(aboard);

        await rig.SayOwedAsync();

        Assert.Equal(
            [
                ("Narrator line.", VoiceRoles.Called(VoiceRole.Narrator)!, SpeakerPictures.Narrator),
                ("Core line.", "Kex", SpeakerPictures.Core("kex")),
                ("Cast line.", "Pat Sample", Id + ".door"),
            ],
            rig.Shown);
        Assert.Equal(
            [SpeakerPictures.Narrator, aboard == "kex" ? null : SpeakerPictures.Core("kex"), Id + ".door"],
            rig.Played.Select(request => request.Picture));
        Assert.Contains("Core line.", rig.Played[1].Caption, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EachMessageNamesItsRecordingAndKeepsNoClip()
    {
        var rig = await BuildAsync();

        await rig.SayOwedAsync();

        var posted = rig.Messages.All.OrderBy(message => message.Sent).ToList();
        Assert.Equal(["a", "b", "c"], posted.Select(message => message.Recording!.Line).Order());
        Assert.All(posted, message => Assert.Null(message.Clip));
        Assert.Equal(Id + ".door", posted.Single(message => message.Recording!.Line == "c").Picture);

        var told = rig.Book.Store.Find(null, rig.Director.Stories.Current(null)!.CurrentChapter!)!.Told;
        Assert.Equal([SpeakerPictures.Narrator, SpeakerPictures.Core("kex"), Id + ".door"], told.Select(line => line.Picture));
    }

    [Fact]
    public async Task OnlyALineOverALinkIsColouredByIt()
    {
        var rig = await BuildAsync();

        await rig.SayOwedAsync();

        var plain = SpeechLeveller.Apply(new AudioClip("plain", TestTone.Pcm(4_800), AudioFormat.Standard)).Pcm.ToArray();
        Assert.Equal(plain, rig.Played[0].Clip!.Pcm.ToArray());
        Assert.Equal(plain, rig.Played[1].Clip!.Pcm.ToArray());
        Assert.NotEqual(plain, rig.Played[2].Clip!.Pcm.ToArray());
    }

    [Fact]
    public async Task ARecordingThatCannotBeDecodedIsLoggedAndItsLineShown()
    {
        var rig = await BuildAsync(unreadable: "b");

        await rig.SayOwedAsync();

        Assert.Equal([All[0], All[2]], rig.Names);
        Assert.Equal(["Narrator line.", "Core line.", "Cast line."], rig.Shown.Select(line => line.Text));
        Assert.Equal(3, rig.Messages.All.Count);
        Assert.Contains(rig.Log.Lines, line => line.Contains("line b", StringComparison.Ordinal) && line.Contains("could not be decoded", StringComparison.Ordinal));
        Assert.Empty(rig.Book.Standing(null, rig.Director.Stories.Current(null)!.CurrentChapter!)!.Unsaid());
    }

    [Fact]
    public async Task ALineThatFailsIsStillKeptAndTheNextOnesPlay()
    {
        var rig = await BuildAsync();
        rig.Announcer.CalloutSaid += (text, _, _, _, _, _) =>
        {
            if (text == "Narrator line.")
            {
                throw new InvalidOperationException("The page failed.");
            }
        };

        await rig.SayOwedAsync();

        Assert.Equal(All, rig.Names);
        Assert.Equal(3, rig.Messages.All.Count);
    }

    [Fact]
    public async Task WithSpeechOffEveryLineIsShownAndNothingPlays()
    {
        var rig = await BuildAsync(speechOff: true);

        await rig.SayOwedAsync();

        Assert.Empty(rig.Sink.Started);
        Assert.Equal(["Narrator line.", "Core line.", "Cast line."], rig.Shown.Select(line => line.Text));
        Assert.Equal(3, rig.Messages.All.Count);
    }

    [Fact]
    public async Task ALineWhoseChapterIsGoneIsShownAndNotSynthesised()
    {
        var rig = await BuildAsync();
        var line = Assert.Single(await rig.Writer.WriteAsync(new Announcement($"{AdventureCallout.KeyPrefix}no-such-chapter.0", "Orphan line.") { AsWritten = true }));

        await rig.Announcer.SpeakLinesAsync([line]);

        Assert.Empty(rig.Sink.Started);
        Assert.Equal("Orphan line.", Assert.Single(rig.Shown).Text);
    }

    [Fact]
    public async Task TheStorySoFarPlaysTheLastLinesAgainWithNoModelAndNoNewMessage()
    {
        var rig = await BuildAsync();
        await rig.SayOwedAsync();
        rig.Played.Clear();
        rig.Shown.Clear();

        Assert.Null(rig.Narration.Recap());
        await Rig.UntilAsync(() => rig.Shown.Count == 3);
        rig.FinishAll();

        Assert.Equal(All, rig.Names);
        Assert.Empty(rig.Model.Requests);
        Assert.Equal(3, rig.Messages.All.Count);
    }

    [Fact]
    public async Task TheStorySoFarAskedForAloudWaitsForTheShipsAnswer()
    {
        var rig = await BuildAsync();
        await rig.SayOwedAsync();
        rig.Shown.Clear();
        rig.Voice.EnterState(LoopState.Thinking);

        Assert.Equal(StoryNarration.Replaying, rig.Narration.Replay());
        await Task.Delay(300, TestContext.Current.CancellationToken);
        Assert.Empty(rig.Shown);

        rig.Voice.EnterState(LoopState.Idle);
        await Rig.UntilAsync(() => rig.Shown.Count == 3);
    }

    [Fact]
    public async Task AnUnpublishedStorysLinesPlayFromItsBuildFolderWithNoMediaFile()
    {
        var rig = await BuildAsync(unpublished: true, picture: true);

        await rig.SayOwedAsync();

        Assert.Equal(All, rig.Names);
        Assert.Equal(["Narrator line.", "Core line.", "Cast line."], rig.Shown.Select(line => line.Text));
        Assert.Equal(Id + ".door", rig.Shown[2].Picture);
    }

    [Fact]
    public async Task AnUnpublishedLineWithNoRecordingYetIsShownWithNotRecordedBesideIt()
    {
        var rig = await BuildAsync(unpublished: true, without: "b", picture: true);

        await rig.SayOwedAsync();

        Assert.Equal([All[0], All[2]], rig.Names);
        Assert.Equal(["Narrator line.", $"Core line. ({Announcer.NotRecorded})", "Cast line."], rig.Shown.Select(line => line.Text));
        Assert.Contains(rig.Log.Lines, line => line.Contains("no recording for line b", StringComparison.Ordinal));
    }

    [Fact]
    public async Task APublishedLineWithNoRecordingIsNotMarkedNotRecorded()
    {
        var rig = await BuildAsync(unreadable: "b");

        await rig.SayOwedAsync();

        Assert.Equal(["Narrator line.", "Core line.", "Cast line."], rig.Shown.Select(line => line.Text));
    }

    [Fact]
    public async Task AnUnpublishedLinePictureWithNoFileFallsBackToItsSpeakersPortrait()
    {
        var rig = await BuildAsync(unpublished: true);

        await rig.SayOwedAsync();

        Assert.Equal(Id + ".pat", rig.Shown[2].Picture);
        Assert.Equal(Id + ".pat", rig.Played[2].Picture);
    }

    [Fact]
    public async Task TheStorySoFarBeforeAnyLineSaysSo()
    {
        var rig = await BuildAsync();

        Assert.Equal(StoryNarration.NothingHeard, rig.Narration.Recap());
        Assert.Equal(StoryNarration.NothingHeard, rig.Narration.Replay());
        Assert.Empty(rig.Sink.Started);
    }
}
