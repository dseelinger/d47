using System.Globalization;
using System.Text.Json;
using D47.Core.Storage;
using Microsoft.Extensions.Logging;

namespace D47.Core.Checklists;

/// <summary>What a proposal is asking to do.</summary>
public enum ProposalKind
{
    /// <summary>Add lines to a list.</summary>
    Add,

    /// <summary>Tick a line the Commander wrote.</summary>
    Complete,

    /// <summary>Un-tick one.</summary>
    Reopen,

    /// <summary>Take one off the list.</summary>
    Remove,

    /// <summary>Replace one plan's items in one scope — a revision, applied as a diff.</summary>
    Plan,

    /// <summary>Set the watch on a line the Commander wrote.</summary>
    Watch,
}

/// <summary>Something d47 would like to do to the Commander's checklist, waiting for them to agree.</summary>
public sealed record ChecklistProposal
{
    public required string Id { get; init; }

    public required string CommanderFid { get; init; }

    public required ProposalKind Kind { get; init; }

    /// <summary>What d47 would do, in the sentence the Commander is agreeing to.</summary>
    public required string Summary { get; init; }

    public ChecklistScope Scope { get; init; } = ChecklistScope.Universal;

    public ChecklistSource Source { get; init; } = ChecklistSource.Commander;

    /// <summary>The lines to add, or the plan's whole item set.</summary>
    public IReadOnlyList<ChecklistItem> Items { get; init; } = [];

    /// <summary>Which item a <see cref="ProposalKind.Complete"/> is about.</summary>
    public string? TargetKey { get; init; }

    /// <summary>The watch a <see cref="ProposalKind.Watch"/> would set; its <c>Since</c> is reset when accepted.</summary>
    public ChecklistWatch? Watch { get; init; }
}

/// <summary>
/// The proposals file — <c>data/checklist-proposals.json</c> — and the whole of the trust boundary this
/// phase turns on (Phase 17, "LLM Ship AI may propose that a checklist item is done").
/// </summary>
public sealed class ChecklistProposalStore(string path, IFileSystem files, ILogger<ChecklistProposalStore> logger)
{
    private readonly Lock _gate = new();

    private IReadOnlyList<ChecklistProposal> _pending = [];
    private IReadOnlyList<ChecklistProblem> _problems = [];
    private FileState? _stamp;

    public string Path => path;

    public event Action? Changed;

    /// <summary>A proposal was recorded, with the id it was assigned — the transcript's cue to show a card
    /// for it, whichever tool or arc raised it (#277).</summary>
    public event Action<ChecklistProposal>? Added;

    public IReadOnlyList<ChecklistProposal> Pending
    {
        get
        {
            lock (_gate)
            {
                return _pending;
            }
        }
    }

    public IReadOnlyList<ChecklistProblem> Problems
    {
        get
        {
            lock (_gate)
            {
                return _problems;
            }
        }
    }

    public IReadOnlyList<ChecklistProposal> PendingFor(string? fid) =>
        [.. Pending.Where(proposal => string.Equals(proposal.CommanderFid, fid ?? string.Empty, StringComparison.Ordinal))];

    public bool Poll()
    {
        FileState? written;

        try
        {
            written = files.Stat(path);

            if (written is null)
            {
                if (_stamp is null)
                {
                    return false;
                }

                lock (_gate)
                {
                    _pending = [];
                    _problems = [];
                    _stamp = null;
                }

                Changed?.Invoke();
                return true;
            }
        }
        catch (IOException ex)
        {
            logger.LogDebug(ex, "Could not stat the proposals file");
            return false;
        }

        if (written == _stamp)
        {
            return false;
        }

        Reload(written);
        Changed?.Invoke();
        return true;
    }

    /// <summary>Records a proposal.</summary>
    public string? Add(ChecklistProposal proposal)
    {
        Poll();

        var pending = Pending;

        if (pending.FirstOrDefault(waiting => Same(waiting, proposal)) is { } already)
        {
            return $"That is already waiting for you: {already.Summary}.";
        }

        if (pending.Count >= ChecklistLimits.MaxPendingProposals)
        {
            return $"There are already {pending.Count} proposals waiting. "
                   + "Accept or decline those first.";
        }

        var id = "p-" + Next(pending).ToString(CultureInfo.InvariantCulture);
        var recorded = proposal with { Id = id };

        Write([.. pending, recorded]);

        Added?.Invoke(recorded);

        return null;
    }

    /// <summary>Takes the proposals for one Commander off the file, leaving anybody else's alone.</summary>
    public IReadOnlyList<ChecklistProposal> Take(string? fid)
    {
        Poll();

        var mine = PendingFor(fid);

        if (mine.Count == 0)
        {
            return [];
        }

        Write([.. Pending.Except(mine)]);

        return mine;
    }

    /// <summary>Removes one proposal, whichever way it was answered.</summary>
    public ChecklistProposal? Take(string? fid, string id)
    {
        Poll();

        var found = PendingFor(fid)
            .FirstOrDefault(proposal => string.Equals(proposal.Id, id, StringComparison.OrdinalIgnoreCase));

        if (found is null)
        {
            return null;
        }

        Write([.. Pending.Where(proposal => !ReferenceEquals(proposal, found))]);

        return found;
    }

    public void Write(IReadOnlyList<ChecklistProposal> proposals)
    {
        files.WriteText(
            path,
            JsonSerializer.Serialize(new ProposalFile { Proposals = [.. proposals] }, ChecklistStore.Json));

        _stamp = null;
        Poll();
    }

    /// <summary>Whether two proposals are the same request.</summary>
    private static bool Same(ChecklistProposal waiting, ChecklistProposal wanted) =>
        waiting.Kind == wanted.Kind
        && string.Equals(waiting.CommanderFid, wanted.CommanderFid, StringComparison.Ordinal)
        && waiting.Scope.Same(wanted.Scope)
        && string.Equals(waiting.TargetKey ?? string.Empty, wanted.TargetKey ?? string.Empty, StringComparison.OrdinalIgnoreCase)
        && waiting.Items.Select(item => item.Text).SequenceEqual(
            wanted.Items.Select(item => item.Text),
            StringComparer.OrdinalIgnoreCase)
        && SameCondition(waiting.Watch, wanted.Watch)
        && waiting.Items.Select(item => item.Watch).Zip(wanted.Items.Select(item => item.Watch))
            .All(pair => SameCondition(pair.First, pair.Second));

    private static bool SameCondition(ChecklistWatch? one, ChecklistWatch? other) =>
        one is null || other is null
            ? one is null && other is null
            : one.Kind == other.Kind
              && SameName(one.Subject, other.Subject, system: one.Kind is ChecklistWatchKind.Arrive or ChecklistWatchKind.PrimaryPort)
              && SameName(one.Place, other.Place, system: one.Kind == ChecklistWatchKind.Dock)
              && one.Quantity == other.Quantity;

    private static bool SameName(string? one, string? other, bool system) =>
        system
            ? string.Equals(ChecklistKeys.SystemName(one), ChecklistKeys.SystemName(other), StringComparison.Ordinal)
            : string.Equals(ChecklistKeys.Compact(one), ChecklistKeys.Compact(other), StringComparison.Ordinal);

    private static int Next(IEnumerable<ChecklistProposal> pending)
    {
        var taken = pending
            .Select(proposal => proposal.Id.StartsWith("p-", StringComparison.OrdinalIgnoreCase)
                                && int.TryParse(proposal.Id[2..], CultureInfo.InvariantCulture, out var number)
                ? number
                : 0)
            .ToHashSet();

        var next = 1;

        while (taken.Contains(next))
        {
            next++;
        }

        return next;
    }

    private void Reload(FileState? written)
    {
        ProposalFile? file;

        try
        {
            var text = files.ReadText(path) ?? throw new IOException("The proposals file is gone.");

            file = JsonSerializer.Deserialize<ProposalFile>(text, ChecklistStore.Json);
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            lock (_gate)
            {
                _pending = [];
                _problems = [new ChecklistProblem(System.IO.Path.GetFileName(path), ex.Message)];
                _stamp = written;
            }

            logger.LogWarning(ex, "The checklist proposals file could not be read");
            return;
        }

        var accepted = new List<ChecklistProposal>();
        var problems = new List<ChecklistProblem>();

        foreach (var proposal in file?.Proposals ?? [])
        {
            if (Problem(proposal) is { } reason)
            {
                problems.Add(new ChecklistProblem(proposal?.Summary ?? "a proposal", reason));
                continue;
            }

            accepted.Add(proposal);
        }

        lock (_gate)
        {
            _pending = accepted;
            _problems = problems;
            _stamp = written;
        }

        logger.LogInformation(
            "Loaded {Count} checklist proposals from {Path} ({Problems} refused)",
            accepted.Count,
            path,
            problems.Count);
    }

    /// <summary>
    /// A proposal is checked exactly as hard as the list it wants to change — every item it carries
    /// goes through <see cref="ChecklistValidation"/>.
    /// </summary>
    private static string? Problem(ChecklistProposal? proposal)
    {
        if (proposal is null)
        {
            return "The proposal could not be read at all.";
        }

        if (string.IsNullOrWhiteSpace(proposal.Id))
        {
            return "It has no id, so nothing can accept or decline it.";
        }

        if (string.IsNullOrWhiteSpace(proposal.Summary))
        {
            return "It does not say what it would do.";
        }

        if (proposal.Summary.Length > ChecklistLimits.MaxTextLength)
        {
            return $"It is {proposal.Summary.Length} characters; the most is {ChecklistLimits.MaxTextLength}.";
        }

        var aboutOneItem = proposal.Kind
            is ProposalKind.Complete or ProposalKind.Reopen or ProposalKind.Remove or ProposalKind.Watch;

        if (aboutOneItem && string.IsNullOrWhiteSpace(proposal.TargetKey))
        {
            return "It proposes changing something and does not say what.";
        }

        if (proposal.Kind == ProposalKind.Watch)
        {
            if (proposal.Watch is not { } watch)
            {
                return "It proposes a watch and does not say what for.";
            }

            if (ChecklistValidation.WatchProblem(proposal.Summary, ChecklistItemKind.Authored, watch) is { } bad)
            {
                return bad;
            }
        }

        if (!aboutOneItem && proposal.Items.Count == 0)
        {
            return "It proposes adding nothing.";
        }

        foreach (var item in proposal.Items)
        {
            if (ChecklistValidation.Problem(item) is { } reason)
            {
                return reason;
            }
        }

        return null;
    }

    private sealed class ProposalFile
    {
        public List<ChecklistProposal> Proposals { get; set; } = [];
    }
}
