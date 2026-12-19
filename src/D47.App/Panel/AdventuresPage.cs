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

    /// <summary>Whether a Stories-tab level is one Commander's page: a chapter or a story run.</summary>
    internal static bool BelongsToACommander(string key) =>
        key.StartsWith(ReadPrefix, StringComparison.Ordinal)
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
    private StoriesView? _storiesView;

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

    private void OnChanged() => Dispatcher.UIThread.Post(Rebuild);

    // ---- the root ----------------------------------------------------------------------------

    private void Rebuild()
    {
        _list.Children.Clear();

        var problems = _surface.Book.Store.Problems;
        _problems.IsVisible = problems.Count > 0;
        _problems.Text = string.Join("\n", problems.Select(problem => $"{problem.Where}: {problem.Reason}"));

        var standings = Chapters(_surface);

        if (SoleChapter(_surface, standings) is { } sole)
        {
            var page = new StackPanel { Spacing = 8 };
            FillReading(page, sole);
            _list.Children.Add(page);
            return;
        }

        var storyCard = WritingStoryCard(standings);

        if (storyCard is not null)
        {
            _list.Children.Add(storyCard);
        }

        var live = standings.Where(standing => standing.Adventure.IsActive && !standing.IsDone && !standing.IsFailed).ToList();
        var unbegun = standings.Where(standing => !standing.Adventure.IsBegun).ToList();

        if (live.Count + unbegun.Count == 0 && storyCard is null)
        {
            _list.Children.Add(Muted(standings.Count == 0
                ? "No stories yet. Pick one under Catalogue."
                : "No stories under way. Pick one under Catalogue."));
        }

        foreach (var standing in live.Concat(unbegun))
        {
            _list.Children.Add(Card(standing));
        }
    }

    /// <summary>The shown Commander's story chapters. An adventure that belongs to no story is left out.</summary>
    private static List<AdventureStanding> Chapters(AdventureSurface surface) =>
        [.. surface.Book.Standings(surface.Commander()).Where(standing => standing.Adventure.StoryId is not null)];

    /// <summary>The key of the one chapter under way when it is all Your story would list: no writing card, no other chapter.</summary>
    internal static string? SoleChapter(AdventureSurface surface) => SoleChapter(surface, Chapters(surface));

    private static string? SoleChapter(AdventureSurface surface, IReadOnlyList<AdventureStanding> standings)
    {
        if (WritingStory(surface, standings) is not null)
        {
            return null;
        }

        var cards = standings
            .Where(standing => standing.Adventure.IsActive && !standing.IsDone && !standing.IsFailed)
            .Concat(standings.Where(standing => !standing.Adventure.IsBegun))
            .ToList();

        return cards.Count == 1 ? cards[0].Adventure.Key : null;
    }

    /// <summary>The Commander's stock story while its next chapter is being written or its write failed and no chapter of it is live.</summary>
    private static (Story Story, bool Writing)? WritingStory(AdventureSurface surface, IReadOnlyList<AdventureStanding> standings)
    {
        if (surface.Stories is not { } director)
        {
            return null;
        }

        var commander = surface.Commander();
        var writing = director.IsWriting(commander);

        if (director.Stories.Current(commander) is not { } story || !(writing || director.WriteFailed(commander)))
        {
            return null;
        }

        if (story.CurrentChapter is { } key
            && standings.Any(standing => standing.Adventure.Key == key
                && standing.Adventure.IsBegun && !standing.IsDone && !standing.IsFailed
                && !standing.Adventure.IsAbandoned && !standing.Adventure.IsEnded))
        {
            return null;
        }

        return (story, writing);
    }

    /// <summary>A card for the Commander's stock story while its next chapter is being written or its write failed and no chapter of it is live.</summary>
    private Control? WritingStoryCard(IReadOnlyList<AdventureStanding> standings)
    {
        if (WritingStory(_surface, standings) is not var (story, writing) || _surface.Stories is not { } director)
        {
            return null;
        }

        var commander = _surface.Commander();

        var card = Row();
        var body = (StackPanel)card.Child!;
        body.Children.Add(RowName(story.Title));
        body.Children.Add(RowSecondary("Your story — " + StoriesView.StandingOf(director, story, commander).Clause));

        if (writing && director.Progress(commander) is { } progress)
        {
            var bar = new WriteProgressBar("Writing the chapter", () => director.Progress(commander));
            bar.Show(progress);
            body.Children.Add(bar);
        }
        else
        {
            var again = new Button { Content = StoriesView.AgainLabel(story), HorizontalAlignment = HorizontalAlignment.Left };
            again.Click += (_, _) => _ = Task.Run(() => director.WriteNextAsync(commander, _surface.Now(), CancellationToken.None));
            body.Children.Add(Buttons(again));
        }

        card.Margin = new Thickness(0, 0, 0, 10);
        ListRow.Opens(card, () => _nav.Drill(StoriesView.PageCrumb(story.Id, story.Title)));
        return card;
    }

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

        if (_surface.Book.IsStirring(_surface.Commander(), adventure.Key))
        {
            body.Children.Add(new WaitingState(WaitForm.Body, "Composing…"));
        }

        ListRow.Opens(card, () => _nav.Drill(new NavCrumb(ReadPrefix + adventure.Key, adventure.Name) { Whole = true }));
        return card;
    }

    // ---- the reading level -------------------------------------------------------------------

    private void FillReading(StackPanel page, string key)
    {
        page.Children.Clear();

        if (_surface.Book.Standing(_surface.Commander(), key) is not { Adventure.StoryId: not null } standing)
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

    /// <summary>The NEXT group: the objective, the wait for a different one, and Mark done under it.</summary>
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
            page.Children.Add(Trigger(Sentence(next), Here(), standing.CurrentTrigger?.System, Copy()));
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

    private void SayRefusal(string? refusal)
    {
        if (refusal is not null)
        {
            _surface.Say(refusal);
        }
    }

    private Control ReadingBar(AdventureStanding standing)
    {
        var adventure = standing.Adventure;
        var drawnFor = _surface.Commander();
        var bar = Buttons();
        bar.Margin = new Thickness(0, 10, 0, 0);

        // A shelved story's chapter, or one waiting for Resume to write it again, is not begun from here.
        var held = adventure.StoryId is { } storyId
            && _surface.Stories?.Stories.Find(drawnFor, storyId) is { State: StoryState.Shelved } or { State: StoryState.Paused, Rewrite: not null };

        if (!held && standing.BeginLabel() is { } label)
        {
            bar.Children.Add(Action(label, () => IfShown(drawnFor, () => Begin(adventure.Key))));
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

    /// <summary>What a chapter write is doing, beside its bar.</summary>
    internal static string Doing(WriteStage stage) => stage switch
    {
        WriteStage.Places => "Finding places nearby…",
        WriteStage.Objectives => "Writing your objectives…",
        _ => "Checking the objectives…",
    };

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

    // ---- drawing -----------------------------------------------------------------------------

    private static string By(Adventure adventure) => adventure.Source == AdventureSource.Commander
        ? "yours"
        : adventure.Scripted ? "a stock story"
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
    /// </summary>
    internal static Control Trigger(string text, string? here, string? system, Func<string, Task<bool>>? copy)
    {
        if (copy is null || Naming(text, system) is not { } at)
        {
            return Trigger(text, here);
        }

        var end = at + system!.Length;
        var name = Text(text[at..end], TypeScale.Secondary, string.Equals(system, here, StringComparison.OrdinalIgnoreCase) ? ThemeManager.CyanKey : ThemeManager.AKey);
        name.VerticalAlignment = VerticalAlignment.Center;

        var row = new WrapPanel { Orientation = Orientation.Horizontal };

        if (at > 0)
        {
            var before = Text(text[..at], TypeScale.Secondary, ThemeManager.AKey);
            before.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(before);
        }

        row.Children.Add(CopyGlyph.LinkBeside(name, system, copy));

        if (end < text.Length)
        {
            var after = Text(text[end..], TypeScale.Secondary, ThemeManager.AKey);
            after.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(after);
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

            for (var line = 0; line < adventure.OpeningLines.Count; line++)
            {
                page.Children.Add(Spoken(adventure, -1, line, named));
            }
        }

        var shown = adventure.IsBegun ? standing.Fired.Count : 0;

        for (var index = 0; index < shown && index < adventure.Beats.Count; index++)
        {
            var beat = adventure.Beats[index];
            page.Children.Add(Labelled(ToldEntries.Stamped($"{beat.Title} — ", standing.Fired[index]), null));

            for (var line = 0; line < beat.Lines.Count; line++)
            {
                page.Children.Add(Spoken(adventure, index, line, named));
            }
        }
    }

    private Control Spoken(Adventure adventure, int beat, int index, Func<string?, string?> named)
    {
        var line = adventure.LinesAt(beat)[index];

        return _entries.Pictured(
            named(line.Speaker) is { } name ? Labelled(name, line.Text) : Text(line.Text, TypeScale.Body),
            _entries.PictureOf(adventure, beat, index));
    }

    private static Button Action(string label, System.Action act, bool destructive = false)
    {
        var button = new Button { Content = label };
        button.Classes.Set("destructive", destructive);
        button.Click += (_, _) => act();
        return button;
    }

    internal static TextBlock Text(string text, double size, string key = ThemeManager.WhiteKey) =>
        Typeset.Text(text, size, key, wrap: true);

    internal static TextBlock Muted(string text) => Text(text, TypeScale.Body, ThemeManager.GreyKey);

    /// <summary>The line under a finished chapter: the end of its story, or of the chapter.</summary>
    internal static string EndLine(AdventureSurface surface, Adventure chapter) =>
        ChapterEnd.Line(chapter.StoryId is { } id ? surface.Stories?.Stories.Find(surface.Commander(), id) : null, chapter.Key);

}
