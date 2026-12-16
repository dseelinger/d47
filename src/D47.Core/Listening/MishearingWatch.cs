namespace D47.Core.Listening;

/// <summary>
/// A name that would not resolve, held just long enough to find out what the Commander meant (#134).
/// </summary>
public sealed class MishearingWatch
{
    private readonly Lock _gate = new();

    private string? _outstanding;
    private bool _asked;
    private bool _offered;

    /// <summary>
    /// Records a name that did not resolve, and answers whether to ask about it again rather than for the
    /// letters. Close matches are offered once in an exchange.
    /// </summary>
    /// <param name="hasNear">Whether there are close matches to offer.</param>
    public bool Rejected(string spoken, bool hasNear)
    {
        var token = SoundsLike.Token(spoken);

        lock (_gate)
        {
            // A later failure, whether or not it is the same word: the Commander answered and was misheard
            // again, and another round of "did you mean" is the loop.
            if (_asked && (_offered || !hasNear))
            {
                _outstanding = null;
                _asked = false;
                _offered = false;
                return false;
            }

            _outstanding = token;
            _asked = true;
            _offered = hasNear;

            return true;
        }
    }

    /// <summary>A name resolved.</summary>
    public (string Heard, string Meant)? Confirmed(string resolved)
    {
        lock (_gate)
        {
            var heard = _outstanding;

            _outstanding = null;
            _asked = false;
            _offered = false;

            return heard is not null && SoundsLike.Token(resolved) is { } meant
                   && !string.Equals(heard, meant, StringComparison.OrdinalIgnoreCase)
                ? (heard, meant)
                : null;
        }
    }

    /// <summary>The sentence a name that would not resolve gets (#134).</summary>
    public static string Ask(string kind, string spoken, IReadOnlyList<string> near, bool mayOffer)
    {
        ArgumentNullException.ThrowIfNull(near);

        if (!mayOffer)
        {
            return $"I still can't find a {kind} called '{spoken}'. Spell it out for me a letter "
                   + "at a time, or type it into the ask box.";
        }

        return near.Count > 0
            ? $"I don't know a {kind} called '{spoken}'. Did you mean {string.Join(", ", near)}? "
              + "Say which one and I will run it again."
            : $"I don't know a {kind} called '{spoken}', and nothing you have visited sounds like "
              + "it. Spell it out for me and I will run it again.";
    }
}
