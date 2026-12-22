using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using D47.App.Controls;
using D47.Core.Stories;

namespace D47.App.Panel;

/// <summary>
/// The Catalogue's filter as a sentence of tokens, the panel of the token pressed opening inside the page under it,
/// and the results line with Clear filters.
/// </summary>
internal sealed class CatalogueFilters : TokenFilterBar<CatalogueFilters.Kind>
{
    internal enum Kind
    {
        Black,
        Rating,
    }

    private static readonly string[] BlackLabels = ["Anywhere", "In the black"];
    private static readonly string[] RatingLabels = ["Any rating", "4 stars & up", "3 stars & up", "2 stars & up", "1 star & up"];

    private readonly Dictionary<Kind, Segment> _segments = [];
    private readonly Control[] _ratingControls;
    private int? _minStars;
    private bool _black;
    private bool _ratingsShown = true;

    public CatalogueFilters(StoryFilter start)
        : base(null)
    {
        _minStars = start.MinStars;
        _black = start.InTheBlack;

        var sentence = new WrapPanel { Orientation = Orientation.Horizontal };
        sentence.Children.Add(Words("Show stories set"));
        sentence.Children.Add(Token(Kind.Black, "Setting"));
        _ratingControls = [Words("with"), Token(Kind.Rating, "Rating")];

        foreach (var control in _ratingControls)
        {
            sentence.Children.Add(control);
        }

        Assemble(sentence, null);

        Refresh();
    }

    public StoryFilter Filter => new(_minStars, _black);

    /// <summary>Whether the rating token shows: the Story ratings setting.</summary>
    public bool RatingsShown
    {
        get => _ratingsShown;
        set
        {
            if (_ratingsShown == value)
            {
                return;
            }

            _ratingsShown = value;
            Refresh();
        }
    }

    /// <summary>Draws "N of M stories", and Clear filters while <paramref name="filtered"/>.</summary>
    public void ShowResults(int shown, int total, bool filtered)
    {
        ShowCount(shown, total, "stories");
        ClearShown = filtered;
    }

    protected override void Clear()
    {
        _minStars = null;
        _black = false;
        Open = null;
        Refresh();
        RaiseChanged();
    }

    private int Selected(Kind kind) => kind switch
    {
        Kind.Black => _black ? 1 : 0,
        _ => _minStars is { } stars ? Math.Clamp(5 - stars, 0, RatingLabels.Length - 1) : 0,
    };

    protected override void Update()
    {
        foreach (var control in _ratingControls)
        {
            control.IsVisible = _ratingsShown;
        }

        if (!_ratingsShown && Open == Kind.Rating)
        {
            Open = null;
        }

        Values[Kind.Black].Text = BlackLabels[Selected(Kind.Black)].ToUpperInvariant();
        Values[Kind.Rating].Text = RatingLabels[Selected(Kind.Rating)].ToUpperInvariant();

        foreach (var (kind, segment) in _segments)
        {
            segment.SelectedIndex = Selected(kind);
        }
    }

    protected override Control PanelFor(Kind kind) =>
        _segments.TryGetValue(kind, out var built)
            ? built
            : kind switch
            {
                Kind.Black => OptionsPanel(kind, BlackLabels, "Setting", index => _black = index == 1),
                _ => OptionsPanel(kind, RatingLabels, "Rating", index => _minStars = index == 0 ? null : 5 - index),
            };

    private Segment OptionsPanel(Kind kind, IReadOnlyList<string> options, string name, Action<int> pick)
    {
        var segment = new Segment { ItemsSource = options, SelectedIndex = Selected(kind) };
        AutomationProperties.SetName(segment, name + " options");

        segment.SelectionChanged += (_, _) =>
        {
            if (Syncing || segment.SelectedIndex < 0)
            {
                return;
            }

            pick(segment.SelectedIndex);
            Open = null;
            Refresh();
            RaiseChanged();
        };

        _segments[kind] = segment;
        return segment;
    }
}
