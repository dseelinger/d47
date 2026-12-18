using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using D47.App.Controls;
using D47.App.Media;
using D47.App.Theming;
using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Interface;
using D47.Core.Viewing;
using D47.Core.Vr;

namespace D47.App.Panel;

/// <summary>Media › Movies › one title: the picture, its captions, where it is, and how it plays.</summary>
public sealed class VideoPlayerPage : UserControl, IPageSummary, IPageChrome
{
    public const string KeyPrefix = "media-movies.watch.";

    public const string PictureName = "VideoPicture";

    public const string CaptionName = "VideoCaption";

    public const string SeekName = "VideoSeek";

    public const string BackName = "VideoBack";

    public const string PlayName = "VideoPlay";

    public const string ForwardName = "VideoForward";

    public const string FromStartName = "VideoFromStart";

    public const string FullScreenName = "VideoFullScreen";

    public const string ExitFullScreenName = "VideoExitFullScreen";

    /// <summary>The control a full-screen player draws over the whole surface.</summary>
    public const string FullScreenLayerName = "VideoFullScreenLayer";

    /// <summary>The window's full-screen control band, or the big panel's control row.</summary>
    public const string FullScreenBandName = "VideoFullScreenBand";

    /// <summary>The height of the window's full-screen band and of the big panel's full-screen control row.</summary>
    public const double BandHeight = 64;

    /// <summary>How far the captions and the wait mark keep from the edges of the screen in full screen.</summary>
    public const double FullScreenEdge = 20;

    /// <summary>The full-screen caption size as a share of the screen's height.</summary>
    public const double CaptionShare = 1.0 / 27;

    public const string RetryName = "VideoRetry";

    public const string PushToTalkName = "VideoPushToTalk";

    public const string VolumeName = "VideoVolume";

    public const string PlaysOnName = "VideoPlaysOn";

    public const string CaptionsChoiceName = "VideoCaptions";

    public const string StoppedLabel = "Video stopped";

    public const string NoDecoderLabel = "Can't play this file";

    public const string NoSubtitlesLabel = "No subtitle file";

    public const string WriteCaptionsName = "VideoWriteCaptions";

    public const string WrittenName = "VideoCaptionsWritten";

    public const string WritingWait = "Writing captions…";

    public const string NotKept = "This title is not in your list or carrying on.";

    /// <summary>The width and height of the picture on the big panel, which the headset's video quad covers.</summary>
    public const double BigPictureWidth = 640;

    public const double BigPictureHeight = 360;

    private const double CaptionSize = 20;

    private const double SettingsWidth = 900;

    private const double SlabWidth = 300;

    private const double SlabGap = 28;

    private const double PagePadding = 14;

    private const double LeastFrameHeight = 120;

    private static readonly TimeSpan PollEvery = TimeSpan.FromMilliseconds(40);

    private static readonly TimeSpan PollEveryInHeadset = TimeSpan.FromSeconds(1);

    private static readonly TimeSpan BandFade = TimeSpan.FromMilliseconds(200);

    private readonly WatchHost _host;
    private readonly VideoTitle _title;
    private readonly bool _big;
    private readonly DispatcherTimer _poll = new();
    private readonly Image _picture = new() { Stretch = Stretch.Uniform, Name = PictureName };
    private readonly TextBlock _caption;
    private readonly Border _captionBand;
    private readonly TextBlock _elsewhere = Typeset.Mono(string.Empty, 12, ThemeManager.Grey2Key, horizontal: HorizontalAlignment.Center, vertical: VerticalAlignment.Center);

    private readonly StatusLine _wait = new() { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(20) };
    private readonly Notice _stopped = new(NoticeLevel.Error) { IsVisible = false };
    private readonly Notice _noSubtitles = new(NoticeLevel.Warning) { IsVisible = false };
    private readonly TextBlock _elapsed = Typeset.Mono("00:00:00", 13, ThemeManager.CyanKey, vertical: VerticalAlignment.Center);
    private readonly TextBlock _length = Typeset.Mono("00:00:00", 13, ThemeManager.GreyKey, vertical: VerticalAlignment.Center, align: TextAlignment.Right);
    private readonly SeekBar _bar = new() { Name = SeekName };
    private readonly Button _back = Tile(BackName, "◄ 30 S", "Back 30 seconds");
    private readonly Button _play = Tile(PlayName, "PLAY", "Play or pause");
    private readonly Button _forward = Tile(ForwardName, "30 S ►", "Forward 30 seconds");
    private readonly Button _fromStart = Tile(FromStartName, "FROM THE START", "From the start");
    private readonly Button _fullScreenTile = Tile(FullScreenName, "FULL SCREEN", "Full screen");
    private readonly Button _fullBack = Tile("VideoFullBack", "◄ 30 S", "Back 30 seconds");
    private readonly Button _fullPlay = Tile("VideoFullPlay", "PLAY", "Play or pause");
    private readonly Button _fullForward = Tile("VideoFullForward", "30 S ►", "Forward 30 seconds");
    private readonly Button _exitFullScreen = Tile(ExitFullScreenName, "EXIT FULL SCREEN", "Exit full screen");
    private readonly Border _fullPicture = new();
    private readonly DockPanel _bandRow = new();
    private readonly Grid _frame;
    private readonly Border _pictureBorder;
    private readonly DockPanel _timeline;
    private readonly StackPanel _column;
    private readonly TextBlock _place = Typeset.Mono(string.Empty, 15, ThemeManager.CyanKey, wrap: true);
    private readonly TextBlock _videoLength = Typeset.Mono(string.Empty, 15, ThemeManager.WhiteKey, wrap: true);
    private readonly TextBlock _playsFrom = Typeset.Mono(string.Empty, 13, ThemeManager.WhiteKey, wrap: true);
    private readonly TextBlock _videoKind = Typeset.Mono(string.Empty, 13, ThemeManager.WhiteKey, wrap: true);
    private readonly Segment _playsOn = new() { Name = PlaysOnName };
    private readonly Segment _captions = new() { Name = CaptionsChoiceName };
    private readonly Button _write = new() { Name = WriteCaptionsName, Content = "WRITE CAPTIONS", MinHeight = TypeScale.MinimumTarget };
    private readonly Grid _writtenTrack = Gauge.Track(0, ThemeManager.AKey);
    private readonly StackPanel _written;
    private readonly CheckBox _pushToTalk = LabeledCheckBox.Caps("PAUSE WHILE YOU HOLD PUSH-TO-TALK");
    private readonly Level _volume = new() { Name = VolumeName, Minimum = 0, Maximum = 1, VerticalAlignment = VerticalAlignment.Center };

    private WriteableBitmap? _bitmap;
    private VideoFrame? _shown;
    private bool _refreshing;
    private bool _attached;
    private (bool None, bool On, bool Writing, string? CannotWrite, string? Problem)? _captionState;
    private string? _writtenText;
    private (VideoFailure? Failure, string Text)? _failureState;
    private string? _waitingFor;
    private string? _ticked;
    private ScrollViewer? _scroll;

    /// <summary>The settings strip drawn above the picture inside the scroll; its height is not the picture's room.</summary>
    private Control? _strip;
    private IFullScreenHost? _fullHost;
    private Grid? _full;
    private Control? _band;
    private FullScreenBandTimer? _bandTimer;
    private Point? _pointerAt;
    private bool _bandShown;
    private Cursor? _noCursor;

    public VideoPlayerPage(WatchHost host, VideoTitle title, Control? settingsStrip = null, bool big = false)
    {
        _host = host;
        BarTool = PageChrome.ToolOf(settingsStrip);
        _title = title;
        _big = big;
        (_captionBand, _caption) = FrameBitmap.Caption(CaptionSize, new Thickness(20, 8), new Thickness(20));
        _caption.Name = CaptionName;

        _bar.Draggable = !big;
        _poll.Interval = big ? PollEveryInHeadset : PollEvery;
        _poll.Tick += (_, _) => Refresh();

        _bar.Dragged += fraction =>
        {
            if (Length() is { } length)
            {
                _elapsed.Text = WatchPage.Clock(length * fraction);
            }
        };
        _bar.Released += fraction =>
        {
            if (Length() is { } length)
            {
                Seek(length * fraction);
            }

            Refresh();
        };
        _back.Click += (_, _) => Skip(-VideoPlayback.SkipBy);
        _forward.Click += (_, _) => Skip(VideoPlayback.SkipBy);
        _play.Click += (_, _) => PlayOrPause();
        _fullBack.Click += (_, _) => Skip(-VideoPlayback.SkipBy);
        _fullForward.Click += (_, _) => Skip(VideoPlayback.SkipBy);
        _fullPlay.Click += (_, _) => PlayOrPause();
        _fullScreenTile.Click += (_, _) =>
        {
            _host.SetFullScreen(true);
            Refresh();
        };
        _exitFullScreen.Click += (_, _) => LeaveFullScreen();
        _fromStart.Click += (_, _) =>
        {
            _host.PlaysHere(_big);
            _host.FromStart();
        };

        _pushToTalk.Name = PushToTalkName;
        _pushToTalk.IsCheckedChanged += (_, _) =>
        {
            if (!_refreshing)
            {
                _host.SetPauseForPushToTalk(_pushToTalk.IsChecked == true);
            }
        };

        _volume.ValueChanged += (_, _) =>
        {
            if (!_refreshing)
            {
                _host.SetVolume(_volume.Value);
            }
        };

        if (big)
        {
            _playsOn.ItemsSource = ["BIG PANEL", "MINI PANEL"];
        }
        else
        {
            _playsOn.ItemsSource = ["THIS WINDOW", "BIG PANEL", "MINI PANEL"];
            _playsOn.Statuses =
            [
                new ChoiceStatus("Desktop", ChoiceTone.Grey),
                new ChoiceStatus("Headset", ChoiceTone.Grey),
                new ChoiceStatus("Desktop and headset", ChoiceTone.Grey),
            ];
        }

        _playsOn.SelectedIndex = IndexOf(_host.PlaysOn);
        _playsOn.SelectionChanged += (_, _) =>
        {
            if (!_refreshing && ScreenAt(_playsOn.SelectedIndex) is { } screen)
            {
                _host.MoveTo(screen);
            }
        };

        _captions.ItemsSource = big ? ["FILE", "WRITE", "OFF"] : ["SUBTITLE FILE", "WRITE FROM THE SOUND", "OFF"];
        _captions.SelectionChanged += (_, _) =>
        {
            if (_refreshing)
            {
                return;
            }

            if (_captions.SelectedIndex == 1)
            {
                WriteCaptions();
            }
            else if (_captions.SelectedIndex is 0 or 2)
            {
                _host.StopWriting();
                _host.CaptionsOn = _captions.SelectedIndex == 0;
            }
        };

        _captions.Reselected += (_, index) =>
        {
            if (index == 1 && _host.WritingProblem is not null)
            {
                WriteCaptions();
            }
        };

        _noSubtitles.Label = NoSubtitlesLabel;
        _noSubtitles.Text = "This video came without captions. D47 can write them from the soundtrack on this computer.";
        _write.Click += (_, _) => WriteCaptions();
        _noSubtitles.Actions.Add(_write);

        _written = new StackPanel
        {
            Name = WrittenName,
            Spacing = 8,
            IsVisible = false,
            Children =
            {
                WrittenHeading(big, string.Empty),
                _writtenTrack,
                Typeset.Prose(
                    "Written on this computer as the video plays. If the captions fall behind the picture, the video waits for them.",
                    13,
                    ThemeManager.GreyKey,
                    wrap: true),
            },
        };

        var frame = new Grid { Background = Brushes.Black, MinHeight = LeastFrameHeight };
        frame.Children.Add(_elsewhere);
        frame.Children.Add(_picture);
        frame.Children.Add(_wait);
        frame.Children.Add(_captionBand);
        var picture = new Border
        {
            Child = frame,
            BorderThickness = new Thickness(1),
            Name = "VideoFrame",
        };
        ThemeInk.Bind(picture, Border.BorderBrushProperty, ThemeManager.Line2Key);
        _frame = frame;
        _pictureBorder = picture;

        if (big)
        {
            picture.Width = BigPictureWidth + 2;
            picture.Height = BigPictureHeight + 2;
            picture.HorizontalAlignment = HorizontalAlignment.Left;
        }

        var timeline = new DockPanel { Margin = new Thickness(0, 4, 0, 0) };
        _timeline = timeline;
        _elapsed.Width = 76;
        _length.Width = 76;
        DockPanel.SetDock(_elapsed, Dock.Left);
        DockPanel.SetDock(_length, Dock.Right);
        timeline.Children.Add(_elapsed);
        timeline.Children.Add(_length);
        timeline.Children.Add(_bar);

        var tiles = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions(big ? "*,*,*" : "*,2*,*,*,*"),
            ColumnSpacing = Gaps.Tile,
            Children = { _back, _play, _forward },
        };
        Grid.SetColumn(_play, 1);
        Grid.SetColumn(_forward, 2);

        if (!big)
        {
            tiles.Children.Add(_fromStart);
            Grid.SetColumn(_fromStart, 3);
            tiles.Children.Add(_fullScreenTile);
            Grid.SetColumn(_fullScreenTile, 4);
        }

        BuildBandRow();

        if (big)
        {
            _column = new StackPanel { Spacing = 8, Children = { picture, timeline } };
            Content = BigPage(_column, tiles, title, settingsStrip);
        }
        else
        {
            _column = new StackPanel { Spacing = 12, Children = { picture, timeline, tiles } };
            Content = WindowPage(_column, title, settingsStrip);

            void Fit() => FitFrame(picture, frame, timeline, tiles);

            picture.SizeChanged += (_, _) => Fit();
            timeline.SizeChanged += (_, _) => Fit();
            tiles.SizeChanged += (_, _) => Fit();
            _stopped.SizeChanged += (_, _) => Fit();
            _noSubtitles.SizeChanged += (_, _) => Fit();
            _scroll!.SizeChanged += (_, _) => Fit();
            frame.SizeChanged += (_, _) => PlaceWait(frame);
            _picture.SizeChanged += (_, _) => PlaceWait(frame);
        }

        Refresh();
    }

    /// <summary>The window's player: the picture and its slabs span the page, then Plays on, Captions and Sound.</summary>
    private DockPanel WindowPage(Control left, VideoTitle title, Control? settingsStrip)
    {
        var slabs = new StackPanel
        {
            Spacing = Gaps.Tile,
            Children =
            {
                Datum("Your place", _place),
                Datum("Length", _videoLength),
                Datum("Credit", Typeset.Prose(CreditOf(title), 13, ThemeManager.WhiteKey, wrap: true)),
                Datum("Licence", Typeset.Prose(string.IsNullOrEmpty(title.Licence) ? "Your own file" : title.Licence, 13, ThemeManager.WhiteKey, wrap: true)),
                Datum("Plays from", _playsFrom),
                Datum("Video", _videoKind),
            },
        };

        var top = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*," + SlabWidth.ToString(CultureInfo.InvariantCulture)),
            ColumnSpacing = SlabGap,
            Children = { left, slabs },
        };
        Grid.SetColumn(slabs, 1);

        var settings = new StackPanel
        {
            Spacing = 16,
            Children =
            {
                Head("Plays on"),
                _playsOn,
                Head("Captions"),
                _captions,
                _written,
                Head("Sound"),
                _pushToTalk,
                VolumeRow(),
            },
        };

        var body = new StackPanel
        {
            Spacing = 16,
            Children = { Capped(_stopped, followsChild: true), Capped(_noSubtitles, followsChild: true), top, Capped(settings) },
        };

        _strip = settingsStrip;
        var page = Scrolled(body, settingsStrip, out var scroll);
        _scroll = scroll;

        return page;
    }

    /// <summary>The control left-aligned and no wider than <see cref="SettingsWidth"/>.</summary>
    private static Grid Capped(Control child, bool followsChild = false)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { child } };
        grid.ColumnDefinitions[0].MaxWidth = SettingsWidth;

        if (followsChild)
        {
            grid.Bind(IsVisibleProperty, child.GetObservable(IsVisibleProperty));
        }

        return grid;
    }

    /// <summary>
    /// Sets the frame's height to its width at 16:9, or less where the timeline and the tiles would otherwise fall
    /// below the visible page at the top of the scroll.
    /// </summary>
    private void FitFrame(Border picture, Grid frame, Control timeline, Control tiles)
    {
        if (_scroll is not { Content: Control content } || picture.Bounds.Width <= 2 || _scroll.Bounds.Height <= 0
            || picture.TranslatePoint(default, content) is not { } at)
        {
            return;
        }

        var natural = (picture.Bounds.Width - 2) * 9 / 16 + 2;
        var below = timeline.Bounds.Height + tiles.Bounds.Height + 12 + 12 + PagePadding;
        var fits = _scroll.Bounds.Height - (at.Y - (_strip?.Bounds.Height ?? 0)) - below;
        var height = Math.Max(LeastFrameHeight, Math.Min(natural, fits));

        if (double.IsNaN(picture.Height) || Math.Abs(picture.Height - height) > 0.5)
        {
            picture.Height = height;
        }

        PlaceWait(frame);
    }

    /// <summary>Puts the wait mark at the lower left of the picture itself, not of the black around it.</summary>
    private void PlaceWait(Grid frame)
    {
        if (_fullHost is not null)
        {
            return;
        }

        if (_picture.Bounds.Width <= 0 || frame.Bounds.Width <= 0)
        {
            _wait.Margin = new Thickness(20);

            return;
        }

        _wait.Margin = new Thickness(
            20 + (frame.Bounds.Width - _picture.Bounds.Width) / 2,
            20,
            20,
            20 + (frame.Bounds.Height - _picture.Bounds.Height) / 2);
    }

    /// <summary>
    /// The big panel's player: the 640×360 picture over its timeline, and beside it the tiles, FULL SCREEN, Credit,
    /// Plays on and Captions, so the picture and every control fit the panel's 640 pixels of height without scrolling.
    /// </summary>
    private DockPanel BigPage(Control left, Control tiles, VideoTitle title, Control? settingsStrip)
    {
        var side = new StackPanel
        {
            Spacing = Gaps.Tile,
            Children =
            {
                tiles,
                _fullScreenTile,
                Datum("Credit", Typeset.Prose(CreditOf(title), 13, ThemeManager.WhiteKey, wrap: true)),
                Head("Plays on"),
                _playsOn,
                Head("Captions"),
                _captions,
                _written,
            },
        };

        left.Width = BigPictureWidth + 2;

        var top = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*"),
            ColumnSpacing = 20,
            Children = { left, side },
        };
        Grid.SetColumn(side, 1);

        var body = new StackPanel { Spacing = 12, Children = { _stopped, top } };

        return Scrolled(body, settingsStrip, out _);
    }

    private static DockPanel Scrolled(Control body, Control? settingsStrip, out ScrollViewer scroll)
    {
        var page = new DockPanel();

        scroll = new ScrollViewer
        {
            Content = new Border { Padding = new Thickness(PagePadding), Child = body }.WithStripAbove(settingsStrip),
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
        };
        page.Children.Add(scroll);

        return page;
    }

    /// <summary>The full-screen row's tiles at the right; the timeline joins them on the left while full screen lasts.</summary>
    private void BuildBandRow()
    {
        _fullBack.Width = 96;
        _fullPlay.Width = 96;
        _fullForward.Width = 96;
        _exitFullScreen.Width = 176;

        var tiles = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = Gaps.Tile,
            Margin = new Thickness(20, 0, 0, 0),
            Children = { _fullBack, _fullPlay, _fullForward, _exitFullScreen },
        };
        DockPanel.SetDock(tiles, Dock.Right);
        _bandRow.Children.Add(tiles);
    }

    /// <summary>
    /// The window's full screen: the picture over the whole screen on black, with the band over its bottom. The big
    /// panel's: the picture over the panel's width with the control row under it, so nothing is drawn over the quad.
    /// </summary>
    private Grid BuildFull()
    {
        var full = new Grid { Name = FullScreenLayerName, Background = Brushes.Black };

        if (_big)
        {
            var row = new Border { Name = FullScreenBandName, Height = BandHeight, Padding = new Thickness(14, 10), Child = _bandRow };
            ThemeInk.Bind(row, Border.BackgroundProperty, ThemeManager.BgKey);
            full.RowDefinitions = new RowDefinitions("*," + BandHeight.ToString(CultureInfo.InvariantCulture));
            Grid.SetRow(row, 1);
            full.Children.Add(_fullPicture);
            full.Children.Add(row);
            _band = row;

            return full;
        }

        var backing = new Border { Opacity = 0.9 };
        ThemeInk.Bind(backing, Border.BackgroundProperty, ThemeManager.BgKey);

        var band = new Grid
        {
            Name = FullScreenBandName,
            Height = BandHeight,
            VerticalAlignment = VerticalAlignment.Bottom,
            Background = Brushes.Transparent,
            Transitions = BandTransitions(AnimationEffects.AreOn()),
            Children = { backing, new Border { Padding = new Thickness(20, 10), Child = _bandRow } },
        };

        full.Children.Add(_fullPicture);
        full.Children.Add(band);
        full.Focusable = true;
        full.PointerMoved += (_, e) => PointerMovedOver(e.GetPosition(full));
        full.SizeChanged += (_, _) => DrawBand();
        _band = band;

        return full;
    }

    /// <summary>The band's 200 ms fade each way, or none when Windows' animation effects are off.</summary>
    internal static Transitions? BandTransitions(bool animate) =>
        animate ? [new DoubleTransition { Property = OpacityProperty, Duration = BandFade }] : null;

    /// <summary>Enters or leaves full screen to match the host, while this page shows the title on its own screen.</summary>
    private void SyncFullScreen()
    {
        var wanted = _host.FullScreen && _host.PlaysOn == Here && IsCurrent && !Failed;

        if (wanted && _fullHost is null)
        {
            if (ShownIn() is { } host)
            {
                EnterFullScreen(host);
            }
        }
        else if (!wanted && _fullHost is not null)
        {
            ExitFullScreen();
        }
        else
        {
            DrawBand();
        }
    }

    /// <summary>The surface this page is shown on, when it and every parent up to that surface are visible.</summary>
    private IFullScreenHost? ShownIn()
    {
        for (Visual? at = this; at is not null; at = at.GetVisualParent())
        {
            if (!at.IsVisible)
            {
                return null;
            }

            if (at is IFullScreenHost host)
            {
                return host;
            }
        }

        return null;
    }

    private void EnterFullScreen(IFullScreenHost host)
    {
        _full ??= BuildFull();
        _pictureBorder.Child = null;
        _fullPicture.Child = _frame;
        _column.Children.Remove(_timeline);
        _timeline.VerticalAlignment = VerticalAlignment.Center;
        _bandRow.Children.Add(_timeline);
        _fullHost = host;
        _bandTimer = _big ? null : new FullScreenBandTimer(_host.Time);
        _bandShown = true;
        _pointerAt = null;
        host.ShowFullScreen(_full, LeaveFullScreen);

        if (!_big)
        {
            _full.Focus();
        }

        DrawBand();
    }

    private void ExitFullScreen()
    {
        if (_fullHost is not { } host || _full is null)
        {
            return;
        }

        _fullHost = null;
        host.EndFullScreen(_full);
        _fullPicture.Child = null;
        _bandRow.Children.Remove(_timeline);
        _timeline.VerticalAlignment = VerticalAlignment.Stretch;
        _pictureBorder.Child = _frame;
        _column.Children.Insert(1, _timeline);
        _bandTimer = null;
        _full.Cursor = null;
        _caption.FontSize = CaptionSize;
        _captionBand.Margin = new Thickness(20);
        PlaceWait(_frame);
    }

    /// <summary>EXIT FULL SCREEN, Escape, the controller's Back, and leaving the page.</summary>
    private void LeaveFullScreen()
    {
        _host.SetFullScreen(false);
        Refresh();
        ExitFullScreen();
    }

    private void PointerMovedOver(Point at)
    {
        if (_bandTimer is null || _pointerAt == at)
        {
            return;
        }

        var first = _pointerAt is null;
        _pointerAt = at;

        // The first report after entering only says where the pointer is; the band is already shown.
        if (first)
        {
            return;
        }

        _bandTimer.Moved();
        DrawBand();
    }

    /// <summary>Shows or hides the window's band and the pointer with it, and keeps the captions and the wait mark above it.</summary>
    private void DrawBand()
    {
        if (_fullHost is null || _full is null || _band is null || _bandTimer is null)
        {
            return;
        }

        _bandShown = _bandTimer.Shows(_bandShown && _band.IsPointerOver);
        _band.Opacity = _bandShown ? 1 : 0;
        _band.IsHitTestVisible = _bandShown;
        _full.Cursor = _bandShown ? null : _noCursor ??= new Cursor(StandardCursorType.None);

        var edges = new Thickness(FullScreenEdge, FullScreenEdge, FullScreenEdge, FullScreenEdge + (_bandShown ? BandHeight : 0));
        _captionBand.Margin = edges;
        _wait.Margin = edges;

        if (_full.Bounds.Height > 0)
        {
            _caption.FontSize = _full.Bounds.Height * CaptionShare;
        }
    }

    private static string CreditOf(VideoTitle title) => title.Credit ?? WatchHost.SourceOf(title).Split(" · ")[0];

    public Control? BarTool { get; }

    public string? HelpTopic => InterfaceCapability.Id;

    public string Summary =>
        _title.Subtitles is null ? $"{_title.Title}." : $"{_title.Title}, with captions from its subtitle file.";

    public event EventHandler? SummaryChanged
    {
        add { }
        remove { }
    }

    /// <summary>The crumb of one title's page, found again by <see cref="TitleOf"/>.</summary>
    public static NavCrumb CrumbOf(VideoTitle title) =>
        new(KeyPrefix + title.Source + "." + title.Id, title.Title) { Help = InterfaceCapability.Id, Whole = true };

    /// <summary>The title a crumb key names, if the host knows it.</summary>
    public static VideoTitle? TitleOf(WatchHost host, string key)
    {
        if (!key.StartsWith(KeyPrefix, StringComparison.Ordinal))
        {
            return null;
        }

        var rest = key[KeyPrefix.Length..];
        var dot = rest.IndexOf('.', StringComparison.Ordinal);

        return dot <= 0 ? null : host.Find(rest[..dot], rest[(dot + 1)..]);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _host.Changed += OnChanged;
        _attached = true;
        _poll.Start();
        Refresh();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _host.Changed -= OnChanged;
        _attached = false;
        _poll.Stop();

        if (_fullHost is not null)
        {
            _host.SetFullScreen(false);
            ExitFullScreen();
        }
    }

    private void OnChanged()
    {
        if (_attached)
        {
            Dispatcher.UIThread.Post(Refresh);
        }
    }

    private bool IsCurrent => _host.Current is { } current && current.Source == _title.Source && current.Id == _title.Id;

    private bool HasVideo => _host.Video.Source == WatchHost.PlaySource(_title) && _host.Video.State is not null;

    /// <summary>Whether this title stopped on a failure, whose notice and RETRY full screen would cover.</summary>
    private bool Failed => HasVideo && _host.Video.Failure is not null;

    private TimeSpan? Length() => HasVideo && _host.Video.Length is { } length ? length : _title.Length;

    private void Seek(TimeSpan to)
    {
        if (HasVideo)
        {
            _host.Video.Seek(to);
        }
        else
        {
            _host.PlaysHere(_big);
            _host.Play(_title, to);
        }
    }

    private void Skip(TimeSpan by)
    {
        if (HasVideo)
        {
            _host.Video.Skip(by);
        }
    }

    /// <summary>Makes this title the current one if it is not, and writes its captions from the soundtrack.</summary>
    private void WriteCaptions()
    {
        if (!IsCurrent)
        {
            _host.Open(_title);
        }

        _host.WriteCaptions();
        Refresh();
    }

    private void PlayOrPause()
    {
        if (HasVideo && _host.Video.State is VideoState.Playing or VideoState.Stalled or VideoState.Opening)
        {
            _host.Pause();
        }
        else
        {
            if (!IsCurrent)
            {
                _host.Open(_title);
            }

            if (!HasVideo)
            {
                _host.PlaysHere(_big);
            }

            _host.Resume();
        }

        Refresh();
    }

    internal void Refresh()
    {
        _refreshing = true;

        try
        {
            var video = _host.Video;
            var loaded = HasVideo;
            var state = loaded ? video.State : null;
            var kept = _host.Store.Find(_title.Source, _title.Id);
            var position = loaded ? video.Position : kept?.Place ?? TimeSpan.Zero;
            var length = Length();

            _play.Content = state is VideoState.Playing or VideoState.Stalled or VideoState.Opening ? "PAUSE" : "PLAY";
            _play.IsEnabled = _title.Playable;
            _back.IsEnabled = loaded;
            _forward.IsEnabled = loaded;
            _fromStart.IsEnabled = _title.Playable;
            _fullPlay.Content = _play.Content;
            _fullPlay.IsEnabled = _play.IsEnabled;
            _fullBack.IsEnabled = loaded;
            _fullForward.IsEnabled = loaded;

            if (!_bar.IsDragging)
            {
                _elapsed.Text = WatchPage.Clock(position);
                _bar.Position = length is { } total && total > TimeSpan.Zero ? Math.Clamp(position / total, 0, 1) : 0;
            }

            _length.Text = length is { } l ? WatchPage.Clock(l) : "--:--:--";
            _place.Text = WatchPage.Clock(position);
            _videoLength.Text = length is { } whole ? WatchPage.Clock(whole) : "Not given";
            _playsFrom.Text = _title.Media is { IsFile: false, Host: { Length: > 0 } host } ? host : "This computer";

            var here = _host.PlaysOn == Here;
            _fullScreenTile.IsEnabled = loaded && here && !Failed;
            _playsOn.SelectedIndex = IndexOf(_host.PlaysOn);
            _picture.IsVisible = here;
            _elsewhere.IsVisible = !here;
            _elsewhere.Text = here ? string.Empty : Elsewhere(_host.PlaysOn);

            if (here)
            {
                ShowFrame(loaded ? video.Frame : null);
            }

            DrawKind(loaded ? video.Frame : null);
            DrawWait(state);
            DrawFailure(loaded ? video.Failure : null, position);
            DrawCaptions(position, here && !_big, length);
            SyncFullScreen();

            _pushToTalk.IsChecked = _host.PauseForPushToTalk;
            _volume.Value = _host.Volume;
        }
        finally
        {
            _refreshing = false;
        }
    }

    private void DrawKind(VideoFrame? frame)
    {
        var extension = _title.Media is { } media ? Path.GetExtension(media.IsFile ? media.LocalPath : media.AbsolutePath).TrimStart('.').ToUpperInvariant() : string.Empty;
        var size = frame is null ? string.Empty : string.Create(CultureInfo.InvariantCulture, $"{frame.Width}×{frame.Height}");

        _videoKind.Text = string.Join(" · ", new[] { extension, size }.Where(part => part.Length > 0));
    }

    private void DrawWait(VideoState? state)
    {
        var waiting = state is VideoState.Opening or VideoState.Stalled
            ? _host.Video.Held ? WritingWait : $"Waiting for {SourceName()}…"
            : null;

        if (waiting == _waitingFor)
        {
            return;
        }

        _waitingFor = waiting;

        if (waiting is null)
        {
            _wait.Clear();
        }
        else
        {
            _wait.Wait(waiting);
        }
    }

    private string SourceName() => SourceName(_title);

    /// <summary>The source a title streams from, by name, or "this file".</summary>
    internal static string SourceName(VideoTitle title) =>
        title.Source == WatchHost.FileSource || !VideoSources.All.Contains(title.Source, StringComparer.Ordinal)
            ? "this file"
            : VideoSources.NameOf(title.Source);

    private void DrawFailure(VideoFailure? failure, TimeSpan position)
    {
        var text = failure == VideoFailure.Unreachable
            ? $"{SourceName()} stopped answering at {WatchPage.Clock(position)}. Your place is kept; RETRY carries on from there."
            : string.Empty;

        if (_failureState == (failure, text))
        {
            return;
        }

        _failureState = (failure, text);
        _stopped.Actions.Clear();

        if (failure is null)
        {
            _stopped.IsVisible = false;
            return;
        }

        _stopped.IsVisible = true;

        if (failure == VideoFailure.Unreachable)
        {
            _stopped.Label = StoppedLabel;
            _stopped.Text = text;
            _stopped.Detail = _title.Media?.Host.ToUpperInvariant();

            var retry = new Button { Name = RetryName, Content = "RETRY", MinHeight = TypeScale.MinimumTarget };
            retry.Click += (_, _) => _host.Resume();
            _stopped.Actions.Add(retry);

            return;
        }

        _stopped.Label = NoDecoderLabel;
        _stopped.Text = failure == VideoFailure.Picture
            ? "Windows has no decoder for this video. MP4 files with H.264 video play; try the MP4 copy from the same source."
            : "Windows has no decoder for this video's soundtrack. MP4 files with AAC sound play; try the MP4 copy from the same source.";
        _stopped.Detail = $"MEDIA FOUNDATION · NO DECODER · {Path.GetFileName(_title.Media?.IsFile == true ? _title.Media.LocalPath : _title.Media?.AbsolutePath ?? string.Empty)}";
    }

    /// <param name="over">Whether the cue is drawn over the picture; the headset's caption band shows it otherwise.</param>
    private void DrawCaptions(TimeSpan position, bool over, TimeSpan? length)
    {
        var cues = IsCurrent ? _host.Cues : [];
        var writing = IsCurrent && _host.Writing;
        var none = _title.Subtitles is null || (IsCurrent && !_host.CuesLoading && !writing && cues.Count == 0);
        var cue = over && _host.CaptionsOn && (writing || !none) ? SubtitleCues.At(cues, position) : null;

        _caption.Text = cue?.Text ?? string.Empty;
        _captionBand.IsVisible = cue is not null;
        _noSubtitles.IsVisible = none && !writing;
        DrawWritten(writing, position, length);

        var problem = writing ? _host.WritingProblem : null;

        if (_captionState is { } drawn && drawn.None == none && drawn.On == _host.CaptionsOn && drawn.Writing == writing && drawn.Problem == problem && drawn.CannotWrite == _host.CannotWrite)
        {
            return;
        }

        var cannotWrite = _host.CannotWrite;
        _captionState = (none, _host.CaptionsOn, writing, cannotWrite, problem);
        _write.IsEnabled = cannotWrite is null;

        if (!_big)
        {
            _captions.Statuses =
            [
                new ChoiceStatus(none ? "None for this title" : _title.Source == WatchHost.FileSource ? "Beside the video" : "From the source", none ? ChoiceTone.Grey : ChoiceTone.Yellow),
                new ChoiceStatus(
                    problem ?? (cannotWrite is null ? "As it plays · On this computer" : "Needs a speech model"),
                    problem is not null ? ChoiceTone.Red : writing ? ChoiceTone.Yellow : ChoiceTone.Grey),
                new ChoiceStatus("No captions", ChoiceTone.Grey),
            ];
        }

        _captions.SetOptionEnabled(0, !none);
        _captions.SetOptionEnabled(1, cannotWrite is null || writing);
        _captions.SelectedIndex = !_host.CaptionsOn ? 2 : writing ? 1 : none ? 2 : 0;
    }

    private static Control WrittenHeading(bool stacked, string text) => stacked
        ? Gauge.StackedHeading("Captions written to", text, ThemeManager.AKey)
        : Gauge.Heading("Captions written to", text, ThemeManager.AKey);

    /// <summary>How far the written captions reach, beside the picture's position, while they are written; stacked in the big panel's side column.</summary>
    private void DrawWritten(bool writing, TimeSpan position, TimeSpan? length)
    {
        var shown = writing;
        _written.IsVisible = shown;

        if (!shown || _host.WrittenTo is not { } written)
        {
            _writtenText = null;
            return;
        }

        var text = _host.WrittenToEnd
            ? $"the end · playing {WatchPage.Clock(position)}"
            : $"{WatchPage.Clock(written)} · playing {WatchPage.Clock(position)}";

        if (text == _writtenText)
        {
            return;
        }

        _writtenText = text;
        _written.Children[0] = WrittenHeading(_big, text);
        Gauge.Fill(_writtenTrack, _host.WrittenToEnd ? 1 : length is { } total && total > TimeSpan.Zero ? written / total : 0);
    }

    /// <summary>Draws the newest picture; on the big panel only the first of each size, since the headset's quad covers it.</summary>
    private void ShowFrame(VideoFrame? frame)
    {
        if (frame is null
            || ReferenceEquals(frame, _shown)
            || (_big && _bitmap is { } drawn && drawn.PixelSize == new PixelSize(frame.Width, frame.Height)))
        {
            return;
        }

        _shown = frame;
        var bitmap = FrameBitmap.Draw(frame, _bitmap);

        if (!ReferenceEquals(bitmap, _bitmap))
        {
            _bitmap = bitmap;
            _picture.Source = bitmap;
        }

        _picture.InvalidateVisual();
    }

    /// <summary>Refreshes from the headset's tick; true when anything drawn changed since the last tick.</summary>
    internal bool Tick()
    {
        Refresh();

        var drawn = string.Join(
            '|',
            _elapsed.Text,
            _play.Content,
            _picture.IsVisible,
            _bitmap?.PixelSize,
            _elsewhere.Text,
            _failureState?.Text,
            _failureState?.Failure,
            _waitingFor,
            _caption.Text,
            _writtenText,
            _playsOn.SelectedIndex,
            _captions.SelectedIndex,
            _back.IsEnabled,
            _fullHost is not null);

        if (drawn == _ticked)
        {
            return false;
        }

        _ticked = drawn;
        return true;
    }

    private VideoScreen Here => _big ? VideoScreen.BigPanel : VideoScreen.Window;

    /// <summary>The Plays on option for <paramref name="screen"/>, or -1 where this page does not offer it.</summary>
    private int IndexOf(VideoScreen screen) =>
        _big
            ? screen switch { VideoScreen.BigPanel => 0, VideoScreen.MiniPanel => 1, _ => -1 }
            : (int)screen;

    private VideoScreen? ScreenAt(int index) =>
        _big
            ? index switch { 0 => VideoScreen.BigPanel, 1 => VideoScreen.MiniPanel, _ => null }
            : index is >= 0 and <= 2 ? (VideoScreen)index : null;

    /// <summary>What the picture area says while the picture is on another screen.</summary>
    internal static string Elsewhere(VideoScreen screen) => screen switch
    {
        VideoScreen.BigPanel => "Playing on the big panel.",
        VideoScreen.MiniPanel => "Playing on the mini panel.",
        _ => "Playing in the d47 window.",
    };

    private Control VolumeRow()
    {
        var label = Typeset.Chrome("VIDEO VOLUME", 13, ThemeManager.GreyKey, FontWeight.SemiBold, vertical: VerticalAlignment.Center);
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("240,*"), ColumnSpacing = 12, Children = { label, _volume } };
        Grid.SetColumn(_volume, 1);

        return row;
    }

    private static Control Head(string text) =>
        Typeset.Chrome(text.ToUpperInvariant(), 13, ThemeManager.AKey, FontWeight.SemiBold, margin: new Thickness(0, 8, 0, 0));

    private static Border Datum(string label, Control value)
    {
        var name = Typeset.Chrome(label.ToUpperInvariant(), 12, ThemeManager.GreyKey, FontWeight.Medium);
        var slab = new Border
        {
            Padding = new Thickness(14, 10),
            Child = new StackPanel { Spacing = 2, Children = { name, value } },
        };
        ThemeInk.Bind(slab, Border.BackgroundProperty, ThemeManager.TileKey);

        return slab;
    }

    private static Button Tile(string name, string text, string accessibleName)
    {
        var tile = new Button
        {
            Name = name,
            Content = text,
            MinHeight = TypeScale.MinimumTarget,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetName(tile, accessibleName);

        return tile;
    }
}
