using System.Text.RegularExpressions;
using D47.Core.Knowledge;
using Microsoft.Extensions.Logging;

namespace D47.Core.Callouts;

/// <summary>An idle remark that names a hull other than the one flown (#2903).</summary>
public static class OtherHulls
{
    private static readonly Lazy<(string Name, Regex Whole)[]> Vocabulary = new(
        () =>
        [
            .. EliteSpecifications.HullNameList.Select(name => (
                name,
                new Regex($@"(?<![\p{{L}}\p{{N}}-]){Regex.Escape(name)}(?![\p{{L}}\p{{N}}-])", RegexOptions.CultureInvariant))),
        ],
        LazyThreadSafetyMode.ExecutionAndPublication);

    /// <summary>The contradiction when the line names a hull that is not the flown one, or null.</summary>
    public static Contradiction? Find(string? line, ShipFacts facts)
    {
        ArgumentNullException.ThrowIfNull(facts);

        if (string.IsNullOrWhiteSpace(line) || facts.FlownHull is not { } flown)
        {
            return null;
        }

        var flownSymbol = EliteSpecifications.HullSymbol(flown);

        foreach (var (name, whole) in Vocabulary.Value)
        {
            if (!whole.IsMatch(line)
                || flown.Contains(name, StringComparison.Ordinal)
                || (flownSymbol is not null && string.Equals(EliteSpecifications.HullSymbol(name), flownSymbol, StringComparison.Ordinal)))
            {
                continue;
            }

            return new Contradiction(
                "another ship",
                name,
                $"the ship flown is a {flown}",
                $"The ship flown is a {flown}. Name no other ship.");
        }

        return null;
    }

    /// <summary>The line to speak, or null, with one retry that states the flown hull.</summary>
    public static async Task<string?> SayableAsync(
        string line,
        ShipFacts facts,
        Func<Contradiction, Task<string?>> again,
        ILogger? logger,
        string what,
        string? prompt)
    {
        ArgumentNullException.ThrowIfNull(again);

        if (Find(line, facts) is not { } contradiction)
        {
            return line;
        }

        ContradictedClaims.Dropped(logger, what, "the composed line", line, contradiction);

        var retry = FlavourBriefs.Unquoted(await again(contradiction).ConfigureAwait(false));

        if (!FlavourBriefs.MayBeSpoken(retry, prompt))
        {
            return null;
        }

        var still = Find(retry, facts) ?? ContradictedClaims.Find(retry, facts);

        if (still is null)
        {
            return retry;
        }

        ContradictedClaims.Dropped(logger, what, "the retry", retry!, still);
        return null;
    }
}
