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

    public string Summary => "Stock stories, three days to a year, told a chapter at a time.";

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
        _director.WritingAgain += OnWritingAgain;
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
        _director.WritingAgain -= OnWritingAgain;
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

    private void OnWritingAgain(string line) => Dispatcher.UIThread.Post(() => _status.Say(line));

    private void OnSwitched() => Dispatcher.UIThread.Post(() =>
    {
        _status.Clear();
        Rebuild();
    });

    internal const string WritingObjective = "Writing a different objective…";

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

    internal const string BeaconAgainLabel = "Fly to a Guardian beacon again in my next story";
    internal const string BeaconAgainNote =
        "Your next story of a month or longer opens after the beacon you have scanned. Tick this to fly to one again.";

    /// <summary>The checkbox that forgets the recorded scan for the next pick; null while no scan is on record and the box is unticked, and while every story is a written one.</summary>
    private StackPanel? BeaconAgain()
    {
        var commander = _surface.Commander();
        var forgotten = _director.Stories.BeaconForgotten(commander);

        if (_director.Catalog.Cards.All(card => card.IsWritten) || (!forgotten && !_director.HasScanOnRecord(commander)))
        {
            return null;
        }

        var (box, _) = LabeledCheckBox.Build(BeaconAgainLabel);
        box.Name = "BeaconAgain";
        box.IsChecked = forgotten;
        box.IsCheckedChanged += (_, _) => IfShown(commander, _status, () => _director.Stories.SetBeaconForgotten(commander, box.IsChecked == true));

        var stack = new StackPanel { Spacing = 4, Margin = new Thickness(0, 0, 0, 10) };
        stack.Children.Add(box);
        stack.Children.Add(AdventuresPage.Muted(BeaconAgainNote));

        return stack;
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

        if (BeaconAgain() is { } beaconAgain)
        {
            _list.Children.Add(beaconAgain);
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

    /// <summary>What a card's row says under the title: the genre, then the core when it has one, then the Unpublished mark.</summary>
    internal static string RowFacts(StoryCard card) =>
        (card.Core is null ? card.Genre : $"{card.Genre} · {card.CoreName}")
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
                "The story ends here. Its chapters leave the list on the Stories tab, any Guardian core it held back is available at once, and your Backstory goes back to the one you had before the story.",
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

    /// <summary>
    /// Asks whether to replace the beat the current story's chapter, or the short story <paramref name="adventureKey"/>, is
    /// waiting on, and on yes has a different one written. <paramref name="doing"/> runs when the write starts;
    /// <paramref name="done"/> gets its refusal, or null.
    /// </summary>
    internal static void NotForMe(
        AdventureSurface surface, PanelPrompts prompts, string? commander, Action doing, Action<string?> done, string? adventureKey = null)
    {
        if (!string.Equals(commander, surface.Commander(), StringComparison.Ordinal))
        {
            done(CommanderChangedRefusal);
            return;
        }

        if (surface.Stories is not { } director || RefusableBeat(surface, director, commander, adventureKey) is not { } beat)
        {
            done("The story is not waiting on an objective.");
            return;
        }

        var activity = D47.Core.Adventures.RefusedActivities.Key(beat.Trigger) is { } refusable ? D47.Core.Adventures.RefusedActivities.Phrase(refusable) : null;

        prompts.Choose(
            new ChoiceRequest(
                "story.refuse",
                "Never ask this",
                "Write a different objective?",
                activity is null ? string.Empty : $"This story won't ask you to {activity} again.",
                [new ChoiceOption("keep", "Keep it"), new ChoiceOption("yes", "Write a different one")],
                null,
                ChoiceSurface.Layer),
            option =>
            {
                if (option.Key != "yes")
                {
                    return;
                }

                if (!string.Equals(commander, surface.Commander(), StringComparison.Ordinal))
                {
                    done(CommanderChangedRefusal);
                    return;
                }

                if (!surface.ModelAvailable())
                {
                    done("A different objective needs a language model to write it, and none is configured.");
                    return;
                }

                doing();

                _ = Task.Run(async () =>
                {
                    var refusal = adventureKey is null
                        ? await director.RefuseBeatAsync(commander, CancellationToken.None).ConfigureAwait(false)
                        : await director.RefuseAdventureBeatAsync(commander, adventureKey, CancellationToken.None).ConfigureAwait(false);

                    Dispatcher.UIThread.Post(() => done(refusal));
                });
            });
    }

    /// <summary>Sets the running story's chapter aside to be written again; returns a refusal, or null.</summary>
    internal static string? RewriteChapter(AdventureSurface surface, string? commander)
    {
        if (!string.Equals(commander, surface.Commander(), StringComparison.Ordinal))
        {
            return CommanderChangedRefusal;
        }

        return surface.Stories is { } director ? director.RewriteChapter(commander, surface.Now()) : "No story is running.";
    }

    /// <summary>
    /// Takes the Commander's remark about the current objective and offers what it came to: on a story, a detour or a question;
    /// on a short story, a replacement to apply, keep or reword. Returns a refusal when none can be started;
    /// <paramref name="done"/> gets the refusal of a later step, or null. <paramref name="detour"/> is the held detour
    /// proposal when the Commander answers it.
    /// </summary>
    internal static string? ChangeObjective(
        AdventureSurface surface, PanelPrompts prompts, string? commander, Action doing, Action<string?> done,
        IReadOnlyList<D47.Core.Adventures.AdventureRemark>? exchange = null, string? adventureKey = null, DetourProposal? detour = null)
    {
        if (!string.Equals(commander, surface.Commander(), StringComparison.Ordinal))
        {
            return CommanderChangedRefusal;
        }

        if (adventureKey is null && surface.Stories?.IsWrittenStory(commander) == true)
        {
            return StoryDirector.FixedObjectives;
        }

        if (surface.Stories is not { } director
            || (adventureKey is null ? director.ChangeableBeat(commander) : RefusableBeat(surface, director, commander, adventureKey)) is null)
        {
            return "The story is not waiting on an objective.";
        }

        if (director.IsRewriting(commander))
        {
            return "An objective is already being written.";
        }

        if (!surface.ModelAvailable())
        {
            return "A different objective needs a language model to write it, and none is configured.";
        }

        var earlier = exchange ?? [];

        prompts.Enter(
            new EntryRequest(
                "story.objective",
                "Change objective",
                "What would you rather do?",
                "Say it as you would to the core — \"a bounty instead\", \"something closer to home\".",
                string.Empty,
                EntrySurface.Voice,
                value => string.IsNullOrWhiteSpace(value) ? EntryVerdict.No("Say what you would rather do.") : EntryVerdict.Ok),
            remark =>
            {
                if (!string.Equals(commander, surface.Commander(), StringComparison.Ordinal))
                {
                    done(CommanderChangedRefusal);
                    return;
                }

                doing();

                _ = Task.Run(async () =>
                {
                    if (adventureKey is null)
                    {
                        var proposed = await director.ProposeDetourAsync(commander, remark, detour, CancellationToken.None).ConfigureAwait(false);
                        Dispatcher.UIThread.Post(() => ProposeDetour(surface, prompts, commander, doing, done, proposed));
                        return;
                    }

                    var outcome = await director.ReviseAdventureObjectiveAsync(commander, adventureKey, remark, earlier, CancellationToken.None).ConfigureAwait(false);
                    Dispatcher.UIThread.Post(() => Propose(surface, prompts, commander, doing, done, outcome, adventureKey));
                });
            });

        return null;
    }

    /// <summary>
    /// Says the detour's reply and offers it: a step to use, keep or answer differently, or a question with its options, each
    /// of which sets that detour. <paramref name="done"/> gets the refusal, or null.
    /// </summary>
    internal static void ProposeDetour(
        AdventureSurface surface, PanelPrompts prompts, string? commander, Action doing, Action<string?> done, DetourOutcome outcome)
    {
        if (!string.Equals(commander, surface.Commander(), StringComparison.Ordinal))
        {
            surface.Stories?.DiscardDetour(commander);
            done(CommanderChangedRefusal);
            return;
        }

        if (outcome.Proposal is not { } proposal || surface.Stories is not { } director)
        {
            done(outcome.Refusal ?? "Nothing came back.");
            return;
        }

        done(null);
        surface.Say(proposal.Reply);

        var answer = proposal.Answer;
        List<ChoiceOption> options = answer.Step is null
            ? [.. answer.Options.Select((option, index) => new ChoiceOption(OptionKey + index.ToString(CultureInfo.InvariantCulture), option.Title))]
            : [new ChoiceOption("use", "Use this")];

        options.Add(new ChoiceOption("keep", "Keep the current one"));
        options.Add(new ChoiceOption("again", "Say something else"));

        prompts.Choose(
            new ChoiceRequest(
                "story.objective.proposal",
                "Change objective",
                answer.Step is null ? proposal.Reply : "Use this objective?",
                answer.Step is null ? null : proposal.Reply,
                options,
                null,
                ChoiceSurface.Layer),
            option =>
            {
                if (!string.Equals(commander, surface.Commander(), StringComparison.Ordinal))
                {
                    director.DiscardDetour(commander);
                    done(CommanderChangedRefusal);
                    return;
                }

                if (option.Key == "use")
                {
                    done(director.ApplyDetour(commander));
                }
                else if (option.Key.StartsWith(OptionKey, StringComparison.Ordinal)
                         && int.TryParse(option.Key[OptionKey.Length..], NumberStyles.None, CultureInfo.InvariantCulture, out var index))
                {
                    done(director.ApplyDetour(commander, index));
                }
                else if (option.Key == "again")
                {
                    if (ChangeObjective(surface, prompts, commander, doing, done, detour: proposal) is { } refusal)
                    {
                        done(refusal);
                    }
                }
                else
                {
                    director.DiscardDetour(commander);
                }
            });
    }

    private const string OptionKey = "option";

    /// <summary>Says a short story's proposed objective and offers it to apply, keep or reword; <paramref name="done"/> gets the refusal, or null.</summary>
    internal static void Propose(
        AdventureSurface surface, PanelPrompts prompts, string? commander, Action doing, Action<string?> done, ObjectiveProposalOutcome outcome,
        string adventureKey)
    {
        if (!string.Equals(commander, surface.Commander(), StringComparison.Ordinal))
        {
            if (surface.Stories is { } held)
            {
                Discard(held, commander, adventureKey);
            }

            done(CommanderChangedRefusal);
            return;
        }

        if (outcome.Proposal is not { } proposal || surface.Stories is not { } director)
        {
            done(outcome.Refusal ?? "Nothing came back.");
            return;
        }

        done(null);

        if (!string.IsNullOrWhiteSpace(proposal.Reply))
        {
            surface.Say(proposal.Reply);
        }

        prompts.Choose(
            new ChoiceRequest(
                "story.objective.proposal",
                "Change objective",
                "Use this objective?",
                string.IsNullOrWhiteSpace(proposal.Reply) ? proposal.Beats.FirstOrDefault()?.Trigger.Describe() : proposal.Reply,
                [new ChoiceOption("use", "Use this"), new ChoiceOption("keep", "Keep the current one"), new ChoiceOption("again", "Say something else")],
                null,
                ChoiceSurface.Layer),
            option =>
            {
                if (!string.Equals(commander, surface.Commander(), StringComparison.Ordinal))
                {
                    Discard(director, commander, adventureKey);
                    done(CommanderChangedRefusal);
                    return;
                }

                switch (option.Key)
                {
                    case "use":
                        done(director.ApplyAdventureObjective(commander, adventureKey));
                        break;

                    case "again":
                        if (ChangeObjective(surface, prompts, commander, doing, done, proposal.Exchange, adventureKey) is { } refusal)
                        {
                            done(refusal);
                        }

                        break;

                    default:
                        Discard(director, commander, adventureKey);
                        break;
                }
            });
    }

    private static D47.Core.Adventures.AdventureBeat? RefusableBeat(AdventureSurface surface, StoryDirector director, string? commander, string? adventureKey) =>
        adventureKey is null
            ? director.RefusableBeat(commander)
            : surface.Book.Standing(commander, adventureKey) is { IsShortStoryRefusable: true } standing ? standing.CurrentStepBeat : null;

    private static void Discard(StoryDirector director, string? commander, string adventureKey) =>
        director.DiscardAdventureObjective(commander, adventureKey);

    /// <summary>
    /// The objective of <paramref name="chapterKey"/>, the chapter or detour the story waits on, and its buttons: Change objective, and
    /// Never ask this for a chapter or Mark done for a detour.
    /// </summary>
    private (Control Objective, Control[] Buttons)? ObjectiveGroup(string? commander, string chapterKey)
    {
        if (_director.ChangeableBeat(commander) is null
            || _director.IsRewriting(commander)
            || _surface.Book.Standing(commander, chapterKey)?.NextTrigger() is not { } next)
        {
            return null;
        }

        var change = Act("Change objective", () =>
        {
            if (ChangeObjective(_surface, _prompts, commander, () => _status.Wait(WritingObjective), Finish) is { } refusal)
            {
                _status.Fail(refusal);
            }
        });

        var write = Act("Write chapter again", () =>
        {
            if (RewriteChapter(_surface, commander) is { } refusal)
            {
                _status.Fail(refusal);
            }
            else
            {
                _status.Say("Writing the chapter again…");
            }
        });

        void Finish(string? refusal)
        {
            if (refusal is null)
            {
                _status.Clear();
            }
            else
            {
                _status.Fail(refusal);
            }
        }

        var refuse = _director.OnDetour(commander) ? Act("Mark done", () => MarkDetourDone(commander, chapterKey)) : Act("Never ask this", () => NotForMe(
            _surface,
            _prompts,
            commander,
            () => _status.Wait(WritingObjective),
            refusal =>
            {
                if (refusal is null)
                {
                    _status.Clear();
                }
                else
                {
                    _status.Fail(refusal);
                }
            }));

        var current = _surface.Book.Standing(commander, chapterKey)?.CurrentTrigger;
        var objective = AdventuresPage.Trigger(
            AdventuresPage.Sentence(next), _surface.State()?.Location?.StarSystem, current?.System, _copy?.Invoke());

        var ship = ShipObjectiveButtons.For(_surface, current, _nav, _prompts);

        return (objective, ship is null ? [change, write, refuse] : [ship, change, write, refuse]);
    }

    /// <summary>Asks whether to mark the detour <paramref name="key"/> done, and on yes fires it.</summary>
    private void MarkDetourDone(string? commander, string key)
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
            buttons.Children.Add(Act(AgainLabel(story), () => IfShown(commander, _status, () => Run(
                AgainDoing(story), () => _director.WriteNextAsync(commander, _surface.Now(), CancellationToken.None)))));
        }

        var body = new StackPanel { Spacing = 6 };

        if (_director.IsWriting(commander) && _director.Progress(commander) is { } writing)
        {
            var progress = new WriteProgressBar("Writing the chapter", () => _director.Progress(commander));
            progress.Show(writing);
            body.Children.Add(progress);
        }

        if (story.Refused.Count > 0)
        {
            body.Children.Add(AdventuresPage.Muted(RefusedLine(story)));
        }

        if ((story.Detour?.Key ?? story.CurrentChapter) is { } waitedOn && ObjectiveGroup(commander, waitedOn) is { } objective)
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

    /// <summary>The activities the Commander refused in this story, in words.</summary>
    internal static string RefusedLine(Story story) =>
        "Refused: " + string.Join(", ", story.Refused.Select(D47.Core.Adventures.RefusedActivities.Phrase)) + ".";

    private string Standing(Story story, string? commander) => "Your story — " + StandingOf(_director, story, commander).Clause;

    /// <summary>Where <paramref name="story"/> stands for <paramref name="commander"/>, in the order a write in flight outranks the story's own state.</summary>
    internal static StoryStanding StandingOf(StoryDirector director, Story story, string? commander)
    {
        var told = story.Chapters.Count;
        var next = (told + 1).ToString(CultureInfo.InvariantCulture);

        if (director.IsWriting(commander))
        {
            return new StoryStanding(StoryStandingKind.Writing, $"{(story.IsWritten ? "starting" : "writing")} chapter {next}…");
        }

        if (director.IsRewriting(commander))
        {
            return new StoryStanding(StoryStandingKind.Rewriting, "writing a different objective…");
        }

        if (story.IsWritten && director.WriteFailed(commander))
        {
            return new StoryStanding(StoryStandingKind.Failed, $"chapter {next} did not start. {director.NotStarted(commander)}".TrimEnd());
        }

        if (director.WriteFailed(commander))
        {
            return new StoryStanding(StoryStandingKind.Failed, $"chapter {next} could not be written.");
        }

        if (story.IsOff)
        {
            return new StoryStanding(
                StoryStandingKind.Off,
                story.IsWritten ? "switched off. No objectives or lines until you switch it on." : "switched off. No objectives, nudges or clues until you switch it on.");
        }

        return story.State == StoryState.Paused
            ? new StoryStanding(StoryStandingKind.Paused, $"paused, chapter {told.ToString(CultureInfo.InvariantCulture)} was abandoned.")
            : new StoryStanding(StoryStandingKind.UnderWay, $"chapter {told.ToString(CultureInfo.InvariantCulture)} under way.");
    }

    /// <summary>The button that tries the chapter that did not start again.</summary>
    internal static string AgainLabel(Story story) => story.IsWritten ? "Try again" : "Write it again";

    private static string AgainDoing(Story story) => story.IsWritten ? "Starting the chapter…" : "Writing…";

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

        if (!_director.Remembers(commander, card))
        {
            text.Children.Add(Labelled("The beacon", card.Beacon));
        }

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

        Button? gated = null;

        if (_director.NeedsGenderFor(card.Id))
        {
            text.Children.Add(GenderChoice(() =>
            {
                gated?.IsEnabled = !withoutOdyssey && _director.VoicesMissing(card.Id).Count == 0;
                ShowCast(cast, card.Id, commander);
            }));
        }

        var missing = _director.VoicesMissing(card.Id);

        if (missing.Count > 0)
        {
            text.Children.Add(AdventuresPage.Text("Before this story can start, its voices need:", TypeScale.Small, ThemeManager.GreyKey));

            foreach (var need in missing)
            {
                text.Children.Add(AdventuresPage.Text(need, TypeScale.Body));
            }
        }

        var actions = new ContentControl();

        void Draw()
        {
            if (string.Equals(commander, _surface.Commander(), StringComparison.Ordinal))
            {
                actions.Content = ReadingActions(card, status, commander, withoutOdyssey, missing.Count, out gated);
            }
        }

        void Changed() => Dispatcher.UIThread.Post(() =>
        {
            Draw();
            ShowCast(cast, card.Id, commander);
        });

        void Again(string line) => Dispatcher.UIThread.Post(() => status.Say(line));

        actions.AttachedToVisualTree += (_, _) =>
        {
            _director.Stories.Changed += Changed;
            _director.WritingChanged += Changed;
            _director.WritingAgain += Again;
            Draw();
        };
        actions.DetachedFromVisualTree += (_, _) =>
        {
            _director.Stories.Changed -= Changed;
            _director.WritingChanged -= Changed;
            _director.WritingAgain -= Again;
        };

        Draw();
        text.Children.Add(actions);

        return page;
    }

    /// <summary>
    /// The story page's buttons: Begin story, Continue story or Switch while the story is not the Commander's, otherwise "This is your story." with
    /// Write it again once its chapter could not be written, or why a written story's chapter did not start and Try again. <paramref name="gated"/> is the button the gender choice enables.
    /// </summary>
    private StackPanel ReadingActions(StoryCard card, StatusLine status, string? commander, bool withoutOdyssey, int missing, out Button? gated)
    {
        var current = _director.Stories.Current(commander);
        var stack = new StackPanel { Spacing = 8 };
        var bar = AdventuresPage.Buttons();
        bar.Margin = new Thickness(0, 10, 0, 0);
        gated = null;

        var shelved = IsShelved(commander, card);

        if (current is null || !string.Equals(current.Id, card.Id, StringComparison.OrdinalIgnoreCase))
        {
            stack.Children.Add(AdventuresPage.Muted(
                card.IsWritten ? shelved ? WrittenShelvedLine : WrittenPickingLine
                : shelved ? ShelvedLine
                : _director.Remembers(commander, card) ? PickingLineRemembered : PickingLine));
        }

        if (current is null)
        {
            Button? pick = null;
            pick = Act(shelved ? "Continue story" : "Begin story", () => Start(card, switching: false, status, pick, commander));
            pick.IsEnabled = !withoutOdyssey && GenderReady(card) && missing == 0;
            bar.Children.Add(gated = pick);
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
                card.IsWritten
                    ? WrittenSwitchBody(current, card.Title, shelved)
                    : SwitchBody(current.Title, card.Title, shelved, _director.Remembers(commander, card)),
                "Switch",
                () => Start(card, switching: true, status, switchTo, commander)));
            switchTo.IsEnabled = !withoutOdyssey && GenderReady(card) && missing == 0;
            bar.Children.Add(gated = switchTo);
        }
        else
        {
            stack.Children.Add(AdventuresPage.Muted("This is your story."));

            if (_surface.Recap is { } recap)
            {
                bar.Children.Add(Act("Story so far", () => IfShown(commander, status, () =>
                {
                    if (recap(null) is { } refusal)
                    {
                        status.Fail(refusal);
                        _surface.Say(refusal);
                    }
                })));
            }

            if (_director.WriteFailed(commander) && !_director.IsWriting(commander))
            {
                if (current.IsWritten && _director.NotStarted(commander) is { } why)
                {
                    stack.Children.Add(AdventuresPage.Text(why, TypeScale.Body));
                }

                bar.Children.Add(Act(AgainLabel(current), () => IfShown(commander, status, () => WriteAgain(current, status, commander))));
            }
        }

        if (bar.Children.Count > 0)
        {
            stack.Children.Add(bar);
        }

        return stack;
    }

    /// <summary>Writes the running story's owed chapter again from its page, saying the refusal if every draft fails.</summary>
    private void WriteAgain(Story story, StatusLine status, string? commander)
    {
        status.Say(AgainDoing(story));

        _ = Task.Run(async () =>
        {
            var refusal = await _director.WriteNextAsync(commander, _surface.Now(), CancellationToken.None).ConfigureAwait(false);

            Dispatcher.UIThread.Post(() => Written(refusal, status, commander, "The chapter has begun."));
        });
    }

    /// <summary>Shows and says a refusal, or shows <paramref name="begun"/> and, when <paramref name="open"/>, opens the chapter.</summary>
    private void Written(string? refusal, StatusLine status, string? commander, string begun, bool open = true)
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
    /// The Cast section: each primary member as a block with its picture, name, role and Change picture, two across. On the
    /// Commander's current story, the introduced members who are not primary follow.
    /// </summary>
    private void ShowCast(StackPanel holder, string storyId, string? commander)
    {
        holder.Children.Clear();
        PairCast(holder, storyId, commander);

        var members = _director.PrimaryCast(storyId);

        if (_director.Stories.Current(commander) is { } current && string.Equals(current.Id, storyId, StringComparison.Ordinal))
        {
            members = [.. members, .. _director.IntroducedCast(commander).Where(member => !member.Shown.Primary)];
        }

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

    /// <summary>
    /// Pairs the story's unpinned cast on the ship's provider off the UI thread, and draws the Cast section again when a
    /// pairing was written while the story's page is still the one shown.
    /// </summary>
    private void PairCast(StackPanel holder, string storyId, string? commander)
    {
        if (_surface.CastVoices?.PairStory is not { } pair)
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            if (!await pair(storyId, CancellationToken.None).ConfigureAwait(false))
            {
                return;
            }

            Dispatcher.UIThread.Post(() =>
            {
                if (_nav.TrailOf(PanelTab.Stories) is [.., var open] && open.Key == ReadPrefix + storyId)
                {
                    ShowCast(holder, storyId, commander);
                }
            });
        });
    }

    private bool GenderReady(StoryCard card) =>
        !_director.NeedsGenderFor(card.Id) || CommanderGender.IsSet(_director.Gender());

    /// <summary>"Your Commander is: a man / a woman", with the reason Pick waits while it is unset.</summary>
    private StackPanel GenderChoice(Action chosen)
    {
        var genders = new[] { CommanderGender.Man, CommanderGender.Woman };
        var segment = new Segment
        {
            ItemsSource = ["A man", "A woman"],
            SelectedIndex = Array.IndexOf(genders, _director.Gender()),
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        var why = AdventuresPage.Muted(StoryDirector.NeedsGender);
        why.IsVisible = segment.SelectedIndex < 0;

        Avalonia.Automation.AutomationProperties.SetName(segment, "Your Commander is");
        segment.SelectionChanged += (_, _) =>
        {
            if (segment.SelectedIndex >= 0)
            {
                _director.SetGender(genders[segment.SelectedIndex]);
                why.IsVisible = false;
                chosen();
            }
        };

        var stack = new StackPanel { Spacing = 4, Margin = new Thickness(0, 6, 0, 0) };
        stack.Children.Add(AdventuresPage.Text("Your Commander is", TypeScale.Small, ThemeManager.GreyKey));
        stack.Children.Add(segment);
        stack.Children.Add(why);
        return stack;
    }

    private void Start(StoryCard card, bool switching, StatusLine status, Button? button, string? commander)
    {
        if (!string.Equals(commander, _surface.Commander(), StringComparison.Ordinal))
        {
            status.Fail(CommanderChangedRefusal);
            return;
        }

        if (!card.IsWritten && !_surface.ModelAvailable())
        {
            status.Fail("A story needs a language model to write its chapters, and none is configured.");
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
        "Beginning a story makes its words your Backstory until it stops, and has the core write chapter one. Act one ends at a Guardian beacon "
        + "once your ship can reach it. While a story runs, the Guardian cores wait for its beacon scan. Pause or abandon the story to have them back at once.";

    internal const string PickingLineRemembered =
        "Beginning a story makes its words your Backstory until it stops, and has the core write chapter one. You scanned a Guardian beacon in an "
        + "earlier story, so this one opens with that scan behind you and its core comes aboard as it begins.";

    internal const string ShelvedLine =
        "You shelved this story. Continuing it brings it back paused where you left it, with its words as your Backstory; "
        + "Resume writes its chapter again from where you are.";

    internal const string WrittenPickingLine =
        "Beginning a story starts its first chapter. Its words and objectives are its author's, and your Backstory stays as it is.";

    internal const string WrittenShelvedLine = "You shelved this story. Continuing it goes on from where you left it.";

    /// <summary>The Switch confirmation's text when the story switched to is a written one.</summary>
    internal static string WrittenSwitchBody(Story from, string to, bool toShelved) =>
        $"{from.Title} is shelved{(from.IsWritten ? string.Empty : ": its chapter under way is dropped")}, and it waits, switched off, until you switch back to it. "
        + (toShelved ? $"{to} goes on from where you left it." : $"{to} begins with its first chapter.");

    /// <summary>The Switch confirmation's text: the current story is shelved, and the other is picked or comes back.</summary>
    internal static string SwitchBody(string from, string to, bool toShelved, bool remembers) =>
        $"{from} is shelved: its chapter under way is dropped, and it waits, switched off, until you switch back to it. "
        + (toShelved
            ? $"{to} comes back paused, with its words as your Backstory; Resume writes its chapter again from where you are."
            : "Your Backstory becomes this story's words, and "
              + (remembers ? "it opens with your last beacon scan behind you." : "the Guardian cores wait for its own beacon scan."));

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

        status.Say(shelved ? "Bringing the story back…" : card.IsWritten ? "Starting chapter one…" : "Writing chapter one…");

        _ = Task.Run(async () =>
        {
            var refusal = switching
                ? await _director.SwitchAsync(commander, card.Id, now, CancellationToken.None).ConfigureAwait(false)
                : await _director.PickAsync(commander, card.Id, now, CancellationToken.None).ConfigureAwait(false);

            Dispatcher.UIThread.Post(() => Written(
                refusal,
                status,
                commander,
                !shelved ? "Chapter one has begun."
                    : card.IsWritten ? $"{card.Title} is your story again."
                    : $"{card.Title} is your story again. Resume it to write its chapter.",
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

    private static Control Labelled(string label, string? text)
    {
        var stack = new StackPanel { Spacing = 2, Margin = new Thickness(0, 4, 0, 0), IsVisible = !string.IsNullOrWhiteSpace(text) };
        stack.Children.Add(AdventuresPage.Text(label, TypeScale.Small, ThemeManager.GreyKey));
        stack.Children.Add(AdventuresPage.Text(text ?? string.Empty, TypeScale.Body));
        return stack;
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
    Rewriting,
    Failed,
    Off,
    Paused,
    UnderWay,
}

/// <summary>A story's standing and the clause that says it, lower case, for a prefix to lead into.</summary>
internal readonly record struct StoryStanding(StoryStandingKind Kind, string Clause)
{
    /// <summary>The clause as a sentence of its own.</summary>
    public string Sentence => char.ToUpperInvariant(Clause[0]) + Clause[1..];
}
