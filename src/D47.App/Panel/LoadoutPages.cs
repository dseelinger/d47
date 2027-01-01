using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Automation;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Documents;

using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.Reactive;
using Avalonia.VisualTree;
using D47.App.Controls;
using D47.App.Theming;
using D47.Core.Engineers;
using D47.Core.Interface;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Loadout;

namespace D47.App.Panel;

/// <summary>
/// The pages of Commander › Assets: an index, then an item, then a slot — drawn once and shown for every mode
/// (Phase 26, "Ships"; Phase 27, "The same page, on foot").
/// </summary>
public static class LoadoutPages
{
    /// <summary>The Ships page of Commander › Assets.</summary>
    public const string FleetRoot = "loadout.ships";

    /// <summary>How a ship's crumb is keyed, so a page can be rebuilt from the trail alone.</summary>
    public const string ShipPrefix = "loadout.ship:";

    /// <summary>And a slot's, below it.</summary>
    public const string SlotPrefix = "loadout.slot:";

    /// <summary>And a ship's Power page, beside its slots (#469).</summary>
    public const string PowerPrefix = "loadout.power:";

    /// <summary>The third mode: what every plan needs that the Commander is not carrying.</summary>
    public const string CarrierRoot = "loadout.carrier";

    public const string GapRoot = "loadout.gap";

    /// <summary>Draws whichever level a crumb names.</summary>
    /// <param name="gap">
    /// Where the gap gets its arithmetic, or null for a surface with no on-foot half — the tab then has
    /// the one root Phase 26 gave it.
    /// </param>
    public static Control Build(
        NavCrumb crumb,
        IReadOnlyList<ILoadoutMode> modes,
        GapSource? gap,
        CarrierSource? carrier,
        PanelNavigator nav,
        PanelPrompts prompts,
        Func<string, Task<bool>>? copy = null,

        // Ships' own settings (#218), drawn only on FleetRoot — Suits and the other modes share
        // IndexPage but not this strip.
        Func<Control?>? settingsStrip = null,

        // The captain and tower's own settings (#218, #305), drawn only on CarrierRoot.
        Func<Control?>? carrierSettingsStrip = null,

        // Who to go and unlock next, so the Materials page can name them rather than only gate them (#477).
        EngineerSource? engineers = null,

        // The Materials footer's time.
        JournalClock? materialsClock = null,

        // Draws Fleet › Ships › Compare, and puts its tile on the Ships index (#562).
        Func<Control>? compare = null,

        // Draws Fleet › Stored modules (#563).
        Func<Control>? stored = null,

        // Draws Fleet › Crew (#564).
        Func<Control>? crew = null,

        // Opens Plan's Carrier Route card from Fleet › Carrier, with From set (#637).
        Func<string?, bool>? planCarrierRoute = null,

        // The captain's and tower's pictures, on Fleet › Carrier.
        CarrierPictures? carrierPictures = null,

        // Which model each fleet carrier is drawn as.
        CarrierHullMemory? carrierHulls = null,

        // Where dragged slot-table column widths are kept, or null where the surface has no mouse.
        ColumnWidthMemory? columnWidths = null,

        // Plays the waiting bed under a search or a plot.
        D47.App.Voice.WaitSound? waitSound = null,

        // Where the column arrangements are kept.
        ColumnArrangementMemory? columnArrangements = null,

        // Runs a Systems search from the Materials ledgers' search tiles.
        Func<SystemSearchLink?>? systemSearch = null,

        // Opens Astrometrics › Galaxy map on a system; null where there is no galaxy map.
        Action<GalaxyMapStar>? showOnMap = null)
    {
        if (crumb.Key == ComparePage.Key && compare is not null)
        {
            return compare();
        }

        if (crumb.Key == StoredModulesPage.RootKey && stored is not null)
        {
            return stored();
        }

        if (crumb.Key == CrewPage.RootKey && crew is not null)
        {
            return crew();
        }

        if (crumb.Key == CarrierRoot && carrier is not null)
        {
            return new CarrierPage(
                carrier,
                copy: copy,
                settingsStrip: carrierSettingsStrip?.Invoke(),
                planRoute: planCarrierRoute,
                pictures: carrierPictures,
                hulls: carrierHulls,
                hullPictures: modes.FirstOrDefault(mode => mode.ItemPrefix == ShipPrefix)?.Pictures ?? false);
        }

        if (crumb.Key.StartsWith(PowerPrefix, StringComparison.Ordinal)
            && modes.FirstOrDefault(mode => mode.ItemPrefix == ShipPrefix) is { } ships)
        {
            return new PowerPage(ships, nav, crumb.Key[PowerPrefix.Length..]);
        }

        foreach (var mode in modes)
        {
            if (crumb.Key.StartsWith(mode.SlotPrefix, StringComparison.Ordinal))
            {
                var (item, slot) = SplitSlot(crumb.Key[mode.SlotPrefix.Length..]);
                return new SlotPage(mode, prompts, item, slot, copy);
            }

            if (crumb.Key.StartsWith(mode.ItemPrefix, StringComparison.Ordinal))
            {
                return new ItemPage(mode, nav, crumb.Key[mode.ItemPrefix.Length..], prompts, copy, columnWidths, waitSound, columnArrangements);
            }
        }

        if (crumb.Key == GapRoot && gap is not null)
        {
            return new MaterialsPage(gap, materialsClock ?? new JournalClock(() => null), engineers, nav, copy, columnWidths, columnArrangements, systemSearch, showOnMap, prompts);
        }

        if (crumb.Key.StartsWith(MaterialsPage.DetailPrefix, StringComparison.Ordinal)
            && gap is not null
            && MaterialCatalogue.Find(crumb.Key[MaterialsPage.DetailPrefix.Length..]) is { } material)
        {
            return new MaterialDetailPage(gap, nav, material, materialsClock ?? new JournalClock(() => null), waitSound, copy, showOnMap);
        }

        if (crumb.Key.StartsWith(MaterialsPage.OnFootPrefix, StringComparison.Ordinal)
            && gap is not null
            && MaterialCatalogue.Find(crumb.Key[MaterialsPage.OnFootPrefix.Length..]) is { Ledger: MaterialLedger.ShipLocker } resource)
        {
            return new OnFootDetailPage(gap, nav, resource, materialsClock ?? new JournalClock(() => null));
        }

        var root = modes.FirstOrDefault(mode => mode.RootKey == crumb.Key) ?? modes[0];

        return new IndexPage(
            root,
            nav,
            prompts,
            root.RootKey == FleetRoot ? settingsStrip?.Invoke() : null,
            root.RootKey == FleetRoot && compare is not null ? () => nav.Drill(ComparePage.Crumb) : null,
            copy);
    }

    /// <summary>The crumb for a ship, and for a slot of it.</summary>
    public static NavCrumb Ship(D47.Core.Ships.FleetEntry entry) =>
        new(ShipPrefix + ShipsMode.Key(entry), entry.Name ?? entry.HullName) { Level = ShipPrefix };

    /// <summary>A ship's Power page, which takes the whole strip.</summary>
    public static NavCrumb Power(string buildId) =>
        new(PowerPrefix + buildId, "Power") { Level = PowerPrefix, Whole = true };

    /// <summary>The crumb for one row of an index, and for one slot below it.</summary>
    public static NavCrumb Crumb(ILoadoutMode mode, LoadoutRow row) =>
        new(mode.ItemPrefix + row.Key, row.Word) { Level = mode.ItemPrefix };

    /// <summary>One slot of one item.</summary>
    public static NavCrumb SlotCrumb(ILoadoutMode mode, LoadoutRow row) =>
        new(mode.SlotPrefix + row.Key, row.Word)
        {
            Level = mode.SlotPrefix,

            // A slot is where a blueprint is chosen, so its help is the blueprint page rather than the fleet
            // page the root declares.
            Help = mode.SlotHelp,
        };

    internal static (string Item, string Slot) SplitSlot(string key)
    {
        var at = key.IndexOf('|', StringComparison.Ordinal);

        return at < 0 ? (key, string.Empty) : (key[..at], key[(at + 1)..]);
    }

    // ------------------------------------------------------------------ shared drawing

    internal const string PlanSlot = "Plan this slot";
    internal const string ChangePlan = "Change the plan";
    internal const string RemoveEngineering = "Remove the planned engineering";
    internal const string RemoveModule = "Remove the module";
    internal const string ClearPlan = "Clear the plan";
    internal const string NoEngineeringReason = "No engineering is planned here.";
    internal const string NoPlanReason = "Nothing is planned here.";

    /// <summary>Marks the row or card the other pane is drawing.</summary>
    internal const string ShowingClass = "showing";

    /// <summary>One pressable line of an index.</summary>
    /// <param name="showing">Whether this is the row the other pane is drawing, which fills it solid (#110).</param>
    /// <param name="markKey">The mark's ink, where it is not the row's secondary ink.</param>
    internal static Control Row(
        string text,
        string? aside,
        bool marked,
        Action pressed,
        bool engineered = false,
        bool showing = false,
        string? markKey = null,
        string? system = null,
        Func<string, Task<bool>>? copy = null)
    {
        var label = ListRow.Name(new TextBlock
        {
            Text = text,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center,
        });

        // A grid rather than a dock, because a right-docked child takes as much width as it asks for and the
        // fill child gets what is left (remediation.md 14, item 1).
        var body = new Grid
        {
            ColumnDefinitions =
            [
                new ColumnDefinition(GridLength.Auto),
                new ColumnDefinition(GridLength.Star) { MinWidth = 120 },
                new ColumnDefinition(GridLength.Auto),
                new ColumnDefinition(GridLength.Auto),
            ],
        };

        if (aside is { Length: > 0 })
        {
            var note = new TextBlock
            {
                Text = aside,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0, 0, 0),

                // Wrapped, so a note too long for what is left of the row becomes two lines rather than
                // pushing the name out of the way.
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Right,
            };

            ListRow.Aside(note);
            Grid.SetColumn(note, 2);
            body.Children.Add(note);

            // Capped against the row's own width, because an Auto column measures a wrapping block as though
            // it had forever: without this the note asks for its whole width on one line, is given less, and
            // is cut off mid-word rather than wrapping.
            body.SizeChanged += (_, size) =>
                note.MaxWidth = Math.Max(80, size.NewSize.Width * 0.6);

            if (system is { Length: > 0 } && copy is not null)
            {
                SystemLink.InSentence(note, system, part => ListRow.Aside(new TextBlock { Text = part }));

                var glyph = D47.App.Controls.CopyGlyph.For(system, copy);
                glyph.Margin = new Thickness(6, 0, 0, 0);
                Grid.SetColumn(glyph, 3);
                body.Children.Add(glyph);
            }
        }

        // The marks, and they are marks rather than columns: "this slot has a plan" and "this module is
        // engineered" are booleans, and a column for either would be a column that is empty on most rows of
        // most ships. **Two independent facts, and which is which has to be readable at a glance**
        // (remediation.md 15, item 10).
        if (engineered)
        {
            label.Inlines =
            [
                new Run(text.ToUpperInvariant()),
                Gear(label),
            ];
        }

        // The dot stays in the left gutter, which is the Commander's call rather than a consequence: the two
        // marks answer different questions, and a plan existing is a fact about the *row* where a roll having
        // been done is a fact about the module named in it.
        if (marked)
        {
            var mark = new TextBlock
            {
                Text = "●",
                FontSize = TypeScale.Secondary,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0),
            };

            if (markKey is null)
            {
                ListRow.SecondaryInk(mark);
            }
            else
            {
                ThemeInk.Bind(mark, TextBlock.ForegroundProperty, markKey);
            }

            body.Children.Add(mark);
        }

        Grid.SetColumn(label, 1);

        body.Children.Add(label);

        var button = ListRow.Dress(
            new Button { Content = body, HorizontalAlignment = HorizontalAlignment.Stretch },
            showing);

        button.Classes.Set(ShowingClass, showing);

        button.Click += (_, _) => pressed();

        return button;
    }

    /// <summary>
    /// One thing in the index, as a card in a grid rather than a bar in a list (asked for 2026-09-03).
    /// A list-row tile: a black hull cell, the name in Saira upper case, and a solid A fill when this is
    /// the card the other pane is drawing.
    /// </summary>
    /// <param name="text">
    /// The name in full — with the hull in parentheses where the Commander has named the ship — read as
    /// this card's accessible name, so a lookup that cannot see the upper-case headline still finds it by
    /// the name it has always had.
    /// </param>
    /// <param name="aside">
    /// The lines under the name — hull, where it is, what is planned — each its own line rather than one
    /// wrapped note.
    /// </param>
    /// <param name="headline">The name alone, drawn upper case — the hull now has its own line below.</param>
    internal static Control Card(
        string text,
        string? aside,
        bool marked,
        Action pressed,
        LoadoutStanding standing,
        string? hull = null,
        bool drawings = false,
        bool showing = false,
        string? headline = null,
        string badgeText = "CURRENT SHIP",
        string? system = null,
        Func<string, Task<bool>>? copy = null)
    {
        headline ??= text;

        // The picture takes whatever height the card has spare; without one, the name sits at the top.
        var body = new Grid
        {
            RowDefinitions =
            [
                new RowDefinition(drawings ? GridLength.Star : GridLength.Auto),
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Auto),
            ],
        };

        Image? spinning = null;
        Bitmap? resting = null;

        if (drawings && ShipArt.For(hull) is { } picture)
        {
            resting = picture;

            var cell = new Border
            {
                // Pure black in every theme — the picture is framed against nothing else (#278).
                Background = Brushes.Black,
                Margin = new Thickness(0, 0, 0, 6),
            };

            // Uniform, so a hull keeps its proportions whatever share of the width the column count left the
            // card; and centred in the row rather than stretched to it, because a Sidewinder and a Type-10
            // are framed to fill the same box already and letting the control stretch would undo that.
            var drawing = new Image
            {
                Source = picture,
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };

            cell.Child = drawing;

            Grid.SetRow(cell, 0);
            body.Children.Add(cell);

            spinning = drawing;

            // **"Flying now" as a badge on the cell, not as a highlighted card** (#289, reported 2026-09-04),
            // in the corner and backed so it reads over any hull's own colours (#278).
            if (standing == LoadoutStanding.Active)
            {
                var badge = Pill(badgeText);

                Grid.SetRow(badge, 0);
                body.Children.Add(badge);
            }
        }
        else if (standing == LoadoutStanding.Active)
        {
            // No hull cell to carry it, so the badge sits on the card itself instead.
            var badge = Pill(badgeText);

            Grid.SetRow(badge, 0);
            body.Children.Add(badge);
        }

        var label = ListRow.NameInk(new TextBlock
        {
            Text = headline.ToUpperInvariant(),
            FontFamily = Fonts.ChromeFamily,
            FontSize = TypeScale.Body,
            FontWeight = FontWeight.SemiBold,
            TextWrapping = TextWrapping.Wrap,
            MaxLines = 2,
            TextTrimming = TextTrimming.CharacterEllipsis,
        });

        if (marked)
        {
            // The plan dot keeps the meaning it has on a row — a plan exists here — and keeps travelling with
            // the name rather than becoming a corner badge that would then be one of two corner badges saying
            // different things.
            label.Inlines =
            [
                new Run(headline.ToUpperInvariant()),
                Dot(label),
            ];
        }

        Grid.SetRow(label, 1);
        body.Children.Add(label);

        if (aside is { Length: > 0 })
        {
            // Hull, where it is, and what is planned — each on its own line beneath the name (#278).
            var lines = new StackPanel { Margin = new Thickness(0, 1, 0, 0) };

            var glyphed = false;

            foreach (var line in aside.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                var said = ListRow.SecondaryInk(new TextBlock
                {
                    Text = line,
                    FontSize = TypeScale.Secondary,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                });

                if (!glyphed
                    && system is { Length: > 0 }
                    && copy is not null
                    && line.Contains(system, StringComparison.Ordinal))
                {
                    glyphed = true;
                    said.VerticalAlignment = VerticalAlignment.Center;
                    SystemLink.InSentence(said, system, part => ListRow.SecondaryInk(new TextBlock { Text = part, FontSize = TypeScale.Secondary }));

                    var glyph = D47.App.Controls.CopyGlyph.For(system, copy);
                    Grid.SetColumn(glyph, 1);

                    lines.Children.Add(new Grid
                    {
                        ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto)],
                        ColumnSpacing = 6,
                        Children = { said, glyph },
                    });

                    continue;
                }

                lines.Children.Add(said);
            }

            Grid.SetRow(lines, 2);
            body.Children.Add(lines);
        }

        var button = ListRow.Dress(
            new Button
            {
                Content = body,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Stretch,
                Padding = new Thickness(10, 8),
            },
            showing);

        button.Classes.Set(ShowingClass, showing);

        // The name in full, for anything that cannot see the upper-case headline (#278).
        AutomationProperties.SetName(button, text);

        if (spinning is { } turning && resting is { } still)
        {
            button.Click += (_, _) =>
            {
                // The rotation first, then the drill, and both on the one press (#289).
                HullTurntable.Play(turning, hull, still);

                pressed();
            };

            // **And again when this card is the one being rebuilt**, which the press itself causes: opening a
            // ship redraws the index so it can outline what it opened, so the image the press started the
            // video on is thrown away a moment later.
            turning.AttachedToVisualTree += (_, _) =>
            {
                if (HullTurntable.Resumes(hull))
                {
                    HullTurntable.Play(turning, hull, still);
                }
            };
        }
        else
        {
            button.Click += (_, _) => pressed();
        }

        return button;
    }

    /// <summary>A filled Cyan chip with Knock ink, meaning "yours".</summary>
    private static Control Pill(string said)
    {
        var text = new TextBlock
        {
            Text = said,
            FontFamily = Fonts.ChromeFamily,
            FontSize = TypeScale.Meta,
            FontWeight = FontWeight.SemiBold,
            LetterSpacing = TypeScale.Meta * Fonts.ChromeTracking,
        };

        var pill = new Border
        {
            Padding = new Thickness(7, 2),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            Child = text,
        };

        ThemeInk.Bind(text, TextBlock.ForegroundProperty, ThemeManager.KnockKey);
        ThemeInk.Bind(pill, Border.BackgroundProperty, ThemeManager.CyanKey);

        return pill;
    }

    /// <summary>The plan mark, as an inline so it travels with the name on a card, in the row's secondary ink.</summary>
    private static Run Dot(TextBlock host) => Secondary(new Run(" ●"), host);

    /// <summary>
    /// The say-line along the bottom of a page: the phrase for what the Commander is looking at.
    /// </summary>
    internal static Control SayLine(string phrase)
    {
        var said = new TextBlock
        {
            Text = $"Say: “{phrase}”",
            FontSize = TypeScale.Secondary,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 12, 0, 0),
        };

        ThemeInk.Bind(said, TextBlock.ForegroundProperty, ThemeManager.GreyKey);

        return said;
    }

    /// <summary>One line of a page, drawn the way its tone says.</summary>
    internal static Control Stepped(LoadoutLine line, Func<string, Task<bool>>? copy)
    {
        if (line.Copy is { } target && copy is not null)
        {
            // Beside the text for the same reason the stepper is: the line is one string that is both shown
            // and spoken, so it keeps its sentence and the control sits next to it.
            // The sentence takes the width the copy tile does not use, and wraps.
            var copyable = new Grid
            {
                ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto)],
                ColumnSpacing = 6,
            };

            var said = Line(line);
            said.VerticalAlignment = VerticalAlignment.Center;
            copyable.Children.Add(said);

            if (said is TextBlock sentence)
            {
                SystemLink.InSentence(sentence, target.Value, part => Toned(part, line.Tone == LoadoutTone.Here ? ThemeManager.CyanKey : ThemeManager.AKey, line.Tone == LoadoutTone.Body ? TypeScale.Body : TypeScale.Secondary));
            }

            var glyph = D47.App.Controls.CopyGlyph.For(target.Value, copy);
            Grid.SetColumn(glyph, 1);
            copyable.Children.Add(glyph);

            return copyable;
        }

        if (line.Step is not { } step)
        {
            return Line(line);
        }

        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
        };

        row.Children.Add(Line(line));

        // The label and value last, then the buttons that move it (remediation.md 17, item 11).
        if (step.Label.Length > 0)
        {
            row.Children.Add(new TextBlock
            {
                Text = $"{step.Label} {step.Value.ToString(CultureInfo.InvariantCulture)}",
                FontSize = TypeScale.Body,
                VerticalAlignment = VerticalAlignment.Center,
            });
        }

        // Highest first, which is how the offer is ordered and how a Commander reads a grade: up is better.
        var at = step.Offered.ToList().IndexOf(step.Value);

        row.Children.Add(Nudge("▲", at > 0, () => step.Set(step.Offered[at - 1])));
        row.Children.Add(Nudge("▼", at >= 0 && at < step.Offered.Count - 1, () => step.Set(step.Offered[at + 1])));

        return row;
    }

    private static Button Nudge(string glyph, bool live, Action pressed)
    {
        var button = new Button
        {
            Content = glyph,
            FontSize = TypeScale.Secondary,
            Padding = new Thickness(8, 2),
            IsEnabled = live,
            VerticalAlignment = VerticalAlignment.Center,
        };

        button.Click += (_, _) => pressed();

        return button;
    }

    /// <summary>Headings as sections; body and engineered lines as values in A; danger in Red; the rest Grey.</summary>
    internal static Control Line(LoadoutLine line) => line.Runs.Count > 0 ? Coloured(line) : line.Tone switch
    {
        LoadoutTone.Heading => Section(line.Text),
        LoadoutTone.ListHead => ListHead(line.Text),
        LoadoutTone.Body => Toned(line.Text, ThemeManager.AKey, TypeScale.Body),
        LoadoutTone.Danger => Toned(line.Text, ThemeManager.RedKey),
        LoadoutTone.Engineered => Toned(line.Text, ThemeManager.AKey),
        LoadoutTone.Here => Toned(line.Text, ThemeManager.CyanKey, TypeScale.Body),
        LoadoutTone.Good => Toned(line.Text, ThemeManager.BlueKey),
        LoadoutTone.Warn => Toned(line.Text, ThemeManager.AKey),
        _ => Muted(line.Text),
    };

    /// <summary>A line drawn as one run per part, each in its own ink; the size follows the line's tone.</summary>
    private static TextBlock Coloured(LoadoutLine line)
    {
        var block = new SelectableTextBlock
        {
            FontSize = line.Tone == LoadoutTone.Body ? TypeScale.Body : TypeScale.Secondary,
            TextWrapping = TextWrapping.Wrap,
        };

        var inlines = new InlineCollection();

        foreach (var part in line.Runs)
        {
            var run = new Run(part.Text);

            ThemeInk.Bind(run, Run.ForegroundProperty, part.InkKey);
            inlines.Add(run);
        }

        block.Inlines = inlines;

        return block;
    }

    /// <summary>
    /// Lines in order, with each run of lines that carry figures laid as one grid of stat tiles and the
    /// rest drawn as <see cref="Stepped"/> does.
    /// </summary>
    internal static IEnumerable<Control> Figures(IEnumerable<LoadoutLine> lines, Func<string, Task<bool>>? copy, int maxColumns = 3)
    {
        var tiles = new List<Control>();

        foreach (var line in lines)
        {
            if (line.Stats.Count > 0)
            {
                tiles.AddRange(line.Stats.Select(stat => StatTile.Build(stat.Label, stat.Value, stat.Ink)));
                continue;
            }

            if (tiles.Count > 0)
            {
                yield return StatTile.Grid([.. tiles], maxColumns: maxColumns);
                tiles = [];
            }

            yield return Stepped(line, copy);
        }

        if (tiles.Count > 0)
        {
            yield return StatTile.Grid([.. tiles], maxColumns: maxColumns);
        }
    }

    internal static TextBlock Muted(string text) => Toned(text, ThemeManager.GreyKey);

    /// <summary>A section heading: uppercase White Saira over a 1px A rule, selectable; compact for mini.</summary>
    internal static Control Section(string text, bool compact = false)
    {
        var block = new SelectableTextBlock();

        TitleText.Style(block, TypeScale.Section, TitleRank.Group);
        TitleText.Show(block, text);

        var section = TitleText.GroupRow(block);
        section.Margin = compact ? new Thickness(0, 4, 0, 2) : new Thickness(0, 14, 0, 6);

        return section;
    }

    /// <summary>A group inside a block: uppercase A Saira at 13px over a 1px Line rule, selectable.</summary>
    internal static Control ListHead(string text)
    {
        var block = new SelectableTextBlock
        {
            FontFamily = Fonts.ChromeFamily,
            FontSize = TypeScale.Small,
            FontWeight = FontWeight.SemiBold,
            LetterSpacing = TypeScale.Small * 0.08,
            TextWrapping = TextWrapping.NoWrap,
        };

        TitleText.Show(block, text);
        ThemeInk.Bind(block, TextBlock.ForegroundProperty, ThemeManager.AKey);

        var rule = new Border { Height = 1, Margin = new Thickness(0, 6, 0, 0) };
        ThemeInk.Bind(rule, Border.BackgroundProperty, ThemeManager.LineKey);

        return new StackPanel
        {
            Margin = new Thickness(0, 10, 0, 2),
            Children = { block, rule },
        };
    }

    /// <summary>Prose in a detail pane, and it is selectable (#122).</summary>
    internal static TextBlock Toned(string text, string key, double size = TypeScale.Secondary)
    {
        var block = new SelectableTextBlock
        {
            Text = text,
            FontSize = size,
            TextWrapping = TextWrapping.Wrap,
        };

        ThemeInk.Bind(block, TextBlock.ForegroundProperty, key);
        return block;
    }

    /// <summary>
    /// The name atop a slot detail pane, one rank above <see cref="Heading"/> — no top margin, so the
    /// pane does not open with a gap (#249).
    /// </summary>
    internal static TextBlock SlotName(string text)
    {
        var block = new SelectableTextBlock
        {
            Text = text,
            FontSize = TypeScale.Subheading,
            FontWeight = FontWeight.Bold,
        };

        ThemeInk.Bind(block, TextBlock.ForegroundProperty, ThemeManager.WhiteKey);

        return block;
    }

    internal static Button Press(string label, Action pressed)
    {
        var button = new Button
        {
            Content = label,
            HorizontalAlignment = HorizontalAlignment.Left,
        };

        button.Click += (_, _) => pressed();

        return button;
    }

    /// <summary>
    /// The mark meaning a roll has been done, as an inline so it travels with the name it is about, in
    /// the row's secondary ink (remediation.md 17, item 10).
    /// </summary>
    private static Run Gear(TextBlock host) => Secondary(new Run(" ⚙"), host);

    /// <summary>Colours <paramref name="run"/> with the secondary ink of the row <paramref name="host"/> sits in.</summary>
    private static Run Secondary(Run run, TextBlock host)
    {
        run.Bind(Run.ForegroundProperty, host.GetObservable(ListRow.SecondaryBrushProperty));
        return run;
    }

    /// <summary>The coin: this module is locked behind a Powerplay pledge (Phase 38).</summary>
    private static Run Coin()
    {
        var coin = new Run($" {ShipsMode.Coin}");

        ThemeInk.Bind(coin, Run.ForegroundProperty, ThemeManager.RedKey);

        return coin;
    }

    /// <summary>The waiting question, as a banner with two answers (Phase 38).</summary>
    internal static Control Notice(LoadoutNotice notice, Action<string> answered)
    {
        var text = new TextBlock
        {
            Text = notice.Text,
            FontSize = TypeScale.Body,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 8),
        };

        ThemeInk.Bind(text, TextBlock.ForegroundProperty, ThemeManager.WhiteKey);

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = Gaps.Tile,
        };

        buttons.Children.Add(Press("Yes, revise my checklist", () => answered(notice.Yes())));
        buttons.Children.Add(Press("No, leave both alone", () => answered(notice.No())));

        var border = new Border
        {
            Padding = new Thickness(12, 10),
            Margin = new Thickness(0, 0, 0, 10),
            Child = new StackPanel { Children = { text, buttons } },
        };

        ThemeInk.Bind(border, Border.BackgroundProperty, ThemeManager.SlabKey);

        return border;
    }

    /// <summary>One gauge at the head of a slot list — a labelled horizontal bar (Phase 38).</summary>
    internal static Control Gauge(LoadoutGauge gauge)
    {
        var stack = new StackPanel { Spacing = 4, Margin = new Thickness(0, 6, 0, 6) };

        var fillKey = Controls.Gauge.FillKey(Fill(gauge.Tone));

        // A modelled reading is marked "~": every figure in it was worked out rather than read off the game.
        stack.Children.Add(Controls.Gauge.Heading(
            gauge.Name, gauge.Modelled ? $"~ {gauge.Reading}" : gauge.Reading, fillKey));

        stack.Children.Add(Bar(gauge, fillKey));

        // The figures under the points they belong to, where the gauge supplied any.
        if (gauge.Scale.Count > 0)
        {
            stack.Children.Add(Scale(gauge));
        }

        // What the marks are, and anything wrong with the figures.
        var said = string.Join(
            " · ",
            gauge.Marks
                .Where(mark => !gauge.Scale.Any(tick =>
                    string.Equals(tick.Label, mark.Label, StringComparison.Ordinal)))
                .Select(mark => mark.Label)
                .Append(gauge.Note)
                .Where(text => text is { Length: > 0 }));

        if (said.Length > 0)
        {
            stack.Children.Add(Muted(said));
        }

        return stack;
    }

    /// <summary>Danger is over its limit and Warn is capacity; every other tone is progress.</summary>
    internal static GaugeFill Fill(LoadoutTone tone) => tone switch
    {
        LoadoutTone.Danger => GaugeFill.Over,
        LoadoutTone.Warn => GaugeFill.Capacity,
        _ => GaugeFill.Progress,
    };

    /// <summary>
    /// The figures written under the points on the bar they belong to (the Commander's instruction,
    /// 2026-09-01).
    /// </summary>
    private static Control Scale(LoadoutGauge gauge)
    {
        var row = new Grid();

        foreach (var tick in gauge.Scale)
        {
            var at = Math.Clamp(double.IsFinite(tick.At) ? tick.At : 0, 0, 1);

            var over = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions
                {
                    new(new GridLength(at, GridUnitType.Star)),
                    new(new GridLength(1 - at, GridUnitType.Star)),
                },
            };

            var text = new TextBlock
            {
                Text = tick.Label,
                FontSize = TypeScale.Small,
                HorizontalAlignment = HorizontalAlignment.Right,
            };

            ThemeInk.Bind(text, TextBlock.ForegroundProperty, ThemeManager.GreyKey);

            Grid.SetColumn(text, 0);
            over.Children.Add(text);

            Grid.SetColumnSpan(over, 2);
            row.Children.Add(over);
        }

        return row;
    }

    /// <summary>A bar with nothing but a track and an A fill, for a criterion that carries only a fraction (#17).</summary>
    internal static Control MeasureBar(double fill) => Controls.Gauge.Track(fill, ThemeManager.AKey);

    /// <summary>The bar itself: a track, a fill, and a hairline per mark.</summary>
    private static Grid Bar(LoadoutGauge gauge, string fillKey)
    {
        var track = Controls.Gauge.Track(gauge.Fill, fillKey);

        // Each mark, as its own two-column grid over the same track.
        foreach (var mark in gauge.Marks)
        {
            var at = Math.Clamp(double.IsFinite(mark.At) ? mark.At : 0, 0, 1);

            var over = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions
                {
                    new(new GridLength(at, GridUnitType.Star)),
                    new(new GridLength(1 - at, GridUnitType.Star)),
                },
            };

            var hairline = new Border
            {
                Width = 2,
                HorizontalAlignment = HorizontalAlignment.Right,
            };

            ThemeInk.Bind(hairline, Border.BackgroundProperty, ThemeManager.WhiteKey);

            // **The mark says what it is** (asked 2026-09-01 — *"I can't remember what the white bar on the
            // blue line is for"*).
            var reach = new Border
            {
                Width = 12,
                Background = Brushes.Transparent,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 0, -5, 0),
                Child = hairline,
            };

            ToolTip.SetTip(reach, mark.Label);
            AutomationProperties.SetName(reach, mark.Label);

            Grid.SetColumn(reach, 0);
            over.Children.Add(reach);

            Grid.SetColumnSpan(over, 2);
            track.Children.Add(over);
        }

        return track;
    }

    internal const string SlotTable = "Fleet.Slots";

    /// <summary>A slot row and whether the page is showing its slot, which the Plan cell inks by.</summary>
    internal readonly record struct SlotLine(LoadoutRow Row, bool Showing);

    /// <summary>The slot table; its id is shared by every ship. Size is offered and not shown until added.</summary>
    internal static ArrangedTable<SlotLine> NewSlotTable(ColumnWidthMemory? widths = null, ColumnArrangementMemory? arrangements = null) =>
        new(SlotTable, SlotFields(), arrangements, widths);

    private static IReadOnlyList<TableField<SlotLine>> SlotFields() =>
    [
        new("Slot", new TableColumn("Slot"), SlotCell) { Label = "Slot", Sort = SortColumn<SlotLine>.Text("Slot", line => line.Row.Parts?.Slot), Filters = [] },
        new("Current", new TableColumn("Current", ColumnFit.Fill), line => Cell(line.Row.Parts!.Current, line.Row.Parts.Vacant, line.Row.Engineered, bold: true))
        {
            Label = "Current",
            Sort = SortColumn<SlotLine>.Text("Current", line => line.Row.Parts?.Current.Module),
            Filters = SideValues(line => line.Row.Parts?.Current, "Nothing fitted"),
            More = [new TableField<SlotLine>("Mark", new TableColumn("Mark", ColumnFit.Fixed) { Fixed = 22 }, MarkCell)],
        },
        new("Plan", new TableColumn("Plan", ColumnFit.Fill), line => Planned(line.Row.Parts!, line.Showing))
        {
            Label = "Plan",
            Sort = SortColumn<SlotLine>.Text("Plan", line => line.Row.Parts?.Plan?.Module),
            Filters = SideValues(line => line.Row.Parts?.Plan, "Nothing planned"),
        },
        new("Draw", new TableColumn("Draw", ColumnFit.Fixed) { Fixed = 60 }, line => DrawCell(line.Row.Parts!.Draw))
        {
            Label = "Draw",
            Sort = SortColumn<SlotLine>.Figure<double>("MW", line => DrawAmount(line.Row.Parts?.Draw), SortDirection.Descending),
            Filters = [],
            Alignment = HorizontalAlignment.Right,
        },
        new("Size", new TableColumn("Size"), line => SizeCell(line.Row.Parts!.Size))
        {
            Label = "Size",
            Sort = SortColumn<SlotLine>.Figure<int>("Size", line => line.Row.Parts?.Size, SortDirection.Descending),
            Filters = [],
            Alignment = HorizontalAlignment.Right,
            ByDefault = false,
        },
    ];

    /// <summary>The module, roll and experimental effect one side of a slot names.</summary>
    private static IReadOnlyList<ValueList<SlotLine>> SideValues(Func<SlotLine, LoadoutSide?> side, string none) =>
    [
        ValueLists.One<SlotLine>("Module", line => side(line)?.Module, none),
        ValueLists.One<SlotLine>("Blueprint", line => side(line)?.Blueprint, "No blueprint"),
        ValueLists.One<SlotLine>("Experimental", line => side(line)?.Experimental, "No experimental"),
    ];

    private static double? DrawAmount(LoadoutDraw? draw) =>
        draw is not null && double.TryParse(Figure(draw.Reading), NumberStyles.Float, CultureInfo.InvariantCulture, out var megawatts) ? megawatts : null;

    private static Control SlotCell(SlotLine line)
    {
        // The slot, muted: it is what the row is *about* rather than what the row says, and the heading above
        // already names the block it belongs to.
        var slot = ListRow.SecondaryInk(new TextBlock
        {
            Text = line.Row.Parts!.Slot,
            FontSize = TypeScale.Body,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 0, 10, 0),
        });

        TruncationTip.Watch(slot, () => line.Row.Word);

        return slot;
    }

    /// <summary>The arrow: there is work left in this slot, between what is fitted and what is planned.</summary>
    private static Control MarkCell(SlotLine line) => ListRow.SecondaryInk(new TextBlock
    {
        Text = line.Row.Marked ? "►" : string.Empty,
        FontSize = TypeScale.Secondary,
        VerticalAlignment = VerticalAlignment.Center,
    });

    private static Control SizeCell(int? size)
    {
        var cell = TableCells.Number(size);
        cell.FontSize = TypeScale.Body;

        return cell;
    }

    /// <summary>
    /// The one header above a ship's slot list, because two columns that are not labelled are two
    /// columns a Commander has to work out (docs/plans/change-requests.md 38).
    /// </summary>
    internal static TableGrid SlotHeader(ArrangedTable<SlotLine> table)
    {
        var line = table.Header();

        line.Margin = new Thickness(12, 6, 12, 2);

        return line;
    }

    /// <summary>
    /// A slot row: what the slot is, what is in it, and what the plan asks for
    /// (docs/plans/change-requests.md 38).
    /// </summary>
    internal static Control SlotRow(LoadoutRow row, Action pressed, ArrangedTable<SlotLine> table, bool showing = false)
    {
        var line = table.Row(new SlotLine(row, showing));

        line.VerticalAlignment = VerticalAlignment.Center;

        var button = ListRow.Dress(
            new Button { Content = line, HorizontalAlignment = HorizontalAlignment.Stretch },
            showing);

        button.Classes.Set(ShowingClass, showing);

        // The slot's name in full, for anything that cannot see the row.
        AutomationProperties.SetName(button, row.Word);

        button.Click += (_, _) => pressed();

        return button;
    }

    /// <summary>
    /// The plan column: a tick where the hull already matches, the roll alone where only the module
    /// does, and nothing at all where there is no plan.
    /// </summary>
    private static Control Planned(LoadoutParts parts, bool showing)
    {
        if (parts.Plan is not { } plan)
        {
            return new TextBlock();
        }

        if (parts.Met)
        {
            var tick = new TextBlock
            {
                Text = "✓",
                FontSize = TypeScale.Body,
                VerticalAlignment = VerticalAlignment.Center,
            };

            // Met, on the status ladder.
            ThemeInk.Bind(tick, TextBlock.ForegroundProperty, ThemeManager.BlueKey);

            return tick;
        }

        // Only what is still to change is drawn.
        var moduleDue = plan.Module is { Length: > 0 } wanted
                        && !string.Equals(wanted, parts.Current.Module, StringComparison.Ordinal);
        var blueprintDue = plan.Blueprint is { Length: > 0 } && (moduleDue || !parts.BlueprintApplied);
        var experimentalDue = plan.Experimental is { Length: > 0 } && (moduleDue || !parts.ExperimentalApplied);

        var due = plan with
        {
            Module = moduleDue ? plan.Module : null,
            Long = moduleDue ? plan.Long : null,
            Blueprint = blueprintDue ? plan.Blueprint : null,
            Grade = blueprintDue ? plan.Grade : null,
            Experimental = experimentalDue ? plan.Experimental : null,
            Effects = blueprintDue ? plan.Effects : [],
        };

        return Cell(
            due,
            string.Empty,
            gear: false,
            bold: false,
            showing ? null : new PlanInks(ThemeManager.WhiteKey, ThemeManager.AKey, ThemeManager.CyanKey));
    }

    /// <summary>
    /// What this slot draws, right-aligned, with the <c>~</c> prefix the Power gauge uses for a modelled
    /// reading — or a blank cell for a slot with no figure (#252).
    /// </summary>
    private static Control DrawCell(LoadoutDraw? draw) => ListRow.Aside(new TextBlock
    {
        Text = draw is null ? string.Empty : draw.Modelled ? $"~{Figure(draw.Reading)}" : Figure(draw.Reading),
        VerticalAlignment = VerticalAlignment.Center,
        HorizontalAlignment = HorizontalAlignment.Right,
    });

    private static string Figure(string reading)
    {
        var text = reading.StartsWith("~", StringComparison.Ordinal) ? reading[1..].TrimStart() : reading;

        return text.EndsWith(" MW", StringComparison.Ordinal) ? text[..^3] : text;
    }

    /// <summary>
    /// One side of a slot row, drawn: the module, then what was rolled on it, then as much of what the
    /// roll did as the column has room for.
    /// </summary>
    /// <param name="vacant">
    /// What a silent side says. "empty" for the hull, and nothing for a plan — a slot with no plan is
    /// not an empty plan, it is a slot nobody has asked anything of.
    /// </param>
    /// <param name="gear">
    /// Whether a roll has been done here, which is only ever the hull's fact.
    /// </param>
    /// <param name="bold">
    /// Whether the module leads in bold, which the hull's side does and a plan does not.
    /// </param>
    private static Control Cell(LoadoutSide side, string vacant, bool gear, bool bold, PlanInks? inks = null)
    {
        var cell = new TextBlock
        {
            FontSize = TypeScale.Body,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 0, 10, 0),
        };

        // What is fitted is the row's name; the plan, and a silent side, are secondary.
        if (bold && !side.Silent)
        {
            ListRow.NameInk(cell);
        }
        else
        {
            ListRow.SecondaryInk(cell);
        }

        if (side.Silent)
        {
            cell.Text = vacant;

            return cell;
        }

        if (inks is not null)
        {
            return Coloured(cell, side, inks);
        }

        var head = Rolled(side);
        var module = side.Module ?? string.Empty;

        Natural(cell, module, head, side.Effects, bold, gear, side.Gated);

        // **`Text` where one run would do.** A `TextBlock` carrying `Inlines` reports no `Text` at all, so a
        // cell drawn as inlines is invisible to anything reading the panel by text — which is how the tests
        // read it, and how the VR surface's capture check does.
        if (module.Length == 0)
        {
            cell.Text = head;
            cell.FontSize = TypeScale.Secondary;
            ListRow.SecondaryInk(cell);
            Trailing(cell, null, string.Empty, head, side.Effects, bold);
            Hover(cell, side);

            return cell;
        }

        var inlines = new InlineCollection { new Run(module) { FontWeight = bold ? FontWeight.Bold : FontWeight.Normal } };

        // The gear travels with the last word of the name (remediation.md 17, item 10).
        if (gear)
        {
            inlines.Add(Gear(cell));
        }

        // And the coin, for a module a Powerplay pledge is needed to buy (Phase 38).
        if (side.Gated)
        {
            inlines.Add(Coin());
        }

        if (head.Length > 0 || side.Effects.Count > 0)
        {
            var rest = new Run(head.Length > 0 ? $" · {head}" : string.Empty)
            {
                FontSize = TypeScale.Secondary,
            };

            rest.Bind(Run.ForegroundProperty, cell.GetObservable(ListRow.SecondaryBrushProperty));
            inlines.Add(rest);
            Trailing(cell, rest, module, head, side.Effects, bold);
        }

        if (inlines.Count == 1)
        {
            cell.Text = module;
            cell.FontWeight = bold ? FontWeight.Bold : FontWeight.Normal;
        }
        else
        {
            cell.Inlines = inlines;
        }

        Hover(cell, side);

        return cell;
    }

    /// <summary>The theme brush keys of the three parts of a plan cell.</summary>
    private sealed record PlanInks(string Module, string Blueprint, string Experimental);

    /// <summary>
    /// A plan cell with one run per part, each in its own ink, separated by " · "; the effects run, where
    /// there is one, stays in the row's secondary ink.
    /// </summary>
    private static Control Coloured(TextBlock cell, LoadoutSide side, PlanInks inks)
    {
        var module = side.Module ?? string.Empty;
        var head = Rolled(side);
        var blueprint = side.Blueprint is { Length: > 0 } rolled
            ? side.Grade is { } grade and > 0 ? $"{rolled} G{grade.ToString(CultureInfo.InvariantCulture)}" : rolled
            : string.Empty;
        var experimental = side.Experimental ?? string.Empty;

        Natural(cell, module, head, side.Effects, false, gear: false, side.Gated);

        var parts = new List<(string Text, string Ink, double Size)>();

        if (module.Length > 0)
        {
            parts.Add((module, inks.Module, TypeScale.Body));
        }

        if (blueprint.Length > 0)
        {
            parts.Add((blueprint, inks.Blueprint, TypeScale.Secondary));
        }

        if (experimental.Length > 0)
        {
            parts.Add((experimental, inks.Experimental, TypeScale.Secondary));
        }

        if (parts.Count == 1 && side.Effects.Count == 0 && !side.Gated)
        {
            cell.Text = parts[0].Text;
            cell.FontSize = parts[0].Size;
            ThemeInk.Bind(cell, TextBlock.ForegroundProperty, parts[0].Ink);
            Hover(cell, side);

            return cell;
        }

        var inlines = new InlineCollection();

        foreach (var (text, ink, size) in parts)
        {
            if (inlines.Count > 0)
            {
                inlines.Add(Secondary(new Run(" · ") { FontSize = TypeScale.Secondary }, cell));
            }

            var run = new Run(text) { FontSize = size };

            ThemeInk.Bind(run, Run.ForegroundProperty, ink);
            inlines.Add(run);

            if (ink == inks.Module && side.Gated)
            {
                inlines.Add(Coin());
            }
        }

        if (side.Effects.Count > 0)
        {
            var tail = Secondary(new Run { FontSize = TypeScale.Secondary }, cell);

            inlines.Add(tail);

            void Fit()
            {
                var said = Fitted(cell, module, head, side.Effects, false);
                var rest = said.Length > head.Length ? said[head.Length..] : string.Empty;

                tail.Text = head.Length == 0 && parts.Count > 0 && rest.Length > 0 ? $" · {rest}" : rest;
            }

            cell.SizeChanged += (_, _) => Fit();
            Fit();
        }

        cell.Inlines = inlines;
        Hover(cell, side);

        return cell;
    }

    /// <summary>
    /// Keeps the trailing run — the roll and what it did — to whatever the column has left, and
    /// re-figures it whenever the cell changes width, which is what "dynamic" has to mean on a panel
    /// that runs from 512 to 2048 logical pixels and is resized by hand.
    /// </summary>
    private static void Trailing(
        TextBlock cell,
        Run? run,
        string module,
        string head,
        IReadOnlyList<string> effects,
        bool bold)
    {
        if (effects.Count == 0)
        {
            return;
        }

        void Fit()
        {
            var said = Fitted(cell, module, head, effects, bold);

            if (run is null)
            {
                cell.Text = said;
            }
            else
            {
                run.Text = said.Length > 0 ? $" · {said}" : string.Empty;
            }
        }

        cell.SizeChanged += (_, _) => Fit();
        Fit();
    }

    /// <summary>
    /// The long name on the tooltip while the cell actually clips it, so a short one is never the only
    /// one (the Commander's ruling, 2026-08-25).
    /// </summary>
    private static void Hover(TextBlock cell, LoadoutSide side)
    {
        if (side.Long is { Length: > 0 } spelled)
        {
            TruncationTip.Watch(cell, () => spelled);
        }
    }

    /// <summary>The roll itself — blueprint, grade, experimental — which never gets trimmed away.</summary>
    private static string Rolled(LoadoutSide side)
    {
        var said = new List<string>();

        if (side.Blueprint is { Length: > 0 } blueprint)
        {
            said.Add(side.Grade is { } grade and > 0
                ? $"{blueprint} G{grade.ToString(CultureInfo.InvariantCulture)}"
                : blueprint);
        }

        if (side.Experimental is { Length: > 0 } experimental)
        {
            said.Add(experimental);
        }

        return string.Join(" · ", said);
    }

    /// <summary>As many effects as the cell has room for, cut at a whole effect.</summary>
    private static string Fitted(
        TextBlock cell, string module, string head, IReadOnlyList<string> effects, bool bold)
    {
        // What is left after the module has taken its share.
        var room = cell.Bounds.Width
                   - Wide(module, cell.FontFamily, TypeScale.Body, bold)
                   - 12;

        if (room < 60)
        {
            return head;
        }

        for (var count = effects.Count; count > 0; count--)
        {
            var candidate = head.Length > 0
                ? $"{head} · {string.Join(", ", effects.Take(count))}"
                : string.Join(", ", effects.Take(count));

            if (Wide(candidate, cell.FontFamily, TypeScale.Secondary, false) <= room)
            {
                return candidate;
            }
        }

        return head;
    }

    /// <summary>
    /// Supplies the cell's natural width in the font it is drawn in, which it inherits only once it is in
    /// the tree, and again whenever that font changes.
    /// </summary>
    private static void Natural(
        TextBlock cell, string module, string head, IReadOnlyList<string> effects, bool bold, bool gear, bool gated)
    {
        // Without a supplied width the column does not go narrower than the words.
        if (module == Core.Ships.SlotPlan.LeaveEmptyWords)
        {
            return;
        }

        void Supply() => TableGrid.SetNaturalWidth(cell, NaturalWidth(cell, module, head, effects, bold, gear, gated));

        cell.PropertyChanged += (_, change) =>
        {
            if (change.Property == TextBlock.FontFamilyProperty)
            {
                Supply();
            }
        };

        Supply();
    }

    /// <summary>
    /// The cell's width with every effect showing, whatever <see cref="Trailing"/> has cut it to, rounded up
    /// as layout rounds a desired size.
    /// </summary>
    private static double NaturalWidth(
        TextBlock cell, string module, string head, IReadOnlyList<string> effects, bool bold, bool gear, bool gated)
    {
        var tail = effects.Count == 0
            ? head
            : head.Length > 0 ? $"{head} · {string.Join(", ", effects)}" : string.Join(", ", effects);
        var lead = Wide(module, cell.FontFamily, TypeScale.Body, bold);
        // The gear and the coin follow the module, and are drawn only with one.
        var marks = module.Length == 0
            ? 0
            : (gear ? Wide(" ⚙", cell.FontFamily, TypeScale.Body, false) : 0)
              + (gated ? Wide($" {ShipsMode.Coin}", cell.FontFamily, TypeScale.Body, false) : 0);
        var rest = Wide(
            module.Length > 0 && tail.Length > 0 ? $" · {tail}" : tail,
            cell.FontFamily,
            TypeScale.Secondary,
            false);

        return Math.Ceiling(lead + marks + rest + cell.Margin.Right);
    }

    private static double Wide(string said, FontFamily family, double size, bool bold) =>
        said.Length == 0
            ? 0
            : new FormattedText(
                said,
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                new Typeface(family, FontStyle.Normal, bold ? FontWeight.Bold : FontWeight.Normal),
                size,
                Brushes.Black).Width;

    /// <summary>Scrolls <paramref name="content"/> vertically, with a gutter so the scrollbar sits clear of it.</summary>
    internal static ScrollViewer Scrolling(Control content) => new()
    {
        Content = new Border { Padding = new Thickness(0, 0, 14, 0), Child = content },
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
    };

    /// <summary>A header above a scrolled list; <paramref name="scroll"/> is the scroller around <paramref name="list"/>.</summary>
    internal static Grid HeaderAndList(StackPanel top, Control list, out ScrollViewer scroll) => Stacked(top, scroll = Scrolling(list));

    /// <summary>
    /// A header above a table whose column <paramref name="head"/> is held above the scrolled <paramref name="list"/>.
    /// Given <paramref name="sideways"/>, the head and the list sit in a <see cref="TableScroll"/>, so they scroll sideways
    /// together when the columns do not fit; <paramref name="scroll"/> is still the scroller around <paramref name="list"/>.
    /// </summary>
    internal static Grid HeaderAndList(StackPanel top, Control head, Control list, TableLayout? sideways, out ScrollViewer scroll)
    {
        if (sideways is null)
        {
            top.Children.Add(head);

            return HeaderAndList(top, list, out scroll);
        }

        var heads = new StackPanel { Children = { head } };
        var rows = scroll = Scrolling(list);

        // The head is kept as wide as the rows, which lose the vertical bar's width while it shows.
        rows.ScrollChanged += (_, _) => heads.Margin = new Thickness(0, 0, 14 + rows.Bounds.Width - rows.Viewport.Width, 0);

        var table = new TableScroll(sideways, Stacked(heads, rows))
        {
            Margin = new Thickness(0, top.Children.Count > 0 ? top.Spacing : 0, 0, 0),
        };

        return Stacked(top, table);
    }

    /// <summary><paramref name="top"/> above <paramref name="below"/>, which takes the rest of the height.</summary>
    private static Grid Stacked(StackPanel top, Control below)
    {
        var grid = new Grid { RowDefinitions = new RowDefinitions("Auto,*") };
        top.Margin = new Thickness(0, 0, 14, 0);
        grid.Children.Add(top);
        Grid.SetRow(below, 1);
        grid.Children.Add(below);

        return grid;
    }
}

/// <summary>A page that redraws itself when its mode changes underneath.</summary>
public abstract class LoadoutPage : UserControl
{
    private readonly ILoadoutMode _mode;
    private IDisposable? _sized;
    private bool _settled;

    protected LoadoutPage(ILoadoutMode mode) => _mode = mode;

    protected ILoadoutMode Mode => _mode;

    /// <summary>
    /// Whether the surface drawing this page is the mini one — 512 by 280, six rows
    /// (docs/plans/change-requests.md 38).
    /// </summary>
    protected bool Mini { get; private set; }

    protected abstract void Refresh();

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        _mode.Changed += OnChanged;

        _sized = this.GetSelfAndVisualAncestors()
            .OfType<PanelView>()
            .FirstOrDefault()
            ?.GetObservable(PanelView.ModeProperty)
            .Subscribe(new AnonymousObserver<PanelMode>(OnSurface));

        _settled = true;

        // Being put back by the strip means having missed whatever happened while it was out, so a page
        // catches up rather than trusting what it last drew.
        Refresh();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _mode.Changed -= OnChanged;

        _sized?.Dispose();
        _sized = null;
        _settled = false;
    }

    /// <summary>The surface went mini, or came back.</summary>
    private void OnSurface(PanelMode mode)
    {
        var mini = mode == PanelMode.Mini;

        if (mini == Mini)
        {
            return;
        }

        Mini = mini;

        if (_settled)
        {
            Dispatcher.UIThread.Post(Refresh);
        }
    }

    private void OnChanged() => Dispatcher.UIThread.Post(Refresh);
}

/// <summary>
/// The index (Phase 26, "The fleet, and the fleet you intend"; Phase 27, "The same page, on foot").
/// </summary>
public sealed class IndexPage : LoadoutPage, IPageChrome
{
    private readonly PanelNavigator _nav;
    private readonly PanelPrompts _prompts;
    private readonly Func<string, Task<bool>>? _copy;
    private readonly StackPanel _list = new() { Spacing = ListGap };

    /// <summary>Where the cards go, for a mode that has them.</summary>
    private readonly WrapPanel _cards = new() { ItemSpacing = ListGap, LineSpacing = ListGap };

    /// <summary>The gap between rows and between cards.</summary>
    internal const double ListGap = 2;

    private readonly ScrollViewer _scroller;

    /// <summary>The presses at the top of the page; not drawn on the mini surface.</summary>
    private readonly DockPanel _head = new() { Margin = new Thickness(0, 0, 0, 10) };

    public IndexPage(
        ILoadoutMode mode,
        PanelNavigator nav,
        PanelPrompts prompts,
        Control? settingsStrip = null,
        Action? compare = null,
        Func<string, Task<bool>>? copy = null)
        : base(mode)
    {
        _nav = nav;
        _prompts = prompts;
        _copy = copy;

        BarTool = PageChrome.ToolOf(settingsStrip);

        var intend = LoadoutPages.Press(mode.NewLabel, Intend);

        // The head of the page: what you can add, and how you want to look at what is there.
        var head = _head;

        DockPanel.SetDock(intend, Dock.Left);
        head.Children.Add(intend);

        if (compare is not null)
        {
            var tile = LoadoutPages.Press("Compare", compare);
            tile.Name = "CompareShips";
            tile.Margin = new Thickness(2, 0, 0, 0);
            DockPanel.SetDock(tile, Dock.Left);
            head.Children.Add(tile);
        }

        var root = new DockPanel { Margin = new Thickness(14) };
        var say = LoadoutPages.SayLine(mode.SayAtIndex);

        _scroller = LoadoutPages.Scrolling(_list.WithStripAbove(settingsStrip));

        DockPanel.SetDock(head, Dock.Top);
        root.Children.Add(head);

        DockPanel.SetDock(say, Dock.Bottom);
        root.Children.Add(say);
        root.Children.Add(_scroller);

        // Sized against the scroller rather than against the cards, which would be the panel measuring
        // itself: setting a child's width inside its own SizeChanged is how a layout pass comes back round
        // for another go.
        _scroller.SizeChanged += (_, size) => Lay(size.NewSize.Width);

        Content = root;

        Refresh();
    }

    public Control? BarTool { get; }

    public string? HelpTopic => null;

    /// <summary>How wide a card is, and how tall, for the width the page actually has.</summary>
    private void Lay(double available)
    {
        if (!Mode.Cards || available <= 0)
        {
            return;
        }

        // Below this a card is narrower than the name it carries, and the grid should become one column
        // rather than two unreadable ones.
        const double Smallest = 210;

        var columns = Math.Max(1, (int)Math.Floor((available + ListGap) / (Smallest + ListGap)));

        // A pixel back, because a width that divides the space exactly still wraps once the panel's own
        // rounding goes the wrong way — and a wrap one card early is a column of whitespace down the side of
        // the page.
        var width = Math.Floor((available - (columns - 1) * ListGap) / columns) - 1;

        _cards.ItemWidth = width;

        // What the badge, the name and its notes need, and the drawing adds a 16:9 box of whatever width is left inside
        // the card's padding, and the gap under it.
        const double Text = 128;
        const double Sides = 20;
        const double UnderArt = 6;

        _cards.ItemHeight = Drawings
            ? Text + UnderArt + Math.Floor((width - Sides) * 9 / 16)
            : Text;
    }

    /// <summary>Whether the index is drawing its artwork.</summary>
    private bool Drawings => Mode.Pictures && _drawable;

    /// <summary>Whether any row in the index has artwork behind it.</summary>
    private bool _drawable;

    protected override void Refresh()
    {
        _head.IsVisible = !Mini;
        _list.Children.Clear();

        // A question left over from one d47 asked out loud (Phase 38).
        if (Mode.Notice() is { } notice)
        {
            _list.Children.Add(LoadoutPages.Notice(notice, said =>
            {
                Refresh();
                _list.Children.Insert(0, LoadoutPages.Muted(said));
            }));
        }

        var rows = Mode.Items();

        if (rows.Count == 0)
        {
            _list.Children.Add(LoadoutPages.Muted(Mode.EmptyIndex));
            return;
        }

        if (!Mode.Cards)
        {
            foreach (var row in rows)
            {
                _list.Children.Add(LoadoutPages.Row(
                    row.Text,
                    row.Aside,
                    row.Marked,
                    () => _nav.Drill(LoadoutPages.Crumb(Mode, row)),
                    row.Engineered,
                    system: row.AsideSystem,
                    copy: _copy));
            }

            return;
        }

        _cards.Children.Clear();

        // Asked before the cards are built, because the height they get depends on the answer.
        _drawable = rows.Any(row => ShipArt.For(row.Hull) is not null);

        Control? selected = null;
        string? selectedKey = null;

        foreach (var row in rows)
        {
            // Read off the trail rather than kept as a second piece of state (#110): the last crumb is what
            // the other pane is drawing, and every card builds the crumb it would drill to anyway — so the
            // outline follows the right pane however it got there, pressed here, reached by voice, or arrived
            // at by the back gesture.
            var crumb = LoadoutPages.Crumb(Mode, row);
            var showing = _nav.Trail.Count > 0
                          && string.Equals(_nav.Trail[^1].Key, crumb.Key, StringComparison.Ordinal);

            var card = LoadoutPages.Card(
                row.Text,
                row.Aside,
                row.Marked,
                () => _nav.Drill(crumb),
                row.Standing,
                row.Hull,
                Drawings,
                showing,
                headline: row.Word,
                badgeText: row.Badge,
                system: row.AsideSystem,
                copy: _copy);

            if (showing)
            {
                selected = card;
                selectedKey = crumb.Key;
            }

            _cards.Children.Add(card);
        }

        _list.Children.Add(_cards);

        // The scroller has its width already on a redraw; only the first pass through here is ahead of a
        // layout, and its SizeChanged catches that one.
        Lay(_scroller.Bounds.Width);

        Reveal(selected, selectedKey);
    }

    /// <summary>The card last scrolled into view, so a redraw for the same selection leaves the list where it is.</summary>
    private string? _revealed;

    /// <summary>Scrolls a newly selected card fully into view, once layout has placed it.</summary>
    private void Reveal(Control? card, string? key)
    {
        if (card is null || key is null)
        {
            _revealed = null;
            return;
        }

        if (string.Equals(_revealed, key, StringComparison.Ordinal))
        {
            return;
        }

        _revealed = key;

        // Background runs after the layout pass, which is when the card has a position to scroll to.
        Dispatcher.UIThread.Post(() => card.BringIntoView(), DispatcherPriority.Background);
    }

    private void Intend() => Mode.New(_prompts, Refresh);
}

/// <summary>One item's slots (Phase 26, "What is fitted and what you want").</summary>
public sealed class ItemPage : LoadoutPage
{
    private readonly PanelNavigator _nav;
    private readonly PanelPrompts? _prompts;
    private readonly string _item;
    private readonly Func<string, Task<bool>>? _copy;
    private readonly ArrangedTable<LoadoutPages.SlotLine> _slots;
    private readonly D47.App.Voice.WaitSound? _waitSound;
    private readonly MaxReportAge _toBuyAge = new(OutfittingPlotter.FirstPlotReportAgeHours);
    private readonly WaitingState _plotWaiting = new(WaitForm.Line, "Working it out…") { IsVisible = false };
    private Button? _drop;

    /// <summary>
    /// Holds the presses under the heading, wrapped onto further lines where the page is too narrow; empty on
    /// the mini surface.
    /// </summary>
    private readonly Border _actions = new() { Margin = new Thickness(0, 0, 0, 10) };

    private string[] _offered = [];
    private readonly StackPanel _list = new() { Spacing = IndexPage.ListGap };

    /// <summary>To buy, the Plan section and the slot table; full width under the side column when there is one.</summary>
    private readonly StackPanel _below = new() { Spacing = IndexPage.ListGap, Margin = new Thickness(0, IndexPage.ListGap, 0, 0) };

    private StackPanel? _slotRows;

    private IEnumerable<Control> Rows => _list.Children.Concat(_below.Children).Concat(_slotRows?.Children ?? []);

    /// <summary>Holds the talk section outside <see cref="_list"/>, so a redraw keeps its field and its focus.</summary>
    private readonly Border _talkSlot = new();

    private BuildTalkSection? _talk;

    /// <summary>The widest the Wide hull picture is on the desktop window.</summary>
    internal const double BuildWidth = 900;

    /// <summary>The side column beside the build column, and the gap between them.</summary>
    internal const double SideWidth = 400;

    internal const double SideGap = 32;

    /// <summary>The narrowest scroller that gets a side column.</summary>
    internal const double SideNeeds = 1000;

    private readonly Grid _page = new();
    private readonly StackPanel _build;
    private readonly ScrollViewer _scroller;
    private Control? _side;
    private double _scrollWidth;
    private bool _twoColumns;

    /// <summary>What the page is about: the screen title.</summary>
    private readonly TextBlock _title = TitleText.Style(
        new TextBlock { TextWrapping = TextWrapping.Wrap },
        TypeScale.Heading,
        TitleRank.Screen);

    private readonly Control _heading;

    private readonly TextBlock _summary = new()
    {
        FontSize = TypeScale.Secondary,
        TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(0, 0, 0, 10),
    };

    public ItemPage(
        ILoadoutMode mode,
        PanelNavigator nav,
        string item,
        PanelPrompts? prompts,
        Func<string, Task<bool>>? copy = null,
        ColumnWidthMemory? columnWidths = null,
        D47.App.Voice.WaitSound? waitSound = null,
        ColumnArrangementMemory? columnArrangements = null)
        : base(mode)
    {
        _waitSound = waitSound;
        _nav = nav;
        _item = item;
        _prompts = prompts;
        _copy = copy;
        _slots = LoadoutPages.NewSlotTable(columnWidths, columnArrangements);
        _slots.Changed += Refresh;

        ThemeInk.Bind(_summary, TextBlock.ForegroundProperty, ThemeManager.GreyKey);

        _heading = TitleText.Block(_title);
        _heading.Margin = new Thickness(0, 0, 0, 10);

        var root = new DockPanel { Margin = new Thickness(14) };
        var say = LoadoutPages.SayLine(mode.SayAtItem);

        DockPanel.SetDock(_heading, Dock.Top);
        DockPanel.SetDock(_summary, Dock.Top);
        DockPanel.SetDock(_actions, Dock.Top);
        DockPanel.SetDock(say, Dock.Bottom);

        root.Children.Add(_heading);
        root.Children.Add(_summary);
        root.Children.Add(_actions);
        root.Children.Add(say);

        _build = new StackPanel { Children = { _talkSlot, _list } };
        _scroller = LoadoutPages.Scrolling(_page);
        root.Children.Add(_scroller);

        // Decided from the scroller's width rather than the content's, so the layout does not feed itself.
        _scroller.SizeChanged += (_, size) =>
        {
            _scrollWidth = size.NewSize.Width;

            if (_twoColumns != SideFits())
            {
                Dispatcher.UIThread.Post(Refresh);
            }
        };

        // The page, with a layer above it for the thing being carried.
        _overlay = new Canvas { IsHitTestVisible = false };

        Content = new Avalonia.Controls.Panel { Children = { root, _overlay, _menu } };

        // Bubbles from the page's scroller and from the slot table's sideways one.
        AddHandler(ScrollViewer.ScrollChangedEvent, (_, args) =>
        {
            if (args.OffsetDelta != default)
            {
                _menu.Close();
            }
        });
        AddHandler(PointerWheelChangedEvent, (_, _) => _menu.Close(), RoutingStrategies.Tunnel, handledEventsToo: true);
        SizeChanged += (_, _) => _menu.Close();

        Refresh();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        HullPicture.SizeChosen += OnSizeChosen;
        ShipArtStore.Arrived += ArtArrived;
        _slots.Reopen();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);

        HullPicture.SizeChosen -= OnSizeChosen;
        ShipArtStore.Arrived -= ArtArrived;
        _menu.Close();
    }

    private void OnSizeChosen() => Dispatcher.UIThread.Post(() =>
    {
        if (_twoColumns != SideFits())
        {
            Refresh();
        }
    });

    private void ArtArrived(string symbol) => Dispatcher.UIThread.Post(() =>
    {
        if (string.Equals(symbol, ShipArt.Symbol(Mode.HullOf(_item)), StringComparison.Ordinal)
            && _twoColumns != SideFits())
        {
            Refresh();
        }
    });

    /// <summary>The headset panel and the mini panel keep their layout.</summary>
    private bool Capped => !Mini && this.FindAncestorOfType<PanelView>()?.Classes.Contains("headset") != true;

    /// <summary>Whether this page has a picture to draw in a side column, on a scroller wide enough for one.</summary>
    private bool SideFits() =>
        Capped
        && _scrollWidth >= SideNeeds
        && HullPicture.Size == HullPictureSize.Beside
        && Mode.Pictures
        && Mode.HullOf(_item) is { Length: > 0 } hull
        && HullPicture.Drawable(hull);

    /// <summary>The build column takes the scroller's width, less the side column and its gap when there is one.</summary>
    private void Arrange()
    {
        _page.Children.Clear();
        _page.ColumnDefinitions.Clear();
        _page.RowDefinitions.Clear();

        _page.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        _page.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        _page.RowDefinitions.Add(new RowDefinition(GridLength.Auto));

        _page.Children.Add(_build);

        Grid.SetRow(_below, 1);
        Grid.SetColumn(_below, 0);
        Grid.SetColumnSpan(_below, _side is null ? 1 : 3);

        if (_side is { } side)
        {
            _page.ColumnDefinitions.Add(new ColumnDefinition(SideGap, GridUnitType.Pixel));
            _page.ColumnDefinitions.Add(new ColumnDefinition(SideWidth, GridUnitType.Pixel));

            side.VerticalAlignment = VerticalAlignment.Top;
            Grid.SetColumn(side, 2);
            _page.Children.Add(side);
        }

        _below.IsVisible = _below.Children.Count > 0;
        _page.Children.Add(_below);
    }

    /// <summary>
    /// Puts a sentence on the line under the heading, or takes the line away when there is none.
    /// </summary>
    private void Said(string? sentence)
    {
        _summary.Text = sentence ?? string.Empty;
        _summary.IsVisible = sentence is { Length: > 0 };
    }

    /// <summary>Drops the plan, having asked (remediation.md 11, item 7).</summary>
    private void Drop()
    {
        if (_prompts is null)
        {
            Dropped();
            return;
        }

        PanelPrompts.Confirm(
            _prompts,
            "loadout.drop",
            "Drop",
            _drop?.Content as string ?? "Drop this",
            Mode.Title(_item) is { } what
                ? $"{what}. There is no way back from this one."
                : "There is no way back from this one.",
            new ChoiceOption("keep", "Keep it"),
            new ChoiceOption("drop", "Drop it"),
            Dropped);
    }

    /// <summary>Reads the clipboard, asks before replacing a plan, and reports on the summary line.</summary>
    private async void ImportFromClipboard()
    {
        var offer = await Mode.ReadImport(_item);

        if (offer.Refusal is { } refusal)
        {
            Said(refusal);
            return;
        }

        if (offer.Question is not { } question || _prompts is null)
        {
            Imported(offer);
            return;
        }

        PanelPrompts.Confirm(
            _prompts,
            "loadout.import",
            "Import",
            "Import from clipboard",
            question,
            new ChoiceOption("keep", "Keep this plan"),
            new ChoiceOption("replace", "Replace it"),
            () => Imported(offer));
    }

    private async void ExportToClipboard() => Said(await Mode.Export(_item));

    /// <summary>Runs a standard plan and reports on the summary line, after the refresh the plan's change posts.</summary>
    private void PlanStandard(Func<string, string> plan)
    {
        var said = plan(_item);

        Dispatcher.UIThread.Post(() => Said(said));
    }

    private void Imported(LoadoutImportOffer offer)
    {
        var said = Mode.Import(_item, offer);

        Refresh();

        Said(said);
    }

    /// <summary>Drops it and reports on the summary line, after the refresh the plan's change posts.</summary>
    private void Dropped()
    {
        var said = Mode.Drop(_item);

        Dispatcher.UIThread.Post(() => Said(said));
    }

    protected override void Refresh()
    {
        _side = null;
        _twoColumns = false;

        Offer();
        Draw();
        Arrange();
        FollowMenu();
    }

    /// <summary>Redraws the presses only when their labels change, so a refresh leaves a press being pressed alone.</summary>
    private void Offer()
    {
        var standard = Mode.StandardLabel(_item);
        var engineering = Mode.StandardEngineeringLabel(_item);
        var import = Mode.ImportLabel(_item);
        var export = Mode.ExportLabel(_item);
        var clearMet = Mode.ClearMetLabel(_item);

        // Only where there is something to drop or clear.
        var drop = Mode.DropLabel(_item);

        string[] offered =
        [
            Mini ? "mini" : "", Mode.PromoteLabel, standard ?? "", engineering ?? "", import ?? "", export ?? "",
            clearMet ?? "", drop ?? "",
        ];

        if (offered.SequenceEqual(_offered, StringComparer.Ordinal))
        {
            return;
        }

        _offered = offered;

        _drop = null;

        if (Mini)
        {
            _actions.Child = null;
            return;
        }

        var presses = new WrapPanel { ItemSpacing = Gaps.Tile, LineSpacing = Gaps.Tile };

        presses.Children.Add(LoadoutPages.Press(Mode.PromoteLabel, () => Said(Mode.Promote(_item))));

        if (standard is { Length: > 0 })
        {
            presses.Children.Add(LoadoutPages.Press(standard, () => PlanStandard(Mode.Standard)));
        }

        if (engineering is { Length: > 0 })
        {
            presses.Children.Add(LoadoutPages.Press(engineering, () => PlanStandard(Mode.StandardEngineering)));
        }

        if (import is { Length: > 0 })
        {
            presses.Children.Add(LoadoutPages.Press(import, ImportFromClipboard));
        }

        if (export is { Length: > 0 })
        {
            presses.Children.Add(LoadoutPages.Press(export, ExportToClipboard));
        }

        if (clearMet is { Length: > 0 })
        {
            presses.Children.Add(LoadoutPages.Press(clearMet, ClearCompleted));
        }

        _drop = drop is { Length: > 0 } ? LoadoutPages.Press(drop, Drop) : null;

        if (_drop is not null)
        {
            presses.Children.Add(_drop);
        }

        _actions.Child = presses;
    }

    /// <summary>Clears every met slot's plan and reports on the summary line, after the refresh the change posts.</summary>
    private void ClearCompleted()
    {
        var said = Mode.ClearMet(_item);

        Dispatcher.UIThread.Post(() => Said(said));
    }

    private void Draw()
    {
        _list.Children.Clear();
        _below.Children.Clear();
        _slotRows = null;

        var title = Mode.Title(_item);
        var summary = Mode.Summary(_item);

        // Gone is neither: a mode with no heading says everything in the summary, and one with a heading says
        // nothing in the summary for an owned ship.
        if (title is null && summary is null)
        {
            _talkSlot.Child = null;
            _heading.IsVisible = false;
            _summary.IsVisible = false;
            _list.Children.Add(LoadoutPages.Muted("That build is not there any more."));
            return;
        }

        TitleText.Show(_title, title ?? string.Empty);
        _heading.IsVisible = title is { Length: > 0 };

        Said(summary);

        Talk();

        // The same question the index carries, here too (Phase 38): a Commander who has drilled into the ship
        // it is about is the likeliest one to answer it, and they would otherwise have to go back a level to
        // find out it had been asked.
        if (Mode.Notice() is { } notice)
        {
            _list.Children.Add(LoadoutPages.Notice(notice, said =>
            {
                Refresh();
                Said(said);
            }));
        }

        var rows = Mode.Slots(_item);

        if (rows.Count == 0)
        {
            _list.Children.Add(LoadoutPages.Muted(Mode.EmptySlots));
            return;
        }

        // **Mini gets neither of the two blocks below.** They are read once when the page opens and then
        // scrolled past, which is a fair trade on a window and not on six rows: a mini surface that spends
        // all six saying what a Python is has not answered the question it was switched to
        // (docs/plans/change-requests.md 38).
        var roomy = !Mini || rows.All(row => row.Parts is null);

        // What the ship is, before what is in it (remediation.md 13, item 2).
        var facts = new StackPanel { Spacing = 6 };

        _twoColumns = roomy && SideFits();

        IReadOnlyList<LoadoutLine> build = [];
        IReadOnlyList<LoadoutLine> ship = [];

        if (roomy)
        {
            if (_twoColumns)
            {
                (build, ship) = Mode.DetailsApart(_item);
            }
            else
            {
                build = Mode.Details(_item);
            }
        }

        // Stepped rather than Line, for the copy glyph a whereabouts line carries: the system a ship is parked in
        // goes on the clipboard from here, to be pasted into the Galaxy Map.
        facts.Children.AddRange(LoadoutPages.Figures(build, _copy));

        // Power and jump range, at the head of the slot list and under the hull's own figures (Phase 38).
        if (roomy && Mode.Power(_item) is { } power)
        {
            facts.Children.Add(PowerView.Block(power, () => _nav.Drill(LoadoutPages.Power(_item))));
        }

        foreach (var gauge in roomy ? Mode.Gauges(_item) : [])
        {
            facts.Children.Add(LoadoutPages.Gauge(gauge));
        }

        if (_twoColumns && Mode.HullOf(_item) is { } sideHull)
        {
            var figures = new StackPanel { Spacing = 6 };
            figures.Children.AddRange(LoadoutPages.Figures(ship, _copy, maxColumns: 2));
            _side = HullPicture.Side(sideHull, figures);
            _list.Children.Add(facts);
        }
        else
        {
            _list.Children.Add(roomy && Mode.Pictures && Mode.HullOf(_item) is { Length: > 0 } hull
                ? HullPicture.For(hull, facts)
                : facts);
        }

        if (roomy && Mode.ToBuy(_item) is { } toBuy)
        {
            _below.Children.Add(ToBuyBlock(toBuy));
        }

        if (roomy && Mode.Plan(_item) is { } plan)
        {
            _below.Children.Add(PlanSection.Build(plan));
        }

        // **Mini shows only the rows that disagree** (the Commander's ruling, 2026-08-25).
        var slots = Mini && rows.Any(row => row.Parts is not null)
            ? [.. rows.Where(row => row.Parts is null || row.Marked)]
            : rows;

        if (slots.Count == 0)
        {
            _below.Children.Add(LoadoutPages.Muted("Nothing outstanding on this ship."));
            return;
        }

        // The header, once, above the first slot row — and only where there are slot rows to head
        // (docs/plans/change-requests.md 38).
        _slots.Refresh();

        var table = _slotRows = new StackPanel { Spacing = IndexPage.ListGap };

        IReadOnlyList<LoadoutPages.SlotLine> lines = [.. slots.Where(row => row.Parts is not null).Select(row => new LoadoutPages.SlotLine(row, false))];
        var hidden = new HashSet<LoadoutRow>(ReferenceEqualityComparer.Instance);

        if (lines.Count > 0)
        {
            _below.Children.Add(LedgerTables.Arranger(_slots, lines, _prompts));
            table.Children.Add(LoadoutPages.SlotHeader(_slots));
            hidden.UnionWith(lines.Except(_slots.Filter(lines)).Select(line => line.Row));

            if (ColumnFilter.Empty(_slots, lines) is { } empty)
            {
                table.Children.Add(empty);
            }
        }

        _below.Children.Add(LedgerTables.Sideways(_slots, table));

        if (ColumnFilter.HidesRows(_slots))
        {
            return;
        }

        slots = [.. slots.Where(row => !hidden.Contains(row))];

        // A heading wherever the group changes, so a ship's slots read as the four blocks of the outfitting
        // screen rather than as thirty-odd names in journal order (remediation.md 12, item 1).
        var group = (string?)null;

        foreach (var row in SortedWithinGroups(slots))
        {
            if (row.Group is { Length: > 0 } heading && heading != group)
            {
                group = heading;
                table.Children.Add(ListRow.Head(heading));
            }

            // Read off the trail rather than kept as a second piece of state (#110): the last crumb is what
            // the right pane is drawing, and the row builds the same crumb it would drill to anyway — so the
            // outline follows that pane however it got there, pressed here, reached by voice, or arrived at
            // by the back gesture.
            var crumb = LoadoutPages.SlotCrumb(Mode, row);
            var showing = _nav.Trail.Count > 0
                          && string.Equals(_nav.Trail[^1].Key, crumb.Key, StringComparison.Ordinal);

            // A slot row draws as the loadout; anything else is still a line with a note.
            var control = row.Parts is not null
                ? LoadoutPages.SlotRow(row, () => _nav.Drill(crumb), _slots, showing)
                : LoadoutPages.Row(
                    row.Text,
                    row.Aside,
                    row.Marked,
                    () => _nav.Drill(crumb),
                    row.Engineered,
                    showing,
                    system: row.AsideSystem,
                    copy: _copy);

            Draggable(control, row);
            PlansOnDoubleClick(control, row, crumb);
            OpensMenu(control, row, crumb);

            table.Children.Add(control);
        }
    }

    /// <summary>The rows with each run of one group sorted by the slot table's sort; the groups keep their order.</summary>
    private IReadOnlyList<LoadoutRow> SortedWithinGroups(IReadOnlyList<LoadoutRow> rows)
    {
        if (_slots.SortedBy is null)
        {
            return rows;
        }

        var sorted = new List<LoadoutRow>(rows.Count);

        for (var start = 0; start < rows.Count;)
        {
            var end = start;

            while (end < rows.Count && rows[end].Group == rows[start].Group)
            {
                end++;
            }

            var lines = rows.Skip(start).Take(end - start).Select(row => new LoadoutPages.SlotLine(row, false)).ToList();
            sorted.AddRange(_slots.Sort(lines).Select(line => line.Row));
            start = end;
        }

        return sorted;
    }

    private CancellationTokenSource? _plotting;
    private string? _plotSaid;
    private bool _plotFailed;
    private NavCrumb? _plotOpen;

    /// <summary>The To buy block: the items, and a button that plots a route to buy them (#1827).</summary>
    private StackPanel ToBuyBlock(LoadoutToBuy toBuy)
    {
        var plotting = _plotting is not null;
        var planRoot = _nav.Roots(PanelTab.Astrometrics).Any(root => root.Key == RoutingPages.PlanRoot);

        var subhead = LoadoutPages.Muted(toBuy.Subhead.ToUpperInvariant());
        subhead.FontSize = TypeScale.Meta;

        var summary = new TextBlock { Text = toBuy.Summary, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        ThemeInk.Bind(summary, TextBlock.ForegroundProperty, ThemeManager.WhiteKey);

        var plot = new Button
        {
            Name = "PlotToBuy",
            Content = "Plot a route to buy them",
            IsEnabled = !plotting && planRoot,
            MinHeight = TypeScale.MinimumTarget,
        };

        plot.Click += async (_, _) => await PlotToBuy(toBuy);

        var cancel = new Button { Name = "CancelToBuy", Content = "Cancel", IsVisible = plotting, MinHeight = TypeScale.MinimumTarget };
        cancel.Click += (_, _) => _plotting?.Cancel();

        _toBuyAge.Picker.IsEnabled = !plotting;
        (_toBuyAge.Picker.Parent as Avalonia.Controls.Panel)?.Children.Clear();

        var row = new Grid { ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Auto)], ColumnSpacing = Gaps.Tile };
        var age = _toBuyAge.Field("Max report age");
        age.VerticalAlignment = VerticalAlignment.Bottom;
        Grid.SetColumn(age, 1);
        Grid.SetColumn(plot, 2);
        Grid.SetColumn(cancel, 3);
        plot.VerticalAlignment = VerticalAlignment.Bottom;
        row.Children.Add(summary);

        if (toBuy.Plot is not null)
        {
            row.Children.Add(age);
            row.Children.Add(plot);
            row.Children.Add(cancel);
        }

        var block = new StackPanel { Spacing = 6, Margin = new Thickness(0, 0, 0, 10) };
        block.Children.Add(ListRow.Head("To buy"));
        block.Children.Add(subhead);
        block.Children.Add(row);

        if (toBuy.Plot is not null)
        {
            block.Children.Add(LoadoutPages.Muted(toBuy.Hint));
        }

        foreach (var control in ToBuyCost(toBuy))
        {
            block.Children.Add(control);
        }

        if (toBuy.CannotSearchFor is { Count: > 0 } unsearchable)
        {
            block.Children.Add(new Notice(NoticeLevel.Warning, inline: true)
            {
                Name = "ToBuyCannotSearch",
                Label = "NOT SEARCHED FOR",
                Text = $"D47 cannot search for {Listed(unsearchable)}."
                       + (toBuy.Plot is null ? string.Empty : $" The route leaves {(unsearchable.Count == 1 ? "it" : "them")} out."),
            });
        }

        if (toBuy.Free is { Count: > 0 } free)
        {
            var one = free.Count == 1;

            block.Children.Add(new Notice(NoticeLevel.Warning, inline: true)
            {
                Name = "ToBuyFree",
                Label = one ? "FREE MODULE" : "FREE MODULES",
                Text = $"The route finds stations selling the standard {(one ? "module" : "modules")}. "
                       + $"{Listed(free)} may not be in stock there.",
            });
        }

        if (!toBuy.StorageChecked)
        {
            block.Children.Add(new Notice(NoticeLevel.Warning, inline: true)
            {
                Label = "STORAGE NOT CHECKED",
                Text = "Stored modules are not counted yet. Open module storage at any station and D47 "
                       + "will take what you have stored off this list.",
            });
        }

        if (plotting)
        {
            (_plotWaiting.Parent as Avalonia.Controls.Panel)?.Children.Remove(_plotWaiting);
            block.Children.Add(_plotWaiting);
        }
        else if (_plotSaid is { Length: > 0 } said)
        {
            var line = LoadoutPages.Muted(said);
            line.TextWrapping = TextWrapping.Wrap;
            line.VerticalAlignment = VerticalAlignment.Center;

            if (_plotFailed)
            {
                ThemeInk.Bind(line, TextBlock.ForegroundProperty, ThemeManager.RedKey);
            }

            if (_plotOpen is { } open)
            {
                var openRoute = new Button { Name = "OpenToBuyRoute", Content = "Open the route", MinHeight = TypeScale.MinimumTarget };
                openRoute.Click += (_, _) => OpenPlan(open);

                var saidRow = new Grid { ColumnDefinitions = [new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto)], ColumnSpacing = Gaps.Tile };
                Grid.SetColumn(openRoute, 1);
                saidRow.Children.Add(line);
                saidRow.Children.Add(openRoute);
                block.Children.Add(saidRow);
            }
            else
            {
                block.Children.Add(line);
            }
        }

        return block;
    }

    /// <summary>"A", "A and B" or "A, B and C".</summary>
    private static string Listed(IReadOnlyList<string> names) =>
        names.Count <= 1 ? string.Concat(names) : $"{string.Join(", ", names.Take(names.Count - 1))} and {names[^1]}";

    /// <summary>The cost tiles, the list-price line and the not-priced notice for a To buy block.</summary>
    private static List<Control> ToBuyCost(LoadoutToBuy toBuy)
    {
        var controls = new List<Control>();
        var price = toBuy.Price;

        if (price.Priced > 0)
        {
            var tiles = new List<Control>
            {
                StatTile.Build(
                    price.AllPriced ? "Costs at most" : $"{price.Priced} of {price.Priced + price.Unpriced.Count} items cost at most",
                    D47.Core.Ships.ShipPurchasePrice.Credits(price.Total) + " CR",
                    StatInk.Number),
            };

            if (toBuy.Balance is { } balance)
            {
                tiles.Add(StatTile.Build("Your balance", D47.Core.Ships.ShipPurchasePrice.Credits(balance) + " CR", StatInk.Number));

                if (price.AllPriced)
                {
                    var covered = balance >= price.Total;

                    tiles.Add(StatTile.Build(
                        covered ? "Left after buying" : "Short by",
                        D47.Core.Ships.ShipPurchasePrice.Credits(Math.Abs(balance - price.Total)) + " CR",
                        covered ? StatInk.Number : StatInk.Shortfall));
                }
            }

            var grid = StatTile.Grid(tiles, maxColumns: 3);
            grid.Name = "ToBuyCost";
            controls.Add(grid);
            controls.Add(LoadoutPages.Muted("At list price, before selling the modules they replace."));
        }

        if (!price.AllPriced)
        {
            var count = price.Unpriced.Count;
            var names = price.Unpriced.Distinct(StringComparer.Ordinal).Except(price.ArxOnly, StringComparer.Ordinal).ToList();
            var shown = names.Take(3).ToList();
            var rest = names.Count - shown.Count;

            var listed = rest > 0
                ? $"{string.Join(", ", shown)} and {rest} more"
                : Listed(shown);

            var why = price.ArxOnly
                .Select(hull => $"{hull} is ARX early access only until you own one.")
                .ToList();

            if (names.Count > 0)
            {
                why.Insert(0, $"D47 has no price for {listed}.");
            }

            var outcome = price.Priced == 0
                ? "This list has no figure."
                : $"{(count == 1 ? "It is" : "They are")} not in the figure.";

            controls.Add(new Notice(NoticeLevel.Warning, inline: true)
            {
                Name = "ToBuyNotPriced",
                Label = price.Priced == 0 ? "NOT PRICED" : count == 1 ? "1 ITEM NOT PRICED" : $"{count} ITEMS NOT PRICED",
                Text = price.Priced == 0 && price.ArxOnly.Count == 0
                    ? $"D47 has no price for {listed}, so this list has no figure."
                    : $"{string.Join(" ", why)} {outcome}",
            });
        }

        return controls;
    }

    /// <summary>Plots, then opens the stored plan on Astrometrics › Plan when the plot stored a new one.</summary>
    private async Task PlotToBuy(LoadoutToBuy toBuy)
    {
        if (_plotting is not null || toBuy.Plot is not { } plot)
        {
            return;
        }

        _plotting = new CancellationTokenSource(TimeSpan.FromSeconds(100));
        _plotSaid = null;
        _plotFailed = false;
        _plotOpen = null;
        Refresh();

        LoadoutToBuyOutcome? outcome = null;

        try
        {
            var token = _plotting.Token;

            await Waiting.While(_plotWaiting, _waitSound, async () => outcome = await plot(_toBuyAge.Value, token).ConfigureAwait(true))
                .ConfigureAwait(true);

            _plotSaid = outcome!.Said;
            _plotFailed = outcome.IsError;
            _plotOpen = outcome.Open;
        }
        catch (OperationCanceledException)
        {
            _plotSaid = "Stopped.";
        }
        finally
        {
            _plotting.Dispose();
            _plotting = null;
        }

        Refresh();

        if (outcome?.Open is { } crumb)
        {
            OpenPlan(crumb);
        }
    }

    private void OpenPlan(NavCrumb crumb)
    {
        _nav.Select(PanelTab.Astrometrics);
        _nav.SelectRoot(PanelTab.Astrometrics, RoutingPages.PlanRoot);

        if (_nav.TrailOf(PanelTab.Astrometrics) is not [.., { } last] || last.Key != crumb.Key)
        {
            _nav.Drill(PanelTab.Astrometrics, crumb);
        }
    }

    /// <summary>Shows the talk section on a full surface, keeping the one already drawn.</summary>
    private void Talk()
    {
        if (Mini || Mode.Talk(_item) is not { } view)
        {
            _talkSlot.Child = null;
            return;
        }

        if (_talk is null)
        {
            _talk = new BuildTalkSection(view);
            _talkSlot.Child = _talk;
            return;
        }

        // The plan under a proposal may have moved.
        _talkSlot.Child ??= _talk;
        _talk.Draw();
    }

    /// <summary>
    /// A double-click on a row opens the slot and asks for its plan. Counted from the presses rather than
    /// <c>DoubleTapped</c>: the first click rebuilds the rows, so the second press lands on a new control.
    /// </summary>
    private void PlansOnDoubleClick(Control control, LoadoutRow row, NavCrumb crumb)
    {
        if (_prompts is null)
        {
            return;
        }

        var slot = LoadoutPages.SplitSlot(row.Key).Slot;

        control.AddHandler(
            InputElement.PointerPressedEvent,
            (_, args) =>
            {
                if (!args.GetCurrentPoint(control).Properties.IsLeftButtonPressed)
                {
                    return;
                }

                if (args.ClickCount == 1)
                {
                    _pressedSlot = slot;
                    return;
                }

                if (args.ClickCount != 2
                    || args.KeyModifiers.HasFlag(KeyModifiers.Control)
                    || _pressedSlot != slot)
                {
                    return;
                }

                _pressedSlot = null;
                _nav.Drill(crumb);
                Mode.Ask(_item, slot, _prompts, Refresh);
            },
            RoutingStrategies.Tunnel,
            handledEventsToo: true);
    }

    private string? _pressedSlot;

    /// <summary>A right-click on a row, in the window, opens the slot's menu at the pointer.</summary>
    private void OpensMenu(Control control, LoadoutRow row, NavCrumb crumb)
    {
        if (_prompts is null)
        {
            return;
        }

        var slot = LoadoutPages.SplitSlot(row.Key).Slot;

        control.ContextRequested += (_, args) =>
        {
            if (!Capped || _dragging is not null)
            {
                return;
            }

            // A request from the keyboard has no position. A press released off its own row opens nothing.
            if (!args.TryGetPosition(this, out var at))
            {
                at = control.TranslatePoint(new Point(0, control.Bounds.Height), this) ?? default;
            }
            else if (SlotUnder(at) != slot)
            {
                return;
            }

            args.Handled = true;
            _menuSlot = (slot, row.Word, crumb, at);
            OpenMenu();
        };
    }

    private void OpenMenu()
    {
        var (slot, word, crumb, at) = _menuSlot;
        var planned = Mode.HasPlan(_item, slot);
        var engineered = Mode.HasEngineering(_item, slot);

        List<PointerMenuRow> rows =
        [
            new(planned ? LoadoutPages.ChangePlan : LoadoutPages.PlanSlot, () =>
            {
                _nav.Drill(crumb);
                Mode.Ask(_item, slot, _prompts!, Refresh);
            }),
        ];

        if (engineered is { } has)
        {
            rows.Add(new(
                LoadoutPages.RemoveEngineering,
                () =>
                {
                    Mode.ClearEngineering(_item, slot);
                    Refresh();
                },
                has ? null : LoadoutPages.NoEngineeringReason,
                Destructive: true));
        }

        var whyNotEmpty = Mode.WhyNotEmpty(_item, slot);

        if (Mode.PlansEmpty)
        {
            rows.Add(new(
                LoadoutPages.RemoveModule,
                () =>
                {
                    Mode.LeaveEmpty(_item, slot);
                    Refresh();
                },
                whyNotEmpty,
                Destructive: true));
        }

        rows.Add(new(
            LoadoutPages.ClearPlan,
            () =>
            {
                Mode.Clear(_item, slot);
                Refresh();
            },
            planned ? null : LoadoutPages.NoPlanReason,
            Destructive: true));

        _menuState = (planned, engineered, whyNotEmpty);
        _menu.Open(at, Bounds.Size, PointerMenu.Head(PointerMenu.HeadName(word, ThemeManager.AKey, MenuWidth - 26)), rows);
    }

    /// <summary>Redraws an open menu whose slot's plan changed underneath, and closes it where the page no longer has one.</summary>
    private void FollowMenu()
    {
        if (!_menu.IsVisible)
        {
            return;
        }

        if (!Capped || Mode.Slots(_item).All(row => LoadoutPages.SplitSlot(row.Key).Slot != _menuSlot.Slot))
        {
            _menu.Close();
        }
        else if (_menuState != (Mode.HasPlan(_item, _menuSlot.Slot), Mode.HasEngineering(_item, _menuSlot.Slot), Mode.WhyNotEmpty(_item, _menuSlot.Slot)))
        {
            OpenMenu();
        }
    }

    internal const string MenuName = "Slot";

    /// <summary>Wide enough for the longest row label.</summary>
    internal const double MenuWidth = 300;

    private readonly PointerMenu _menu = new(MenuName, MenuWidth, MenuWidth, watchesWindow: true);
    private (string Slot, string Word, NavCrumb Crumb, Point At) _menuSlot;
    private (bool Planned, bool? Engineered, string? WhyNotEmpty) _menuState;

    /// <summary>
    /// Ctrl and the left button held, dragged from one slot row to another, copies the plan
    /// (remediation.md 15, item 1).
    /// </summary>
    private void Draggable(Control control, LoadoutRow row)
    {
        var slot = LoadoutPages.SplitSlot(row.Key).Slot;

        // What this row is, for the geometry that finds the row under the pointer.
        control.Tag = slot;

        control.AddHandler(
            InputElement.PointerPressedEvent,
            (_, args) =>
            {
                var point = args.GetCurrentPoint(control);

                if (!point.Properties.IsLeftButtonPressed
                    || !args.KeyModifiers.HasFlag(KeyModifiers.Control))
                {
                    return;
                }

                _dragging = slot;
                _over = slot;
                args.Handled = true;

                Carry(row, args.GetPosition(this));
            },
            RoutingStrategies.Tunnel);

        // **The pointer is captured by the row the press landed on**, so every move and the release itself
        // arrive here rather than at the row under the cursor.
        control.AddHandler(
            InputElement.PointerMovedEvent,
            (_, args) =>
            {
                if (_dragging is not { } from)
                {
                    return;
                }

                var at = args.GetPosition(this);

                Carry(row, at);
                _over = SlotUnder(at) ?? from;

                Highlight(from);
            },
            RoutingStrategies.Tunnel);

        control.AddHandler(
            InputElement.PointerReleasedEvent,
            (_, args) =>
            {
                if (_dragging is not { } from)
                {
                    return;
                }

                // try/finally, so the cursor and the ghost come back whatever happens in between.
                try
                {
                    args.Handled = true;

                    var target = SlotUnder(args.GetPosition(this)) ?? _over ?? from;

                    if (target == from)
                    {
                        Said($"{row.Word} is where that plan already is, so nothing was copied.");
                        return;
                    }

                    // **Explained rather than refused in silence** (remediation.md 17, item 8).
                    var said = Mode.Copy(_item, from, target);

                    // Before Said, because Refresh writes the build's own summary into this block.
                    Refresh();

                    Said(said);
                }
                finally
                {
                    Release();
                }
            },
            RoutingStrategies.Tunnel);
    }

    /// <summary>
    /// The ghost of the plan being carried, put beside the pointer — and the copy cursor, so the
    /// gesture says what it is while it is happening (asked for 2026-08-20).
    /// </summary>
    private void Carry(LoadoutRow row, Point at)
    {
        if (_ghost is null)
        {
            _ghost = new Border
            {
                Padding = new Thickness(8, 4),
                Opacity = 0.85,
                IsHitTestVisible = false,
                Child = new TextBlock { FontSize = TypeScale.Secondary },
            };

            ThemeInk.Bind(_ghost, Border.BackgroundProperty, ThemeManager.AKey);
            ThemeInk.Bind(_ghost.Child, TextBlock.ForegroundProperty, ThemeManager.KnockKey);

            _overlay.Children.Add(_ghost);
        }

        if (_ghost.Child is TextBlock said)
        {
            // What is being carried rather than where it came from: the aside is the plan, and the plan is
            // the thing being copied.
            said.Text = row.Aside is { Length: > 0 } plan ? plan : row.Word;
        }

        _ghost.IsVisible = true;

        // Beside the pointer rather than under it, so the ghost never hides the row it is about to land on.
        Canvas.SetLeft(_ghost, at.X + 14);
        Canvas.SetTop(_ghost, at.Y + 12);

        Cursor = _copying ??= new Cursor(StandardCursorType.DragCopy);
    }

    /// <summary>Everything <see cref="Carry"/> turned on, turned off.</summary>
    private void Release()
    {
        _dragging = null;
        _over = null;

        if (_ghost is not null)
        {
            _ghost.IsVisible = false;
        }

        Cursor = Cursor.Default;

        foreach (var child in Rows)
        {
            child.Opacity = 1;
        }
    }

    /// <summary>Which row the pointer is over, by geometry rather than by hit-testing.</summary>
    private string? SlotUnder(Point at)
    {
        foreach (var child in Rows)
        {
            if (child.Tag is not string slot || child.TranslatePoint(default, this) is not { } origin)
            {
                continue;
            }

            if (at.X >= origin.X && at.X <= origin.X + child.Bounds.Width
                && at.Y >= origin.Y && at.Y <= origin.Y + child.Bounds.Height)
            {
                return slot;
            }
        }

        return null;
    }

    /// <summary>
    /// What the rows look like while a plan is over them: dimmed where the drop would be refused, so
    /// the Commander learns the rule from the interface rather than from a message afterwards.
    /// </summary>
    private void Highlight(string from)
    {
        foreach (var child in Rows)
        {
            child.Opacity = child.Tag is string slot && slot == _over && slot != from
                ? Mode.CanCopy(_item, from, slot) ? 1 : 0.4
                : 1;
        }
    }

    /// <summary>The slot a plan is being dragged from, or null when nothing is in flight.</summary>
    private string? _dragging;

    /// <summary>The slot the pointer is over, which is where a drop lands.</summary>
    private string? _over;

    private readonly Canvas _overlay;
    private Border? _ghost;
    private Cursor? _copying;
}

/// <summary>One slot (Phase 26, "What is fitted and what you want").</summary>
public sealed class SlotPage : LoadoutPage
{
    private readonly PanelPrompts _prompts;
    private readonly string _item;
    private readonly string _slot;
    private readonly Func<string, Task<bool>>? _copy;
    private readonly StackPanel _body = new() { Spacing = 4 };

    public SlotPage(
        ILoadoutMode mode, PanelPrompts prompts, string item, string slot, Func<string, Task<bool>>? copy = null)
        : base(mode)
    {
        _prompts = prompts;
        _item = item;
        _slot = slot;
        _copy = copy;

        var root = new DockPanel { Margin = new Thickness(14) };

        if (mode.SayAtSlot(item, slot) is { Length: > 0 } phrase)
        {
            var say = LoadoutPages.SayLine(phrase);

            DockPanel.SetDock(say, Dock.Bottom);

            root.Children.Add(say);
        }

        root.Children.Add(LoadoutPages.Scrolling(_body));

        Content = root;

        Refresh();
    }

    protected override void Refresh()
    {
        _body.Children.Clear();

        // Resolved from the row rather than the crumb: LoadoutPages.Slot, the crumb a voice or tool route
        // builds, carries the raw slot symbol as Word, not the name a Commander reads (#249).
        var name = Mode.Slots(_item)
            .FirstOrDefault(candidate => string.Equals(candidate.Key, $"{_item}|{_slot}", StringComparison.Ordinal))
            ?.Word ?? _slot;

        _body.Children.Add(LoadoutPages.SlotName(name));

        _body.Children.Add(LoadoutPages.Section("Fitted"));

        foreach (var line in Mode.Fitted(_item, _slot))
        {
            _body.Children.Add(LoadoutPages.Line(line));
        }

        _body.Children.Add(LoadoutPages.Section("Planned"));

        foreach (var line in Mode.Planned(_item, _slot))
        {
            // Stepped, because the grade on this page is a control: moving it re-costs the block below
            // without leaving the page (remediation.md 15, item 4).
            _body.Children.Add(LoadoutPages.Stepped(line, _copy));
        }

        // Whoever can roll it, under its own heading rather than folded into Planned's — a slot with no plan
        // draws none of these lines (#195).
        foreach (var line in Mode.Engineers(_item, _slot))
        {
            _body.Children.Add(LoadoutPages.Stepped(line, _copy));
        }

        if (!Mini)
        {
            Buttons(Mode.HasPlan(_item, _slot), Mode.HasEngineering(_item, _slot) == true);
        }
    }

    private void Buttons(bool planned, bool engineered)
    {
        var row = new WrapPanel
        {
            ItemSpacing = Gaps.Tile,
            LineSpacing = Gaps.Tile,
            Margin = new Thickness(0, 12, 0, 0),
            Children =
            {
                LoadoutPages.Press(
                    planned ? LoadoutPages.ChangePlan : LoadoutPages.PlanSlot,
                    () => Mode.Ask(_item, _slot, _prompts, Refresh)),
            },
        };

        if (engineered)
        {
            row.Children.Add(LoadoutPages.Press(LoadoutPages.RemoveEngineering, () =>
            {
                Mode.ClearEngineering(_item, _slot);
                Refresh();
            }));
        }

        if (Mode.PlansEmpty && Mode.WhyNotEmpty(_item, _slot) is null)
        {
            row.Children.Add(LoadoutPages.Press(LoadoutPages.RemoveModule, () =>
            {
                Mode.LeaveEmpty(_item, _slot);
                Refresh();
            }));
        }

        if (planned)
        {
            row.Children.Add(LoadoutPages.Press(LoadoutPages.ClearPlan, () =>
            {
                Mode.Clear(_item, _slot);
                Refresh();
            }));
        }

        _body.Children.Add(row);
    }
}
