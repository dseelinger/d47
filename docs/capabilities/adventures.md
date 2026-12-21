---
title: Stories
group: Knowledge
nav_order: 115
---

<!--
  The how-to band (#229). Same authoring rules as the ELI5 band below it — they are in the
  comment on engineers.md — with one addition and one subtraction.

  The class is d47-howto rather than d47-eli5, and the class decides behaviour, not just
  appearance. HelpLibrary.Band takes the first d47-eli5 div in the file, so a second band under
  that class would silently become what the in-app panel draws on this page. The docs site styles
  the two identically (main.scss extends one from the other); the app draws this band first and the How it works band after it.

  And no rationale in here. Every "because" belongs in the band below. Keeping the two apart is
  the reason there are two of them, and it is the first rule here that will be forgotten.
-->
<details class="d47-band" open>
<summary>How to use it</summary>
<div class="d47-howto"><div class="d47-frame">
<p class="intro">Three steps to a story that runs while you fly.</p>
<section>
<h2><span class="num">1</span> Pick a story under Catalogue, in the Stories tab.</h2>
<p class="say">Press Stories in the tab strip, then Catalogue. Press a story to open its page, then press Begin story.</p>
<p class="expect">Chapter one starts and you hear its first lines and the first objective.</p>
<svg viewBox="0 0 880 176" role="img" aria-label="The Stories tab with Catalogue picked, and a story's page with its Begin story button">
 <rect x="20" y="24" width="400" height="52" fill="var(--surface)" stroke="var(--accent)" stroke-width="2"/>
 <text x="44" y="57" font-size="17" fill="var(--text-muted)">Your story</text>
 <text x="164" y="57" font-size="17" font-weight="700" fill="var(--accent)">Catalogue</text>
 <text x="284" y="57" font-size="17" fill="var(--text-muted)">Story bench</text>
 <line x1="432" y1="50" x2="456" y2="50" stroke="var(--accent-muted)" stroke-width="3" stroke-linecap="butt"/>
 <polygon points="470,50 454,42 454,58" fill="var(--accent-muted)"/>
 <rect x="484" y="24" width="376" height="52" fill="var(--surface)" stroke="var(--accent)" stroke-width="2"/>
 <text x="508" y="57" font-size="17" fill="var(--text)">A story's page</text>
 <text x="836" y="57" text-anchor="end" font-size="17" font-weight="700" fill="var(--accent)">Begin story</text>
 <text x="20" y="118" font-size="16" fill="var(--text-muted)">Each story shows its cover, its genre and what it is about.</text>
 <text x="20" y="152" font-size="16" fill="var(--text-muted)">The chapter under way is on Your story.</text>
</svg>
</section>
<section>
<h2><span class="num">2</span> Fly. The next objective arrives when your journal, a setting or something you do in D47 earns it.</h2>
<p class="say">Fly as you normally would, and listen for the next objective.</p>
<p class="expect">When your journal shows a jump, dock or scan that earns it, a D47 setting has the value it asks for, or you do the D47 activity it asks for, such as a station search, your core speaks the next objective.</p>
<svg viewBox="0 0 880 168" role="img" aria-label="A jump or a docking in the journal moves the story to its next objective">
 <rect x="20" y="24" width="250" height="72" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="145" y="56" text-anchor="middle" font-size="16" font-weight="700" fill="var(--text)">YOU JUMP</text>
 <text x="145" y="80" text-anchor="middle" font-size="15" fill="var(--text-muted)">or dock, or scan</text>
 <line x1="282" y1="60" x2="306" y2="60" stroke="var(--accent-muted)" stroke-width="3" stroke-linecap="butt"/>
 <polygon points="320,60 304,52 304,68" fill="var(--accent-muted)"/>
 <rect x="334" y="24" width="526" height="72" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="597" y="56" text-anchor="middle" font-size="16" font-weight="700" fill="var(--text)">THE NEXT OBJECTIVE IS SPOKEN</text>
 <text x="597" y="80" text-anchor="middle" font-size="15" fill="var(--text-muted)">in your core's own voice</text>
 <text x="20" y="146" font-size="16" fill="var(--text-muted)">Nothing is on a timer. Say "where am I up to" to hear the story so far.</text>
</svg>
</section>
<section>
<h2><span class="num">!</span> The one that stops people.</h2>
<p class="say">Wait for the game to move. If you did the objective and the story has not moved, say "mark this objective done". A stock story's objectives are fixed.</p>
<p class="expect">Mark done, under NEXT on a story chapter's page, moves the story on as if the journal had shown the objective.</p>
<p class="expect">An objective to board a ship has a button beside Mark done that plans that ship, or shows it when you own it or have planned it. An objective to reach a stage with an engineer, sell data or apply suit mods has one that opens the engineer's page, the unsold data page or the suits page, when that page is on.</p>
<svg viewBox="0 0 880 192" role="img" aria-label="A story only moves when Elite writes something to the journal or you do something in D47 it asks for">
 <rect x="20" y="20" width="840" height="152" fill="var(--surface)" stroke="var(--danger)" stroke-width="2.5"/>
 <text x="440" y="62" text-anchor="middle" font-size="19" font-weight="800" fill="var(--danger)">A story moves when the game does.</text>
 <text x="440" y="98" text-anchor="middle" font-size="16" fill="var(--text)">Sitting in the menu, nothing happens.</text>
 <text x="440" y="134" text-anchor="middle" font-size="16" fill="var(--text)">If it has not seen what you did, say "mark this objective done".</text>
</svg>
</section>
</div></div>
</details>

<!--
  The ELI5 band. Rules in the comment on engineers.md: no blank lines, never four spaces of
  indent, well-formed XML with no HTML entities, nothing below font-size 14, and colours are
  the nine Palette roles and nothing else.
-->
<details class="d47-band">
<summary>How it works</summary>
<div class="d47-eli5"><div class="d47-frame">
<p class="intro">A story you fly, told by the core, moved along by your own journal.</p>
<section>
<h2><span class="num">1</span> A story, not a list of stops.</h2>
<svg viewBox="0 0 880 300" role="img" aria-label="Objectives on real places, with the lines the author recorded for them">
 <rect x="20" y="20" width="360" height="216" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="52" y="58" font-size="19" font-weight="800" fill="var(--accent)">THE OBJECTIVES</text>
 <text x="52" y="96" font-size="16" fill="var(--text)">set by the author</text>
 <text x="52" y="126" font-size="16" fill="var(--text)">what you do</text>
 <text x="52" y="156" font-size="16" fill="var(--text)">where you do it</text>
 <text x="52" y="186" font-size="16" fill="var(--text)">how many times</text>
 <text x="52" y="216" font-size="16" fill="var(--text)">in what order</text>
 <line x1="398" y1="128" x2="428" y2="128" stroke="var(--accent-muted)" stroke-width="3" stroke-linecap="butt"/>
 <polygon points="442,128 426,120 426,136" fill="var(--accent-muted)"/>
 <rect x="458" y="20" width="402" height="60" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="484" y="56" font-size="16" fill="var(--text)">the opening, before the first</text>
 <rect x="458" y="92" width="402" height="60" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="484" y="128" font-size="16" fill="var(--text)">each step's reason, each objective's lines</text>
 <rect x="458" y="164" width="402" height="60" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="484" y="200" font-size="16" fill="var(--text)">a recording of every line</text>
 <text x="440" y="268" text-anchor="middle" font-size="17" font-weight="700" fill="var(--text)">A person writes the story. D47 plays it as you fly.</text>
 <text x="440" y="294" text-anchor="middle" font-size="16" fill="var(--text-muted)">No language model writes a line, a place or a count.</text>
</svg>
</section>
<section>
<h2><span class="num">2</span> Your journal moves it. There is nothing to tick.</h2>
<svg viewBox="0 0 880 268" role="img" aria-label="An objective fires when you reach its place, and nothing before you began counts">
 <rect x="20" y="30" width="250" height="86" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="145" y="68" text-anchor="middle" font-size="17" font-weight="700" fill="var(--text)">YOU BEGIN IT</text>
 <text x="145" y="96" text-anchor="middle" font-size="15" fill="var(--text-muted)">the clock starts here</text>
 <line x1="282" y1="73" x2="308" y2="73" stroke="var(--accent-muted)" stroke-width="3" stroke-linecap="butt"/>
 <polygon points="322,73 306,65 306,81" fill="var(--accent-muted)"/>
 <rect x="334" y="30" width="250" height="86" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="459" y="68" text-anchor="middle" font-size="17" font-weight="700" fill="var(--text)">YOU FLY THERE</text>
 <text x="459" y="96" text-anchor="middle" font-size="15" fill="var(--text-muted)">arrive, dock, land or scan</text>
 <line x1="596" y1="73" x2="622" y2="73" stroke="var(--accent-muted)" stroke-width="3" stroke-linecap="butt"/>
 <polygon points="636,73 620,65 620,81" fill="var(--accent-muted)"/>
 <rect x="648" y="30" width="212" height="86" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="754" y="68" text-anchor="middle" font-size="17" font-weight="700" fill="var(--text)">IT SPEAKS</text>
 <text x="754" y="96" text-anchor="middle" font-size="15" fill="var(--text-muted)">and says where next</text>
 <rect x="20" y="148" width="840" height="60" fill="var(--surface-alt)" stroke="var(--border)" stroke-width="2"/>
 <text x="440" y="185" text-anchor="middle" font-size="16" fill="var(--text)">Nothing you did before you began counts, and only the current objective can fire.</text>
 <text x="440" y="242" text-anchor="middle" font-size="16" fill="var(--text-muted)">Fly with D47 closed and it catches up when you start it. Wander off and the story waits —</text>
 <text x="440" y="264" text-anchor="middle" font-size="16" fill="var(--text-muted)">going somewhere else is what a sandbox is for.</text>
</svg>
</section>
<section>
<h2><span class="num">3</span> It cannot spoil itself.</h2>
<svg viewBox="0 0 880 274" role="img" aria-label="What the core is told, and when">
 <rect x="20" y="24" width="840" height="62" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="56" y="62" font-size="18" font-weight="700" fill="var(--accent)">always</text>
 <text x="824" y="62" text-anchor="end" font-size="16" fill="var(--text)">the title, the genre, the tagline and the blurb</text>
 <rect x="20" y="98" width="840" height="62" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="56" y="136" font-size="18" font-weight="700" fill="var(--text)">once it has happened</text>
 <text x="824" y="136" text-anchor="end" font-size="16" fill="var(--text)">the lines you have heard</text>
 <rect x="20" y="172" width="840" height="62" fill="var(--surface)" stroke="var(--danger)" stroke-width="2.5"/>
 <text x="56" y="210" font-size="18" font-weight="700" fill="var(--danger)">never</text>
 <text x="824" y="210" text-anchor="end" font-size="16" fill="var(--text)">a line, an objective or a chapter ahead of you</text>
 <text x="440" y="268" text-anchor="middle" font-size="16" fill="var(--text-muted)">A storyteller who knows the ending leaks it. So the AI is simply never told what is coming.</text>
</svg>
<p class="body">The core can talk about the story up to where you are in it. Say <code>where am I up to</code> to hear the story so far.</p>
</section>
</div></div>
</details>

<div class="d47-eli5"><div class="d47-frame">
<div class="next">
<div class="next-title">Where to go next</div>
<div class="cards">
<a class="card" href="persona.html"><span class="ct">Core →</span><span class="cd">The core you fly with, and what it is like to talk to.</span></a>
<a class="card" href="galaxy.html"><span class="ct">Galaxy search →</span><span class="cd">How D47 finds the station a chapter sends you to.</span></a>
<a class="card" href="checklists.html"><span class="ct">Checklists →</span><span class="cd">The other thing that remembers what you are in the middle of.</span></a>
</div>
</div>
</div></div>

## The details

A stock story is written by a person: someone wants something, there is a belief the events exist to
test, a turn where it stops being what it looked like, and an ending that means something. It is told
in its author's recordings, anchored to the galaxy by objectives, begun by you, and advanced by your own journal and by the D47 settings and activities it asks for.

The drive behind it is to add story to a sandbox, which sandboxes deeply lack. It is deliberately
**not** a checklist of things to complete.

### What an objective can be

Every trigger is a comparison on a structured field rather than on a name:

| Trigger | Matched on | Never on |
|---|---|---|
| Arrive at a system | the system's id | its name |
| Set a course to a system | the system's id in the last hop of `NavRoute.json`, read after a `NavRoute` event while d47 runs and after the objective appeared, or an `FSDJump`, `Location` or `CarrierJump` into it | its name, an `FSDTarget`, or a hop before the last |
| Dock at a station | the station's market id | its name — a carrier's name is player-chosen |
| Land on a body | system and body ids, in a `Touchdown`, or in a `Docked` at a surface port whose `ApproachSettlement` gave that body | the body's name |
| Scan a body | system and body ids | the body's name |
| Reach a rank | career and a number, or +1 for one rank up | any rank word |
| Board a ship | the hull's type | the ship's name |
| Collect the Ancient Key at a Guardian beacon | a `CollectCargo` of `ancientkey` while in a Guardian beacon system's id (the beacon's three pylons are charged with laser or railgun fire and its core scanned first) | a `DataScanned` alone, or the key collected in any other system |
| Fit out a ship that can reach the beacon | a `Loadout` whose modules include a fuel scoop and whose `CargoCapacity` is 1 or more (a cargo rack), or a `CarrierBuy`; `MaxJumpRange` is never read, and a range stored in the objective is only the figure in its "easier with" sentence. An `FSDJump`, `Location` or `CarrierJump` into the beacon's system, or a `CarrierBuy`, also meets it, in any ship | the ship's hull or name |
| Collect bounties | `Bounty` events | anything else |
| Earn kill bonds | `FactionKillBond` events, optionally for one `AwardingFaction` | the faction fought |
| Earn kill bonds on foot | `FactionKillBond` events while the Commander is on foot: after a `Disembark` or a `DropshipDeploy`, or a `Location` or `CarrierJump` with `OnFoot` true, and before the next `Embark` | a kill bond earned in a ship or SRV |
| Complete missions | `MissionCompleted` events, optionally for one `Faction` and a mission family that starts the internal `Name`, such as `Mission_Courier`, `Mission_Scan` for a planetary scan job, `Mission_Hack` or `Mission_OnFoot_Hack` for a Hack mission from a ship or on foot, or `Mission_Disable` for a settlement Disable mission | the mission's title |
| Sell tons | `Count` in `MarketSell`, optionally of one `Type` or at one `MarketID` | the commodity's display name |
| Refine tons | one ton per `MiningRefined`, optionally of one `Type` | the commodity's display name |
| Step out on foot | `Disembark` onto a planet, not a station, optionally on one body | anything else |
| Collect items | `Count` in `CollectItems`, optionally of one `Type` or `Name` | the item's display name |
| Analyse organics | `ScanOrganic` with `ScanType` `Analyse`, optionally of one `Genus` | `Log` and `Sample` scans |
| Map bodies | `SAAScanComplete`, optionally of one body | anything else |
| Survey signals | `SAASignalsFound` with a `Signals` entry of one type, such as `Thargoid` or `Platinum` | the body's name |
| Land at a wreck | `Touchdown` at a `$Settlement_Unflattened_Wrecked…` destination, of one type; unfiltered, only `Unknown`, a crashed Thargoid ship | the destination's display name |
| Log codex entries | `CodexEntry`, optionally of one `Category` or `SubCategory` (Biology, StellarBodies, Civilisations or Guardian), and with `new` true only an entry whose `IsNewEntry` is true, the first time it is logged in a region | the entry's name |
| Picture a new codex entry | the Commander saves their own picture (from a new capture, on the entry's page in the main window) for an entry whose `CodexEntry` with `IsNewEntry` true was logged in that region after the objective appeared, and the entry is on record | a picture for another entry, one saved before the entry was logged, one set from the Codex catalogue for a missing kind, or a **Re-crop** |
| Picture a known codex entry | the Commander saves their own picture, after the objective appeared, for an entry on record in that region | a picture for a Missing entry, a **Re-crop**, or a picture the entry already had when the objective appeared |
| Sell data | credits from `SellExplorationData`, `MultiSellExplorationData` and `SellOrganicData`, optionally one of the two kinds | anything else |
| Salvage cargo | `CollectCargo`, optionally of one `Type` | the cargo's display name |
| Drop into a signal source | `USSDrop`, optionally of one `USSType` | the source's display name |
| Rescue | `Count` in `SearchAndRescue`, optionally of one `Name` | anything else |
| Reach an engineer stage | `EngineerProgress` for one `Engineer` at `Invited` or `Unlocked`, either form; an on-foot engineer appears only in the startup list | the engineer's display name |
| Launch the SRV | `LaunchSRV` events | anything else |
| Hire crew | `CrewHire` events | anything else |
| Apply suit mods | each mod in `SuitMods` for a `SuitID`, or in `WeaponMods` for a `SuitModuleID`, that the previous `SuitLoadout` for it lacked, optionally one mod name such as `suit_nightvision` | anything else |
| Change livery | a `Loadout` whose cosmetic slots (`PaintJob`, `Decal1` to `Decal3`, `ShipName0`, `ShipName1`, `ShipID0`, `ShipID1`, `EngineColour`, `WeaponColour`, `StringLights`, `VesselVoice`, `Bobble01` to `Bobble10`, `ShipKit*`) differ from the previous `Loadout` for the same `ShipID` | anything else |
| Buy a fleet carrier | a `CarrierBuy` event, not for a squadron carrier | anything else |
| Jump the fleet carrier | a `CarrierLocation` whose `SystemAddress` differs from the last one seen for the same `CarrierID`, for a carrier whose `CarrierType` is not `SquadronCarrier` | the carrier's name |
| Join a wing | `WingJoin` or `WingAdd` events | the other player's name |
| Join another Commander's crew | `JoinACrew` events | the captain's name |
| Join a squadron | a `JoinedSquadron` event | the squadron's name |
| Found a squadron | a `SquadronCreated` event | the squadron's name |
| Take part in a conflict | a `FactionKillBond` whose `AwardingFaction` is one side of an active or pending war or civil war in the system the Commander is in; or a `MissionCompleted` for one side of an active election whose `FactionEffects` mark influence in the election's system. Optionally one `WarType` (`war`, `civilwar` or `election`) and one side | anything else |
| Boost off a jet cone | `JetConeBoost` events, optionally one star: `neutron` for a `BoostValue` of 4 or more, `whitedwarf` for less | anything else |
| First footfall | a `Disembark` onto a body whose `Scan` said `WasFootfalled` false, each body once | a body already walked on, or a second disembark there |
| Discover a body | `Scan` events with `WasDiscovered` false, each body once, optionally one class: `Earthlike body`, `Water world`, `Ammonia world`, `Gas giant with water based life`, `Gas giant with ammonia based life`, or `N` for a neutron star | a scan of a body already discovered, or any other class |
| Deliver to construction sites | the `Amount` of each `Contributions` entry in a `ColonisationContribution`, optionally of one commodity `Name` | a `MarketSell` at a construction site's market |
| Fly to a Guardian site | an `ApproachSettlement` whose `Name` starts with `$Ancient`, in the objective's system and body ids | a settlement of another name, or on another body |
| Scan a tourist beacon | a `DataScanned` of type `$Datascan_TouristBeacon;` while in the objective's system id | any other data scan type, or a scan in another system |
| Drop out at a generation ship | a `SupercruiseDestinationDrop` whose `Type` equals the ship's name, such as `Generation Ship Lycaon`, in any system | a drop at another megaship, a `DataScanned` of `$Datascan_ShipUplink;`, or a tourist beacon scan |
| Claim a system | a `ColonisationSystemClaim` event | anything else |
| Unlock at a tech broker | a `TechnologyBroker` event whose `ItemsUnlocked` holds a module symbol of one tech broker item, such as `Guardian FSD Booster` | an unlock of another item, or an item the Commander is known to have unlocked already |
| Pledge to a Power | a `PowerplayJoin` event, for the named Power or for any Power when none is named | a join to another Power, or a `PowerplayDefect` |
| Reach a PowerPlay rank | a `PowerplayRank` event whose `Rank` is at least the asked rank | a lower rank |
| Work for a faction | `+` marks in the `FactionEffects` of a `MissionCompleted` for one faction, optionally in one `SystemAddress`; `++++` counts as four | anything else |
| Change a D47 setting | the setting has the value the author names, or any value but its default when they name none, whoever set it: you, a hotkey, a phrase or the model. If it has the value when the objective starts, the objective is done once its opening lines are said | another Commander's value for a setting each Commander has their own of, such as the home system. While the story is off or paused nothing is done; the value counts when it runs again. The story never changes a setting |
| Do something in D47 | an activity from a fixed list, such as `search for a station`, done by a `search_stations` run, or `add a checklist line`, done after the objective appears, whoever started it: a page, a hotkey, a phrase or the model. The list changes count too: `add a bookmark`, `remove a bookmark`, `create an expedition`, `add an expedition stop`, `set a watch`, `add a map layer`, `remove a map layer`, `create a character` and `finish a checklist line`. A bookmark or stop may name a `system`, matched by `SystemAddress` when both sides have one, else by name; a layer may name a `name`, its Layers picker title. So do the media: `listen to a podcast`, `listen to a book`, `watch a video` and `listen to music`, counted in minutes played, 1 to 60, that add up across pauses; `pause a podcast`, `pause a book`, `pause a video` and `pause the music` from the page, a phrase or a media key; `add a podcast`, `remove a podcast`, `add a book`, `remove a book` and `add a video`. A podcast may name its show and a book or video its title. An add or remove that names its subject is done when the subject is already there, or already gone, once the objective's opening lines are said, an expedition stop on the active expedition; it counts to 1. Counted; another page of search results is another search | a call the argument guard refused or that returned an error, a run of another tool, or one made before the objective appeared. A bookmark renamed, a character edited, a layer ticked that stays on the map, a file loaded at startup, and a checklist line found complete on the first read or in a list changed outside D47. Paused, stalled and loading time; a pause D47 makes for push-to-talk, an alert, a story or another medium starting; a Project Gutenberg book whose download failed |

Every trigger after the seventh is counted except the engineer stage, the beacon-reach objective, the tech broker unlock, the PowerPlay pledge and rank, the site objectives, the setting objective, and the once kinds (carrier buy, squadron, squadron founding and system claim), which each fire once. A counted objective fires when its total reaches its count, and only what happens
after the objective before it has fired counts. It has no place of its own; a chapter that needs it done
somewhere puts an arrive or dock objective there first. The card shows the running total, such as "Kill bonds
for LTT 7786 Labour: 3 of 8", and a catch-up after d47 was closed rebuilds it from the journal. The ship's core also says
the total as each counted objective moves forward, such as "3 of 5 bounties collected.", as written and with no model call; an
objective counted in tons or credits says it at each quarter of the count, and the increase that completes the objective
is left to the beat's own line. These
mission families are set aside, and no objective uses or counts them: `Mission_Massacre_Skimmer`,
`Mission_DisableMegaship`, `Mission_RS_` and `Mission_DS_`.
Illegal families are any whose name contains `Illegal`, `Mission_OnFoot_Heist` and `Mission_OnFoot_Sabotage`. Any completion of the family still counts, whatever its target. While an illegal mission objective is current, approaching the target settlement of a live mission of that family makes d47 say once per mission that the job is a crime there.

A suit mod or livery change is seen when the next `SuitLoadout` or `Loadout` is written, so the objective may fire some minutes after the change. A suit, weapon or ship with no earlier loadout is only remembered: its first loadout counts nothing. A livery objective names no paint job, kit or decal. The first `CarrierLocation` seen for a carrier sets the baseline and counts nothing; a squadron carrier's is ignored.

**Conflict and faction objectives.** A conflict objective counts taking part, not winning: a conflict lasts days and other players move it. The side is the faction the first counted contribution went to, and contributions to the other side do not count. A bond in a system with no active or pending conflict does not count. d47 reads the conflicts from the `Conflicts` of `FSDJump`, `Location` and `CarrierJump`, as they stood when the Commander last arrived, so a war that began after that arrival is not seen until the next one. A conflict objective may name no faction and leave the Commander to find one. A faction objective counts mission marks only; trade, data sales and bounties do not count as faction work.

A text filter ignores case and any `$…;` wrapping, so `Tritium` and `tritium` are one type, and `Thargoid` matches `$SAA_SignalType_Thargoid;`. An engineer objective at `Invited` is also met by `Unlocked`, and by the startup list that names every engineer. An on-foot engineer is written only in that startup list, so an engineer objective naming one fires at the first login after the stage is reached, not at the moment.

Nothing a stranger can choose — a ship name, an in-game message, a mission title — can be a
trigger. That is the safety property stated as a type rather than as a promise.

### People may be invented. Places may not.

A story's author may invent a contact, a rival, a voice on a wreck's log. The places are real: every system, station and
body in a story is checked against the galaxy when the story is built.

**A stock story's cast can be talked to.** A character of the running stock story is on the Story
[comms channel](comms.md#choose-who-your-comms-key-reaches) once a line of theirs has played. The narrator is not
on it, the Commander who speaks in a story is not on it either, and the story's core is talked to as your core when it is the one aboard. While a character is selected, what you
say on the comms push-to-talk goes to them, with no time limit and no limit on replies. They speak only when you speak to them,
and answer in the first person, in the [voice chosen for them](#cast-voices), with their picture shown and their comms signal as
weak as it is on their recorded lines. Push-to-talk still goes to the ship.

The language model is given the character's name, who they are to you, who they are, your notes on them, and what they know: every line
said and every objective you have completed so far, in each chapter where they have spoken or been aboard. It is given
nothing from a chapter they were not in, no objective you have not completed, and nothing you have not reached, so they say they do not know. A
character aboard also reads your ship's state; any other knows only where you are. Going back to an earlier chapter on the bench takes away what was said from there on.
A reply that contradicts your ship, such
as one counting on a fuel scoop you have not fitted, is not said. With no language model the story plays in full, and talking to a
character says that no language model is set. The character is
offered no tools, so nothing they say can act on the ship. Each reply is one model call, counted in your
spend like conversation, and is kept on the story's page on the Story bench from the member, with their picture
and the clip it was spoken in, below what you said. No one is on the Story channel while the story is paused or
switched off, or while the game runs without Odyssey. Ask the core whether one
of them was real and it says they are someone in the story. The notes you keep on a cast member on the
**Characters** page are added after the story's own description of them, so their replies follow both.

### Where you are in it, and what it says

An objective speaks when it fires, and hands over to the next one in the same breath:

```text
The log's last entry is dated the day the beacon went quiet.
Next: dock at Maren Anchorage in Dyson's Hollow.
```

The hand-off names the place, the act and why the Commander goes — never the next objective's title or its
line, which is the spoiler rule holding. A scan's hand-off says *how*, because "scan X" sent a
Commander looking for a detailed surface scanner when the ship's own scanner was what the story
meant. It also says that going there counts: a body already scanned writes no second `Scan`, so a
scan objective is satisfied by the approach as well, and a story cannot strand a Commander on somewhere
they had already been.

**No counts where you read.** The card says the story's name and where it is — *not yet begun*, the
current objective's title, or *finished*. *Objective 3 of 7* is checklist language and stays off the card.

### The NEXT strip

On the full panel, under the title rule of every tab, a one-line NEXT strip shows the story's next objective
with its system and a copy glyph. When you are also working a campaign front, a Story and BGS toggle
appears at the right end of the strip. Campaign shows the first sentence of the front's next action, the
front's kind and the faction it concerns, and the glyph copies the system. With only one of the two, the
strip shows that one and no toggle. The choice is kept across restarts and is the same on the desktop and in
the headset. The mini panel has no strip.

### Nothing here is callable by the model

Beginning and abandoning a story are your acts, on the panel. So are pausing and resuming
a stock story, by voice or by the **Story on** checkbox, and asking for its last lines again. The core can
*read* the story — that is what it is for, so it can play off it — and can change nothing about
it. A hostile message arriving in your comms panel cannot propose a story, end one, or delete one. An activity the core runs for you, such as a station search you asked for, can complete an objective that asks for it.

It also costs nothing: none of this is on the advertised tool surface.

### Your story

Every objective said is also kept as a written message, from whoever said it, so a line said during a fight
is not lost. A stock story's lines are listed on that run's page on the **Story bench**, below. With one
chapter under way, **Your story**, the first sub-tab of the Stories tab, is that chapter's page; otherwise it lists the stories
under way, and a chapter opened from the list takes the whole width. A message that was spoken has a
**Play** button that plays the clip it was spoken in; see [Spoken messages keep their clip](speech.md#kept-clips).

The messages live in `data/messages.json`. The file holds the most recent 200; past that the oldest read
message goes first. A stock story's lines are also kept in the story's own record in `data/story-runs/`,
which has no limit; see [Spoken messages keep their clip](speech.md#kept-clips).

Abandoning a story, or shelving it by switching to another, keeps the messages it posted, as finishing one does.

### Story bench {#story-bench}

Open **Story bench** on the Stories tab, after Catalogue. It lists your stock-story runs in four groups:
**Active**, **Shelved**, **Finished** and **Stopped**, the last naming whether the run was abandoned or ended.
Each row shows the title and its state, then Chapters, Picked and Last line, the time of the newest line in the run's record, or a dash when the run has none.

A shelved run has **Switch to**, and so does the **No story** row below the shelved runs. Either opens a
confirmation naming the story to be shelved and what comes back. **Switch** shelves the active story and makes
the chosen one active again; on **No story** the active story is shelved and none is active. A chapter
being started refuses the switch.

**Open** on any run shows that run's page one level below the Story bench, named by the story's title. A strip gives its state,
chapters so far, and the days it was picked and last spoke. Below it are every line the run's
record holds, in order, in one section per chapter with the chapter's name and the day of its first line. A line
said between chapters is listed under the chapter before it. Each line shows
the speaker's picture and name, its kind (Objective or Story line, and Clue, Reaction or Ending on an old run), the time and the
text, **Play** and **Play from here**. Play plays that one line through the same player as Play all and then stops; a kept clip is played as a message's Play does, a clip in your own voice included. **Jump to** has two lists that open in the page: **Chapter**, then **Objective** within that chapter.
Choosing one scrolls the page to it. A run from before the record was kept says **No lines kept** and shows each
chapter's text as it was told instead.

**Play from here**, on every line, plays the run's lines in order from that line. **Play all**, at the end of the Jump to row, plays them from
the chosen chapter or objective. The line playing is marked **▶ Playing** on a cyan
ground, and a playback box opens over the window, and over the headset's big panel, half the width of the window. Its head says
**Playing 23 of 142 · Ysolt Garrow** with the chapter's name and the line's time, then the speaker's picture whole on black, or for a line a ship's core spoke that core's speaking clip, which moves while the line is heard and holds still while paused, a
progress line, the speaker's name with the time played, the line, and **Pause**, **Next** and **Stop**. A single line's Play
leaves out the count and **Next**. **Stop**, Escape and closing the box end the playback. While it plays, as while a single line's Play does, other speech is silenced: an answer, a callout or radio chatter
from anywhere else is dropped, not saved for later. Music, ambience and cues play as usual. A danger alert pauses
playback and is spoken; so does pressing push-to-talk, whose turn runs and whose reply is spoken, and the box says
**Paused for push-to-talk. Press PLAY to carry on.** Playback stays paused until you press **Play**, which plays the
paused line again from its start. It keeps playing when you leave the page. The shut-up control, or **Play** on a
message, stops it. **Play** on a single line replaces it with that line.

The mini panels, on the desktop and in the headset, have no buttons, so while a playback runs they show a read-out in place
of their text. The avatar slot shows the playing line's picture whole, or for a line a ship's core spoke that core in place
of the core aboard, speaking while the line is heard and idle while paused, with a 3px progress line along its bottom edge, cyan
or amber while paused. Beside it are the head, **Playing 3 of 6 · Ysolt Garrow** or **Paused · …** with the time played
(a held line shows its countdown), the line, which scrolls by itself to reach its end as the clip does, and the hint
Say: “play”, “pause”, “next” or “stop”. When the playback ends the panel shows what it showed before.

A stock story's line plays the author's recording from the story's media file. A recording that cannot be played, and every
recording while speech is switched off, is shown for reading as below and is never spoken in another voice.

Any other line whose clip was not kept says **No clip kept. Played, it is spoken again in the speaker's current voice.** That
covers a line posted with speech off, one whose synthesis failed, one in a voice you deleted, and a clip file that is
missing or cannot be read. Play or Play all speaks it in the voice its speaker has now: a cast member in the voice chosen
for them or else the story's own, the Narrator's and a core's from the current voices. Each one is billed as speaking any line
is, by the provider that voice belongs to. The new clip is kept in the run's record, so the line is synthesised once. During
Play all the next such line is made while the line before it plays, and while a line is made the box reads
**Speaking again · 24 of 142** with the speaker and a gauge. A line in a voice you asked to forget, your own
recording or a deleted custom voice, is never spoken again in it.

A line that cannot be spoken, because no voice provider is set up, the provider fails, or its voice was forgotten,
is shown for reading instead: half a second a word, at least four seconds, and then Play all moves on. The box
reads **Shown for reading · 25 of 142** with a countdown, and a **No voice for this line** notice says why, with the
provider's error. Pause and Next work as for a spoken line; Play after a pause shows the line again from the start of its time.

**Delete** is on every Finished and Stopped row and on the page of every run but the active one. It asks first:
**Delete this run of** the story's title, with the run's line count and **Clips on disk**. **Delete run** removes the run
from the story file, its folder of lines and clips, its archived chapters and its local rating vote; a vote already
sent is not withdrawn. The story stays in the Catalogue, and picking it again starts a new run. The active run cannot be
deleted. **Delete** on a shelved run's page opens **Abandon it first**, because a shelved story can come back; **Abandon**
there abandons the run, and it can be deleted afterwards. Deletion cannot be undone.

By voice, "switch to the story" and a shelved run's title does what **Switch to** does, without the confirmation, and
"play back" and a title opens the page of the newest run with kept lines under that title and starts **Play all** from
its first line. "Switch to the story" is the whole phrase: "switch to" alone also switches cores, Commanders, tabs and
the game, so a story called after a core still switches by this phrase. Where a title has several runs the newest is meant.
Both are the Commander's alone, and the model is refused them.

With no runs the page says so and offers **Open the Catalogue**. Started with `D47_STORY_BENCH=1`, the Jump,
Beats and Checkpoints sections for testing the active story follow the list; without it they are absent.

With the bench on, `D47_STORY_FOLDER` can name a story folder built by `D47.StoryBuild build` or the story site, and the
story is played before it is published. Without the bench switch the variable does nothing. The folder's `build` folder is
read in place and nothing is copied into the stories folder: `card.json` and `story.json` give the story, `media/<line id>.mp3`
its recordings, and `media/<picture id>.jpg` and `cast/<cast id>.jpg` its pictures. The story joins the Catalogue with
**Unpublished** after its genre, replacing a published story with the same id. It can be picked with no media file, a download is
never tried for it, and a story list fetched from the release does not end its run. A line with no recording yet is shown as
text with **Not recorded** beside it, and a line picture with no file shows its speaker's portrait, or the core aboard. A
replayed line with no recording says **This line's recording cannot be played. The line is shown instead.**

The **Jump** section lists every chapter as `Chapter 4 · <title> · Catalyst`, with the beat it is in, and
**Jump** starts the chosen chapter at once; the chapters before it count as skipped. **Next objective** and **Checkpoints**
follow it, and a checkpoint names the chapter's beat. When a story folder is set, a **Story folder** section has **Reload**, which reads the
folder again after a rebuild. The chapter under way starts again when its text has changed and otherwise stays as it is. A
folder that cannot be read leaves the story as it was and says why. None of this is a tool, a phrase or offered to the model.

### Stock stories

Open **Catalogue** on the Stories tab for the stock stories. Each one is written by a person from its first line to
its last, and D47 plays it as it was written: no language model writes, changes or adds a line. A story can be
published before it is complete, and its author adds the later chapters as they are written. Until stories are
added to the catalog the page says "No stories yet." Each story is a card with its title, its genre, its core if it has
one, "Unfinished" if its author is still adding chapters, its tagline and a blurb. Each card has the story's cover at its left, 160 by 240 and never cropped or stretched, then the title, the genre line, the tagline, the blurb cut at four lines (three when the title or genre line wraps) and the rating; the cast is not on the card. A card is at least 460 wide, so two stand side by side in a window 922 wide or more, and on the VR panel at its default size. A story's page shows the cover at 288 by 432 beside the title, genre line, tagline, the whole blurb, the rating and **Begin story**, with the cast under it. A story's page opens alone, the full width of the page up to 900 wide, with the breadcrumb leading back to the Catalogue; no list is drawn beside it. A story whose cover is not on disk is drawn with no cover and no gap, and the cover appears when it arrives. The current story's card on **Your story** has the same cover, where the story stands, the tagline and the next objective, with its buttons in a row under the card. The sentence at the top reads "Show all stories with ANY RATING sorted by CATALOGUE ORDER". It narrows the list by star rating and sorts it by catalogue order, by genre or by highest rating. The sort by genre puts the genres in order from A to Z, and keeps catalogue order within a genre.

A story is a row of chapters. Each chapter has objectives, and each objective is met by something the journal
records, by a D47 setting that has the value it asks for, or by a D47 activity it asks for. **Begin story** starts chapter one. The next chapter starts as soon as the one
before it is done; no part of a story waits for a day to pass. Every Commander gets the same objectives, whatever they
fly and whatever their ranks. A story needs no language model. Galaxy search is used only for a chapter that sends you
to a station near you, which D47 finds when that chapter starts. When the search fails, the chapter does not start, the
story's page says why, and **Try again** repeats the search.

Every line is said word for word, in the order it was written. Where the author wrote no line, D47 says nothing.
The lines of one chapter are all said before the first line of the next, and a line waits while you are in danger.
When the last objective is done and its lines are said, the story is **Finished**. No message follows it.

An unfinished story is not Finished at its last published chapter. It waits there, and **Your story** and the Stories mini
panel say "Chapter 6 is done. The next chapter is not published yet." When its author publishes more, D47 downloads the
story again and the next chapter starts by itself. If you are still on the last published chapter when that happens, the
lines that would have closed the story there are not said. A waiting story can be shelved, switched off or abandoned like any other;
a shelved one starts its new chapter when it is active again.

#### Who speaks

Every line plays the recording the author made for it. See [Who speaks a story line](#story-speakers).

#### What a stock story leaves alone

A stock story never reads or changes your Backstory, and never takes a core away from you: every Guardian core can be
chosen at any point. Its objectives are its author's and nothing changes them. **Mark done** works as on
any story and passes an objective you cannot do.

While a stock story runs there are no hints at what is to come and no remarks about what you do. A character you
have met answers when you [talk to them](comms.md). The NEXT strip shows the objective and its count.

#### What the language model is told

With a language model set, the core aboard can talk about the story you are in. It is given the story's title, genre,
tagline and blurb, the lines you have heard so far and the current objective, and is told to add nothing to the story. It is
never given a line, an objective or a chapter you have not reached.

#### A shelved story

You have one active story at a time, running or paused. **Switch** shelves the active story and starts another, or
goes on with one you shelved; it never abandons one. A shelved story gives no objectives and says no lines, and has no
objective on the panel. **Continue story** on it, or **Switch** to it, goes on from where you left it. Any number of
stories can be shelved. To end a shelved story, make it active and **Abandon** it.

**Abandon** ends the story. **Abandon** on the current chapter's page ends the story too, as it does on the Catalogue;
that page also has **Story on**, which pauses the story. Stories are kept in `data/story.json`. When a story is picked
again, the earlier run stays there.

A story that is withdrawn ends by itself. Runs of the old form, in which a model wrote the chapters, ended the first time
D47 started after that change, and a Commander whose Backstory was that story's words got their own back. From then on a run ends when the list of stock stories, fetched when the Stories page
first opens in a session or at startup while your story waits for its next chapter, no longer has its story. A failed fetch, or no list, ends nothing. A story played from your own
folder on the Story bench is not ended. The run's page says "This story was withdrawn, so it has ended.", and when it was
your current story the ship posts the same sentence as a message under the story's title. Its chapters, messages,
recordings and log stay and the Story bench still opens it.

Stories need Elite Dangerous: Odyssey, because most of them use it: on-foot missions, settlements, exobiology and suits.
D47 reads the `Odyssey` flag on each `LoadGame`. When the last one says `"Odyssey":false`, the Stories page says why
stories are off, **Begin story**, **Continue story** and **Switch** are disabled, and a running story starts no chapter. The
next `LoadGame` with Odyssey brings the story back where it was, and a story you switched off stays off. Before D47 has
seen a `LoadGame`, stories run.

### How stock stories are downloaded

Stock stories are files on the `stories-2` release of the repository. The first time the Stories page
opens in a session, D47 fetches `index.json` into `data\stories`, shows the stories already on disk at
once and redraws when the new list lands. The list's cards carry `"format": 2`; a card with any other format is ignored.
With no release, or an empty list, the Catalogue is empty. When your story waits for its next chapter to be published,
D47 fetches the list at startup instead, so the chapter arrives without the page being opened.

A story is two files:

- `<id>.sealed` holds the whole text, packed so that opening it does not show you what comes next. D47 never shows a
  part you have not reached.
- `<id>.media.zip` holds one MP3 for each line, named by the line's id, and one JPEG for each picture a line is shown with.

Opening a story's page fetches whichever of the two is not on disk, and the page says how far the download has got:
"Downloading this story: 40%". A story cannot be picked until both are there. **Begin story** before that fetches them,
reads **Downloading** while it does, and starts the story when both files are in place. D47 checks the media file against
`mediaSha256` on the story's card and the text against `sealedSha256`, and keeps neither file unless both are right. On a
failure the page says "The story could not be downloaded. Check your connection and try again." and nothing starts. At startup,
a story that is running or paused and has a file missing is fetched. A chapter that comes due while a file is missing
starts once the files land.

A story can be published again with changes. Each time the list lands, a story on disk whose text or media file has another
SHA-256 than its card gives is fetched again, and only the file that differs. The new file replaces the old one only once it
is complete, so a failed fetch leaves the old one. A cover or a portrait is fetched again when its SHA-256 differs from
the one in `pictureSha256` on the card. A running story reads the new files from its next line.

### Story ratings {#story-ratings}

D47 can show every stock story's average rating, from 1 to 5 stars, and send your own. Ratings live on
a Worker at `https://d47-ratings.dseelinger.workers.dev`, not on GitHub. The first time the Stories page
opens in a session, D47 fetches every story's average and vote count. A story's stars are the average
rounded to the nearest half, so 3.74 is 3.5 and 3.75 is 4. The Stories page can keep only stories of a
least star rating, 4, 3, 2 or 1 stars and up, and can sort by highest rated: more stars first, then more
votes, then catalogue order. A story with no votes fails every star filter and sorts last.

Only a story you have picked can be rated, in any state. Your vote is kept on the story in
`data\story.json`, with a flag while it, or taking it back, has not reached the Worker. A vote carries
the story, your stars and a random number made on this PC the first time you rate, one per Commander and
kept in `data\story.json` with that Commander's stories. It is not your donation identifier, and your
Frontier ID is never sent. Reinstalling without `data\` makes a new number, so one person can then vote
twice. No voice command or model tool rates a story.

Each card on the Stories page shows its stars and vote count, or five empty stars and "(No ratings yet)". The **Rating** and **Sort** words
in the Catalogue's filter sentence set the least star rating and the order, and **Clear filters** resets
them. The sort by genre is always there; with **Story ratings** off, the sentence has no **Rating** word and **Sort** offers only catalogue order and genre. A story's page shows its average under the title. For a story you have picked it also shows
**Your rating**: click a star to rate, click your current rating again to take it back, or use Left,
Right and Delete once the stars have focus. A vote that could not be sent says so, and is sent again
the next time the Stories page opens. When the averages cannot be fetched, every story shows as unrated,
with no error, and they are asked for again the next time the page opens.

**Story ratings**, on by default, is in the Stories settings. Off, nothing is fetched or sent and the
Stories page shows no ratings.

### Cast pictures

A story's cover is downloaded with the list as `<story-id>.cover.jpg` into `data\stories`, named by `cover` on its card; an unpublished story's cover is `cover.jpg` in its folder's `build` folder. A character has a portrait, downloaded with the list as `<story-id>.<cast-id>.jpg` into `data\stories`. A line may also
have a picture of its own, which comes in the story's media file. Wherever a line is shown with a picture, D47 shows the
line's own when it has one and its speaker's portrait when it has not: on the chapter's page, on Your story, on the
story's page on the Story bench and on the Conversation page. Pressing the picture opens it full size.

While the line plays, and while it is played again from the Story bench or Your story, the
avatar shows the same picture whole in place of the core aboard: in the main window, on the mini panel, and on both
VR panels. When the line ends, the core shows again. A speaker whose picture is not on disk leaves the avatar
showing the core.

Beside a character's portrait in the Cast section of the story's page, **Change picture** opens a file picker for a PNG, JPEG, BMP or WebP file under 10 MB.
D47 reads it, scales it to at most 1024 px on the longer side and keeps it as
`data\pictures\<story-id>.<cast-id>.png`. A file
that cannot be read as a picture is refused with the reason, and nothing is written. From then on every
message with that portrait, earlier ones included, shows your file. It replaces the portrait only: a line with a picture
of its own keeps it. **Use the default**, on Commander › Assets › Characters, deletes it, and the
story's own picture shows again. Your pictures stay on this PC; nothing is sent anywhere, and the model
has no tool for them.

```csharp
public string? For(StorySpeakerShown? speaker) =>
    speaker is { } shown && IsName(shown.Picture) && (shown.Primary || Find(shown.Picture) is not null)
        ? shown.Picture
        : null;
```

### Who speaks a story line {#story-speakers}

Every line of a stock story plays the author's recording of it, word for word, on the speech channel. The one exception is a
line with your Commander's name in it: the recording says "Commander" there. No voice provider is called, so a line costs
nothing and needs no key, and no voice you set in Settings changes it.

- **The narrator's** lines show the Narrator's name and portrait.
- **The story's core** shows its own name and avatar, whichever core is aboard. The **Guardian Voice Effects** you set
  for the ship are not applied to it.
- **The Commander's** lines, in a story that gives them some, show the name "Commander" and a portrait that is the same in
  every story: a pilot in a black helmet, with no face visible. It is not your own picture. They are heard in person, in one
  recorded voice for every player, because D47 does not know whether you are a man or a woman.
- **A character's** lines show their name and portrait. While they are away from your ship they are heard over a comms link
  where the author gave them one, and in person while they are aboard. D47 never introduces a character; their own first
  line does.

The panel shows the line's written text. The recording may say it a little differently, where a name is said another way
than it is spelled. Where the author put your Commander's name in a line, the panel shows your name, the recording says
"Commander", and a language model is given "Commander". A name that is all capitals in the journal is shown with only the
first letter of each word a capital, and before D47 knows your name the panel shows "Commander". System names are said and
shown as written.

A recording that is missing or cannot be decoded is logged, and the line's text is still shown and the story goes on. With
speech switched off, every line is shown and nothing plays. Each line is kept on the story's page on the Story bench under
its speaker's name, and **Play** there plays the same recording.

```csharp
public sealed record StoryRecording(string Story, string Line, double? Link = null);
```

#### A story needs no voice set up

A stock story can be picked and resumed whatever voices are installed here, because its lines are recordings. It needs no
provider key, no download of Kokoro or Chatterbox, and no voice chosen for a character. With the ship's voice provider set
to None, speech is switched off: the story can still be picked, its lines are shown, and the recordings do not play.

### Cast voices {#cast-voices}

The voice chosen here is only for talking to a character: it is the one they answer you in on comms. It never changes a line of the story, which
plays the author's recording. A recording is never used for an answer. The narrator, the story's core and the Commander have no voice here.

While a story is yours, its page has a **Cast** section listing the characters whose lines you have heard, and no one else. Each block, two across, shows the character's picture at 120 by 120, name, their role (who they are to you in the
story, such as "The search-and-rescue coordinator at Ebbrells Watch") and **Change picture**. It has no voice line, **Play sample** or
**Change voice**: the story's lines are recordings, and the voice a character speaks in when you talk with it is chosen on Commander › Assets › Characters.
There each character shows the provider and voice it answers in, with "(the default)" while it is the one paired with it for the ship's
provider, and the row says that the voice is for talking to the character and that their lines in the story are recordings. **Play sample** speaks the character's name
and one fixed sentence in that voice. **Change voice** opens a picker
of every provider that speaks, then of every voice that provider lists, of either gender. Each voice in the
list can be played first; on a paid provider each sample is billed like any line. **Use the default**
returns the character to the voice paired with it on the ship's provider. A character is listed on Commander › Assets › Characters and on the Story comms channel
once a line of theirs has played.

The choice is kept in `settings.json` under `storyVoices`, keyed `<story-id>.<cast-id>`. Answers spoken through a paid provider count in
the speech spend with every other line. If the chosen provider fails a sentence, that sentence is spoken
in the character's voice on the ship's provider, and the character's row on Commander › Assets › Characters says why.

A character is given a voice from the ship's provider's list when their first line plays; when the story resumes, if
they have none yet; and again when you change the ship's provider while the story runs. No character you have not met is
sent. The language model chooses the voice from the character's name and who they are, which is where the story says whether they are a man or a woman;
with no language model, a voice is picked from the list. While the list has enough voices, no
two characters of one story share one, and none shares the ship's or the Narrator's. The pairing is kept in
`settings.json` under `storyVoicePairings`, by provider, so changing back to a provider reuses its
pairing. Your choice wins over it, and **Reset voices** forgets every pairing. Until a character is paired,
it speaks in the crew voice, and its row on Commander › Assets › Characters says so until the pairing arrives. The request sends the names and descriptions of the characters you have met and the provider's voice
list to the language model, which the **Language model** entry under **Privacy and egress** says, and its
cost counts in the spend as the cores' pairing does.

A character you put on a hosted provider sends what they say to you to that provider.
**Privacy and egress**, under text to speech, names each such character, its story and its provider, with
that provider's own disclosure, and `get_data_egress` answers from the same entry. A character you have not
chosen a voice for sends what they say to you to the ship's provider, and the same entry says so whenever that provider is hosted. A
character on Kokoro or Chatterbox adds nothing. Only the panel changes these voices; the model has no tool for them.

```csharp
public static PinnedVoice Voice(
    StorySpeakerShown shown, double? link, IReadOnlyDictionary<string, StoryVoiceChoice>? choices, ShipSpeech? ship)
```

### What you like doing {#career-ratings}

The Stories settings hold eight ratings, one per career, each from 0 to 100 and 50 until you set it. They are kept per
Commander, so two Commanders on one install keep separate values, and a Commander with none set reads 50 for each. When
you ask for a system to make your home, they weigh the work each candidate offers. A value outside 0 to 100 is refused on the panel and by voice. Say "set my
mining rating to 80" or "rate exploration 30", with the number in digits or words. The Commander sets a rating: it is
not offered to the model, which is refused if it asks.

#### Combat {#rating-combat}

How much you like combat.

#### Trading {#rating-trading}

How much you like trading.

#### Mining {#rating-mining}

How much you like mining.

#### Exploration {#rating-exploration}

How much you like exploration.

#### Exobiology {#rating-exobiology}

How much you like exobiology.

#### Passengers {#rating-passengers}

How much you like passengers.

#### Search and rescue {#rating-search-and-rescue}

How much you like search and rescue.

#### Crime {#rating-crime}

How much you like crime.

### Marking an objective done

Only the journal, a D47 setting or a D47 activity, for an objective that asks for one, completes an objective on its own. When you did the objective and the journal missed it, press **Mark
done** under NEXT, beside the ship button, on a story chapter's page, in the
window and on the VR big panel. It asks "Mark "The Anchorage" done? The story moves on as if the journal had shown it." (with
the objective's title), and on **Mark it done** the objective fires: its lines are told, the story waits on the next one, and
a chapter's last objective moves the story on to the next chapter.

Say "mark this objective done", "mark the objective done" or "this objective is done" to do the same without the question.
The phrase marks the running story's chapter. While your story is paused it marks nothing and asks you to resume it
or use the button. With no story under way it says so. A chapter is not marked while the game runs without
Odyssey.

Every objective can be marked. A marked objective
stays fired after a restart, and the logbook names it as marked done by the Commander. The model is refused this tool.

#### `mark_objective_done`

Mark the objective the Commander's story is waiting on as done, as if the journal had shown it. The Commander's choice alone.

```json
{"type":"object","properties":{},"required":[],"additionalProperties":false}
```

### Setting course for the objective

Say "set course for my next objective" to plot to the system the objective names, as "set course for" a system does.
"Set course to" works as well, and the objective can be "objective", "my objective",
"current objective" or "next objective", with or without "the". Say "copy my objective to clipboard" (any of the same
names for the objective, and "to the clipboard" or "to my clipboard") to put the system name on the clipboard. Both take the same objective as "mark this objective done": the running story's chapter.
They refuse when no story is under way, when your story is paused (resume it
first), and when the objective has no system, such as a
rank, bounties or boarding a ship. Nothing is plotted or copied on a refusal. The model is refused these tools.

#### `set_course_for_objective`

Set course for the system of the objective the Commander's story is waiting on, by plotting it in the galaxy map. The Commander's choice alone.

```json
{"type":"object","properties":{},"required":[],"additionalProperties":false}
```

#### `copy_objective_system`

Put the system of the objective the Commander's story is waiting on on the clipboard. The Commander's choice alone.

```json
{"type":"object","properties":{},"required":[],"additionalProperties":false}
```

### Pausing the story

Clear **Story on**, on the Stories page or on the chapter's page, or say "pause the story", and the
running stock story goes quiet until you switch it on again. While it is off no objective is said and
nothing from the story is posted.
Chatter works as it always does, and your Backstory, cores and persona are unchanged.

A place you visit while the story is off does not count. Its objective waits for the next visit. The
switch is kept in `data/story.json`, so it lasts across restarts. Say "resume the story" or tick
**Story on** to bring it back.

Both phrases are the model-free router's, and the model is refused them.

#### `switch_story`

Switch the Commander's story to a shelved one by title, as Switch to does on the Story bench: the running story is shelved and the named one goes on from where it was left. The Commander's choice alone.

```json
{"type":"object","properties":{"title":{"type":"string","description":"The story\u0027s title."}},"required":["title"],"additionalProperties":false}
```

#### `play_story`

Open a story run's page and play its kept lines from the first, as Play all does. The Commander's choice alone.

```json
{"type":"object","properties":{"title":{"type":"string","description":"The story\u0027s title."}},"required":["title"],"additionalProperties":false}
```

#### `story_playback`

Play, pause or skip to the next line of the story playback that is open, as the playback box's tiles do. The Commander's choice alone.

```json
{"type":"object","properties":{"action":{"type":"string","description":"What to do to the playback.","enum":["play","pause","next"]}},"required":["action"],"additionalProperties":false}
```

While a story playback is open, the media keys drive it as the words do: play/pause pauses or resumes it, Next moves to
the next line, and Previous does nothing, because a playback has no rewind. The flyout shows the story's title.

While a story playback is open, playing or paused, four words drive it: "play" or "resume" carries on, "pause" holds it, and
"next", "next line" or "skip" moves to the next line. The words are live only while the playback is open; outside it, "pause"
and "play" act on the podcast if one is playing, otherwise the music, and "next" matches nothing. "Pause" is the Commander's own pause even when the playback is
already paused for push-to-talk. "Next" plays the next line, stays paused at it when you paused the playback, and on the last
line ends the playback. The replies are "Playing.", "Paused." and "Next line.". "Stop", "quiet", "enough", "shut up" and
"be quiet" end the playback and close the box. The model is refused.

#### `pause_story`

Pause the Commander's running story: no objectives or story lines until it is resumed.

```json
{"type":"object","properties":{},"required":[],"additionalProperties":false}
```

#### `resume_story`

Resume the Commander's running story after a pause.

```json
{"type":"object","properties":{},"required":[],"additionalProperties":false}
```

### The story so far

Say "where am I up to", "recap the story" or "what's happened in the story so far", or press **Story so far** on your stock
story's page on the Stories tab, under "This is your story.", in the window and on the VR big panel. D47 plays the lines of
the last objective you reached again, in their recordings, or the story's opening while you have reached none. No model is
called, and the lines are not posted to Messages again. Before the first line has been said D47 answers "The story has not
said anything yet." With no stock story running or paused it says "No story is under way." The model is refused this tool.

#### `recap_story`

Play the last lines the Commander heard of the story under way again. The Commander's choice alone.

```json
{"type":"object","properties":{},"required":[],"additionalProperties":false}
```

### Chapters and beats of a stock story {#clues}

A stock story's author groups its chapters into beats and can give lines to eight moments: the start and the end of the
story, of a beat, of a chapter and of an objective. They are said in this order:

1. When a chapter starts: the story's own opening lines if it is the first chapter, the beat's if the chapter is the first
   in its beat, the chapter's, then its first objective's.
2. When an objective is done: its closing lines, then the next objective's opening lines.
3. When the chapter's last objective is done: that objective's closing lines, the chapter's, the beat's if the chapter is
   the last in its beat, and the story's if it is the last of all. In an unfinished story, the author's `unfinished:` lines
   take the place of the story's, and the story's own closing lines are not said until its author has finished it.

A character comes aboard, or leaves, when the chapter's own opening lines start or when an objective is done, as the author
says. A line already said is not said again after a restart; D47 goes on from the first line you have not heard.

### Where it lives

`data/adventures.json`, beside the executable, per Commander, and hand-editable like everything
else D47 writes. Only two things are stored — the definition, and the moment you began. Everything
else is worked out from your journal each time, which is what lets a story you flew with D47 closed
be up to date the moment you open it.

A stock story keeps only its current chapter and the one before it in `data/adventures.json`. When a
chapter begins, every earlier chapter of the story moves to `data/story-chapters.jsonl`, one chapter
per line, with when each of its objectives fired; when a story is abandoned or finished, all of
its chapters move there. A shelved story keeps its last two chapters in `data/adventures.json`. Archived chapters leave the list on the Stories tab,
and your log still lists their objectives.

### What it does not do yet

- **Branching.** One current objective, and only it can match; an objective
  that would match out of order is ignored rather than banked.
- **Importing** somebody else's story. The store file is already the format, so this is a copy
  and a validate when it comes.
