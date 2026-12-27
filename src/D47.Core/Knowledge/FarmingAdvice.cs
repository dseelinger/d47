using System.Globalization;
using System.Text;

namespace D47.Core.Knowledge;

/// <summary>One line of how to obtain a material, with the farming site it names, if any.</summary>
public sealed record FarmingStep(string Text, FarmingSite? Site = null);

/// <summary>
/// The two farming tiers <c>find_material</c> answers with, ahead of the origins text: the general
/// methods that yield a material, and the one hand-picked site that reaches its trade group fastest
/// (#243).
/// </summary>
public static class FarmingAdvice
{
    /// <summary>The tiers for one material, and the system a "copy that" should offer instead, if any.</summary>
    public static (string Report, string? System) For(MaterialEntry material, double? jumpRange)
    {
        if (material.Line is null && FarmingSites.DirectSite(material.Symbol) is { } direct)
        {
            var report = new StringBuilder();
            report.AppendLine("Fastest: " + Site(direct, jumpRange));
            return (report.ToString(), direct.System);
        }

        return material.Category switch
        {
            "Raw" => Raw(material, jumpRange),
            "Manufactured" => Manufactured(material),
            "Encoded" => Encoded(material, jumpRange),
            _ => (string.Empty, null),
        };
    }

    private static (string Report, string? System) Raw(MaterialEntry material, double? jumpRange)
    {
        var report = new StringBuilder();
        report.AppendLine("General: crystalline shards or brain trees for grade 4 raws, then trade down.");

        if (material.Line is not { } line || FarmingSites.FastestFor(line) is not { } site)
        {
            return (report.ToString(), null);
        }

        if (FarmingSites.AlsoYieldingSite(material.Symbol) is { } yielding)
        {
            report.AppendLine("Fastest: " + Site(yielding, jumpRange));
            report.AppendLine("Otherwise: " + Site(site, jumpRange, DownTrade(site, material)));
            return (report.ToString(), yielding.System);
        }

        report.AppendLine("Fastest: " + Site(site, jumpRange, DownTrade(site, material)));

        if (FarmingSites.NearerSite(material.Symbol) is { } nearer)
        {
            report.AppendLine(Nearer(nearer, site));
        }

        return (report.ToString(), site.System);
    }

    private static (string Report, string? System) Manufactured(MaterialEntry material)
    {
        var report = new StringBuilder();

        var top = TopOf(material.Line);

        if (top is not null && EmissionRules.Holding(top.Symbol) is not null)
        {
            report.AppendLine("General: a High Grade Emission of the right allegiance and state, then trade down.");
            return (report.ToString(), null);
        }

        var named = top?.Name ?? material.Name;

        report.AppendLine($"General: mission reward only — no High Grade Emission carries {named}.");

        if (material.Grade is { } grade && EngineeringRules.TradeRate(5, grade, sameLine: false) is { } exchange)
        {
            report.AppendLine(
                $"Fastest: no High Grade Emission carries {named}; trade {exchange.Paid} × any grade 5 "
                + $"manufactured material for {exchange.Received} × {material.Name}.");
        }

        return (report.ToString(), null);
    }

    private static (string Report, string? System) Encoded(MaterialEntry material, double? jumpRange)
    {
        var report = new StringBuilder();
        report.AppendLine("General: data points at crash sites, then trade down.");

        if (material.Line is not { } line)
        {
            return (report.ToString(), null);
        }

        if (FarmingSites.FastestFor(line) is { } direct)
        {
            report.AppendLine("Fastest: " + Site(direct, jumpRange, DownTrade(direct, material)));
            return (report.ToString(), direct.System);
        }

        // No site tops this group directly — reach it by trading across from the one encoded site that
        // does, Adaptive Encryptors Capture.
        if (FarmingSites.FastestFor("encoded-encryption-files") is not { } donorSite
            || MaterialCatalogue.Find(donorSite.MaterialSymbol) is not { } donor
            || material.Grade is not { } grade
            || EngineeringRules.TradeRate(donor.Grade ?? 5, grade, sameLine: false) is not { } exchange)
        {
            return (report.ToString(), null);
        }

        report.AppendLine(
            $"Fastest: no site tops it directly; farm {donor.Name} at {donorSite.System} {donorSite.Body} "
            + $"({donorSite.Method}, {donorSite.Coordinates}"
            + (donorSite.RespawnsOnRelog ? ", a relog respawns it" : string.Empty)
            + $") and trade {exchange.Paid} × {donor.Name} for {exchange.Received} × {material.Name}.");

        return (report.ToString(), donorSite.System);
    }

    /// <summary>How to obtain a material, one step per line, best first, ending in the table's other origins.</summary>
    public static IReadOnlyList<FarmingStep> HowToObtain(MaterialEntry material)
    {
        var steps = new List<FarmingStep>();

        if (material.Line is null && FarmingSites.DirectSite(material.Symbol) is { } direct)
        {
            steps.Add(SiteStep(direct));
        }
        else
        {
            switch (material.Category)
            {
                case "Raw":
                    RawSteps(material, steps);
                    break;

                case "Manufactured":
                    ManufacturedSteps(material, steps);
                    break;

                case "Encoded":
                    EncodedSteps(material, steps);
                    break;
            }
        }

        if (material.Origins.Count > 0)
        {
            steps.Add(new FarmingStep((steps.Count > 0 ? "Otherwise: " : string.Empty) + string.Join(", ", material.Origins)));
        }

        return steps;
    }

    private static void RawSteps(MaterialEntry material, List<FarmingStep> steps)
    {
        if (material.Line is not { } line || FarmingSites.FastestFor(line) is not { } site)
        {
            return;
        }

        if (FarmingSites.AlsoYieldingSite(material.Symbol) is { } yielding)
        {
            steps.Add(SiteStep(yielding));
        }

        steps.Add(SiteStep(site));

        if (FarmingSites.NearerSite(material.Symbol) is { } nearer)
        {
            steps.Add(new FarmingStep(Nearer(nearer, site), nearer));
        }

        if (TradeDownStep(site.MaterialSymbol, material) is { } trade)
        {
            steps.Add(new FarmingStep(trade));
        }
    }

    private static void ManufacturedSteps(MaterialEntry material, List<FarmingStep> steps)
    {
        var top = TopOf(material.Line);

        if (top is not null && EmissionRules.Holding(top.Symbol) is { } group)
        {
            var search = new List<string>(EmissionRules.Conditions(group));

            search.Add(
                $"population over {EmissionRules.MinimumPopulation.ToString("N0", CultureInfo.InvariantCulture)}");
            search.Add($"{EmissionRules.MinimumBodies} or more bodies");
            search.Add(
                $"furthest body at least {EmissionRules.MinimumFurthestBody.ToString("N0", CultureInfo.InvariantCulture)} ls");

            if (EmissionRules.MaxReportAgeHours(group) is not null)
            {
                search.Add($"reported in the last {EmissionRules.StateReportAgeDays} days");
            }

            steps.Add(new FarmingStep($"High Grade Emission — search for {string.Join(" · ", search)}."));

            if (TradeDownStep(top.Symbol, material) is { } trade)
            {
                steps.Add(new FarmingStep(trade));
            }
        }
        else if (material.Grade is { } grade && EngineeringRules.TradeRate(5, grade, sameLine: false) is { } exchange)
        {
            steps.Add(new FarmingStep(
                $"Trade across: {exchange.Paid} of any grade 5 manufactured material for {exchange.Received} "
                + $"{material.Name}."));
        }

        if (material.Grade is <= 4)
        {
            steps.Add(SiteStep(FarmingSites.DavsHope));
        }
    }

    private static void EncodedSteps(MaterialEntry material, List<FarmingStep> steps)
    {
        if (FarmingSites.FastestFor("encoded-encryption-files") is not { } jameson
            || MaterialCatalogue.Find(jameson.MaterialSymbol) is not { } donor)
        {
            return;
        }

        var site = material.Line is { } line && FarmingSites.FastestFor(line) is { } own ? own : jameson;

        steps.Add(SiteStep(site));

        if (site != jameson)
        {
            if (TradeDownStep(site.MaterialSymbol, material) is { } ownTrade)
            {
                steps.Add(new FarmingStep(ownTrade));
            }

            return;
        }

        if (TradeDownStep(donor.Symbol, material) is { } trade)
        {
            steps.Add(new FarmingStep(trade));
        }
        else if (!string.Equals(material.Line, donor.Line, StringComparison.Ordinal)
                 && material.Grade is { } grade
                 && EngineeringRules.TradeRate(donor.Grade ?? 5, grade, sameLine: false) is { } exchange)
        {
            steps.Add(new FarmingStep($"Trade across: {exchange.Paid} {donor.Name} for {exchange.Received} {material.Name}."));
        }
    }

    /// <summary>Trading a same-line material down into this one, or null where it is the same material.</summary>
    private static string? TradeDownStep(string fromSymbol, MaterialEntry material)
    {
        if (MaterialCatalogue.Find(fromSymbol) is not { } from
            || string.Equals(from.Symbol, material.Symbol, StringComparison.Ordinal)
            || from.Grade is not { } fromGrade
            || material.Grade is not { } grade
            || EngineeringRules.TradeRate(fromGrade, grade, sameLine: true) is not { } exchange)
        {
            return null;
        }

        return $"Trade down: {exchange.Paid} {from.Name} for {exchange.Received} {material.Name}.";
    }

    private static FarmingStep SiteStep(FarmingSite site)
    {
        var step = new StringBuilder(
            $"{char.ToUpperInvariant(site.Method[0])}{site.Method[1..]} — {site.System} {site.Body}, {site.Coordinates}.");

        step.Append(site.NoRelogNeeded is { } enough ? " " + enough
            : site.RespawnsOnRelog ? " A relog respawns it."
            : " Does not reliably respawn on a relog.");

        if (site.JumpRangeWarning)
        {
            step.Append(
                " Longest jump on the confirmed route: "
                + $"{FarmingSites.LongestConfirmedJump.ToString("0.##", CultureInfo.InvariantCulture)} ly.");
        }

        return new FarmingStep(step.ToString(), site);
    }

    /// <summary>A journal state as a Commander reads it — "CivilWar" as "Civil War".</summary>
    internal static string Spaced(string state) =>
        string.Concat(state.Select((letter, at) =>
            at > 0 && char.IsUpper(letter) ? $" {letter}" : letter.ToString()));

    /// <summary>The topmost-grade material in a trade group, or null for a group nothing is written for.</summary>
    private static MaterialEntry? TopOf(string? line) =>
        line is null
            ? null
            : MaterialCatalogue.All
                .Where(entry => string.Equals(entry.Line, line, StringComparison.Ordinal))
                .OrderByDescending(entry => entry.Grade)
                .FirstOrDefault();

    /// <summary>What trading the site's own material down to the one asked about costs, or empty for none.</summary>
    private static string DownTrade(FarmingSite site, MaterialEntry material)
    {
        if (MaterialCatalogue.Find(site.MaterialSymbol) is not { } top
            || string.Equals(top.Symbol, material.Symbol, StringComparison.Ordinal)
            || top.Grade is not { } topGrade
            || material.Grade is not { } grade
            || EngineeringRules.TradeRate(topGrade, grade, sameLine: true) is not { } exchange)
        {
            return string.Empty;
        }

        return $"Farm {top.Name} there and trade {exchange.Paid} for {exchange.Received} into {material.Name}.";
    }

    /// <summary>The nearer site for a small amount, compared with the fastest one.</summary>
    private static string Nearer(FarmingSite nearer, FarmingSite fastest) =>
        $"Nearer, for a small amount: {nearer.System} {nearer.Body}, {nearer.Method}, {nearer.Coordinates}. "
        + $"Slower to collect than the {fastest.Method}.";

    private static string Site(FarmingSite site, double? jumpRange, string trade = "")
    {
        var sentence = new StringBuilder($"{site.System} {site.Body}, {site.Method}, {site.Coordinates}");

        sentence.Append(site.NoRelogNeeded is { } enough ? ". " + enough
            : site.RespawnsOnRelog ? " — a relog respawns it."
            : " — does not reliably respawn on a relog; move on to the next cluster or tree.");

        if (trade.Length > 0)
        {
            sentence.Append(' ').Append(trade);
        }

        if (site.JumpRangeWarning)
        {
            sentence.Append(' ').Append(FarmingSites.JumpRangeAdvice(jumpRange));
        }

        return sentence.ToString();
    }
}
