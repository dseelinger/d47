using D47.Core.Storage;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D47.App.Controls;
using D47.App.Panel;
using D47.Core;
using D47.Core.Adventures;
using D47.Core.Conversation;
using D47.Core.Interface;
using D47.Core.Journal;
using D47.Core.Knowledge;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.App.Tests;

/// <summary>The Adventures tab draws, and every level below it builds.</summary>
[Trait("Category", "Integration")]
public class AdventuresTabTests
{
    private static readonly DateTimeOffset Now = new(2026, 8, 22, 20, 0, 0, TimeSpan.Zero);

    internal static CommanderGameState State()
    {
        return JournalScript.State(
            """{ "timestamp":"2026-08-22T19:00:00Z", "event":"Commander", "FID":"F1", "Name":"Jameson" }""",
            """{ "timestamp":"2026-08-22T19:01:00Z", "event":"Location", "StarSystem":"Shinrarta Dezhra", "SystemAddress":3932277478106, "Docked":true, "StationName":"Jameson Memorial", "StationType":"Coriolis", "MarketID":128666762, "Body":"Shinrarta Dezhra A", "BodyID":1 }""");
    }

    internal static Adventure Story(DateTimeOffset? acceptedAt, AdventureSource source = AdventureSource.Commander) => new()
    {
        Key = "the-lantern-route",
        Name = "The Lantern Route",
        StoryId = "a-stock-story",
        Source = source,
        WrittenBy = source == AdventureSource.Generated ? "archivist" : null,
        Spine = new AdventureSpine { Premise = "An outpost abandoned in 3302 still runs a beacon.", Turn = "To one name.", Ending = "Forty kilometres short." },
        Opening = "Beacons cost money.",
        Beats =
        [
            new AdventureBeat
            {
                Title = "The Lantern",
                Function = "setup",
                Trigger = new AdventureTrigger { Kind = TriggerKind.Arrive, SystemAddress = 1, System = "Ossen's Lantern" },
                Line = "Scoop here.",
            },
            new AdventureBeat
            {
                Title = "The Anchorage",
                Function = "midpoint",
                Trigger = new AdventureTrigger { Kind = TriggerKind.Dock, MarketId = 2, System = "Dyson's Hollow", Station = "Maren Anchorage" },
                Line = "To one name.",
            },
        ],
        AcceptedAt = acceptedAt,
    };

    internal static (PanelView Panel, AdventureBook Book, List<string> Said) Open(params Adventure[] adventures)
    {
        var paths = new AppPaths(TempFolders.Create("d47-adventures-tab-tests"));
        paths.EnsureCreated();

        var store = new AdventureStore(Path.Combine(paths.Data, "adventures.json"), new DiskFileSystem(), NullLogger<AdventureStore>.Instance);
        var book = new AdventureBook(store, NullLogger<AdventureBook>.Instance);

        foreach (var adventure in adventures)
        {
            Assert.Null(book.Write("F1", adventure));
        }

        var state = State();
        var said = new List<string>();

        var surface = new AdventureSurface(
            book,
            () => state,
            () => "F1",
            () => Now,
            said.Add,
            () => false);

        // The palette, so a themed brush is a colour rather than unset — the trigger's highlight is one of
        // the things asserted here.
        new D47.App.Theming.ThemeManager(Application.Current!, NullLogger<D47.App.Theming.ThemeManager>.Instance)
            .Apply(TestSurface.Settings().Current.Ui.Theme);

        var panel = new PanelView { DataContext = new PanelViewModel() };
        panel.EnableAdventures(surface);

        var window = new Window { Content = panel, Width = 900, Height = 700 };
        window.Show();

        panel.Tab = PanelTab.Stories;
        Dispatcher.UIThread.RunJobs();

        return (panel, book, said);
    }

    private static IReadOnlyList<string> Drawn(PanelView panel) =>
        [.. panel.GetVisualDescendants().OfType<TextBlock>().Select(Said)];

    /// <summary>A block's text, whether it holds it as one string or as runs.</summary>
    private static string Said(TextBlock block) =>
        block.Inlines is { Count: > 0 } inlines ? inlines.Text ?? string.Empty : block.Text ?? string.Empty;

    /// <summary>What is actually on screen — mini hides the big page rather than unbuilding it.</summary>
    private static IReadOnlyList<string> Visible(PanelView panel) =>
    [
        .. panel.GetVisualDescendants().OfType<TextBlock>()
            .Where(block => block.IsEffectivelyVisible)
            .Select(Said),
    ];

    private static IReadOnlyList<D47.App.Controls.WaitingState> Pulses(PanelView panel) =>
        [.. panel.GetVisualDescendants().OfType<D47.App.Controls.WaitingState>().Where(pulse => pulse.IsEffectivelyVisible)];

    /// <summary>The Commander arriving at the first beat's system.</summary>
    private static void Arrive(AdventureBook book)
    {
        Assert.True(JournalEvent.TryParse(
            """{ "timestamp":"2026-08-22T19:30:00Z", "event":"FSDJump", "StarSystem":"Ossen's Lantern", "SystemAddress":1 }""",
            NullLogger.Instance,
            out var jump));

        book.Observe(jump!, "F1");
    }

    private static AdventureTold Beat(string text) => new()
    {
        Kind = AdventureToldKind.Beat,
        Text = text,
        At = Now,
        Beat = 0,
        Title = "The Lantern",
        Trigger = "arrive at Ossen's Lantern",
    };

    /// <summary>The root card says where the story is, how far through it is, and what to do next.</summary>
    [AvaloniaFact]
    public void TheRootDrawsCardsWithTheStepAndTheNextTrigger()
    {
        var (panel, _, _) = Open(Story(Now.AddHours(-1)), Story(null, AdventureSource.Generated) with { Key = "draft", Name = "The Draft" });

        var drawn = Drawn(panel);

        Assert.Contains(drawn, text => text.Contains("THE LANTERN ROUTE"));
        Assert.Contains(drawn, text => text.Contains("YOURS") && text.Contains("LANTERN"));
        Assert.Contains(drawn, text => text.Contains("WRITTEN BY ARCHIVIST") && text.Contains("NOT BEGUN"));
        Assert.Contains(drawn, text => text.Contains("OBJECTIVE 1 OF 2"));
        Assert.Contains(drawn, text => text.Contains("Next: arrive at Ossen's Lantern"));

        // A chapter that is not begun has no step.
        Assert.DoesNotContain(drawn, text => text.Contains("THE DRAFT") && text.Contains("STEP"));
    }

    /// <summary>A story that is no longer under way draws no card, and the root has no list of them.</summary>
    [AvaloniaFact]
    public void AStoryNoLongerUnderWayDrawsNoCard()
    {
        var (panel, book, _) = Open(
            Story(Now.AddHours(-1)) with { Key = "abandoned", Name = "The Abandoned Route", AbandonedAt = Now },
            Story(Now.AddHours(-1)),
            Story(Now.AddHours(-1)) with
            {
                Key = "live",
                Name = "The Live Route",
                Beats = [new AdventureBeat { Title = "Elsewhere", Function = "setup", Trigger = new AdventureTrigger { Kind = TriggerKind.Arrive, SystemAddress = 99, System = "Elsewhere" }, Line = "Not yet." }],
            });

        // Arriving then docking finishes The Lantern Route; The Live Route waits for a system never reached.
        Arrive(book);
        Assert.True(JournalEvent.TryParse(
            """{ "timestamp":"2026-08-22T19:40:00Z", "event":"Docked", "StationName":"Maren Anchorage", "StarSystem":"Dyson's Hollow", "MarketID":2 }""",
            NullLogger.Instance,
            out var docked));
        book.Observe(docked!, "F1");

        panel.Nav.ToRoot();
        Dispatcher.UIThread.RunJobs();

        var drawn = Drawn(panel);

        Assert.Contains(drawn, text => text.Contains("THE LIVE ROUTE"));
        Assert.DoesNotContain(drawn, text => text.Contains("THE LANTERN ROUTE"));
        Assert.DoesNotContain(drawn, text => text.Contains("ABANDONED ROUTE", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(
            panel.GetVisualDescendants().OfType<Button>(),
            button => (button.Content as string)?.Contains("set aside", StringComparison.OrdinalIgnoreCase) == true);
    }

    /// <summary>With every story finished or abandoned, the root says none is under way rather than drawing nothing.</summary>
    [AvaloniaFact]
    public void WithNoStoryUnderWayTheRootSaysSo()
    {
        var (panel, _, _) = Open(Story(Now.AddHours(-1)) with { AbandonedAt = Now });

        var drawn = Drawn(panel);

        Assert.Contains("No stories under way. Pick one under Catalogue.", drawn);
        Assert.DoesNotContain(drawn, text => text.Contains("THE LANTERN ROUTE"));
    }

    [AvaloniaFact]
    public void WithNoStoryAtAllTheRootSaysToPickOne()
    {
        var (panel, _, _) = Open();

        Assert.Contains("No stories yet. Pick one under Catalogue.", Drawn(panel));
    }

    /// <summary>An adventure outside a story, ended or not, is on no page: not Your story, and not the mini panel.</summary>
    [AvaloniaFact]
    public void AnAdventureOutsideAStoryIsNotShown()
    {
        var (panel, book, _) = Open(Story(Now.AddHours(-1), AdventureSource.Generated) with { StoryId = null });

        Assert.DoesNotContain(Drawn(panel), text => text.Contains("THE LANTERN ROUTE"));

        Assert.Equal(1, book.EndShortStories(Now));
        Dispatcher.UIThread.RunJobs();

        Assert.DoesNotContain(Drawn(panel), text => text.Contains("THE LANTERN ROUTE"));

        panel.Mode = PanelMode.Mini;
        Dispatcher.UIThread.RunJobs();

        Assert.DoesNotContain(Visible(panel), text => text.Contains("THE LANTERN ROUTE") || text.Contains("Ossen's Lantern"));
        Assert.Contains(Visible(panel), text => text.Contains("No story under way."));
    }

    /// <summary>A switch position can still name the Short Story sub-tab, which no page answers to.</summary>
    [AvaloniaFact]
    public void ThePageOfTheRemovedShortStoryTabOpensNothingAndLeavesThePageShown()
    {
        var (panel, _, _) = Open(Story(Now.AddHours(-1)));
        var trail = panel.Nav.Trail.Select(crumb => crumb.Key).ToList();

        Assert.DoesNotContain(panel.Nav.Roots(PanelTab.Stories), root => root.Key == "adventure.ask");
        Assert.False(panel.Nav.Show("adventure.ask"));
        Assert.Equal(PanelTab.Stories, panel.Tab);
        Assert.Equal(trail, panel.Nav.Trail.Select(crumb => crumb.Key));
    }

    [AvaloniaFact]
    public void TheReadingLevelShowsTheStorySoFarAndNothingAhead()
    {
        var (panel, book, _) = Open(Story(Now.AddHours(-1)));

        Assert.True(JournalEvent.TryParse(
            """{ "timestamp":"2026-08-22T19:30:00Z", "event":"FSDJump", "StarSystem":"Ossen's Lantern", "SystemAddress":1 }""",
            NullLogger.Instance,
            out var jump));

        book.Observe(jump!, "F1");

        // Observing writes nothing, so the root redraws when it is shown again.
        panel.Nav.ToRoot();
        Dispatcher.UIThread.RunJobs();
        panel.Nav.SelectRoot(AdventuresPage.RootKey);
        Dispatcher.UIThread.RunJobs();

        var drawn = Drawn(panel);

        Assert.Contains(drawn, text => text.Contains("Scoop here."));
        Assert.Contains(drawn, text => text.Contains("Objective 2 of 2"));

 // What to do next, headed "Next" and phrased as an instruction.
        Assert.Contains(drawn, text => text == "NEXT");
        Assert.Contains(drawn, text => text.Contains("Dock at Maren Anchorage in Dyson's Hollow."));

        Assert.DoesNotContain(drawn, text => text.Contains("To one name."));
        Assert.DoesNotContain(drawn, text => text.Contains("Forty kilometres"));
        Assert.DoesNotContain(panel.GetVisualDescendants().OfType<Button>(), button => Equals(button.Content, "Abandon"));
    }

    [AvaloniaFact]
    public void BeginFromTheReadingLevelStampsTheStory()
    {
        var (panel, book, said) = Open(Story(null));

        Dispatcher.UIThread.RunJobs();

        var begin = panel.GetVisualDescendants().OfType<Button>().Single(button => Equals(button.Content, "Begin"));
        begin.Command?.Execute(null);
        begin.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(Now, book.Store.Find("F1", "the-lantern-route")?.AcceptedAt);
        Assert.Empty(said);

        // The opening is the callout's to say, on the next tick, in the core's voice.
        Assert.True(Assert.Single(book.Drain()).IsOpening);
    }

    /// <summary>
    /// The reading level shows what was actually said, not the authored line — and the trigger beside
 /// it is in the highlight colour.
    /// </summary>
    [AvaloniaFact]
    public void TheReadingLevelShowsWhatWasSaidWithTheTriggerHighlighted()
    {
        var (panel, book, _) = Open(Story(Now.AddHours(-1)));

        Arrive(book);
        book.Told("F1", "the-lantern-route", Beat("The lantern is still turning, and somebody is paying for it."));
        book.Told("F1", "the-lantern-route", new AdventureTold
        {
            Kind = AdventureToldKind.Aside,
            Asked = "Who keeps the lantern lit?",
            Text = "Nobody I can name yet. The bills are being paid from somewhere.",
            At = Now,
        });

        Dispatcher.UIThread.RunJobs();

        var drawn = Drawn(panel);

        // What was heard, in the core's voice — and the authored line it replaced is not drawn.
        Assert.Contains(drawn, text => text.Contains("The lantern is still turning"));
        Assert.DoesNotContain(drawn, text => text == "Scoop here.");

        // The aside, as an exchange rather than as a paragraph from nowhere.
        Assert.Contains(drawn, text => text.Contains("Who keeps the lantern lit?"));
        Assert.Contains(drawn, text => text.Contains("The bills are being paid"));

        var accent = panel.FindResource(D47.App.Theming.ThemeManager.AKey);
        var body = panel.FindResource(D47.App.Theming.ThemeManager.WhiteKey);

        var trigger = panel.GetVisualDescendants().OfType<TextBlock>()
            .Single(block => block.Text == "Arrive at Ossen's Lantern.");

        Assert.NotEqual(accent, body);
        Assert.Equal(accent, trigger.Foreground);
    }

 /// <summary>The wait, drawn.</summary>
    [AvaloniaFact]
    public void TheTabShowsThatD47IsComposingUntilTheLineArrives()
    {
        var (panel, book, _) = Open(Story(Now.AddHours(-1)));

        Assert.Empty(Pulses(panel));

        Arrive(book);
        Dispatcher.UIThread.RunJobs();

        Assert.NotEmpty(Pulses(panel));

        // Driven by the tick rather than by a timer of its own, and accurate about whether the frame moved —
        // the headset sets its dirty flag from this, and a flag held true every frame is what made the panel
        // flicker the last time something set one unconditionally.
        Assert.True(panel.TickWaiting());
        Assert.True(panel.TickWaiting());
        Assert.False(panel.TickWaiting());
        Assert.True(panel.TickWaiting());

        book.Told("F1", "the-lantern-route", Beat("The lantern is still turning."));
        Dispatcher.UIThread.RunJobs();

        Assert.Empty(Pulses(panel));
        Assert.True(panel.TickWaiting());
        Assert.False(panel.TickWaiting());
    }

    /// <summary>
    /// Mini reads the tab the panel is on: the title line, what to do next, then what was told, newest first;
    /// the premise, the Done row and a quoted last line are not drawn.
    /// </summary>
    [AvaloniaFact]
    public void TheMiniPanelShowsTheStoryAtAGlance()
    {
        var (panel, book, _) = Open(Story(Now.AddHours(-1)));

        Arrive(book);
        book.Told("F1", "the-lantern-route", Beat("The lantern is still turning."));
        book.Told("F1", "the-lantern-route", new AdventureTold
        {
            Kind = AdventureToldKind.Aside,
            Asked = "Who keeps the lantern lit?",
            Text = "Nobody I can name yet.",
            At = Now.AddMinutes(5),
        });

        panel.Mode = PanelMode.Mini;
        Dispatcher.UIThread.RunJobs();

        var drawn = Visible(panel);

        Assert.Contains(drawn, text => text == "THE LANTERN ROUTE ·\u00A0Objective\u00A02\u00A0of\u00A02");

        var title = Top(panel, "THE LANTERN ROUTE ·\u00A0Objective\u00A02\u00A0of\u00A02");
        var next = Top(panel, "Next: Dock at Maren Anchorage in Dyson's Hollow.");
        var newest = Top(panel, "Nobody I can name yet.");
        var older = Top(panel, "The lantern is still turning.");

        Assert.True(title < next, "the title line is above the objective");
        Assert.True(next < newest, "the objective is above the newest told entry");
        Assert.True(newest < older, "the newest told entry is above the older one");

        Assert.DoesNotContain(drawn, text => text.Contains("An outpost abandoned in 3302"));
        Assert.DoesNotContain(drawn, text => text.StartsWith("Done:", StringComparison.Ordinal));
        Assert.DoesNotContain(drawn, text => text.StartsWith('“'));
        Assert.DoesNotContain(panel.GetVisualDescendants().OfType<CheckBox>(), box => box.IsEffectivelyVisible);

        // The spine's turn and its ending are withheld on every surface, this one included.
        Assert.DoesNotContain(drawn, text => text.Contains("Forty kilometres"));
        Assert.DoesNotContain(drawn, text => text.Contains("To one name."));

        // And the tab strip is still not there.
        Assert.DoesNotContain(drawn, text => text == "Adventures");
    }

    /// <summary>The top of the one visible block reading <paramref name="text"/>, in the panel's coordinates.</summary>
    private static double Top(PanelView panel, string text) =>
        panel.GetVisualDescendants().OfType<TextBlock>()
            .Single(block => block.IsEffectivelyVisible && Said(block) == text)
            .TranslatePoint(default, panel)!.Value.Y;

    /// <summary>
    /// Mini with no story under way says so, rather than drawing an empty pane that reads as a panel
    /// that failed to load.
    /// </summary>
    [AvaloniaFact]
    public void TheMiniPanelSaysWhenThereIsNoStory()
    {
        var (panel, _, _) = Open(Story(null, AdventureSource.Generated) with { Key = "draft", Name = "The Draft" });

        panel.Mode = PanelMode.Mini;
        Dispatcher.UIThread.RunJobs();

        Assert.Contains(Visible(panel), text => text.Contains("No story under way."));
    }
}
