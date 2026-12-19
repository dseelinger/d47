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
/// <param name="hiddenStory">The running story's hidden layer, or null; the member is told to know it only as far as their character would.</param>
/// <param name="carrierAway">
/// The light years to the Commander's carrier when the member with this cast id is heard over its link, or null.
/// </param>
/// <param name="inCockpit">Whether the member with this cast id has a seat in the hull the Commander flies; one that does reads the ship's live state.</param>
/// <param name="system">The Commander's current star system, or null.</param>
/// <param name="station">The station the Commander is docked at, or null.</param>
/// <param name="objective">
/// The running story chapter's current objective line with its reason, or null; given to a member outside the cockpit, and never to
/// a written story's.
/// </param>
/// <param name="known">
/// What the written story's member with this cast id knows of it, in order, which is all of the story they are told; null for a
/// member of any other story.
/// </param>
/// <param name="ship">The ship's live state with no story in it, given to a written story's member in the cockpit.</param>
public sealed class CastLine(
    Func<string, AdventureSpeaker?> member,
    Func<string?> hiddenStory,
    Func<ShipFacts>? facts = null,
    ILogger? logger = null,
    Func<string, double?>? carrierAway = null,
    Func<string, bool>? inCockpit = null,
    Func<string?>? system = null,
    Func<string?>? station = null,
    Func<string?>? objective = null,
    Func<string, IReadOnlyList<string>?>? known = null,
    Func<string?>? ship = null) : ILine
{
    private const string KeyPrefix = "cast.reply";

    private readonly Lock _lock = new();

    /// <summary>Each member's last line and the replies since, as "Name: text" and "Commander: text".</summary>
    private readonly Dictionary<string, List<string>> _said = new(StringComparer.Ordinal);

    /// <summary>What each written story's member knew when their exchange was last added to.</summary>
    private readonly Dictionary<string, IReadOnlyList<string>> _known = new(StringComparer.Ordinal);

    /// <summary>Records a line the cast member <paramref name="castId"/> spoke, which starts their exchange afresh.</summary>
    public void Heard(string castId, string line)
    {
        if (string.IsNullOrWhiteSpace(castId) || string.IsNullOrWhiteSpace(line))
        {
            return;
        }

        lock (_lock)
        {
            // A written story's line is already in what its member knows.
            if (member(castId) is not { } speaking || known?.Invoke(castId) is not null)
            {
                _said.Remove(castId);
                return;
            }

            _said[castId] = [$"{speaking.Name}: {line.Trim()}"];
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
            Forget(castId, known?.Invoke(castId));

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

        var away = carrierAway?.Invoke(castId);

        if (away is > CarrierComms.RangeLightYears and var far)
        {
            return new LineDecision.Refused(CarrierComms.OutOfRange(far, speaking.Name), TurnRoute.CarrierOutOfRange);
        }

        var said = input.Trim();
        var told = known?.Invoke(castId);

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
                Signal: away is { } carried ? CastLink.Strength(carried) : 1,
                Screen: SpeaksEnglish(speaking) ? reply => Screened(reply, castId, speaking.Name) : null,
                ScreenReply: SpeaksEnglish(speaking) ? null : reply => ScreenedBilingual(reply, castId, speaking.Name),
                LiveState: LiveStateOf(castId, told),
                HiddenStory: told is null ? () => StoryClues.ForCast(hiddenStory()) : null,
                Cast: speaking.Id),
            said.Length == 0 ? "The Commander is trying to get your attention." : said);
    }

    /// <summary>Drops an exchange from another run of a written story, or from a part of it since taken back: what its member knows now does not follow on from it.</summary>
    private void Forget(string castId, IReadOnlyList<string>? told)
    {
        if (told is null)
        {
            _known.Remove(castId);
            return;
        }

        if (!_known.TryGetValue(castId, out var before)
            || before.Count > told.Count
            || !before.SequenceEqual(told.Take(before.Count), StringComparer.Ordinal))
        {
            _said.Remove(castId);
        }

        _known[castId] = told;
    }

    private Func<string?>? LiveStateOf(string castId, IReadOnlyList<string>? told)
    {
        var aboard = inCockpit?.Invoke(castId) == true;

        if (told is null)
        {
            return aboard ? null : OffShip;
        }

        return aboard && ship is not null ? ship : Where;
    }

    private string Where() => OffShipKnowledge.Describe(system?.Invoke(), station?.Invoke());

    private string OffShip()
    {
        var where = Where();

        return objective?.Invoke() is { Length: > 0 } now ? $"{where}{Environment.NewLine}{now}" : where;
    }

    private static bool SpeaksEnglish(AdventureSpeaker speaking) => SpokenLanguage.IsEnglish(speaking.Language);

    private bool Sayable(string said) =>
        FlavourBriefs.MayBeSpoken(said)
        && ContradictedClaims.Sayable(said, facts?.Invoke() ?? ShipFacts.Unknown, logger, KeyPrefix) is not null;

    /// <summary>The part of a bilingual reply to speak and its English; nothing when the English is missing or may not be said.</summary>
    private ScreenedReply ScreenedBilingual(string reply, string castId, string name)
    {
        var (spoken, translation) = BilingualReply.Split(reply);

        if (spoken.Length == 0 || translation is null || !Sayable(translation))
        {
            return new ScreenedReply(string.Empty);
        }

        lock (_lock)
        {
            if (_said.TryGetValue(castId, out var exchange))
            {
                exchange.Add($"{name}: {spoken} ({translation})");
            }
        }

        return new ScreenedReply(spoken, translation);
    }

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

    private static string Brief(AdventureSpeaker speaking, IReadOnlyList<string>? told, List<string> exchange)
    {
        var tongue = SpokenLanguage.NameOf(speaking.Language);
        var language = SpeaksEnglish(speaking)
            ? string.Empty
            : $" You understand the Commander's English but answer only in {tongue}. Write your reply in {tongue}, then a line holding only {BilingualReply.Marker}, then the same reply in English. Nothing else goes before, between or after them.";
        var notes = speaking.Notes is { Length: > 0 } written ? $" The Commander's notes on {speaking.Name}: {written}" : string.Empty;

        if (told is not null)
        {
            var role = speaking.Role is { Length: > 0 } to ? $" To the Commander you are: {to.Trim().TrimEnd('.')}." : string.Empty;

            return $"""
                     You are {speaking.Name}, a person in the story the Commander is playing.{role} {speaking.Who}{notes} {StorySpeaker.MannerRule} {Stories.PlainWords.Rule}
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

        return $"""
                 You are {speaking.Name}, a person in the story the Commander is playing. {speaking.Who}{notes} {StorySpeaker.MannerRule} {Stories.PlainWords.Rule}
                 The Commander is talking to you. Reply as {speaking.Name}, in the first person, speaking to the Commander,
                 in one to three short sentences, as said aloud. You are not the core and never speak for it. You
                 have no tools and change nothing aboard. Asked why the Commander is going somewhere, answer from the reason on the Now line, in your own words, and invent none; if it has no reason, say you do not know.{language} The exchange so far:

                 {ExchangeLines.Recent(exchange)}
                 """;
    }
}
