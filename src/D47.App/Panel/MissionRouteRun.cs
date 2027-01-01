using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using D47.App.Controls;
using D47.App.Theming;
using D47.App.Voice;
using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Journal;
using D47.Core.Knowledge;

namespace D47.App.Panel;

/// <summary>
/// Works the optimum route out through <c>get_mission_board</c> for the Missions page and the route page of one
/// surface. Used on the UI thread.
/// </summary>
internal sealed class MissionRouteRun(
    CapabilityRegistry registry,
    MissionRouteBook book,
    Func<CommanderGameState?> state,
    Func<WaitSound?> waitSound)
{
    public const string FailedLabel = "Route not worked out";

    public const string TimedOut = "The lookup did not answer in time.";

    public const string Broke = "D47 could not work the route out.";

    public const string NoStops = "D47 found no stop it can put on a route.";

    /// <summary>How long one lookup may take.</summary>
    private static readonly TimeSpan Budget = TimeSpan.FromSeconds(70);

    private static readonly ToolArguments WholeRoute =
        new(new Dictionary<string, string>(StringComparer.Ordinal) { ["route"] = "true" });

    private CancellationTokenSource? _running;
    private (string? FrontierId, DateTimeOffset? Route, string Why)? _failure;

    /// <summary>Changes whenever a lookup starts or ends; a page that draws one redraws on it.</summary>
    public long Version { get; private set; }

    public bool IsRunning => _running is not null;

    /// <summary>The wait mark and its sentence, drawn by whichever page is showing.</summary>
    public WaitingState Mark { get; } = new(WaitForm.Line) { IsVisible = false };

    private string? FrontierId => state()?.Identity.FrontierId;

    /// <summary>The Commander's stored route, or null when there is none or it has no stops.</summary>
    public MissionRoute? Route => book.For(FrontierId) is { Plan.Stops.Count: > 0 } route ? route : null;

    /// <summary>Why the last lookup gave no route, or null when it gave one, was cancelled, or a newer route is stored.</summary>
    public string? Failure =>
        _failure is { } failure && failure.FrontierId == FrontierId && failure.Route == Route?.Plan.WorkedOutAt ? failure.Why : null;

    public void Cancel() => _running?.Cancel();

    /// <summary>Works the route out and stores it; true when the Commander who asked has a new one.</summary>
    public async Task<bool> WorkOutAsync()
    {
        if (_running is not null)
        {
            return false;
        }

        var asker = FrontierId;
        var missions = state()?.Missions.Missions.Count ?? 0;
        using var stop = new CancellationTokenSource();
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(stop.Token);
        limit.CancelAfter(Budget);

        _running = stop;
        _failure = null;
        Version++;
        Mark.SetSentence($"Looking up markets and systems for {ExpeditionPages.Plural(missions, "mission", "missions")}…");

        string? why = null;

        try
        {
            ToolResult? result = null;
            await Waiting.While(
                Mark,
                waitSound(),
                async () => result = await Task.Run(() => registry.InvokeAsync(MissionsCapability.Tool, WholeRoute, limit.Token, ToolCaller.Commander)));

            why = result!.IsError ? Broke
                : result.Page?.Kind != PageKind.MissionRoute ? NoStops
                : null;

            return why is null && asker == FrontierId;
        }
        catch (OperationCanceledException)
        {
            why = stop.IsCancellationRequested ? null : TimedOut;

            return false;
        }
        finally
        {
            _running = null;
            _failure = why is null ? null : (asker, Route?.Plan.WorkedOutAt, why);
            Version++;
        }
    }

    /// <summary>The Missions page's row: the tile that works the route out or opens it, and the line that says its state.</summary>
    /// <param name="workOut">Starts a lookup.</param>
    /// <param name="open">Opens the route page.</param>
    public Control Row(MissionBoard board, string? here, Action workOut, Action open)
    {
        var tiles = new StackPanel { Orientation = Orientation.Horizontal, Spacing = Gaps.Tile };
        var row = new WrapPanel { ItemSpacing = 14, LineSpacing = Gaps.Tile, Children = { tiles } };

        if (!IsRunning && Route is { Next: { } next } route)
        {
            tiles.Children.Add(Tile("Open the route", open));
            row.Children.Add(Centred(Flown(route, next)));

            return row;
        }

        var start = Tile("Optimum route", workOut);
        tiles.Children.Add(start);

        if (IsRunning)
        {
            start.IsEnabled = false;
            tiles.Children.Add(Tile("Cancel", Cancel));
            row.Children.Add(Centred(ExpeditionPages.Loose(Mark)));
        }
        else if (!MissionRouteModel.NamesAPlace(board))
        {
            start.IsEnabled = false;
            row.Children.Add(Centred(Hint("None of your missions names a place to go.")));
        }
        else if (Failure is { } why)
        {
            row.Children.Add(Centred(FailureNotice(why, "Optimum route")));
        }
        else
        {
            row.Children.Add(Centred(Hint($"One flying order for your missions{(here is null ? string.Empty : $", from {here}")}.")));
        }

        return row;
    }

    /// <summary>The inline notice for a lookup that gave no route, naming the tile to press.</summary>
    public static Notice FailureNotice(string why, string tile) => new(NoticeLevel.Error, inline: true)
    {
        Label = FailedLabel,
        Text = $"{why} Press {tile} to ask again.",
    };

    public static Button Tile(string word, Action press)
    {
        var tile = new Button { Content = word, Height = TypeScale.MinimumTarget, VerticalAlignment = VerticalAlignment.Center };
        tile.Click += (_, _) => press();

        return tile;
    }

    private static T Centred<T>(T control)
        where T : Control
    {
        control.VerticalAlignment = VerticalAlignment.Center;

        return control;
    }

    private static TextBlock Hint(string text) => Typeset.Prose(text, TypeScale.Tip, ThemeManager.GreyKey, wrap: true);

    private static TextBlock Flown(MissionRoute route, MissionRouteStop next)
    {
        var said = $"{MissionRouteModel.Done(route)} of {ExpeditionPages.Plural(route.Plan.Stops.Count, "stop", "stops")} done. Next: {MissionRouteModel.NextDoes(next)} ";
        var system = new Run(next.System) { FontFamily = new FontFamily(Fonts.ChromeFamily), FontWeight = FontWeight.Medium };
        ThemeInk.Bind(system, TextElement.ForegroundProperty, ThemeManager.AKey);

        var line = Typeset.Prose(string.Empty, TypeScale.Tip, ThemeManager.WhiteKey, wrap: true);
        line.Inlines = [new Run(next.Station is { } station ? $"{said}{station}, " : said), system, new Run(".")];

        return line;
    }
}
