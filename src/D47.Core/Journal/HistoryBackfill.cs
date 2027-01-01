using System.Diagnostics;
using D47.Core.Listening;
using D47.Core.Storage;
using Microsoft.Extensions.Logging;

namespace D47.Core.Journal;

/// <summary>How far the walk over older journals has got (#148).</summary>
public enum HistoryState
{
    /// <summary>Not started.</summary>
    Pending,

    /// <summary>Walking.</summary>
    Running,

    /// <summary>Finished; the eight dictionaries are there.</summary>
    Done,

    /// <summary>Threw; the eight dictionaries are not there and never will be.</summary>
    Failed,

    /// <summary>Told to stop part-way; the eight dictionaries are not there and never will be.</summary>
    Stopped,
}

/// <summary>
/// The folds over journals d47 was not running for, run together and off the startup path. Owns no
/// thread: a caller runs <see cref="Run"/> on whichever one it wants the walk on (#148).
/// </summary>
public sealed class HistoryBackfill
{
    private readonly Stopwatch _elapsed = new();

    private int _saidAtSecond = -1;

    /// <summary>The journal folder to walk.</summary>
    public required string Directory { get; init; }

    public required IFileSystem FileSystem { get; init; }

    public required ILoggerFactory Loggers { get; init; }

    /// <summary>What the loadout file already holds, and how far it has been folded.</summary>
    public LoadoutStore? LoadoutFile { get; init; }

    /// <summary>
    /// The owned ships the Commander's builds name, which the loadout walk looks further back for when it
    /// has not found them (#475).
    /// </summary>
    public Func<IReadOnlyCollection<(string Fid, int ShipId)>>? WantedShips { get; init; }

    /// <summary>The same for suits and weapons (#294).</summary>
    public KitStore? KitFile { get; init; }

    /// <summary>The same for the names, and where this walk's result is written back.</summary>
    public HeardNamesStore? NameFile { get; init; }

    /// <summary>The unsold organic data, which the walk folds into rather than returning (#526).</summary>
    public ExobiologyLedger? Exobiology { get; init; }

    /// <summary>The unsold mapped bodies, folded the same way (#527).</summary>
    public CartographyLedger? Cartography { get; init; }

    /// <summary>The unpaid fines and bounties, folded the same way (#639).</summary>
    public OutstandingCrimes? Crimes { get; init; }

    /// <summary>When each activity was last done, folded the same way (#585).</summary>
    public D47.Core.Activities.ActivityLedger? Activities { get; init; }

    /// <summary>The mission results and promotions Elite also sends as mail, folded the same way (#618).</summary>
    public MailLedger? Mail { get; init; }

    /// <summary>The scanned FSS signals, folded the same way.</summary>
    public SignalSightings? Signals { get; init; }

    /// <summary>The material trader types from the Commander's trades, folded the same way.</summary>
    public TraderSightings? Traders { get; init; }

    /// <summary>The Commanders met, folded the same way.</summary>
    public CommanderLog? MetCommanders { get; init; }

    /// <summary>When each Commander last erased, folded the same way.</summary>
    public CommanderErases? Erases { get; init; }

    /// <summary>Each Commander's arrivals, folded the same way.</summary>
    public TravelLog? Travel { get; init; }

    /// <summary>The systems each Commander has found whole, folded the same way.</summary>
    public FullyFoundSystems? FullyFound { get; init; }

    /// <summary>The hulls each Commander has had, folded the same way.</summary>
    public HullHistory? Hulls { get; init; }

    /// <summary>Which journals hold each Commander's scans of each system, folded the same way.</summary>
    public OwnScanIndex? OwnScans { get; init; }

    /// <summary>Times one fold, where the caller measures the steps of startup.</summary>
    public Func<string, IDisposable>? Step { get; init; }

    /// <summary>Stamps the watermark the names write back.</summary>
    public Func<DateTimeOffset> Now { get; init; } = () => DateTimeOffset.Now;

    /// <summary>Raised on the thread <see cref="Run"/> is on, at most once a second while it walks.</summary>
    public event Action? Changed;

    public HistoryState State { get; private set; } = HistoryState.Pending;

    /// <summary>How long the walk has been going, or took.</summary>
    public TimeSpan Elapsed => _elapsed.Elapsed;

    /// <summary>Why the walk failed, or null.</summary>
    public string? Failure { get; private set; }

    /// <summary>Whether the walk has yet to produce an answer, one way or the other.</summary>
    public bool Pending => State is HistoryState.Pending or HistoryState.Running;

    public IReadOnlyDictionary<string, FleetRegistry>? Fleets { get; private set; }

    /// <summary>Each Commander's last known location.</summary>
    public IReadOnlyDictionary<string, JournalLocation>? Locations { get; private set; }

    public IReadOnlyDictionary<string, ShipLoadouts>? Loadouts { get; private set; }

    public IReadOnlyDictionary<string, OwnedKit>? Kits { get; private set; }

    public IReadOnlyDictionary<string, CarrierState>? Carriers { get; private set; }

    public IReadOnlyDictionary<string, MissionBoard>? Missions { get; private set; }

    /// <summary>Each Commander's construction sites, without contributions (#798).</summary>
    public IReadOnlyDictionary<string, ColonisationSites>? Colonisation { get; private set; }

    public IReadOnlyDictionary<string, SpokenNames>? Names { get; private set; }

    public IReadOnlyDictionary<string, UnlockEvidence>? Evidence { get; private set; }

    /// <summary>Each Commander's last engineer standings.</summary>
    public IReadOnlyDictionary<string, EngineerProgressState>? Engineers { get; private set; }

    /// <summary>Each Commander's tech broker unlocks.</summary>
    public IReadOnlyDictionary<string, TechBrokerUnlocks>? TechBroker { get; private set; }

    /// <summary>Each Commander's squadron faction sightings.</summary>
    public IReadOnlyDictionary<string, SquadronFactionSightings>? SquadronFactions { get; private set; }

    /// <summary>Each Commander found in the journals, by Frontier id.</summary>
    public IReadOnlyDictionary<string, CommanderSighting>? Commanders { get; private set; }

    /// <summary>How many journal files the Commander walk examined; zero until it is done.</summary>
    public int CommanderFilesExamined { get; private set; }

    /// <summary>Each Commander's finished mining runs that refined something, oldest first (#610).</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<MiningRun>>? MiningRuns { get; private set; }

    /// <summary>Each Commander's surface mining sites.</summary>
    public IReadOnlyDictionary<string, SurfaceMiningSites>? SurfaceMining { get; private set; }

    /// <summary>Each Commander's bodies with biological signals.</summary>
    public IReadOnlyDictionary<string, BiologyBodies>? Biology { get; private set; }

    /// <summary>Each Commander's merits for their Power over the last two weeks.</summary>
    public IReadOnlyDictionary<string, PowerplayCycleMerits>? CycleMerits { get; private set; }

    /// <summary>Each Commander's BGS work over the last week.</summary>
    public IReadOnlyDictionary<string, BgsWork>? BgsWork { get; private set; }

    /// <summary>Each Commander's system factions and conflicts over the last week.</summary>
    public IReadOnlyDictionary<string, SystemStandings>? Standings { get; private set; }

    /// <summary>Each Commander's kills.</summary>
    public IReadOnlyDictionary<string, CombatRecord>? Combat { get; private set; }

    /// <summary>Each Commander's credit transactions.</summary>
    public IReadOnlyDictionary<string, CreditLedger>? CreditLedgers { get; private set; }

    /// <summary>Each Commander's codex entries.</summary>
    public IReadOnlyDictionary<string, CodexLedger>? CodexLedgers { get; private set; }

    /// <summary>Each Commander's hired pilots, folded over every journal.</summary>
    public IReadOnlyDictionary<string, ShipCrew>? Crews { get; private set; }

    /// <summary>Each Commander's fighter hangar contents per hull, folded over every journal.</summary>
    public IReadOnlyDictionary<string, ShipHangars>? Hangars { get; private set; }

    /// <summary>The credits each Commander's newest LoadGame reported.</summary>
    public IReadOnlyDictionary<string, long>? Credits { get; private set; }

    /// <summary>
    /// Walks the five, in order, on the calling thread. A second call does nothing: the answer is wanted
    /// once. Cancelling stops it at the next journal file and leaves it <see cref="HistoryState.Stopped"/>,
    /// so a caller shutting down can wait for it before closing what it logs and writes through (#148).
    /// </summary>
    public void Run(CancellationToken cancellation = default)
    {
        if (State is not HistoryState.Pending)
        {
            return;
        }

        State = HistoryState.Running;
        _elapsed.Start();
        Changed?.Invoke();

        try
        {
            // The order the restore hooks read them in.
            Fleets = Timed(
                "fleet backfill",
                () => FleetBackfill.FromHistory(
                    FileSystem,
                    Directory,
                    Loggers.CreateLogger(nameof(FleetBackfill)),
                    cancellation));

            Locations = Timed(
                "location backfill",
                () => LocationBackfill.FromHistory(
                    FileSystem,
                    Files(),
                    Loggers.CreateLogger(nameof(LocationBackfill)),
                    cancellation));

            Loadouts = Timed(
                "loadout backfill",
                () => LoadoutBackfill.FromHistory(
                    FileSystem,
                    Directory,
                    Loggers.CreateLogger(nameof(LoadoutBackfill)),
                    LoadoutFile?.All,
                    LoadoutFile?.FoldedThrough,
                    WantedShips?.Invoke(),
                    cancellation));

            Kits = Timed(
                "kit backfill",
                () => KitBackfill.FromHistory(
                    FileSystem,
                    Directory,
                    Loggers.CreateLogger(nameof(KitBackfill)),
                    KitFile?.All,
                    KitFile?.FoldedThrough,
                    cancellation));

            Carriers = Timed(
                "carrier backfill",
                () => CarrierBackfill.FromHistory(
                    FileSystem,
                    Directory,
                    Loggers.CreateLogger(nameof(CarrierBackfill)),
                    cancellation));

            Missions = Timed(
                "mission backfill",
                () => MissionBackfill.FromHistory(
                    FileSystem,
                    Directory,
                    Loggers.CreateLogger(nameof(MissionBackfill)),
                    cancellation));

            Colonisation = Timed(
                "colonisation backfill",
                () => ColonisationBackfill.FromHistory(
                    FileSystem,
                    Files(),
                    Loggers.CreateLogger(nameof(ColonisationBackfill)),
                    cancellation));

            Names = Timed("spoken names", () => MineNames(cancellation));

            Evidence = Timed(
                "unlock evidence backfill",
                () => UnlockEvidenceBackfill.FromHistory(
                    FileSystem,
                    Directory,
                    Loggers.CreateLogger(nameof(UnlockEvidenceBackfill)),
                    cancellation));

            Engineers = Timed(
                "engineer progress backfill",
                () => EngineerProgressBackfill.FromHistory(
                    FileSystem,
                    Files(),
                    Loggers.CreateLogger(nameof(EngineerProgressBackfill)),
                    cancellation));

            SquadronFactions = Timed(
                "squadron faction backfill",
                () => SquadronFactionBackfill.FromHistory(
                    FileSystem,
                    Files(),
                    Loggers.CreateLogger(nameof(SquadronFactionBackfill)),
                    cancellation));

            TechBroker = Timed(
                "tech broker backfill",
                () => TechBrokerBackfill.FromHistory(
                    FileSystem,
                    Files(),
                    Loggers.CreateLogger(nameof(TechBrokerBackfill)),
                    cancellation));

            Commanders = Timed(
                "commander backfill",
                () =>
                {
                    var (sightings, examined) = CommanderBackfill.FromHistory(
                        FileSystem,
                        Files(),
                        Loggers.CreateLogger(nameof(CommanderBackfill)),
                        cancellation);

                    CommanderFilesExamined = examined;
                    return sightings;
                });

            MiningRuns = Timed(
                "mining backfill",
                () => MiningBackfill.FromHistory(
                    FileSystem,
                    Files(),
                    Loggers.CreateLogger(nameof(MiningBackfill)),
                    cancellation));

            SurfaceMining = Timed(
                "surface mining backfill",
                () => SurfaceMiningBackfill.FromHistory(
                    FileSystem,
                    Files(),
                    Loggers.CreateLogger(nameof(SurfaceMiningBackfill)),
                    cancellation));

            Biology = Timed(
                "biology backfill",
                () => BiologyBodiesBackfill.FromHistory(
                    FileSystem,
                    Files(),
                    Loggers.CreateLogger(nameof(BiologyBodiesBackfill)),
                    cancellation));

            CycleMerits = Timed(
                "powerplay cycle backfill",
                () => PowerplayCycleBackfill.FromHistory(
                    FileSystem,
                    Files(),
                    Loggers.CreateLogger(nameof(PowerplayCycleBackfill)),
                    cancellation));

            BgsWork = Timed(
                "bgs work backfill",
                () => BgsWorkBackfill.FromHistory(
                    FileSystem,
                    Files(),
                    Loggers.CreateLogger(nameof(BgsWorkBackfill)),
                    cancellation));

            Standings = Timed(
                "system standings backfill",
                () => SystemStandingsBackfill.FromHistory(
                    FileSystem,
                    Files(),
                    Loggers.CreateLogger(nameof(SystemStandingsBackfill)),
                    cancellation));

            Combat = Timed(
                "combat backfill",
                () => CombatBackfill.FromHistory(
                    FileSystem,
                    Files(),
                    Loggers.CreateLogger(nameof(CombatBackfill)),
                    cancellation));

            CreditLedgers = Timed(
                "credit ledger backfill",
                () => CreditLedgerBackfill.FromHistory(
                    FileSystem,
                    Files(),
                    Loggers.CreateLogger(nameof(CreditLedgerBackfill)),
                    cancellation));

            CodexLedgers = Timed(
                "codex ledger backfill",
                () => CodexLedgerBackfill.FromHistory(
                    FileSystem,
                    Files(),
                    Loggers.CreateLogger(nameof(CodexLedgerBackfill)),
                    cancellation));

            Crews = Timed(
                "crew backfill",
                () => CrewBackfill.FromHistory(
                    FileSystem,
                    Files(),
                    Loggers.CreateLogger(nameof(CrewBackfill)),
                    cancellation));

            Hangars = Timed(
                "hangar backfill",
                () => HangarBackfill.FromHistory(
                    FileSystem,
                    Files(),
                    Loggers.CreateLogger(nameof(HangarBackfill)),
                    cancellation));

            Credits = Timed(
                "credits backfill",
                () => CreditsBackfill.FromHistory(
                    FileSystem,
                    Files(),
                    Loggers.CreateLogger(nameof(CreditsBackfill)),
                    cancellation));

            if (Exobiology is { } exobiology)
            {
                Timed("exobiology backfill", () =>
                {
                    exobiology.FoldHistory(Files(), cancellation);
                    return true;
                });
            }

            if (Cartography is { } cartography)
            {
                Timed("cartography backfill", () =>
                {
                    cartography.FoldHistory(Files(), cancellation);
                    return true;
                });
            }

            if (Crimes is { } crimes)
            {
                Timed("crime backfill", () =>
                {
                    crimes.FoldHistory(Files(), cancellation);
                    return true;
                });
            }

            if (Activities is { } activities)
            {
                Timed("activity backfill", () =>
                {
                    activities.FoldHistory(Files(), cancellation);
                    return true;
                });
            }

            if (Mail is { } mail)
            {
                Timed("mail backfill", () =>
                {
                    mail.FoldHistory(Files(), cancellation);
                    return true;
                });
            }

            if (Signals is { } signals)
            {
                Timed("signal backfill", () =>
                {
                    signals.FoldHistory(Files(), cancellation);
                    return true;
                });
            }

            if (Traders is { } traders)
            {
                Timed("trader type backfill", () =>
                {
                    traders.FoldHistory(Files(), cancellation);
                    return true;
                });
            }

            if (Erases is { } erases)
            {
                Timed("commander erase backfill", () =>
                {
                    erases.FoldHistory(Files(), cancellation);
                    return true;
                });
            }

            if (MetCommanders is { } commanders)
            {
                Timed("commander log backfill", () =>
                {
                    commanders.FoldHistory(Files(), cancellation);
                    return true;
                });
            }

            if (Travel is { } travel)
            {
                Timed("travel backfill", () =>
                {
                    travel.FoldHistory(Files(), cancellation);
                    return true;
                });
            }

            if (FullyFound is { } fullyFound)
            {
                Timed("fully found systems backfill", () =>
                {
                    fullyFound.FoldHistory(Files(), cancellation);
                    return true;
                });
            }

            if (Hulls is { } hulls)
            {
                Timed("hull history backfill", () =>
                {
                    hulls.FoldHistory(Files(), cancellation);
                    return true;
                });
            }

            if (OwnScans is { } ownScans)
            {
                Timed("own scan backfill", () =>
                {
                    ownScans.FoldHistory(Files(), cancellation);
                    return true;
                });
            }

            State = HistoryState.Done;
        }
        catch (OperationCanceledException)
        {
            // Told to stop, which is not a failure: the caller is shutting down and nothing will read the
            // answer.
            State = HistoryState.Stopped;
        }
        catch (Exception ex)
        {
            Failure = ex.Message;
            State = HistoryState.Failed;

            Loggers.CreateLogger<HistoryBackfill>()
                .LogError(ex, "Reading the journal history failed; nothing older than this session is restored");
        }
        finally
        {
            _elapsed.Stop();
            Changed?.Invoke();
        }
    }

    private IReadOnlyDictionary<string, SpokenNames> MineNames(CancellationToken cancellation)
    {
        var found = SpokenNameMiner.FromHistory(
            FileSystem,
            Directory,
            Loggers.CreateLogger(nameof(SpokenNameMiner)),
            NameFile?.All.ToDictionary(entry => entry.Key, entry => entry.Value.Names, StringComparer.Ordinal),
            NameFile?.FoldedThrough,
            new Ticking(this),
            cancellation);

        // Written straight back, so the expensive first walk happens once rather than at every start until
        // something else prompts a save.
        NameFile?.RememberNames(found, Now());

        return found;
    }

    private IReadOnlyList<string> Files() =>
        [.. JournalFolder.Ordered(FileSystem, Directory)];

    private T Timed<T>(string name, Func<T> fold)
    {
        if (Step is null)
        {
            return fold();
        }

        using (Step(name))
        {
            return fold();
        }
    }

    /// <summary>
    /// Raises <see cref="Changed"/> when the second a reader would display changes, which is as often as
    /// the panel's line needs rewriting.
    /// </summary>
    private sealed class Ticking(HistoryBackfill backfill) : IProgress<double>
    {
        public void Report(double value)
        {
            var second = (int)backfill._elapsed.Elapsed.TotalSeconds;

            if (second == backfill._saidAtSecond)
            {
                return;
            }

            backfill._saidAtSecond = second;
            backfill.Changed?.Invoke();
        }
    }
}
