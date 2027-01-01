﻿using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Automation;
using Avalonia.Media;
using Avalonia.VisualTree;
using Avalonia.Threading;
using D47.App.Theming;
using D47.Core.Capabilities.Builtin;
using D47.Core.Configuration;
using D47.Core.Hotas;
using D47.Core.Input;
using D47.Core.Interface;

namespace D47.App.Controls;

/// <summary>Assigning HOTAS switches (Phase 21, items 2 and 4).</summary>
public sealed class SwitchPage : DialogPage
{
    public override string Crumb => "HOTAS switches";

    /// <summary>Fast enough that a flip is never missed between polls.</summary>
    private static readonly TimeSpan Period = TimeSpan.FromMilliseconds(50);

    private static readonly string[] States = ["On", "Off"];

    private static readonly string[] Views = ["VR", "Desktop"];

    /// <summary>The action picker's value for the headset view entry.</summary>
    private const string HeadsetId = "headset";

    private const string HeadsetWord = "Headset view (Virtual Desktop)";

    /// <summary>The action picker's value for the key chord entry.</summary>
    private const string ChordId = "chord";

    private const string ChordWord = "Key chord";

    /// <summary>Marks the cyan bar on the row for the position the switch is in.</summary>
    public const string HeldBarName = "SwitchHeldBar";

    /// <summary>Marks the word beside the button label of the position the switch is in.</summary>
    public const string HeldWordName = "SwitchHeldWord";

    /// <summary>Marks the ON / OFF control of a position, VR / DESKTOP while it means a headset view.</summary>
    public const string StateName = "SwitchPositionState";

    /// <summary>Marks the button that opens the page picker of a position.</summary>
    public const string PageButtonName = "SwitchPositionPage";

    /// <summary>The grey line under a sub-page that is not always there, by the sub-page's key.</summary>
    private static readonly IReadOnlyDictionary<string, string> Availability = new Dictionary<string, string>
    {
        [Panel.ChecklistPage.Suggestions.Key] = "Only while there are suggestions",
        [Panel.AdventuresPage.AskCrumb.Key] = "Only while D47's model and galaxy search are on",
    };

    /// <summary>The picker value for no page.</summary>
    private const string NoPage = "(nothing)";

    private const string NoAction = "";

    private const string TargetPrefix = "target:";

    private const string NothingWord = "Nothing";

    private const double ColumnGap = 8;

    public const string PositionsTable = "Switch.Positions";

    /// <summary>The controls of one position's row, built once and placed by the fields the Commander has arranged.</summary>
    private sealed record PositionRow(Control Mark, Control Button, Control Action, Control State, Control Page, Action<SwitchPosition?> Held, MutablePosition Source);

    private IReadOnlyList<TableField<PositionRow>> PositionFields() =>
    [
        new("Mark", new TableColumn("Mark", ColumnFit.Fixed) { Fixed = 3 }, row => row.Mark),
        new("Position", new TableColumn("Position"), row => row.Button)
        {
            Label = "Position",
            Sort = SortColumn<PositionRow>.Figure<int>("Position", row => row.Source.Button, SortDirection.Ascending),
            Filters = [],
        },
        new("Action", new TableColumn("Action", ColumnFit.Fill) { Min = 120 }, row => row.Action)
        {
            Label = "Action",
            Sort = SortColumn<PositionRow>.Text("Action", row => ActionWord(row.Source)),
            Filters = [ValueLists.One<PositionRow>("Action", row => ActionWord(row.Source), "No action")],
        },
        new("Means", new TableColumn("Means"), row => row.State)
        {
            Label = "Means",
            Sort = SortColumn<PositionRow>.Text("Means", row => row.Source.View?.ToString() ?? row.Source.State),
            Filters = [ValueLists.One<PositionRow>("Means", row => row.Source.View?.ToString() ?? row.Source.State, "No meaning")],
        },
        new("Page", new TableColumn("Page", ColumnFit.Fill) { Min = 120 }, row => row.Page)
        {
            Label = "Or opens a D47 page",
            Sort = SortColumn<PositionRow>.Text("Or opens a D47 page", row => _pageWords.GetValueOrDefault(row.Source.Destination, row.Source.Destination)),
            Filters = [ValueLists.One<PositionRow>("Page", row => _pageWords.GetValueOrDefault(row.Source.Destination, row.Source.Destination), "No page")],
        },
    ];

    private static string? ActionWord(MutablePosition position) =>
        position.Chord is not null ? ChordWord
        : position.View is not null ? HeadsetWord
        : (SwitchTargets.Find(position.Target)?.Name ?? FocusTargets.Find(position.Target)?.Name ?? PipTargets.Find(position.Target)?.Name)
          ?? Assignable.FirstOrDefault(known => known.Id == position.Action).Name;

    /// <summary>Only the actions Elite reports the state of, by the name a list shows.</summary>
    private static readonly IReadOnlyList<(string Id, string Name)> Assignable =
        [.. SwitchValidation.Assignable.Select(action => (action.Id, action.DisplayName ?? action.Label))];

    /// <summary>
    /// The pages a position may name instead (Phase 46): every root any surface registered, as the host
    /// collected them, so the list here and the spoken route read one vocabulary.
    /// </summary>
    private readonly List<string> _pageKeys = [];
    private readonly Dictionary<string, string> _pageWords = [];
    private readonly Dictionary<string, PanelDestination> _destinations = [];
    private int _pickSerial;

    private readonly SwitchStore _store;
    private readonly IHotasReader _reader;
    private readonly SwitchReconciler _reconciler;
    private readonly Func<DateTimeOffset> _now;
    private readonly string _exportPath;

    private readonly List<MutableSwitch> _switches;
    private readonly StackPanel _list = new() { Spacing = 2 };
    private readonly DispatcherTimer _timer;

    private readonly Notice _problems = new() { IsVisible = false };

    private readonly Border _walkCard;
    private readonly TextBlock _walkSays = new() { TextWrapping = TextWrapping.Wrap, FontSize = TypeScale.Body };
    private readonly Button _finish;
    private readonly Button _export;

    private SwitchCapture? _capture;

    private readonly LostDeviceFinder _finder = new();
    private readonly SettingsService? _settings;
    private readonly ArrangedTable<PositionRow> _positions;
    private readonly Panel.PanelPrompts? _prompts;

    public SwitchPage(
        SwitchStore store,
        IHotasReader reader,
        SwitchReconciler reconciler,
        Func<DateTimeOffset> now,
        string exportPath,
        IReadOnlyList<PanelDestination> destinations,
        SettingsService? settings = null,
        Panel.ColumnWidthMemory? columnWidths = null,
        Panel.ColumnArrangementMemory? columnArrangements = null,
        Panel.PanelPrompts? prompts = null)
    {
        _prompts = prompts;
        _positions = new ArrangedTable<PositionRow>(PositionsTable, PositionFields(), columnArrangements, columnWidths, ColumnGap, headName: "SwitchHead");
        _positions.Changed += Rebuild;
        _settings = settings;
        _store = store;
        _reader = reader;
        _reconciler = reconciler;
        _now = now;
        _exportPath = exportPath;
        _switches = [.. store.Switches.Select(MutableSwitch.From)];

        foreach (var key in new[] { RelativeTab.Next, RelativeTab.Previous })
        {
            _pageKeys.Add(key);
            _pageWords[key] = RelativeTab.Word(key)!;
        }

        foreach (var page in destinations)
        {
            _pageKeys.Add(page.Key);
            _destinations[page.Key] = page;
            _pageWords[page.Key] = page.SubPage is null ? page.Describe() : $"{page.Above.Word} › {page.Word}";
        }

        // A saved destination no surface offers right now is shown as its key rather than silently reset to
        // nothing: the row says it is not answered to, and the Commander decides, which is the same treatment
        // a switch whose device has gone gets.
        foreach (var key in _switches.SelectMany(mapping => mapping.Positions).Select(position => position.Destination))
        {
            if (key.Length > 0 && !_pageKeys.Contains(key))
            {
                _pageKeys.Add(key);
                _pageWords[key] = key;
            }
        }

        Title = "HOTAS switches";

        var assign = new Button { Content = "Assign a switch" };
        assign.Click += (_, _) => StartWalk();

        var save = new Button { Content = "Save", MinWidth = 110 };
        save.Click += (_, _) => Save();

        var close = new Button { Content = "Close", MinWidth = 110 };
        close.Click += (_, _) => Close();

        _finish = new Button { Content = "Finish", IsVisible = false };
        _finish.Click += (_, _) => FinishWalk();

        _export = new Button { Content = "Export the capture report", IsVisible = false };
        _export.Click += (_, _) => Export();

        var cancel = new Button { Content = "Cancel" };
        cancel.Click += (_, _) => EndWalk();

        _walkCard = new Border
        {
            Padding = new Thickness(14, 12),
            IsVisible = false,
            Child = new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    _walkSays,
                    new WrapPanel { ItemSpacing = Gaps.Tile, LineSpacing = Gaps.Tile, Children = { _finish, _export, cancel } },
                },
            },
        };

        ThemeInk.Bind(_walkCard, Border.BackgroundProperty, ThemeManager.SlabKey);
        ThemeInk.Bind(_walkSays, TextBlock.ForegroundProperty, ThemeManager.WhiteKey);
        var header = new TextBlock
        {
            Text = $"Saved to {store.Path}. This is the same file you can edit by hand.",
            FontSize = TypeScale.Secondary,
            TextWrapping = TextWrapping.Wrap,
        };
        ThemeInk.Bind(header, TextBlock.ForegroundProperty, ThemeManager.GreyKey);

        var root = new StackPanel { Spacing = 12, Children = { header, _problems, _walkCard, _list } };

        Modal.Apply(this, "HOTAS", Title, root, [assign, save, close]);

        _timer = new DispatcherTimer { Interval = Period };
        _timer.Tick += (_, _) => Sample();

        Rebuild();
        ShowProblems();
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        _positions.Reopen();
        Rebuild();
        _timer.Start();
    }

    protected override void OnClosed(EventArgs e)
    {
        _timer.Stop();
        base.OnClosed(e);
    }

    private void StartWalk()
    {
        _capture = new SwitchCapture();
        _walkCard.IsVisible = true;
        _finish.IsVisible = true;
        _export.IsVisible = false;
        _walkSays.Text = "Move the switch to each position in turn, and pause at each one.";

        if (_reader.Unavailable is { Length: > 0 } why)
        {
            _walkSays.Text = why;
        }
    }

    private void EndWalk()
    {
        _capture = null;
        _walkCard.IsVisible = false;
        _finish.IsVisible = false;
        _export.IsVisible = false;
    }

    private void FinishWalk()
    {
        if (_capture is not { } capture)
        {
            return;
        }

        var result = capture.Finish(_now());
        _walkSays.Text = result.Says;
        _finish.IsVisible = false;

        // The report is offered on a decline and not on a success, because a walk that worked is not evidence
        // of anything.
        _export.IsVisible = result.IsDeclined;

        if (!result.IsCaptured)
        {
            return;
        }

        _switches.Add(new MutableSwitch
        {
            Name = Unused("new switch"),
            DeviceId = result.DeviceId,
            Device = result.Device,
            Positions = [.. result.Positions.Select(position => new MutablePosition { Button = position.Button })],
        });

        EndWalk();
        Rebuild();
    }

    private void Export()
    {
        if (_capture is not { } capture)
        {
            return;
        }

        try
        {
            _store.Files.WriteText(_exportPath, capture.Export());
            _walkSays.Text = $"Written to {_exportPath}.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _walkSays.Text = $"The report could not be written: {ex.Message}";
        }

        _export.IsVisible = false;
    }

    /// <summary>One poll of the hardware.</summary>
    internal void Sample()
    {
        var readings = _reader.Poll();

        if (_capture is { } capture)
        {
            var result = capture.Poll(_now(), readings);
            _walkSays.Text = result.Says;

            if (result.IsDeclined)
            {
                _finish.IsVisible = false;
                _export.IsVisible = true;
                _capture = capture;
            }
        }
        else
        {
            // Not during a walk, so one flip is never both a position walked and a device found.
            Find(readings);
        }

        foreach (var control in _list.Children.OfType<Border>())
        {
            if (control.Tag is Action refresh)
            {
                refresh();
            }
        }
    }

    /// <summary>Re-points the switches of a missing device when one of them is flipped on another.</summary>
    private void Find(IReadOnlyList<HotasReading> readings)
    {
        var result = _finder.Poll(readings, _store.Switches);

        foreach (var (name, why) in result.Refused)
        {
            foreach (var mapping in Stored(name))
            {
                mapping.Note = why;
                mapping.NoteIsRefusal = true;
            }
        }

        if (result.Found is not { } found)
        {
            return;
        }

        // Re-read first, so a hand edit or another open page that has already moved these switches is not undone.
        _store.Poll();

        var stored = _store.Switches;
        var moved = found.Count(stored);

        if (moved == 0)
        {
            return;
        }

        // Written straight away, and from the stored set rather than this page's working copy, so the page's own
        // unsaved edits stay unsaved.
        _store.Save(found.Apply(stored));
        _store.Poll();

        IReadOnlyList<string> buttons = [];

        if (_settings is not null)
        {
            var next = found.RepointButtons(_settings.Current, out var repointed);

            if (repointed.Count > 0)
            {
                var slot = ButtonSlots.All.First(slot => slot.Named == repointed[0]);

                _settings.Replace(slot.Key, _ => next);

                // Replace does not report a write that failed.
                if (_settings.Current == next)
                {
                    buttons = repointed;
                }
            }
        }

        var says = found.Says(moved, buttons);

        foreach (var mapping in _switches.Where(mapping => found.Covers(mapping.DeviceId, mapping.Device, mapping.StoredName)))
        {
            mapping.DeviceId = found.NewId;

            if (found.Fills)
            {
                mapping.Device = found.Device;
            }

            mapping.Note = says;
            mapping.NoteIsRefusal = false;
        }
    }

    /// <summary>The working copies of the stored switch with this name.</summary>
    private IEnumerable<MutableSwitch> Stored(string name) =>
        _switches.Where(mapping => string.Equals(mapping.StoredName, name, StringComparison.OrdinalIgnoreCase));

    private void Save()
    {
        if (ChordRefusals().Count > 0)
        {
            ShowProblems();
            return;
        }

        _store.Save([.. _switches.Select(mapping => mapping.ToMapping())]);

        // Re-read rather than trusting what was just written, so what the panel shows next is the validated
        // set — the same rule the macro editor follows, and the same reason.
        _store.Poll();

        _switches.Clear();
        _switches.AddRange(_store.Switches.Select(MutableSwitch.From));

        Rebuild();
        ShowProblems();
    }

    private void ShowProblems()
    {
        var lines = _store.Problems.Select(problem => $"{problem.Name}: {problem.Reason}").Concat(ChordRefusals()).ToList();

        _problems.IsVisible = lines.Count > 0;
        _problems.Text = string.Join("\n", lines);
    }

    /// <summary>One line for each chord on the page that cannot be sent, naming its switch.</summary>
    private List<string> ChordRefusals() =>
    [
        .. _switches.SelectMany(mapping => mapping.Positions
            .Where(position => position.Chord is not null && KeyChord.Problem(position.Chord) is not null)
            .Select(position => $"{mapping.Name.Trim()}: {KeyChord.Problem(position.Chord!)}")),
    ];

    private void Rebuild()
    {
        _list.Children.Clear();
        _positions.Refresh();

        if (_switches.Count == 0)
        {
            var empty = new TextBlock
            {
                Text = "No switches yet. Press \"Assign a switch\" and walk one through its positions — "
                       + "D47 has no way to know what your stick looks like until you show it.",
                FontSize = TypeScale.Body,
                TextWrapping = TextWrapping.Wrap,
            };

            ThemeInk.Bind(empty, TextBlock.ForegroundProperty, ThemeManager.GreyKey);
            _list.Children.Add(empty);
            return;
        }

        var built = _switches.ToDictionary(mapping => mapping, mapping => mapping.Positions.Select(position => BuildPosition(mapping, position)).ToList());
        IReadOnlyList<PositionRow> every = [.. built.Values.SelectMany(rows => rows)];

        _list.Children.Add(Panel.LedgerTables.Arranger(_positions, every, _prompts));

        if (ColumnFilter.Empty(_positions, every) is { } hidden)
        {
            _list.Children.Add(hidden);
        }

        foreach (var mapping in _switches)
        {
            _list.Children.Add(BuildSwitch(mapping, built[mapping]));
        }
    }

    private Control BuildSwitch(MutableSwitch mapping, IReadOnlyList<PositionRow> rows)
    {
        var name = new TextBox { Text = mapping.Name, Width = 260 };
        name.TextChanged += (_, _) => mapping.Name = name.Text ?? string.Empty;

        var remove = new Button { Content = "Remove", Classes = { "destructive" } };
        remove.Click += (_, _) =>
        {
            _switches.Remove(mapping);
            Rebuild();
        };

        var health = new TextBlock
        {
            FontSize = TypeScale.Secondary,
            TextWrapping = TextWrapping.Wrap,
        };

        ThemeInk.Bind(health, TextBlock.ForegroundProperty, ThemeManager.GreyKey);

        var found = new TextBlock
        {
            FontSize = TypeScale.Secondary,
            TextWrapping = TextWrapping.Wrap,
            IsVisible = false,
        };

        ThemeInk.Bind(found, TextBlock.ForegroundProperty, ThemeManager.WhiteKey);

        var collided = false;

        var positions = new StackPanel { Spacing = 6, Margin = new Thickness(0, 8, 0, 0), Children = { _positions.Header() } };
        var holds = new List<Action<SwitchPosition?>>();

        foreach (var built in ColumnFilter.HidesRows(_positions) ? [] : _positions.Shown(rows))
        {
            positions.Children.Add(_positions.Row(built));
            holds.Add(built.Held);
        }

        // Ruled rather than a list row: the box and the choices are Tile, and vanish on a Tile row.
        var card = new Border
        {
            Padding = new Thickness(0, 12),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Child = new StackPanel
            {
                Spacing = 4,
                Children =
                {
                    new WrapPanel { ItemSpacing = Gaps.Tile, LineSpacing = Gaps.Tile, Children = { name, remove } },
                    positions,
                    health,
                    found,
                },
            },
        };

        ThemeInk.Bind(card, Border.BorderBrushProperty, ThemeManager.LineKey);

        // Refreshed on every sample, so a device that has just gone away — a 4x32 mode change, an unplugged
        // throttle — says so on this card while the page is still open.
        card.Tag = new Action(() =>
        {
            var state = _reconciler.States.FirstOrDefault(s =>
                string.Equals(s.Name, mapping.Name, StringComparison.OrdinalIgnoreCase));

            // A refusal is about a device that is missing, so it goes once the switch is read again.
            if (mapping.NoteIsRefusal && state?.Health is not (null or SwitchHealth.Reassign or SwitchHealth.Waiting))
            {
                mapping.Note = string.Empty;
                mapping.NoteIsRefusal = false;
            }

            found.Text = mapping.Note;
            found.IsVisible = mapping.Note.Length > 0;

            foreach (var held in holds)
            {
                held(state?.Position);
            }

            // The collision first, because it is the one line that explains a switch doing the opposite of
            // what it was asked — and unlike the other two it is a fault in the setup rather than a state of
            // the flight (#147).
            health.Text = state is null
                ? "Not being reconciled yet — save to start."
                : $"{(state.Collides is { } collides
                    ? collides
                    : state.Disagrees is { } disagrees
                        ? $"{state.Note} Sitting against the game: {disagrees}.".TrimStart()
                        : state.Note)} {state.Reversed}".Trim();

            health.IsVisible = health.Text is { Length: > 0 };

            // A collision is a fault in the setup, so it is Red; every other note is Grey.
            if (state?.Collides is not null != collided)
            {
                collided = !collided;
                ThemeInk.Bind(health, TextBlock.ForegroundProperty, collided ? ThemeManager.RedKey : ThemeManager.GreyKey);
            }
        });

        return card;
    }

    /// <summary>One position: the button, what it means, ON or OFF, or the page it opens.</summary>
    private PositionRow BuildPosition(MutableSwitch mapping, MutablePosition position)
    {
        var bar = new Border
        {
            Name = HeldBarName,
            Height = TypeScale.MinimumTarget,
            VerticalAlignment = VerticalAlignment.Top,
            IsVisible = false,
        };
        ThemeInk.Bind(bar, Border.BackgroundProperty, ThemeManager.CyanKey);

        var label = new TextBlock
        {
            Text = (position.Button is { } button ? $"button {button}" : "nothing held").ToUpperInvariant(),
            FontFamily = new FontFamily(Fonts.MonoFamily),
            FontSize = TypeScale.Control,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var heldWord = new TextBlock
        {
            Name = HeldWordName,
            Text = "HELD",
            FontFamily = new FontFamily(Fonts.ChromeFamily),
            FontSize = TypeScale.Caption,
            FontWeight = FontWeight.SemiBold,
            LetterSpacing = TypeScale.Caption * Fonts.ChromeTracking,
            VerticalAlignment = VerticalAlignment.Center,
            IsVisible = false,
        };

        ThemeInk.Bind(heldWord, TextBlock.ForegroundProperty, ThemeManager.CyanKey);

        var buttonCell = new Grid
        {
            Height = TypeScale.MinimumTarget,
            VerticalAlignment = VerticalAlignment.Top,
            Children =
            {
                new WrapPanel
                {
                    ItemSpacing = 8,
                    LineSpacing = 2,
                    VerticalAlignment = VerticalAlignment.Center,
                    Children = { label, heldWord },
                },
            },
        };

        var action = new InlinePicker { Label = "Action", VerticalAlignment = VerticalAlignment.Top };
        var state = new Segment
        {
            Name = StateName,
            ItemsSource = position.View is null ? States : Views,
            SelectedIndex = position.State == "off" ? 1 : 0,
            Height = TypeScale.MinimumTarget,
            VerticalAlignment = VerticalAlignment.Top,
        };

        var pageWord = new TextBlock
        {
            FontFamily = new FontFamily(Fonts.ChromeFamily),
            FontSize = TypeScale.Tip,
            FontWeight = FontWeight.Medium,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var chevron = new TextBlock
        {
            Text = "›",
            FontSize = TypeScale.Body,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(8, 0, 0, 0),
        };

        ThemeInk.Bind(chevron, TextBlock.ForegroundProperty, ThemeManager.AKey);
        DockPanel.SetDock(chevron, Dock.Right);

        var pageButton = new Button
        {
            Name = PageButtonName,
            Content = new DockPanel { Children = { chevron, pageWord } },
            MinHeight = TypeScale.MinimumTarget,
            Padding = new Thickness(12, 4),
            VerticalAlignment = VerticalAlignment.Top,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center,
        };

        pageButton.Classes.Add(ListRow.Class);
        AutomationProperties.SetName(pageButton, "Page");

        ChordPicker? chordPicker = null;
        var stateCell = new Avalonia.Controls.Panel { VerticalAlignment = VerticalAlignment.Top, Children = { state } };

        void Draw()
        {
            var named = Assignable.FirstOrDefault(known => known.Id == position.Action);
            var entries = new List<InlinePickerEntry> { new InlinePickerOption(NoAction, NothingWord, ThemeManager.GreyKey) };
            entries.AddRange(Assignable.Select(known => new InlinePickerOption(known.Id, known.Name, ThemeManager.WhiteKey)));
            entries.Add(new InlinePickerHeading("Several at once"));
            entries.AddRange(SwitchTargets.All.Select(target =>
                new InlinePickerOption(TargetPrefix + target.Id, target.Name, ThemeManager.WhiteKey)));
            entries.Add(new InlinePickerHeading("What is open"));
            entries.AddRange(FocusTargets.All.Select(focus =>
                new InlinePickerOption(TargetPrefix + focus.Id, focus.Name, ThemeManager.WhiteKey)));
            entries.Add(new InlinePickerHeading("Power distributor"));
            entries.AddRange(PipTargets.All.Select(pips =>
                new InlinePickerOption(TargetPrefix + pips.Id, pips.Name, ThemeManager.WhiteKey)));
            entries.Add(new InlinePickerHeading("Headset"));
            entries.Add(new InlinePickerOption(HeadsetId, HeadsetWord, ThemeManager.WhiteKey));
            entries.Add(new InlinePickerHeading("Outside Elite"));
            entries.Add(new InlinePickerOption(ChordId, ChordWord, ThemeManager.WhiteKey));

            var headset = position.View is not null;
            var chord = position.Chord is not null;
            var target = SwitchTargets.Find(position.Target);
            var focus = FocusTargets.Find(position.Target);
            var split = PipTargets.Find(position.Target);
            var targetId = target?.Id ?? focus?.Id ?? split?.Id;
            var targetName = target?.Name ?? focus?.Name ?? split?.Name;

            action.Show(
                entries,
                chord ? ChordId : headset ? HeadsetId : targetId is null ? position.Action : TargetPrefix + targetId,
                chord ? ChordWord : headset ? HeadsetWord : targetName ?? named.Name ?? NothingWord,
                chord || headset || targetId is not null || named.Name is not null ? ThemeManager.WhiteKey : ThemeManager.GreyKey,
                null);

            if (position.Chord is { } held)
            {
                if (chordPicker is null)
                {
                    chordPicker = new ChordPicker();
                    chordPicker.Changed += (_, changed) =>
                    {
                        position.Chord = changed;
                        ShowProblems();
                    };
                }

                chordPicker.Chord = held;

                if (!stateCell.Children.Contains(chordPicker))
                {
                    stateCell.Children.Add(chordPicker);
                }
            }
            else if (chordPicker is not null)
            {
                stateCell.Children.Remove(chordPicker);
            }

            state.IsVisible = !chord;
            state.IsEnabled = headset || (position.Action.Length > 0 && targetId is null);

            var choices = headset ? Views : States;

            if (!ReferenceEquals(state.ItemsSource, choices))
            {
                state.ItemsSource = choices;
            }

            state.SelectedIndex = headset
                ? (position.View == D47.Core.Vr.HeadsetView.Desktop ? 1 : 0)
                : position.State == "off" ? 1 : 0;

            pageWord.Text = position.Destination.Length > 0
                ? _pageWords.GetValueOrDefault(position.Destination, position.Destination)
                : NothingWord;

            ThemeInk.Bind(pageWord, TextBlock.ForegroundProperty, position.Destination.Length > 0 ? ThemeManager.WhiteKey : ThemeManager.GreyKey);
        }

        action.Picked += (_, id) =>
        {
            if (id.StartsWith(TargetPrefix, StringComparison.Ordinal))
            {
                position.Target = id[TargetPrefix.Length..];
                position.Action = string.Empty;
                position.Destination = string.Empty;
                position.View = null;
                position.Chord = null;
            }
            else if (id == HeadsetId)
            {
                position.Action = string.Empty;
                position.Target = string.Empty;
                position.Destination = string.Empty;
                position.View ??= D47.Core.Vr.HeadsetView.Vr;
                position.Chord = null;
            }
            else if (id == ChordId)
            {
                position.Action = string.Empty;
                position.Target = string.Empty;
                position.Destination = string.Empty;
                position.View = null;
                position.Chord ??= ChordPicker.Default;
            }
            else
            {
                position.Action = id;
                position.Target = string.Empty;
                position.View = null;
                position.Chord = null;

                if (id.Length > 0)
                {
                    position.Destination = string.Empty;
                }
            }

            Draw();
            ShowProblems();
        };

        state.SelectionChanged += (_, _) =>
        {
            if (position.View is not null)
            {
                position.View = state.SelectedIndex == 1 ? D47.Core.Vr.HeadsetView.Desktop : D47.Core.Vr.HeadsetView.Vr;
            }
            else
            {
                position.State = state.SelectedIndex == 1 ? "off" : "on";
            }
        };

        var key = $"switch-page:{++_pickSerial}";

        pageButton.Click += (_, _) =>
        {
            if (this.FindAncestorOfType<Panel.PanelView>()?.Prompts is not { } prompts)
            {
                return;
            }

            prompts.Pick(
                key,
                PickerWord(mapping, position),
                new PickerRequest
                {
                    Prompt = PickerWord(mapping, position),
                    Help = "Flipping the switch to this position opens the page on D47's panel.",
                    Choices = [NoPage, .. _pageKeys],
                    Describe = PickedWord,
                    GroupOf = GroupOf,
                    IsNested = value => _destinations.TryGetValue(value, out var page) && page.SubPage is not null,
                    DetailOf = value => Availability.GetValueOrDefault(value),
                    Current = position.Destination.Length > 0 ? position.Destination : NoPage,
                    ChoiceNoun = "pages",
                },
                result => TakePage(position, result.Value, Draw));
        };

        Draw();

        bool? wasHeld = null;

        void Held(SwitchPosition? at)
        {
            var held = at is not null && at.Button == position.Button;

            if (held == wasHeld)
            {
                return;
            }

            wasHeld = held;
            bar.IsVisible = held;
            heldWord.IsVisible = held;
            ThemeInk.Bind(label, TextBlock.ForegroundProperty, held ? ThemeManager.CyanKey : ThemeManager.GreyKey);
        }

        Held(null);

        return new PositionRow(bar, buttonCell, action, stateCell, pageButton, Held, position);
    }

    private static string PickerWord(MutableSwitch mapping, MutablePosition position) =>
        $"{mapping.Name} · {(position.Button is { } button ? $"Button {button}" : "Position")} D47 page";

    /// <summary>A page's word alone; its group head names the tab.</summary>
    private string PickedWord(string value) =>
        value == NoPage ? NothingWord
        : RelativeTab.Word(value) is { } relative ? relative
        : _destinations.TryGetValue(value, out var page) ? page.Word
        : value;

    /// <summary>The tab a page sits under, as the bar draws it; null for nothing and for a key no surface offers.</summary>
    private string? GroupOf(string value) =>
        _destinations.TryGetValue(value, out var page) ? TabWord(page.Tab) : null;

    private static string TabWord(PanelTab tab) => tab.ToString().ToUpperInvariant();

    /// <summary>Applies a page chosen in the picker; naming a page clears the action.</summary>
    private static void TakePage(MutablePosition position, string? chosen, Action redraw)
    {
        if (chosen is null)
        {
            return;
        }

        position.Destination = chosen == NoPage ? string.Empty : chosen;

        if (position.Destination.Length > 0)
        {
            position.Action = string.Empty;
            position.Target = string.Empty;
            position.View = null;
            position.Chord = null;
        }

        redraw();
    }

    /// <summary>A name nothing else has, so a second capture does not collide with the first.</summary>
    private string Unused(string wanted)
    {
        if (_switches.All(mapping => !string.Equals(mapping.Name, wanted, StringComparison.OrdinalIgnoreCase)))
        {
            return wanted;
        }

        for (var index = 2; index < SwitchValidation.MaxSwitches + 2; index++)
        {
            var candidate = $"{wanted} {index}";

            if (_switches.All(mapping => !string.Equals(mapping.Name, candidate, StringComparison.OrdinalIgnoreCase)))
            {
                return candidate;
            }
        }

        return wanted;
    }

    /// <summary>The editor's working copy.</summary>
    private sealed class MutableSwitch
    {
        public string Name { get; set; } = string.Empty;

        public string DeviceId { get; set; } = string.Empty;

        public string Device { get; set; } = string.Empty;

        public List<MutablePosition> Positions { get; init; } = [];

        /// <summary>The name in the switch file, or empty for a switch not saved yet.</summary>
        public string StoredName { get; init; } = string.Empty;

        /// <summary>What the last flip on this page said about this switch's missing device.</summary>
        public string Note { get; set; } = string.Empty;

        public bool NoteIsRefusal { get; set; }

        public static MutableSwitch From(SwitchMapping mapping) => new()
        {
            Name = mapping.Name,
            StoredName = mapping.Name,
            DeviceId = mapping.DeviceId,
            Device = mapping.Device,
            Positions =
            [
                .. mapping.Positions.Select(position => new MutablePosition
                {
                    Button = position.Button,
                    Action = position.Action ?? string.Empty,
                    Target = position.Target ?? string.Empty,
                    State = position.State == DesiredState.Off ? "off" : "on",
                    Destination = position.Destination ?? string.Empty,
                    View = position.View,
                    Chord = position.Chord,
                }),
            ],
        };

        public SwitchMapping ToMapping() => new()
        {
            Name = Name.Trim(),
            DeviceId = DeviceId,
            Device = Device,
            Positions =
            [
                .. Positions.Select(position => new SwitchPosition(
                    position.Button,
                    position.Action.Length == 0 ? null : position.Action,
                    position.State == "off" ? DesiredState.Off : DesiredState.On,
                    position.Destination.Length == 0 ? null : position.Destination,
                    position.View,
                    position.Target.Length == 0 ? null : position.Target,
                    position.Chord)),
            ],
        };
    }

    private sealed class MutablePosition
    {
        public int? Button { get; set; }

        public string Action { get; set; } = string.Empty;

        public string Target { get; set; } = string.Empty;

        public string State { get; set; } = "on";

        /// <summary>The root key of a page, or empty.</summary>
        public string Destination { get; set; } = string.Empty;

        public D47.Core.Vr.HeadsetView? View { get; set; }

        /// <summary>A chord set in the file, kept until anything is picked for this position.</summary>
        public KeyChord? Chord { get; set; }
    }
}
