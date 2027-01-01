using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using D47.App.Controls;
using D47.App.Theming;
using D47.Core.Adventures;
using D47.Core.Interface;
using D47.Core.Stories;

namespace D47.App.Panel;

/// <summary>The Stories tab (Phase 47).</summary>
public sealed class AdventuresPage : UserControl, IPageSummary, IPageChrome
{
    public Control? BarTool { get; }

    public string? HelpTopic => null;

    public string Summary => "Stories you fly, told by the core. Progress comes from your own journal.";

    event EventHandler? IPageSummary.SummaryChanged
    {
        add { }
        remove { }
    }

    public const string RootKey = "adventures";

    public const string RootName = "Your story";

    public const string ReadPrefix = "adventure.read.";

    public const string AskKey = "adventure.ask";

    public static NavCrumb AskCrumb => new(AskKey, "Short Story");

    /// <summary>The ask form for the next chapter of the finished adventure keyed after it.</summary>
    public const string NextPrefix = "adventure.next.";

    /// <summary>Whether a Stories-tab level is one Commander's page: a chapter, its next-chapter form or a story run.</summary>
    internal static bool BelongsToACommander(string key) =>
        key.StartsWith(ReadPrefix, StringComparison.Ordinal)
        || key.StartsWith(NextPrefix, StringComparison.Ordinal)
        || key.StartsWith(StoryRunPage.Prefix, StringComparison.Ordinal);

    private readonly AdventureSurface _surface;
    private readonly PanelNavigator _nav;
    private readonly PanelPrompts _prompts;
    private readonly Func<Func<string, Task<bool>>?>? _copy;
    private readonly ToldEntries _entries;
    private readonly bool _headset;

    private readonly StackPanel _list = new() { Spacing = 2 };
    private readonly Notice _problems = new() { IsVisible = false };

    private StoryBenchPage? _benchPage;
    private MessagesView? _inbox;
    private StoriesView? _storiesView;

    /// <summary>The revision conversation per draft, for this session.</summary>
    private readonly Dictionary<string, List<AdventureRemark>> _exchanges = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>What each draft was asked with, so a revision keeps the reach and the length.</summary>
    private readonly Dictionary<string, AdventureAsk> _asks = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The Ask form's brief entry that presses Go on commit, and the form it belongs to.</summary>
    private (Action BriefThenGo, Control View)? _askForm;

    public AdventuresPage(
        AdventureSurface surface, PanelNavigator nav, PanelPrompts prompts, Control? settingsStrip = null,
        Func<Func<string, Task<bool>>?>? copy = null, SpeakerPortraits? portraits = null, bool headset = false)
    {
        _headset = headset;
        _copy = copy;
        _entries = new ToldEntries(surface, () => portraits);
        BarTool = PageChrome.ToolOf(settingsStrip);
        _surface = surface;
        _nav = nav;
        _prompts = prompts;

        var root = new DockPanel { Margin = new Thickness(14) };
        DockPanel.SetDock(_problems, Dock.Top);
        _problems.Margin = new Thickness(0, 0, 0, 10);

        root.Children.Add(_problems);

        root.Children.Add(new ScrollViewer
        {
            Content = _list.WithStripAbove(settingsStrip),
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        });

        Content = root;
        Rebuild();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _surface.Book.Store.Changed += OnChanged;

        // A beat firing does not write the file — nothing on disk moves until the line has been said — so the
        // waiting indicator needs the book's own event as well as the store's.
        _surface.Book.StirringChanged += OnChanged;

        if (_surface.Switched is { } switched)
        {
            switched.Changed += OnChanged;
        }

        if (_surface.Messages is { } messages)
        {
            messages.Changed += OnChanged;
        }

        if (_surface.Stories is { } director)
        {
            director.Stories.Changed += OnChanged;
            director.WritingChanged += OnChanged;
        }

        Rebuild();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _surface.Book.Store.Changed -= OnChanged;
        _surface.Book.StirringChanged -= OnChanged;

        if (_surface.Switched is { } switched)
        {
            switched.Changed -= OnChanged;
        }

        if (_surface.Messages is { } messages)
        {
            messages.Changed -= OnChanged;
        }

        if (_surface.Stories is { } director)
        {
            director.Stories.Changed -= OnChanged;
            director.WritingChanged -= OnChanged;
        }
    }

    /// <summary>The levels below the root, by crumb.</summary>
    public Control? Build(NavCrumb crumb)
    {
        if (crumb.Key == AskKey)
        {
            return BuildAsk(follows: null);
        }

        if (crumb.Key.StartsWith(NextPrefix, StringComparison.Ordinal))
        {
            return BuildAsk(follows: crumb.Key[NextPrefix.Length..]);
        }

        if (crumb.Key.StartsWith(StoryRunPage.Prefix, StringComparison.Ordinal) && _surface.Stories is { } runs)
        {
            return StoryRunPage.Find(runs, _surface.Commander(), crumb.Key) is { } run
                ? OpenedRunPage(new StoryRunPage(_surface, runs, _entries, run, _headset, _prompts, _nav), crumb.Key)
                : Muted(StoryRunPage.GoneText);
        }

        if (crumb.Key == StoryBenchPage.RootKey)
        {
            return _surface.Stories is { } stories
                ? _benchPage ??= new StoryBenchPage(_surface, _surface.Bench, stories, _nav, _prompts)
                : null;
        }

        if (_surface.Stories is { } director
            && (crumb.Key == StoriesView.RootKey || crumb.Key.StartsWith(StoriesView.ReadPrefix, StringComparison.Ordinal)))
        {
            _storiesView ??= new StoriesView(_surface, director, _nav, _prompts, _copy);
            return crumb.Key == StoriesView.RootKey ? _storiesView : _storiesView.Build(crumb);
        }

        if (crumb.Key.StartsWith(ReadPrefix, StringComparison.Ordinal))
        {
            return BuildReading(crumb.Key[ReadPrefix.Length..]);
        }

        return null;
    }

    private MessagesView? Inbox() =>
        _surface.Messages is { } messages ? _inbox ??= new MessagesView(messages, _nav, _surface, _prompts, _entries) : null;

    private void OnChanged() => Dispatcher.UIThread.Post(Rebuild);

    /// <summary>Redraws the root after something it reads outside the book has changed.</summary>
    public void Refresh() => Rebuild();

    // ---- the root ----------------------------------------------------------------------------

    private void Rebuild()
    {
        _list.Children.Clear();

        var problems = _surface.Book.Store.Problems;
        _problems.IsVisible = problems.Count > 0;
        _problems.Text = string.Join("\n", problems.Select(problem => $"{problem.Where}: {problem.Reason}"));

        var log = Inbox()?.Log();

        if (log is not null && _inbox!.Waiting(log) is { } waiting)
        {
            waiting.Margin = new Thickness(0, 0, 0, 22);
            _list.Children.Add(waiting);
        }

        var standings = _surface.Book.Standings(_surface.Commander());

        if (SoleChapter(_surface, standings) is { } sole)
        {
            var page = new StackPanel { Spacing = 8 };
            FillReading(page, sole);
            _list.Children.Add(page);
            return;
        }

        var storyCard = StoryBetweenChaptersCard(standings);

        if (storyCard is not null)
        {
            _list.Children.Add(storyCard);
        }

        var drafts = standings.Where(standing => standing.Adventure.IsDraft).ToList();
        var live = standings.Where(standing => !standing.Adventure.IsDraft && standing.Adventure.IsActive && !standing.IsDone && !standing.IsFailed).ToList();
        var unbegun = standings.Where(standing => !standing.Adventure.IsDraft && !standing.Adventure.IsBegun).ToList();

        if (drafts.Count + live.Count + unbegun.Count == 0 && storyCard is null)
        {
            _list.Children.Add(Muted(standings.Count == 0
                ? "No stories yet. Pick one under Catalogue, or ask for a short story — D47 proposes one and waits for your yes."
                : "No stories under way. Pick one under Catalogue, or ask for a short story — D47 proposes one and waits for your yes."));
        }

        if (!CanAsk(_surface))
        {
            _list.Children.Add(Muted(AskShutBecause()));
        }

        foreach (var standing in drafts)
        {
            _list.Children.Add(DraftCard(standing));
        }

        foreach (var standing in live.Concat(unbegun))
        {
            _list.Children.Add(Card(standing));
        }
    }

    /// <summary>The key of the one chapter under way when it is all Your story would list: no draft, no story card, no other chapter.</summary>
    internal static string? SoleChapter(AdventureSurface surface) =>
        SoleChapter(surface, surface.Book.Standings(surface.Commander()));

    private static string? SoleChapter(AdventureSurface surface, IReadOnlyList<AdventureStanding> standings)
    {
        if (StoryBetweenChapters(surface, standings) is not null || standings.Any(standing => standing.Adventure.IsDraft))
        {
            return null;
        }

        var cards = standings
            .Where(standing => standing.Adventure.IsActive && !standing.IsDone && !standing.IsFailed)
            .Concat(standings.Where(standing => !standing.Adventure.IsBegun))
            .ToList();

        return cards.Count == 1 ? cards[0].Adventure.Key : null;
    }

    /// <summary>The Commander's stock story while no chapter of it is live: between chapters, while one is written or its write failed, paused, or off.</summary>
    private static Story? StoryBetweenChapters(AdventureSurface surface, IReadOnlyList<AdventureStanding> standings)
    {
        if (surface.Stories is not { } director)
        {
            return null;
        }

        var commander = surface.Commander();

        if (director.Stories.Current(commander) is not { } story
            || !(story.Chapters.Count > 0 || director.IsWriting(commander) || director.WriteFailed(commander)))
        {
            return null;
        }

        return standings.Any(standing => (standing.Adventure.Key == story.CurrentChapter || standing.Adventure.Key == story.Detour?.Key)
                && !standing.Adventure.IsDraft && !standing.IsDone && !standing.IsFailed
                && !standing.Adventure.IsAbandoned && !standing.Adventure.IsEnded)
            ? null
            : story;
    }

    /// <summary>A card for <see cref="StoryBetweenChapters"/>: what the story waits for, the bar during a write, and Write it again or Resume.</summary>
    private Control? StoryBetweenChaptersCard(IReadOnlyList<AdventureStanding> standings)
    {
        if (StoryBetweenChapters(_surface, standings) is not { } story || _surface.Stories is not { } director)
        {
            return null;
        }

        var commander = _surface.Commander();
        var shown = StoriesView.StandingOf(director, story, commander);

        var card = Row();
        var body = (StackPanel)card.Child!;
        body.Children.Add(RowName(story.Title));
        body.Children.Add(RowSecondary("Your story — " + shown.Clause));

        switch (shown.Kind)
        {
            case StoryStandingKind.Writing when director.Progress(commander) is { } progress:
                var bar = new WriteProgressBar("Writing the chapter", () => director.Progress(commander));
                bar.Show(progress);
                body.Children.Add(bar);
                break;

            case StoryStandingKind.Failed:
                body.Children.Add(StoryButton("Write it again", () => director.WriteNextAsync(commander, _surface.Now(), CancellationToken.None)));
                break;

            case StoryStandingKind.Paused:
                body.Children.Add(StoryButton("Resume", async () =>
                {
                    if (await director.ResumeAsync(commander, _surface.Now(), CancellationToken.None).ConfigureAwait(false) is { } refusal)
                    {
                        Dispatcher.UIThread.Post(() => _surface.Say(refusal));
                    }
                }));
                break;
        }

        card.Margin = new Thickness(0, 0, 0, 10);
        ListRow.Opens(card, () => _nav.Drill(new NavCrumb(StoriesView.ReadPrefix + story.Id, story.Title) { Level = StoriesView.ReadPrefix, Whole = true }));
        return card;
    }

    /// <summary>A button that runs <paramref name="act"/> on the pool.</summary>
    private static Control StoryButton(string label, Func<Task> act)
    {
        var button = new Button { Content = label, HorizontalAlignment = HorizontalAlignment.Left };
        button.Click += (_, _) => _ = Task.Run(act);
        return Buttons(button);
    }

    /// <summary>Whether a short story can be asked for: a model is available to write it.</summary>
    internal static bool CanAsk(AdventureSurface surface) => surface.ModelAvailable();

    private static string AskShutBecause() => "A short story needs a language model, and none is configured.";

    private Control Card(AdventureStanding standing)
    {
        var adventure = standing.Adventure;
        var card = Row();
        var body = (StackPanel)card.Child!;

        body.Children.Add(RowName(adventure.Name));

        // The step joins the place on the same line rather than taking one of its own: it is the second half
        // of "where am I", and a card is read at a glance (asked for 2026-08-22).
        var where = standing.Step() is { } step
            ? $"{By(adventure)} — {standing.Place()} · {step}"
            : $"{By(adventure)} — {standing.Place()}";

        body.Children.Add(RowSecondary(where));

        if (standing.NextTrigger() is { } next)
        {
            body.Children.Add(Trigger($"Next: {next}.", Here(), standing.CurrentTrigger?.System, Copy()));
        }

        body.Children.AddRange(HowTo(standing, _surface));

        if (_surface.Book.IsStirring(_surface.Commander(), adventure.Key))
        {
            body.Children.Add(new WaitingState(WaitForm.Body, "Composing…"));
        }

        ListRow.Opens(card, () => _nav.Drill(new NavCrumb(ReadPrefix + adventure.Key, adventure.Name) { Whole = true }));
        return card;
    }

    private Control DraftCard(AdventureStanding standing)
    {
        var adventure = standing.Adventure;
        var card = Row();
        var body = (StackPanel)card.Child!;

        body.Children.Add(RowName(adventure.Name));
        body.Children.Add(RowSecondary($"{By(adventure)} — waiting for your yes"));

        if (FollowsLine(adventure) is { } follows)
        {
            body.Children.Add(Muted(follows));
        }

        if (ShowsSpine(adventure) && !string.IsNullOrWhiteSpace(adventure.Spine?.Premise))
        {
            body.Children.Add(Text(adventure.Spine.Premise, TypeScale.Body));
        }

        var buttons = Buttons();
        buttons.Margin = new Thickness(0, 6, 0, 0);

        var accept = new Button { Content = "Accept" };
        accept.Click += (_, _) => Begin(adventure.Key);

        var change = new Button { Content = "Change something" };
        change.Click += (_, _) => Revise(adventure);

        var decline = new Button { Content = "Decline", Classes = { "destructive" } };
        decline.Click += (_, _) => Remove(adventure, confirm: false, _surface.Commander());

        buttons.Children.Add(accept);
        buttons.Children.Add(change);

        if (adventure.Previous is not null)
        {
            var back = new Button { Content = "Put it back" };
            back.Click += (_, _) =>
            {
                var refusal = _surface.Book.Write(_surface.Commander(), adventure.Previous with { Previous = null });

                if (refusal is not null)
                {
                    _surface.Say(refusal);
                }
            };

            buttons.Children.Add(back);
        }

        buttons.Children.Add(decline);

        var read = new Button { Content = "Read it" };
        read.Click += (_, _) => _nav.Drill(new NavCrumb(ReadPrefix + adventure.Key, adventure.Name) { Whole = true });
        buttons.Children.Add(read);

        body.Children.Add(buttons);
        return card;
    }

    // ---- the reading level -------------------------------------------------------------------

    private void FillReading(StackPanel page, string key)
    {
        page.Children.Clear();

        if (_surface.Book.Standing(_surface.Commander(), key) is not { } standing)
        {
            page.Children.Add(Muted("That story is no longer on file."));
            return;
        }

        var adventure = standing.Adventure;

        page.Children.Add(RoutingKit.Title(adventure.Name).Row);

        var where = standing.Step() is { } step
            ? $"{By(adventure)} — {standing.Place()} · {step}"
            : $"{By(adventure)} — {standing.Place()}";

        page.Children.Add(Muted(where));

        if (FollowsLine(adventure) is { } follows)
        {
            page.Children.Add(Muted(follows));
        }

        if (ShowsSpine(adventure) && adventure.Spine is { } spine && !string.IsNullOrWhiteSpace(spine.Premise))
        {
            page.Children.Add(Text(spine.Premise, TypeScale.Body));
        }

        Told(page, standing, Here(), speaker => _entries.SpeakerName(adventure.StoryId, speaker), Copy());

        // The wait, drawn (asked for 2026-08-22).
        if (_surface.Book.IsStirring(_surface.Commander(), adventure.Key))
        {
            page.Children.Add(new WaitingState(WaitForm.Body, "Composing…"));
        }

        AddObjective(page, standing);

        if (standing.IsDone && adventure.Beats.Count > 0)
        {
            page.Children.Add(Muted(EndLine(_surface, adventure)));
        }

        page.Children.Add(ReadingBar(standing));
    }

    private Control BuildReading(string key)
    {
        var page = new StackPanel { Spacing = 8, Margin = new Thickness(14) };

        void Fill() => FillReading(page, key);

        Fill();

        var scroller = new ScrollViewer
        {
            Content = page,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        };

        void Follow() => Dispatcher.UIThread.Post(Fill);

        scroller.AttachedToVisualTree += (_, _) =>
        {
            _surface.Book.Store.Changed += Follow;

            // And the book's own event, for the same reason the root takes it: a beat firing advances the
            // step and starts the wait, and neither of those writes the file.
            _surface.Book.StirringChanged += Follow;
            if (_surface.Stories is { } writer)
            {
                writer.WritingChanged += Follow;
                writer.Stories.Changed += Follow;
            }

            Fill();
        };

        scroller.DetachedFromVisualTree += (_, _) =>
        {
            _surface.Book.Store.Changed -= Follow;
            _surface.Book.StirringChanged -= Follow;
            if (_surface.Stories is { } writer)
            {
                writer.WritingChanged -= Follow;
                writer.Stories.Changed -= Follow;
            }
        };

        return scroller;
    }

    /// <summary>The NEXT group: the objective, the wait for a different one, and Mark done, Change objective and Never ask this under it.</summary>
    private void AddObjective(StackPanel page, AdventureStanding standing)
    {
        var rewriting = _surface.Stories?.IsRewriting(_surface.Commander()) == true;
        var next = standing.NextTrigger();
        var choice = !rewriting && _surface.Choose is not null ? standing.OpenChoice : null;

        if (next is null && !rewriting && choice is null)
        {
            return;
        }

        page.Children.Add(RoutingKit.Section("Next"));

        if (rewriting)
        {
            page.Children.Add(new WaitingState(WaitForm.Body, StoriesView.WritingObjective) { Margin = new Thickness(0, 6, 0, 0) });
        }

        if (next is not null)
        {
            page.Children.Add(Trigger(Sentence(next), Here(), standing.CurrentTrigger?.System, Copy(), OpensHowTo(standing, _surface, _prompts)));

            page.Children.AddRange(HowTo(standing, _surface));
        }

        var drawnFor = _surface.Commander();

        if (choice is not null)
        {
            page.Children.Add(ChoiceButtons(choice));
        }

        var row = Buttons();

        if (!rewriting
            && ShipObjectiveButtons.For(_surface, standing.CurrentTrigger, _nav, _prompts) is { } ship)
        {
            row.Children.Add(ship);
        }

        if (!rewriting && standing is { Adventure.IsActive: true, CurrentBeat: not null } && _surface.Stories is not null)
        {
            row.Children.Add(Action("Mark done", () => MarkDone(standing, drawnFor)));
        }

        var shortKey = standing.IsShortStoryRefusable ? standing.Adventure.Key : null;

        if ((standing.IsRefusable || shortKey is not null) && !rewriting && _surface.Stories is not null)
        {
            row.Children.Add(Action("Change objective", () => ChangeObjective(drawnFor, shortKey)));
        }

        if (standing.IsRefusable && shortKey is null && !rewriting && _surface.Stories is not null)
        {
            row.Children.Add(Action("Write chapter again", () => RewriteChapter(drawnFor)));
        }

        if ((standing.IsRefusable || shortKey is not null) && !standing.Adventure.Detour && !rewriting && _surface.Stories is not null)
        {
            row.Children.Add(Action("Never ask this", () => StoriesView.NotForMe(
                _surface,
                _prompts,
                drawnFor,
                () => _surface.Say("Writing a different objective…"),
                refusal =>
                {
                    if (refusal is not null)
                    {
                        _surface.Say(refusal);
                    }
                },
                shortKey)));
        }

        if (row.Children.Count > 0)
        {
            row.Margin = new Thickness(0, 6, 0, 0);
            page.Children.Add(row);
        }
    }

    /// <summary>One 44 px button per option of the open choice; a press runs the same protected tool as the phrase.</summary>
    private WrapPanel ChoiceButtons(BeatStep choice)
    {
        var row = Buttons();
        row.Margin = new Thickness(0, 6, 0, 0);

        for (var index = 0; index < choice.Options.Count; index++)
        {
            var option = index;
            var button = new Button
            {
                Content = $"{(option + 1).ToString(CultureInfo.InvariantCulture)} · {choice.Options[option].Label}",
                MinHeight = TypeScale.MinimumTarget,
            };

            AutomationProperties.SetName(button, BeatOption.Phrase(option));
            button.Click += (_, _) => _ = ChooseOption(_surface, option);
            row.Children.Add(button);
        }

        return row;
    }

    /// <summary>Runs the choose tool for the option at <paramref name="option"/>, from zero, and says what it answered.</summary>
    internal static async Task ChooseOption(AdventureSurface surface, int option)
    {
        if (surface.Choose is not { } choose)
        {
            return;
        }

        var result = await choose(option).ConfigureAwait(true);

        surface.Say(result.Spoken);
    }

    /// <summary>Asks whether to mark the objective <paramref name="standing"/> is waiting on done, and on yes fires it; says why it cannot.</summary>
    internal void MarkDone(AdventureStanding standing, string? drawnFor)
    {
        var key = standing.Adventure.Key;
        var beat = standing.Current;

        if (!string.Equals(drawnFor, _surface.Commander(), StringComparison.Ordinal))
        {
            _surface.Say(StoriesView.CommanderChangedRefusal);
            return;
        }

        if (_surface.Stories is not { } director || standing.CurrentBeat is not { } current)
        {
            return;
        }

        if (director.MarkDoneRefusal(drawnFor, key) is { } refusal)
        {
            _surface.Say(refusal);
            return;
        }

        _prompts.Choose(
            new ChoiceRequest(
                "story.markDone",
                "Mark done",
                $"Mark \"{current.Title}\" done?",
                "The story moves on as if the journal had shown it.",
                [new ChoiceOption("keep", "Not yet"), new ChoiceOption("yes", "Mark it done")],
                null,
                ChoiceSurface.Layer),
            option =>
            {
                if (option.Key == "yes")
                {
                    IfShown(drawnFor, () => SayRefusal(director.MarkObjectiveDone(drawnFor, key, _surface.Now(), beat)));
                }
            });
    }

    /// <summary>Opens the entry for a different objective, saying why it cannot; returns the refusal, or null.</summary>
    internal string? ChangeObjective(string? drawnFor, string? adventureKey = null)
    {
        var refusal = StoriesView.ChangeObjective(
            _surface, _prompts, drawnFor, () => _surface.Say("Writing a different objective…"), SayRefusal, adventureKey: adventureKey);

        if (refusal is not null)
        {
            _surface.Say(refusal);
        }

        return refusal;
    }

    /// <summary>Shows the Stories tab and opens the entry for a different objective; returns why it cannot, or null.</summary>
    internal string? ChangeObjectiveByVoice()
    {
        _prompts.Abandon();
        _nav.Show(RootKey);
        return StoriesView.ChangeObjective(
            _surface, _prompts, _surface.Commander(), () => _surface.Say("Writing a different objective…"), SayRefusal);
    }

    /// <summary>Sets the story chapter aside to be written again; returns the refusal, or null.</summary>
    internal string? RewriteChapter(string? drawnFor)
    {
        var refusal = StoriesView.RewriteChapter(_surface, drawnFor);
        _surface.Say(refusal ?? "Writing the chapter again…");
        return refusal;
    }

    private string? _playOnOpen;

    private StoryRunPage OpenedRunPage(StoryRunPage page, string key)
    {
        if (_playOnOpen == key)
        {
            _playOnOpen = null;
            page.PlayFromStart();
        }

        return page;
    }

    /// <summary>Opens the newest recorded run called <paramref name="title"/> and plays it from its first line; returns why it cannot, or null.</summary>
    internal string? PlayRunByVoice(string title)
    {
        if (_surface.Stories is not { } director
            || D47.Core.Stories.StoryRunVoice.Recorded(director, _surface.Commander(), title) is not { } run)
        {
            return $"No story called {title} has lines to play back.";
        }

        if (_surface.RunPlayer is null)
        {
            return "Story playback is not available.";
        }

        _prompts.Abandon();
        _nav.Show(StoryBenchPage.RootKey);
        _playOnOpen = StoryRunPage.KeyOf(run);

        if (!_nav.Drill(new NavCrumb(_playOnOpen, run.Title) { Level = StoryRunPage.Prefix }))
        {
            _playOnOpen = null;
            return "The story's page could not be opened.";
        }

        return null;
    }

    /// <summary>Shows the Stories tab and sets the story chapter aside to be written again; returns why it cannot, or null.</summary>
    internal string? RewriteChapterByVoice()
    {
        _prompts.Abandon();
        _nav.Show(RootKey);
        return RewriteChapter(_surface.Commander());
    }

    private void SayRefusal(string? refusal)
    {
        if (refusal is not null)
        {
            _surface.Say(refusal);
        }
    }

    /// <summary>Whether the page may show an adventure's Premise, Turn and Ending: never for a stock story's chapter.</summary>
    internal static bool ShowsSpine(Adventure adventure) => adventure.StoryId is null;

    private Control ReadingBar(AdventureStanding standing)
    {
        var adventure = standing.Adventure;
        var drawnFor = _surface.Commander();
        var bar = Buttons();
        bar.Margin = new Thickness(0, 10, 0, 0);

        // A shelved story's chapter, or one waiting for Resume to write it again, is not begun from here.
        var held = adventure.StoryId is { } storyId
            && _surface.Stories?.Stories.Find(drawnFor, storyId) is { State: StoryState.Shelved } or { State: StoryState.Paused, Rewrite: not null };

        foreach (var label in standing.ReadingButtons().Where(label => !held || label is not ("Begin" or "Begin again")))
        {
            bar.Children.Add(label switch
            {
                "Accept" or "Begin" or "Begin again" => Action(label, () => IfShown(drawnFor, () => Begin(adventure.Key))),
                "Change something" => Action(label, () => IfShown(drawnFor, () => Revise(adventure))),
                "Decline" => Action(label, () => IfShown(drawnFor, () => Remove(adventure, confirm: false, drawnFor)), destructive: true),
                "Write the next chapter" => Action(label, () => _nav.Drill(new NavCrumb(NextPrefix + adventure.Key, "Next chapter"))),
                _ => Action(label, () => IfShown(drawnFor, () => Remove(adventure, confirm: true, drawnFor)), destructive: true),
            });
        }

        if (adventure is { StoryId: null, IsActive: true } && !standing.IsDone && _surface.Recap is { } recap)
        {
            bar.Children.Add(Action("Story so far", () => IfShown(drawnFor, () =>
            {
                if (recap(adventure.Key) is { } refusal)
                {
                    _surface.Say(refusal);
                }
            })));
        }

        if (_surface.Stories is { } stories
            && stories.Stories.Current(drawnFor) is { } story
            && string.Equals(story.CurrentChapter, adventure.Key, StringComparison.Ordinal))
        {
            bar.Children.Add(StoriesView.StoryOnBox(_surface, stories, story, drawnFor));
            bar.Children.Add(Action("Abandon", () => StoriesView.AbandonStory(
                _surface,
                _prompts,
                stories,
                story,
                drawnFor,
                refusal =>
                {
                    if (refusal is not null)
                    {
                        _surface.Say(refusal);
                        return;
                    }

                    _nav.ToRoot();
                }), destructive: true));
        }

        return bar;
    }

    // ---- the ask form ------------------------------------------------------------------------

    /// <summary>The ask form; with <paramref name="follows"/>, for the next chapter of that adventure.</summary>
    private Control BuildAsk(string? follows)
    {
        var page = new StackPanel { Spacing = 28, Margin = new Thickness(14, 32, 14, 14), MaxWidth = AskWidth, HorizontalAlignment = HorizontalAlignment.Left };
        var rows = new StackPanel { Spacing = 20 };
        var reach = AdventureReach.NearHere;
        var length = AdventureLength.Evening;
        var thisShipOnly = false;
        var brief = string.Empty;

        var state = _surface.State();
        var hasChoice = state is not null && (state.Fleet.Ships.Count > 0 || state.Carrier.Owned);

        var after = follows is null ? null : _surface.Book.Store.Find(_surface.Commander(), follows);

        var intro = Muted(
            follows is null
                ? "D47 writes a story for you to fly, then waits for your yes. GO on its own is a complete ask."
                : $"D47 writes the story that follows {after?.Name ?? "that story"}, from how it ended, then waits for your yes.");
        intro.LineHeight = TypeScale.Body * 1.5;
        page.Children.Add(intro);

        var shut = !_surface.ModelAvailable();

        if (shut)
        {
            var notice = new Notice(NoticeLevel.Warning) { Label = "Can't write a story yet", Text = AskShutBecause() };
            var settings = new Button { Content = "Open settings", Height = TypeScale.MinimumTarget };
            settings.Click += (_, _) => _surface.OpenSettings();
            notice.Actions.Add(settings);
            page.Children.Add(notice);
        }

        var reachCombo = new Segment
        {
            ItemsSource = ["Near here", "A session's flying", "Anywhere"],
            SelectedIndex = 0,
        };
        AutomationProperties.SetName(reachCombo, "Reach");

        var lengthCombo = new Segment
        {
            ItemsSource = ["Short", "An evening", "Long"],
            SelectedIndex = 1,
        };
        AutomationProperties.SetName(lengthCombo, "Length");

        var (thisShip, _) = LabeledCheckBox.Build("This ship only");
        var briefText = new TextBlock
        {
            FontFamily = new FontFamily(Fonts.ProseFamily),
            FontSize = TypeScale.Secondary,
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextWrapping = TextWrapping.NoWrap,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var briefButton = new Button
        {
            Content = briefText,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(14, 0),
            Height = TypeScale.MinimumTarget,
        };
        AutomationProperties.SetName(briefButton, "Brief");
        var clearBrief = new Button { Content = "Clear", Height = TypeScale.MinimumTarget, Margin = Gaps.TileBefore, IsVisible = false };
        var reachHint = Hint();
        var lengthHint = Hint();
        var shipHint = Hint();
        var status = new StatusLine();
        var go = new Button { Content = "Go", Width = 200, Height = TypeScale.MinimumTarget };
        var stop = new Button { Content = "Stop", Width = 200, Height = TypeScale.MinimumTarget, Margin = Gaps.TileBefore, IsVisible = false };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Children = { go, stop } };

        var progress = new WriteProgressBar("Writing the story", () => _surface.Writing.Current?.Progress) { IsVisible = false, Margin = default };

        void Hints()
        {
            var radius = AdventureGenerator.Radius(reach, state?.Ship.MaxJumpRange, state?.Carrier.Owned == true);

            reachHint.Inlines = new InlineCollection
            {
                new Run("Each leg of the story is up to about "),
                new Run(radius.ToString("N0", CultureInfo.InvariantCulture)) { FontFamily = new FontFamily(Fonts.MonoFamily), FontSize = TypeScale.Meta },
                new Run(" ly."),
            };

            lengthHint.Text = length switch
            {
                AdventureLength.Short => "Three or four objectives.",
                AdventureLength.Long => "Six to eight objectives, with an opening and a closing.",
                _ => "Four to six objectives.",
            };

            shipHint.Text = thisShipOnly ? "Only the ship you are flying now." : "Any ship you own may be part of it.";
        }

        void Label()
        {
            var empty = string.IsNullOrWhiteSpace(brief);

            briefText.Text = empty ? BriefHint : brief;
            ThemeInk.Bind(briefText, TextBlock.ForegroundProperty, empty ? ThemeManager.GreyKey : ThemeManager.WhiteKey);
            clearBrief.IsVisible = !empty;
        }

        reachCombo.SelectionChanged += (_, _) => reach = reachCombo.SelectedIndex switch
        {
            1 => AdventureReach.Session,
            2 => AdventureReach.Anywhere,
            _ => AdventureReach.NearHere,
        };

        reachCombo.SelectionChanged += (_, _) => Hints();

        lengthCombo.SelectionChanged += (_, _) => length = lengthCombo.SelectedIndex switch
        {
            0 => AdventureLength.Short,
            2 => AdventureLength.Long,
            _ => AdventureLength.Evening,
        };

        lengthCombo.SelectionChanged += (_, _) => Hints();

        thisShip.IsChecked = thisShipOnly;
        thisShip.IsCheckedChanged += (_, _) =>
        {
            thisShipOnly = thisShip.IsChecked == true;
            Hints();
        };

        void Brief(Action then) => _prompts.Enter(
            new EntryRequest(
                "adventure.brief",
                "Brief",
                "What should it be about?",
                BriefHint,
                brief,
                EntrySurface.Voice),
            value =>
            {
                brief = value.Trim();
                Label();
                then();
            });

        briefButton.Click += (_, _) => Brief(() => { });

        clearBrief.Click += (_, _) =>
        {
            brief = string.Empty;
            Label();
        };

        var view = new ScrollViewer { Content = page, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        var showing = false;

        // Idle again after a write this form was showing: stopped, or offered on another page.
        void Ready()
        {
            showing = false;
            progress.IsVisible = false;
            stop.IsVisible = false;
            go.IsEnabled = !shut;
            status.Clear();
        }

        // Only a page on screen shows a settled write.
        void Show()
        {
            var writing = _surface.Writing;

            if (TopLevel.GetTopLevel(view) is not null && writing.Take() is { Offer: { } settled } done)
            {
                Ready();
                Present(settled, done.Ask with { Progress = null }, status);
                return;
            }

            if (writing.Current is not { } write)
            {
                if (showing)
                {
                    Ready();
                }

                return;
            }

            showing = true;
            go.IsEnabled = false;
            stop.IsVisible = true;
            progress.IsVisible = true;
            progress.Show(write.Progress);

            if (write.Aside is { } aside)
            {
                status.Say(aside);
            }
            else
            {
                status.Clear();
            }
        }

        void Go()
        {
            if (_surface.Writing.Current is not null)
            {
                return;
            }

            if (!_surface.ModelAvailable())
            {
                status.Say(AskShutBecause());
                return;
            }

            AdventureChapter? chapter = null;
            AdventureChapter? failed = null;

            if (follows is not null)
            {
                chapter = _surface.Book.ChapterOf(_surface.Commander(), follows);

                if (chapter is null)
                {
                    status.Fail("That story is no longer on file.");
                    return;
                }

                if (chapter.Previous.IsFailed)
                {
                    failed = chapter;
                    chapter = chapter.Previous.Follows is { } before ? _surface.Book.ChapterOf(_surface.Commander(), before) : null;
                }
            }

            var ask = new AdventureAsk(reach, length, thisShipOnly, string.IsNullOrWhiteSpace(brief) ? null : brief, chapter) { Failed = failed, CrimeRefused = _surface.Stories?.CrimeRefused() == true };

            status.Clear();

            if (_surface.Writing.Begin(
                    ask,
                    _surface.Commander(),
                    (asked, aside, token) => _surface.Generator.DraftAsync(asked, _surface.Now(), aside, token),
                    line => Dispatcher.UIThread.Post(() => _surface.Say(line)),
                    write => Dispatcher.UIThread.Post(() => Settle(write), DispatcherPriority.Background)))
            {
                Show();
            }
        }

        go.Click += (_, _) => Go();

        stop.Click += (_, _) =>
        {
            _surface.Writing.Stop();
            Show();
        };

        void OnWriting() => Dispatcher.UIThread.Post(() => Show(), DispatcherPriority.Background);

        view.AttachedToVisualTree += (_, _) =>
        {
            _surface.Writing.Changed += OnWriting;
            Show();
        };

        view.DetachedFromVisualTree += (_, _) =>
        {
            _surface.Writing.Changed -= OnWriting;
        };

        Label();
        Hints();

        var briefTile = new Grid
        {
            ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto)],
            Children = { briefButton, clearBrief },
        };
        Grid.SetColumn(clearBrief, 1);

        rows.Children.Add(AskRow("Reach", reachCombo, reachHint));
        rows.Children.Add(AskRow("Length", lengthCombo, lengthHint));

        // Left out rather than hidden when there is nothing to choose between (#202).
        if (hasChoice)
        {
            var ship = new WrapPanel { Orientation = Orientation.Horizontal, Children = { thisShip } };
            shipHint.Margin = new Thickness(16, 0, 0, 0);
            shipHint.VerticalAlignment = VerticalAlignment.Center;
            ship.Children.Add(shipHint);
            rows.Children.Add(AskRow("Ship", ship, null));
        }

        var briefHint = Hint();
        briefHint.Text = "Optional. Press it to say it, or type it.";
        rows.Children.Add(AskRow("Brief", briefTile, briefHint));
        page.Children.Add(rows);

        var rule = new Border { Height = 1 };
        ThemeInk.Bind(rule, Border.BackgroundProperty, ThemeManager.Line2Key);
        page.Children.Add(rule);
        page.Children.Add(AskRow(null, buttons, null));

        var below = new StackPanel { Spacing = 8, Children = { progress, status } };
        page.Children.Add(AskRow(null, below, null));

        if (shut)
        {
            go.IsEnabled = false;
        }

        if (follows is null)
        {
            _askForm = (() => Brief(Go), view);
        }

        return view;
    }

    private const double AskWidth = 900;
    private const double AskLabelWidth = 120;
    private const string BriefHint = "A theme, a mood, a place it must include. Empty is fine.";

    private static TextBlock Hint()
    {
        var hint = Text(string.Empty, TypeScale.Small, ThemeManager.GreyKey);
        hint.LineHeight = TypeScale.Small * 1.4;
        return hint;
    }

    /// <summary>A form row: a label column, then the control with its hint under it. A null label leaves the column empty.</summary>
    private static Grid AskRow(string? label, Control control, TextBlock? hint)
    {
        var row = new Grid
        {
            ColumnDefinitions = [new ColumnDefinition(AskLabelWidth, GridUnitType.Pixel), new ColumnDefinition(GridLength.Star)],
            ColumnSpacing = 24,
        };

        var body = new StackPanel { Spacing = 8, Children = { control } };

        if (hint is not null)
        {
            body.Children.Add(hint);
        }

        Grid.SetColumn(body, 1);
        row.Children.Add(body);

        if (label is not null)
        {
            var name = new TextBlock
            {
                Text = label.ToUpperInvariant(),
                FontFamily = new FontFamily(Fonts.ChromeFamily),
                FontSize = TypeScale.Control,
                FontWeight = FontWeight.Medium,
                LetterSpacing = TypeScale.Control * Fonts.ChromeTracking,
                Height = TypeScale.MinimumTarget,
                VerticalAlignment = VerticalAlignment.Top,
                TextAlignment = TextAlignment.Left,
            };
            name.Padding = new Thickness(0, 13, 0, 0);
            ThemeInk.Bind(name, TextBlock.ForegroundProperty, ThemeManager.GreyKey);
            row.Children.Add(name);
        }

        return row;
    }

    /// <summary>Shows the Ask page and opens its brief entry, whose commit presses Go; or says why asking is shut.</summary>
    internal string? AskByVoice()
    {
        _prompts.Abandon();

        if (!CanAsk(_surface))
        {
            _nav.Show(RootKey);
            return AskShutBecause();
        }

        _nav.SetVisible(PanelTab.Stories, AskKey, true);
        _nav.Show(AskKey);

        if (!OnAsk())
        {
            return "The Short Story page could not be opened.";
        }

        // At background priority, so the panel has laid out the navigation and the form is on screen.
        Dispatcher.UIThread.Post(
            () =>
            {
                if (OnAsk() && !_nav.Modal && _askForm is { } form && TopLevel.GetTopLevel(form.View) is not null)
                {
                    form.BriefThenGo();
                }
            },
            DispatcherPriority.Background);

        return null;
    }

    /// <summary>What a short story write is doing, beside its bar.</summary>
    internal static string Doing(WriteStage stage) => stage switch
    {
        WriteStage.Places => "Finding places nearby…",
        WriteStage.Objectives => "Writing your objectives…",
        _ => "Checking the objectives…",
    };

    private bool OnAsk() => _nav.Tab == PanelTab.Stories && _nav.Trail is [.., { Key: AskKey }];

    /// <summary>
    /// A write finishes, whether or not a Short Story page is open: the draft stored and the core's reply spoken, or the
    /// failure spoken. Posted at Background, so an aside the write posted before it is said first.
    /// </summary>
    private void Settle(StoryWrite write)
    {
        if (!ReferenceEquals(_surface.Writing.Current, write) || write.Outcome is not { } outcome)
        {
            return;
        }

        _surface.Writing.Settle(write, Stored(outcome, write.Ask with { Progress = null }, write.DrawnFor));
    }

    private StoryOffer Stored(AdventureOutcome outcome, AdventureAsk ask, string? drawnFor)
    {
        if (!string.Equals(drawnFor, _surface.Commander(), StringComparison.Ordinal))
        {
            return new StoryOffer(null, null, StoriesView.CommanderChangedRefusal, Failed: true);
        }

        if (outcome.Draft is not { } draft)
        {
            _surface.Say(outcome.Message ?? "I could not write that one.");
            return new StoryOffer(null, null, outcome.Message ?? "Nothing came back.", Failed: true);
        }

        var key = UniqueKey(draft.Key, draft.Previous?.Key);
        var stored = draft with { Key = key };
        var refusal = _surface.Book.Write(_surface.Commander(), stored);

        if (refusal is not null)
        {
            return new StoryOffer(null, null, refusal, Failed: true);
        }

        _asks[key] = ask;
        _surface.Say(outcome.Reply ?? $"{stored.Name}. It is yours to accept or send back.");

        return new StoryOffer(key, stored.Name, string.Join(" ", outcome.Notes), Failed: false);
    }

    /// <summary>A settled write is shown: its failure on the status line, or its draft's reading level opened while the draft is on file.</summary>
    private void Present(StoryOffer offer, AdventureAsk ask, StatusLine status)
    {
        if (offer.Failed)
        {
            status.Fail(offer.Note);
            return;
        }

        status.Say(offer.Note);

        if (offer.Key is not { } key || _surface.Book.Store.Find(_surface.Commander(), key) is null)
        {
            return;
        }

        _asks[key] = ask;

        // Below the root only: the root is the tab's own and GoTo keeps it. The Stories tab rather than the one
        // showing, which the Commander may have changed while the story was written.
        _nav.SelectRoot(PanelTab.Stories, RootKey);
        _nav.GoTo(PanelTab.Stories, new NavCrumb(ReadPrefix + key, offer.Name ?? key) { Whole = true });
    }

    private string UniqueKey(string wanted, string? keep)
    {
        var existing = _surface.Book.Store.For(_surface.Commander());

        return AdventureKeys.Unique(wanted, "adventure", candidate => existing.Any(other =>
            string.Equals(other.Key, candidate, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(other.Key, keep, StringComparison.OrdinalIgnoreCase)));
    }

    // ---- the acts ----------------------------------------------------------------------------

    private void Begin(string key)
    {
        var refusal = _surface.Book.Begin(_surface.Commander(), key, _surface.Now());

        if (refusal is not null)
        {
            _surface.Say(refusal);
        }

    // The opening itself is said by the callout on the next tick, in the core's voice.
    }

    /// <summary>Runs <paramref name="act"/> if <paramref name="drawnFor"/> is still the shown Commander; otherwise says nothing was done.</summary>
    private void IfShown(string? drawnFor, Action act)
    {
        if (string.Equals(drawnFor, _surface.Commander(), StringComparison.Ordinal))
        {
            act();
        }
        else
        {
            _surface.Say(StoriesView.CommanderChangedRefusal);
        }
    }

    private void Remove(Adventure adventure, bool confirm, string? drawnFor)
    {
        if (!confirm)
        {
            _surface.Book.Remove(drawnFor, adventure.Key);
            _nav.ToRoot();
            return;
        }

        _prompts.Choose(
            new ChoiceRequest(
                "adventure.remove",
                "Remove",
                $"Remove {adventure.Name}?",
                "It comes off the file, with everything it reached. There is no way back from this one.",
                [new ChoiceOption("keep", "Keep it"), new ChoiceOption("remove", "Remove it")],
                null,
                ChoiceSurface.Layer),
            option =>
            {
                if (option.Key != "remove")
                {
                    return;
                }

                IfShown(drawnFor, () =>
                {
                    _surface.Book.Remove(drawnFor, adventure.Key);
                    _nav.ToRoot();
                });
            });
    }

    /// <summary>The draft the voice commands act on, or the reason there is none: the open draft's page, else the only draft.</summary>
    private (Adventure? Draft, string? Refusal) VoiceDraft()
    {
        var commander = _surface.Commander();

        if (_nav.Tab == PanelTab.Stories
            && _nav.Trail[^1].Key is var open
            && open.StartsWith(ReadPrefix, StringComparison.Ordinal)
            && _surface.Book.Standing(commander, open[ReadPrefix.Length..]) is { Adventure.IsDraft: true } standing)
        {
            return (standing.Adventure, null);
        }

        var drafts = _surface.Book.Standings(commander).Where(other => other.Adventure.IsDraft).ToList();

        return drafts.Count switch
        {
            0 => (null, "There is no draft short story."),
            1 => (drafts[0].Adventure, null),
            _ => (null, "There is more than one draft short story. Open the one you mean."),
        };
    }

    private string? OnVoiceDraft(Action<Adventure> act)
    {
        var (draft, refusal) = VoiceDraft();

        if (draft is not null)
        {
            act(draft);
        }

        return refusal;
    }

    internal string? ChangeDraft() => OnVoiceDraft(Revise);

    internal string? AcceptDraft() => OnVoiceDraft(draft => Begin(draft.Key));

    internal string? RejectDraft() => OnVoiceDraft(draft => Remove(draft, confirm: false, _surface.Commander()));

    /// <summary>Reasoning with the AI about a draft (Phase 47, "Revision before acceptance").</summary>
    private void Revise(Adventure draft) => _prompts.Enter(
        new EntryRequest(
            "adventure.revise",
            "Change",
            "What should change?",
            "Say it as you would to the core — \"not Colonia, something closer\", \"the stakes are too low\".",
            string.Empty,
            EntrySurface.Voice,
            value => string.IsNullOrWhiteSpace(value) ? EntryVerdict.No("Say what should change.") : EntryVerdict.Ok),
        remark =>
        {
            var ask = (_asks.GetValueOrDefault(draft.Key) ?? new AdventureAsk()) with { CrimeRefused = _surface.Stories?.CrimeRefused() == true };
            var exchange = _exchanges.GetValueOrDefault(draft.Key) ?? [];

            var drawnFor = _surface.Commander();

            _surface.Say("Let me think about that.");

            _ = Task.Run(async () =>
            {
                var outcome = await _surface.Generator
                    .ReviseAsync(draft, ask, exchange, remark, _surface.Now(), CancellationToken.None)
                    .ConfigureAwait(false);

                Dispatcher.UIThread.Post(() =>
                {
                    if (!string.Equals(drawnFor, _surface.Commander(), StringComparison.Ordinal))
                    {
                        _surface.Say(StoriesView.CommanderChangedRefusal);
                        return;
                    }

                    if (outcome.Draft is not { } revised)
                    {
                        _surface.Say(outcome.Message ?? "I could not change it that way.");
                        return;
                    }

                    // The same key, so the card stays where it was; the old draft rides along.
                    var stored = revised with { Key = draft.Key, Previous = draft with { Previous = null } };
                    var refusal = _surface.Book.Write(_surface.Commander(), stored);

                    if (refusal is not null)
                    {
                        _surface.Say(refusal);
                        return;
                    }

                    _exchanges[draft.Key] = [.. exchange, new AdventureRemark(remark, outcome.Reply)];
                    _asks[draft.Key] = ask;
                    _surface.Say(outcome.Reply ?? "Changed.");
                });
            });
        });

    // ---- drawing -----------------------------------------------------------------------------

    /// <summary>"Follows The Lantern Route." for a chapter whose previous adventure is still on file, or null.</summary>
    private string? FollowsLine(Adventure adventure) =>
        adventure.Follows is { } key && _surface.Book.Store.Find(_surface.Commander(), key) is { } previous
            ? $"Follows {previous.Name}."
            : null;

    private static string By(Adventure adventure) => adventure.Source == AdventureSource.Commander
        ? "yours"
        : adventure.WrittenBy is { } id && D47.Core.Persona.PersonaCatalog.Knows(id)
            ? $"written by {D47.Core.Persona.PersonaCatalog.Resolve(id).Name}"
            : "written by d47";

    /// <summary>A pressable list row holding a stack.</summary>
    private static Border Row() => ListRow.Dress(new Border
    {
        Child = new StackPanel { Spacing = 2 },
        Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand),
    });

    /// <summary>A row of buttons that wraps rather than clips.</summary>
    internal static WrapPanel Buttons(params Control[] buttons)
    {
        var panel = new WrapPanel { ItemSpacing = Gaps.Tile, LineSpacing = Gaps.Tile };

        foreach (var button in buttons)
        {
            panel.Children.Add(button);
        }

        return panel;
    }

    /// <summary>A row's name.</summary>
    internal static TextBlock RowName(string text) =>
        ListRow.Name(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap });

    /// <summary>A row's sub line.</summary>
    internal static TextBlock RowSecondary(string text) =>
        ListRow.Sub(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap });

    /// <summary>The Commander's current system, from the app's own state.</summary>
    private string? Here() => _surface.State()?.Location?.StarSystem;

    private Func<string, Task<bool>>? Copy() => _copy?.Invoke();

    private static Control Labelled(string label, string? text, Control? content = null) =>
        Labelled(Text(label, TypeScale.Small, ThemeManager.GreyKey), text, content);

    private static Control Labelled(TextBlock label, string? text, Control? content = null)
    {
        var stack = new StackPanel { Spacing = 2, Margin = new Thickness(0, 4, 0, 0) };
        stack.Children.Add(label);

        if (text is { Length: > 0 })
        {
            stack.Children.Add(Text(text, TypeScale.Body));
        }

        if (content is not null)
        {
            stack.Children.Add(content);
        }

        return stack;
    }

    /// <summary>The automation name of an objective that opens its description.</summary>
    internal const string HowToName = "How to complete this objective";

    /// <summary>What a press on the objective <paramref name="standing"/> waits on does: shows its description, or null for one with none.</summary>
    internal static Action? OpensHowTo(AdventureStanding? standing, AdventureSurface surface, PanelPrompts prompts) =>
        standing?.CurrentTrigger is { } trigger
        && standing.NextTrigger() is { } next
        && ObjectiveHowTo.For(trigger, surface.State()?.Carrier) is { } how
            ? () => prompts.Tell(Sentence(next).TrimEnd('.'), how)
            : null;

    /// <summary>A trigger, in A, with <paramref name="here"/> in Cyan where the text names it.</summary>
    internal static TextBlock Trigger(string text, string? here)
    {
        var block = Text(text, TypeScale.Secondary, ThemeManager.AKey);

        if (Naming(text, here) is not { } at)
        {
            return block;
        }

        var system = new Run(text.Substring(at, here!.Length));
        ThemeInk.Bind(system, TextElement.ForegroundProperty, ThemeManager.CyanKey);

        block.Text = null;
        block.Inlines = [new Run(text[..at]), system, new Run(text[(at + here.Length)..])];

        return block;
    }

    /// <summary>
    /// <see cref="Trigger(string, string?)"/> with a copy glyph straight after <paramref name="system"/> where the
    /// text names it. Without a copy delegate, or when the text does not name it, it is the plain trigger.
    /// With <paramref name="open"/>, the text outside the system is a link that runs it.
    /// </summary>
    internal static Control Trigger(string text, string? here, string? system, Func<string, Task<bool>>? copy, Action? open = null)
    {
        Control Part(TextBlock part, bool flush = true) => open is null ? part : SystemLink.Act(part, HowToName, open, flush);

        if (copy is null || Naming(text, system) is not { } at)
        {
            return Part(Trigger(text, here));
        }

        var end = at + system!.Length;
        var name = Text(text[at..end], TypeScale.Secondary, string.Equals(system, here, StringComparison.OrdinalIgnoreCase) ? ThemeManager.CyanKey : ThemeManager.AKey);
        name.VerticalAlignment = VerticalAlignment.Center;

        var row = new WrapPanel { Orientation = Orientation.Horizontal };

        if (at > 0)
        {
            var before = Text(text[..at], TypeScale.Secondary, ThemeManager.AKey);
            before.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(Part(before));
        }

        row.Children.Add(CopyGlyph.LinkBeside(name, system, copy));

        if (end < text.Length)
        {
            var after = Text(open is null ? text[end..] : text[end..].TrimStart(), TypeScale.Secondary, ThemeManager.AKey);
            after.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(Part(after, flush: false));
        }

        return row;
    }

    /// <summary>Where <paramref name="text"/> names <paramref name="system"/> as a whole name, or null.</summary>
    internal static int? Naming(string text, string? system)
    {
        if (string.IsNullOrWhiteSpace(system))
        {
            return null;
        }

        for (var at = text.IndexOf(system, StringComparison.OrdinalIgnoreCase);
             at >= 0;
             at = text.IndexOf(system, at + 1, StringComparison.OrdinalIgnoreCase))
        {
            var end = at + system.Length;

            if ((at == 0 || !char.IsLetterOrDigit(text[at - 1])) && (end == text.Length || !char.IsLetterOrDigit(text[end])))
            {
                return at;
            }
        }

        return null;
    }

    private Action<string>? ChangeVoice() =>
        _surface.CastVoices is { } voices ? key => CastVoiceChooser.Open(_prompts, voices, key, Rebuild) : null;

    /// <summary>A trigger phrase as a sentence: "arrive at X" reads badly without a capital and a stop.</summary>
    internal static string Sentence(string phrase) =>
        phrase.Length == 0 ? phrase : char.ToUpperInvariant(phrase[0]) + phrase[1..] + ".";

    /// <summary>What has actually been said about this story (asked for 2026-08-22), oldest first.</summary>
    private void Told(StackPanel page, AdventureStanding standing, string? here, Func<string?, string?> named, Func<string, Task<bool>>? copy)
    {
        var adventure = standing.Adventure;

        if (adventure.Told.Count == 0)
        {
            Authored(page, standing, named);
            return;
        }

        foreach (var told in adventure.Told)
        {
            page.Children.Add(_entries.Entry(adventure, told, here, copy, ChangeVoice()));
        }
    }

    /// <summary>
    /// The story so far from the definition, for a story that was flying before anything was being
    /// recorded.
    /// </summary>
    private void Authored(StackPanel page, AdventureStanding standing, Func<string?, string?> named)
    {
        var adventure = standing.Adventure;

        if (adventure.OpeningLines.Count > 0)
        {
            page.Children.Add(Labelled("Opening", null));

            foreach (var line in adventure.OpeningLines)
            {
                page.Children.Add(Spoken(adventure, line, named));
            }
        }

        var shown = adventure.IsBegun ? standing.Fired.Count : 0;

        for (var index = 0; index < shown && index < adventure.Beats.Count; index++)
        {
            var beat = adventure.Beats[index];
            page.Children.Add(Labelled(ToldEntries.Stamped($"{beat.Title} — ", standing.Fired[index]), null));

            foreach (var line in beat.Lines)
            {
                page.Children.Add(Spoken(adventure, line, named));
            }
        }
    }

    private Control Spoken(Adventure adventure, AdventureLine line, Func<string?, string?> named) =>
        _entries.Pictured(named(line.Speaker) is { } name ? Labelled(name, line.Text) : Text(line.Text, TypeScale.Body), _entries.PictureOf(adventure.StoryId, line.Speaker));

    private static Button Action(string label, System.Action act, bool destructive = false)
    {
        var button = new Button { Content = label };
        button.Classes.Set("destructive", destructive);
        button.Click += (_, _) => act();
        return button;
    }

    internal static TextBlock Text(string text, double size, string key = ThemeManager.WhiteKey) =>
        Typeset.Text(text, size, key, wrap: true);

    /// <summary>
    /// The muted lines under an objective: how to do a step that stocks the fleet carrier, then each thing the chapter still
    /// needs of a ship, after the name of the story character who gives it.
    /// </summary>
    internal static IReadOnlyList<Control> HowTo(AdventureStanding? standing, AdventureSurface surface)
    {
        if (standing?.CurrentTrigger is not { } trigger)
        {
            return [];
        }

        var lines = new List<Control>();

        if (D47.Core.Stories.CarrierStock.HowTo(trigger, surface.State()?.Carrier) is { } how)
        {
            lines.Add(Muted(how));
        }

        if (D47.Core.Stories.ShipClues.Of(standing) is { Count: > 0 } needs)
        {
            var from = surface.Stories?.ShipClueCharacter(surface.Commander(), standing)?.Shown.Name;

            lines.AddRange(needs.Select(D47.Core.Stories.ShipClues.Said).Select(clue => Muted(from is null ? clue : $"{from}: {clue}")));
        }

        return lines;
    }

    internal static TextBlock Muted(string text) => Text(text, TypeScale.Body, ThemeManager.GreyKey);

    /// <summary>The line under a finished chapter: the end of its story, or of the chapter.</summary>
    internal static string EndLine(AdventureSurface surface, Adventure chapter) =>
        ChapterEnd.Line(chapter.StoryId is { } id ? surface.Stories?.Stories.Find(surface.Commander(), id) : null, chapter.Key);

}
