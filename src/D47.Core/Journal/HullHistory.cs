using D47.Core.Storage;
using Microsoft.Extensions.Logging;

namespace D47.Core.Journal;

/// <summary>
/// The hulls each Commander's journals show flown, redeemed, bought or sold, by journal symbol. Rebuilt from
/// the journals on every start and extended by live events; keeps no file. An erase removes nothing.
/// </summary>
public sealed class HullHistory(IFileSystem fileSystem, ILogger logger)
{
    private static readonly JournalLineFilter Reads = JournalLineFilter.Events(
        "Commander", "LoadGame", "ShipyardRedeem", "ShipRedeemed", "ShipyardBuy", "ShipyardNew", "ShipyardSell",
        "ShipyardSwap", "SellShipOnRebuy");

    private readonly Lock _gate = new();

    private readonly Dictionary<string, HashSet<string>> _hulls = new(StringComparer.Ordinal);

    private string _liveFid = string.Empty;

    private bool _historyFolded;

    /// <summary>Whether the journals older than this session have been folded in.</summary>
    public bool HistoryFolded
    {
        get
        {
            lock (_gate)
            {
                return _historyFolded;
            }
        }
    }

    /// <summary>Folds live events; a synchronous add with no I/O.</summary>
    public void Apply(IReadOnlyList<JournalEvent> events) =>
        JournalFold.Apply(_gate, events, e => Fold(e, ref _liveFid));

    /// <summary>Folds journal files oldest first, on the calling thread.</summary>
    public void FoldHistory(IReadOnlyList<string> files, CancellationToken cancellation = default)
    {
        JournalFold.Files(fileSystem, logger, files, "the hulls owned", Fold, cancellation);

        lock (_gate)
        {
            _historyFolded = true;
        }
    }

    /// <summary>Folds the lines of one journal file in order.</summary>
    public void Fold(IEnumerable<string> lines)
    {
        var events = JournalFold.Parse(lines, Reads.Matches, logger);
        var fid = string.Empty;

        JournalFold.Apply(_gate, events, e => Fold(e, ref fid));
    }

    /// <summary>Whether a journal of this Commander names the hull as theirs.</summary>
    public bool Contains(string fid, string symbol)
    {
        ArgumentNullException.ThrowIfNull(fid);
        ArgumentNullException.ThrowIfNull(symbol);

        lock (_gate)
        {
            return _hulls.TryGetValue(fid, out var hulls) && hulls.Contains(symbol);
        }
    }

    private void Fold(JournalEvent journalEvent, ref string fid)
    {
        switch (journalEvent.Kind)
        {
            case "Commander" or "LoadGame":
                if (journalEvent.String("FID") is { Length: > 0 } named)
                {
                    fid = named;
                }

                Add(fid, journalEvent.String("Ship"));
                return;

            case "ShipyardRedeem" or "ShipRedeemed" or "ShipyardNew" or "ShipyardSell" or "SellShipOnRebuy":
                Add(fid, journalEvent.String("ShipType"));
                return;

            case "ShipyardBuy" or "ShipyardSwap":
                Add(fid, journalEvent.String("ShipType"));
                Add(fid, journalEvent.String("StoreOldShip"));
                Add(fid, journalEvent.String("SellOldShip"));
                return;
        }
    }

    private void Add(string fid, string? symbol)
    {
        if (fid.Length == 0 || symbol is not { Length: > 0 })
        {
            return;
        }

        if (!_hulls.TryGetValue(fid, out var hulls))
        {
            hulls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            _hulls[fid] = hulls;
        }

        hulls.Add(symbol);
    }
}
