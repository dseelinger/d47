---
title: Colonisation
group: Knowledge
nav_order: 114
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
<p class="intro">Three steps to knowing how many runs are left.</p>
<section>
<h2><span class="num">1</span> Start a build in the game, then ask.</h2>
<p class="say">Start a build in the game, dock at the construction site once, then say "what does my construction site still need".</p>
<p class="expect">D47 gives the site, how far along it is and each commodity still outstanding. It reads the figures the site reported when you last docked there, so they change after your next visit, not after each delivery.</p>
<svg viewBox="0 0 880 176" role="img" aria-label="The ask row with a question typed into it">
 <rect x="20" y="24" width="840" height="52" fill="var(--surface)" stroke="var(--accent)" stroke-width="2"/>
 <text x="44" y="57" font-size="17" fill="var(--text)">what does my build still need</text>
 <text x="836" y="57" text-anchor="end" font-size="15" fill="var(--text-muted)">Ask</text>
 <text x="20" y="118" font-size="16" fill="var(--text-muted)">D47 reads your construction depot out of the journal. Nothing to set up.</text>
 <text x="20" y="152" font-size="16" fill="var(--text-muted)">Ask again after every delivery and the numbers move.</text>
</svg>
</section>
<section>
<h2><span class="num">2</span> Read the two numbers that matter.</h2>
<p class="say">Listen for the tonnes in your hold and the runs.</p>
<p class="expect">You hear how many tonnes are already in your hold, how many are left to find, and "At" your ship's tonnes "a run, that is" the number of "more full loads".</p>
<svg viewBox="0 0 880 210" role="img" aria-label="A commodity line showing what is still needed, what is in the hold, and how many runs remain">
 <rect x="20" y="16" width="840" height="178" fill="var(--surface-alt)" stroke="var(--border)" stroke-width="2"/>
 <text x="44" y="56" font-size="17" font-weight="700" fill="var(--text)">Steel</text>
 <text x="836" y="56" text-anchor="end" font-size="17" fill="var(--accent)">3,200 still needed</text>
 <text x="44" y="96" font-size="16" fill="var(--text-muted)">784 in the hold</text>
 <text x="836" y="96" text-anchor="end" font-size="16" fill="var(--text-muted)">4 more runs</text>
 <line x1="44" y1="120" x2="836" y2="120" stroke="var(--border)" stroke-width="1.5"/>
 <text x="44" y="156" font-size="16" fill="var(--text)">Runs are worked out from the hold you are actually flying.</text>
 <text x="44" y="182" font-size="15" fill="var(--text-muted)">Swap to a bigger ship and the figure changes with it.</text>
</svg>
</section>
<section>
<h2><span class="num">!</span> The one that stops people.</h2>
<p class="say">Say "what is left to deliver" before you have docked at the site.</p>
<p class="expect">D47 has no site to report until a dock at the site writes its manifest to the journal. Dock once and ask again.</p>
<svg viewBox="0 0 880 152" role="img" aria-label="It needs a depot the journal has seen.">
 <rect x="20" y="20" width="840" height="112" fill="var(--surface)" stroke="var(--danger)" stroke-width="2.5"/>
 <text x="440" y="62" text-anchor="middle" font-size="19" font-weight="800" fill="var(--danger)">It needs a depot the journal has seen.</text>
 <text x="440" y="100" text-anchor="middle" font-size="16" fill="var(--text)">No construction site visited this session means nothing to report. Dock at it once.</text>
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
<p class="intro">What your build still needs, what you are already carrying, and how many runs are left.</p>
<section>
<h2><span class="num">1</span> The sum you would otherwise do on paper.</h2>
<svg viewBox="0 0 880 262" role="img" aria-label="What the site needs minus what is in your hold is what is left to find, divided by your capacity">
 <rect x="20" y="30" width="240" height="86" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="140" y="70" text-anchor="middle" font-size="24" font-weight="800" fill="var(--text)">687 t</text>
 <text x="140" y="98" text-anchor="middle" font-size="15" fill="var(--text-muted)">the site still needs</text>
 <text x="290" y="82" text-anchor="middle" font-size="28" font-weight="800" fill="var(--text-muted)">−</text>
 <rect x="320" y="30" width="240" height="86" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="440" y="70" text-anchor="middle" font-size="24" font-weight="800" fill="var(--text)">309 t</text>
 <text x="440" y="98" text-anchor="middle" font-size="15" fill="var(--text-muted)">already in your hold</text>
 <text x="590" y="82" text-anchor="middle" font-size="28" font-weight="800" fill="var(--text-muted)">=</text>
 <rect x="620" y="30" width="240" height="86" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="740" y="70" text-anchor="middle" font-size="24" font-weight="800" fill="var(--accent)">378 t</text>
 <text x="740" y="98" text-anchor="middle" font-size="15" fill="var(--text-muted)">left to go and find</text>
 <line x1="740" y1="128" x2="740" y2="152" stroke="var(--accent-muted)" stroke-width="3" stroke-linecap="butt"/>
 <polygon points="740,166 732,150 748,150" fill="var(--accent-muted)"/>
 <rect x="320" y="176" width="540" height="58" fill="var(--surface-alt)" stroke="var(--border)" stroke-width="2"/>
 <text x="590" y="212" text-anchor="middle" font-size="18" fill="var(--text)">at 720 t a run, that is 1 more full load</text>
 <text x="440" y="256" text-anchor="middle" font-size="16" fill="var(--text-muted)">Your ship's capacity comes from its own loadout, so the run count is yours rather than generic.</text>
</svg>
</section>
<section>
<h2><span class="num">2</span> These figures are from your last visit.</h2>
<svg viewBox="0 0 880 268" role="img" aria-label="A site reports its manifest only while you are docked, so the numbers are a record rather than a feed">
 <line x1="60" y1="120" x2="820" y2="120" stroke="var(--border)" stroke-width="3" stroke-linecap="butt"/>
 <circle cx="200" cy="120" r="11" fill="var(--accent)"/>
 <text x="200" y="88" text-anchor="middle" font-size="17" font-weight="700" fill="var(--accent)">you were docked</text>
 <text x="200" y="158" text-anchor="middle" font-size="16" fill="var(--text-muted)">the site told you everything</text>
 <text x="200" y="182" text-anchor="middle" font-size="16" fill="var(--text-muted)">10:00, and D47 wrote it down</text>
 <circle cx="700" cy="120" r="11" fill="none" stroke="var(--text-muted)" stroke-width="3"/>
 <text x="700" y="88" text-anchor="middle" font-size="17" font-weight="700" fill="var(--text)">now</text>
 <text x="700" y="158" text-anchor="middle" font-size="16" fill="var(--text-muted)">somebody else may have</text>
 <text x="700" y="182" text-anchor="middle" font-size="16" fill="var(--text-muted)">delivered ten minutes ago</text>
 <text x="450" y="112" text-anchor="middle" font-size="15" fill="var(--text-muted)">nothing on your disk says so</text>
 <text x="440" y="230" text-anchor="middle" font-size="17" font-weight="700" fill="var(--text)">A site reports its manifest only while you are standing on it.</text>
 <text x="440" y="258" text-anchor="middle" font-size="16" fill="var(--text-muted)">The answer ends with a line saying so. This is a record of where you have been.</text>
</svg>
</section>
<section>
<h2><span class="num">3</span> Whose number is whose.</h2>
<svg viewBox="0 0 880 268" role="img" aria-label="Your hold is exact, delivered totals are everybody's, and a carrier reports tonnage with no manifest">
 <rect x="30" y="20" width="820" height="66" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="66" y="50" font-size="19" font-weight="800" fill="var(--accent)">YOUR HOLD</text>
 <text x="66" y="74" font-size="15" fill="var(--text-muted)">exact, and yours alone</text>
 <text x="820" y="62" text-anchor="end" font-size="17" fill="var(--text)">309 t</text>
 <rect x="30" y="100" width="820" height="66" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="66" y="130" font-size="19" font-weight="800" fill="var(--text)">DELIVERED SO FAR</text>
 <text x="66" y="154" font-size="15" fill="var(--text-muted)">everybody's, not just yours</text>
 <text x="820" y="142" text-anchor="end" font-size="17" fill="var(--text)">100 of 500</text>
 <rect x="30" y="180" width="820" height="66" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="66" y="210" font-size="19" font-weight="800" fill="var(--text-muted)">YOUR CARRIER</text>
 <text x="66" y="234" font-size="15" fill="var(--text-muted)">a tonnage and nothing else — Elite never writes what it is</text>
 <text x="820" y="222" text-anchor="end" font-size="17" fill="var(--text)">656 t of something</text>
 <text x="440" y="264" text-anchor="middle" font-size="16" fill="var(--text-muted)">Said apart on purpose, because adding them together would invent a number.</text>
</svg>
<p class="body">Tracking a build is subtraction over what Elite wrote to your disk. Every answer ends <code>A site reports only while you are docked at it, so these are its figures from your last visit rather than live ones.</code></p>
</section>
</div></div>
</details>

<div class="d47-eli5"><div class="d47-frame">
<div class="next">
<div class="next-title">Where to go next</div>
<div class="cards">
<a class="card" href="checklists.html"><span class="ct">Checklists →</span><span class="cd">Where a construction site sits beside everything else you are working on.</span></a>
<a class="card" href="galaxy.html"><span class="ct">Galaxy search →</span><span class="cd">Finding somewhere worth colonising, which is the half that leaves the machine.</span></a>
<a class="card" href="ships.html"><span class="ct">Ships →</span><span class="cd">The hauler whose capacity decides how many runs are left.</span></a>
</div>
</div>
</div></div>

## The details

What your construction sites still need, what you are already carrying towards them, what is left to
haul — and which nearby systems have the bodies your next colony wants.

> "what does my construction site still need"
> "what is left to deliver"
> "how far along is the construction"
> "what am I carrying for the build"
> "find me somewhere worth colonising"
> "plan a chain of colonies to Betelgeuse"

**Two halves, and they run on different things.** Tracking a build needs no key, no account and no
network: it is subtraction over data Elite has already written to your disk. Finding somewhere to
build is a question about the galaxy, so it goes to the same index and the same Look things up in the
galaxy switch as every other question that leaves this machine; see [galaxy search](galaxy.md).

### The arithmetic you would otherwise be doing on paper

```text
Ratraii Construction Site, Ratraii — 25.7% built, seen 2026-08-16 10:00 game time.

3 commodities outstanding, 687 tonnes in all:
  Aluminium — 400 tonnes left, 300 tonnes in the hold, 100 of 500 delivered.
  Ceramic Composites — 278 tonnes left, 112 of 390 delivered.
  Food Cartridges — 9 tonnes left, all of it in the hold, 231 of 240 delivered.

309 tonnes of that is already in your hold, leaving 378 tonnes to find.
At 720 tonnes a run, that is 1 more full load.
Your carrier was holding 656 tonnes of cargo as of 2026-08-16 09:45 game time. Elite does not
write what those tonnes are, so I cannot tell you how much of it belongs on this manifest.
You have delivered 100 tonnes here since I started reading this session, across 1 commodity. The
delivered figures above are everybody's.

A site reports only while you are docked at it, so these are its figures from your last visit
rather than live ones. Others may have delivered since.
```

Every number there comes off one of three places: the site's own manifest, `Cargo.json`, and your
ship's cargo capacity from its `Loadout`.

### The one thing to know: these figures are from your last visit

A construction site reports its manifest **only while you are docked at it**; in a 912-journal corpus
nearly every depot event was written while docked. So what d47 holds is a record of where you have been, not a
live feed. Somebody else may have delivered ten minutes ago and nothing on your disk says so.

That caveat is on the end of every answer rather than buried in a settings page, because this is the
one way this capability can be wrong while looking right: the arithmetic is exact, and the moment it
describes has passed.

The good news is the manifest itself has no traps in it. `ColonisationConstructionDepot` is a
**snapshot, not a delta**: in that corpus `RequiredAmount` never moved mid-build and `ProvidedAmount`
never decreased between consecutive events. So "what is left" is one subtraction over the latest event, with no history
to keep:

```json
{ "timestamp":"2025-12-17T22:23:00Z", "event":"ColonisationConstructionDepot",
  "MarketID":3960809986, "ConstructionProgress":0.056927,
  "ConstructionComplete":false, "ConstructionFailed":false,
  "ResourcesRequired":[
    { "Name":"$aluminium_name;", "Name_Localised":"Aluminium",
      "RequiredAmount":500, "ProvidedAmount":0, "Payment":3239 } ] }
```

`Name_Localised` is on every row in that corpus, so this needs no commodity table.

### Several sites at once

Several sites can be open at once, so this is a list rather than a "current site". With
one current site, asking what is needed just answers; with several, d47 names them and asks which.
You can also name one directly — by its station or its system, whichever you would say out loud.

**A site is current for 14 days after you last saw it.** Elite writes nothing when a Commander walks
away from a site, so an unfinished site is current only if it was seen within
`ColonisationSites.CurrentFor` (14 days) of now. An older unfinished site is "not seen since" its date. It is not hidden: the
site list gives it one line, how many there are and when the newest was seen, and naming one still
answers about it. With no site named and none current, d47 names the most recent one and its date.

A finished site keeps reporting for a while after it completes, so
**completion is the `ConstructionComplete` flag and never "the events stopped"**. Complete and failed
sites are out of the way unless you ask for them.

### What is in your hold

This comes from `Cargo.json` rather than from the journal, and that is not a preference. The `Cargo`
event carries its full `Inventory` only on essentially the first occurrence in each session (1,151 of 13,762 in the
912-journal corpus), and the rest carry a bare tonnage. A journal-only reader would
have a correct manifest for the first minute of a session and a stale one for the rest of it. Elite
rewrites the file on every change, which is the same reason your backpack and ship locker are read
the same way.

Two things d47 is careful about here:

- **Carrying more than is wanted counts only what is wanted.** Nine hundred tonnes of aluminium
  against six outstanding is six tonnes of progress, and a line reading "900 in the hold" beside "6
  left" would invite a trip that buys nothing.
- **The SRV has its own hold**, and Elite rewrites the same file for it. So the vessel is carried
  rather than assumed — eight tonnes of scoopings reported as your ship's four hundred would be a
  wrong answer nobody could see was wrong.

### What is on your carrier: a tonnage, and no manifest

d47 will tell you how many tonnes your carrier is holding, and will not tell you what they are. That
is a measured refusal rather than a gap.

`CarrierStats.SpaceUsage.Cargo` is a real number Elite publishes. Nothing it writes says what those
tonnes consist of. The only per-commodity signal is `CargoTransfer`, and building a stock model from
it was tried against the corpus and reconciled against the game's own total:

| Check | Result |
|---|---|
| Derived stock matched the reported tonnage | **347 times** |
| Derived stock was wrong | **679 times** |
| Commodities driven *negative* | 11: transfers out of stock d47 never saw arrive |

The counts are from the 912-journal corpus.

Cargo reaches a carrier by routes the journal never itemises: its own commodity market, another
Commander's delivery, anything loaded before the file d47 is reading. So an itemised carrier
manifest would be wrong twice as often as right, and it would look authoritative every time. The
tonnage is the half d47 can state accurately.

### What is left to buy

For each outstanding commodity d47 takes the hold and the carrier off what the site still needs:
`ToBuy` is the remaining figure less both, held at zero. The carrier counts only when you own one and
its per-commodity count matched Elite's cargo total at the last `CarrierStats`; otherwise it counts
for nothing and the answer says the count has not matched since that date. A commodity with an open
carrier order says its carrier figure may be off by what other Commanders have traded.

Each site is netted on its own. How you split a carrier's steel between two builds is yours to decide
and the journal does not say, so where another current site needs the same commodity the answer says
the stock is shared with it. With `where_to_buy`, the search is for `ToBuy`, and a commodity with
nothing to buy is left out.

### The colonisation deadlines

Claiming a system at the colonisation contact starts three clocks, which d47 states from
`ColonisationRules` (checked 2026-09-27):

- **24 hours** from the claim to deploy the beacon.
- **Four weeks** from the claim to finish the system's primary port.
- A squadron, even of one, extends the exclusive claim window from **thirty minutes to a day**.

**You can claim from a colony only once its primary port is finished.** In the journals,
`Docked.StationServices` never lists `registeringcolonisation` at a colonisation ship or a construction
site, and does at finished ports. A claim reaches at most 15 light years, system to system. So a chain of
colonies is one claim at a time, each waiting on the port before it; `plan_colony_chain` plans one.

```csharp
public static readonly TimeSpan BeaconWindow = TimeSpan.FromHours(24);
public static readonly TimeSpan PrimaryPortWindow = TimeSpan.FromDays(28);
public static readonly TimeSpan ExclusiveClaimWindow = TimeSpan.FromMinutes(30);
public static readonly TimeSpan SquadronExclusiveClaimWindow = TimeSpan.FromDays(1);
```

At the claim d47 says the first two, and the squadron rule when you are in no squadron. Two hours
before the beacon deadline it says so, unless a `ColonisationBeaconDeployed` has arrived. It says the
primary port has seven days left and again 48 hours left, unless the system's first construction
site reports complete. Each reminder is said once until d47 restarts, and a moment that passed while
d47 was off is said at the next start as the latest one reached. A claim from an earlier session is
recovered from the journal history. Nothing is said for a deadline already past.

When you dock at a construction site and its depot reports, d47 also says how many tonnes are left
and about how many trips that is in the ship you are flying, once for each site each session. The
same sentence ends the `get_construction_needs` answer. All of it is the **Colonisation deadlines**
row under Callouts.

### Your deliveries, apart from everybody else's

`ProvidedAmount` on the manifest is what *everybody* has handed in. On a build several Commanders are
hauling for, "did my run land" is a different question, and `ColonisationContribution` answers it.
Summed across the session d47 has been reading — so it is your deliveries since d47 started, not
your career's, and the answer says so.

This is where the commodity names nearly went wrong. Elite spells the same commodity three ways:

| Where | How it is written |
|---|---|
| `ColonisationConstructionDepot` | `$aluminium_name;` |
| `Cargo.json` | `aluminium` |
| `ColonisationContribution` | `$ComputerComponents_name;` |

The contribution event writes mixed case where the depot and the hold do not. A normaliser that stripped the `$` and the `_name;` and stopped there
would join the depot to the hold perfectly and match **no contribution against anything** — reporting
a delivery you had just completed as never having happened. Names are folded to lowercase for exactly
that reason.

### Somewhere to put the next one

The claim rule is Frontier's, in their own words: the System Colonisation Contact offers you "a
nearby unpopulated star system (within a max distance of 15ly)". Both halves of that are checkable
against an index d47 already queries, so this narrows the neighbours down to the few
that hold what you want to build on.

```text
97 of the 109 systems within 15 light years of Ratraii are unpopulated. 3 are worth a look,
best colony first:

Eol Prou LW-L c8-188 — 2.48 ly, 22 bodies.
  Ranked for rings, settlement worlds and population.
  11 landable. Rings on 2: A 5 (Rocky, pristine reserves); A 8 (Icy, pristine reserves).
  9 Icy bodies, 5 Rocky bodies, 3 High metal content worlds, 1 Class I gas giant, 1 Gas giant
  with water-based life.
  Planets 11 ls to 3,490 ls from arrival.

Eol Prou LW-L c8-266 — 2.66 ly, 18 bodies.
  Ranked for rings, settlement worlds and population.
  11 landable. Rings on 3: 2 (Rocky, pristine reserves); 4 (Rocky, pristine reserves);
  3 (Metal Rich, Icy, pristine reserves).
  7 Rocky bodies, 6 Icy bodies, 2 Class III gas giants, 1 Class I gas giant, 1 Metal-rich body.
  Planets 10 ls to 3,133 ls from arrival.

Eol Prou RS-T d3-74 — 5.03 ly, 26 bodies.
  Ranked for rings, settlement worlds and population.
  12 landable. Rings on 4: A 2 (Rocky, pristine reserves); BC 6 (Icy, pristine reserves);
  A 3 (Rocky, pristine reserves); A 1 (Metal Rich, pristine reserves).
  10 Rocky bodies, 5 Icy bodies, 3 High metal content worlds, 2 Class I gas giants,
  2 Class III gas giants.
  Planets 3,958 ls to 81,811 ls from arrival.

23 more are systems nobody has surveyed — the index has their stars and no planets at all, so I
cannot say what is in them. That is not the same as empty.
Before claiming, check the build slots and where the primary port goes in the system map; no
index carries either.
None of this says a system is free. A claim lasts 24 hours, lives on Frontier's servers, and is
visible only to the Commander who made it — no index outside the game holds one, so I cannot
check. These are systems worth opening in the System Colonisation Contact, which is the only
thing that knows.
```

The tool takes `near`, `body_type`, `terraformable`, `rings`, `landable`, `max_distance` and `limit`.
It looks out 15 light years unless `max_distance` is smaller, and returns up to five systems, three
by default.

The last paragraph is on every answer. The third candidate shows why the arrival spread is there: its
planets run much further from arrival than the first one's, whatever the bodies are.

A crowd-sourced index holds what somebody has scanned and uploaded, so a system nobody has scanned
comes back as a star with no planets. Those are not empty systems, only unknown ones. They are counted
rather than recommended, and rather than silently dropped.

#### What this cannot be: telling you a system is free

**A claim is invisible to everybody except the Commander who made it.** That is not a gap waiting on
a better source; it is structural, and it was measured before this was built.

`ColonisationSystemClaim` carries a system, an address and a timestamp, and there is **no expiry
field** — Frontier's 24 hours is a published rule rather than a number in the file. There is **no
release or expiry event** either, so a claim lapsing is written nowhere at all. And nothing outside
the game holds one: the most complete live service in the ecosystem is Raven Colonial, whose API
covers projects, Commanders, carriers and systems, and **no endpoint records a claim**. A claim is server-side state that produces one journal line on one machine, and crowd-fed indexes are built
from journal lines.

So any "is this free" answer would be stale by up to 24 hours and could not be made fresher. d47
says which systems have what you want, and the Galaxy Map at a System Colonisation Contact says
which ones you can have.

#### What it can say, and where each half comes from

| | Where it comes from |
|---|---|
| Unpopulated | The system record's own population. Frontier's guide calls a finished colony "an Uncontrolled Populated star system", so zero is the offline half of the rule |
| Within 15 ly | Measured from the reference, which defaults to where you are — the range runs from the starport you claim at |
| Somebody is already building there | The index's `is_being_colonised` flag, read one way only: true excludes, false says nothing |
| How many bodies, of what kinds, how many terraformable | The bodies the systems search embeds with each system |
| How many are landable, which have rings | A second call, for the shortlist only — the embedded records carry neither |
| Nobody has surveyed this one | No known planets at all, which is what an unscanned system looks like in a crowd-fed index |

Two things it deliberately does not do. It does not say which systems are free. And it **does not tell
you which facility wants which body** — Frontier publishes the
facility list and not one figure behind it, so the strategy half is a web search with a source
attached, never a table shipped in d47's own voice.

#### Two traps in the index, both of which read as right answers

Neither of these produces an error. Both were measured on 2026-08-16 and both are why this tool
decides things locally rather than asking the index to decide them.

**The population filter is dropped in the range shape.** Within 15 light years of Sol, where 48 of
the 51 systems are populated, asking for population 1 and upwards as `{"min","max"}` returned 51 —
identical to asking for population exactly 0, and identical to a filter key the service has never
heard of. [Galaxy search](galaxy.md) sends it in the comparison shape, which the service honours.
This tool sorts by population instead and applies the rule to what comes back.

**`is_colonised: false` returns the colonised ones.** The value is discarded; the filter means
"true" whenever it is present. Asking for `"false"` returned the same sixteen systems as `"true"`,
and so did asking for `"banana"`. Neither flag is ever sent.

### Read colonisation plans from Raven Colonial {#read-colonisation-plans-from-raven-colonial}

d47 reads the plan that Raven Colonial, the colonisation
planner, holds for a system you are building in: each site's status, what each building project
still needs, the tonnes on the carriers linked to it, and how many Commanders and carriers are
attached. It asks by system name, for systems your journal already names, and never by Commander name.

What goes out is those system names and the project ids the planner returns for them. No key and no
Commander name go with it. What comes back includes other Commanders' names and notes; d47 counts the
Commanders and carriers and leaves the names and notes where they are.

d47 asks for every system you have claimed or have an unfinished construction
site in, once when d47 starts, and again when you dock at a depot there,
at most every two minutes. A failed request is not repeated for ten minutes. The plans are kept until
d47 closes and are never written to disk.

With a plan held, `get_construction_sites` and `get_construction_needs` read it:

- `get_construction_sites` adds the planner's build type and body to a site you have docked at, and
  lists the planned and building sites no depot of yours has been seen for. A site name or build
  type from the planner is cut to 60 characters.
- `get_construction_needs` counts the lower of the planner's figure and your last docking's for each
  commodity, and gives both where they differ. It adds the tonnes on linked carriers per commodity
  and the number of Commanders and carriers on the project, as counts. The `site` argument also
  matches a planner site's name or build type; for one you have not docked at, the needs are the
  planner's alone and the answer says so.
- Notes, links and Commander names are never passed on. A build type is spoken title-cased.
- With Raven Colonial unreachable, both answer from the journal and say the plan
  could not be read. Neither fetches from the tick.

This is a different host from galaxy search. The Privacy and egress section lists it as Colonisation plans.

### Send my colonisation progress to Raven Colonial {#send-colonisation-progress-to-raven-colonial}

A setting, off by default. d47 finds each site's project through the plan it read. The model cannot
turn it on; the settings panel can.

Raven Colonial asks that only one app sends your colonisation progress. If another app you run
already does, leave this off or turn it off there.

While it is on, d47 sends three things for a construction site that already has a project on the
planner:

- the tonnes you deliver, as you deliver them, under the Commander name the key belongs to;
- what the depot says is still needed, each time you dock there;
- that the site is complete, when it completes.

A site with no project on the planner gets nothing; d47 does not create projects. Only what happens
while d47 is running is sent. Deliveries from older journals, from the journal replayed when d47
starts, or from before d47 was running are never sent. The next docking's figures correct whatever
the planner missed.

#### Raven Colonial key {#raven-colonial-key}

Sending needs your Raven Colonial key. Get your key from https://ravencolonial.com/user after signing
in to Raven Colonial. It is stored encrypted for this Windows account and never shown back.

Each Commander on this machine has their own key. Set it while that Commander is shown. A key stored
before this release moves to its Commander the first time that Commander is shown.

When the key is entered, the switch turns on or the shown Commander changes, d47 asks Raven Colonial
which Commander the key belongs to. It sends only while the Commander shown in d47 has that name, so a
key entered under the wrong Commander sends nothing and an alt's deliveries never reach another
Commander's projects. The line under the switch says which of these holds:

- "Sending as CMDR *name*"
- "This key belongs to CMDR *name*, so nothing is sent for CMDR *shown*"
- "Raven Colonial refused the key"
- "Could not ask Raven Colonial whose key this is at *time*", asked again a minute later
- "Last write failed at *time*: *reason*"
- "No Raven Colonial key is set"

Nothing about it is spoken. The Privacy and egress section lists "Colonisation progress" with the key,
the shown Commander's key, the Commander name and the figures above while it is on, and "nothing sent" while it is off.

### What this does not do

**Planning** — an objective, which facilities to build and in what order — is not here. It lives on
the [checklist](checklists.md), beside your ship builds, because a colonisation build is the same
shape of long-lived intent as an engineering one. There is also no costed facility table anywhere in
d47: the figures exist only inside GPL-3.0 source or an unlicensed community spreadsheet, so there is
no licence-clean route to them.

**Predicting a site's manifest before you have seen it** is the same problem, and for the same
reason. A site tells d47 what it wants; d47 does not guess.

### Tools

#### `get_construction_sites`

Every site your journal has reported: where it is, how far along it is, how many commodities are
outstanding, and when you last saw it.

```json
{"type":"object","properties":{"include_finished":{"type":"boolean","description":"Also list sites that are complete or have failed. Default false \u2014 a finished site cannot be hauled to."}},"required":[],"additionalProperties":false}
```

#### `get_construction_needs`

The hauling list for one site: every commodity still outstanding, how much is left of each, how much
is already aboard, and how many runs the ship's capacity implies.

Ask for `where_to_buy` and it also works out **which stations between them stock the whole list**
(list.md Phase 50) — fewest stops first, ties broken on what the trip costs and then on distance.
That half is a covering problem rather than the trade planner: the cargo is decided before the
Commander leaves, the objective is trips rather than credits, and the binding constraint is supply
where you buy. It fetches nothing new — the sweep and the cache are the trade planner's own.

One thing it will not do. It **never recomputes what the site owes**: the depot event is a snapshot
rather than a delta, measured over 6,330 events, so the outstanding list is a fact off the
Commander's own disk. The shopping list is worked out from that figure alone, and nothing on the
fleet carrier is taken off it.

```json
{"type":"object","properties":{"site":{"type":"string","description":"The station or system name of the site, or the name or build type of a planned site. Leave out when only one is under construction."},"where_to_buy":{"type":"boolean","description":"Also work out which nearby stations between them stock the whole list."}},"required":[],"additionalProperties":false}
```

#### `find_colonisation_candidates`

Unpopulated systems within claim range, best colony first, each with the reasons it ranks there,
and the sentence saying what that does not mean.

The order is a score worked out in code from the bodies: Earth-like and water worlds count most, then
landable ground (rocky, rocky ice, high metal content and metal-rich bodies count twice), rings
(metallic and metal rich count double, as do Pristine or Major reserves), terraforming candidates,
biological signals, the number of bodies and the share of bodies within 2,000 ls of arrival. Ties go
to the nearer system. If the body search fails the order rests on the scan alone and the answer says the landable and
ring figures are missing. Every answer ends by telling the Commander to check the build slots and where the primary port
goes in the system map before claiming, because no index carries either.

```json
{"type":"object","properties":{"body_type":{"type":"string","description":"A kind of planet the system must hold \u2014 for example \u0022Earth-like world\u0022 or \u0022Class I gas giant\u0022."},"landable":{"type":"integer","description":"At least this many bodies that can be landed on."},"limit":{"type":"integer","description":"How many to return, 1 to 5. Default 3."},"max_distance":{"type":"number","description":"How far to look, in light years. Defaults to 15, the furthest a claim reaches, and capped there."},"near":{"type":"string","description":"Search out from this system. Defaults to where the Commander is, which is where they would claim from."},"rings":{"type":"boolean","description":"Only systems with a ringed body in them."},"terraformable":{"type":"boolean","description":"Only systems with at least one terraforming candidate."}},"required":[],"additionalProperties":false}
```

#### `plan_colony_chain`

A chain of claims to a system too far away to claim in one step: the system to start from, then each
system to claim in order, with the link length and the body count, or that nobody has surveyed it.

```text
2 claims reach Target from Home, 28 light years away in a straight line.

Start at Home.
Claim Mine — 14.00 ly, 7 bodies.
Claim Target — 14.00 ly, nobody has surveyed it.

Each primary port has to be finished before the next claim.
This is the fewest claims I found within 48 light years of the straight line, among systems the index knows.
```

**The link rule.** No link is over 15 light years. Each primary port has to be finished before you can
claim from it, as [the colonisation deadlines](#the-colonisation-deadlines) says.

**A start** is a populated system, or a system where your own journal has a finished port or a claim still
inside its deadlines. Where the start is your claim and its port is not finished, the answer says to finish
it first. With `from`, only that system is a start.

**A link** is an unpopulated system that nobody has colonised or begun to colonise, and that needs no permit.

Of the chains it finds, d47 takes the one with the fewest claims, then the fewest systems nobody has
surveyed, then the highest total score. The score is the one `find_colonisation_candidates` uses, without
its body search.

The limits:

- The start can be at most 300 light years from the destination. Past that, or where no populated system is
  that close, the answer gives the least number of claims the distance allows.
- d47 reads the systems in overlapping spheres along the straight line from the destination to the start you
  named, or to the nearest populated system. It tries spheres of 20, then 40, then 60 light years in radius,
  which cover 16, 32 and 48 light years either side of the line, and makes at most 30 requests along it.
  Where many systems are on record it stops at a narrower width, and the answer says how far it searched. A
  chain that goes further from the line is not found.
- Only systems Spansh has on record can be links, and its record can be out of date.
- No index outside the game holds a claim, so another Commander may already have claimed a link. Check each
  system at the System Colonisation Contact, and ask again if one is taken.

**On your checklist.** With `add_to_checklist`, which is off unless you ask for it, d47 also proposes one line per
claim on the Custom list, in chain order, such as *Claim Mine from Home and finish its primary port*. You accept or
decline them together. Each line ticks when [that system's primary port is finished](checklists.md#colonisation).
A system whose line is already open is not proposed again. At most 20 lines are proposed, first claims first, and
the answer says how many were left off.

Every chain ends with the same reminder as `find_colonisation_candidates`: check the build slots and where
the primary port goes in the system map before claiming.

```json
{"type":"object","properties":{"add_to_checklist":{"type":"boolean","description":"Also propose one checklist line per claim, each ticked when that system\u0027s primary port is finished. Default false; set it only when the Commander asks for the chain on their checklist."},"from":{"type":"string","description":"Start from this system, which has to be populated or the Commander\u0027s own colony. Leave out to start from whichever takes the fewest claims."},"to":{"type":"string","description":"The system the chain has to reach."}},"required":["to"],"additionalProperties":false}
```
