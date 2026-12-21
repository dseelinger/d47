using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Threading;
using D47.App.Controls;
using D47.App.Theming;
using D47.Core.Interface;
using D47.Core.Stories;

namespace D47.App.Panel;

/// <summary>The Stories page: the running story, the stock story cards, and one card read.</summary>
public sealed class StoriesView : UserControl, IPageSummary
{
    public const string RootKey = "stories";
    public const string PageName = "Catalogue";

    /// <summary>The American spelling, which is what the transcriber writes.</summary>
    private static readonly string[] SpokenNames = ["catalog"];

    public static NavCrumb Crumb => new(RootKey, PageName) { Spoken = SpokenNames };

    public const string ReadPrefix = "story.read.";

    /// <summary>The crumb of a story's page, which opens alone.</summary>
    internal static NavCrumb PageCrumb(string id, string title) => new(ReadPrefix + id, title) { Level = ReadPrefix, Alone = true };

    public string Summary => "Stock stories, told a chapter at a time.";

    event EventHandler? IPageSummary.SummaryChanged
    {
        add { }
        remove { }
    }

    private readonly AdventureSurface _surface;
    private readonly StoryDirector _director;
    private readonly PanelNavigator _nav;
    private readonly PanelPrompts _prompts;
    private readonly StoryDownloader? _downloads;
    private readonly StoryRatingClient? _ratings;
    private readonly StackPanel _list = new() { Spacing = 2 };
    private readonly StatusLine _status = new();
    private readonly StoryFilterMemory? _memory;
    private readonly CatalogueFilters _filters;
    private StoryFilter _filter;

    private readonly Func<Func<string, Task<bool>>?>? _copy;

    public StoriesView(
        AdventureSurface surface,
        StoryDirector director,
        PanelNavigator nav,
        PanelPrompts prompts,
        Func<Func<string, Task<bool>>?>? copy = null)
    {
        _copy = copy;
        _surface = surface;
        _director = director;
        _nav = nav;
        _prompts = prompts;
        _downloads = surface.Downloads;
        _ratings = surface.Ratings;
        _memory = surface.StoryFilters;
        _filter = _memory?.Filter ?? new StoryFilter();
        _filters = new CatalogueFilters(_filter) { IsVisible = false };
        _filters.Changed += (_, _) => FilterChanged();

        var root = new DockPanel { Margin = new Thickness(14) };

        DockPanel.SetDock(_filters, Dock.Top);
        DockPanel.SetDock(_status, Dock.Top);
        root.Children.Add(_filters);
        root.Children.Add(_status);
        root.Children.Add(new ScrollViewer
        {
            Content = _list,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        });

        Content = root;
        Rebuild();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _director.Stories.Changed += OnChanged;
        _surface.Book.Store.Changed += OnChanged;
        _surface.Book.StirringChanged += OnChanged;
        _director.WritingChanged += OnChanged;
        _director.OdysseyChanged += OnChanged;

        if (_surface.Switched is { } switched)
        {
            switched.Changed += OnSwitched;
        }

        if (_downloads is not null)
        {
            _downloads.Landed += OnChanged;
            _ = _downloads.AskForList();
        }

        if (_ratings is not null)
        {
            _ratings.Changed += OnChanged;
            OpenRatings(_ratings, _status);
        }

        Rebuild();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _director.Stories.Changed -= OnChanged;
        _surface.Book.Store.Changed -= OnChanged;
        _surface.Book.StirringChanged -= OnChanged;
        _director.WritingChanged -= OnChanged;
        _director.OdysseyChanged -= OnChanged;

        if (_surface.Switched is { } switched)
        {
            switched.Changed -= OnSwitched;
        }

        if (_downloads is not null)
        {
            _downloads.Landed -= OnChanged;
        }

        if (_ratings is not null)
        {
            _ratings.Changed -= OnChanged;
        }
    }

    /// <summary>Fetches the averages and resends pending votes, and shows a failure on <paramref name="status"/>.</summary>
    private static void OpenRatings(StoryRatingClient ratings, StatusLine status) => _ = Task.Run(async () =>
    {
        if (await ratings.Open().ConfigureAwait(false) is { } failure)
        {
            Dispatcher.UIThread.Post(() => status.Fail(failure));
        }
    });

    /// <summary>The ratings shown, or null when the Story ratings setting is off.</summary>
    private StoryRatings? Ratings => _ratings is { Enabled: true } client ? client.Ratings : null;

    /// <summary>The page for a reading crumb.</summary>
    public Control? Build(NavCrumb crumb) =>
        crumb.Key.StartsWith(ReadPrefix, StringComparison.Ordinal)
            ? BuildReading(crumb.Key[ReadPrefix.Length..])
            : null;

    private void OnChanged() => Dispatcher.UIThread.Post(Rebuild);

    private void OnSwitched() => Dispatcher.UIThread.Post(() =>
    {
        _status.Clear();
        Rebuild();
    });

    internal const string CommanderChangedRefusal = "The Commander changed. Nothing was done.";

    /// <summary>Runs <paramref name="act"/> if <paramref name="drawnFor"/> is still the shown Commander; otherwise says nothing was done.</summary>
    private bool IfShown(string? drawnFor, StatusLine status, Action act)
    {
        if (!string.Equals(drawnFor, _surface.Commander(), StringComparison.Ordinal))
        {
            status.Fail(CommanderChangedRefusal);
            return false;
        }

        act();
        return true;
    }

    private void Rebuild()
    {
        _list.Children.Clear();

        var current = _director.Stories.Current(_surface.Commander());

        if (_director.WithoutOdyssey(_surface.Commander()))
        {
            var notice = AdventuresPage.Text(StoryDirector.NeedsOdyssey, TypeScale.Body);
            notice.Margin = new Thickness(0, 0, 0, 10);
            _list.Children.Add(notice);
        }

        if (current is not null)
        {
            _list.Children.Add(CurrentCard(current));
        }

        var offered = _director.Catalog.Cards.ToList();

        if (current is null && offered.Count == 0)
        {
            _list.Children.Add(AdventuresPage.Muted("No stories yet."));
        }

        var others = offered.Where(card => !string.Equals(card.Id, current?.Id, StringComparison.OrdinalIgnoreCase)).ToList();
        var ratings = Ratings;
        var filter = ratings is null ? _filter with { MinStars = null, Sort = _filter.Sort == StorySort.HighestRated ? StorySort.Catalogue : _filter.Sort } : _filter;
        var shown = filter.Order(others.Where(card => filter.Matches(card, ratings ?? StoryRatings.Empty)), ratings ?? StoryRatings.Empty).ToList();

        _filters.IsVisible = offered.Count > 0;
        _filters.RatingsShown = ratings is not null;
        _filters.ShowResults(shown.Count, others.Count, !filter.IsDefault);

        if (shown.Count == 0 && others.Count > 0)
        {
            _list.Children.Add(AdventuresPage.Muted("No stories match these filters."));
        }

        var grid = new CardGrid();

        foreach (var card in shown)
        {
            grid.Children.Add(CardFor(card, ratings));
        }

        if (grid.Children.Count > 0)
        {
            _list.Children.Add(grid);
        }
    }

    private Border CardFor(StoryCard card, StoryRatings? ratings)
    {
        var finished = _director.Stories.Find(_surface.Commander(), card.Id) is { State: StoryState.Finished };
        var blurb = new ClampedText { FullText = card.Blurb, Lines = 4, TextWrapping = Avalonia.Media.TextWrapping.Wrap, FontSize = TypeScale.Tip };
        ThemeInk.Bind(blurb, TextBlock.ForegroundProperty, ThemeManager.GreyKey);

        var text = new StoryCardText(
            CardName(card.Title),
            AdventuresPage.RowSecondary($"{RowFacts(card)}{(finished ? " · Finished" : string.Empty)}"),
            Tagline(card, TypeScale.Body),
            blurb,
            ratings is null ? null : Average(ratings.Get(card.Id)));

        return CardRow(card, text, PageCrumb(card.Id, card.Title));
    }

    private static TextBlock CardName(string title)
    {
        var name = AdventuresPage.RowName(title);
        name.FontSize = TypeScale.Subheading;
        name.LetterSpacing = TypeScale.Subheading * 0.03;
        return name;
    }

    private static TextBlock? Tagline(StoryCard? card, double size) =>
        card?.Tagline is { Length: > 0 } tagline ? AdventuresPage.Text(tagline, size) : null;

    /// <summary>A pressable card: <paramref name="card"/>'s cover flush at the left when it is on disk, then <paramref name="text"/>.</summary>
    private Border CardRow(StoryCard? card, Control text, NavCrumb crumb)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };

        if (card is not null
            && StoryCover.For(_surface.Pictures, card.Cover, card.Title, StoryCover.CardWidth, StoryCover.CardHeight) is { } cover)
        {
            grid.Children.Add(cover);
        }

        Grid.SetColumn(text, 1);
        grid.Children.Add(text);

        var row = ListRow.Dress(new Border
        {
            Child = grid,
            Padding = new Thickness(0),
            Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand),
        });

        ListRow.Opens(row, () => _nav.Drill(crumb));
        return row;
    }

    /// <summary>The mark of a card read from the maintainer's folder.</summary>
    internal const string UnpublishedMark = "Unpublished";

    /// <summary>The mark of a card whose author will publish more chapters.</summary>
    internal const string UnfinishedMark = "Unfinished";

    /// <summary>What a card's row says under the title: the genre, then the core when it has one, then the Unfinished and Unpublished marks.</summary>
    internal static string RowFacts(StoryCard card) =>
        (card.Core is null ? card.Genre : $"{card.Genre} · {card.CoreName}")
        + (card.Unfinished ? $" · {UnfinishedMark}" : string.Empty)
        + (card.Unpublished ? $" · {UnpublishedMark}" : string.Empty);

    private void FilterChanged()
    {
        _filter = _filters.Filter;
        _memory?.Remember(_filter);
        Rebuild();
    }

    /// <summary>The Story on checkbox for the Commander's current story.</summary>
    internal static Control StoryOnBox(AdventureSurface surface, StoryDirector director, Story story, string? commander, StatusLine? status = null)
    {
        var (box, _) = LabeledCheckBox.Build("Story on");
        box.IsChecked = !story.IsOff;
        box.IsCheckedChanged += (_, _) =>
        {
            if (!string.Equals(commander, surface.Commander(), StringComparison.Ordinal))
            {
                box.IsChecked = !story.IsOff;
                status?.Fail(CommanderChangedRefusal);
                return;
            }

            director.SetOn(commander, box.IsChecked == true, surface.Now());
        };
        return box;
    }

    /// <summary>
    /// Asks whether to abandon the Commander's current story and on yes abandons it.
    /// <paramref name="done"/> gets the refusal, or null once the story is abandoned; it is not called on Keep going.
    /// </summary>
    internal static void AbandonStory(AdventureSurface surface, PanelPrompts prompts, StoryDirector director, Story story, string? commander, Action<string?> done)
    {
        if (!string.Equals(commander, surface.Commander(), StringComparison.Ordinal))
        {
            done(CommanderChangedRefusal);
            return;
        }

        prompts.Choose(
            new ChoiceRequest(
                "story.abandon",
                "Abandon",
                $"Abandon {story.Title}?",
                "The story ends here. Its chapters leave the list on the Stories tab.",
                [new ChoiceOption("keep", "Keep going"), new ChoiceOption("yes", "Abandon it")],
                null,
                ChoiceSurface.Layer),
            option =>
            {
                if (option.Key != "yes")
                {
                    return;
                }

                done(string.Equals(commander, surface.Commander(), StringComparison.Ordinal)
                    ? director.Abandon(commander, surface.Now())
                    : CommanderChangedRefusal);
            });
    }

    /// <summary>The objective of <paramref name="chapterKey"/>, the chapter the story waits on, with its ship button and Mark done; null when it cannot be marked done.</summary>
    private (Control Objective, Control[] Buttons)? ObjectiveGroup(string? commander, string chapterKey)
    {
        if (_director.MarkDoneRefusal(commander, chapterKey) is not null
            || _surface.Book.Standing(commander, chapterKey) is not { } standing
            || standing.NextTrigger() is not { } next)
        {
            return null;
        }

        var current = standing.CurrentTrigger;
        var objective = AdventuresPage.Trigger(
            AdventuresPage.Sentence(next), _surface.State()?.Location?.StarSystem, current?.System, _copy?.Invoke());

        var done = Act("Mark done", () => MarkDone(commander, chapterKey));

        return (objective, ShipObjectiveButtons.For(_surface, current, _nav, _prompts) is { } ship ? [ship, done] : [done]);
    }

    /// <summary>Asks whether to mark the objective of <paramref name="key"/> done, and on yes fires it.</summary>
    private void MarkDone(string? commander, string key)
    {
        if (!IfShown(commander, _status, () => { })
            || _surface.Book.Standing(commander, key) is not { CurrentBeat: { } current } standing)
        {
            return;
        }

        if (_director.MarkDoneRefusal(commander, key) is { } refusal)
        {
            _status.Fail(refusal);
            return;
        }

        var beat = standing.Current;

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
                if (option.Key == "yes" && IfShown(commander, _status, () => { })
                    && _director.MarkObjectiveDone(commander, key, _surface.Now(), beat) is { } markRefusal)
                {
                    _status.Fail(markRefusal);
                }
            });
    }

    private Control CurrentCard(Story story)
    {
        var commander = _surface.Commander();
        var buttons = AdventuresPage.Buttons();
        var card = _director.Catalog.Find(story.Id);

        if (story.CurrentChapter is { } key && _surface.Book.Store.Find(commander, key) is { } chapter)
        {
            buttons.Children.Add(Act("Read the chapter", () => IfShown(commander, _status, () => _nav.Drill(new NavCrumb(AdventuresPage.ReadPrefix + key, chapter.Name)))));
        }

        if (story.State == StoryState.Paused)
        {
            buttons.Children.Add(Act("Resume", () => IfShown(commander, _status, () => Run(
                "Resuming…", () => _director.ResumeAsync(commander, _surface.Now(), CancellationToken.None)))));
        }
        else if (_director.WriteFailed(commander) && !_director.IsWriting(commander))
        {
            buttons.Children.Add(Act(AgainLabel, () => IfShown(commander, _status, () => Run(
                AgainDoing, () => _director.WriteNextAsync(commander, CancellationToken.None)))));
        }

        var body = new StackPanel { Spacing = 6 };

        if (story.CurrentChapter is { } waitedOn && ObjectiveGroup(commander, waitedOn) is { } objective)
        {
            body.Children.Add(objective.Objective);

            foreach (var button in objective.Buttons)
            {
                buttons.Children.Add(button);
            }
        }

        buttons.Children.Add(StoryOnBox(_surface, _director, story, commander, _status));

        buttons.Children.Add(Act("Abandon", () => AbandonStory(
            _surface,
            _prompts,
            _director,
            story,
            commander,
            refusal =>
            {
                if (refusal is not null)
                {
                    _status.Fail(refusal);
                }
            }), destructive: true));

        var text = new StoryCardText(
            CardName(story.Title),
            AdventuresPage.RowSecondary(Standing(story, commander)),
            Tagline(card, TypeScale.Body),
            body.Children.Count > 0 ? body : null,
            null);

        var row = CardRow(card, text, PageCrumb(story.Id, story.Title));
        var stack = new StackPanel { Spacing = Gaps.Tile, Margin = new Thickness(0, 0, 0, 10) };

        stack.Children.Add(row);
        stack.Children.Add(buttons);
        return stack;
    }

    private string Standing(Story story, string? commander) => "Your story — " + StandingOf(_director, story, commander).Clause;

    /// <summary>Where <paramref name="story"/> stands for <paramref name="commander"/>, in the order a write in flight outranks the story's own state.</summary>
    internal static StoryStanding StandingOf(StoryDirector director, Story story, string? commander)
    {
        var told = story.Chapters.Count;
        var next = (told + 1).ToString(CultureInfo.InvariantCulture);

        if (director.IsWriting(commander))
        {
            return new StoryStanding(StoryStandingKind.Writing, $"starting chapter {next}…");
        }

        if (director.WriteFailed(commander))
        {
            return new StoryStanding(StoryStandingKind.Failed, $"chapter {next} did not start. {director.NotStarted(commander)}".TrimEnd());
        }

        if (story.IsOff)
        {
            return new StoryStanding(StoryStandingKind.Off, "switched off. No objectives or lines until you switch it on.");
        }

        if (story.IsWaiting)
        {
            return new StoryStanding(StoryStandingKind.Waiting, $"chapter {told.ToString(CultureInfo.InvariantCulture)} is done. The next chapter is not published yet.");
        }

        return story.State == StoryState.Paused
            ? new StoryStanding(StoryStandingKind.Paused, $"paused, chapter {told.ToString(CultureInfo.InvariantCulture)} was abandoned.")
            : new StoryStanding(StoryStandingKind.UnderWay, $"chapter {told.ToString(CultureInfo.InvariantCulture)} under way.");
    }

    /// <summary>The button that tries the chapter that did not start again.</summary>
    internal const string AgainLabel = "Try again";

    private const string AgainDoing = "Starting the chapter…";

    private Control BuildReading(string id)
    {
        var page = new StackPanel { Spacing = 8, Margin = new Thickness(14) };

        if (_director.Catalog.Find(id) is not { } card)
        {
            page.Children.Add(AdventuresPage.Muted("That story is not on offer."));
            return page;
        }

        var status = new StatusLine();
        var drawnFor = _surface.Commander();
        var body = new ContentControl { Content = ReadingBody(card, status, drawnFor) };

        void Redraw()
        {
            if (string.Equals(drawnFor, _surface.Commander(), StringComparison.Ordinal))
            {
                return;
            }

            drawnFor = _surface.Commander();
            status.Clear();
            body.Content = ReadingBody(_director.Catalog.Find(card.Id) ?? card, status, drawnFor);
        }

        void OnSwitched() => Dispatcher.UIThread.Post(Redraw);

        page.Children.Add(body);
        var arriving = AdventuresPage.Muted(string.Empty);
        arriving.Name = "DownloadProgress";
        arriving.IsVisible = false;

        void ShowArriving()
        {
            arriving.IsVisible = _downloads?.IsFetching(card.Id) == true;
            arriving.Text = DownloadingText(_downloads?.Percent(card.Id));
        }

        void OnProgressed(string fetched)
        {
            if (string.Equals(fetched, card.Id, StringComparison.OrdinalIgnoreCase))
            {
                Dispatcher.UIThread.Post(ShowArriving);
            }
        }

        page.Children.Add(arriving);
        page.Children.Add(status);
        FetchOnView(card, body, status);

        var view = new ScrollViewer { Content = page, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };

        view.AttachedToVisualTree += (_, _) =>
        {
            if (_surface.Switched is { } switched)
            {
                switched.Changed += OnSwitched;
            }

            _downloads?.Progressed += OnProgressed;
            ShowArriving();
            Redraw();
        };
        view.DetachedFromVisualTree += (_, _) =>
        {
            _downloads?.Progressed -= OnProgressed;

            if (_surface.Switched is { } switched)
            {
                switched.Changed -= OnSwitched;
            }
        };

        return view;
    }

    /// <summary>How far a story's download has got, as its page says it; <paramref name="percent"/> is null until its media file is arriving.</summary>
    internal static string DownloadingText(int? percent) =>
        percent is { } arrived ? $"Downloading this story: {arrived.ToString(CultureInfo.InvariantCulture)}%" : "Downloading this story…";

    /// <summary>Fetches the files of a story whose page is open, then redraws the page if it is still the one shown.</summary>
    private void FetchOnView(StoryCard card, ContentControl body, StatusLine status)
    {
        if (_downloads is not { } downloads || _director.Catalog.Holds(card.Id))
        {
            return;
        }

        var key = ReadPrefix + card.Id;

        _ = Task.Run(async () =>
        {
            if (!await downloads.FetchStory(card.Id).ConfigureAwait(false) || !_director.Catalog.Holds(card.Id))
            {
                return;
            }

            Dispatcher.UIThread.Post(() =>
            {
                if (_nav.TrailOf(PanelTab.Stories) is [.., var open] && open.Key == key)
                {
                    body.Content = ReadingBody(_director.Catalog.Find(card.Id) ?? card, status, _surface.Commander());
                }
            });
        });
    }

    /// <summary>Everything on a story's page above its status line.</summary>
    private StackPanel ReadingBody(StoryCard card, StatusLine status, string? commander)
    {
        var page = new StackPanel { Spacing = 24, MaxWidth = 900, HorizontalAlignment = HorizontalAlignment.Left };
        var text = new StackPanel { Spacing = 12 };
        var slot = new ContentControl { VerticalAlignment = VerticalAlignment.Top };
        var top = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };

        void ShowCover()
        {
            var shown = _director.Catalog.Find(card.Id) ?? card;
            var cover = StoryCover.For(_surface.Pictures, shown.Cover, shown.Title, StoryCover.PageWidth, StoryCover.PageHeight);

            slot.Content = cover;
            text.Margin = new Thickness(cover is null ? 0 : 24, 0, 0, 0);
        }

        void Arrived() => Dispatcher.UIThread.Post(() =>
        {
            if (slot.Content is null)
            {
                ShowCover();
            }
        });

        top.AttachedToVisualTree += (_, _) =>
        {
            if (_downloads is not null)
            {
                _downloads.Landed += Arrived;
            }

            Arrived();
        };
        top.DetachedFromVisualTree += (_, _) =>
        {
            if (_downloads is not null)
            {
                _downloads.Landed -= Arrived;
            }
        };

        ShowCover();
        Grid.SetColumn(text, 1);
        top.Children.Add(slot);
        top.Children.Add(text);
        page.Children.Add(top);

        var title = RoutingKit.Title(card.Title).Row;
        title.Margin = new Thickness(0);
        text.Children.Add(title);

        var finished = _director.Stories.Find(commander, card.Id) is { State: StoryState.Finished };
        text.Children.Add(Typeset.Chrome(
            $"{RowFacts(card)}{(finished ? " · Finished" : string.Empty)}".ToUpperInvariant(),
            ListRow.SubSize, ThemeManager.AKey, Avalonia.Media.FontWeight.Medium, ListRow.SubSize * 0.04, wrap: true));

        if (card.Tagline is { Length: > 0 } tagline)
        {
            text.Children.Add(AdventuresPage.Text(tagline, TypeScale.PageTagline));
        }

        text.Children.Add(AdventuresPage.Muted(card.Blurb));

        if (_ratings is { Enabled: true } client)
        {
            text.Children.Add(RatingSection(client, card.Id, status, commander));
        }

        var cast = new StackPanel { Spacing = 8 };
        ShowCast(cast, card.Id, commander);
        page.Children.Add(cast);

        var withoutOdyssey = _director.WithoutOdyssey(commander);

        if (withoutOdyssey)
        {
            text.Children.Add(AdventuresPage.Text(StoryDirector.NeedsOdyssey, TypeScale.Body));
        }

        var actions = new ContentControl();

        void Draw()
        {
            if (string.Equals(commander, _surface.Commander(), StringComparison.Ordinal))
            {
                actions.Content = ReadingActions(card, status, commander, withoutOdyssey);
            }
        }

        void Changed() => Dispatcher.UIThread.Post(() =>
        {
            Draw();
            ShowCast(cast, card.Id, commander);
        });

        actions.AttachedToVisualTree += (_, _) =>
        {
            _director.Stories.Changed += Changed;
            _director.WritingChanged += Changed;
            Draw();
        };
        actions.DetachedFromVisualTree += (_, _) =>
        {
            _director.Stories.Changed -= Changed;
            _director.WritingChanged -= Changed;
        };

        Draw();
        text.Children.Add(actions);

        return page;
    }

    /// <summary>
    /// The story page's buttons: Begin story, Continue story or Switch while the story is not the Commander's, otherwise "This is your story." with
    /// why its chapter did not start and Try again when it did not.
    /// </summary>
    private StackPanel ReadingActions(StoryCard card, StatusLine status, string? commander, bool withoutOdyssey)
    {
        var current = _director.Stories.Current(commander);
        var stack = new StackPanel { Spacing = 8 };
        var bar = AdventuresPage.Buttons();
        bar.Margin = new Thickness(0, 10, 0, 0);

        var shelved = IsShelved(commander, card);

        if (current is null || !string.Equals(current.Id, card.Id, StringComparison.OrdinalIgnoreCase))
        {
            stack.Children.Add(AdventuresPage.Muted(shelved ? ShelvedLine : PickingLine));
        }

        if (current is null)
        {
            Button? pick = null;
            pick = Act(shelved ? "Continue story" : "Begin story", () => Start(card, switching: false, status, pick, commander));
            pick.IsEnabled = !withoutOdyssey;
            bar.Children.Add(pick);
        }
        else if (!string.Equals(current.Id, card.Id, StringComparison.OrdinalIgnoreCase))
        {
            Button? switchTo = null;
            switchTo = Act("Switch", () => Confirm(
                commander,
                status,
                "story.switch",
                "Switch",
                $"Switch from {current.Title} to {card.Title}?",
                SwitchBody(current.Title, card.Title, shelved),
                "Switch",
                () => Start(card, switching: true, status, switchTo, commander)));
            switchTo.IsEnabled = !withoutOdyssey;
            bar.Children.Add(switchTo);
        }
        else
        {
            stack.Children.Add(AdventuresPage.Muted("This is your story."));

            if (_surface.Recap is { } recap)
            {
                bar.Children.Add(Act("Story so far", () => IfShown(commander, status, () =>
                {
                    if (recap() is { } refusal)
                    {
                        status.Fail(refusal);
                        _surface.Say(refusal);
                    }
                })));
            }

            if (_director.WriteFailed(commander) && !_director.IsWriting(commander))
            {
                if (_director.NotStarted(commander) is { } why)
                {
                    stack.Children.Add(AdventuresPage.Text(why, TypeScale.Body));
                }

                bar.Children.Add(Act(AgainLabel, () => IfShown(commander, status, () => StartAgain(status, commander))));
            }
        }

        if (bar.Children.Count > 0)
        {
            stack.Children.Add(bar);
        }

        return stack;
    }

    /// <summary>Starts the running story's owed chapter again from its page, saying why when it does not start.</summary>
    private void StartAgain(StatusLine status, string? commander)
    {
        status.Say(AgainDoing);

        _ = Task.Run(async () =>
        {
            var refusal = await _director.WriteNextAsync(commander, CancellationToken.None).ConfigureAwait(false);

            Dispatcher.UIThread.Post(() => Started(refusal, status, commander, "The chapter has begun."));
        });
    }

    /// <summary>Shows and says a refusal, or shows <paramref name="begun"/> and, when <paramref name="open"/>, opens the chapter.</summary>
    private void Started(string? refusal, StatusLine status, string? commander, string begun, bool open = true)
    {
        if (refusal is not null)
        {
            status.Fail(refusal);
            _surface.Say(refusal);
            return;
        }

        status.Say(begun);

        if (open
            && string.Equals(commander, _surface.Commander(), StringComparison.Ordinal)
            && _director.Stories.Current(commander)?.CurrentChapter is { } key
            && _surface.Book.Store.Find(commander, key) is { } chapter)
        {
            _nav.SelectRoot(PanelTab.Stories, AdventuresPage.RootKey);

            if (AdventuresPage.SoleChapter(_surface) != key)
            {
                _nav.GoTo(PanelTab.Stories, new NavCrumb(AdventuresPage.ReadPrefix + key, chapter.Name) { Whole = true });
            }
        }
    }

    private static Control Average(StoryRating? rating) => StarRating.Summary(rating);

    /// <summary>
    /// A story's average, and the Commander's own stars once they have picked it; redrawn in place while shown, so the
    /// stars keep keyboard focus across a vote.
    /// </summary>
    private StackPanel RatingSection(StoryRatingClient client, string id, StatusLine status, string? commander)
    {
        var section = new StackPanel { Spacing = 4 };
        var average = new ContentControl();
        var label = AdventuresPage.Text("Your rating", TypeScale.Small, ThemeManager.GreyKey);
        var mine = StarRating.Interactive(null);
        var pickFirst = AdventuresPage.Muted("Begin this story to rate it.");
        var pending = AdventuresPage.Muted("Not sent yet; it will be sent next time the Stories page opens.");

        label.Margin = new Thickness(0, 4, 0, 0);
        section.Children.Add(average);
        section.Children.Add(label);
        section.Children.Add(mine);
        section.Children.Add(pending);
        section.Children.Add(pickFirst);

        void Refresh()
        {
            var story = _director.Stories.Find(commander, id);

            average.Content = Average(client.Ratings.Get(id));
            label.IsVisible = mine.IsVisible = story is not null;
            pickFirst.IsVisible = story is null;
            pending.IsVisible = story is { RatingPending: true };
            mine.Value = story?.Rating ?? 0;
        }

        void Changed() => Dispatcher.UIThread.Post(Refresh);

        mine.Rated += stars => IfShown(commander, status, () => _ = Task.Run(async () =>
        {
            var sent = await (stars is { } given ? client.Rate(commander, id, given) : client.Clear(commander, id)).ConfigureAwait(false);

            if (!sent)
            {
                Dispatcher.UIThread.Post(() => status.Fail(StoryRatingClient.SendFailed));
            }
        }));

        section.AttachedToVisualTree += (_, _) =>
        {
            client.Changed += Changed;
            _director.Stories.Changed += Changed;
            Refresh();
        };
        section.DetachedFromVisualTree += (_, _) =>
        {
            client.Changed -= Changed;
            _director.Stories.Changed -= Changed;
        };

        Refresh();
        return section;
    }

    /// <summary>
    /// The Cast section, on the Commander's current story: each introduced member as a block with their picture, name, role
    /// and Change picture, two across.
    /// </summary>
    private void ShowCast(StackPanel holder, string storyId, string? commander)
    {
        holder.Children.Clear();

        IReadOnlyList<StoryCastMember> members = _director.Stories.Current(commander) is { } current && string.Equals(current.Id, storyId, StringComparison.Ordinal)
            ? _director.IntroducedCast(commander)
            : [];

        if (members.Count == 0)
        {
            return;
        }

        holder.Children.Add(StarSystemPage.GroupHead("Cast", string.Empty, members.Count.ToString(CultureInfo.InvariantCulture)));

        var grid = new CardGrid { ColumnWidth = CastColumnWidth };

        foreach (var member in members)
        {
            var heading = new List<Control> { AdventuresPage.Text(member.Shown.Name, TypeScale.Body) };

            if (member.Role is { Length: > 0 } role)
            {
                heading.Add(AdventuresPage.Text(char.ToUpperInvariant(role[0]) + role[1..], TypeScale.Tip, ThemeManager.GreyKey));
            }

            if (_surface.Pictures is { } pictures)
            {
                grid.Children.Add(PictureChooser.Block(pictures, member.Shown.Picture, [.. heading]));
                continue;
            }

            var text = new StackPanel { Spacing = 4, Margin = new Thickness(14, 10, 14, 8) };

            foreach (var line in heading)
            {
                text.Children.Add(line);
            }

            var block = new Border { Child = text };
            ThemeInk.Bind(block, Border.BackgroundProperty, ThemeManager.SlabKey);
            grid.Children.Add(block);
        }

        holder.Children.Add(grid);
    }

    /// <summary>The least width of a cast block on a story's page.</summary>
    internal const double CastColumnWidth = 320;

    private void Start(StoryCard card, bool switching, StatusLine status, Button? button, string? commander)
    {
        if (!string.Equals(commander, _surface.Commander(), StringComparison.Ordinal))
        {
            status.Fail(CommanderChangedRefusal);
            return;
        }

        if (_downloads is not null && !_director.Catalog.Holds(card.Id))
        {
            Download(card, status, button, () => Begin(card, switching, status, commander));
            return;
        }

        Begin(card, switching, status, commander);
    }

    /// <summary>Fetches the story's files with the button reading Downloading, then runs <paramref name="then"/>; on a failure nothing starts.</summary>
    private void Download(StoryCard card, StatusLine status, Button? button, Action then)
    {
        var label = button?.Content;

        if (button is not null)
        {
            button.IsEnabled = false;
            button.Content = "Downloading";
        }

        _ = Fetch();

        async Task Fetch()
        {
            var landed = false;

            try
            {
                await Waiting.While(
                    status,
                    "Downloading…",
                    _surface.WaitSound,
                    () => Task.Run(async () =>
                        landed = await _downloads!.FetchStory(card.Id).ConfigureAwait(false) && _director.Catalog.Holds(card.Id)))
                    .ConfigureAwait(true);
            }
            finally
            {
                if (button is not null)
                {
                    button.Content = label;
                    button.IsEnabled = true;
                }
            }

            if (landed)
            {
                then();
            }
            else
            {
                status.Fail(DownloadFailed);
            }
        }
    }

    internal const string PickingLine =
        "Beginning a story starts its first chapter. Its words and objectives are its author's, and your Backstory stays as it is.";

    internal const string ShelvedLine = "You shelved this story. Continuing it goes on from where you left it.";

    /// <summary>The Switch confirmation's text: the current story is shelved, and the other begins or goes on.</summary>
    internal static string SwitchBody(string from, string to, bool toShelved) =>
        $"{from} is shelved, and it waits, switched off, until you switch back to it. "
        + (toShelved ? $"{to} goes on from where you left it." : $"{to} begins with its first chapter.");

    private bool IsShelved(string? commander, StoryCard card) =>
        _director.Stories.Find(commander, card.Id) is { State: StoryState.Shelved };

    internal const string DownloadFailed = "The story could not be downloaded. Check your connection and try again.";

    private void Begin(StoryCard card, bool switching, StatusLine status, string? commander)
    {
        if (!string.Equals(commander, _surface.Commander(), StringComparison.Ordinal))
        {
            status.Fail(CommanderChangedRefusal);
            return;
        }

        var now = _surface.Now();
        var shelved = IsShelved(commander, card);

        status.Say(shelved ? "Bringing the story back…" : "Starting chapter one…");

        _ = Task.Run(async () =>
        {
            var refusal = switching
                ? await _director.SwitchAsync(commander, card.Id, now, CancellationToken.None).ConfigureAwait(false)
                : await _director.PickAsync(commander, card.Id, now, CancellationToken.None).ConfigureAwait(false);

            Dispatcher.UIThread.Post(() => Started(
                refusal,
                status,
                commander,
                shelved ? $"{card.Title} is your story again." : "Chapter one has begun.",
                open: !shelved));
        });
    }

    private void Run(string doing, Func<Task<string?>> act)
    {
        _status.Say(doing);

        _ = Task.Run(async () =>
        {
            var refusal = await act().ConfigureAwait(false);

            Dispatcher.UIThread.Post(() =>
            {
                if (refusal is null)
                {
                    _status.Clear();
                }
                else
                {
                    _status.Fail(refusal);
                }
            });
        });
    }

    private void Confirm(string? drawnFor, StatusLine status, string key, string word, string title, string context, string yes, Action act)
    {
        if (!string.Equals(drawnFor, _surface.Commander(), StringComparison.Ordinal))
        {
            status.Fail(CommanderChangedRefusal);
            return;
        }

        _prompts.Choose(
            new ChoiceRequest(
                key,
                word,
                title,
                context,
                [new ChoiceOption("keep", "Keep going"), new ChoiceOption("yes", yes)],
                null,
                ChoiceSurface.Layer),
            option =>
            {
                if (option.Key == "yes")
                {
                    IfShown(drawnFor, status, act);
                }
            });
    }

    private static Button Act(string label, Action act, bool destructive = false)
    {
        var button = new Button { Content = label, HorizontalAlignment = HorizontalAlignment.Left };
        button.Classes.Set("destructive", destructive);
        button.Click += (_, _) => act();
        return button;
    }
}

internal enum StoryStandingKind
{
    Writing,
    Failed,
    Off,
    Paused,
    Waiting,
    UnderWay,
}

/// <summary>A story's standing and the clause that says it, lower case, for a prefix to lead into.</summary>
internal readonly record struct StoryStanding(StoryStandingKind Kind, string Clause)
{
    /// <summary>The clause as a sentence of its own.</summary>
    public string Sentence => char.ToUpperInvariant(Clause[0]) + Clause[1..];
}
