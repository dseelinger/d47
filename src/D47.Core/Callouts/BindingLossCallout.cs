using System.Globalization;
using D47.Core.Engineers;
using D47.Core.Input;

namespace D47.Core.Callouts;

/// <summary>
/// Warns the Commander not to rebind when Elite could not find a bound controller, once for each run of Elite, and when
/// Elite changed from their own preset to one it ships, once for each change.
/// </summary>
/// <param name="missing">The controllers the running Elite could not find, or null.</param>
/// <param name="fallback">The change to a shipped preset while it is in effect, or null.</param>
public sealed class BindingLossCallout(Func<MissingControllers?> missing, Func<PresetFallback?> fallback) : ICallout
{
    public const string CalloutId = "binding-loss";

    public const string MissingKey = "binds.missing-controller";

    public const string FallbackKey = "binds.default-preset";

    public const string MissingLine =
        "Elite could not find a controller your bindings use. Do not rebind: close Elite, connect it and start again.";

    private PresetFallback? _saidFallback;
    private string? _saidRun;
    private bool _saidRunLoaded;

    public string Id => CalloutId;

    /// <summary>The start of the run of Elite the first line was last said for, read once.</summary>
    public Func<string?>? LastSaidRun { get; init; }

    public Action<string>? RememberSaidRun { get; init; }

    public IEnumerable<Announcement> Examine(CalloutContext context)
    {
        if (context.IsPriming || context.InOperation)
        {
            yield break;
        }

        if (missing() is { } lost && IsNewRun(lost.EliteStarted))
        {
            yield return new Announcement(MissingKey, MissingLine);
        }

        if (fallback() is { } fell && !ReferenceEquals(fell, _saidFallback))
        {
            _saidFallback = fell;

            yield return new Announcement(FallbackKey, FallbackLine(fell));
        }
    }

    /// <summary>
    /// "Elite has switched from your Custom bindings to a default set. Do not rebind. Your saved profiles are sim pit and travel."
    /// Automatic copies are mentioned only when there is no saved profile.
    /// </summary>
    public static string FallbackLine(PresetFallback fallback)
    {
        var line = $"Elite has switched from your {fallback.From} bindings to a default set. Do not rebind.";

        return fallback.Profiles.Count switch
        {
            0 when fallback.Copies == 0 => line,
            0 => $"{line} I kept {(fallback.Copies == 1 ? "a copy" : "copies")}: say \"list my binding profiles\".",
            1 => $"{line} Your saved profile is {fallback.Profiles[0]}.",
            _ => $"{line} Your saved profiles are {EngineerSay.List(fallback.Profiles)}.",
        };
    }

    private bool IsNewRun(DateTimeOffset started)
    {
        if (!_saidRunLoaded)
        {
            _saidRun = LastSaidRun?.Invoke();
            _saidRunLoaded = true;
        }

        var run = started.UtcDateTime.ToString("O", CultureInfo.InvariantCulture);

        if (string.Equals(run, _saidRun, StringComparison.Ordinal))
        {
            return false;
        }

        _saidRun = run;
        RememberSaidRun?.Invoke(run);

        return true;
    }
}
