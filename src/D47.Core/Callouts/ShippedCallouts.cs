using D47.Core.Adventures;
using D47.Core.Campaigns;
using D47.Core.Checklists;
using D47.Core.Configuration;
using D47.Core.Conversation;
using D47.Core.Journal;
using D47.Core.Knowledge;
using D47.Core.Lore;
using D47.Core.Mining;
using D47.Core.Persona;
using D47.Core.Reminders;
using D47.Core.Stories;
using Microsoft.Extensions.Logging;

namespace D47.Core.Callouts;

/// <summary>The callouts d47 ships with, in the order they are examined.</summary>
public static class ShippedCallouts
{
    /// <summary>What the shipped callouts read from.</summary>
    public sealed record Sources
    {
        public required SettingsService Settings { get; init; }

        /// <summary>Where invented chatter's rotation starts, so each launch differs.</summary>
        public int ChatterVariantOffset { get; init; }

        public required ILoggerFactory Loggers { get; init; }

        public required ChecklistService Checklists { get; init; }

        public required LoreBook Lore { get; init; }

        public required LoreVisits LoreVisits { get; init; }

        public required AdventureBook Adventures { get; init; }

        public required ViewStateStore ViewState { get; init; }

        public required CommodityLedger Ledger { get; init; }

        public required CommunityGoalSearch CommunityGoal { get; init; }

        public required GameStateStore GameState { get; init; }

        public required CommanderLog CommanderLog { get; init; }

        public required HullHistory Hulls { get; init; }

        public required ExobiologyLedger Exobiology { get; init; }

        public required CartographyLedger Cartography { get; init; }

        /// <summary>The FSS signals scanned, or null where nothing keeps them.</summary>
        public SignalSightings? Signals { get; init; }

        public required OutstandingCrimes Crimes { get; init; }

        public required NearbyFight Fight { get; init; }

        public required SceneTracker Scenes { get; init; }

        public required HandInOffer HandInOffer { get; init; }

        public NeutronOffer? NeutronOffer { get; init; }

        public PassengerStopOffer? PassengerStop { get; init; }

        public MissionStopOffer? MissionStop { get; init; }

        public required MarketBook MarketBook { get; init; }

        public required RoutePlanBook PlanBook { get; init; }

        public required ExpeditionBook Expeditions { get; init; }

        public required StoryClueCallout StoryClue { get; init; }

        public required StoryReactionCallout StoryReaction { get; init; }

        public required JournalReminderStore JournalReminders { get; init; }

        public required StandingWarnings StandingWarnings { get; init; }

        public required GuardianLogStore GuardianLogs { get; init; }

        public required MiningTargetStore MiningTargets { get; init; }

        public required FriendRoster Friends { get; init; }

        /// <summary>Whether a Commander's reached beats wait behind a story opening that must be said first.</summary>
        public required Func<string?, bool> StoryOpening { get; init; }

        /// <summary>The certain conflicts between d47's bindings and Elite's, or null until both have been read.</summary>
        public Func<IReadOnlyList<D47.Core.Input.BindingConflict>?> BindingConflicts { get; init; } = () => null;

        /// <summary>The controllers the running Elite could not find, or null.</summary>
        public Func<D47.Core.Input.MissingControllers?> MissingControllers { get; init; } = () => null;

        /// <summary>Elite's change from the Commander's preset to a shipped one while it is in effect, or null.</summary>
        public Func<D47.Core.Input.PresetFallback?> PresetFallback { get; init; } = () => null;

        /// <summary>The kind of material trader at a MarketID, or null when it is not known.</summary>
        public required Func<long, string?> TraderType { get; init; }
    }

    /// <summary>What the shipped callouts are connected to once the services they call exist.</summary>
    public sealed record Services
    {
        public required SettingsService Settings { get; init; }

        public required IGalaxyService Galaxy { get; init; }

        public required ITradePlanService Trade { get; init; }

        /// <summary>The galaxy record, or null while there is none.</summary>
        public Func<IStarSystemService?> StarSystems { get; init; } = () => null;

        /// <summary>Whether the shown Commander's visited-systems file lists a system; reads the file, so never on the tick.</summary>
        public Func<long, bool> Visited { get; init; } = _ => false;

        /// <summary>The service for earlier biology finds, or null while that setting is off.</summary>
        public Func<ICommunityBiology?> CommunityBiology { get; init; } = () => null;

        /// <summary>The earlier finds already fetched, shared with the earlier finds tool.</summary>
        public EarlierFinds EarlierFinds { get; init; } = new();

        /// <summary>The surveyed biology already fetched.</summary>
        public SurveyedBiology SurveyedBiology { get; init; } = new();

        public required Func<bool> StoryRunning { get; init; }

        public required StoryMissionAsides StoryAsides { get; init; }

        public required Func<bool> StockCoreAboard { get; init; }

        /// <summary>Who gives a chapter's ship clue, as <see cref="D47.Core.Adventures.AdventureCallout.ShipClueSpeaker"/>.</summary>
        public required Func<string?, D47.Core.Adventures.AdventureStanding, int?, string?> ShipClueSpeaker { get; init; }

        /// <summary>The time of the last BGS tick, or null.</summary>
        public required Func<DateTimeOffset?> BgsLastTick { get; init; }

        /// <summary>The shown Commander's campaign faction, or null.</summary>
        public Func<string?> CampaignFaction { get; init; } = () => null;

        /// <summary>The campaigns, or null where there are none.</summary>
        public CampaignStore? Campaigns { get; init; }

        /// <summary>The shown Commander's campaign report and fronts, or null.</summary>
        public Func<CampaignFrontsSnapshot?> CampaignFronts { get; init; } = () => null;

        /// <summary>The campaign front proposed while none is chosen, or null.</summary>
        public Func<FrontProposal?> CampaignProposal { get; init; } = () => null;

        /// <summary>The campaign Liaison's voice for a faction, or null.</summary>
        public Func<string, PinnedVoice?> LiaisonVoice { get; init; } = _ => null;

        /// <summary>The order each Commander has taken, or null.</summary>
        public D47.Core.Powerplay.PowerplayOrderStore? PowerplayOrderStore { get; init; }

        public D47.Core.Powerplay.PowerplayAssignmentStore? PowerplayAssignments { get; init; }

        /// <summary>The pledged Power's ranked orders, or null.</summary>
        public Func<D47.Core.Powerplay.PowerplayOrdersSnapshot?> PowerplayOrders { get; init; } = () => null;

        /// <summary>The handler's voice for a Power, or null.</summary>
        public Func<string, PinnedVoice?> HandlerVoice { get; init; } = _ => null;

        /// <summary>The campaign Nemesis's voice for a rival and the campaign faction, or null.</summary>
        public Func<string, string, PinnedVoice?> NemesisVoice { get; init; } = (_, _) => null;

        public Func<string, string, string, PinnedVoice?> InformantVoice { get; init; } = (_, _, _) => null;

        /// <summary>A councillor's or defector's voice for a name, the campaign faction and the names voiced before it, or null.</summary>
        public Func<string, string, IReadOnlyList<string>, PinnedVoice?> PoliticsVoice { get; init; } = (_, _, _) => null;

        /// <summary>The GalNet articles that arrived in the last poll, newest first.</summary>
        public Func<IReadOnlyList<GalNetArticle>> GalNetArrived { get; init; } = () => [];

        /// <summary>The server state to announce after the last poll, or null.</summary>
        public Func<GameServerState?> ServerStatusAnnounce { get; init; } = () => null;

        /// <summary>The lines background watches made ready in the last poll.</summary>
        public Func<IReadOnlyList<D47.Core.Watches.WatchNotice>> WatchesReady { get; init; } = () => [];

        /// <summary>
        /// The recap line for the session that started before the instant given, with whether Elite is running,
        /// or null; reads journal files.
        /// </summary>
        public required Func<DateTimeOffset, bool, string?> ComposeRecap { get; init; }

        /// <summary>Runs work off the tick; <see cref="ComposeRecap"/> is called through it.</summary>
        public Action<Action> Dispatch { get; init; } = work => _ = Task.Run(work);
    }

    /// <summary>Builds the shipped catalogue and applies the current callout settings to it.</summary>
    public static CalloutEngine Build(Sources sources, DateTimeOffset now)
    {
        var settings = sources.Settings;
        var loggers = sources.Loggers;
        var gameState = sources.GameState;

        var sceneCallout = new SceneCallout(sources.Scenes);
        var surveyedBiology = new SurveyedBiologyCallout(loggers.CreateLogger<SurveyedBiologyCallout>());
        var tradingMode = new TradingModeCallout(loggers.CreateLogger<TradingModeCallout>());
        var biology = new BiologyCallout { AlreadySaid = surveyedBiology.Reported };
        surveyedBiology.AlreadySaid = biology.Named;

        var engine = new CalloutEngine(loggers.CreateLogger<CalloutEngine>())
            .Add(new DangerCallout())

            // Above everything except danger itself (Phase 15).
            .Add(new AnnouncedAttackCallout())
            .Add(new KillCallout())
            .Add(new MetBeforeCallout(sources.CommanderLog))
            .Add(new TargetBountyCallout())
            .Add(new FuelCallout(loggers.CreateLogger<FuelCallout>()))
            .Add(new FuelReachCallout(loggers.CreateLogger<FuelReachCallout>()))
            .Add(new RebuyCallout())
            .Add(new FighterBayCrewCallout(loggers.CreateLogger<FighterBayCrewCallout>()))
            .Add(new PowerOverdrawCallout
            {
                SaidFor = ship => sources.ViewState.Load().PowerOverdrawSaid.GetValueOrDefault(ship),
                RememberSaid = (ship, loadout) =>
                {
                    var view = sources.ViewState.Load();
                    sources.ViewState.Save(view with
                    {
                        PowerOverdrawSaid = new Dictionary<string, string>(view.PowerOverdrawSaid) { [ship] = loadout },
                    });
                },
            })
            .Add(new RouteCallout(loggers.CreateLogger<RouteCallout>()) { Offer = sources.NeutronOffer, PassengerStop = sources.PassengerStop, MissionStop = sources.MissionStop })
            .Add(new CompanionStarCallout(loggers.CreateLogger<CompanionStarCallout>()))
            .Add(new LongJumpCallout())
            .Add(new ArrivalCallout())
            .Add(new CriminalSystemCallout())
            .Add(new ExpeditionStopCallout(sources.Expeditions))

            // Capacity comes from the derived grade table.
            .Add(new MaterialMilestoneCallout { Capacity = MaterialGrades.CapacityOf })
            .Add(new PromotionCallout())

            // Phase 40, and the same capacity for the opposite purpose: the milestone callout needs it to
            // work out how far along a stock is, and this one needs it to say nothing about a stock that is
            // finished.
            .Add(new EmissionCallout(loggers.CreateLogger<EmissionCallout>())
            {
                Capacity = MaterialGrades.CapacityOf,
            })

            // Phase 41.
            .Add(new LimpetCallout(loggers.CreateLogger<LimpetCallout>()))
            .Add(new MaterialTraderCallout { TraderType = sources.TraderType })

            // Phase 11.
            .Add(new CarrierCallout())
            .Add(new CarrierFuelCallout { Plan = () => sources.PlanBook.Last(D47.Core.Knowledge.RoutePlanKind.Carrier), Warnings = sources.StandingWarnings })
            .Add(new ShipTransferCallout())
            .Add(new CarrierUpkeepCallout { Warnings = sources.StandingWarnings })
            .Add(new CarrierPayrollCallout
            {
                LastSaidWeek = () => sources.ViewState.Load().CarrierPayrollSaidFor,
                RememberSaidWeek = week => sources.ViewState.Save(sources.ViewState.Load() with { CarrierPayrollSaidFor = week }),
            })

            .Add(new MissionCallout { Offer = sources.HandInOffer, Markets = sources.MarketBook, Log = loggers.CreateLogger<MissionCallout>() })

            // Phase 17.
            .Add(new SamplingCallout { Ledger = sources.Exobiology })
            .Add(new SamplingRangeCallout())
            .Add(new AbandonedSamplesCallout())
            .Add(new UnfinishedSamplesCallout())
            .Add(new DiscoveryCallout())
            .Add(new OrganicsStarCallout())
            .Add(new UnrecordedTargetCallout(loggers.CreateLogger<UnrecordedTargetCallout>()))
            .Add(new FootfallCallout())
            .Add(new FootfallApproachCallout())
            .Add(new ApproachHazardCallout(loggers.CreateLogger<ApproachHazardCallout>()))
            .Add(new MappingCallout { Ledger = sources.Cartography })
            .Add(new NotableBodyCallout())
            .Add(new BodyValueCallout { Ledger = sources.Cartography })
            .Add(new UnsoldDataAtRiskCallout(sources.Cartography, sources.Exobiology))
            .Add(new OutstandingCrimesCallout(sources.Crimes))
            .Add(new CrimeCommittedCallout(sources.Crimes))
            .Add(surveyedBiology)
            .Add(new EarlierFindsCallout(loggers.CreateLogger<EarlierFindsCallout>()))
            .Add(biology)
            .Add(new GeologyCallout())
            .Add(new FssCloseCallout(sources.Cartography, sources.Signals))
            .Add(new UnusualSignalsCallout())
            .Add(new GuardianSiteCallout(sources.GuardianLogs))
            .Add(new GuardianLogCallout(sources.GuardianLogs))
            .Add(new SystemLeftCallout(sources.Cartography))
            .Add(new CodexDiscoveredCallout())
            .Add(new RegionFirstCallout())
            .Add(tradingMode)
            .Add(new ProspectorCallout { Target = () => sources.MiningTargets.For(gameState.Active?.Identity.FrontierId) })
            .Add(new CoreAsteroidCallout())
            .Add(new MiningSummaryCallout())
            .Add(new OperationSummaryCallout())
            .Add(new HoldFullCallout())
            .Add(new StolenCargoCallout())
            .Add(new RingHotspotsCallout { Target = () => sources.MiningTargets.For(gameState.Active?.Identity.FrontierId) })
            .Add(new ChecklistCallout(sources.Checklists))
            .Add(new D47.Core.Reminders.JournalReminderCallout(sources.JournalReminders) { Capacity = MaterialGrades.CapacityOf })

            // Low on purpose.
            .Add(new RivalTerritoryCallout
            {
                LastExplainedDay = () => sources.ViewState.Load().RivalExplainedOn,
                RememberExplainedDay = day => sources.ViewState.Save(sources.ViewState.Load() with { RivalExplainedOn = day }),
            })

            .Add(new CommunityCallout
            {
                LastSaidDay = () => sources.ViewState.Load().CommunityMentionedOn,
                RememberSaidDay = day => sources.ViewState.Save(sources.ViewState.Load() with { CommunityMentionedOn = day }),
            })

            .Add(new PowerplayMeritsCallout
            {
                LastSaidDay = system => sources.ViewState.Load().MeritsSaidOn(system),
                RememberSaidDay = (system, day) => sources.ViewState.Save(sources.ViewState.Load().WithMeritsSaid(system, day)),
            })
            .Add(new PowerplaySalvageCallout())
            .Add(new PowerplayCycleCallout
            {
                Boundary = () => (settings.Current.Callouts.WeekBoundaryDay, settings.Current.Callouts.WeekBoundaryHourUtc),
                LastSaidCycle = () => sources.ViewState.Load().PowerplayCycleSaidFor,
                RememberSaidCycle = cycle => sources.ViewState.Save(sources.ViewState.Load() with { PowerplayCycleSaidFor = cycle }),
            })

            .Add(new BgsTickCallout
            {
                LastSaidTick = () => sources.ViewState.Load().BgsTickSaidFor,
                RememberSaidTick = tick => sources.ViewState.Save(sources.ViewState.Load() with { BgsTickSaidFor = tick }),
            })

            .Add(new CampaignWarningCallout())

            .Add(new BindingConflictCallout(sources.BindingConflicts))

            .Add(new BindingLossCallout(sources.MissingControllers, sources.PresetFallback)
            {
                LastSaidRun = () => sources.ViewState.Load().MissingControllerSaidFor,
                RememberSaidRun = run => sources.ViewState.Save(sources.ViewState.Load() with { MissingControllerSaidFor = run }),
            })

            .Add(new CampaignLiaisonCallout(sources.Fight) { TopicOn = topic => TopicOn(settings.Current.Callouts, topic) })

            .Add(new PowerplayHandlerCallout(sources.Fight))

            .Add(new CampaignArcCallout(sources.Fight) { TopicOn = topic => TopicOn(settings.Current.Callouts, topic) })

            .Add(new FriendsCallout(sources.Friends))

            .Add(new WingCallout())

            .Add(new ServerStatusCallout())

            .Add(new WatchCallout())

            // Phase 23.
            .Add(new LoreCallout(sources.Lore, sources.LoreVisits))

            // Phase 31, and the lowest thing here that is not the ambient line: it fires once, at the start
            // of a session, and it is about what was true before the Commander sat down.
            .Add(new ContinuityCallout())

            // The last complete session, after the line above.
            .Add(new RecapCallout())

            // After the opening lines, so headlines held for them are said on the recap's tick.
            .Add(new GalNetCallout())

            // Getting into a game and leaving one (change-requests.md 29), which is a different event from
            // the line above: that one greets when d47 starts, and this one when the game does.
            .Add(new SessionCallout())

            .Add(new LynxHighlinerCallout(sources.Hulls)
            {
                Told = fid => sources.ViewState.Load().LynxHighlinerTold.Contains(fid),
                RememberTold = fid =>
                {
                    var view = sources.ViewState.Load();
                    sources.ViewState.Save(view with { LynxHighlinerTold = [.. view.LynxHighlinerTold, fid] });
                },
            })

            // Where a sale of the Community Goal commodity leaves the session, net of cost (#296).
            .Add(new CommunityGoalSaleCallout(sources.Ledger, sources.CommunityGoal))
            .Add(new CommunityGoalExpiryCallout())
            .Add(new ColonisationCallout())
            .Add(new SessionLengthCallout())
            .Add(new FighterCallout())
            .Add(new DockingCallout())
            .Add(new StationDamageCallout())
            .Add(new PadTooSmallCallout(loggers.CreateLogger<PadTooSmallCallout>()))

            // A remark on the subject the core aboard pays attention to (#611).
            .Add(new DomainCallout())

            // A beat of the Commander's story, when they reach it (Phase 47).
            .Add(new D47.Core.Adventures.AdventureCallout(sources.Adventures)
            {
                HasBackstory = () => !string.IsNullOrWhiteSpace(settings.Current.Llm.AboutMe),
                NudgeBackstory = () => settings.Current.Callouts.BackstoryNudge,
                Held = sources.StoryOpening,
                Log = loggers.CreateLogger<D47.Core.Adventures.AdventureCallout>(),
            })

            // Invented chatter (#244): the marker only — the app composes the exchange, and with no model the
            // marker composes to nothing.
            .Add(new NpcChatterCallout(sources.Fight) { VariantOffset = sources.ChatterVariantOffset, SceneHoldsTheFight = () => sceneCallout.HoldsTheFight })

            // The people of a settlement, or the pilots of a fight, reacting to the Commander: the marker only,
            // composed like chatter.
            .Add(sceneCallout)
            .Add(new AmbientCallout())

            // The Commander's story, told during a lull: the marker only, written by the model or not said.
            .Add(new NarratorCallout(sources.Fight) { Adventures = () => sources.Adventures.Audible(gameState.Active?.Identity.FrontierId, SystemWallClock.Instance.UtcNow)
                .Where(standing => standing.Adventure.IsActive && !standing.IsDone)
                .ToList() })

            // A clue the running stock story owes: the marker only, written by the model from the hidden layer or said as the
            // story has it.
            .Add(sources.StoryClue)

            // A cast member's line about what the Commander did, after the clue so a clue owed now is said first.
            .Add(sources.StoryReaction)
            .Add(new IncomingMessages
            {
                Enabled = () => settings.Current.Speech.SpeakIncomingMessages,
                IncludeNpcs = () => settings.Current.Speech.SpeakNpcMessages,

                // squadleaders follows the Squadron row (#299) — a Commander does not know Elite writes those
                // as two channels, so there is one switch, not two.
                ChannelEnabled = channel => channel switch
                {
                    "starsystem" => settings.Current.Speech.SpeakSystemChat,
                    "local" => settings.Current.Speech.SpeakLocalChat,
                    "wing" => settings.Current.Speech.SpeakWingChat,
                    "squadron" or "squadleaders" => settings.Current.Speech.SpeakSquadronChat,
                    "player" => settings.Current.Speech.SpeakDirectMessages,
                    _ => true,
                },

                // Reads live state directly rather than waiting on the voice-scope follow to install it
                // (#102): a line judged before that follow has ever run still takes the authority road
                // when the state already says it should.
                AuthorityNearOwnCarrier = () =>
                    gameState.Active is { } active
                    && active.Carrier is { Owned: true, AtOwnCarrier: true }
                    && active.Carrier.StarSystem is { Length: > 0 } parked
                    && string.Equals(parked, active.Location.StarSystem, StringComparison.OrdinalIgnoreCase),

                // Read live rather than followed, for the same reason as the authority check above (#68).
                DockedStationName = () => gameState.Active?.Location is { Docked: true } here
                    ? here.StationName
                    : null,
                DockedStationAllegiance = () => gameState.Active?.Location.StationAllegiance,
            })
            .Add(new NotableShipCallout());

        // Elite echoes what you send back to you on the channel it went out on.

        Apply(engine, settings, now);
        return engine;
    }

    /// <summary>Connects the catalogue to the services built after it. Called once.</summary>
    public static void Connect(CalloutEngine engine, Services services)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(services);

        var galaxy = services.Galaxy;
        var trade = services.Trade;
        var compose = services.ComposeRecap;
        var dispatch = services.Dispatch;

        var continuityCallout = engine.Callouts.OfType<ContinuityCallout>().Single();
        var recapCallout = engine.Callouts.OfType<RecapCallout>().Single();

        foreach (var callout in engine.Callouts)
        {
            switch (callout)
            {
                case MissionCallout missions:
                    missions.Galaxy = () => galaxy;
                    missions.StoryAsides = services.StoryAsides;
                    break;

                case BgsTickCallout bgs:
                    bgs.LastTick = () => services.BgsLastTick();
                    break;

                case CampaignWarningCallout campaign:
                    campaign.Faction = services.CampaignFaction;
                    break;

                case CampaignLiaisonCallout liaison:
                    liaison.Campaigns = services.Campaigns;
                    liaison.Fronts = services.CampaignFronts;
                    liaison.Proposal = services.CampaignProposal;
                    liaison.LastTick = services.BgsLastTick;
                    liaison.Voice = services.LiaisonVoice;
                    break;

                case PowerplayHandlerCallout handler:
                    handler.Store = services.PowerplayOrderStore;
                    handler.Assignments = services.PowerplayAssignments;
                    handler.Orders = services.PowerplayOrders;
                    handler.Voice = services.HandlerVoice;
                    break;

                case CampaignArcCallout arcs:
                    arcs.Campaigns = services.Campaigns;
                    arcs.Fronts = services.CampaignFronts;
                    arcs.Voice = services.NemesisVoice;
                    arcs.InformantVoice = services.InformantVoice;
                    arcs.LiaisonVoice = services.LiaisonVoice;
                    arcs.PoliticsVoice = services.PoliticsVoice;
                    break;

                case GalNetCallout galNet:
                    galNet.Arrived = () => services.GalNetArrived();
                    galNet.OpeningDone = () =>
                        (!engine.IsEnabled(continuityCallout.Id) || continuityCallout.Opened)
                        && (!engine.IsEnabled(recapCallout.Id) || recapCallout.Done);
                    break;

                case ServerStatusCallout serverStatus:
                    serverStatus.Announce = () => services.ServerStatusAnnounce();
                    break;

                case WatchCallout watches:
                    watches.Ready = () => services.WatchesReady();
                    break;

                case SurveyedBiologyCallout surveyed:
                    surveyed.Galaxy = () => galaxy;
                    surveyed.Store = services.SurveyedBiology;
                    break;

                case ApproachHazardCallout hazards:
                    hazards.StarSystems = services.StarSystems;
                    break;

                case UnrecordedTargetCallout unrecorded:
                    unrecorded.StarSystems = services.StarSystems;
                    unrecorded.Visited = services.Visited;
                    break;

                case PadTooSmallCallout pads:
                    pads.StarSystems = services.StarSystems;
                    break;

                case CompanionStarCallout companion:
                    companion.StarSystems = services.StarSystems;
                    break;

                case FuelReachCallout reach:
                    reach.StarSystems = services.StarSystems;
                    break;

                case EarlierFindsCallout earlier:
                    earlier.Community = services.CommunityBiology;
                    earlier.Store = services.EarlierFinds;
                    break;

                case TradingModeCallout trading:
                    trading.Trade = () => trade;
                    break;

                case AmbientCallout ambient:
                    ambient.StockCoreAboard = services.StockCoreAboard;
                    break;

                case ContinuityCallout continuity:
                    continuity.StockCoreAboard = services.StockCoreAboard;
                    break;

                case RecapCallout recap:
                    recap.StockCoreAboard = services.StockCoreAboard;
                    recap.Prepare = (before, running) => dispatch(() => recap.Supply(compose(before, running)));
                    break;

                case SessionCallout session:
                    session.StockCoreAboard = services.StockCoreAboard;
                    break;

                case D47.Core.Adventures.AdventureCallout adventure:
                    adventure.StockCoreAboard = services.StockCoreAboard;
                    adventure.ShipClueSpeaker = services.ShipClueSpeaker;
                    break;

                case NarratorCallout narrator:
                    narrator.StoryRunning = services.StoryRunning;
                    narrator.StoryAsides = services.StoryAsides;
                    narrator.StockCoreAboard = services.StockCoreAboard;
                    break;
            }
        }
    }

    /// <summary>
    /// Pushes the callout settings into the engine and into the individual callouts that carry a
    /// tunable. Every lambda closes over the live <paramref name="settings"/> rather than a snapshot
    /// (#139). <paramref name="now"/> lets the engine tell a callout switched off seconds after it
    /// spoke from one switched off an hour later (#162).
    /// </summary>
    internal static bool NotableCriterion(CalloutSettings callouts, D47.Core.Knowledge.NotableKind kind) => kind switch
    {
        D47.Core.Knowledge.NotableKind.CollidingBinary => callouts.NotableCollidingBinary,
        D47.Core.Knowledge.NotableKind.ShepherdMoon => callouts.NotableShepherdMoon,
        D47.Core.Knowledge.NotableKind.EccentricOrbit => callouts.NotableEccentricOrbit,
        D47.Core.Knowledge.NotableKind.FastRotator => callouts.NotableFastRotator,
        D47.Core.Knowledge.NotableKind.WideRings => callouts.NotableWideRings,
        D47.Core.Knowledge.NotableKind.PremiumFsdInjection => callouts.NotablePremiumFsdInjection,
        D47.Core.Knowledge.NotableKind.LandableAtmosphere => callouts.NotableLandableAtmosphere,
        _ => false,
    };

    public static bool TopicOn(CalloutSettings callouts, BgsTopic topic) => topic switch
    {
        BgsTopic.War => callouts.BgsWars,
        BgsTopic.Election => callouts.BgsElections,
        _ => callouts.BgsOther,
    };

    public static void Apply(CalloutEngine engine, SettingsService settings, DateTimeOffset now)
    {
        var callouts = settings.Current.Callouts;

        engine.Enabled = callouts.Enabled;
        engine.SetEnabled("danger", callouts.Danger, now);
        engine.SetEnabled("fuel", callouts.Fuel, now);
        engine.SetEnabled("approach-hazard", callouts.ApproachHazard, now);
        engine.SetEnabled("route", callouts.Route, now);
        engine.SetEnabled("hyperspace-tunnel-delay", callouts.LongJump, now);
        engine.SetEnabled("arrival", callouts.Arrival, now);
        engine.SetEnabled("criminal-system", callouts.CriminalSystem, now);
        engine.SetEnabled("expedition-stop", callouts.ExpeditionStop, now);
        engine.SetEnabled("materials", callouts.Materials, now);
        engine.SetEnabled("emissions", callouts.Emissions, now);
        engine.SetEnabled("limpets", callouts.Limpets, now);
        engine.SetEnabled(MaterialTraderCallout.CalloutId, callouts.MaterialTrader, now);
        engine.SetEnabled("announced-attack", callouts.AnnouncedAttack, now);
        engine.SetEnabled("kills", callouts.Kills, now);
        engine.SetEnabled("met-before", callouts.MetBefore, now);
        engine.SetEnabled("target-unconfirmed-bounty", callouts.TargetBounty, now);
        engine.SetEnabled("rebuy", callouts.Rebuy, now);
        engine.SetEnabled("fighter-crew", callouts.FighterCrew, now);
        engine.SetEnabled(PowerOverdrawCallout.CalloutId, callouts.PowerOverdraw, now);
        engine.SetEnabled("rival-territory", callouts.RivalTerritory, now);
        engine.SetEnabled("community", callouts.Community, now);
        engine.SetEnabled("powerplay-merits", callouts.PowerplayMerits, now);
        engine.SetEnabled("powerplay-salvage", callouts.PowerplaySalvage, now);
        engine.SetEnabled("powerplay-cycle", callouts.PowerplayCycle, now);
        engine.SetEnabled(PowerplayHandlerCallout.CalloutId, callouts.PowerplayHandler, now);
        engine.SetEnabled("bgs-tick", callouts.BgsTick, now);
        engine.SetEnabled("campaign-warnings", callouts.CampaignWarnings, now);
        engine.SetEnabled(BindingConflictCallout.CalloutId, callouts.BindingConflicts, now);
        engine.SetEnabled(BindingLossCallout.CalloutId, callouts.BindingLoss, now);
        var anyTopic = callouts.BgsWars || callouts.BgsElections || callouts.BgsOther;
        engine.SetEnabled("campaign-liaison", anyTopic, now);
        engine.SetEnabled("campaign-arcs", anyTopic, now);
        engine.SetEnabled("friends", callouts.FriendsOnline, now);
        engine.SetEnabled("wing", callouts.Wing, now);
        engine.SetEnabled("galnet", callouts.GalNet, now);
        engine.SetEnabled("server-status", callouts.ServerStatus, now);
        engine.SetEnabled("watches", callouts.Watches, now);
        engine.SetEnabled("sampling", callouts.Sampling, now);
        engine.SetEnabled("sampling-range", callouts.SamplingRange, now);
        engine.SetEnabled("sampling-abandoned", callouts.SamplingAbandoned, now);
        engine.SetEnabled("sampling-unfinished", callouts.SamplingUnfinished, now);
        engine.SetEnabled("footfall", callouts.Footfall, now);
        engine.SetEnabled("footfall-approach", callouts.FootfallApproach, now);
        engine.SetEnabled("discovery", callouts.Discovery, now);
        engine.SetEnabled("organicsStars", callouts.OrganicsStars, now);
        engine.SetEnabled("unrecorded-target", callouts.UnrecordedTarget || callouts.UnscannedTarget, now);
        engine.SetEnabled("mapping", callouts.Mapping, now);
        engine.SetEnabled("notable-bodies", callouts.NotableBodies, now);
        engine.SetEnabled("body-value", callouts.BodyValue, now);
        engine.SetEnabled("biology", callouts.Biology, now);
        engine.SetEnabled("geology", callouts.Geology, now);
        engine.SetEnabled("fss-close", callouts.FssClose, now);
        engine.SetEnabled("unusual-signals", callouts.UnusualSignals, now);
        engine.SetEnabled("guardian-site", callouts.GuardianSite, now);
        engine.SetEnabled("guardian-log", callouts.GuardianLog, now);
        engine.SetEnabled("system-left", callouts.SystemLeft, now);
        engine.SetEnabled("codex-discovered", callouts.CodexDiscovered, now);
        engine.SetEnabled("region-first", callouts.RegionFirst, now);
        engine.SetEnabled("surveyed-biology", callouts.SurveyedBiology, now);
        engine.SetEnabled("earlier-finds", callouts.EarlierFinds, now);
        engine.SetEnabled("trading-mode", callouts.TradingMode, now);
        engine.SetEnabled("prospector", callouts.Prospector, now);
        engine.SetEnabled("core-asteroid", callouts.CoreAsteroid, now);
        engine.SetEnabled("ring-hotspots", callouts.RingHotspots, now);
        engine.SetEnabled("mining-summary", callouts.MiningSummary, now);
        engine.SetEnabled("hold-full", callouts.HoldFull, now);
        engine.SetEnabled("stolen-cargo", callouts.StolenCargo, now);
        engine.SetEnabled("unsold-data-at-risk", callouts.UnsoldDataAtRisk, now);
        engine.SetEnabled("outstanding-crimes", callouts.OutstandingCrimes, now);
        engine.SetEnabled("crime-committed", callouts.CrimeCommitted, now);
        engine.SetEnabled("checklist", callouts.Checklist, now);
        engine.SetEnabled("ambient", callouts.Ambient, now);
        engine.SetEnabled("narrator", callouts.Narrator, now);
        engine.SetEnabled("continuity", callouts.Continuity, now);
        engine.SetEnabled("recap", callouts.Recap, now);
        engine.SetEnabled("adventure", callouts.Adventure, now);
        engine.SetEnabled("community-goal-sales", callouts.CommunityGoalSales, now);
        engine.SetEnabled("community-goal-expiry", callouts.CommunityGoalExpiry, now);
        engine.SetEnabled("colonisation", callouts.Colonisation, now);
        engine.SetEnabled("session-length", callouts.SessionLength, now);
        engine.SetEnabled("fighter", callouts.Fighter, now);
        engine.SetEnabled("docking", callouts.DockingPad, now);
        engine.SetEnabled("station-damage", callouts.StationDamage, now);
        engine.SetEnabled("pad-too-small", callouts.PadTooSmall, now);
        engine.SetEnabled("domain", callouts.Domain, now);
        engine.SetEnabled("notable-ships", callouts.NotableShips, now);
        engine.SetEnabled("carrier-fuel", callouts.CarrierFuel, now);
        engine.SetEnabled("ship-transfer", callouts.ShipTransfers, now);
        engine.SetEnabled("lynx-highliner", callouts.LynxHighliner, now);
        engine.SetEnabled("carrier-upkeep", callouts.CarrierUpkeep, now);
        engine.SetEnabled("carrier-payroll", callouts.CarrierPayroll, now);
        engine.SetEnabled("missions", callouts.Missions, now);
        engine.SetEnabled("reminders", callouts.Reminders, now);

        foreach (var callout in engine.Callouts)
        {
            switch (callout)
            {
                case RouteCallout route:
                    route.EveryNJumps = callouts.RouteEveryNJumps;
                    break;

                case LongJumpCallout longJump:
                    longJump.Threshold = TimeSpan.FromSeconds(callouts.LongJumpSeconds);
                    break;

                case UnrecordedTargetCallout unrecorded:
                    unrecorded.SaysNoRecord = () => settings.Current.Callouts.UnrecordedTarget;
                    unrecorded.SaysUnscanned = () => settings.Current.Callouts.UnscannedTarget;
                    break;

                case ArrivalCallout arrival:
                    arrival.HomeSystem = () => settings.Current.Callouts.HomeSystem;
                    break;

                case CarrierCallout carrier:
                    carrier.CaptainName = () => settings.Current.Speech.CarrierCaptainName;
                    carrier.TowerName = () => settings.Current.Speech.TowerName;
                    break;

                case CarrierPayrollCallout payroll:
                    payroll.CaptainName = () => settings.Current.Speech.CarrierCaptainName;
                    break;

                case NotableBodyCallout notable:
                    notable.Criterion = kind => NotableCriterion(settings.Current.Callouts, kind);
                    break;

                case BodyValueCallout bodyValue:
                    bodyValue.Threshold = () => settings.Current.Callouts.BodyValueThreshold;
                    break;

                case FssCloseCallout fssClose:
                    fssClose.Threshold = () => settings.Current.Callouts.BodyValueThreshold;
                    break;

                case SystemLeftCallout systemLeft:
                    systemLeft.Threshold = () => settings.Current.Callouts.BodyValueThreshold;
                    break;

                case BiologyCallout biology:
                    biology.Threshold = () => settings.Current.Callouts.BiologyThreshold;
                    break;

                case SurveyedBiologyCallout surveyed:
                    surveyed.Threshold = () => settings.Current.Callouts.BiologyThreshold;
                    break;

                case TradingModeCallout trading:
                    trading.MinHold = () => settings.Current.Callouts.TradingModeMinHold;
                    trading.Filters = search => search with
                    {
                        MaxPriceAge = settings.Current.Trade.MaxPriceAgeHours,
                        LargePadOnly = settings.Current.Trade.LargePadOnly,
                        Planetary = settings.Current.Trade.Planetary,
                        MaxStationDistance = settings.Current.Trade.MaxStationDistance,
                    };
                    break;

                case LimpetCallout limpets:
                    limpets.Floor = () => settings.Current.Callouts.LimpetCargoFloor;
                    limpets.Percent = () => settings.Current.Callouts.LimpetPercent;
                    break;

                case LoreCallout lore:
                    // Read through the live settings rather than captured once, so a Commander who turns
                    // the lookup off is obeyed on the next arrival rather than on the next launch — the
                    // same shape the ambient row below has.
                    lore.Remarks = () => settings.Current.Callouts.Lore;
                    lore.Window = TimeSpan.FromDays(callouts.LoreCooldownDays);
                    break;

                case AmbientCallout ambient:
                    ambient.Interval = TimeSpan.FromSeconds(callouts.AmbientSeconds);
                    ambient.Longest = TimeSpan.FromSeconds(callouts.AmbientMaxSeconds);

                    // Silent while personality is off.
                    ambient.Enabled = () => settings.Current.Callouts.Ambient && settings.Current.Llm.PersonalityEnabled;
                    break;

                case DomainCallout domain:
                    // Silent while personality is off: with no core aboard there is no subject.
                    domain.Enabled = () => settings.Current.Callouts.Domain && settings.Current.Llm.PersonalityEnabled;
                    domain.Domain = () => PersonaCatalog.Resolve(settings.Current.Persona.Id).Domain;
                    break;

                case NpcChatterCallout chatter:
                    chatter.Interval = TimeSpan.FromSeconds(callouts.NpcChatterSeconds);
                    chatter.Longest = TimeSpan.FromSeconds(callouts.NpcChatterMaxSeconds);

                    // The ambient pair of gates (#244): theatre is personality by any reading, and the
                    // no-model half lives at the compose step for the reason above.
                    chatter.Enabled = () => settings.Current.Callouts.NpcChatter && settings.Current.Llm.PersonalityEnabled;
                    break;

                case SceneCallout scene:
                    scene.Enabled = () => settings.Current.Callouts.Scenes && settings.Current.Llm.PersonalityEnabled;
                    scene.Scenario = () => settings.Current.Llm.Scenario;
                    break;

                case D47.Core.Stories.StoryReactionCallout reaction:
                    reaction.Enabled = () => settings.Current.Callouts.CastReactions && settings.Current.Llm.PersonalityEnabled;
                    break;

                case NarratorCallout narrator:
                    narrator.Interval = TimeSpan.FromSeconds(callouts.NarratorSeconds);
                    narrator.Longest = TimeSpan.FromSeconds(callouts.NarratorMaxSeconds);
                    narrator.Enabled = () => settings.Current.Callouts.Narrator && settings.Current.Llm.PersonalityEnabled;
                    break;

                case SessionLengthCallout length:
                    length.Hours = () => settings.Current.Callouts.SessionLengthHours;
                    break;
            }
        }
    }
}
