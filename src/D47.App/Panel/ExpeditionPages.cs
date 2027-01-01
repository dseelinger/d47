using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using D47.App.Controls;
using D47.App.Theming;
using D47.Core.Capabilities.Builtin;
using D47.Core.Interface;
using D47.Core.Knowledge;

namespace D47.App.Panel;

/// <summary>What the Expeditions pages remember between redraws on one surface: the line under the tiles, and the imports no lookup answered.</summary>
internal sealed class ExpeditionMemory
{
    private readonly Dictionary<string, string> _replies = new(StringComparer.Ordinal);
    private readonly HashSet<string> _unanswered = new(StringComparer.Ordinal);

    /// <summary>The line under an expedition's tiles, or null for none.</summary>
    public string? Reply(string id) => _replies.GetValueOrDefault(id);

    public void Say(string id, string? text)
    {
        if (text is null)
        {
            _replies.Remove(id);
        }
        else
        {
            _replies[id] = text;
        }
    }

    /// <summary>Whether the last import into the expedition got no answer from the system lookup.</summary>
    public bool Unanswered(string id) => _unanswered.Contains(id);

    public void SetUnanswered(string id, bool unanswered)
    {
        if (unanswered)
        {
            _unanswered.Add(id);
        }
        else
        {
            _unanswered.Remove(id);
        }
    }
}

/// <summary>Astrometrics › Expeditions and the pages below it.</summary>
public static class ExpeditionPages
{
    /// <summary>The Commander's expeditions.</summary>
    public const string RootKey = "routing.expeditions";

    /// <summary>One expedition, followed by its id.</summary>
    public const string ExpeditionPrefix = "routing.expedition:";

    /// <summary>Add a stop to an expedition, followed by its id.</summary>
    public const string AddStopPrefix = "routing.expedition.add:";

    /// <summary>Import a list as a new expedition.</summary>
    public const string ImportKey = "routing.expeditions.import";

    /// <summary>Import a list onto the end of an expedition, followed by its id.</summary>
    public const string ImportIntoPrefix = "routing.expedition.import:";

    public const string NoPosition = "No position";

    /// <summary>The Notice text when the lookup did not answer at all.</summary>
    public const string LookupUnanswered =
        "The system lookup did not answer, so every stop is kept as written. Plot next stop still works from the name.";

    /// <summary>The line under OPEN A FILE on the headset.</summary>
    public const string OpenOnDesktop = "Opening a file is done from the desktop window.";

    /// <summary>The line under SAVE TO A FILE on the headset.</summary>
    public const string SaveOnDesktop = "Saving to a file is done from the desktop window.";

    public static NavCrumb RootCrumb { get; } = new(RootKey, "Expeditions") { Help = ExpeditionCapability.Id };

    public static NavCrumb ExpeditionCrumb(Expedition expedition) => Crumb(ExpeditionPrefix + expedition.Id, expedition.Name);

    public static NavCrumb AddStopCrumb(Expedition expedition) => Crumb(AddStopPrefix + expedition.Id, "Add a stop");

    public static NavCrumb ImportCrumb { get; } = Crumb(ImportKey, "Import a list");

    public static NavCrumb ImportIntoCrumb(Expedition expedition) => Crumb(ImportIntoPrefix + expedition.Id, "Import a list");

    /// <summary>Whether a crumb key names one of these pages.</summary>
    public static bool Owns(string key) =>
        key == RootKey
        || key == ImportKey
        || key.StartsWith(ExpeditionPrefix, StringComparison.Ordinal)
        || key.StartsWith(AddStopPrefix, StringComparison.Ordinal)
        || key.StartsWith(ImportIntoPrefix, StringComparison.Ordinal);

    /// <summary>Draws whichever of these pages a crumb names.</summary>
    /// <param name="showOnMap">Opens the Galaxy map on an expedition; null where the surface has no map.</param>
    internal static Control Build(
        NavCrumb crumb,
        RoutingSurface surface,
        PanelNavigator nav,
        bool headset,
        ExpeditionMemory memory,
        Action<string>? showOnMap)
    {
        if (surface is not { Expeditions: { } book, Commander: not null })
        {
            return Missing("Expeditions are not available on this surface.");
        }

        if (crumb.Key == RootKey)
        {
            return new ExpeditionsPage(surface, book, nav);
        }

        if (crumb.Key == ImportKey)
        {
            return new ExpeditionImportPage(surface, book, nav, headset, memory, null);
        }

        var id = After(crumb.Key, ExpeditionPrefix) ?? After(crumb.Key, AddStopPrefix) ?? After(crumb.Key, ImportIntoPrefix);
        var fid = FrontierId(surface);

        if (id is null || fid is null || book.Get(id, fid) is not { } expedition)
        {
            return Missing("That expedition is gone.");
        }

        if (crumb.Key.StartsWith(AddStopPrefix, StringComparison.Ordinal))
        {
            return new ExpeditionStopPage(surface, book, nav, expedition, memory);
        }

        if (crumb.Key.StartsWith(ImportIntoPrefix, StringComparison.Ordinal))
        {
            return new ExpeditionImportPage(surface, book, nav, headset, memory, expedition);
        }

        return new ExpeditionPage(surface, book, nav, headset, memory, expedition.Id, showOnMap);
    }

    internal static string? FrontierId(RoutingSurface surface) =>
        surface.Commander?.Invoke()?.Identity.FrontierId is { Length: > 0 } fid ? fid : null;

    internal static string Date(DateTimeOffset at) => at.UtcDateTime.ToString("d MMM yyyy", CultureInfo.InvariantCulture);

    internal static string LightYears(double distance) => distance.ToString("#,0.0", CultureInfo.InvariantCulture) + " LY";

    /// <summary>Whether a Commander already has an expedition by that name, other than <paramref name="except"/>.</summary>
    internal static bool Taken(ExpeditionBook book, string fid, string name, string? except = null) =>
        book.For(fid).Any(expedition =>
            expedition.Id != except && string.Equals(expedition.Name, name.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>The distinct names of the stops with no position, in order.</summary>
    internal static IReadOnlyList<string> Unplaced(Expedition expedition) =>
        [.. expedition.Stops.Where(stop => stop.Position is null).Select(stop => stop.System).Distinct(StringComparer.OrdinalIgnoreCase)];

    /// <summary>The first three names, then a count of the rest: "A, B, C and 2 more", or "A, B or C" when there is no rest.</summary>
    internal static string FirstThree(IReadOnlyList<string> names)
    {
        var shown = names.Take(3).ToList();
        var rest = names.Count - shown.Count;

        if (rest > 0)
        {
            return $"{string.Join(", ", shown)} and {rest} more";
        }

        return shown.Count switch
        {
            1 => shown[0],
            _ => $"{string.Join(", ", shown.Take(shown.Count - 1))} or {shown[^1]}",
        };
    }

    internal static string Plural(int count, string one, string many) => count == 1 ? $"1 {one}" : $"{count} {many}";

    internal static Button Tile(string content, string name, bool destructive = false)
    {
        var tile = new Button { Content = content, Height = TypeScale.MinimumTarget, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(tile, name);

        if (destructive)
        {
            tile.Classes.Add(Settings.SettingsView.DestructiveClass);
        }

        return tile;
    }

    /// <summary>A 44px square tile with a text glyph; its hover label only off the headset.</summary>
    internal static Button Glyph(string glyph, string says, bool headset)
    {
        var tile = new Button
        {
            Content = Glyphs.Text(glyph, TypeScale.Small),
            Width = TypeScale.MinimumTarget,
            Height = TypeScale.MinimumTarget,
            Padding = default,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
        };

        AutomationProperties.SetName(tile, says);

        if (!headset)
        {
            ToolTip.SetTip(tile, says);
        }

        return tile;
    }

    /// <summary>An upper-case chrome mark, 12px.</summary>
    internal static TextBlock Mark(string text, string key)
    {
        var mark = StatTile.Caption(text, key);
        mark.FontWeight = FontWeight.Medium;
        mark.TextWrapping = TextWrapping.NoWrap;

        return mark;
    }

    internal static TextBlock Mono(string text, string key, double size = TypeScale.Small) => Typeset.Mono(text, size, key);

    internal static TextBlock Line(string text, double size, string key) => Typeset.Prose(text, size, key, wrap: true);

    /// <summary>The row under a page of stops: which are shown, and the tiles that turn to the pages either side.</summary>
    /// <param name="turn">Given the page to show.</param>
    internal static Grid Pager(int page, int total, string readoutName, Action<int> turn)
    {
        var readout = Mono(FactionModel.PageReadout(page, total), ThemeManager.GreyKey);
        readout.Name = readoutName;
        readout.VerticalAlignment = VerticalAlignment.Center;

        var previous = Tile("◄ PREVIOUS", "Previous stops");
        previous.IsEnabled = page > 0;
        previous.Click += (_, _) => turn(page - 1);

        var next = Tile("NEXT ►", "Next stops");
        next.IsEnabled = FactionModel.ClampPage(page + 1, total) > page;
        next.Click += (_, _) => turn(page + 1);

        var tiles = new StackPanel { Orientation = Orientation.Horizontal, Spacing = Gaps.Tile, Children = { previous, next } };
        Grid.SetColumn(tiles, 1);

        return new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            MinHeight = TypeScale.MinimumTarget,
            Margin = new Thickness(14, 0, 0, 0),
            Children = { readout, tiles },
        };
    }

    /// <summary>A row of tiles <see cref="Gaps.Tile"/> apart that wraps as a row of tiles does.</summary>
    internal static WrapPanel Tiles(params Control[] tiles)
    {
        var row = new WrapPanel { ItemSpacing = Gaps.Tile, LineSpacing = Gaps.Tile, Orientation = Orientation.Horizontal };

        foreach (var tile in tiles)
        {
            row.Children.Add(tile);
        }

        return row;
    }

    /// <summary>A page body capped at 900px in a scroller.</summary>
    internal static Control Page(StackPanel body, double width = 900) => new DockPanel
    {
        Margin = new Thickness(14),
        Children =
        {
            LoadoutPages.Scrolling(new Grid
            {
                ColumnDefinitions = [new ColumnDefinition(GridLength.Star) { MaxWidth = width }],
                Children = { body },
            }),
        },
    };

    internal static Control Field(string label, FieldNeed need, params Control[] controls)
    {
        var field = new StackPanel { Spacing = 3, Children = { FormField.Label(label, need) } };

        foreach (var control in controls)
        {
            field.Children.Add(control);
        }

        return field;
    }

    /// <summary>Removes <paramref name="control"/> from its parent panel, so a redraw can place it again.</summary>
    internal static T Loose<T>(T control)
        where T : Control
    {
        if (control.Parent is Avalonia.Controls.Panel panel)
        {
            panel.Children.Remove(control);
        }
        else if (control.Parent is Decorator decorator)
        {
            decorator.Child = null;
        }
        else if (control.Parent is ContentControl content)
        {
            content.Content = null;
        }

        return control;
    }

    internal static Control Missing(string why)
    {
        var text = RoutingKit.Prose(why, TypeScale.Body);
        text.Margin = new Thickness(14);

        return text;
    }

    private static NavCrumb Crumb(string key, string word) =>
        new(key, word) { Help = ExpeditionCapability.Id, Whole = true };

    private static string? After(string key, string prefix) =>
        key.StartsWith(prefix, StringComparison.Ordinal) ? key[prefix.Length..] : null;
}
