namespace D47.Core.Powerplay;

/// <summary>Control points still needed for the system to cross a boundary; zero where it is already past it.</summary>
public sealed record PowerplayOutlook(
    string State,
    double Signed,
    string CycleEndState,
    long UnderminingBelowZero,
    long ReinforcementToZero,
    long ReinforcementPastOne);

/// <summary>Control progress as control points over the size of the system's tier.</summary>
public static class PowerplayTiers
{
    public const string Exploited = "Exploited";
    public const string Fortified = "Fortified";
    public const string Stronghold = "Stronghold";
    public const string Unoccupied = "Unoccupied";

    private const double Wrap = 4294967296.0;

    public static double? Size(string? state) => Canonical(state) switch
    {
        Exploited => 350_000,
        Fortified => 650_000,
        Stronghold => 1_000_000,
        _ => null,
    };

    /// <summary>Reads a progress the journal wrote as an unsigned 32-bit count of control points over the tier size.</summary>
    public static double Signed(string state, double written)
    {
        if (Size(state) is not { } size || written < 0)
        {
            return written;
        }

        return written > Wrap / 2 / size ? written - Wrap / size : written;
    }

    public static PowerplayOutlook? Outlook(string? state, double? written)
    {
        var canonical = Canonical(state);
        if (canonical is null || written is not { } value || Size(canonical) is not { } size
            || double.IsNaN(value) || double.IsInfinity(value))
        {
            return null;
        }

        var signed = Signed(canonical, value);
        var end = signed < 0 ? Lower(canonical) : signed > 1 ? Higher(canonical) : canonical;
        return new PowerplayOutlook(
            canonical,
            signed,
            end,
            signed >= 0 ? Points(signed * size) : 0,
            signed < 0 ? Points(-signed * size) : 0,
            signed < 1 ? Points((1 - signed) * size) : 0);
    }

    private static long Points(double points) => (long)Math.Ceiling(Math.Round(points, 6));

    private static string? Canonical(string? state) =>
        state is null ? null
        : string.Equals(state, Exploited, StringComparison.OrdinalIgnoreCase) ? Exploited
        : string.Equals(state, Fortified, StringComparison.OrdinalIgnoreCase) ? Fortified
        : string.Equals(state, Stronghold, StringComparison.OrdinalIgnoreCase) ? Stronghold
        : null;

    private static string Lower(string state) => state switch
    {
        Stronghold => Fortified,
        Fortified => Exploited,
        _ => Unoccupied,
    };

    private static string Higher(string state) => state == Exploited ? Fortified : Stronghold;
}
