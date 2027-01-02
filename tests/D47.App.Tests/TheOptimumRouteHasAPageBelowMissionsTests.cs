using System.Globalization;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D47.App.Controls;
using D47.App.Panel;
using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Interface;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace D47.App.Tests;

/// <summary>Commander › Missions › Optimum route, and the button on Missions that works it out.</summary>
public class TheOptimumRouteHasAPageBelowMissionsTests
{
    private const string Fid = "F1";

    private static readonly DateTimeOffset Now = new(2026, 12, 5, 21, 20, 0, TimeSpan.Zero);

    private static readonly DateTimeOffset WorkedOut = Now.AddMinutes(-6);

    private static string At(TimeSpan offset) => (Now + offset).ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);

    private static (TimeSpan, string) Accept(int id, string name, string title, string system, string station, TimeSpan left) =>
        (TimeSpan.FromHours(-5), $$"""{"event":"MissionAccepted","MissionID":{{id}},"Name":"{{name}}","LocalisedName":"{{title}}","Faction":"F","DestinationSystem":"{{system}}","DestinationStation":"{{station}}","Reward":486000,"Expiry":"{{At(left)}}"}""");

    private static readonly (TimeSpan At, string Json)[] Board =
    [
        (TimeSpan.FromHours(-7), """{"event":"Missions","Active":[{"MissionID":7,"Name":"Mission_Salvage_Planet","PassengerMission":false,"Expires":400000}],"Failed":[],"Complete":[]}"""),
        Accept(1, "Mission_Collect", "Source 48 units of Tea", "Ross 1057", "Mackenzie Relay", new TimeSpan(1, 4, 0, 0)),
        Accept(2, "Mission_Collect", "Source 40 units of Fish", "Ross 1057", "Mackenzie Relay", TimeSpan.FromMinutes(16)),
        Accept(3, "Mission_Massacre", "Massacre Crimson State pirates", "LP 98-132", "Hill Port", new TimeSpan(2, 11, 0, 0)),
        Accept(4, "Mission_Courier", "Courier data to Hahn Gateway", "Kremainn", "Hahn Gateway", TimeSpan.FromMinutes(52)),
        Accept(5, "Mission_Courier", "Courier data to Ray Gateway", "Diaguandri", "Ray Gateway", TimeSpan.FromHours(3)),
        Accept(6, "Mission_Collect", "Source 30 units of Progenitor Cells", "Diaguandri", "Ray Gateway", new TimeSpan(1, 9, 0, 0)),
        (TimeSpan.FromMinutes(-10), """{"event":"Location","StarSystem":"Kremainn","Docked":false}"""),
    ];

    private static CommanderGameState State(params (TimeSpan, string)[] events) => JournalScript.Timed(Now, Fid, "Fixture", events);

    private static MissionWorkLine Buy(string commodity, int tonnes, int price) =>
        new(MissionWork.Buy, null, null) { Symbol = commodity.ToLowerInvariant(), Commodity = commodity, Tonnes = tonnes, UnitPrice = price };

    private static MissionWorkLine HandIn(long id, string title, string? commodity = null, int tonnes = 0, int owed = 0) =>
        new(MissionWork.HandIn, id, title) { Symbol = commodity?.ToLowerInvariant(), Commodity = commodity, Tonnes = tonnes, Owed = owed };

    private static MissionRoutePlan Plan() => new()
    {
        WorkedOutAt = WorkedOut,
        From = "Diaguandri",
        Missions = 7,
        FreeHold = 64,
        Stops =
        [
            new("Diaguandri", "Ray Gateway", 0, [HandIn(5, "Courier data to Ray Gateway") with { Done = true }]),
            new("Kremainn", "Hahn Gateway", 12.1, [HandIn(4, "Courier data to Hahn Gateway") with { Done = true }]),
            new("LTT 8740", "Fisher Station", 8.4, [Buy("Tea", 48, 1500), Buy("Fish", 16, 450)]),
            new("Ross 1057", "Mackenzie Relay", 14, [HandIn(1, "Source 48 units of Tea", "Tea", 48, 48), HandIn(2, "Source 40 units of Fish", "Fish", 16, 40)]),
            new("LTT 8740", "Fisher Station", 14, [Buy("Fish", 24, 450)]),
            new("Ross 1057", "Mackenzie Relay", 14, [HandIn(2, "Source 40 units of Fish", "Fish", 24, 24)]),
            new("LP 98-132", null, 9.5, [new(MissionWork.GoTo, 3, "Massacre Crimson State pirates")]),
            new("Diaguandri", "Ray Gateway", 20, [HandIn(3, "Massacre Crimson State pirates")]),
        ],
        Late = [new(2, "Source 40 units of Fish")],
        LeftOut =
        [
            new(6, "Source 30 units of Progenitor Cells", MissionGap.NotSold),
            new(7, "Mission_Salvage_Planet", MissionGap.NoAccept),
        ],
        Short = [new(6, "Source 30 units of Progenitor Cells", "Progenitor Cells", 30, MissionGap.NotSold)],
        OwnWork = [new(3, "Massacre Crimson State pirates")],
    };

    private sealed class Rig
    {
        public Rig(CommanderGameState state, MissionRoutePlan? stored = null, bool headset = false)
        {
            Routes = new MissionRouteBook("mission-route.json", new MemoryFileSystem(), NullLogger<MissionRouteBook>.Instance, () => Fid);

            if (stored is not null)
            {
                Routes.Record(stored, Fid);
            }

            Answer = _ =>
            {
                Routes.Record(Plan() with { WorkedOutAt = Now }, Fid);
                return Task.FromResult(ToolResult.Ok("Said aloud.") with { Page = PageRef.MissionRoute });
            };

            Panel = new PanelView { DataContext = new PanelViewModel() };

            if (headset)
            {
                Panel.Classes.Add("headset");
            }

            Panel.EnableChecklist(TestSurface.Checklists(TestSurface.MemoryFolder("d47-mission-route-page")));
            Panel.EnableMissions(() => state, () => Now, Registry(), _ => Task.FromResult(true), Routes);

            Window = new Window { Content = Panel, Width = headset ? 1024 : 1280, Height = headset ? 640 : 1500 };
            Window.Show();
            Panel.Tab = PanelTab.Commander;
            Panel.Nav.SelectRoot(PanelTab.Commander, MissionsPage.RootKey);
            Dispatcher.UIThread.RunJobs();
        }

        public PanelView Panel { get; }

        public Window Window { get; }

        public MissionRouteBook Routes { get; }

        public List<string> Plotted { get; } = [];

        public List<ToolArguments> Asked { get; } = [];

        public Func<CancellationToken, Task<ToolResult>> Answer { get; set; }

        public string Leaf => Panel.Nav.Trail[^1].Key;

        private CapabilityRegistry Registry() => CapabilityRegistry.Build(
        [
            new CapabilityDescriptor
            {
                Id = "fixture",
                Group = "Ship",
                Name = "Fixture",
                Summary = "Routes and plots.",
                Tools =
                [
                    new ToolDefinition
                    {
                        Name = MissionsCapability.Tool,
                        Description = "Routes.",
                        Parameters = [ToolParameter.Flag("route", "Route.")],
                        Handler = (arguments, token) =>
                        {
                            Asked.Add(arguments);
                            return Answer(token);
                        },
                    },
                    new ToolDefinition
                    {
                        Name = MissionsPage.PlotTool,
                        Description = "Plots.",
                        Protected = true,
                        Parameters = [ToolParameter.Text("system", "System.", required: true)],
                        Handler = (arguments, _) =>
                        {
                            Plotted.Add(arguments.TryGetString("system", out var system) ? system : string.Empty);
                            return Task.FromResult(ToolResult.Ok($"{system} is on your clipboard."));
                        },
                    },
                ],
            },
        ]);

        public Rig OpenRoute()
        {
            Press("Open the route");
            return this;
        }

        public Button? Find(string word) => Panel.GetVisualDescendants().OfType<Button>()
            .FirstOrDefault(button => Equals(button.Content, word) && button.IsEffectivelyVisible);

        public void Press(string word)
        {
            Find(word)!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
        }

        public bool Shows(string text) => Panel.GetVisualDescendants().OfType<TextBlock>()
            .Any(block => block.IsEffectivelyVisible && (block.Inlines is { Count: > 0 } inlines ? inlines.Text : block.Text)?.Contains(text, StringComparison.Ordinal) == true);

        /// <summary>Ticks the panel until <paramref name="done"/> holds.</summary>
        public async Task Until(Func<bool> done)
        {
            for (var tries = 0; !done(); tries++)
            {
                Assert.True(tries < 500, "The panel never got there.");
                await Task.Delay(10, TestContext.Current.CancellationToken);
                Panel.TickCommander();
                Dispatcher.UIThread.RunJobs();
            }
        }
    }

    private static JournalEvent Bought(string commodity, int count) => JournalScript.Parse(
        $$"""{"timestamp":"{{At(TimeSpan.FromMinutes(1))}}","event":"MarketBuy","Type":"{{commodity}}","Count":{{count}}}""");

    [AvaloniaFact]
    public async Task TheButtonAsksWhatThePhraseAsksAndOpensTheRoute()
    {
        var rig = new Rig(State(Board));
        Assert.True(rig.Shows("One flying order for your missions, from Kremainn."));

        rig.Press("Optimum route");
        await rig.Until(() => rig.Leaf == MissionRoutePage.PageKey);

        var phrase = MissionsCapability.Create(() => null, () => Now).Tools.Single(tool => tool.Name == MissionsCapability.Tool)
            .Commands.Single(command => command.Phrase == "optimum route for missions");
        Assert.Equal(phrase.Arguments, Assert.Single(rig.Asked).Values);
        Assert.True(rig.Shows("Fisher Station"));
        Assert.False(rig.Shows("Said aloud."));

        rig.Window.Close();
    }

    [AvaloniaFact]
    public void TheVoiceAnswersPageOpensBelowMissions()
    {
        var rig = new Rig(State(Board), Plan());
        rig.Panel.Nav.Select(PanelTab.Transcript);

        PageTrail.OpenEverywhere(PageRef.MissionRoute, [(rig.Panel.Nav, action => action(), null, null)], () => []);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal([MissionsPage.RootKey, MissionRoutePage.PageKey], rig.Panel.Nav.Trail.Select(crumb => crumb.Key));
        Assert.True(rig.Shows("NEXT STOP"));

        rig.Window.Close();
    }

    [AvaloniaFact]
    public async Task CancelStopsTheLookupAndKeepsTheStoredRoute()
    {
        var rig = new Rig(State(Board), Plan()).OpenRoute();
        var kept = rig.Routes.For();
        var stopped = false;
        rig.Answer = async token =>
        {
            try
            {
                await Task.Delay(Timeout.Infinite, token);
            }
            finally
            {
                stopped = true;
            }

            return ToolResult.Ok(string.Empty);
        };

        rig.Press("Work it out again");
        Assert.False(rig.Find("Work it out again")!.IsEnabled);
        await rig.Until(() => rig.Shows("Looking up markets and systems for 7 missions…"));

        rig.Press("Cancel");
        await rig.Until(() => rig.Find("Cancel") is null);

        Assert.True(stopped);
        Assert.Same(kept, rig.Routes.For());
        Assert.False(rig.Shows("ROUTE NOT WORKED OUT"));
        Assert.True(rig.Find("Work it out again")!.IsEnabled);

        rig.Window.Close();
    }

    [AvaloniaFact]
    public async Task ALookupWithNoAnswerSaysSoOnTheMissionsPage()
    {
        var rig = new Rig(State(Board)) { Answer = _ => throw new OperationCanceledException() };

        rig.Press("Optimum route");
        await rig.Until(() => rig.Shows("ROUTE NOT WORKED OUT"));

        Assert.True(rig.Shows("The lookup did not answer in time. Press Optimum route to ask again."));
        Assert.Equal(MissionsPage.RootKey, rig.Leaf);
        rig.Window.SaveFrame("mission-route-button-failed.png");

        rig.Window.Close();
    }

    [AvaloniaFact]
    public async Task ARouteAskedForAfterLeavingMissionsDoesNotMoveThePanel()
    {
        var rig = new Rig(State(Board));
        var answer = new TaskCompletionSource<ToolResult>();
        rig.Answer = _ => answer.Task;
        rig.Press("Optimum route");
        rig.Panel.Nav.Select(PanelTab.Transcript);

        rig.Routes.Record(Plan(), Fid);
        answer.SetResult(ToolResult.Ok(string.Empty) with { Page = PageRef.MissionRoute });

        // Longer than the wait mark is kept up, after which the lookup has ended.
        for (var beat = 0; beat < 100; beat++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
            Dispatcher.UIThread.RunJobs();
        }

        Assert.Equal(PanelTab.Transcript, rig.Panel.Nav.Tab);
        rig.Panel.Nav.Select(PanelTab.Commander);
        rig.Panel.TickCommander();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(MissionsPage.RootKey, rig.Leaf);
        Assert.NotNull(rig.Find("Open the route"));

        rig.Window.Close();
    }

    [AvaloniaFact]
    public void AStopIsMarkedDoneWhileThePageIsOpen()
    {
        var rig = new Rig(State(Board), Plan()).OpenRoute();
        Assert.True(rig.Shows("2 of 8"));

        rig.Routes.Apply([Bought("tea", 48), Bought("fish", 16)], Fid);
        Assert.True(rig.Panel.TickCommander());
        Dispatcher.UIThread.RunJobs();

        Assert.True(rig.Shows("3 of 8"));
        Assert.True(rig.Shows("stop 4 · Ross 1057 · 14.0 LY"));
        Assert.False(rig.Panel.TickCommander());

        rig.Window.Close();
    }

    [AvaloniaFact]
    public void PlotNextStopAndARowsPlotGoThroughPlotCourse()
    {
        var rig = new Rig(State(Board), Plan()).OpenRoute();

        rig.Press("Plot next stop");
        rig.Panel.GetVisualDescendants().OfType<Button>()
            .Single(button => Avalonia.Automation.AutomationProperties.GetName(button) == "Plot LP 98-132")
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(["LTT 8740", "LP 98-132"], rig.Plotted);
        Assert.True(rig.Shows("LP 98-132 is on your clipboard."));

        rig.Window.Close();
    }

    [AvaloniaFact]
    public void TheStopTheCommanderIsInHasNoButtons()
    {
        var rig = new Rig(
            State([.. Board, (TimeSpan.FromMinutes(-1), """{"event":"Location","StarSystem":"LTT 8740","Docked":false}""")]), Plan()).OpenRoute();

        Assert.True(rig.Shows("YOU ARE HERE"));
        Assert.DoesNotContain(
            rig.Panel.GetVisualDescendants().OfType<Button>(),
            button => Avalonia.Automation.AutomationProperties.GetName(button) == "Plot LTT 8740");
        Assert.False(rig.Find("Plot next stop")!.IsEnabled);
        rig.Window.SaveFrame("mission-route-here.png");

        rig.Window.Close();
    }

    [AvaloniaFact]
    public void WithNoMissionsThereIsNoButton()
    {
        var rig = new Rig(State());

        Assert.Null(rig.Find("Optimum route"));
        Assert.True(rig.Shows(MissionsPage.Nothing));

        rig.Window.Close();
    }

    [AvaloniaFact]
    public void WithNoMissionThatNamesAPlaceTheButtonIsDisabled()
    {
        var rig = new Rig(State(Board[0]));

        Assert.False(rig.Find("Optimum route")!.IsEnabled);
        Assert.True(rig.Shows("None of your missions names a place to go."));

        rig.Window.Close();
    }

    [AvaloniaFact]
    public void TheHeadsetShowsTwentyFiveStopsAtATimeFromTheNextOne()
    {
        var stops = Enumerable.Range(1, 30)
            .Select(n => new MissionRouteStop($"System {n}", "Port", 1, [HandIn(1, "Source 48 units of Tea") with { Done = n < 28 }]))
            .ToList();
        var rig = new Rig(State(Board), Plan() with { Stops = stops }, headset: true).OpenRoute();

        TextBlock Readout() => rig.Panel.GetVisualDescendants().OfType<TextBlock>().Single(block => block.Name == MissionRoutePage.PageReadoutName);
        Assert.Equal("26–30 of 30", Readout().Text);

        rig.Press("◄ PREVIOUS");
        Assert.Equal("1–25 of 30", Readout().Text);

        rig.Window.Close();
    }

    /// <summary>The work row that shows the title, as its text blocks left to right.</summary>
    private static List<TextBlock> Line(Rig rig, string title) =>
    [
        .. rig.Panel.GetVisualDescendants().OfType<TextBlock>()
            .First(block => block.Text == title && block.IsEffectivelyVisible && block.Parent is WrapPanel)
            .GetVisualAncestors().OfType<Grid>().First()
            .GetVisualDescendants().OfType<TextBlock>(),
    ];

    private static Avalonia.Media.Color InkOf(TextBlock block) => Assert.IsAssignableFrom<Avalonia.Media.ISolidColorBrush>(block.Foreground).Color;

    private static JournalEvent Delivered(int id, string commodity, int count) => JournalScript.Parse(
        $$"""{"timestamp":"{{At(TimeSpan.FromMinutes(1))}}","event":"CargoDepot","MissionID":{{id}},"UpdateType":"Deliver","CargoType":"{{commodity}}","Count":{{count}}}""");

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ALineDoneAtAStopThatIsNotIsGreyAndSaysDone(bool headset)
    {
        using var look = AppLook.Put();
        var rig = new Rig(State(Board), Plan(), headset).OpenRoute();
        var before = Line(rig, "Tea");
        Assert.Equal(["BUY", "Tea", "48 t", "1,500 CR/t"], before.Select(block => block.Text));
        Assert.NotEqual(InkOf(before[1]), InkOf(before[2]));
        var open = before.Select(InkOf).ToList();

        rig.Routes.Apply([Bought("tea", 48)], Fid);
        rig.Panel.TickCommander();
        Dispatcher.UIThread.RunJobs();

        var after = Line(rig, "Tea");
        Assert.Equal(["BUY", "Tea", "✓ DONE", "48 t", "1,500 CR/t"], after.Select(block => block.Text));
        Assert.Single(after.Where((_, index) => index != 2).Select(InkOf).Distinct());
        Assert.NotEqual(InkOf(after[0]), InkOf(after[2]));
        Assert.Equal(open, Line(rig, "Fish").Select(InkOf));

        rig.Window.Close();
    }

    [AvaloniaFact]
    public void ALateMissionsLineSaysPartDoneThenDoneAndNoLongerLate()
    {
        using var look = AppLook.Put();
        const string Title = "Source 40 units of Fish";
        MissionRouteStop both = new(
            "Ross 1057", "Mackenzie Relay", 14, [HandIn(2, Title, "Fish", 40, 40), HandIn(1, "Source 48 units of Tea", "Tea", 48, 48)]);
        var rig = new Rig(State(Board), Plan() with { Stops = [both] }).OpenRoute();
        Assert.Equal(["HAND IN", Title, "EXPECTED LATE", "40 t", "0h 16m left"], Line(rig, Title).Select(block => block.Text));

        rig.Routes.Apply([Delivered(2, "fish", 16)], Fid);
        rig.Panel.TickCommander();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(["HAND IN", Title, "PART DONE", "EXPECTED LATE", "16 of 40 t", "0h 16m left"], Line(rig, Title).Select(block => block.Text));

        rig.Routes.Apply([Delivered(2, "fish", 24)], Fid);
        rig.Panel.TickCommander();
        Dispatcher.UIThread.RunJobs();
        var done = Line(rig, Title);
        Assert.Equal(["HAND IN", Title, "✓ DONE", "40 t", "0h 16m left"], done.Select(block => block.Text));
        Assert.Equal(InkOf(done[0]), InkOf(done[^1]));

        rig.Window.Close();
    }

    /// <summary>A route that does not cover all of mission 2's cargo, with mission 3's hand-in and the jump range not known.</summary>
    private static MissionRoutePlan Incomplete()
    {
        var plan = Plan();

        return plan with
        {
            Stops =
            [
                .. plan.Stops.Take(3),
                new("Ross 1057", "Mackenzie Relay", 14, [HandIn(1, "Source 48 units of Tea", "Tea", 48, 48), HandIn(2, "Source 40 units of Fish", "Fish", 28, 40)]),
                new("LP 98-132", null, 9.5, [new(MissionWork.GoTo, 3, "Massacre Crimson State pirates")]),
            ],
            Late = [],
            Short = [.. plan.Short, new(2, "Source 40 units of Fish", "Fish", 12, MissionGap.NotEnoughSold)],
            NoHandIn = [new(3, "Massacre Crimson State pirates")],
            AllowsForExpiry = false,
        };
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void CargoNotCoveredAndAnUnknownHandInAreSaidUnderTheMissionsLastLine(bool headset)
    {
        using var look = AppLook.Put();
        var rig = new Rig(State(Board), Incomplete(), headset).OpenRoute();

        List<string?> Under(string title)
        {
            var row = Line(rig, title)[0].GetVisualAncestors().OfType<Grid>().First();

            return [.. Assert.IsType<StackPanel>(row.Parent).Children.SkipWhile(child => child != row).Skip(1).Select(child => (child as TextBlock)?.Text)];
        }

        Assert.Equal(["The markets in range do not have enough Fish. 12 t short."], Under("Source 40 units of Fish"));
        Assert.Equal(["The journal has not shown which station to return to."], Under("Massacre Crimson State pirates"));
        Assert.True(rig.Shows("D47 doesn't know your ship's jump range, so the order does not allow for expiry."));

        rig.Routes.Apply([Bought("tea", 48), Bought("fish", 6)], Fid);
        rig.Panel.TickCommander();
        Dispatcher.UIThread.RunJobs();
        rig.Window.SaveFrame($"mission-route-incomplete-{(headset ? "headset" : "window")}.png");

        if (headset)
        {
            Line(rig, "Massacre Crimson State pirates")[0].BringIntoView();
            Dispatcher.UIThread.RunJobs();
            rig.Window.SaveFrame("mission-route-incomplete-headset-scrolled.png");
        }

        rig.Window.Close();
    }

    private static MissionRoute Route(MissionRoutePlan plan) => new() { FrontierId = Fid, Plan = plan };

    [Fact]
    public void TheHeaderCountsStopsDistanceAndLateMissions() =>
        Assert.Equal("8 stops, 2 done. 79.9 ly left. 1 mission expected late.", MissionRouteModel.Summary(Route(Plan())));

    [Fact]
    public void TheHintSaysWhyStationsAreVisitedTwice()
    {
        var said = MissionRouteModel.Provenance(Route(Plan()), Now);

        Assert.EndsWith(
            "from Diaguandri. Your hold has 64 t free and the cargo is 88 t, so two stations are visited twice. Time spent on a mission's own work is not counted.",
            said);
        Assert.DoesNotContain("visited", MissionRouteModel.Provenance(Route(Plan() with { FreeHold = 88 }), Now));
    }

    [Fact]
    public void AShorterOrderMayExistOnlyWhenNotEveryOrderWasCompared()
    {
        Assert.Contains("shorter order may exist", MissionRouteModel.Provenance(Route(Plan() with { Exact = false }), Now));
        Assert.DoesNotContain("shorter order", MissionRouteModel.Provenance(Route(Plan() with { Exact = false, Measured = false }), Now));
    }

    [Fact]
    public void TheHintSaysTheOrderIgnoresExpiryOnlyWhenTheJumpRangeIsTheReason()
    {
        const string Said = "D47 doesn't know your ship's jump range, so the order does not allow for expiry.";

        Assert.EndsWith(Said, MissionRouteModel.Provenance(Route(Plan() with { AllowsForExpiry = false }), Now));
        Assert.DoesNotContain("expiry", MissionRouteModel.Provenance(Route(Plan()), Now));
        Assert.DoesNotContain("expiry", MissionRouteModel.Provenance(Route(Plan() with { AllowsForExpiry = false, Measured = false }), Now));
    }

    [Fact]
    public void TheTonnesCountWhatIsDoneOutOfTheVisitsOwn()
    {
        var visit = HandIn(2, "Source 40 units of Fish", "Fish", 16, 40);

        Assert.Equal("16 of 40 t", MissionRouteModel.TonnesOf(visit));
        Assert.Equal("6 of 16 t", MissionRouteModel.TonnesOf(visit with { DoneTonnes = 6 }));
        Assert.Equal("16 of 40 t", MissionRouteModel.TonnesOf(visit with { DoneTonnes = 16, Done = true }));
        Assert.Equal("16 of 48 t", MissionRouteModel.TonnesOf(Buy("Tea", 48, 1500) with { DoneTonnes = 16 }));
    }

    private static IEnumerable<(int Stop, string Said)> Missing(MissionRoutePlan plan, MissionBoard board) =>
        plan.Stops.SelectMany((stop, index) => stop.Work
            .SelectMany(line => MissionRouteModel.MissingFrom(Route(plan), index, line, board))
            .Select(said => (index, said)));

    [Theory]
    [InlineData(MissionGap.NotEnoughSold, "The markets in range do not have enough Fish. 12 t short.")]
    [InlineData(MissionGap.NotSold, "No market in range sells Fish. 12 t short.")]
    [InlineData(MissionGap.NoFreeHold, "Your hold is full, so there is no room for more Fish. 12 t short.")]
    [InlineData(MissionGap.NoLoadingStation, "The journal has not shown which station to load Fish at. 12 t short.")]
    [InlineData(MissionGap.MarketsUnavailable, null)]
    public void CargoNotCoveredIsNamedOnceWithItsTonnesAndWhy(MissionGap reason, string? said)
    {
        var plan = Plan() with { Short = [new(2, "Source 40 units of Fish", "Fish", 12, reason)] };
        (int, string)[] expected = said is null ? [] : [(5, said)];

        Assert.Equal(expected, Missing(plan, State(Board).Missions));
    }

    [Fact]
    public void TheHandInIsSaidAfterTheCargoAndNotOnceTheJournalHasShownIt()
    {
        const string Short = "No market in range sells Fish. 12 t short.";
        var plan = Plan() with
        {
            Short = [new(2, "Source 40 units of Fish", "Fish", 12, MissionGap.NotSold)],
            NoHandIn = [new(2, "Source 40 units of Fish")],
        };
        var redirected = State(
            [.. Board, (TimeSpan.FromMinutes(-1), """{"event":"MissionRedirected","MissionID":2,"NewDestinationSystem":"LTT 8740","NewDestinationStation":"Fisher Station"}""")]);

        Assert.Equal(
            [Short, "The journal has not shown which station to return to."],
            Missing(plan, State(Board).Missions).Select(entry => entry.Said));
        Assert.Equal([Short], Missing(plan, redirected.Missions).Select(entry => entry.Said));
        Assert.Empty(Missing(plan, MissionBoard.Empty));
        Assert.Empty(Missing(Plan(), State(Board).Missions));
    }

    [Fact]
    public void NoMoreThanTwoNoticesAreShownTheMostImportantFirst()
    {
        var board = State(Board).Missions;
        var plan = Plan() with
        {
            Measured = false,
            HoldRead = false,
            LeftOut = [new(6, "Source 30 units of Progenitor Cells", MissionGap.MarketsUnavailable)],
            Short = [new(6, "Source 30 units of Progenitor Cells", "Progenitor Cells", 30, MissionGap.MarketsUnavailable)],
        };

        string[] Labels(MissionRoute route) => [.. MissionRouteModel.Notices(route, board).Select(notice => notice.Label)];

        Assert.Equal(["Purchases missing", "Not the shortest order"], Labels(Route(plan) with { MissionsChanged = true }));
        Assert.Equal(["Your missions have changed", "1 mission expected late"], Labels(Route(Plan() with { HoldRead = false }) with { MissionsChanged = true }));
        Assert.Equal(["Hold not counted"], Labels(Route(Plan() with { HoldRead = false, Late = [] })));
    }

    [Fact]
    public void TheLateNoticeNamesTheMissionAndTheStopItMisses()
    {
        var notice = Assert.Single(MissionRouteModel.Notices(Route(Plan()), State(Board).Missions));

        Assert.Equal(NoticeLevel.Warning, notice.Level);
        Assert.Null(notice.Tile);
        Assert.Equal(
            "Source 40 units of Fish needs a second trip, and at 5 minutes a jump it expires before stop 6. It stays on the route.", notice.Text);
    }

    [Fact]
    public void TheChangedNoticeCountsMissionsAcceptedSince()
    {
        var plan = Plan() with { LeftOut = [] };

        Assert.Equal(
            "2 missions were accepted after this route was worked out. They are not on it.",
            MissionRouteModel.Notices(Route(plan) with { MissionsChanged = true }, State(Board).Missions)[0].Text);
    }

    [AvaloniaTheory]
    [InlineData(ThemeCatalog.Elite)]
    [InlineData(ThemeCatalog.Dark)]
    [InlineData(ThemeCatalog.Light)]
    [InlineData(ThemeCatalog.ElitePaletteId)]
    public void TheRouteIsCaptured(string theme)
    {
        using var look = AppLook.Put(theme);
        var rig = new Rig(State(Board), Plan());
        rig.Window.SaveFrame($"mission-route-button-flown-{theme}.png");

        rig.OpenRoute();
        rig.Window.SaveFrame($"mission-route-{theme}.png");

        rig.Window.Close();
    }

    [AvaloniaFact]
    public async Task TheHeadsetAndTheButtonsStatesAreCaptured()
    {
        using var look = AppLook.Put();
        var headset = new Rig(State(Board), Plan(), headset: true).OpenRoute();
        headset.Window.SaveFrame("mission-route-headset.png");
        headset.Window.Close();

        var rig = new Rig(State(Board));
        rig.Window.SaveFrame("mission-route-button-rest.png");
        rig.Answer = async token =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return ToolResult.Ok(string.Empty);
        };
        rig.Press("Optimum route");
        await rig.Until(() => rig.Shows("Looking up markets"));
        rig.Window.SaveFrame("mission-route-button-working.png");
        rig.Press("Cancel");
        await rig.Until(() => rig.Find("Cancel") is null);

        rig.Answer = _ => throw new OperationCanceledException();
        rig.Press("Optimum route");
        await rig.Until(() => rig.Shows("ROUTE NOT WORKED OUT"));
        rig.Window.SaveFrame("mission-route-button-failed-elite.png");
        rig.Window.Close();

        var stops = Plan().Stops.Select(stop => stop with { Distance = null }).ToList();
        var broken = new Rig(State(Board), Plan() with
        {
            Measured = false,
            Stops = stops,
            LeftOut = [new(6, "Source 30 units of Progenitor Cells", MissionGap.MarketsUnavailable)],
            Short = [new(6, "Source 30 units of Progenitor Cells", "Progenitor Cells", 30, MissionGap.MarketsUnavailable)],
        }).OpenRoute();
        broken.Window.SaveFrame("mission-route-lookups-failed.png");
        broken.Window.Close();

        var done = Plan().Stops.Select(stop => stop with { Work = [.. stop.Work.Select(line => line with { Done = true })] }).ToList();
        var flown = new Rig(State(Board), Plan());
        flown.OpenRoute();
        flown.Routes.Record(Plan() with { Stops = done, WorkedOutAt = Now }, Fid);
        flown.Panel.TickCommander();
        Assert.True(flown.Shows("✓ 8 of 8"));
        Assert.True(flown.Shows("None left"));
        flown.Window.SaveFrame("mission-route-all-done.png");
        flown.Window.Close();
    }
}
