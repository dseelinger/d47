# Frontier's Law and Disorder update

**Status: shipped on 9 December 2026.** A bounty and its payment have been read from a journal of the
shipped build (see **Seen in a journal**).
Where Frontier's release notes (REL) say nothing, the text below is still the announcement as it was
read on 2026-10-19, and has not been checked against the shipped game.

Issues: [#2784](https://github.com/dseelinger/d47/issues/2784) (reading the crime changes aloud),
[#2851](https://github.com/dseelinger/d47/issues/2851) (Interstellar Factors),
[#2852](https://github.com/dseelinger/d47/issues/2852) (the Kill Warrant Scanner),
[#2853](https://github.com/dseelinger/d47/issues/2853) (where stories send crime) and
[#2854](https://github.com/dseelinger/d47/issues/2854) (the crime warning).

## Sources

| Tag | Source |
| --- | --- |
| REL | Frontier's release notes, supplied by the maintainer on 9 December 2026. |
| GNU | Galnet News Update, "19 October 3312", YouTube. The maintainer supplied the transcript on 2026-10-19. |
| MOP | [Massively Overpowered, 2026-10-15: "Elite Dangerous wants crime to actually pay for players with its December Law and Disorder update"][MOP], which cites Frontier's September developer log. |

Only REL is a Frontier document here.

## Seen in a journal

From game version 4.5.0.2, read on 23 December 2026:

- A station scan of a ship carrying wanted passengers writes `CommitCrime` with `CrimeType`
  `passengerWanted` and one `Jurisdictions` entry each for the faction and the controlling Power, both
  `Confirmed`. `DockingDenied` follows with `Reason` `WantedLocally`.
- Paying at an Administrative Contact writes `CrimeBountyPayoff`, with `WasGlobalPayoff` and
  `Jurisdictions`. Each entry has `Type`, `Name`, `CrimeTier`, `Bounty` and `Fine`, and a `FactionID` or
  a `PowerID`. It names no ship and has no total. The Power's bounty is charged in addition to the
  faction's.
- `WasGlobalPayoff` was 0 for a payment to one jurisdiction. A payment of all debts has not been seen.

## What shipped

### Evidence and the Unconfirmed Bounty

- A crime counts only if someone witnesses it.
- A witnessed crime gives a temporary local **Unconfirmed Bounty (UCB)**. Witnesses may attack the
  offender and are paid a bounty if they kill them. Other ships may attack the holder without
  scanning.
- The UCB is confirmed, and becomes permanent, by an authority scan, by the Commander's ship being
  destroyed or the Commander dying, by a crime inside a no-fire zone, and on foot by a
  reinforcement call or an Omnipol scan. Leaving before it is confirmed, or leaving no living
  witnesses, means no record.
- The offender is told when they carry a UCB.

### Scanning in space

- The **Kill Warrant Scanner is removed** from all ships.
- On arrival at a location, a ship passively scans every ship nearby and learns its name, ID,
  faction, power and any UCB. A ship with a UCB may be attacked without an active scan.
- An active scan adds the pilot's name, legal status and aggregated bounties, and is shared with
  every ship nearby.
- A crime in space alerts the system authorities, whose response time and numbers vary.

### Settlements

- An unobserved kill or theft gives no bounty, even after a scan. Goods identifiable as the
  settlement's (research samples are the example) are the exception.
- An observed crime leaves the choice of taking the bounty or killing every witness before it is
  reported. Frontier has not given the details.

### Starports

- **Anonymous Access is removed.** Known criminals cannot dock.
- A pilot who gets docking permission and reaches the pad without being scanned has every
  station service.
- A scan that finds a bounty, or a crime inside the no-fire zone, cancels docking permission.

### Six tiers of criminality

- Criminals are sorted into six tiers, 0 (Clean) to 5 (Extreme), by the accumulated size of their
  crimes. A tier is kept for each faction, each Power and the Pilots' Federation.
- Tier 1 is fines only.
- Tier 2 must pay when scanned, and running adds a crime.
- Tier 3 must surrender and go to prison, or be attacked.
- Tiers 4 and 5 are attacked on a scan, with reinforcements at tier 5.
- Small crimes are small fines, cleared by paying on the spot or when asked. An unpaid small fine
  no longer becomes a bounty.
- **Loitering is no longer lethal.** Traffic control offers to fly the ship out of the station.
- Deployed weapons or accidental fire in a no-fire zone get a warning first, then a fine.

### Paying fines

- **Interstellar Factors is removed.** Tiers 1 and 2 are paid at an Administrative Contact.
- Tier 3 is cleared by surrendering to an authority vessel or an Administrative Contact and going
  to prison.
- Tiers 4 and 5 cannot pay this way. They pay a premium to a **Record Cleaner**, found only in
  Criminal systems of security -2 or -3.
- A payment covers the local debt, or every jurisdiction at the tiers that contact can clear.
- **Hot modules are removed**, and existing records are deleted. Ships and modules can be sold and
  transferred.

### Bounty vouchers

- Vouchers are redeemed at any Administrative Contact, in a station or a Fleet Carrier, whether or
  not the issuing faction is present, with no bonus for the issuing system.

### Notoriety

- Notoriety belongs to the ship. Each confirmed crime in that ship adds to it in proportion to the
  bounty.
- It is shown on the HUD and raises the chance of a scan.
- It falls only while a squadron perk is active or when a Record Cleaner is paid.

### Prison

- Surrendering saves the rebuy. There is no impound fee.
- There are more prison ships.

### Piracy and smuggling

- A ship used for successful piracy gains **notoriety as a pirate ship**. It makes later piracy
  easier and makes the authorities more likely to scan it. A clean ship gets the benefit of the
  doubt.
- Demand Cargo is a contacts panel option with a low, medium or high demand, alongside hatch
  breaker limpets. A manifest scan first gets better goods. The victim decides from both loadouts,
  the pirate ship's notoriety and the pirate's honour: a pirate who takes the cargo and kills the
  victim anyway finds the next victim less willing.
- Pirated cargo still sells at black markets, which appear by rule from the system's security
  level and its criminal factions. Criminal factions also buy stolen goods on the open market, at a
  much better price.
- Smuggling gains from changes to scanning and silent running. No details yet.

### Crimes between Commanders

- The Pilots' Federation runs its own tiers for Commander-on-Commander violence. The bounty scales
  with the gap in skill and in ship lethality: a Sidewinder destroying a Corvette earns far less
  than the reverse.
- Turning off crime reporting for consensual combat matters more.
- A Pilots' Federation Bounty is issued at once, except where the victim has crime reporting off,
  the system is uninhabited, or the two are pledged to different Powers in a system either
  controls. It puts the ship at top notoriety, and is cleared on leaving prison or at a Record
  Cleaner in a High Criminal system.
- The Pilots' Federation's response force takes the name ATR. The old ATR is renamed Omnipol.

### Powerplay

- Legitimate Powerplay activity is not a crime. Attacking another Power's ships is warfare and
  draws no bounty, though the authorities may still treat the attacker as hostile. Firing on the
  authorities is a crime.
- Powerplay assignments to commit crimes must target civilians, not Powerplay opponents, and earn
  ordinary bounties.
- A Power can limit where warrants against its own pilots apply. As described, a crime committed
  in an enemy Power's territory is not held against the pilot in their own Power's systems, even
  against the same faction. Frontier has not given the details.

### Anarchy becomes Criminal

- **Anarchy** government is now **Criminal** government. Uninhabited systems are **Un-Policed**.
- Security has seven levels: High, Medium and Low Security, Un-policed, and Low, Medium and High
  Criminal.
- Inhabited anarchies become **Criminal** systems with security forces and authority vessels that
  work for the gangs running the system. They issue bounties, and handing those in supports the
  criminal faction.
- These authority vessels may demand part of a valuable cargo as a toll from a pilot with low
  reputation with the controlling faction.

### Ships and modules

- The Kill Warrant Scanner is removed.
- Added: the Copperhead, the Scanner Scrambler, the FSD Destabiliser Mine Launcher, the Rapid
  Plasma Accelerator and the Super Low Emissions Power Plant.
- Added for the Copperhead only: the Manifest Scan Neutraliser and the Emissions Sink Stabiliser.

## What d47 reads today that this touches

A sweep of the tree on 2026-10-19, checked again on 2026-12-10. Paths and symbols are as they were on
the later date. "Wrong" means the shipped update contradicts it; "check" means it depends on what the
game writes, most of all on the crime journal events and `Status.json` fields.

### Already changed

- **Where stories send crime.** `ChapterPlanner` places an illegal mission objective as it places
  any other mission objective ([#2856](https://github.com/dseelinger/d47/issues/2856)). The
  settlement warning in `AdventureCallout` names the faction's government and says the job is a
  crime there. Pinned by `ADrawnChapterIsPlannedInCodeTests` and
  `ACrimeIsWarnedOnceAtItsSettlementTests`.
- **Interstellar Factors.** It is not offered as a search or a watch. `StationServices` still maps
  `facilitator` to the name, and `NextSystemWatch.IsRemoved` keeps a stored watch for it so that it
  can be deleted.
- **Kill Warrant Scanner.** The `hpt_crimescanner_*` rows of the generated `EliteSpecifications.tsv`
  are marked `removed` in `entitlement`, from `REMOVED_AHEAD_OF_FDEVIDS` in
  `tools/gen-elite-specs.py`. `Blueprints.tsv` and `Engineers.tsv` do not list it.
  `OutfittingCatalogue` and `ShortNames` keep the name.

### Wrong

- **Anarchy in the docs.** `docs/capabilities/on-foot.md` says illegal goods are refused outside
  Anarchy-controlled systems.
- **Hot modules.** `ModuleStore` reads `Hot` from `StoredModules` and appends ", hot", and
  `StoredModulesPage` has a Hot column. A missing field reads as false, so both go quiet rather than
  failing.
- **The fines and bounties ledger.** `OutstandingCrimes` tracks `CommitCrime` against `PayFines`,
  `PayBounties` and `CrimeBountyPayoff` per faction, and `OutstandingCrimesCallout` warns on arrival.
  Debts to a Power are not tracked. The six tiers, unpaid fines not becoming bounties and the Record
  Cleaner all change what it should say. Pinned by `UnpaidFinesAreSaidOnArrivalTests`.

### Check

- **The Crime rating.** The `crime` rating in `AdventureCapability.cs` and
  `docs/capabilities/adventures.md` (`#rating-crime`). The rating weighs the chapter draw
  (`CareerWeights`); `HomeSystemRanking` and `HomeSystemGatherer` give Crime no score (#1312).
  Deciding what Crime's rating does is the point of this update for d47.
- `CommitCrime`, `CrimeVictim`, `PayFines`, `PayBounties`, `PayLegacyFines` and `Bounty` in
  `HandledEvents`, `JournalSentence`, `CreditLedger`, `SceneTracker` and `JournalScrub`, and
  `HistoryBackfill`, which replays older journals into `OutstandingCrimes`. A UCB, a tier or a
  Record Cleaner payment may arrive as new events or fields.
- `LegalState` in `Status.json` (`GameStatus`), `Wanted`/`ActiveFine` on `Docked` and
  `LegalStatus` on scans (`JournalFields`, `EventReadings`). The passive arrival scan may add events.
- **Notoriety.** `JournalCapability.DescribeCrimeStatus` reads `Crime.Notoriety` from
  `Statistics` and speaks it as the Commander's; the `get_crime_status` description and `journal.md`
  name it. As shipped, notoriety belongs to the ship.
- `SystemSecurity` and `SystemGovernment` strings shown raw (`JournalLocation`, `SystemTopics`).
  `GalaxyQuery` offers government "Anarchy" and security "Anarchy", "High", "Low" and "Medium", and
  `QuickSearches` has "anarchy outbreak". Nothing under `src/` handles a "Criminal" government or
  security level.
- Piracy: `AnnouncedAttackCallout` keys on the `Pirate_OnDeclarePiracyAttack` message and says
  "Pirate demanding cargo"; the Demand Cargo option may change what the game sends. Hatch breaker
  rows in `OutfittingCatalogue` and `Engineers.tsv`.
- Missions: the illegal, Piracy and Smuggle rows of the generated `Missions.tsv`
  (`curated_missions.py`), `MissionFamilies.IsIllegal`, and the Crime rows of `ChapterActivities`.
- Powerplay: `PowerplayRanks` and the `bounties_on_you` and `black_market_profits` rows of the
  generated `PowerplayRanks.tsv`.
- Station docking denial `Reason` values (`JournalSentence`, `StoryDirector`).
- NPC message regexes in `NpcChatter` for "fined", "wanted" and "bounty on you".

Nothing in d47 reads Anonymous Access, loitering or Pilots' Federation bounties today.

[MOP]: https://massivelyop.com/2026/10/15/elite-dangerous-wants-crime-to-actually-pay-for-players-with-its-december-law-and-disorder-update/
