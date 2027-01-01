﻿using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using D47.App.Controls;
using D47.App.Theming;
using D47.Core.Journal;
using D47.Core.Knowledge;

namespace D47.App.Panel;

/// <summary>What the Search tab's System page reads.</summary>
/// <param name="Systems">Where a system's record comes from.</param>
/// <param name="Here">Where the Commander is, from the journal.</param>
public sealed record StarSystemSurface(
    IStarSystemService Systems,
    Func<JournalLocation?> Here)
{
    /// <summary>What the Systems search page runs its searches through, or null for no Systems page.</summary>
    public GalaxySearchSurface? Searches { get; init; }

    /// <summary>Records a system opened by typing its name, as (name, address).</summary>
    public Action<string, long>? Remember { get; init; }

    /// <summary>How long typing has to stop before names are suggested.</summary>
    public TimeSpan SuggestionPause { get; init; } = NameSuggestions.DefaultPause;

    /// <summary>The Commander's surface mining site on a body, read with the system address and body id.</summary>
    public Func<long, int, SurfaceMiningSite?>? SurfaceMining { get; init; }

    /// <summary>Where dragged table column widths are kept; null draws the tables without drag handles.</summary>
    public ColumnWidthMemory? ColumnWidths { get; init; }

    /// <summary>
    /// The biology on each body of a system, read with the system address, a <see cref="GalacticRegions.Find"/> name and
    /// Spansh's surveyed record; null shows every system's biology as not known.
    /// </summary>
    public Func<long, string?, SystemBiology?, SystemBiologyAnswer?>? Biology { get; init; }

    /// <summary>Spansh's surveyed biology already held, by system.</summary>
    public SurveyedBiology? Surveyed { get; init; }

    /// <summary>Asks Spansh for a system's surveyed biology; the answer is written to <see cref="Surveyed"/>.</summary>
    public Func<long, CancellationToken, Task<SystemBiology>>? AskSurveyed { get; init; }

    /// <summary>The Biology section's body heads the Commander has opened or closed, for the app session.</summary>
    public BiologyHeads Heads { get; init; } = new();

    /// <summary>What the Orbits section's simulated time runs from.</summary>
    public TimeProvider Clock { get; init; } = TimeProvider.System;

    /// <summary>The playing Commander's own record of a system. Reads journal files: call off the UI thread.</summary>
    public Func<long, CancellationToken, OwnSystem?>? OwnScans { get; init; }

    /// <summary>Changes when a live event for the system arrives.</summary>
    public Func<long, int>? OwnScanVersion { get; init; }

    /// <summary>
    /// What is still worth doing in a system, read with the system address, its position and the Commander's own record of
    /// it; null marks nothing as worth doing.
    /// </summary>
    public Func<long, StarPosition?, OwnSystem?, SystemWorthAnswer?>? Worth { get; init; }

    /// <summary>The Commander's own record of a system, or null with none or when it cannot be read. Call off the UI thread.</summary>
    internal OwnSystem? ReadOwn(long address, CancellationToken token)
    {
        if (OwnScans is not { } read)
        {
            return null;
        }

        try
        {
            return read(address, token);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            return null;
        }
    }
}

/// <summary>
/// One star system's record from Spansh: the Commander's own while following them, or any system typed or
/// opened.
/// </summary>
public sealed partial class StarSystemPage : UserControl, IPageSummary, IPageSection, IFilterablePage, IPageChrome
{
    public const string RootKey = "search.system";

    public const string SummaryText = "A star system's record, as last reported.";

    public const string NoJournal =
        "D47 hasn't read a journal yet, so it doesn't know which system you're in. Type a system's name to look it up.";

    public const string Unrecorded =
        "There is no record of this system yet. There is one once a Commander’s game reports the system.";

    public const string AsksAgain =
        "D47 asks again when you open a system, or when you arrive somewhere new while it follows you.";

    public const double FieldWidth = 460;

    public const string Unreadable = "The galaxy search's answer could not be read.";

    /// <summary>The heading's caption over the date when Spansh has no record and the page draws the Commander's own scans.</summary>
    public const string FromYourScans = "From your scans";

    /// <summary>Added to the failure notice when the page draws the Commander's own scans under it.</summary>
    public const string OwnScansOnly = "Below is only what your own scans recorded.";

    /// <summary>The sections the page offers when the galaxy search failed and it draws the Commander's own scans.</summary>
    private static readonly IReadOnlyList<Section> OwnSections = [Section.Bodies, Section.Biology, Section.Orbits];

    /// <summary>The shortest time between two re-reads of the Commander's own scans for the system shown.</summary>
    public static readonly TimeSpan OwnScanPause = TimeSpan.FromSeconds(2);

    /// <summary>The most close names listed under the field.</summary>
    public const int CloseNames = 5;

    private const string Dash = "—";

    private readonly StarSystemSurface _surface;
    private readonly Func<string, Task<bool>>? _copy;
    private readonly StackPanel _body = new() { Spacing = 18 };
    private readonly TextBox _name;
    private readonly SystemNameSuggestions<SystemNameMatch> _suggestions;
    private readonly HistoryTile _history;

    private bool _following = true;
    private bool _redrawn;
    private bool _seen;
    private long? _seenAddress;
    private string? _seenName;

    private Shown? _opened;
    private View _view;
    private StarSystemProfile? _profile;
    private StarSystemProfile? _spansh;
    private OwnSystem? _own;
    private int _ownVersion;
    private DateTimeOffset _ownReadAt;
    private CancellationTokenSource? _ownInFlight;
    private string? _failure;
    private string _typed = string.Empty;
    private IReadOnlyList<SystemNameMatch> _matches = [];
    private CancellationTokenSource? _inFlight;
    private Section _section;
    private bool _filtering;

    /// <summary>Which columns each table shows; the headset's memory when the page is drawn there.</summary>
    public ColumnArrangementMemory? ColumnArrangements { get; init; }

    /// <summary>Opens the page of a filtered column with many values; null lists them in the bar.</summary>
    public PanelPrompts? Prompts { get; init; }

    /// <summary>Opens the Galaxy map on a system; null draws no map glyph.</summary>
    public Action<GalaxyMapStar>? ShowOnMap { get; init; }

    /// <summary>The surface's dragged widths; the headset does not drag.</summary>
    private ColumnWidthMemory? Widths => ColumnArrangements?.Headset == true ? null : _surface.ColumnWidths;

    /// <param name="copy">Puts text on the clipboard; null draws no copy glyph.</param>
    public StarSystemPage(StarSystemSurface surface, Func<string, Task<bool>>? copy = null)
    {
        _surface = surface;
        _copy = copy;
        _history = new HistoryTile(surface.Searches);

        _name = new TextBox
        {
            PlaceholderText = "Type any system name",
            Width = FieldWidth,
            HorizontalAlignment = HorizontalAlignment.Left,
            InnerLeftContent = Prefix("System"),
        };
        Avalonia.Automation.AutomationProperties.SetName(_name, "System name");

        _suggestions = new SystemNameSuggestions<SystemNameMatch>(
            _name,
            surface.Systems.PrefixNamesAsync,
            match => match.Name,
            () => true,
            Choose,
            surface.SuggestionPause);
        _suggestions.Changed += (_, _) => _redrawn = true;
        _name.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                Look(_name.Text ?? string.Empty);
            }
        };

        Content = new ScrollViewer
        {
            Padding = new Thickness(14, 18, 14, 24),
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            Content = _body,
        };

        Tick();
    }

    private enum View
    {
        NoJournal,
        Loading,
        Ready,
        Unavailable,
        Unrecorded,
        Suggest,
        NoMatch,
    }

    private enum Section
    {
        Overview,
        Stations,
        Bodies,
        Powerplay,
        Biology,
        Orbits,
    }

    private sealed record Shown(long Address, string Name);

    public string Summary => SummaryText;

    private readonly PageSectionWord _sectionWord = new();

    public string OpenSection => _sectionWord.Word;

    public string OpenSectionId => _sectionWord.Id;

    bool IPageSection.SectionChosen => _sectionWord.Chosen;

    public bool OpenSectionById(string id)
    {
        if (!Enum.TryParse<Section>(id, out var section) || section.ToString() != id
            || (OwnScansAlone && !OwnSections.Contains(section)))
        {
            return false;
        }

        _sectionWord.Unchoose();

        if (section != _section)
        {
            Switch(section);
            Draw();
        }

        return true;
    }

    event EventHandler? IPageSection.OpenSectionChanged
    {
        add => _sectionWord.Changed += value;
        remove => _sectionWord.Changed -= value;
    }

    public Control? BarTool => _history.Button;

    public string? HelpTopic => null;

    /// <summary>Whether the HISTORY tile can be pressed.</summary>
    public bool CanOpenHistory => _history.CanOpen;

    /// <summary>The address of the system drawn, or null while none is.</summary>
    public long? ShownAddress => _opened?.Address;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        CloseColumnBars();
        _history.Attach();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _history.Detach();
        base.OnDetachedFromVisualTree(e);
    }

    event EventHandler? IPageSummary.SummaryChanged
    {
        add { }
        remove { }
    }

    /// <summary>Raised when <see cref="Filters"/> changes, so the panel shows or hides its field.</summary>
    public event EventHandler? FiltersChanged;

    /// <summary>
    /// Fetches the Commander's new system when they have moved and the page follows them. Returns at once;
    /// true when the page redrew since the last call, an answer arriving included. Call on the UI thread.
    /// </summary>
    public bool Tick()
    {
        var tileChanged = _history.Refresh();
        Check();
        CheckOwnScans();
        CheckBiology();
        _orbitPlot?.Request();

        var redrawn = _redrawn;
        _redrawn = false;

        return redrawn || tileChanged;
    }

    private void Check()
    {
        var here = _surface.Here();
        var address = here?.SystemAddress;
        var name = here?.StarSystem;

        if (_seen && address == _seenAddress && name == _seenName)
        {
            return;
        }

        var first = !_seen;
        var moved = first || address != _seenAddress;

        _seen = true;
        _seenAddress = address;
        _seenName = name;

        if (first || (_following && moved))
        {
            _following = true;
            Follow();
            return;
        }

        Draw();
    }

    /// <summary>Opens one system and stops following the Commander, as typing its name does. Call on the UI thread.</summary>
    public bool OpenSystem(long address)
    {
        _suggestions.SetText(string.Empty);
        Open(address, address.ToString(CultureInfo.InvariantCulture), following: false);

        return true;
    }

    /// <summary>As <see cref="OpenSystem(long)"/>, on the Stations section.</summary>
    public bool OpenSystemStations(long address) => OpenSystemOn(address, Section.Stations);

    /// <summary>As <see cref="OpenSystem(long)"/>, on the Stations section narrowed to <paramref name="station"/>.</summary>
    public bool OpenSystemStation(long address, string station)
    {
        _stationFilter = new StationFilter { Query = station };

        return OpenSystemOn(address, Section.Stations);
    }

    /// <summary>As <see cref="OpenSystem(long)"/>, on the Bodies section.</summary>
    public bool OpenSystemBodies(long address) => OpenSystemOn(address, Section.Bodies);

    /// <summary>Shows the Orbits section of the system at <paramref name="address"/> with <paramref name="focus"/> at the centre.</summary>
    public bool OpenSystemOrbits(long address, int focus)
    {
        if ((_opened?.Address != address || _profile is null) && !OpenSystem(address))
        {
            return false;
        }

        _section = Section.Orbits;
        _sectionWord.Choose();
        ResetOrbits();
        _orbitFocus = focus;
        Draw();

        return true;
    }

    private bool OpenSystemOn(long address, Section section)
    {
        if (!OpenSystem(address))
        {
            return false;
        }

        _section = section;
        _sectionWord.Choose();
        Draw();

        return true;
    }

    private void BackToMySystem()
    {
        _suggestions.SetText(string.Empty);
        _following = true;
        Follow();
    }

    /// <summary>Fills the name field with <paramref name="name"/> and looks it up, as typing it and pressing Enter does.</summary>
    public void LookUp(string name)
    {
        _name.Text = name;
        Look(name);
    }

    /// <summary>Resolves a typed name: an exact match opens; otherwise the close names, or none.</summary>
    private void Look(string typed)
    {
        typed = typed.Trim();

        if (typed.Length == 0)
        {
            return;
        }

        var request = Restart();

        _following = false;
        _ = Resolve(typed, request);
    }

    private void Follow()
    {
        if (_seenAddress is { } address)
        {
            Open(address, _seenName ?? address.ToString(CultureInfo.InvariantCulture), following: true);
            return;
        }

        Cancel();
        _opened = null;
        _view = View.NoJournal;
        Draw();
    }

    private void Open(long address, string name, bool following)
    {
        if (_opened?.Address != address)
        {
            if (_opened is not null)
            {
                _sectionWord.Choose();
            }

            _section = Section.Overview;
            ResetOrbits();
            _stationFilter = new StationFilter { Query = _stationFilter.Query };
            ResetNearby();
            CloseColumnBars();
        }

        _following = following;
        _opened = new Shown(address, name);
        _profile = null;
        _spansh = null;
        _own = null;
        _failure = null;
        _matches = [];
        _view = View.Loading;

        var request = Restart();

        Draw();

        _ = Fetch(address, request);
    }

    private async Task Fetch(long address, CancellationTokenSource request)
    {
        var token = request.Token;
        var version = _surface.OwnScanVersion?.Invoke(address) ?? 0;
        var readAt = _surface.Clock.GetUtcNow();
        StarSystemProfile? profile = null;
        OwnSystem? own = null;
        string? failure = null;

        var ownRead = Task.Run(() => _surface.ReadOwn(address, token), token);

        try
        {
            profile = await Task.Run(() => _surface.Systems.ProfileAsync(address, token), token)
                .ConfigureAwait(false);
            own = await ownRead.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (GalaxyUnavailableException ex)
        {
            failure = ex.Message;
        }
        catch (Exception)
        {
            failure = Unreadable;
        }

        if (failure is not null)
        {
            try
            {
                own = await ownRead.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }

        Dispatcher.UIThread.Post(() =>
        {
            if (!Finish(request))
            {
                return;
            }

            _spansh = failure is null ? profile : null;
            _own = own;
            _failure = failure;
            _ownVersion = version;
            _ownReadAt = readAt;
            Merge();

            Rename(address);
            Draw();
        });
    }

    /// <summary>
    /// Draws Spansh's answer joined with the Commander's own scans; after a failed search, the own scans alone under the
    /// failure notice.
    /// </summary>
    private void Merge()
    {
        if (_failure is not null)
        {
            _profile = _own is null ? null : OwnScansMerge.Into(null, _own);
            _view = View.Unavailable;

            if (_profile is not null && !OwnSections.Contains(_section))
            {
                Switch(Section.Bodies);
            }

            return;
        }

        _profile = OwnScansMerge.Into(_spansh, _own);
        _view = _profile is null ? View.Unrecorded : View.Ready;
    }

    /// <summary>The galaxy search failed and the page draws the Commander's own scans of the system.</summary>
    private bool OwnScansAlone => _view == View.Unavailable && _profile is not null;

    /// <summary>Names the opened system as its record does, when the record has a name.</summary>
    private void Rename(long address)
    {
        if (_profile is { Name: { Length: > 0 } name } && _opened is { } opened && opened.Address == address)
        {
            _opened = opened with { Name = name };
        }
    }

    /// <summary>
    /// Reads the Commander's own scans again when a live event for the system shown has arrived, at most once per
    /// <see cref="OwnScanPause"/>.
    /// </summary>
    private void CheckOwnScans()
    {
        if (_surface.OwnScanVersion is not { } versionOf || _opened is not { } opened || _ownInFlight is not null
            || _view is not (View.Ready or View.Unrecorded or View.Unavailable))
        {
            return;
        }

        var version = versionOf(opened.Address);

        if (version == _ownVersion)
        {
            return;
        }

        var now = _surface.Clock.GetUtcNow();

        if (now - _ownReadAt < OwnScanPause)
        {
            return;
        }

        _ownVersion = version;
        _ownReadAt = now;

        var request = _ownInFlight = new CancellationTokenSource();

        _ = Reread(opened.Address, request);
    }

    /// <summary>Reads own scans again and draws them over the Spansh answer the page already has.</summary>
    private async Task Reread(long address, CancellationTokenSource request)
    {
        var token = request.Token;
        OwnSystem? own;

        try
        {
            own = await Task.Run(() => _surface.ReadOwn(address, token), token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        Dispatcher.UIThread.Post(() =>
        {
            if (!ReferenceEquals(request, _ownInFlight))
            {
                return;
            }

            _ownInFlight = null;
            request.Dispose();

            if (_opened?.Address != address || _view is not (View.Ready or View.Unrecorded or View.Unavailable))
            {
                return;
            }

            _own = own;
            Merge();

            Rename(address);
            Draw();
        });
    }

    private async Task Resolve(string typed, CancellationTokenSource request)
    {
        var token = request.Token;
        IReadOnlyList<SystemNameMatch> matches = [];
        string? failure = null;

        try
        {
            matches = await Task.Run(() => _surface.Systems.MatchNamesAsync(typed, token), token)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (GalaxyUnavailableException ex)
        {
            failure = ex.Message;
        }
        catch (Exception)
        {
            failure = Unreadable;
        }

        Dispatcher.UIThread.Post(() =>
        {
            if (!Finish(request))
            {
                return;
            }

            _typed = typed;

            var exact = matches.FirstOrDefault(match => string.Equals(match.Name, typed, StringComparison.OrdinalIgnoreCase));

            if (failure is null && exact is not null)
            {
                Choose(exact);
                return;
            }

            _following = false;
            _opened = null;
            _profile = null;
            _failure = failure;
            _matches = [.. matches.Take(CloseNames)];
            _view = failure is not null ? View.Unavailable : _matches.Count > 0 ? View.Suggest : View.NoMatch;

            Draw();
        });
    }

    private void Choose(SystemNameMatch match)
    {
        if (match.SystemAddress == _seenAddress)
        {
            BackToMySystem();
            return;
        }

        _suggestions.SetText(match.Name);
        _surface.Remember?.Invoke(match.Name, match.SystemAddress);
        Open(match.SystemAddress, match.Name, following: false);
    }

    private CancellationTokenSource Restart()
    {
        Cancel();

        return _inFlight = new CancellationTokenSource();
    }

    private void Cancel()
    {
        _inFlight?.Cancel();
        _inFlight?.Dispose();
        _inFlight = null;

        _ownInFlight?.Cancel();
        _ownInFlight?.Dispose();
        _ownInFlight = null;
    }

    /// <summary>True when <paramref name="request"/> is still the latest; it is then retired.</summary>
    private bool Finish(CancellationTokenSource request)
    {
        if (!ReferenceEquals(request, _inFlight))
        {
            return false;
        }

        _inFlight = null;
        request.Dispose();

        return true;
    }

    private void Draw()
    {
        DrawBody();
        var section = (_view == View.Ready || OwnScansAlone) && _profile is not null ? _section.ToString() : string.Empty;
        _sectionWord.Set(this, section, section);

        if (Filters != _filtering)
        {
            _filtering = Filters;
            FiltersChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private void DrawBody()
    {
        _redrawn = true;
        _body.Children.Clear();
        _stationTable = null;
        _neighbourList = null;
        _biologyHolder = null;
        _orbitPlot = null;

        _body.Children.Add(FieldRow());

        switch (_view)
        {
            case View.NoJournal:
                _body.Children.Add(Sentence(NoJournal, ThemeManager.GreyKey));
                break;

            case View.NoMatch:
                _body.Children.Add(Sentence($"No system is called “{_typed}”, and none has a close name.", ThemeManager.WhiteKey));
                break;

            case View.Loading:
                _body.Children.Add(Heading(null));
                _body.Children.Add(Sentence(
                    $"Asking for {_opened?.Name}'s record. A populated system takes about two seconds.", ThemeManager.WhiteKey));
                break;

            case View.Unavailable:
                if (_opened is not null)
                {
                    _body.Children.Add(Heading(_profile is null ? null : _own?.LatestAt));
                }

                _body.Children.Add(new Notice
                {
                    Label = "The galaxy search didn't answer",
                    Text = _profile is null ? $"{_failure} {AsksAgain}" : $"{_failure} {OwnScansOnly} {AsksAgain}",
                    MaxWidth = 760,
                    HorizontalAlignment = HorizontalAlignment.Left,
                });

                if (_profile is { } scanned)
                {
                    _body.Children.Add(OwnScanSections());
                    _body.Children.Add(_section switch
                    {
                        Section.Biology => Biology(scanned),
                        Section.Orbits => Orbits(scanned),
                        _ => Bodies(scanned),
                    });
                }

                break;

            case View.Unrecorded:
                _body.Children.Add(Heading(null));
                _body.Children.Add(Sentence(Unrecorded, ThemeManager.WhiteKey));
                break;

            case View.Ready when _profile is { } profile:
                _body.Children.Add(Heading(profile.ReportedAt));
                _body.Children.Add(Sections(profile));
                _body.Children.Add(_section switch
                {
                    Section.Stations => Stations(profile),
                    Section.Bodies => Bodies(profile),
                    Section.Powerplay => Powerplay(profile),
                    Section.Biology => Biology(profile),
                    Section.Orbits => Orbits(profile),
                    _ => Overview(profile),
                });
                break;
        }
    }

    private Control FieldRow()
    {
        foreach (var kept in new Control[] { _name, _suggestions.List })
        {
            if (kept.Parent is Avalonia.Controls.Panel holder)
            {
                holder.Children.Remove(kept);
            }
        }

        var column = new StackPanel { Spacing = Gaps.Tile, Width = FieldWidth, HorizontalAlignment = HorizontalAlignment.Left };
        column.Children.Add(_name);
        column.Children.Add(_suggestions.List);

        if (_view == View.Suggest)
        {
            column.Children.Add(Suggestions());
        }

        var row = new DockPanel { LastChildFill = false };

        if (!_following && _seenName is { } home)
        {
            var back = new Button
            {
                Content = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    Children =
                    {
                        new TextBlock { Text = "BACK TO MY SYSTEM" },
                        Inked(new TextBlock { Text = home.ToUpperInvariant() }, ThemeManager.CyanKey),
                    },
                },
                VerticalAlignment = VerticalAlignment.Top,
            };
            Avalonia.Automation.AutomationProperties.SetName(back, $"Back to my system, {home}");
            back.Click += (_, _) => BackToMySystem();

            DockPanel.SetDock(back, Dock.Right);
            row.Children.Add(back);
        }

        DockPanel.SetDock(column, Dock.Left);
        row.Children.Add(column);

        return row;
    }

    private Border Suggestions()
    {
        var list = new StackPanel { Spacing = Gaps.Tile };

        var hint = RoutingKit.Ink(
            $"No system is called “{_typed}”. Close names:", TypeScale.Small, ThemeManager.GreyKey, wrap: true);
        hint.Margin = new Thickness(10, 8, 10, 6);
        list.Children.Add(hint);

        foreach (var match in _matches)
        {
            var name = new TextBlock
            {
                Text = match.Name,
                FontFamily = new FontFamily(Fonts.ChromeFamily),
                FontSize = TypeScale.ControlLarge,
                FontWeight = FontWeight.Medium,
            };
            ThemeInk.Bind(name, TextBlock.ForegroundProperty, ThemeManager.AKey);

            var option = new Button
            {
                Content = name,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
            };
            Avalonia.Automation.AutomationProperties.SetName(option, match.Name);
            option.Click += (_, _) => Choose(match);
            list.Children.Add(option);
        }

        var box = new Border { Padding = new Thickness(2), BorderThickness = new Thickness(1), Child = list };
        ThemeInk.Bind(box, Border.BackgroundProperty, ThemeManager.BarKey);
        ThemeInk.Bind(box, Border.BorderBrushProperty, ThemeManager.AKey);

        return box;
    }

    /// <summary>The context line, the system's name and, once read, when Spansh last heard of it or the Commander last scanned it.</summary>
    private Control Heading(DateTimeOffset? reportedAt)
    {
        var ink = _following ? ThemeManager.CyanKey : ThemeManager.AKey;

        var context = TitleText.Context(_following ? "Your system · following you" : "Star system");
        ThemeInk.Bind(context, TextBlock.ForegroundProperty, ink);

        var title = TitleText.Style(
            new SelectableTextBlock { TextWrapping = TextWrapping.Wrap },
            TypeScale.Heading,
            TitleRank.Screen);
        TitleText.Show(title, _opened?.Name ?? string.Empty);
        ThemeInk.Bind(title, TextBlock.ForegroundProperty, ink);

        Control named = title;

        var glyphs = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, VerticalAlignment = VerticalAlignment.Center };

        if (_opened?.Name is { Length: > 0 } shown)
        {
            if (_copy is { } copy)
            {
                glyphs.Children.Add(CopyGlyph.For(shown, copy));
            }

            if (ShowOnMap is { } show && _profile?.Position is { } where)
            {
                glyphs.Children.Add(MapGlyph.For(() => show(new GalaxyMapStar(shown, where))));
            }
        }

        if (glyphs.Children.Count > 0)
        {
            named = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { title, glyphs } };
        }

        var own = _spansh is null && _profile is not null;

        return TitleText.Block(
            named,
            context,
            reportedAt is { } at ? Reported(at, own ? FromYourScans : "Last reported", own ? ThemeManager.CyanKey : null) : null);
    }

    /// <summary>"2026-11-10 08:14 UTC".</summary>
    internal static string Stamp(DateTimeOffset at) => at.UtcDateTime.ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture);

    /// <param name="key">The ink of the caption and the date; null draws them grey and white.</param>
    internal static StackPanel Reported(DateTimeOffset at, string caption = "Last reported", string? key = null)
    {
        var label = Caption(caption, key ?? ThemeManager.GreyKey);
        label.HorizontalAlignment = HorizontalAlignment.Right;

        var value = new TextBlock
        {
            Text = Stamp(at),
            FontFamily = new FontFamily(Fonts.MonoFamily),
            FontSize = TypeScale.Body,
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        ThemeInk.Bind(value, TextBlock.ForegroundProperty, key ?? ThemeManager.WhiteKey);

        return new StackPanel { Spacing = 2, Children = { label, value } };
    }

    private StackPanel Overview(StarSystemProfile profile)
    {
        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*,*,*"),
            RowDefinitions = new RowDefinitions("Auto,Auto,Auto"),
            ColumnSpacing = Gaps.Tile,
            RowSpacing = Gaps.Tile,
        };

        Place(grid, 0, 0, 1, StatTile.Build("Economy", Economy(profile)));
        Place(grid, 0, 1, 1, StatTile.Build("Government", profile.Government ?? Dash));
        Place(grid, 0, 2, 1, StatTile.Build("Allegiance", profile.Allegiance ?? Dash));
        Place(grid, 0, 3, 1, StatTile.Build("Security", profile.Security ?? Dash));

        Place(grid, 1, 0, 1, StatTile.Build(
            "Population",
            profile.Population is { } people ? people.ToString("N0", CultureInfo.InvariantCulture) : Dash,
            StatInk.Number));
        Place(grid, 1, 1, 2, ControllingFaction(profile));
        Place(grid, 1, 3, 1, StatTile.Build("Permit", profile.NeedsPermit ? "Needed" : "Not needed"));

        Place(grid, 2, 0, 1, StatTile.Build("Main star", MainStar(profile)));
        Place(grid, 2, 1, 2, StatTile.Build("Coordinates", Coordinates(profile.Position), StatInk.Number));
        Place(grid, 2, 3, 1, StatTile.Build(
            "Bodies", profile.Bodies.Count.ToString(CultureInfo.InvariantCulture), StatInk.Number));

        return new StackPanel { Spacing = 24, Children = { grid, KindTiles(profile), Factions(profile) } };
    }

    private static void Place(Grid grid, int row, int column, int span, Control cell)
    {
        cell.VerticalAlignment = VerticalAlignment.Stretch;
        Grid.SetRow(cell, row);
        Grid.SetColumn(cell, column);
        Grid.SetColumnSpan(cell, span);
        grid.Children.Add(cell);
    }

    /// <summary>"Industrial / Refinery", or the primary alone.</summary>
    public static string Economy(StarSystemProfile profile) =>
        (profile.PrimaryEconomy, profile.SecondaryEconomy) switch
        {
            (null, _) => Dash,
            ({ } primary, null or "" or "None") => primary,
            ({ } primary, { } secondary) => $"{primary} / {secondary}",
        };

    /// <summary>"K7 V · Scoopable": the main star's class, luminosity and whether a scoop works on it.</summary>
    public static string MainStar(StarSystemProfile profile)
    {
        if (profile.MainStar is not { } star)
        {
            return Dash;
        }

        var kind = star.SpectralClass is { } spectral
            ? $"{spectral} {star.Luminosity}".TrimEnd()
            : star.SubType ?? Dash;

        return star.Scoopable switch
        {
            true => $"{kind} · Scoopable",
            false => $"{kind} · Not scoopable",
            null => kind,
        };
    }

    /// <summary>"7.97 / −41.91 / 77.88", with true minus signs.</summary>
    public static string Coordinates(StarPosition? position) =>
        position is { } at ? $"{Axis(at.X)} / {Axis(at.Y)} / {Axis(at.Z)}" : Dash;

    private static string Axis(double value) =>
        value.ToString("0.00", CultureInfo.InvariantCulture).Replace('-', '−');

    private static Border ControllingFaction(StarSystemProfile profile)
    {
        var line = new WrapPanel { ItemSpacing = 8, Orientation = Orientation.Horizontal };

        var name = new TextBlock
        {
            Text = profile.ControllingFaction ?? Dash,
            FontFamily = new FontFamily(Fonts.ChromeFamily),
            FontSize = StatTile.ValueSize,
            FontWeight = FontWeight.Medium,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
        };
        ThemeInk.Bind(name, TextBlock.ForegroundProperty, ThemeManager.WhiteKey);
        line.Children.Add(name);

        var controlling = profile.Factions.FirstOrDefault(faction =>
            string.Equals(faction.Name, profile.ControllingFaction, StringComparison.OrdinalIgnoreCase));

        if (controlling?.ActiveStates is { Count: > 0 } states)
        {
            line.Children.Add(RoutingKit.Tag($"· In {string.Join(", ", states)}", ThemeManager.AKey));
        }

        var tile = new Border
        {
            Padding = new Thickness(14, 10),
            Child = new StackPanel { Spacing = 2, Children = { Caption("Controlling faction", ThemeManager.GreyKey), line } },
        };
        ThemeInk.Bind(tile, Border.BackgroundProperty, ThemeManager.SlabKey);

        return tile;
    }

    public const string FactionsTable = "StarSystem.Factions";

    /// <summary>The factions table's columns, each sortable from its header.</summary>
    public static readonly IReadOnlyList<SortColumn<FactionStanding>> FactionHeads =
    [
        SortColumn<FactionStanding>.Text("Faction", faction => faction.Name),
        SortColumn<FactionStanding>.Text("Government", faction => faction.Government),
        SortColumn<FactionStanding>.Text("Allegiance", faction => faction.Allegiance),
        SortColumn<FactionStanding>.Figure("Influence", faction => faction.Influence, SortDirection.Descending),
        SortColumn<FactionStanding>.Figure("Active", faction => (int?)faction.ActiveStates.Count, SortDirection.Descending),
        SortColumn<FactionStanding>.Figure("Pending", faction => (int?)faction.PendingStates.Count, SortDirection.Descending),
    ];

    /// <summary>The default order: most influence first, as Spansh returns it.</summary>
    public static readonly SortOrder ByInfluence = new(3, SortDirection.Descending);

    private ArrangedTable<FactionStanding>? _factionColumns;
    private Border? _factionTable;

    private StackPanel Factions(StarSystemProfile profile)
    {
        _factionTable = new Border { Child = FactionRows(profile) };
        var count = profile.Factions.Count;

        return new StackPanel
        {
            Spacing = 10,
            Children =
            {
                GroupHead("Minor factions", "Press a heading to sort.", $"{count} {(count == 1 ? "faction" : "factions")}"),
                _factionTable,
            },
        };
    }

    private ArrangedTable<FactionStanding> FactionColumns
    {
        get
        {
            if (_factionColumns is null)
            {
                _factionColumns = new ArrangedTable<FactionStanding>(
                    FactionsTable, FactionFields(), ColumnArrangements, Widths, 16, sortedByDefault: "Influence", headName: "FactionHead");
                _factionColumns.Changed += ShowFactions;
            }

            return _factionColumns;
        }
    }

    private IReadOnlyList<TableField<FactionStanding>> FactionFields() =>
    [
        Headed(FactionHeads[0], new TableColumn("Faction", ColumnFit.Fill) { Min = 120 }, FactionNameCell),
        Headed(FactionHeads[1], new TableColumn("Government"), faction => Word(faction.Government ?? Dash))
            with { Filters = [ValueLists.One<FactionStanding>("Government", faction => faction.Government, "No government")] },
        Headed(FactionHeads[2], new TableColumn("Allegiance"), faction => Word(faction.Allegiance ?? Dash))
            with { Filters = [ValueLists.One<FactionStanding>("Allegiance", faction => faction.Allegiance, "No allegiance")] },
        Headed(FactionHeads[3], new TableColumn("Influence"), faction => Influence(faction.Influence)),
        Headed(FactionHeads[4], new TableColumn("Active"), faction => States(faction.ActiveStates, ThemeManager.AKey))
            with { Filters = [ValueLists.Many<FactionStanding>("Active states", faction => faction.ActiveStates, "No active states")] },
        Headed(FactionHeads[5], new TableColumn("Pending"), faction => States(faction.PendingStates, ThemeManager.GreyKey))
            with { Filters = [ValueLists.Many<FactionStanding>("Pending states", faction => faction.PendingStates, "No pending states")] },
    ];

    private bool ControlsSystem(FactionStanding faction) =>
        string.Equals(faction.Name, _profile?.ControllingFaction, StringComparison.OrdinalIgnoreCase);

    private Control FactionNameCell(FactionStanding faction)
    {
        var name = new WrapPanel { ItemSpacing = 10, VerticalAlignment = VerticalAlignment.Center };
        var named = new TextBlock
        {
            Text = faction.Name,
            FontFamily = new FontFamily(Fonts.ChromeFamily),
            FontSize = TypeScale.ControlLarge,
            FontWeight = FontWeight.SemiBold,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
        };
        ThemeInk.Bind(named, TextBlock.ForegroundProperty, ThemeManager.WhiteKey);
        name.Children.Add(named);

        if (ControlsSystem(faction))
        {
            var tag = RoutingKit.Tag("Controls", ThemeManager.AKey);
            tag.FontSize = TypeScale.MetaSmall;
            name.Children.Add(tag);
        }

        return name;
    }

    private void ShowFactions()
    {
        if (_factionTable is not null && _profile is { } profile)
        {
            _factionTable.Child = FactionRows(profile);
            _redrawn = true;
        }
    }

    private StackPanel FactionRows(StarSystemProfile profile)
    {
        var columns = FactionColumns;
        columns.Refresh();

        var rows = new StackPanel { Spacing = Gaps.Tile };
        var body = new StackPanel { Spacing = Gaps.Tile };

        var header = columns.Header();
        header.MinHeight = TypeScale.MinimumTarget;
        header.Margin = new Thickness(14, 0);

        body.Children.Add(header);

        if (ColumnFilter.Empty(columns, profile.Factions) is { } empty)
        {
            body.Children.Add(empty);
        }

        foreach (var faction in columns.Shown(profile.Factions))
        {
            var row = FactionRow(faction, columns);
            row.IsVisible = !ColumnFilter.HidesRows(columns);
            body.Children.Add(row);
        }

        rows.Children.Add(LedgerTables.Arranger(columns, profile.Factions, Prompts));

        rows.Children.Add(columns.Headset ? body : new TableScroll(columns.Layout, body));

        return rows;
    }

    private Border FactionRow(FactionStanding faction, ArrangedTable<FactionStanding> columns)
    {
        var controls = ControlsSystem(faction);

        var row = new Border
        {
            MinHeight = TypeScale.MinimumTarget,
            Padding = new Thickness(11, 0, 14, 0),
            BorderThickness = new Thickness(3, 0, 0, 0),
            Child = columns.Row(faction),
        };
        ThemeInk.Bind(row, Border.BackgroundProperty, ThemeManager.SlabKey);

        if (controls)
        {
            ThemeInk.Bind(row, Border.BorderBrushProperty, ThemeManager.AKey);
        }
        else
        {
            row.BorderBrush = Brushes.Transparent;
        }

        return row;
    }

    private static void Cell(Grid grid, int column, Control cell)
    {
        cell.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(cell, column);
        grid.Children.Add(cell);
    }

    private static Control Centred(Control cell)
    {
        cell.VerticalAlignment = VerticalAlignment.Center;

        return cell;
    }

    private static TextBlock Word(string text) =>
        Typeset.Chrome(
            text, TypeScale.ControlLarge, ThemeManager.AKey,
            weight: FontWeight.Medium, trimming: TextTrimming.CharacterEllipsis);

    /// <summary>"27.3%", one decimal, with a gauge of it.</summary>
    public static string InfluenceText(double? influence) =>
        influence is { } share ? (share * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%" : Dash;

    private static DockPanel Influence(double? influence)
    {
        var figure = new TextBlock
        {
            Text = InfluenceText(influence),
            FontFamily = new FontFamily(Fonts.MonoFamily),
            FontSize = TypeScale.Small,
            Width = 52,
            TextAlignment = TextAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 10, 0),
        };
        ThemeInk.Bind(figure, TextBlock.ForegroundProperty, ThemeManager.WhiteKey);

        var track = Gauge.Track(influence ?? 0, ThemeManager.AKey);
        track.VerticalAlignment = VerticalAlignment.Center;

        var cell = new DockPanel();
        DockPanel.SetDock(figure, Dock.Left);
        cell.Children.Add(figure);
        cell.Children.Add(track);

        return cell;
    }

    private static TextBlock States(IReadOnlyList<string> states, string key)
    {
        var tag = RoutingKit.Tag(states.Count > 0 ? string.Join(", ", states) : Dash, states.Count > 0 ? key : ThemeManager.GreyKey);
        tag.TextWrapping = TextWrapping.Wrap;

        return tag;
    }

    internal static StackPanel GroupHead(string name, string description, string? count = null, Control? end = null) =>
        GroupHead(name, RoutingKit.Ink(description, TypeScale.ControlLarge, ThemeManager.GreyKey), count, end);

    /// <summary>A group head; <paramref name="end"/> is a control drawn at its right end.</summary>
    internal static StackPanel GroupHead(string name, TextBlock note, string? count = null, Control? end = null)
    {
        var heading = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
        TitleText.Style(heading, TypeScale.Section, TitleRank.Group);
        TitleText.Show(heading, name);

        note.VerticalAlignment = VerticalAlignment.Center;
        note.Margin = new Thickness(12, 0, 0, 0);
        note.TextWrapping = TextWrapping.Wrap;

        var counted = new TextBlock
        {
            Text = count?.ToUpperInvariant(),
            FontFamily = new FontFamily(Fonts.MonoFamily),
            FontSize = TypeScale.Meta,
            VerticalAlignment = VerticalAlignment.Center,
        };
        ThemeInk.Bind(counted, TextBlock.ForegroundProperty, ThemeManager.GreyKey);

        var line = new DockPanel { MinHeight = 38 };
        DockPanel.SetDock(counted, Dock.Right);
        line.Children.Add(counted);

        if (end is not null)
        {
            end.VerticalAlignment = VerticalAlignment.Center;
            end.Margin = new Thickness(12, 0, 0, 0);
            DockPanel.SetDock(end, Dock.Right);
            line.Children.Add(end);
        }

        line.Children.Add(new WrapPanel { Orientation = Orientation.Horizontal, Children = { heading, note } });

        var rule = new Border { Height = 1, Margin = new Thickness(0, 6, 0, 0) };
        ThemeInk.Bind(rule, Border.BackgroundProperty, ThemeManager.AKey);

        return new StackPanel { Children = { line, rule } };
    }

    private static TextBlock Caption(string text, string key)
    {
        var block = new TextBlock
        {
            Text = text.ToUpperInvariant(),
            FontFamily = new FontFamily(Fonts.ChromeFamily),
            FontSize = TypeScale.Meta,
            FontWeight = FontWeight.Medium,
            LetterSpacing = TypeScale.Meta * Fonts.ChromeTracking,
        };
        ThemeInk.Bind(block, TextBlock.ForegroundProperty, key);

        return block;
    }

    private static TextBlock Prefix(string text) =>
        Typeset.Chrome(
            text.ToUpperInvariant(), TypeScale.Control, ThemeManager.AKey,
            weight: FontWeight.SemiBold, tracking: TypeScale.Control * Fonts.ChromeTracking, vertical: VerticalAlignment.Center, margin: new Thickness(12, 0, 0, 0));

    private static TextBlock Sentence(string text, string key)
    {
        var block = RoutingKit.Ink(text, TypeScale.ControlLarge, key, wrap: true);
        block.MaxWidth = 640;

        return block;
    }

    private static TextBlock Inked(TextBlock block, string key)
    {
        ThemeInk.Bind(block, TextBlock.ForegroundProperty, key);

        return block;
    }
}
