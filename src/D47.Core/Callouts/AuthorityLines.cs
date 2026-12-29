using System.Text.RegularExpressions;

namespace D47.Core.Callouts;

/// <summary>Checks a rewording of a System Authority vessel's line beside the Commander's own carrier.</summary>
public static partial class AuthorityLines
{
    /// <summary>Whether the rewording speaks of a carrier, a patrol or a name only where Elite's line does.</summary>
    public static bool Keeps(string written, string said)
    {
        ArgumentNullException.ThrowIfNull(written);
        ArgumentNullException.ThrowIfNull(said);

        var given = Topics().Matches(written).Select(match => match.Value).ToHashSet(StringComparer.OrdinalIgnoreCase);

        return Topics().Matches(said).All(match => given.Contains(match.Value));
    }

    [GeneratedRegex(@"\b(?:carrier|patrol|name)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Topics();
}
