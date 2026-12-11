using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using D47.App.Controls;
using D47.App.Theming;
using D47.Core.Interface;
using D47.Core.Knowledge;

namespace D47.App.Panel;

/// <summary>
/// Astrometrics › Expeditions › Import a list: pasted or opened text read as stops and looked up off the UI thread,
/// made into a new expedition or added to the end of one.
/// </summary>
public sealed class ExpeditionImportPage : UserControl, IPageSummary
{
    public const string Explained =
        "One system to a line, or a table with a System Name column and a Note column if you have notes. 500 stops at most.";

    public const string LookupHint =
        "D47 looks each name up before it adds the stops. A name it cannot find is kept as written, with no position.";

    private readonly RoutingSurface _surface;
    private readonly ExpeditionBook _book;
    private readonly PanelNavigator _nav;
    private readonly bool _headset;
    private readonly ExpeditionMemory _memory;
    private readonly Expedition? _into;
    private readonly StackPanel _body = new() { Spacing = 20 };
    private readonly TextBox _name = new() { Width = 480, HorizontalAlignment = HorizontalAlignment.Left };
    private readonly TextBox _list = new()
    {
        Height = 232,
        AcceptsReturn = true,
        TextWrapping = TextWrapping.NoWrap,
        VerticalContentAlignment = VerticalAlignment.Top,
        FontFamily = new FontFamily(Fonts.MonoFamily),
        FontSize = TypeScale.Small,
    };
    private readonly TextBlock _count = Typeset.Mono(string.Empty, TypeScale.Small, ThemeManager.GreyKey);
    private readonly TextBlock _refusal = Typeset.Prose(string.Empty, TypeScale.FieldMessage, ThemeManager.RedKey, wrap: true);
    private readonly StatusLine _status = new();
    private readonly Button _take = ExpeditionPages.Tile("IMPORT", "Import the stops");
    private readonly Button _cancel = ExpeditionPages.Tile("CANCEL", "Cancel");
    private ExpeditionListParse _parsed = new([]);
    private CancellationTokenSource? _looking;

    internal ExpeditionImportPage(
        RoutingSurface surface,
        ExpeditionBook book,
        PanelNavigator nav,
        bool headset,
        ExpeditionMemory memory,
        Expedition? into)
    {
        _surface = surface;
        _book = book;
        _nav = nav;
        _headset = headset;
        _memory = memory;
        _into = into;

        AutomationProperties.SetName(_name, "Name, required");
        AutomationProperties.SetName(_list, "The list, required");
        _refusal.IsVisible = false;
        _name.TextChanged += (_, _) => Refresh();
        _list.TextChanged += (_, _) => Refresh();
        _take.Click += (_, _) => _ = TakeAsync();
        _cancel.Click += (_, _) => Cancel();

        Build();
        Refresh();
    }

    string IPageSummary.Summary => _into is null
        ? "A list of system names, brought in as a new expedition."
        : $"A list of system names, added to the end of {_into.Name}.";

    public event EventHandler? SummaryChanged
    {
        add { }
        remove { }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _looking?.Cancel();
    }

    private void Build()
    {
        _body.Children.Add(TitleText.Screen("Import a list"));
        _body.Children.Add(RoutingKit.Prose(Explained, TypeScale.Small));

        if (_into is null)
        {
            _body.Children.Add(ExpeditionPages.Field("Name", FieldNeed.Required, _name));
        }

        var paste = ExpeditionPages.Tile("PASTE FROM CLIPBOARD", "Paste from clipboard");
        paste.Click += (_, _) => _ = PasteAsync();

        var open = ExpeditionPages.Tile("OPEN A FILE", "Open a file");
        open.IsEnabled = !_headset;
        open.Click += (_, _) => _ = OpenAsync();

        var clear = ExpeditionPages.Tile("CLEAR", "Clear the list");
        clear.Click += (_, _) => _list.Text = string.Empty;

        var row = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
        DockPanel.SetDock(clear, Dock.Right);
        row.Children.Add(clear);
        row.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = Gaps.Tile, Children = { paste, open } });

        var field = new StackPanel { Spacing = 3, Children = { FormField.Label("The list", FieldNeed.Required), row } };

        if (_headset)
        {
            field.Children.Add(RoutingKit.Prose(ExpeditionPages.OpenOnDesktop, TypeScale.Small));
        }

        field.Children.Add(_list);
        field.Children.Add(_count);
        field.Children.Add(_refusal);
        _body.Children.Add(field);

        _body.Children.Add(new StackPanel
        {
            Spacing = 8,
            Children = { RoutingKit.Prose(LookupHint, TypeScale.Small), _status, ExpeditionPages.Tiles(_cancel, _take) },
        });

        Content = ExpeditionPages.Page(_body);
    }

    /// <summary>The count under the box: "42 lines · 41 stops · 12 with a note".</summary>
    internal static string CountLine(string? text, ExpeditionListParse parsed)
    {
        var lines = (text ?? string.Empty).Split('\n').Count(line => line.Trim().Length > 0);
        var count = $"{ExpeditionPages.Plural(lines, "line", "lines")}";

        if (parsed.Refusal is not null)
        {
            return count;
        }

        var notes = parsed.Stops.Count(stop => stop.Note is not null);

        return $"{count} · {ExpeditionPages.Plural(parsed.Stops.Count, "stop", "stops")} · {notes} with a note";
    }

    private void Refresh()
    {
        _parsed = ExpeditionList.Parse(_list.Text);
        _count.Text = CountLine(_list.Text, _parsed);

        _list.Classes.Set(FieldMessage.ErrorClass, _parsed.Refusal is not null);
        _refusal.Text = _parsed.Refusal;
        _refusal.IsVisible = _parsed.Refusal is not null;

        var stops = _parsed.Stops.Count;
        _take.Content = stops == 0 ? "IMPORT" : $"IMPORT {ExpeditionPages.Plural(stops, "STOP", "STOPS")}";
        _take.IsEnabled = _looking is null && stops > 0 && _parsed.Refusal is null && NameReady();
    }

    private bool NameReady() =>
        _into is not null
        || (!string.IsNullOrWhiteSpace(_name.Text)
            && ExpeditionPages.FrontierId(_surface) is { } fid
            && !ExpeditionPages.Taken(_book, fid, _name.Text));

    private async Task PasteAsync()
    {
        if (await D47.App.Input.DesktopClipboard.ReadTextAsync() is { } text)
        {
            await Dispatcher.UIThread.InvokeAsync(() => _list.Text = text);
        }
    }

    private async Task OpenAsync()
    {
        if (_headset)
        {
            return;
        }

        var text = await PickAsync();

        if (text is not null)
        {
            await Dispatcher.UIThread.InvokeAsync(() => _list.Text = text);
        }
    }

    private async Task<string?> PickAsync()
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { CanOpen: true } storage)
        {
            return null;
        }

        var picked = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Open a list of systems",
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType("Text or comma-separated") { Patterns = ["*.txt", "*.csv", "*.tsv"] }],
        });

        if (picked.Count != 1)
        {
            return null;
        }

        try
        {
            await using var stream = await picked[0].OpenReadAsync();
            using var reader = new StreamReader(stream);

            return await reader.ReadToEndAsync();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private void Cancel()
    {
        if (_looking is { } looking)
        {
            looking.Cancel();
        }

        _nav.Back();
    }

    private async Task TakeAsync()
    {
        if (_looking is not null
            || _parsed.Refusal is not null
            || _parsed.Stops.Count == 0
            || !NameReady()
            || ExpeditionPages.FrontierId(_surface) is not { } fid)
        {
            return;
        }

        var listed = _parsed.Stops;
        var name = (_name.Text ?? string.Empty).Trim();
        var looking = _looking = new CancellationTokenSource();
        var token = looking.Token;
        var service = _surface.StarSystems is { } systems ? new AnsweringSystems(systems) : null;

        _status.Wait($"Looking up {ExpeditionPages.Plural(listed.Select(stop => stop.System).Distinct(StringComparer.OrdinalIgnoreCase).Count(), "system", "systems")}…");
        Refresh();

        try
        {
            var resolved = await Task.Run(() => ExpeditionList.ResolveAsync(listed, service, token), token);

            if (resolved is null || token.IsCancellationRequested)
            {
                return;
            }

            var now = _surface.Now();
            var location = _surface.Commander?.Invoke()?.Location;

            var id = await Task.Run(
                () =>
                {
                    token.ThrowIfCancellationRequested();

                    var target = _into?.Id ?? _book.Create(name, now, fid).Id;

                    foreach (var stop in resolved.Stops)
                    {
                        _book.AddStop(target, stop, now, location, null, fid);
                    }

                    return target;
                },
                token);

            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                _memory.SetUnanswered(id, resolved.Unplaced.Count > 0 && (service is null || !service.Answered));
                _memory.Say(id, $"Imported {ExpeditionPages.Plural(resolved.Stops.Count, "stop", "stops")}.");

                _nav.Back();

                if (_into is null && _book.Get(id, fid) is { } made)
                {
                    _nav.Drill(ExpeditionPages.ExpeditionCrumb(made));
                }
            });
        }
        catch (OperationCanceledException)
        {
        }
        finally
        {
            looking.Dispose();
            _looking = null;
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                _status.Clear();
                Refresh();
            });
        }
    }

    /// <summary>A star system service that notes whether any name lookup answered.</summary>
    private sealed class AnsweringSystems(IStarSystemService inner) : IStarSystemService
    {
        private int _answered;

        public bool Answered => Volatile.Read(ref _answered) > 0;

        public Task<StarSystemProfile?> ProfileAsync(long systemAddress, CancellationToken cancellationToken) =>
            inner.ProfileAsync(systemAddress, cancellationToken);

        public async Task<IReadOnlyList<SystemNameMatch>> MatchNamesAsync(string typed, CancellationToken cancellationToken)
        {
            var matches = await inner.MatchNamesAsync(typed, cancellationToken).ConfigureAwait(false);
            Interlocked.Exchange(ref _answered, 1);

            return matches;
        }

        public Task<IReadOnlyList<SystemNameMatch>> PrefixNamesAsync(string typed, CancellationToken cancellationToken) =>
            inner.PrefixNamesAsync(typed, cancellationToken);

        public Task<PowerplayNeighbourhood> PowerplayNearAsync(string system, double lightYears, CancellationToken cancellationToken) =>
            inner.PowerplayNearAsync(system, lightYears, cancellationToken);
    }
}
