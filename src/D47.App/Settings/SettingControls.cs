using System.Diagnostics;
using System.Globalization;
using D47.Core.Listening;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using D47.App.Timing;
using D47.App.Controls;
using D47.App.Input;
using D47.App.Theming;
using D47.Core;
using D47.Core.Capabilities;
using D47.App.Windowing;
using D47.Core.Audio;
using D47.Core.Capabilities.Builtin;
using D47.Core.Configuration;
using D47.Core.Coverage;
using D47.Core.Persona;

namespace D47.App.Settings;

internal sealed record SettingRowHost(
    SettingsService Settings,
    Control Resources,
    Func<bool> Refreshing,
    Func<string, string?, StatusLine, bool> Apply,
    Action Refresh,
    Func<string, string, StatusLine, bool> Move);

internal sealed record SettingServices(
    Func<CoverageReport>? Coverage,
    D47.Core.Actions.MacroStore? Macros,
    D47.Core.Persona.OwnPersonaStore? OwnPersonas,
    D47.Core.Checklists.ChecklistService? Checklists,
    SwitchEditing? Switches,
    LoreEditing? Lore,
    (D47.Core.Memory.MemoryBook Book, Func<DateTimeOffset> Now)? Memories,
    (D47.Core.Debrief.DebriefBook Book, Func<DateTimeOffset> Now, Func<D47.Core.Persona.Persona> Core)? Debrief,
    D47.Core.Logbook.LogbookBook? Logbook,
    (D47.Core.Diagnostics.Recording.RecordingLog Log, Func<DateTimeOffset> Now)? Recording,
    D47.Core.Input.BindingProfiles? BindingProfiles,
    IReadOnlyList<string> Reserved,
    Func<SpeechModel, IProgress<ModelProgress>, Task<ModelInstallResult>>? DownloadModel,
    SystemNameLookup? SystemNames = null,
    CustomVoicesEditing? CustomVoices = null,
    Action<CoverageItem>? ClearCoverage = null,
    ViewStateStore? ViewState = null,
    Func<CoverageItem, D47.App.Coverage.ToolExercise?>? ToolExercise = null,
    Func<D47.Core.Audio.OwnAudioReport>? OwnAudio = null,
    Action? OpenAudioFolder = null,
    Func<Action, Action>? WatchAudio = null,
    BindingConflictEditing? BindingConflicts = null);

/// <summary>What a system-name box needs: the lookup and the pause before asking.</summary>
public sealed record SystemNameLookup(
    Func<string, CancellationToken, Task<IReadOnlyList<D47.Core.Knowledge.SystemNameMatch>>> Lookup,
    TimeSpan? Pause = null);

internal readonly record struct SettingControl(Control Control, Action Refresh, (Control Block, string Words)? Under = null)
{
    /// <summary>A line drawn under the row, which keeps its reset and its layout; null for none.</summary>
    public Control? Below { get; init; }
}

/// <summary>Builds the control for each settings row.</summary>
internal sealed partial class SettingControls(SettingRowHost host, SettingServices services)
{
    /// <summary>One download at a time, and the row that is showing it.</summary>
    private bool _downloadingModel;


    /// <summary>The control for a row, its refresh action, and any block it draws under the row.</summary>
    public SettingControl Build(SettingRow row, StatusLine message)
    {
        // The whole Guardian Voice Effects group, drawn from its preset row.
        if (row is { Kind: SettingKind.Choice } && row.Key == SpeechCapability.GuardianPresetKey)
        {
            return BuildGuardianVoice(row, message);
        }

        // A voice row that may speak through Chatterbox, with its line under the row.
        if (row is { Kind: SettingKind.Choice, ChoiceClips: not null } && (row.AllowsFreeText || IsLongList(row)))
        {
            var (tile, refreshTile) = BuildDropdownTile(row, message, out var below);

            return new SettingControl(tile, refreshTile) { Below = below };
        }

        var (control, refresh) = BuildControl(row, message);

        return new SettingControl(control, refresh);
    }

    private (Control Control, Action Refresh) BuildControl(SettingRow row, StatusLine message)
    {
        switch (row.Kind)
        {
            // Rows that open a page or a window instead of offering a value: the coverage page.
            case SettingKind.Info when row.Key == DiagnosticsCapability.CoverageKey && services.Coverage is not null:
                return BuildCoverage(row);

            // The macro editor window.
            case SettingKind.Info when row.Key == MacroCapability.ListKey && services.Macros is not null:
                return BuildMacros(row);

            // The persona editor page.
            case SettingKind.Info when row.Key == PersonaCapability.OwnKey && services.OwnPersonas is not null:
                return BuildOwnPersonas(row);

            // The four status rows of Your own audio, and the page the Music row opens.
            case SettingKind.Info when row.Key == AudioCapability.OwnMusicKey && services.OwnAudio is not null:
                return BuildOwnAudioMusic();

            case SettingKind.Info when row.Key == AudioCapability.OwnCuesKey && services.OwnAudio is not null:
                return BuildOwnAudioStatus(report => report.CuesLine(), report => report.CuesHint());

            case SettingKind.Info when row.Key == AudioCapability.OwnBedsKey && services.OwnAudio is not null:
                return BuildOwnAudioStatus(report => report.BedsLine(), report => report.BedsHint());

            case SettingKind.Info when row.Key == AudioCapability.OwnWaitsKey && services.OwnAudio is not null:
                return BuildOwnAudioStatus(report => report.WaitsLine(), report => report.WaitsHint());

            case SettingKind.Info when row.Key == AudioCapability.OwnFolderKey && services.OwnAudio is not null:
                return BuildOwnAudioFolder(row);

            // The Custom voices page.
            case SettingKind.Info when row.Key == SpeechCapability.CustomVoicesKey && services.CustomVoices is not null:
                return BuildCustomVoices(row);

            // The third row that offers a window.
            case SettingKind.Info when row.Key == ChecklistCapability.SummaryKey && services.Checklists is not null:
                return BuildChecklists(row);

            // The saved binding profiles, each with a delete.
            case SettingKind.Info when row.Key == BindingProfilesCapability.ListKey && services.BindingProfiles is not null:
                return BuildBindingProfiles(row);

            // The HOTAS switches page.
            case SettingKind.Info when row.Key == SwitchCapability.ListKey && services.Switches is not null:
                return BuildSwitches(row);

            // The Binding conflicts page.
            case SettingKind.Info when row.Key == ListeningCapability.BindingConflictsKey && services.BindingConflicts is not null:
                return BuildBindingConflicts(row);

            // The fifth row that offers a window.
            case SettingKind.Info when row.Key == LoreCapability.BookKey && services.Lore is not null:
                return BuildLore(row);

            // The sixth row that offers a window.
            case SettingKind.Info when row.Key == MemoryCapability.StoreKey && services.Memories is not null:
                return BuildMemories(row);

            // The seventh, and the only one whose button starts work rather than opening something.

            // The eighth, and the only one behind which a button spends money.
            case SettingKind.Info when row.Key == LogbookCapability.StoreKey && services.Logbook is not null:
                return BuildLogbook(row);

            // The audio recorder page, the only one whose row also clears what the page shows.
            case SettingKind.Info when row.Key == PrivacyCapability.AudioRecordingKey && services.Recording is not null:
                return BuildAudioRecording(row);

            // The tenth, and the only one behind which nothing is written down by D47 at all until the
            // Commander presses something.
            case SettingKind.Info when row.Key == DebriefCapability.DirectionsKey && services.Debrief is not null:
                return BuildDebrief(row);

            // An Info row that also clears the state it describes.
            case SettingKind.Info when row.Press is not null || row.PressAsync is not null:
                return BuildPressable(row, message);

            // A disclosure that is consulted rather than read.
            case SettingKind.Info when row.ValueAsHint:
                return (new Avalonia.Controls.Panel(), () => { });

            // A summary with its full detail behind a one-press disclosure (#339).
            case SettingKind.Info when row.DetailBinding is not null:
                return BuildEgressDisclosure(row);

            case SettingKind.Info:
                return BuildInfo(row);

            case SettingKind.Toggle:
                return BuildToggle(row, message);

            // Free text, or a list too long to step through: a tile that opens the picker page, which stays
            // usable when the list is empty because the value can be typed.
            case SettingKind.Choice when row.AllowsFreeText || IsLongList(row):
                return BuildDropdownTile(row, message);

            case SettingKind.Choice:
                // Segment or stepper, by option count — always a stepper when the list comes from
                // ChoiceSource, since a run-time list can grow past a segment row's four (#274).
                return BuildChoice(row, message);

            case SettingKind.Number:
                return BuildNumber(row, message);

            case SettingKind.Secret:
                return BuildSecret(row, message);

            // One control for both, which is the whole of #217: what a bind row asks is "press the thing you
            // want", and which mechanisms are armed to hear it follows from the row rather than from a second
            // builder.
            case SettingKind.Hotkey:
            case SettingKind.HotasButton:
                return BuildBind(row, message);

            default:
                return BuildText(row, message);
        }
    }

    /// <summary>
    /// The read-out an Info row shows: a data block on Slab, or one tile per figure where the row reads
    /// its value as <see cref="SettingRow.Tiles"/>.
    /// </summary>
    private (Control, Action) BuildInfo(SettingRow row)
    {
        var (inset, text) = SettingsView.Report();

        if (row.Tiles is { } tiles)
        {
            var holder = new ContentControl { Content = inset };

            void RefreshTiles()
            {
                var current = host.Settings.Current;
                var figures = tiles(current);

                if (figures is not { Count: > 0 })
                {
                    text.Text = row.Binding?.Read(current);
                    holder.Content = inset;
                    return;
                }

                var built = figures
                    .Select(figure =>
                    {
                        var tile = Controls.StatTile.Build(figure.Label, figure.Value, Controls.StatInk.Figure);
                        tile.Classes.Add(SettingsView.DataBlockClass);
                        return (Control)tile;
                    })
                    .ToList();

                holder.Content = Controls.StatTile.Grid(built, maxColumns: 3);
            }

            return (holder, RefreshTiles);
        }

        return row.Binding?.Read is { } read
            ? (inset, () => text.Text = read(host.Settings.Current))
            : (inset, () => { });
    }

    /// <summary>
    /// The summary <see cref="BuildInfo"/> already draws, plus the full text behind a SHOW tile that
    /// reads HIDE while it is open (#339).
    /// </summary>
    private (Control, Action) BuildEgressDisclosure(SettingRow row)
    {
        var (summary, refreshSummary) = BuildInfo(row);

        var detail = new SelectableTextBlock
        {
            FontSize = TypeScale.Secondary,
            TextWrapping = TextWrapping.Wrap,
            IsVisible = false,
        };
        ThemeInk.Bind(detail, SelectableTextBlock.ForegroundProperty, ThemeManager.GreyKey);

        var block = new Border { Padding = new Thickness(14, 10), Child = detail, Classes = { SettingsView.DataBlockClass } };
        ThemeInk.Bind(block, Border.BackgroundProperty, ThemeManager.SlabKey);
        block[!Visual.IsVisibleProperty] = detail[!Visual.IsVisibleProperty];

        var toggle = new Button
        {
            Name = $"Disclose_{row.Key.Replace('.', '_')}",
            Content = "Show",
            HorizontalAlignment = HorizontalAlignment.Left,
        };

        toggle.Click += (_, _) =>
        {
            detail.IsVisible = !detail.IsVisible;
            toggle.Content = detail.IsVisible ? "Hide" : "Show";
        };

        var stack = new StackPanel { Spacing = 8, Children = { summary, toggle, block } };

        void Refresh()
        {
            refreshSummary();

            if (row.DetailBinding is { } read)
            {
                detail.Text = read(host.Settings.Current);
            }
        }

        return (stack, Refresh);
    }

    /// <summary>An info row with a button under it. <paramref name="open"/> returns false when there was nothing to open.</summary>
    private (Control, Action) OpenRow(
        SettingRow row,
        string name,
        string label,
        Func<Button, Task<bool>> open,
        Action? after = null,
        bool themeLook = false)
    {
        var (inset, refresh) = BuildInfo(row);

        var button = new Button
        {
            Name = name,
            Content = label,
            HorizontalAlignment = HorizontalAlignment.Left,
        };

        if (!themeLook)
        {
            button.FontSize = TypeScale.Body;
            button.Padding = new Thickness(8, 4);
        }

        button.Click += async (_, _) =>
        {
            if (await open(button))
            {
                (after ?? refresh)();
            }
        };

        return (new StackPanel { Spacing = 8, Children = { inset, button } }, refresh);
    }

    /// <summary>The Memories summary, plus the way into the book.</summary>
    private (Control, Action) BuildMemories(SettingRow row) =>
        OpenRow(row, "OpenMemories", "Open what D47 remembers", async open =>
        {
            if (services.Memories is not { } memories || TopLevel.GetTopLevel(open) is not Window owner)
            {
                return false;
            }

            await new Controls.MemoryDialog(memories.Book, memories.Now).Over(owner);

            return true;
        });

    /// <summary>The debrief summary, plus the way into the proposals.</summary>
    private (Control, Action) BuildDebrief(SettingRow row) =>
        OpenRow(row, "OpenDebrief", "Open what D47 has drafted", async open =>
        {
            if (services.Debrief is not { } debrief || open.FindAncestorOfType<Panel.PanelView>() is not { } panel)
            {
                return false;
            }

            await panel.Open(new Controls.DebriefPage(debrief.Book, debrief.Now, debrief.Core));

            return true;
        });

    private (Control, Action) BuildLore(SettingRow row) =>
        OpenRow(row, "OpenLore", "Open your notes", async open =>
        {
            if (services.Lore is not { } editing || TopLevel.GetTopLevel(open) is not Window owner)
            {
                return false;
            }

            await new Controls.LoreDialog(editing, Panel.PanelView.WaitSoundOf(open)).Over(owner);

            return true;
        });

    /// <summary>The Commander's log, behind a button (Phase 33).</summary>
    private (Control, Action) BuildLogbook(SettingRow row)
    {
        var (control, refresh) = OpenRow(row, "OpenLogbook", "Write up a session", async open =>
        {
            if (services.Logbook is not { } logbook || open.FindAncestorOfType<Panel.PanelView>() is not { } panel)
            {
                return false;
            }

            await panel.Open(new Controls.LogbookPage(logbook));

            return true;
        });

        if (services.Logbook is { } book)
        {
            void OnChanged() => Avalonia.Threading.Dispatcher.UIThread.Post(refresh);

            control.AttachedToVisualTree += (_, _) => book.Changed += OnChanged;
            control.DetachedFromVisualTree += (_, _) => book.Changed -= OnChanged;
        }

        return (control, refresh);
    }

    /// <summary>The binding profile summary, a save box, and one line per saved profile with Load and Delete buttons (#80, #2135).</summary>
    private (Control, Action) BuildBindingProfiles(SettingRow row)
    {
        var (inset, refreshSummary) = BuildInfo(row);
        var list = new StackPanel { Name = "BindingProfiles", Spacing = 4, Margin = new Thickness(14, 0, 0, 0) };

        var outcome = new TextBlock
        {
            Name = "BindingProfileOutcome",
            FontSize = TypeScale.Body,
            TextWrapping = TextWrapping.Wrap,
            IsVisible = false,
            Margin = new Thickness(14, 0, 0, 0),
        };

        void Show(D47.Core.Input.BindingProfileOutcome result)
        {
            outcome.Text = result.Reply;
            outcome.IsVisible = true;
        }

        var nameBox = new TextBox { Name = "BindingProfileName", Width = 240, PlaceholderText = "Profile name" };

        var save = new Button
        {
            Content = "Save",
            FontSize = TypeScale.Body,
            Padding = new Thickness(8, 4),
            IsEnabled = false,
        };

        nameBox.TextChanged += (_, _) => save.IsEnabled = !string.IsNullOrWhiteSpace(nameBox.Text);

        save.Click += (_, _) =>
        {
            if (services.BindingProfiles is { } store && !string.IsNullOrWhiteSpace(nameBox.Text))
            {
                Show(store.Save(nameBox.Text));
            }
        };

        var saveLine = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 12,
            Margin = new Thickness(14, 0, 0, 0),
            Children = { nameBox, save },
        };

        void Refresh()
        {
            refreshSummary();
            list.Children.Clear();

            if (services.BindingProfiles is not { } profiles)
            {
                return;
            }

            foreach (var name in profiles.Names)
            {
                var label = new TextBlock
                {
                    Text = name,
                    FontSize = TypeScale.Body,
                    MinWidth = 160,
                    VerticalAlignment = VerticalAlignment.Center,
                };

                var delete = new Button
                {
                    Content = "Delete",
                    FontSize = TypeScale.Body,
                    Padding = new Thickness(8, 4),
                    Classes = { SettingsView.DestructiveClass },
                };

                delete.Click += (_, _) => profiles.Delete(name);

                var load = new Button
                {
                    Content = "Load",
                    FontSize = TypeScale.Body,
                    Padding = new Thickness(8, 4),
                };

                load.Click += (_, _) => Show(profiles.Load(name));

                var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, Children = { label, load, delete } };
                list.Children.Add(line);
            }
        }

        var stack = new StackPanel { Spacing = 8, Children = { inset, saveLine, outcome, list } };

        if (services.BindingProfiles is { } store)
        {
            void OnChanged() => Avalonia.Threading.Dispatcher.UIThread.Post(Refresh);

            stack.AttachedToVisualTree += (_, _) => store.Changed += OnChanged;
            stack.DetachedFromVisualTree += (_, _) => store.Changed -= OnChanged;
        }

        return (stack, Refresh);
    }

    /// <summary>What the audio recorder holds, the way into reviewing it, and the wipe (#164).</summary>
    private (Control, Action) BuildAudioRecording(SettingRow row)
    {
        var (control, refresh) = OpenRow(row, "OpenAudioRecorder", "Review the recording", async open =>
        {
            if (services.Recording is not { } recording || open.FindAncestorOfType<Panel.PanelView>() is not { } panel)
            {
                return false;
            }

            await panel.Open(new Controls.AudioRecorderPage(recording.Log, recording.Now));

            return true;
        }, host.Refresh);

        var wipe = new Button
        {
            Name = $"Press_{row.Key.Replace('.', '_')}",
            Content = row.PressLabel,
            HorizontalAlignment = HorizontalAlignment.Left,
        };

        wipe.Click += (_, _) =>
        {
            RunPress(row);
            host.Refresh();
        };

        ((StackPanel)control).Children.Add(wipe);

        return (control, refresh);
    }

    private (Control, Action) BuildPressable(SettingRow row, StatusLine message)
    {
        var (inset, baseRefresh) = BuildInfo(row);

        var press = new Button
        {
            Name = $"Press_{row.Key.Replace('.', '_')}",
            Content = row.PressLabelFor?.Invoke() ?? row.PressLabel,
            FontSize = TypeScale.Body,
            Padding = new Thickness(8, 4),
            HorizontalAlignment = HorizontalAlignment.Left,
        };

        if (row.Destructive)
        {
            press.Classes.Add(SettingsView.DestructiveClass);
        }

        // A label computed from state discovered after the row was built — a pending update's version —
        // has to be re-read on every refresh, not only when the button is first drawn (#193).
        void refresh()
        {
            baseRefresh();

            if (row.PressLabelFor is { } label)
            {
                press.Content = label();
            }

            if (row.PressEnabled is { } enabled)
            {
                press.IsEnabled = enabled(host.Settings.Current);
            }

            if (row.PressVisible is { } visible)
            {
                press.IsVisible = visible();
            }
        }

        refresh();

        // Along the bottom of the button rather than across the row, because it is the button's work it is
        // reporting.
        var bar = new ProgressBar
        {
            Name = $"Progress_{row.Key.Replace('.', '_')}",
            Height = 3,
            Minimum = 0,
            Maximum = 1,
            IsVisible = false,
        };

        if (row.ConfirmPress)
        {
            WireConfirmPress(row, press, bar, message);
        }
        else if (row.PressAsync is { } running)
        {
            press.Click += async (_, _) => await RunPressAsync(row, running, press, bar, message);
        }
        else
        {
            press.Click += (_, _) =>
            {
                RunPress(row);

                // The whole surface rather than this row, because a press is not always about the row it is
                // on: binding a core to a ship changes what the row above says *and* what the list below it
                // says, and refreshing only the one pressed left the other one stating the state before the
                // press (Phase 35).
                host.Refresh();
            };
        }

        var pressed = new StackPanel
        {
            Spacing = 4,
            HorizontalAlignment = HorizontalAlignment.Left,
            Children = { press, bar },
        };

        // The introductions status is plain text on the button's line, not a block above it.
        if (row.Key == PersonaCapability.IntroductionsKey && inset is Border { Child: { } plain } block)
        {
            block.Child = null;
            plain.VerticalAlignment = VerticalAlignment.Center;
            pressed.VerticalAlignment = VerticalAlignment.Center;

            var line = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 16,
                Children = { plain, pressed },
            };

            return (line, refresh);
        }

        // Nothing to read means nothing to show above the button, so the inset stays out (#78).
        var stack = row.Binding?.Read is null
            ? new StackPanel { Spacing = 8, Children = { pressed } }
            : new StackPanel { Spacing = 8, Children = { inset, pressed } };

        if (row.Watch is { } watch)
        {
            Action? unwatch = null;

            stack.AttachedToVisualTree += (_, _) =>
                unwatch = watch(() => Dispatcher.UIThread.Post(refresh));
            stack.DetachedFromVisualTree += (_, _) => unwatch?.Invoke();
        }

        return (stack, refresh);
    }

    /// <summary>
    /// A press this row acts on only asks the first time: it arms the button, and the actual work
    /// waits for a second press inside the window. Nothing else on the panel is touched by the first
    /// press, and the ask lapses back to the row's own label on its own if the second press does not
    /// come — pressable exactly like any other row, so the headset ray reaches it too (#85).
    /// </summary>
    private void WireConfirmPress(SettingRow row, Button press, ProgressBar bar, StatusLine message)
    {
        var armed = false;
        IDisposable? lapse = null;

        void Disarm()
        {
            armed = false;
            press.Content = row.PressLabel;
            lapse?.Dispose();
        }

        void Arm()
        {
            armed = true;
            press.Content = "Press again to confirm";

            lapse?.Dispose();
            lapse = OneShot.Dispatcher(SettingsView.ConfirmPressWindow, Disarm);
        }

        press.Click += async (_, _) =>
        {
            if (!armed)
            {
                Arm();
                return;
            }

            Disarm();

            if (row.PressAsync is { } running)
            {
                await RunPressAsync(row, running, press, bar, message);
            }
            else
            {
                RunPress(row);
                host.Refresh();
            }
        };
    }

    /// <summary>Runs a row's press and tells the settings service whether it completed.</summary>
    private void RunPress(SettingRow row)
    {
        try
        {
            row.Press!();
        }
        catch
        {
            host.Settings.NotePress(row.Key, false);
            throw;
        }

        host.Settings.NotePress(row.Key, true);
    }

    /// <summary>Whether a long press is already running.</summary>
    private bool _pressing;

    /// <summary>A press that takes long enough to watch (#101).</summary>
    private async Task RunPressAsync(
        SettingRow row,
        LongPress running,
        Button press,
        ProgressBar bar,
        StatusLine message)
    {
        if (_pressing)
        {
            return;
        }

        _pressing = true;
        press.IsEnabled = false;
        bar.Value = 0;
        bar.IsVisible = true;
        message.IsVisible = false;

        try
        {
            var progress = new Progress<double>(fraction => bar.Value = fraction);
            string? said;

            try
            {
                said = await running(progress, CancellationToken.None);
            }
            catch
            {
                host.Settings.NotePress(row.Key, false);
                throw;
            }

            host.Settings.NotePress(row.Key, true);

            if (said is { Length: > 0 })
            {
                message.Say(said);
            }
        }
        catch (Exception ex) when (ex is D47.Core.Audio.TtsException or HttpRequestException or IOException
                                       or TaskCanceledException)
        {
            message.Fail($"{row.Label} could not be done: {ex.Message}");
        }
        finally
        {
            _pressing = false;
            press.IsEnabled = true;
            bar.IsVisible = false;

            // The whole surface, for the reason the plain press refreshes it: what a press changes is not
            // always the row it was on.
            host.Refresh();
        }
    }

    /// <summary>The coverage summary, plus the way into the whole list.</summary>
    private (Control, Action) BuildCoverage(SettingRow row) =>
        OpenRow(row, "OpenCoverage", "Show the list", async open =>
        {
            if (services.Coverage is null || open.FindAncestorOfType<Panel.PanelView>() is not { } panel)
            {
                return false;
            }

            await panel.Open(new Controls.CoveragePage(services.Coverage(), services.ClearCoverage, services.Coverage, services.ViewState,
                item => panel.OpenFound(item.Kind == D47.Core.Coverage.CoverageKind.Tool
                    ? new D47.Core.Interface.PanelFindResult(D47.Core.Interface.PanelFindKind.Page, item.Name, string.Empty, D47.App.Coverage.ToolPlaces.For(item.Id) ?? string.Empty, 1)
                    : new D47.Core.Interface.PanelFindResult(D47.Core.Interface.PanelFindKind.SettingRow, item.Name, string.Empty, item.Id, 1)),
                services.ToolExercise,
                key => host.Settings.Find(key)?.Applies(host.Settings.Current) ?? false));

            return true;
        }, () => { });

    /// <summary>A status line in white, with an optional grey sentence after it.</summary>
    private (Border Inset, Action Refresh) OwnAudioLine(Func<D47.Core.Audio.OwnAudioReport, string> line, Func<D47.Core.Audio.OwnAudioReport, string?>? hint)
    {
        var (inset, text) = SettingsView.Report();

        void Refresh()
        {
            var report = services.OwnAudio!();

            text.Inlines ??= [];
            text.Inlines.Clear();
            text.Inlines.Add(new Avalonia.Controls.Documents.Run(line(report)));

            if (hint?.Invoke(report) is { } sentence)
            {
                var grey = new Avalonia.Controls.Documents.Run(" " + sentence);
                grey[!Avalonia.Controls.Documents.TextElement.ForegroundProperty] = new Avalonia.Markup.Xaml.MarkupExtensions.DynamicResourceExtension(ThemeManager.GreyKey);
                text.Inlines.Add(grey);
            }
        }

        Refresh();

        return (inset, Refresh);
    }

    private (Control, Action) BuildOwnAudioStatus(Func<D47.Core.Audio.OwnAudioReport, string> line, Func<D47.Core.Audio.OwnAudioReport, string?> hint)
    {
        var (inset, refresh) = OwnAudioLine(line, hint);

        return (inset, refresh);
    }

    private static Button OwnAudioButton(string name, string label) => new()
    {
        Name = name,
        Content = label,
        FontSize = TypeScale.Body,
        Padding = new Thickness(8, 4),
        VerticalAlignment = VerticalAlignment.Stretch,
    };

    private static Grid Beside(Control inset, Control button)
    {
        var grid = new Grid { ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto)], ColumnSpacing = 2 };

        Grid.SetColumn(button, 1);
        grid.Children.Add(inset);
        grid.Children.Add(button);

        return grid;
    }

    /// <summary>The music line, with the tile that opens the page of every folder.</summary>
    private (Control, Action) BuildOwnAudioMusic()
    {
        var (inset, refresh) = OwnAudioLine(report => report.MusicLine(), null);
        var open = OwnAudioButton("OpenOwnAudio", "Your audio");

        open.Click += async (_, _) =>
        {
            if (open.FindAncestorOfType<Panel.PanelView>() is { } panel)
            {
                await panel.Open(new Controls.OwnAudioPage(services.OwnAudio!, services.OpenAudioFolder, services.WatchAudio));
            }
        };

        return (Beside(inset, open), refresh);
    }

    /// <summary>The folder, the button that opens it, and a warning while any file was ignored or skipped.</summary>
    private (Control, Action) BuildOwnAudioFolder(SettingRow row)
    {
        var (inset, text) = SettingsView.Report();
        text.Text = row.Binding?.Read(host.Settings.Current);
        text.FontFamily = new FontFamily(Fonts.MonoFamily);

        var notice = new Controls.Notice(Controls.NoticeLevel.Warning, inline: true) { Name = "OwnAudioWarning", IsVisible = false };
        var stack = new StackPanel { Spacing = 8, Children = { notice } };

        if (services.OpenAudioFolder is { } openFolder)
        {
            var open = OwnAudioButton("OpenAudioFolder", "Open audio folder");
            open.Click += (_, _) => openFolder();
            stack.Children.Insert(0, Beside(inset, open));
        }
        else
        {
            stack.Children.Insert(0, inset);
        }

        void Refresh()
        {
            var report = services.OwnAudio!();

            notice.IsVisible = report.HasWarning;

            if (report.HasWarning)
            {
                notice.Label = report.WarningLabel();
                notice.Text = report.WarningText();
                notice.Detail = report.WarningDetail();
            }
        }

        Refresh();

        return (stack, Refresh);
    }

    /// <summary>The Commander's own cores, plus the way into the editor (remediation.md 11, item 9).</summary>
    private (Control, Action) BuildOwnPersonas(SettingRow row)
    {
        var (control, showSummary) = OpenRow(row, "OpenOwnPersonas", OwnButtonLabel(), async open =>
        {
            if (services.OwnPersonas is null || open.FindAncestorOfType<Panel.PanelView>() is not { } panel)
            {
                return false;
            }

            await panel.Open(new Controls.PersonaPage(services.OwnPersonas));

            return true;
        }, host.Refresh);

        var stack = (StackPanel)control;
        var inset = stack.Children[0];
        var open = (Button)stack.Children[1];

        void Refresh()
        {
            showSummary();
            inset.IsVisible = PersonaCapability.OwnNames().Count == 0;
            open.Content = OwnButtonLabel();
        }

        if (services.OwnPersonas is { } store)
        {
            void OnChanged() => Avalonia.Threading.Dispatcher.UIThread.Post(host.Refresh);

            stack.AttachedToVisualTree += (_, _) => store.Changed += OnChanged;
            stack.DetachedFromVisualTree += (_, _) => store.Changed -= OnChanged;
        }

        return (stack, Refresh);
    }

    private static string OwnButtonLabel() => PersonaCapability.OwnNames().Count == 0 ? "Write a core" : "Manage";

    /// <summary>What Custom voices holds, plus the way into the page.</summary>
    private (Control, Action) BuildCustomVoices(SettingRow row) =>
        OpenRow(row, "OpenCustomVoices", "Custom voices", async open =>
        {
            if (services.CustomVoices is not { } editing || open.FindAncestorOfType<Panel.PanelView>() is not { } panel)
            {
                return false;
            }

            await panel.Open(new Controls.CustomVoicesPage(editing));

            return true;
        }, themeLook: true);

    /// <summary>The macro summary, plus the way into the editor.</summary>
    private (Control, Action) BuildMacros(SettingRow row) =>
        OpenRow(row, "OpenMacros", "Edit macros", async open =>
        {
            if (services.Macros is null || TopLevel.GetTopLevel(open) is not Window owner)
            {
                return false;
            }

            await new Controls.MacroDialog(services.Macros) { ReservedPhrases = services.Reserved }.Over(owner);

            return true;
        });

    /// <summary>The checklist summary, plus the way into the panel.</summary>
    private (Control, Action) BuildChecklists(SettingRow row) =>
        OpenRow(row, "OpenChecklist", "Open the checklist", open =>
        {
            if (open.GetSelfAndVisualAncestors().OfType<Panel.PanelView>().FirstOrDefault() is { } panel)
            {
                panel.Nav.Show("checklist");
            }

            return Task.FromResult(true);
        });

    /// <summary>The switch summary, plus the way into the walk.</summary>
    private (Control, Action) BuildSwitches(SettingRow row) =>
        OpenRow(row, "OpenSwitches", "Assign switches", OpenSwitchesAsync);

    /// <summary>Opens the Switch page on the panel <paramref name="from"/> is drawn on; false when there is none.</summary>
    private async Task<bool> OpenSwitchesAsync(Control from)
    {
        if (services.Switches is not { } editing || from.FindAncestorOfType<Panel.PanelView>() is not { } panel)
        {
            return false;
        }

        await panel.Open(new Controls.SwitchPage(
            editing.Store,
            editing.Reader,
            editing.Reconciler,
            editing.Now,
            editing.ExportPath,
            editing.Destinations(),
            editing.Settings,
            ((Panel.IPanelTabHost)panel).ColumnWidths,
            ((Panel.IPanelTabHost)panel).ColumnArrangements,
            panel.Prompts));

        return true;
    }

    /// <summary>How many of D47's bindings Elite binds too, beside the tile that opens the Binding conflicts page.</summary>
    private (Control, Action) BuildBindingConflicts(SettingRow row)
    {
        var editing = services.BindingConflicts!;
        var (inset, refresh) = BuildInfo(row);
        var open = OwnAudioButton("OpenBindingConflicts", "Binding conflicts");

        open.Click += async (_, _) =>
        {
            if (open.FindAncestorOfType<Panel.PanelView>() is { } panel)
            {
                await panel.Open(ConflictsPage(editing));
                refresh();
            }
        };

        var control = Beside(inset, open);
        Action? unwatch = null;

        control.AttachedToVisualTree += (_, _) =>
        {
            unwatch?.Invoke();
            unwatch = editing.Watch(() => Dispatcher.UIThread.Post(refresh));
        };

        control.DetachedFromVisualTree += (_, _) =>
        {
            unwatch?.Invoke();
            unwatch = null;
        };

        return (control, refresh);
    }

    /// <summary>The Binding conflicts page, its REBIND and UNBIND acting through this surface's settings; null without the conflicts' inputs.</summary>
    public Controls.BindingConflictsPage? NewBindingConflictsPage() =>
        services.BindingConflicts is { } editing ? ConflictsPage(editing) : null;

    private Controls.BindingConflictsPage ConflictsPage(BindingConflictEditing editing) =>
        new(
            host.Settings,
            editing,
            (slotKey, slot, message, listening) => CaptureBindAsync(
                host.Settings.Find(slotKey)!,
                slotKey,
                KindOf(slotKey) == SettingKind.HotasButton,
                slot,
                message,
                listening,
                fromConflicts: true),
            (slotKey, message) => host.Apply(slotKey, null, message),
            OpenSwitchesAsync);
}
