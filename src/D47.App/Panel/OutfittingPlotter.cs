using D47.Core.Capabilities;
using D47.Core.Capabilities.Builtin;
using D47.Core.Configuration;
using D47.Core.Knowledge;
using D47.Core.Ships;

namespace D47.App.Panel;

/// <summary>What a ship page needs to plot an outfitting route and say why it cannot.</summary>
/// <param name="Registry">How the plot is made: the same tool the voice calls.</param>
/// <param name="Plans">Read before and after a plot, to tell whether it stored a new plan.</param>
/// <param name="Here">The Commander's system, for the hint.</param>
public sealed record OutfittingPlotter(
    CapabilityRegistry Registry,
    RoutePlanBook Plans,
    Func<string?> Here)
{
    /// <summary>The oldest report, in hours, the To buy block starts with.</summary>
    public const int FirstPlotReportAgeHours = 72;

    /// <summary>The to-buy block for a build, or null when it needs nothing bought.</summary>
    public LoadoutToBuy? For(ShipBuild build, ShipPurchases purchases, long? balance = null)
    {
        if (purchases.Items.Count == 0 && purchases.Unsearchable.Count == 0)
        {
            return null;
        }

        var kinds = purchases.Items.Select(purchase => purchase.Item.Display).Distinct(StringComparer.Ordinal).ToList();
        var subhead = !build.IsOwned
            ? purchases.StorageChecked ? "The hull, and planned modules not in storage" : "The hull, and planned modules"
            : purchases.StorageChecked
                ? "Planned modules not fitted in their slot and not in storage"
                : "Planned modules not fitted in their slot";

        var from = Here() is { Length: > 0 } system ? system : "where you are";

        return new LoadoutToBuy(
            subhead,
            Summary(purchases.Names),
            $"Plots from {from}, within {RouteCapability.OutfittingDistance} ly, and opens the route on Astrometrics › Plan.",
            purchases.StorageChecked,
            ShipPurchasePrice.Of(purchases),
            balance,
            Plot: kinds.Count == 0 ? null : async (reportAgeHours, cancellationToken) =>
            {
                var before = Plans.Last(RoutePlanKind.Outfitting);

                var result = await Registry
                    .InvokeAsync(
                        "plot_outfitting_route",
                        new ToolArguments(new Dictionary<string, string>(StringComparer.Ordinal)
                        {
                            ["items"] = string.Join(", ", kinds),
                            ["max_distance"] = RouteCapability.OutfittingDistance.ToString(System.Globalization.CultureInfo.InvariantCulture),
                            ["storage_checked"] = purchases.StorageChecked ? "true" : "false",
                            ["max_report_age_hours"] = reportAgeHours.ToString(System.Globalization.CultureInfo.InvariantCulture),
                        }),
                        cancellationToken)
                    .ConfigureAwait(true);

                var after = Plans.Last(RoutePlanKind.Outfitting);
                var stored = after is not null && !ReferenceEquals(before, after) ? after : null;

                return new LoadoutToBuyOutcome(
                    stored?.Outfitting is { } route ? ShortLine(route) : result.Content,
                    result.IsError,
                    stored is not null ? RoutingPages.ResultCrumb(RoutePlanKind.Outfitting, stored.Headline) : null);
            })
        {
            CannotSearchFor = purchases.CannotSearchFor,
            Free = [.. purchases.Items.Where(purchase => purchase.Free).Select(purchase => purchase.Name).Distinct(StringComparer.Ordinal)],
        };
    }

    /// <summary>Plots <paramref name="route"/> again for the items not in <paramref name="bought"/>, start, radius, pad and storage flag.</summary>
    /// <param name="reportAgeHours">The oldest report accepted; 0 for any age.</param>
    public Task<ToolResult> Replot(OutfittingRoute route, IReadOnlyList<string> bought, int reportAgeHours, CancellationToken cancellationToken)
    {
        var items = OutfittingBought.Remaining(route, bought).Distinct(StringComparer.Ordinal);
        var invariant = System.Globalization.CultureInfo.InvariantCulture;

        var arguments = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["items"] = string.Join(", ", items),
            ["max_report_age_hours"] = reportAgeHours.ToString(invariant),
        };

        if (route.Reference is { Length: > 0 } reference)
        {
            arguments["near"] = reference;
        }

        if (route.MaxDistance is { } distance)
        {
            arguments["max_distance"] = distance.ToString(invariant);
        }

        if (route.MinPad is { } pad)
        {
            arguments["min_pad"] = pad.ToString();
        }

        if (route.StorageChecked is { } storage)
        {
            arguments["storage_checked"] = storage ? "true" : "false";
        }

        return Registry.InvokeAsync("plot_outfitting_route", new ToolArguments(arguments), cancellationToken);
    }

    /// <summary>"2 stops. First: Station, System, 34 ly. 3 not found."</summary>
    public static string ShortLine(OutfittingRoute route)
    {
        var stops = route.Stops.Count;
        var line = stops == 1 ? "1 stop." : $"{stops} stops.";

        if (route.Stops.Count > 0)
        {
            var first = route.Stops[0];
            var distance = first.Distance is { } ly
                ? $", {Math.Round(ly, MidpointRounding.AwayFromZero).ToString("0", System.Globalization.CultureInfo.InvariantCulture)} ly"
                : string.Empty;

            line += $" First: {first.Station}, {first.System}{distance}.";
        }

        if (route.NotFound.Count > 0)
        {
            line += $" {route.NotFound.Count} not found.";
        }

        return line;
    }

    /// <summary>"6 items to buy: A, 2 × B, C and 2 more."</summary>
    private static string Summary(IReadOnlyList<string> names)
    {
        var groups = names.GroupBy(name => name, StringComparer.Ordinal).Select(group => (Name: group.Key, Count: group.Count())).ToList();
        var count = names.Count;

        string Said((string Name, int Count) group) => group.Count == 1 ? group.Name : $"{group.Count} × {group.Name}";

        if (count == 1)
        {
            return $"1 item to buy: {names[0]}.";
        }

        var shown = groups.Take(3).ToList();
        var rest = count - shown.Sum(group => group.Count);

        var listed = rest == 0
            ? shown.Count == 1
                ? Said(shown[0])
                : $"{string.Join(", ", shown.Take(shown.Count - 1).Select(Said))} and {Said(shown[^1])}"
            : $"{string.Join(", ", shown.Select(Said))} and {rest} more";

        return $"{count} items to buy: {listed}.";
    }
}

/// <summary>The to-buy block on a ship's page.</summary>
/// <param name="Subhead">What the list counts, which depends on storage and on owning the hull.</param>
/// <param name="Summary">The items, three named and the rest counted.</param>
/// <param name="Hint">Where the route starts and what pressing the button does.</param>
/// <param name="StorageChecked">False until module storage has been seen.</param>
/// <param name="Price">What the items cost at list price.</param>
/// <param name="Balance">The Commander's balance; null until the journal has given one.</param>
/// <param name="Plot">Plots the route for reports no older than the given hours (0 for any age) and says what happened; null when nothing on the list can be searched for.</param>
public sealed record LoadoutToBuy(
    string Subhead,
    string Summary,
    string Hint,
    bool StorageChecked,
    ShipPurchasePrice Price,
    long? Balance,
    Func<int, CancellationToken, Task<LoadoutToBuyOutcome>>? Plot)
{
    /// <summary>The listed modules d47 cannot search for, each once.</summary>
    public IReadOnlyList<string> CannotSearchFor { get; init; } = [];

    /// <summary>The listed "(free)" modules, each once.</summary>
    public IReadOnlyList<string> Free { get; init; } = [];
}

/// <summary>What a plot said (a short line when it stored a new plan), and the result page to open then.</summary>
public sealed record LoadoutToBuyOutcome(string Said, bool IsError, D47.Core.Interface.NavCrumb? Open);
