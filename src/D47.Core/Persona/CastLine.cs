using D47.Core.Adventures;
using D47.Core.Audio;
using D47.Core.Callouts;
using D47.Core.Conversation;
using D47.Core.Stories;
using Microsoft.Extensions.Logging;

namespace D47.Core.Persona;

/// <summary>
/// A running story's cast member, on the STORY channel by cast id, who answers in the first person.
/// Thread-safe: <see cref="Heard"/> runs on the callout drain and <see cref="RouteAsync"/> on the turn loop.
/// </summary>
/// <param name="member">
/// The running story's cast member with this id, as the Commander meets them; null when there is none, or the story
/// is paused, switched off or without Odyssey.
/// </param>
/// <param name="inCockpit">Whether the member with this cast id is aboard the ship the Commander flies; one who is reads the ship's live state.</param>
/// <param name="system">The Commander's current star system, or null.</param>
/// <param name="station">The station the Commander is docked at, or null.</param>
/// <param name="known">What the member with this cast id knows of the story, in order, which is all of it they are told; null when no story is current.</param>
/// <param name="ship">The ship's live state with no story in it, given to a member aboard.</param>
public sealed class CastLine(
    Func<string, AdventureSpeaker?> member,
    Func<string, IReadOnlyList<string>?> known,
    Func<ShipFacts>? facts = null,
    ILogger? logger = null,
    Func<string, bool>? inCockpit = null,
    Func<string?>? system = null,
    Func<string?>? station = null,
    Func<string?>? ship = null) : ILine
{
    private const string KeyPrefix = "cast.reply";

    private const string MannerRule =
        "A manner of speaking in that description is how they talk, not a label or a set phrase: never open every line "
        + "with the same word or phrase, and show the manner in the wording.";

    private readonly Lock _lock = new();

    /// <summary>Each member's replies and the Commander's since their last line, as "Name: text" and "Commander: text".</summary>
    private readonly Dictionary<string, List<string>> _said = new(StringComparer.Ordinal);

    /// <summary>What each member knew when their exchange was last added to.</summary>
    private readonly Dictionary<string, IReadOnlyList<string>> _known = new(StringComparer.Ordinal);

    /// <summary>Starts the exchange with <paramref name="castId"/> afresh after a story line of theirs, which is in what they know.</summary>
    public void Heard(string castId)
    {
        ArgumentNullException.ThrowIfNull(castId);

        lock (_lock)
        {
            _said.Remove(castId);
        }
    }

    public void Overhear(CommsSelection party, CommsExchange exchange, int? ownReply)
    {
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(exchange);

        if (party is not { Channel: CommsChannel.Story, SubChannel.Key: var castId } || member(castId) is null)
        {
            return;
        }

        lock (_lock)
        {
            Forget(castId, known(castId) ?? []);

            if (!_said.TryGetValue(castId, out var held))
            {
                _said[castId] = held = [];
            }

            Overheard.Keep(held, Overheard.ForExchange(exchange, ownReply));
        }
    }

    public Task<LineDecision> RouteAsync(CommsSelection selected, string input, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(selected);

        lock (_lock)
        {
            return Task.FromResult(Route(selected, input));
        }
    }

    private LineDecision Route(CommsSelection selected, string input)
    {
        if (selected is not { Channel: CommsChannel.Story, SubChannel.Key: var castId } || member(castId) is not { } speaking)
        {
            return new LineDecision.NotMine();
        }

        var said = input.Trim();
        var told = known(castId) ?? [];

        Forget(castId, told);

        if (!_said.TryGetValue(castId, out var exchange))
        {
            _said[castId] = exchange = [];
        }

        if (said.Length > 0)
        {
            exchange.Add($"Commander: {said}");
        }

        return new LineDecision.Taken(
            new Speaker(
                VoiceRole.Crew,
                speaking.Name,
                Brief(speaking, told, exchange),
                [],
                OffersTools: false,
                Signal: 1,
                Screen: reply => Screened(reply, castId, speaking.Name),
                LiveState: LiveStateOf(castId),
                Cast: speaking.Id),
            said.Length == 0 ? "The Commander is trying to get your attention." : said);
    }

    /// <summary>Drops an exchange from another run of the story, or from a part of it since taken back: what its member knows now does not follow on from it.</summary>
    private void Forget(string castId, IReadOnlyList<string> told)
    {
        if (!_known.TryGetValue(castId, out var before)
            || before.Count > told.Count
            || !before.SequenceEqual(told.Take(before.Count), StringComparer.Ordinal))
        {
            _said.Remove(castId);
        }

        _known[castId] = told;
    }

    private Func<string?> LiveStateOf(string castId) =>
        inCockpit?.Invoke(castId) == true && ship is not null ? ship : () => OffShipKnowledge.Describe(system?.Invoke(), station?.Invoke());

    private bool Sayable(string said) =>
        FlavourBriefs.MayBeSpoken(said)
        && ContradictedClaims.Sayable(said, facts?.Invoke() ?? ShipFacts.Unknown, logger, KeyPrefix) is not null;

    /// <summary>The reply, or nothing when it may not be said.</summary>
    private string Screened(string reply, string castId, string name)
    {
        var said = reply.Trim();

        if (!Sayable(said))
        {
            return string.Empty;
        }

        lock (_lock)
        {
            if (_said.TryGetValue(castId, out var exchange))
            {
                exchange.Add($"{name}: {said}");
            }
        }

        return said;
    }

    /// <summary>The kept body of one reply: what the Commander said, then the answer.</summary>
    public static string Logged(string asked, string answer) => $"You: {asked.Trim()}\n\n{answer.Trim()}";

    private static string Brief(AdventureSpeaker speaking, IReadOnlyList<string> told, List<string> exchange)
    {
        var notes = speaking.Notes is { Length: > 0 } written ? $" The Commander's notes on {speaking.Name}: {written}" : string.Empty;

        var role = speaking.Role is { Length: > 0 } to ? $" To the Commander you are: {to.Trim().TrimEnd('.')}." : string.Empty;

        return $"""
                 You are {speaking.Name}, a person in the story the Commander is playing.{role} {speaking.Who}{notes} {MannerRule} {Stories.PlainWords.Rule}
                 The Commander is talking to you. Reply as {speaking.Name}, in the first person, speaking to the Commander,
                 in one to three short sentences, as said aloud. You are not the core and never speak for it. You
                 have no tools and change nothing aboard. The story was finished by its author and you add nothing to it: no event,
                 no fact and no hint of what comes next. All you know of it is what was said and done below, in order. Asked about
                 anything else in it, say you do not know.

                 {string.Join('\n', told)}

                 The exchange so far:

                 {ExchangeLines.Recent(exchange)}
                 """;
    }
}
