using D47.Core.Actions;
using D47.Core.Conversation;
using D47.Core.Journal;
using Microsoft.Extensions.Logging;

namespace D47.Core.Callouts;

/// <summary>
/// Says a briefed announcement in character or as written, and logs why whenever it is said as written
/// (#290).
/// </summary>
public sealed class Rewording(RewordChance chance, ILogger? logger)
{
    /// <summary>How long a line may spend being written, retry included, before the authored one is used.</summary>
    public TimeSpan Budget { get; init; } = TimeSpan.FromSeconds(4);

    /// <summary>The same for a narration, which carries the whole backstory and is not waited on.</summary>
    public TimeSpan NarrationBudget { get; init; } = TimeSpan.FromSeconds(15);

    /// <summary>Whether the announcement is a narration, which has <see cref="NarrationBudget"/> and may think first.</summary>
    public static bool IsNarration(Announcement announcement) =>
        announcement.Key.StartsWith(NarratorCallout.KeyPrefix, StringComparison.Ordinal);

    /// <summary>The announcement to speak, or null for silence.</summary>
    /// <param name="ask">Asks the model for one line from a brief and an instruction.</param>
    public async Task<Announcement?> VaryAsync(
        Announcement announcement,
        bool hasModel,
        bool personalityEnabled,
        int rewordPercent,
        Func<ShipFacts> facts,
        string? commanderName,
        Func<FlavourBrief, string, CancellationToken, Task<FlavourReply>> ask,
        Func<bool>? stockCoreAboard = null,
        Func<string?>? fight = null,
        Func<JournalLocation?>? location = null)
    {
        ArgumentNullException.ThrowIfNull(announcement);
        ArgumentNullException.ThrowIfNull(facts);
        ArgumentNullException.ThrowIfNull(ask);

        // Read at most once, so the ship cannot change between a line, its retry and its fallback (#338).
        var ship = new Lazy<ShipFacts>(facts);

        if (FlavourBriefs.For(announcement, personalityEnabled: true) is null)
        {
            return announcement;
        }

        if (CarrierOwnerLines.IsGreeting(announcement))
        {
            return AsWritten(announcement, "owner's greeting", ship, commanderName, checkFacts: false);
        }

        if (!hasModel)
        {
            return AsWritten(announcement, "no model", ship, commanderName, checkFacts: false);
        }

        if (FlavourBriefs.For(announcement, personalityEnabled, commanderName, fight?.Invoke(), location?.Invoke()) is not { } brief)
        {
            return AsWritten(announcement, "personality off", ship, commanderName, checkFacts: false);
        }

        if (brief.NeedsPersona && stockCoreAboard?.Invoke() == true)
        {
            return AsWritten(announcement, "stock core", ship, commanderName, checkFacts: false);
        }

        // Decided before any model call, so the as-written side makes none (#214).
        if (!chance.ShouldReword(announcement, rewordPercent))
        {
            return AsWritten(announcement, "roll", ship, commanderName, checkFacts: true);
        }

        var snapshot = ship.Value;

        using var budget = new CancellationTokenSource(IsNarration(announcement) ? NarrationBudget : Budget);

        var narration = IsNarration(announcement);
        FlavourCutOff? cutOff = null;

        // A narration cut off at the token limit keeps its complete sentences; any other line is dropped whole.
        async Task<FlavourReply> AskAsync(string instruction)
        {
            var asked = await ask(brief, instruction, budget.Token).ConfigureAwait(false);
            cutOff = asked.CutOff;

            return asked with { Line = narration ? asked.FullSentences : asked.Whole };
        }

        var reply = await AskAsync(brief.Instruction).ConfigureAwait(false);

        var said = await ContradictedClaims.SayableAsync(
            reply.Line,
            snapshot,
            async contradiction =>
                (await AskAsync($"{brief.Instruction} {contradiction.Correction}").ConfigureAwait(false)).Line,
            logger,
            announcement.Key,
            $"{brief.Speaker} {brief.Instruction}").ConfigureAwait(false);

        if (said is not null
            && string.Equals(announcement.Key, ContinuityCallout.Key, StringComparison.Ordinal)
            && !ContinuityCallout.OpensAsAGreeting(said))
        {
            said = null;
        }

        if (said is not null
            && StationNotices.Normalise(announcement.MessageKey) is { } notice
            && !StationNotices.Keeps(notice, announcement.OnFoot, said))
        {
            said = null;
        }

        if (said is not null
            && string.Equals(announcement.Key, IncomingMessages.AuthorityCannedKey, StringComparison.Ordinal)
            && !AuthorityLines.Keeps(announcement.Text, said))
        {
            said = null;
        }

        if (said is not null
            && announcement.Liaison is { } briefing
            && (briefing.Systems.Any(system => !said.Contains(system, StringComparison.OrdinalIgnoreCase))
                || (briefing.Page is { } page && !said.Contains(page, StringComparison.OrdinalIgnoreCase))))
        {
            said = null;
        }

        if (said is not null && announcement.Key.StartsWith(AmbientCallout.KeyPrefix, StringComparison.Ordinal))
        {
            said = await OtherHulls.SayableAsync(
                said,
                snapshot,
                async contradiction =>
                    (await AskAsync($"{brief.Instruction} {contradiction.Correction}").ConfigureAwait(false)).Line,
                logger,
                announcement.Key,
                $"{brief.Speaker} {brief.Instruction}").ConfigureAwait(false);
        }

        if (said is not null
            && announcement.Key.StartsWith(AmbientCallout.KeyPrefix, StringComparison.Ordinal)
            && (Squashed(said) == Squashed(announcement.Text) || Acknowledgements.IsBare(said)))
        {
            said = null;
        }

        string? figure = null;

        if (said is not null
            && string.Equals(announcement.Key, RecapCallout.Key, StringComparison.Ordinal)
            && RecapFigures.FirstInvented(announcement.Text, said) is { } invented)
        {
            said = null;
            figure = invented;
        }

        if (said is not null)
        {
            return announcement with { Text = said };
        }

        if (narration && cutOff is not null)
        {
            logger?.LogInformation("{Key} was not spoken: the reply was cut off {Where}.", announcement.Key, cutOff.Describe());
            return null;
        }

        var reason = figure is not null
            ? $"recap figure check: the reply added \"{figure}\""
            : cutOff is not null ? $"cut off {cutOff.Describe()}"
            : reply.Miss switch
        {
            FlavourMiss.None => "rejected",
            FlavourMiss.Cancelled => "timed out",
            FlavourMiss.NoModel => "no model",
            FlavourMiss.Away => "away",
            _ => reply.Message is { Length: > 0 } message ? $"failed: {message}" : "failed",
        };

        return AsWritten(announcement, reason, ship, commanderName, checkFacts: true);
    }

    private static string Squashed(string text) =>
        new([.. text.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant)]);

    /// <summary>
    /// The authored line, checked against the ship on the paths that asked a model, and wherever a
    /// carrier's authored line replaced Frontier's.
    /// </summary>
    private Announcement? AsWritten(
        Announcement announcement,
        string reason,
        Lazy<ShipFacts> ship,
        string? commanderName,
        bool checkFacts)
    {
        var written = CarrierOwnerLines.AsWritten(announcement, commanderName);

        if ((checkFacts || !ReferenceEquals(written, announcement))
            && ContradictedClaims.Sayable(written.Text, ship.Value, logger, announcement.Key) is null)
        {
            return null;
        }

        logger?.LogInformation("{Key} was spoken as written: {Reason}.", announcement.Key, reason);
        return written;
    }
}
