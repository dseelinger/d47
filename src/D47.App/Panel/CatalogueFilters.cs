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
        Rating,
        Sort,
    }

    private static readonly string[] RatingLabels = ["Any rating", "4 stars & up", "3 stars & up", "2 stars & up", "1 star & up"];

    private static readonly Dictionary<StorySort, string> SortLabels = new()
    {
        [StorySort.Catalogue] = "Catalogue order",
        [StorySort.HighestRated] = "Highest rating",
        [StorySort.Genre] = "Genre",
    };

    private readonly Dictionary<Kind, Control> _panels = [];
    private readonly Dictionary<Kind, Segment> _segments = [];
    private readonly Control[] _ratingControls;
    private int? _minStars;
    private StorySort _sort;
    private bool _ratingsShown = true;

    public CatalogueFilters(StoryFilter start)
        : base(null)
    {
        _minStars = start.MinStars;
        _sort = start.Sort;

        var sentence = new WrapPanel { Orientation = Orientation.Horizontal };
        sentence.Children.Add(Words("Show all stories"));
        _ratingControls = [Words("with"), Token(Kind.Rating, "Rating")];

        foreach (var control in _ratingControls)
        {
            sentence.Children.Add(control);
        }

        sentence.Children.Add(Words("sorted by"));
        sentence.Children.Add(Token(Kind.Sort, "Sort"));

        Assemble(sentence, null);

        Refresh();
    }

    public StoryFilter Filter => new(_minStars, _sort);

    /// <summary>Whether the rating token and the Highest rating sort show: the Story ratings setting.</summary>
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
        _sort = StorySort.Catalogue;
        Open = null;
        Refresh();
        RaiseChanged();
    }

    private IReadOnlyList<StorySort> SortOptions =>
        _ratingsShown ? [StorySort.Catalogue, StorySort.HighestRated, StorySort.Genre] : [StorySort.Catalogue, StorySort.Genre];

    private StorySort ShownSort => SortOptions.Contains(_sort) ? _sort : StorySort.Catalogue;

    private int Selected(Kind kind) => kind == Kind.Rating
        ? _minStars is { } stars ? Math.Clamp(5 - stars, 0, RatingLabels.Length - 1) : 0
        : SortOptions.ToList().IndexOf(ShownSort);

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

        Values[Kind.Rating].Text = RatingLabels[Selected(Kind.Rating)].ToUpperInvariant();
        Values[Kind.Sort].Text = SortLabels[ShownSort].ToUpperInvariant();

        if (_segments.TryGetValue(Kind.Sort, out var sort) && sort.ItemsSource.Count != SortOptions.Count)
        {
            sort.ItemsSource = SortOptions.Select(option => SortLabels[option]).ToList();
        }

        foreach (var (kind, segment) in _segments)
        {
            segment.SelectedIndex = Selected(kind);
        }
    }

    protected override Control PanelFor(Kind kind)
    {
        if (_panels.TryGetValue(kind, out var built))
        {
            return built;
        }

        return _panels[kind] = kind == Kind.Rating
            ? OptionsPanel(kind, RatingLabels, "Rating", index => _minStars = index == 0 ? null : 5 - index)
            : OptionsPanel(kind, SortOptions.Select(option => SortLabels[option]).ToList(), "Sort", index => _sort = SortOptions[index]);
    }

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
