---
title: Galaxy search
group: Knowledge
nav_order: 105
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
<p class="intro">One step to looking something up in the galaxy.</p>
<section>
<h2><span class="num">1</span> Ask.</h2>
<p class="say">Say "nearest raw material trader" or "find me a neutron star".</p>
<p class="expect">D47 answers with the distance from your system and, where it has one, the date the data was reported.</p>
<svg viewBox="0 0 880 176" role="img" aria-label="The ask row with a question typed into it">
 <rect x="20" y="24" width="840" height="52" fill="var(--surface)" stroke="var(--accent)" stroke-width="2"/>
 <text x="44" y="57" font-size="17" fill="var(--text)">nearest raw material trader</text>
 <text x="836" y="57" text-anchor="end" font-size="15" fill="var(--text-muted)">Ask</text>
 <text x="20" y="118" font-size="16" fill="var(--text-muted)">"what is at Jameson Memorial" — "find me a neutron star"</text>
 <text x="20" y="152" font-size="16" fill="var(--text-muted)">The answer says the distance from your system and when the data was reported.</text>
</svg>
</section>
<section>
<h2><span class="num">!</span> The one that stops people.</h2>
<p class="say">Ask while this PC is online.</p>
<p class="expect">The lookup runs; with no connection D47 says it couldn't reach the galaxy search rather than inventing an answer.</p>
<svg viewBox="0 0 880 152" role="img" aria-label="No connection, no lookup, and the answer says so.">
 <rect x="20" y="20" width="840" height="112" fill="var(--surface)" stroke="var(--danger)" stroke-width="2.5"/>
 <text x="440" y="62" text-anchor="middle" font-size="19" font-weight="800" fill="var(--danger)">No connection, no lookup, and the answer says so.</text>
 <text x="440" y="100" text-anchor="middle" font-size="16" fill="var(--text)">Offline, D47 says it couldn't reach the site rather than inventing an answer.</text>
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
<p class="intro">Looking things up in the galaxy — the first thing D47 does that needs the internet.</p>
<section>
<h2><span class="num">1</span> On from the first launch.</h2>
<svg viewBox="0 0 880 236" role="img" aria-label="Two outside sources, both read from the first launch, with no switch">
 <rect x="20" y="24" width="410" height="120" fill="var(--surface)" stroke="var(--accent)" stroke-width="2"/>
 <text x="52" y="76" font-size="19" font-weight="800" fill="var(--text)">GALAXY SEARCH</text>
 <text x="52" y="118" font-size="16" fill="var(--text-muted)">asking spansh.co.uk about a system</text>
 <rect x="450" y="24" width="410" height="120" fill="var(--surface)" stroke="var(--accent)" stroke-width="2"/>
 <text x="482" y="76" font-size="19" font-weight="800" fill="var(--text)">NOTABLE PLACES</text>
 <text x="482" y="118" font-size="16" fill="var(--text-muted)">the catalogue a short story picks stops from</text>
 <text x="440" y="184" text-anchor="middle" font-size="17" font-weight="700" fill="var(--text)">D47 reads both from the first launch. There is no switch to find.</text>
 <text x="440" y="214" text-anchor="middle" font-size="16" fill="var(--text-muted)">Offline, asking gets you “I couldn't reach” the site — an answer that says so, not an invented one.</text>
</svg>
</section>
<section>
<h2><span class="num">2</span> The other one runs the other way.</h2>
<svg viewBox="0 0 880 232" role="img" aria-label="The catalogue is downloaded whole and the choosing happens on your machine">
 <rect x="30" y="30" width="330" height="88" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="195" y="66" text-anchor="middle" font-size="18" font-weight="700" fill="var(--text)">edastro.com</text>
 <text x="195" y="92" text-anchor="middle" font-size="15" fill="var(--text-muted)">the whole catalogue, about 2 MB</text>
 <line x1="420" y1="74" x2="466" y2="74" stroke="var(--accent-muted)" stroke-width="3" stroke-linecap="butt"/>
 <polygon points="480,74 464,66 464,82" fill="var(--accent-muted)"/>
 <rect x="494" y="20" width="356" height="108" fill="none" stroke="var(--accent)" stroke-width="2.5" stroke-dasharray="9 7"/>
 <text x="518" y="48" font-size="14" font-weight="700" fill="var(--text-muted)">YOUR PC</text>
 <text x="672" y="82" text-anchor="middle" font-size="17" font-weight="700" fill="var(--text)">the choosing happens here</text>
 <text x="672" y="108" text-anchor="middle" font-size="15" fill="var(--text-muted)">kept in memory, never written to disk</text>
 <text x="440" y="176" text-anchor="middle" font-size="17" font-weight="700" fill="var(--accent)">Nothing about you goes with that request. Not even where you are.</text>
 <text x="440" y="208" text-anchor="middle" font-size="16" fill="var(--text-muted)">One asks a question and gets an answer; the other fetches a list and reads it at home.</text>
</svg>
<p class="body">You never have to take this page's word for any of it. The Privacy report works the same list out from your actual settings rather than repeating it here, so a page going stale cannot make it wrong.</p>
</section>
</div></div>
</details>

<div class="d47-eli5"><div class="d47-frame">
<div class="next">
<div class="next-title">Where to go next</div>
<div class="cards">
<a class="card" href="privacy.html"><span class="ct">Privacy →</span><span class="cd">Everything that leaves, computed from your settings rather than promised.</span></a>
<a class="card" href="colonisation.html"><span class="ct">Colonisation →</span><span class="cd">Finding somewhere worth building, which is what this is often for.</span></a>
<a class="card" href="routes.html"><span class="ct">Route planning →</span><span class="cd">Getting to the system once you have found it.</span></a>
</div>
</div>
</div></div>

## The details

Look up star systems, and work out how far apart two of them are.

> "how far is Colonia"
> "find a high tech system within 30 light years"
> "what's the nearest Federation system"

This is the first thing d47 does that needs the internet. It asks
[spansh.co.uk](https://spansh.co.uk), which indexes the galaxy from data Commanders share — and,
for one commodity's prices, [Ardent Insight](https://ardent-insight.com), which applies the same
Commanders' reports as each one arrives. d47 reads both from the first launch; there is no
setting to turn them off.

### Look things up in the galaxy

Asking about a system, a station or a body asks spansh.co.uk. Three things leave this machine:

- the system name you asked about, and any filters — an allegiance, a distance, an economy
- **where you are**, whenever the question is relative to you, because "the nearest high tech
  system" cannot be asked without saying where from
- the letters you type into a field that suggests system, station or faction names, such as the one on
  **Search › System** or Find, sent as you type once there are three of them
- when you ask for a home system suggestion: the names of systems you have claimed for colonisation,
  your pledged Power, your squadron's minor faction, and your position for a search within 200
  light years

No key and no identifier goes with any of it. The Privacy section computes this same
list rather than repeating it by hand, so it cannot go stale.

### Notable places for short stories {#notable-places-for-short-stories}

A second host. When the
core writes you a short story it may pick the story's stops from the
[Galactic Exploration Catalog](https://edastro.com/gec/) on edastro.com — the community
catalogue of nebulae, notable bodies, wrecks, memorials and tourist sites that the Galactic
Mapping Project was migrated into. One request fetches the whole catalogue, about two megabytes,
and **the choosing by distance happens on this machine**: where you are never leaves it, and
nothing about you goes with the request. The catalogue is kept in memory for six hours so a
draft and its revisions do not fetch it three times, and it is never written to disk.

A lookup and never a copy. Nothing from the catalogue is written into d47's own tables; the
catalogue's one-line descriptions reach the model labelled as third-party information, and every
place it suggests is still checked against spansh's id for the system before a story can be
offered — two sources, and a disagreement refuses the place. Its content is CC BY-NC-SA 3.0,
acknowledged in `NOTICE`; d47 is non-commercial.

A story's chapter may also be a sightseeing chapter, which sends you to one of these places. The same
request serves it, and the choosing by distance and rating is again done on this machine. A sight more than
33 jumps of your fleet's best jump range away opens a span in the black toward it. When the catalogue cannot be reached, no chapter is a
sightseeing chapter and the chapter is still written, and a generated short story chooses its stops from the
galaxy search and the model's own knowledge.

### Earlier biology finds from Canonn {#earlier-biology-finds-from-canonn}

A host of its own. Mapping a body that has biological
signals sends the name of the system you are in to Canonn's query API at
`us-central1-canonn-api-236217.cloudfunctions.net`, which answers with the codex entries other
Commanders logged there. Nothing else goes with it: no Commander name, key or identifier. A system
is asked at most once a session, and never on arrival. The
[earlier finds callout](callouts.md#earlier-finds) says what comes back.

### BGS tick time {#bgs-tick-time}

A third host. While Elite is running or a background watch is on, d47 asks
the community tick detector at `tick.infomancer.uk` when the last background simulation tick
happened: at startup, then every ten minutes. Nothing about
you goes with the request — no key, no Commander name, no position and nothing from your journal.

The host answers only over plain HTTP, so the request is **not encrypted**: anyone on the network
path can see that d47 asked, and could change the time that comes back. d47 uses the answer only
when it is a UTC time no more than five minutes ahead of now, no more than seven days old, and not
earlier than the tick it already holds; anything else is ignored and the held time stays. The time
is kept across restarts.

### GalNet news {#galnet-news}

A host of its own. d47 asks Frontier's GalNet server at
`cms.zaonce.net` for the newest articles when it starts and every hour while it runs, whether or not
Elite is running. The first time, it also reads back up to two years of older articles. Nothing about
you goes with the request: no key, no Commander name and nothing from your journal.

The articles are kept in `data\galnet.json` on this PC and never pruned. An article Frontier edits
replaces the kept copy. A fetch that fails leaves the file as it was.

### Server status {#server-status}

A host of its own. d47 asks Frontier's server status page at
`ed-server-status.orerve.net` whether Elite's servers are up when it starts, then every ten minutes while the
answer is Online and every minute otherwise, whether or not Elite is running. Nothing about you goes with the
request: no key, no Commander name and nothing from your journal.

The title bar shows the latest answer left of HELP as **SERVERS ONLINE**, **MAINTENANCE**, **OFFLINE** or
**UNKNOWN**; Unknown means the request failed or the answer could not be read. Nothing is shown before the
first answer. Frontier's `Good` is Online, `Maintenance` is Maintenance and any
other status is Offline.

### Signal index {#signal-index}

A signal search can also answer from a daily
index of the signals other Commanders have scanned and uploaded to EDDN — nav beacons, resource
extraction sites, megaships, installations and the like. The project builds the index once a day
and publishes it as `signals.tsv.gz` on the `signals-1` release on github.com.

D47 downloads it only when you search for a signal and the copy in `data\signals` is missing or
more than 20 hours old. Nothing about you goes with the request, and the search happens on this
machine. A download replaces the copy on disk only once it reads as an index; one that fails
leaves the old copy in use and is tried again on a later search, no sooner than an hour after.
When no copy can be read, a signal search answers from your own scans alone and says so.

### Rare index {#rare-index}

There is no setting for this one. The project builds an index of the rare goods every three hours -
each rare's source price and stock, and the price it sells for far from its source - and publishes it
as `rares.tsv` on the `rares-1` release on github.com.

D47 downloads it only when a rare is asked about or listed and the copy in `data\rares` is missing or more than
3 hours old. Nothing about you goes with the request. A download replaces the copy on disk only once
it reads as an index; one that fails leaves the old copy in use and is tried again on a later
question, no sooner than an hour after. Until a copy exists, a rare's far sell price is the one
committed with d47.

### Commodity index {#commodity-index}

There is no setting for this one. The project builds an index of commodity prices once a day from
Spansh's station data - for each commodity, the average and highest sell price and the average and
lowest buy price - and publishes it as `commodities.tsv` on the `commodities-1` release on github.com.
Fleet carriers, construction sites and markets last seen more than 30 days before are left out.

D47 downloads it only when you ask for commodity prices and the copy in `data\commodities` is missing
or more than 20 hours old. Nothing about you goes with the request. A download replaces the copy on
disk only once it reads as an index; one that fails leaves the old copy in use and is tried again when
you next ask, no sooner than an hour after. Until a copy exists, only galactic averages are given.

### Share with EDDN {#eddn}

A setting in **Sharing**, under **Outside sources**, off by default. While it is on, opening a
station's commodity market while d47 is running sends that market's prices to EDDN, the relay the
galaxy sites read, so other Commanders' searches see them. Each commodity's buy and sell price,
stock and demand goes, with the station, its market id and its system, the game's version and
build, whether Horizons and Odyssey are running, and a random number made on this PC for your
Commander. Opening a station's outfitting sends the names of the modules it sells, with no
prices. The signals and body counts your system scanner finds are sent too, with
the system's name and position. Codex discoveries, settlements you approach, nav beacon scans and
routes you plot go too; a plotted route is where you intend to go, not something the galaxy shows.

Your Commander name does not go. The random number stands in for it, one per Commander, kept in
`data\eddn-uploaders.json`; it is not the donation number and not the story-ratings number. Not
your Frontier ID, credits, cargo, ship or any key goes either. Only what happens while d47 is
running is sent: journals read from before it started, a market opened more than five minutes
ago, and anything while Elite runs a different Commander than the one shown are never sent. A
Debug build sends to EDDN's test schemas.

Nothing is sent while you are inside an Operation. The instance's station, its star system
position and the signals seen there stay off EDDN, and sharing resumes when you leave. A scan run
begun in the main game is still sent when the Operation starts.

Messages are sent in the background, from a queue of at most 100. A refusal is not tried again;
a timeout or a server error is tried again no sooner than 60 seconds later, up to three tries in
all. The log records the first accepted message and, at shutdown, how many were accepted, refused
and dropped; only counts and schema names reach it. Nothing is written to disk. The model cannot turn the setting on. If another program already
sends your game data to EDDN, leave this off: sending it twice adds nothing. With it off, nothing
is sent.

### Why the filters are checked here rather than there

The search service **ignores filter keys it does not recognise**. It does not reject them or
warn about them. Measured against the live service on 2026-08-14, within 20 light years of Sol:

| Request | Result |
|---|---|
| `allegiance: ["Federation"]` | 60 systems |
| `allegience: ["Federation"]` (misspelled) | 108 systems |
| `not_a_real_filter: ["Federation"]` | 108 systems |
| no allegiance filter at all | 108 systems |

The misspelled row is the dangerous one. Nothing fails, nothing warns, and the answer that comes
back is a perfectly good answer to a question nobody asked — you asked for Federation systems
and got every system, presented as though the filter had applied.

So d47 keeps its own closed list of filters and refuses one it does not know **before** building
a request. If you ask for something that is not on the list, you get told what is, rather than a
confident wrong answer. This is the first guardrail — never invent game data — applied to a
service that will let you invent it without complaint.

The filters are `distance`, `allegiance`, `government`, `primary_economy`, `security`, `state`,
`faction`, `controlling_faction`, `power`, `acquiring_power`, `power_state`,
`population` and `colonised`. Ranges take
one number for an upper bound (`30` means within 30), a minimum with a trailing dash (`200-`) or two
separated by a dash (`10-50`), so a `population` of `0` means unpopulated.

`acquiring_power` finds the Unoccupied systems a Power is acquiring, which `power` cannot because they have no
controlling power. It is sent as Spansh's `power` on systems and `system_power` on stations, and `mine` means the
Commander's pledged Power; an unpledged Commander is told so and no search runs. Each system the service reports
as acquired carries each acquiring Power's progress. `search_stations` also takes `min_distance`, which without
`max_distance` leaves the far limit open.

#### Each search kind has its own keys

The systems, stations and bodies searches do not share keys. One list of filters in
`GalaxyQuery.cs` carries each filter's key per search kind, and no key for a kind whose index does
not honour it. A tool offers exactly its kind's filters, and a filter asked of a kind that does not
honour it is refused by name. Probed on 2026-10-03 around Sol, each against a no-filter control and
an unknown key:

| Concept | Systems (30 ly, control 287) | Stations (20 ly, control 3,601) | Bodies (20 ly, control 1,315) |
| --- | --- | --- | --- |
| Controlling power, Jerome Archer | `controlling_power` 191 | `system_controlling_power` 2,528 | `system_controlling_power` 916 |
| Powerplay state, Fortified | `power_state` 70 | `system_power_state` 1,284 | `system_power_state` 387 |
| Population | `population` comparison 0–0: 11; 1–1,000,000: 113 | `system_population` comparison 0–0: 0; 1e9–1e12: 548 | ignored |
| Number of bodies | `body_count` comparison | not offered | not offered |
| Furthest body, at least | `bodies` holding a `distance_to_arrival` comparison | not offered | not offered |
| Colonised | `is_colonised` true: 5 of 26 at 12 ly | `system_is_colonised` true: 522 | ignored |
| Allegiance, government, security | honoured | `system_*` ignored; `security` ignored | ignored |

The systems search carries all of them, and the stations search all but the number of bodies and the furthest body. The body search carries `power` and `power_state`, and
refuses the rest by name.

#### A boolean filter cannot express false

Probed on or before 2026-10-06, `is_colonised` returned the same 5 systems for `"true"`, `"false"`, `"False"`, JSON `true` and JSON
`false`. So `colonised` means "only colonised systems": true sends `"true"`, and false sends nothing.

#### Population takes the comparison shape

The service drops `population` in the `{"min","max"}` shape that `distance` uses. Probed before
2026-09-08 within 15 light years of Sol, where 48 of the 51 systems are populated:

| Request | Systems returned |
|---|---|
| no filter at all | 51 |
| `population: {"min":"0","max":"0"}` | 51 |
| `population: {"value":["0","0"],"comparison":"<=>"}` | **4** |
| `population: {"value":["1","1000000000000"],"comparison":"<=>"}` | **47** |

So `population` is sent as a comparison: `{"value":["min","max"],"comparison":"<=>"}`. `distance`
is the one numeric filter the service honours in the min/max shape.

#### The furthest body is a filter inside another

`furthest_body` is sent as `bodies: {"distance_to_arrival": {"value":["20000","1000000000000"],"comparison":"<=>"}}`.
Written flat, as `distance_to_arrival` or `bodies.distance_to_arrival`, the service ignores it without an error
(probed on 2026-12-27). It matches a system when any one body is in the range, which is right for a minimum and
wrong for a maximum, so `furthest_body` takes only a minimum and D47 refuses an upper bound.

`bodies` is sent as `body_count`, whose upper bound is 2147483647 when none is given. The service answers HTTP 500 to
a larger one (probed on 2026-12-27), where the other comparisons accept 1000000000000.

#### A worse trap than the misspelling: a real filter that matches nothing

`state` is not sent under the name `state`, and finding that out cost a measurement rather than a
guess. There **is** a field called `state`. It has its own published value list carrying exactly the
twenty-one words this filter accepts, and it is honoured rather than dropped. It also matches
nothing — zero systems for every value, including `None`, where a bogus key returns the unfiltered
count. No result row carries a `state` field at all.

| Request, within 200 light years of Sol | Result |
|---|---|
| no state filter | 10,000 (the cap) |
| `state: ["Boom"]` | **0** |
| `state: ["None"]` | **0** |
| `controlling_minor_faction_state: ["Boom"]` | 1,286 |
| `controlling_minor_faction_state: ["Outbreak"]` | 68 |

Measured 2026-08-15. This fails as an *empty* answer rather than a wrong one, which is worse than
the misspelling above: "there are no systems in Boom near you" reads as a fact about the galaxy, and
a Commander has no way to tell it from one. So d47 offers the short word and sends the long key.

The state itself is **crowd-reported and turns over on the background simulation's tick**, so the
answer says systems *reported* in Boom — the same framing the station stock carries.

### What comes back

Measured before 2026-09-08, one system record from the service is **268 KB** — every body, every station, every market. A
search returning three systems is 44 KB. None of that reaches the model: d47 reads six fields
per system and drops the rest, so the answer is a handful of facts that can be said out loud in
a cockpit rather than a database dump billed by the token.

The station list is read for its length and then discarded. How many stations a system has is
worth saying; which ones they are is the next question.

Results always say how many matched in total, not just how many were read out. "412 systems
matched; here are the nearest 5" is a different answer from "there are 5".

### Where to buy it, and what it costs there {#where-to-buy-it}

*Where can I buy tritium?* — and, the same question read backwards, *where do I dump 700 tonnes
of it?*

**How much you want is part of the question, not a detail.** A station 40 light years further out
that is 200 credits a tonne cheaper is the wrong answer for eight tonnes and the right one for
seven hundred and eighty. Tell Directive 47 the tonnage and it ranks by what the whole load costs
to go and get; leave it out and it ranks by price and tells you the distance.

Say the tonnage and **stations that cannot fill the order drop out entirely**. The cheapest steel
in the bubble is not an answer if the station is holding nine tonnes of it.

**Every price has a date on it, and this is the part to take seriously.** Prices come from other
Commanders docking and sharing what they saw. Supply ages fastest of all — a colonisation rush
strips a station in hours — so an answer that sounded current would be worse than one that admits
it is a month old:

```text
Best for buying 700 tonnes of Tritium within 50 ly of Sol: Jameson Memorial (Shinrarta Dezhra),
14.5 ly, 42,050 cr a tonne, 12,400 in stock, 29,435,000 cr for the load — reported 6 hours ago. Searched out to 50 ly.
```

A market **you** stood in yourself is labelled as yours, because it is the one figure with no
caveat. Stations dropped for quoting prices too old to trust are counted rather than silently
skipped — "nothing within fifty light years" and "eleven stations, all quoting last month" are
different answers, and only one of them means you should look further out.

**Fleet carriers are left out unless you ask for one, or no station in range answers.** Their prices
are set by their owner and can be a joke, and the carrier may be a hundred light years away by the time
you arrive. When no station answers, the search runs again with carriers; the Market page marks each
carrier row FLEET CARRIER and opens the answer with a Carriers only line saying no station in range
sells it and that the owners set the prices.

#### The radius answered is the radius searched

**The search asks for the commodity by name.** It fetches a fixed number of the nearest markets —
150 — and near a busy system those 150 are only a few light years across. So it narrows the request
to stations that actually hold stock of the thing you asked about, and spends the whole 150 on
those.

That is there because of what happened without it. Asked for the closest place to buy 200 Landmines
near Eurybia, Directive 47 said there was none within 250 light years — twice, with rising
confidence — while its own data source had 5,229 units eleven light years away. The 150 nearest
markets to Eurybia carried none, and "none of the ones I looked at" had been reported as "none in
the radius".

**And where it still runs short, it says so.** If the 150 run out before the radius does, a negative
answer names the distance actually reached rather than the one you asked about:

```text
Nothing in the 150 markets I could check is buying Land Mines in 200 tonne lots. Those reach
14.2 light years of the 250 you asked about, so there is more out there I have not looked at.
```

Nothing extra is fetched for any of this. The trade route planner already pulls whole markets for
everything in range and already caches them, so asking about two commodities in one evening costs
one lookup, and the ranking runs here on your own machine.

### When it cannot answer

Everything that can go wrong becomes a sentence rather than an error: the service being
unreachable, rate limiting you, taking too long, or having no record of the system you named.
A system the service does not know produces "I couldn't find one of those systems", not a
failed turn.

### The search pages {#search-pages}

The **System**, **Station**, **Outfitting** and **Signal** search pages, on the Search tab, share two
controls.

**Max report age** leaves out reports older than the age you pick. The choices are Any, 1 hour,
8 hours, 16 hours, 1 day, 2 days, 3 days, 7 days, 14 days, 30 days and 180 days. Any sends no bound.
A page opens on Any for System and Signal, and on 3 days for Station and Outfitting; CLEAR puts it
back. The choice goes to the service as `max_report_age_hours`, and replaying a search from history
restores it. The Outfitting table's **Updated** column shows the stock date the age filters on. The
Market page has the same dropdown, labelled **Max price age**, and opens on 3 days, and a **Distance in LY**
box that opens on 50; the Trade page's **Max price age** box is the same dropdown.

**Start from** lists your saved searches and the [quick searches](#quick-searches), at the top of the
form. Picking one fills the form and runs it. The button reads "Choose a saved search" until you pick
one, then shows the search you picked until you change a field, press CLEAR, or another search
arrives. While one of your own searches is shown, **FORGET THIS SEARCH** sits under the dropdown.

The desktop scrolls every row of a search answer; the headset shows 25 to a page with **PREVIOUS** and
**NEXT**, and **FETCH THE NEXT 25** asks the service for more.

### The Faction search page {#faction-page}

**Faction** sits between Systems and Stations on the Search tab. It shows where one minor faction is
present and the state it is in. It opens on your squadron's faction when D47 knows it, and otherwise
empty, with the **FACTION** field focused and listing faction names as you type. Choosing a minor
faction in Find opens the page on it. A line under the field says whether the faction shown is your
squadron's.

The page asks the galaxy search for every system the faction is present in, which takes several large
requests, so it runs off the tick thread and shows `SEARCHING` with how many systems it has read. A
failure shows the galaxy search's own sentence with **RETRY**. **REFRESH** asks again past the
one-hour hold on a report, and the line under the faction's name says how old the report is. On the
headset the field is behind **CHANGE FACTION**, and **BACK** returns without changing anything.

A segment under the faction's name switches between four sections.

- **Overview** shows government, allegiance, the systems the faction is present in and controls, the
  stations it controls, and how many systems have it in a war, civil war or election, active or
  pending. Under them, four groups (Economy, Security, Conflict, Other) count the systems in each
  active state, largest first, with each count's share of the systems present. A state no system is in
  is left out.
- **Systems** has one row per system: influence, active, pending and recovering states, whether the
  faction controls it, and how old the data is. Every heading sorts, a third press returns to
  Influence, most first, and the box above the table filters by system name. Where your own journal
  reading of a system is newer than the report's, the row uses it and the age reads
  `you saw it 2 hours ago`, or `unchanged since the tick` while that reading is the same as your last one before the tick. A report over 30 days old reads `OLD REPORT` and its states turn grey.
  The desktop scrolls every row; the headset shows 25 to a page with **PREVIOUS** and **NEXT**.
- **Conflicts** has one row per system where the faction has a war, civil war or election, active
  before pending, then by system name. **Opponent** is the faction your own reading of the system
  names; otherwise the one other faction in the same state; otherwise `One of 3 factions` with their
  names under it (the first three, then `and N more`); and `Opponent not known yet` when no other
  faction shows the state. **Days won** (ours – theirs) and **At stake** come from your own reading, with
  `unchanged since the tick` under the days won while that reading has not changed since the tick, and
  are `—` for a system you have not visited. The row count equals Overview's conflict count.
- **Assets** lists the stations the faction controls: station, system, type, largest pad and distance
  from arrival. The box finds a station or system name, the kind dropdown filters by the station types
  the galaxy search reports (each with its count, largest first), and every heading sorts; a third
  press returns to System, then station name. The headset shows 25 rows to a page.

Supporter counts, influence history, results of finished conflicts and happiness outside systems you
have visited are not shown, because no source gives them.

```csharp
Task<FactionReport> FactionAsync(string faction, CancellationToken cancellationToken, bool refresh = false, IProgress<FactionProgress>? progress = null);
```

### Quick searches {#quick-searches}

Eleven fixed searches run by phrase with no model involved, measured from the Commander's own
system. Each has four search phrases: "{name} search", "run the {name} search", "nearest {name}" and
"find the nearest {name}". Each also has four course phrases: "set course for nearest {name}",
"set a course for nearest {name}", "plot a course to nearest {name}" and "plot a route to nearest {name}",
which run the search and then plot a course to the first result's system. "Closest" is heard as "nearest"
in every phrase, and "the" is ignored.

| Name | Tool | Arguments |
| --- | --- | --- |
| raw material trader | `search_stations` | `material_trader` Raw |
| manufactured material trader | `search_stations` | `material_trader` Manufactured |
| encoded material trader | `search_stations` | `material_trader` Encoded |
| guardian technology broker | `search_stations` | `technology_broker` Guardian |
| human technology broker | `search_stations` | `technology_broker` Human |
| universal cartographics | `search_stations` | `services` Universal Cartographics |
| vista genomics | `search_stations` | `services` Vista Genomics |
| black market | `search_stations` | `services` Black Market |
| record cleaner | `search_stations` | `services` Record Cleaner |
| pioneer supplies | `search_stations` | `services` Pioneer Supplies |
| anarchy outbreak | `search_systems` | `government` Anarchy, `state` Outbreak |

```csharp
yield return new DynamicCommand(phrase, GalaxyCapability.Id, search.Tool, search.Arguments);
```

#### `course_to_quick_search`

Runs a quick search and plots a course to the system of its first result. The Commander reaches it
by voice; a model that asks for it is refused. It says one sentence naming the station and system as
the map starts moving, then reports the plot. With nothing found it plots nothing and says so.

```json
{"type":"object","properties":{"search":{"type":"string","description":"Which quick search to run.","enum":["raw material trader","manufactured material trader","encoded material trader","guardian technology broker","human technology broker","universal cartographics","vista genomics","black market","record cleaner","pioneer supplies","anarchy outbreak"]}},"required":["search"],"additionalProperties":false}
```

### Tools

#### `search_systems`

Find star systems matching some criteria, nearest first.

```json
{"type":"object","properties":{"acquiring_power":{"type":"string","description":"A Powerplay power acquiring the system, which has no controlling power yet; \u0022mine\u0022 is the Commander\u0027s pledged power. Use with power_state Unoccupied.","enum":["mine","A. Lavigny-Duval","Aisling Duval","Archon Delaine","Denton Patreus","Edmund Mahon","Felicia Winters","Jerome Archer","Li Yong-Rui","Nakato Kaine","Pranav Antal","Yuri Grom","Zemina Torval"]},"allegiance":{"type":"string","description":"Superpower allegiance. One or more, comma-separated: Alliance, Empire, Federation, Guardian, Independent, Pilots Federation, Thargoid."},"bodies":{"type":"string","description":"How many bodies the system has, stars included. \u002210-\u0022 means 10 or more."},"colonised":{"type":"boolean","description":"Only colonised systems."},"confirmed_state":{"type":"boolean","description":"Only systems whose controlling faction also lists one of the state values as active. Needs state."},"controlling_faction":{"type":"string","description":"The controlling minor faction, by its exact name."},"distance":{"type":"string","description":"How far to look, in light years."},"faction":{"type":"string","description":"A minor faction present in the system, by its exact name."},"furthest_body":{"type":"string","description":"How far the furthest body is from arrival, in light seconds, stars included. A minimum only: \u002220000-\u0022 means at least 20,000."},"government":{"type":"string","description":"Form of government.","enum":["Anarchy","Communism","Confederacy","Cooperative","Corporate","Democracy","Dictatorship","Feudal","None","Patronage","Prison","Prison Colony","Theocracy"]},"limit":{"type":"integer","description":"How many to return, 1 to 100. Default 25."},"max_report_age_hours":{"type":"integer","description":"Leave out reports older than this many hours, 1 to 8,760. Absent or 0 means any age."},"near":{"type":"string","description":"Measure from this system. Defaults to theirs."},"order":{"type":"string","description":"asc or desc. Default is the usual direction for order_by: desc for population, bodies, updated, asc for the rest.","enum":["asc","desc"]},"order_by":{"type":"string","description":"What to sort by across the whole search, not only the rows shown. Default distance, nearest first.","enum":["distance","name","allegiance","government","economy","security","power","population","bodies","updated"]},"page":{"type":"integer","description":"Which page of results, from 1; each page holds limit results. Ask for page 2 and on only to continue the search just answered."},"population":{"type":"string","description":"How many people live there. \u00220\u0022 means unpopulated."},"power":{"type":"string","description":"The Powerplay power controlling the system.","enum":["A. Lavigny-Duval","Aisling Duval","Archon Delaine","Denton Patreus","Edmund Mahon","Felicia Winters","Jerome Archer","Li Yong-Rui","Nakato Kaine","Pranav Antal","Yuri Grom","Zemina Torval"]},"power_state":{"type":"string","description":"The system\u0027s Powerplay state.","enum":["Exploited","Fortified","Stronghold","Unoccupied"]},"primary_economy":{"type":"string","description":"The system\u0027s main economy.","enum":["Agriculture","Colony","Extraction","High Tech","Industrial","Military","None","Refinery","Service","Terraforming","Tourism"]},"security":{"type":"string","description":"Security level.","enum":["Anarchy","High","High Criminal","Low","Low Criminal","Medium","Medium Criminal"]},"state":{"type":"string","description":"What the controlling faction is going through. Crowd-reported, so this finds systems reported in that state. One or more, comma-separated: Blight, Boom, Bust, Civil Liberty, Civil Unrest, Civil War, Drought, Election, Expansion, Famine, Infrastructure Failure, Investment, Lockdown, Natural Disaster, None, Outbreak, Pirate Attack, Public Holiday, Retreat, Terrorist Attack, War."}},"required":[],"additionalProperties":false}
```

A search with no filters is run: it returns the nearest systems, or the top of the whole galaxy when `order_by` is given.

**`order_by` sorts the whole search, not the rows shown.** The service sorts on `distance`,
`name`, `allegiance`, `government`, `economy`, `security`, `power`, `population`, `bodies` and `updated`, so
"the most populous systems near me" is `order_by: population` and asks for the top of the whole
search. `order` is `asc` or `desc`; left out, it is the field's usual direction, which is `desc`
for `population`, `bodies` and `updated`. `search_stations` and `find_body` take the same two arguments
with their own fields. On the Search tab a column the service cannot sort on still sorts: it
sorts the rows already fetched, the head says only those rows are sorted, and the page
remembers the sort for its next search. FILTER on the Search tab hides rows already fetched by
the values of a column, applies to each later page as it arrives, sends nothing to the service,
and leaves the spoken answer unchanged. A new search clears it.

A `faction` or `controlling_faction` value is matched against the minor factions the Commander's
journals name, and sent in the journal's spelling when one matches. The service needs the exact
name, so a name that matches none is sent as given, and an empty result then says the name may be
misspelled rather than that the faction is absent.

`state` matches the controlling faction's main state, the one state Spansh gives the faction, and takes
one or more values, comma-separated. Spansh often gives a main state without listing it among the
faction's active states, and such a state is usually wrong. `confirmed_state` keeps only the systems
whose controlling faction also lists one of the `state` values as active. Without `state` it is refused.

The service ignores a filter on `active_states` without an error (probed on 2026-12-27), so
`confirmed_state` is not sent. D47 reads the service's matches 100 at a time and keeps the confirmed
ones until the page is full, for at most three requests. The answer gives the number found so far,
because the service's total counts unconfirmed systems too. When three requests do not fill the page,
the answer says that only the first 300 matches were checked.

In the Search > Systems table, a main state that is not among the faction's active states is
marked: "Boom (unconfirmed)".

`faction` matches a faction present by exact name, and is sent as one element of `minor_faction_presences`
with `name` only:

```json
{"minor_faction_presences":[{"name":{"value":["Sol Nationalists"]}}]}
```

On a faction search, each system in the answer also names its controlling faction, the named
faction's influence there, and the date the system was last reported. The service sends influence
as a fraction of 1, and the answer gives it as a percentage. Searches without a faction filter leave these out. A search with a `power` or `power_state` filter names each system's controlling
power and its Powerplay state. A Stronghold system may have no Stronghold Carrier. With `power_state`
Stronghold, the text returned to the model ends by saying so and naming `search_stations` as the
search that finds them; the page and the spoken form of the answer leave that sentence out.

Every answer is kept as the last systems search, with the arguments as given, the system it was
measured from, the result and what was said. A search that fails keeps nothing.

`search_systems`, `search_stations`, `search_outfitting`, `find_signal` and `find_body` take `page`, from 1, and each page holds `limit`
rows, so page 3 at `limit` 25 asks the service for rows 51 to 75. Page 2 and on continues the last
answer: when that answer has the same arguments and one page fewer, the rows are added to it, and
the spoken answer opens with which rows these are, such as "Systems 26 to 50 of 1234". A later page
adds no search history entry, and the kept arguments leave out `page`, so a saved or refreshed
search asks for the whole search again. Each answer records whether the service has more rows: a
page shorter than `limit` is the last. `find_signal` asks no service: it skips the first
`(page − 1) × limit` matches of the local index and scans, and has more when matches remain past the page.

#### `search_stations`

Find stations by type, landing pad, distance from arrival, services, material trader, technology
broker, a module or ship sold there, or their system's filters, nearest first.

```json
{"type":"object","properties":{"acquiring_power":{"type":"string","description":"A Powerplay power acquiring the system, which has no controlling power yet; \u0022mine\u0022 is the Commander\u0027s pledged power. Use with power_state Unoccupied.","enum":["mine","A. Lavigny-Duval","Aisling Duval","Archon Delaine","Denton Patreus","Edmund Mahon","Felicia Winters","Jerome Archer","Li Yong-Rui","Nakato Kaine","Pranav Antal","Yuri Grom","Zemina Torval"]},"allegiance":{"type":"string","description":"Superpower allegiance. One or more, comma-separated: Alliance, Empire, Federation, Guardian, Independent, Pilots Federation, Thargoid."},"colonised":{"type":"boolean","description":"Only colonised systems."},"controlling_faction":{"type":"string","description":"The controlling minor faction, by its exact name."},"government":{"type":"string","description":"Form of government.","enum":["Anarchy","Communism","Confederacy","Cooperative","Corporate","Democracy","Dictatorship","Feudal","None","Patronage","Prison","Prison Colony","Theocracy"]},"limit":{"type":"integer","description":"How many to return, 1 to 100. Default 25."},"material_trader":{"type":"string","description":"A material trader of this kind.","enum":["Raw","Manufactured","Encoded"]},"max_distance":{"type":"number","description":"How far to look, in light years. Default 500."},"max_report_age_hours":{"type":"integer","description":"Leave out reports older than this many hours, 1 to 8,760. Default 72, three days; 0 means any age."},"max_station_distance":{"type":"number","description":"Furthest from the star, in light seconds."},"min_distance":{"type":"number","description":"At least this far from the search origin, in light years. Without max_distance, nothing limits how far."},"min_pad":{"type":"string","description":"Large, or Medium for at least one medium pad.","enum":["Medium","Large"]},"module":{"type":"string","description":"A module sold there, by name, or a vehicle: Nomad, Rhino, Scarab or Scorpion."},"module_class":{"type":"string","description":"Module size, 0 to 8.","enum":["0","1","2","3","4","5","6","7","8"]},"module_mount":{"type":"string","description":"A weapon mount.","enum":["fixed","gimballed","turreted"]},"module_rating":{"type":"string","description":"Module rating, A to I.","enum":["A","B","C","D","E","F","G","H","I"]},"near":{"type":"string","description":"Search out from this system. Defaults to theirs."},"order":{"type":"string","description":"asc or desc. Default is the usual direction for order_by: desc for updated, asc for the rest.","enum":["asc","desc"]},"order_by":{"type":"string","description":"What to sort by across the whole search, not only the rows shown. Default distance, nearest first.","enum":["distance","name","system","from_star","updated"]},"page":{"type":"integer","description":"Which page of results, from 1; each page holds limit results. Ask for page 2 and on only to continue the search just answered."},"population":{"type":"string","description":"How many people live there. \u00220\u0022 means unpopulated."},"power":{"type":"string","description":"The Powerplay power controlling the system.","enum":["A. Lavigny-Duval","Aisling Duval","Archon Delaine","Denton Patreus","Edmund Mahon","Felicia Winters","Jerome Archer","Li Yong-Rui","Nakato Kaine","Pranav Antal","Yuri Grom","Zemina Torval"]},"power_state":{"type":"string","description":"The system\u0027s Powerplay state.","enum":["Exploited","Fortified","Stronghold","Unoccupied"]},"primary_economy":{"type":"string","description":"The system\u0027s main economy.","enum":["Agriculture","Colony","Extraction","High Tech","Industrial","Military","None","Refinery","Service","Terraforming","Tourism"]},"services":{"type":"string","description":"Services the station must all have, comma-separated: Market, Black Market, Shipyard, Outfitting, Refuel, Repair, Rearm, Material Trader, Technology Broker, Universal Cartographics, Vista Genomics, Pioneer Supplies, Record Cleaner, Bartender, Apex Interstellar, Frontline Solutions, Search and Rescue, Redemption Office, Crew Lounge, Contacts, Missions, Missions Generated, On Dock Mission, Tuning, Workshop, Refinery Contact, Powerplay, Shop, Livery, Social Space, Squadron Bank, System Colonisation, Construction Services, Fleet Carrier Administration, Fleet Carrier Fuel, Fleet Carrier Management, Fleet Carrier Vendor."},"ship":{"type":"string","description":"A ship sold there, by name."},"state":{"type":"string","description":"What the controlling faction is going through. Crowd-reported, so this finds systems reported in that state. One or more, comma-separated: Blight, Boom, Bust, Civil Liberty, Civil Unrest, Civil War, Drought, Election, Expansion, Famine, Infrastructure Failure, Investment, Lockdown, Natural Disaster, None, Outbreak, Pirate Attack, Public Holiday, Retreat, Terrorist Attack, War."},"station_economy":{"type":"string","description":"The station\u0027s own main economy. One or more, comma-separated: Agriculture, Colony, Extraction, High Tech, Industrial, Military, Prison, Private Enterprise, Refinery, Rescue, Service, Terraforming, Tourism."},"station_state":{"type":"string","description":"The station\u0027s own state. Crowd-reported, so it may be out of date. One or more, comma-separated: Construction, Damaged, DamagedHuman, UnderAttack, UnderRepairs."},"station_type":{"type":"string","description":"One or more, comma-separated: Starport, Outpost, Surface port, Settlement, Fleet carrier, Megaship, Stronghold carrier. Stronghold carrier is searched on its own, with no other type, and finds the named power\u0027s carriers, or the pledged Power\u0027s when none is named."},"technology_broker":{"type":"string","description":"A technology broker of this kind.","enum":["Guardian","Human"]}},"required":[],"additionalProperties":false}
```

`station_type` takes one or more of Starport, Outpost, Surface port, Settlement, Fleet carrier and
Megaship, each sent as every one of the service's types of that kind: Surface port is
`Planetary Outpost` and `Planetary Port`. Left out, every type but `Drake-Class Carrier` is sent,
so fleet carriers appear only when named. Construction depots and surface settlements have no
`station_type` of their own, and are found only when it is left out.
Stronghold carrier sends the exact name `Stronghold Carrier` and Stronghold state, sends no type, and is
searched on its own. A named `power` is searched whatever the pledge, and sent as
`system_controlling_power`. The answer then ends by saying which Power the Commander must be pledged to
to dock there, unless it is the one they are pledged to; with several Powers named, it says they can
dock only at their own Power's carriers. With no `power`, the request adds the pledged Power. Only an
unpledged search that names no Power sends no request, and gets a sentence instead.

`min_pad` Large sends `has_large_pad`. Medium sends `medium_pads` as a comparison from 1, so it
finds stations with at least one medium pad, and a station with only large pads is left out.
`max_station_distance` is `distance_to_arrival` as a comparison from 0.

`services` are sent as one object per service, so a station must have every one asked for. Rearm
is sent as `Restock`, the service's own name. `material_trader` is a choice of its own.

`technology_broker` matches the type d47 shows, which is Human for every broker in a colonised system
whatever Spansh labels it. Guardian sends `technology_broker` Guardian with `system_is_colonised` false,
as a JSON boolean. Human reads the stations with the Technology Broker service and no
`technology_broker` key, 100 at a time in the asked order, and keeps those that read Human until the page
is filled, as for a checked mount; its total is two counts added together, the stations with the service
in a colonised system and those Spansh labels Human outside one. With `colonised`, Human sends the
Technology Broker service and the filter with no `technology_broker` key, since every such broker is
Human, and Guardian is refused.

The station search honours fewer of the system filters than the systems search does. Probed on
2026-10-03, stations within 20 light years of Sol (control 3,601, an unknown key 3,601):

| Filter | Shape | Result |
| --- | --- | --- |
| `type` Outpost | choice | 104 |
| `has_large_pad` | choice `"true"` | 2,918 (and 2,918 for `"false"`) |
| `medium_pads` 1–100 | comparison | 2,441 |
| `distance_to_arrival` 0–100 Ls | comparison | 1,403 (min/max: 3,596, ignored) |
| `material_trader` Raw | choice | 3 |
| `technology_broker` Guardian | choice | 2 |
| `system_is_colonised` | boolean `false` or `true` | stations outside or inside colonised systems (probed 2026-11-22); any array, `[false]` included, means true |
| `allegiance` Federation (the station's) | choice | 1,003 |
| `government` Democracy (the station's) | choice | 434 |
| `controlling_minor_faction` Mother Gaia | choice | 22 |
| `controlling_minor_faction_state` Boom | choice | 384 |
| `system_primary_economy` Industrial | choice | 699 |
| `system_allegiance`, `system_government`, `security`, `system_security` | choice | 3,601, ignored |

Services, within 60 light years of Sol: Material Trader alone 149, Technology Broker alone 90, both
names in one `value` array 198 (either), and one object per service 41 (both).

Probed on 2026-10-09, stations within 60 light years of Sol, where the control is capped at
10,000: `primary_economy` Refinery, the station's own economy, 1,598; `system_primary_economy`
Refinery 7,506; `minor_faction_presences` with a state 10,000, ignored.

So `allegiance`, `government`, `state` and `controlling_faction` are the station's own, and
`security` and `faction` are refused by name: find the
system first, then its stations. `primary_economy` is the system's economy; `station_economy` is
the station's own, one or more of Agriculture, Colony, Extraction, High Tech, Industrial, Military,
Prison, Private Enterprise, Refinery, Rescue, Service, Terraforming and Tourism, and is refused by
`search_systems`.
`station_state` is the station's own state, one or more of Construction, Damaged, DamagedHuman, UnderAttack
and UnderRepairs. The state is crowd-reported and may be out of date, so a search with it says each
station's state in words, marked as reported. A `controlling_faction` is corrected against the
journals' faction names as on `search_systems`. A search with nothing but a distance is refused.

`max_distance` has no upper limit in d47: any positive radius is sent as asked, and the answer's
"within N light years" stays true. Measured on 2026-10-23 from Sol, sorted farthest first, station
searches at 500, 501, 1,000, 5,000 and 99,999 light years answered in 1.2 to 1.9 seconds, and the
farthest result lay at the radius asked for (65,647 light years at 99,999, the farthest station from
Sol in the index). Filtered searches at 99,999 answered in about 1.6 seconds.

`max_report_age_hours` (1 to 8,760) on `search_systems`, `search_stations` and `search_outfitting`, and
`max_price_age_hours` on the module and ship branches of `find_nearest_station`, leave out reports older than
that. On `search_stations`, `search_outfitting` and `find_nearest_station` absent means 72 hours, three days,
and 0 sends no bound; on `search_systems` and `find_signal` absent or 0 sends no bound. The bound goes to the service as a date range on `outfitting_updated_at`
for a module, `shipyard_updated_at` for a ship, and `updated_at` otherwise, and the answer says how far back
it looked.

The answer gives each station, its system, distance, type, largest pad, distance from arrival, and
which of the asked-for services it has. Every answer is kept as the last stations search; a search
that fails keeps nothing.

#### `search_outfitting`

Find stations that sell several modules, or modules and a ship, at once, nearest first.
An answer with a ship says the shipyard lists are as other Commanders' tools last reported them. The hulls at the nearest five stations are checked against EDSM's last shipyard report, and one more station is checked for each station left out, up to fifteen. A station whose newer report does not list the hull is left out and counted in the answer.

```json
{"type":"object","properties":{"include_carriers":{"type":"boolean","description":"Include fleet carriers. Default false."},"items":{"type":"string","description":"Comma-separated: modules by name with an optional size, rating and mount, the vehicles Nomad, Rhino, Scarab and Scorpion, and at most one ship, such as \u00225A Frame Shift Drive (SCO), 2F Multi-Cannon gimballed, Python Mk II\u0022."},"limit":{"type":"integer","description":"How many to return, 1 to 100. Default 25."},"max_distance":{"type":"number","description":"How far to look, in light years. Default 500."},"max_report_age_hours":{"type":"integer","description":"Leave out reports older than this many hours, 1 to 8,760. Default 72, three days; 0 means any age."},"max_station_distance":{"type":"number","description":"Furthest from the star, in light seconds."},"min_pad":{"type":"string","description":"Large, or Medium for at least one medium pad.","enum":["Medium","Large"]},"near":{"type":"string","description":"Search out from this system. Defaults to theirs."},"page":{"type":"integer","description":"Which page of results, from 1; each page holds limit results. Ask for page 2 and on only to continue the search just answered."},"surface_stations":{"type":"boolean","description":"Include surface ports and settlements. Default true."}},"required":["items"],"additionalProperties":false}
```

`items` is comma-separated. A module is its catalogue name with an optional size, rating and mount,
such as `5A Frame Shift Drive (SCO)`, `2F Multi-Cannon gimballed` or `fuel scoop`; a ship is its
name, such as `Python Mk II`.

`items` also takes four vehicles, with or without "SRV" in front. No source reports a vehicle's own
stock, so each one searches for the hangars that carry it, and a station selling either of two is in
the answer:

| Vehicle | Searches for |
| --- | --- |
| Nomad | Vessel Hangar or Mk II Vessel Hangar |
| Rhino | Large Planetary Vehicle Hangar or Mk II Large Planetary Vehicle Hangar |
| Scarab | Planetary Vehicle Hangar |
| Scorpion | Planetary Vehicle Hangar, at a station with any share of Military economy |

A vehicle takes no size, rating or mount. The answer says that no source reports who sells the
vehicle itself. A mount is fixed, gimballed or turreted, as the first or last word; a
mount the specification table does not list for that module, size and rating is refused, naming
the mounts it does list. The service cannot filter on the mount, so where the table lists more than
one, d47 reads the stations' stock rows and keeps those listing the mount asked for, and the answer
states no total. An
unmatched name is refused with the closest catalogue names and is never sent. Every module must be
sold at the one station, and a search takes at most one ship: asking for two is refused with "One
ship per search."

Each module is sent as a group of its own in an array under `modules`, which the service requires
all of at one station. Probed on 2026-10-18 with Sol as the reference: 5A Frame Shift Drive (SCO)
with 0F Shutdown Field Neutraliser gave K3K-N8W at Barnard's Star, a different answer from either
alone; a ship with two module groups required all three. `ships` with two values means either
ship, and `ships` as an array of groups is ignored, which is why a second ship is refused.

`surface_stations` false leaves out surface ports and settlements, and `include_carriers` is false
unless set. `min_pad` and `max_station_distance` are sent as in `search_stations`. The tool takes
no system filters. The answer is kept as the last outfitting search, in the search history, and can
be saved by name.

#### `find_signal`

Find the nearest signal of a kind, such as a Hazardous RES, a nav beacon or a memorial.

```json
{"type":"object","properties":{"limit":{"type":"integer","description":"How many to return, 1 to 100. Default 25."},"max_distance":{"type":"number","description":"How far to look, in light years. Default 100."},"max_report_age_hours":{"type":"integer","description":"Leave out reports older than this many hours, 1 to 8,760. Absent or 0 means any age."},"near":{"type":"string","description":"Search out from this system. Defaults to theirs."},"page":{"type":"integer","description":"Which page of results, from 1; each page holds limit results. Ask for page 2 and on only to continue the search just answered."},"signal":{"type":"string","description":"A kind, one of Any RES, Nav beacon, Compromised nav beacon, Resource extraction site, Low RES, High RES, Hazardous RES, Colonisation beacon, Tourist beacon, Installation, Megaship, Titan, Listening post, Unregistered comms beacon, Notable stellar phenomena; or any part of a signal\u0027s name such as \u0022unauthorised\u0022, \u0022memorial\u0022 or \u0022Natalie Fraser\u0022."}},"required":["signal"],"additionalProperties":false}
```

`signal` is a kind's display name or "Any RES", tried first, or any part of a signal's name, such as
`unauthorised`, `memorial` or `Natalie Fraser`. It answers on
this machine from the daily signal index and the
Commander's own scans together. A signal held by both appears once, with the later date, and a
megaship appears once, where it was last seen.

`near` is placed from, in order: where the Commander is, when it is left out; a signal of the index
or of the Commander's own scans in that system; Spansh. Otherwise the
search is refused, saying the system's position is unknown. `max_distance` is in light years and
defaults to 100. `max_report_age_hours` (1 to 8,760) drops sightings last seen earlier than that many
hours ago, from the index and from the Commander's own scans, before ranking; absent or 0 applies no bound,
and the answer says how far back it looked.

Each row of the answer gives the signal's name, its system, the distance to two decimals, the date
last seen, and whether it came from the index or the Commander's own scan. The spoken answer names
the nearest and how long ago it was seen. With the index off, the answer says only the Commander's
own scans were searched; before the journal backfill is done, it says those scans are still loading.
A name search that finds nothing says that names are matched as they were uploaded, in the
uploader's game language. The answer is kept as the last signals search, in the search history, and
can be saved by name.

#### `list_rares`

List the rare goods within reach of a system, ordered by distance, name, station, distance from the star, supply, buy price, profit, total or report time.

```json
{"type":"object","properties":{"limit":{"type":"integer","description":"How many to return, 1 to 100. Default 25."},"max_distance":{"type":"number","description":"How far to look, in light years. Default 200."},"near":{"type":"string","description":"Search out from this system. Defaults to theirs."},"order":{"type":"string","description":"asc or desc. Default is descending for supply, profit, total and report time, ascending otherwise.","enum":["asc","desc"]},"order_by":{"type":"string","description":"What to sort by. Default distance.","enum":["distance","name","station","from_star","supply","price","profit","total","reported"]},"page":{"type":"integer","description":"Which page of results, from 1; each page holds limit results. Ask for page 2 and on only to continue the search just answered."}},"required":[],"additionalProperties":false}
```

Rows come from the rare goods d47 ships (where each is sold, and its distance from the star) joined
to the rare index (see [Rare index](#rare-index)) by symbol. The tool asks no market for a quote.
`near` defaults to the Commander's system; a system a rare is sold in, or the Commander's own, is
placed from known coordinates, and any other is placed through Galaxy search, which must be on.
`max_distance` is in light years and defaults to 200.

Each row gives the rare's name, station and system, the distance in light years and from the star in
light seconds, and from the index its supply (`Stock`), buy price and the age of the report. Profit is the far
sell price minus the buy price, and total is supply times the far sell price; each is left out when
either figure is missing. The far sell price is the index's, or the committed table's when the index
has none. `order_by` is `distance`, `name`, `station`, `from_star`, `supply`, `price`, `profit`, `total` or
`reported`; `order` defaults to descending for supply, profit, total and reported, and ascending for the rest. A rare with no value under the chosen order
sorts last. A rare with no supply stays in the list, and one with no index row shows no supply or price.

The answer names three rares at most, then counts the rest of the page; `limit` (default 25) and
`page` step through the range. The answer opens the Rare goods page of the Search tab, which lists every rare in reach, not one
page, in the same order, with a Rare run tile on each row that fills in the Stations page for that rare. When the index cannot be fetched, rares still list with distance and
far price, and the answer says supply and prices are not known.

#### `list_commodities`

Prices of market commodities across the galaxy: one commodity by name, or a list to compare them.

```json
{"type":"object","properties":{"category":{"type":"string","description":"Only this category. Default all.","enum":["Chemicals","Consumer Items","Foods","Industrial Materials","Legal Drugs","Machinery","Medicines","Metals","Minerals","Salvage","Slavery","Technology","Textiles","Waste","Weapons"]},"commodity":{"type":"string","description":"One commodity, by name. Leave out to list them."},"limit":{"type":"integer","description":"How many to return, 1 to 100. Default 25."},"order":{"type":"string","description":"asc or desc. Default is ascending for category, name, average_buy and lowest_buy, descending otherwise.","enum":["asc","desc"]},"order_by":{"type":"string","description":"What to sort by. Default category, then name.","enum":["category","name","galactic_average","average_sell","average_buy","average_profit","highest_sell","lowest_buy","highest_profit"]},"page":{"type":"integer","description":"Which page of results, from 1; each page holds limit results. Ask for page 2 and on only to continue the search just answered."}},"required":[],"additionalProperties":false}
```

It covers every market commodity except rare goods and Limpets, and names no station. Each row gives,
in credits per tonne:

- the galactic average: Elite's own figure, the one your commodity market shows. It comes from the
  newest of the markets you have opened that has it, so it is not known until you have opened one;
- the average and highest sell price, which is what stations pay you, and the average and lowest buy
  price, which is what they charge you. These come from the commodity index (see
  [Commodity index](#commodity-index));
- the average profit, which is the average sell price minus the average buy price, and the highest
  profit, which is the highest sell price minus the lowest buy price. Each is left out when either
  price is missing.

With `commodity`, the answer gives that commodity's figures and names the ones that are not known. A
rare good named there is answered with a pointer to `list_rares`.

Without it, the answer is a list, all of it or one `category`. `order_by` is `category`, `name`,
`galactic_average`, `average_sell`, `average_buy`, `average_profit`, `highest_sell`, `lowest_buy` or
`highest_profit`; without it the list is in category order, then by name within each category. `order`
defaults to ascending for category, name, average buy and lowest buy, and descending for the rest. A
commodity with no value under the chosen order sorts last. The answer names three commodities at
most, then counts the rest of the page; `limit` (default 25) and `page` step through the list. The
answer opens the Commodities page of the Search tab, which lists every commodity asked for, not one page, in the same
category and order, with a Market search from each row. Asked about one commodity, the page opens on its category.

The answer says how long ago the index's prices were collected. When the index cannot be fetched and
no copy exists, the galactic averages are still given, and the answer says the other prices are not
known.

#### `find_rare_run`

Plan a Powerplay rare run: where to sell a rare good in systems a Power is acquiring.

```json
{"type":"object","properties":{"max_rares":{"type":"number","description":"How many of the nearest rares to plan, 1 to 5. Default 5."},"min_distance":{"type":"number","description":"How far from the rare\u0027s system to sell, at least, in light years. Default 200."},"near":{"type":"string","description":"Where the nearest rares are measured from. Defaults to the Commander\u0027s system."},"power":{"type":"string","description":"The Power acquiring the systems to sell in: \u0022mine\u0022 for the Commander\u0027s pledged Power, or one of A. Lavigny-Duval, Aisling Duval, Archon Delaine, Denton Patreus, Edmund Mahon, Felicia Winters, Jerome Archer, Li Yong-Rui, Nakato Kaine, Pranav Antal, Yuri Grom, Zemina Torval. Default mine."},"rare":{"type":"string","description":"One rare good by name. Without it, the nearest rares are planned."}},"required":[],"additionalProperties":false}
```

For each rare, the tool runs one Galaxy search, measured from the rare's system, for Unoccupied
systems with `acquiring_power` set to the Power, at least `min_distance` light years away (default
200), nearest first. From those systems it takes the first three stations with a market, leaving out
fleet carriers, megaships and construction sites, and gives each with its system, the system's
distance from the rare's system and the Power's acquisition progress there.

`rare` names one rare good. Without it, the tool plans the `max_rares` rares (default 5, at most 5)
nearest `near`, which defaults to the Commander's system and is placed as `list_rares` places it.
`power` defaults to `mine`, the Commander's pledged Power; an unpledged Commander is told so and no
search runs. Galaxy search must be on.

Each rare in the answer has its `list_rares` row and its stations. A rare with no station found
says whether no acquisition system was reported in range, or how many were and that none had a
station with a market. The spoken answer names three stations at most and counts the rares it
left out.

#### `distance_between`

The straight-line distance in light years between two star systems.

```json
{"type":"object","properties":{"from":{"type":"string","description":"The system to measure from. Defaults to theirs."},"to":{"type":"string","description":"The system to measure to."}},"required":["to"],"additionalProperties":false}
```

The arithmetic is d47's own. The service returns positions and d47 computes the distance from
the coordinates, so "how far" has the same answer wherever it is asked from.

#### `describe_system`

One star system as Spansh last had it, said in a few sentences, with its page opened on the panel.

```json
{"type":"object","properties":{"system":{"type":"string","description":"The system to describe. Defaults to theirs."}},"required":[],"additionalProperties":false}
```

The answer gives the government, allegiance, primary economy, population, the controlling faction
and its state, the controlling power and its Powerplay state, the main star's class, luminosity and whether it is scoopable, how many stations of each kind, and
the date of Spansh's last report. With no `system`, it describes the system the Commander is in.

The panel opens **Search › System** on that system and stops following the Commander, as typing
the name there does. Pressing a system's name on any other page opens Search › System on it the same
way, and the copy glyph beside it still copies. The page, and each row of the Systems search with a position,
have **Show on galaxy map**, which opens the Galaxy map on the system. Only a question the Commander asked moves the panel, and a surface holding a
chooser stays where it is.

The page joins the Commander's own scans of the system to Spansh's record, and where Spansh has no
record it shows the Commander's scans alone, dated under **From your scans**. Each body on the Bodies
section carries marks after its name: **✓ Mapped by you** once the Commander has mapped it, **First
mapping** or **Map** with the mapped value when it is worth mapping, **Biology n of m** with the
value range while genera are left to sample and **✓ Biology m of m** once every genus is done, and
**Guardian signals**, **Thargoid signals** or **Geology** for the other things `get_system_worth`
lists there. Orange marks are still worth doing; cyan ones are done. The marks come from the
Commander's own scans, the Biology section's record and `get_system_worth`'s list, read the same way
for a system scanned in an earlier session. A scanned planet's page opens with **Your record**:
Mapping, Biology and Still worth doing. When the galaxy search fails and the Commander has scans of
the system, the page draws them under the failure notice with only Bodies, Biology and Orbits.

A name with no exact match answers with up to three close names and opens nothing; a misheard name
is usually one of them. A system Spansh has no record of is said to be unknown and opens nothing.

When the system is in Elite's list of visited systems for the Commander playing now, the answer
ends with one more sentence: how many times they have been, and the day of the last visit. A
system the list does not include adds nothing.

#### `get_target`

What the Commander has targeted: a locked ship, and the selection in the navigation panel from
Status.json's `Destination`.

```json
{"type":"object","properties":{},"required":[],"additionalProperties":false}
```

Asking "what have I targeted", "tell me about my target" or "what is my target" is answered
without a language model. The tool is always loaded, so a follow-up such as "what's the gravity on
it" reaches it too, and the model answers from its reply.

A locked ship comes first. It is the last `ShipTargeted` event with `TargetLocked` true, and gives the
hull, the pilot's name, rank, faction, legal status and bounty, as far as the scan has read them: the
name and rank at scan stage 1, the unconfirmed bounty at stage 2, and the faction, legal status and sometimes the bounty at stage 3. A
Commander's ship is said to be a Commander's, with its hull and legal status and no name. Shield and
hull health are left out because the game writes them only when a scan stage completes. Once the
target is dropped, the answer no longer mentions a ship. With a ship and a navigation selection, the
answer describes the ship, then the selection.

`Destination` holds a system address, a body id and a name. d47 reads the target in this order:

- **Body 0** is the system itself. The answer is the `describe_system` answer for that system,
  without opening its page.
- **A body id** that matches one of the Commander's own `Scan` events, or a body in Spansh's record
  of the system, is a star or planet. The answer gives its type, whether it is landable, the first
  footfall status of a landable one, gravity in g, atmosphere, surface temperature and pressure,
  volcanism, terraforming state, radius, distance from arrival, rings, signal counts, genera, the
  stations and settlements on it, and its surface materials, most first.
- **A name** that matches a station in Spansh's record of the system is a station, carrier or
  settlement. A fleet carrier, which Spansh names by its callsign, also matches a name that ends
  with the callsign. The answer gives its type, the body it is on, its distance from arrival, controlling
  faction, government, economy, largest pad and services.
- **Anything else** is said by name with no record of it. Nothing selected, or a name Elite wrote
  as a `$` placeholder, is answered as nothing targeted; a `$` name is never spoken.

For a body, each field comes from the Commander's own scans where they hold it, and from the galaxy
record otherwise. The answer gives the scanned fields after "From your own scans:" and the rest after
"From the galaxy record:". The two sources use different units: the journal writes gravity in m/s²,
pressure in pascals and radius in metres, and Spansh writes g, atmospheres and kilometres. d47
converts the journal's values:

```csharp
public static string GravityFromScan(double metresPerSecondSquared) => Gravity(metresPerSecondSquared / StandardGravity);
```

First footfall comes from the Commander's scans of this session only. The answer says "you made the
first footfall", "nobody had set foot on it when you scanned it" or "no first footfall available",
which means somebody has walked there or the system is populated, where Elite awards none. With no
scan that says, it ends "Whether anyone has set foot on it is not known."

The distance from arrival and the stations on a body come from the galaxy record only. A scanned
body is still described when galaxy lookups are off or Spansh cannot be reached.

#### `system_visits`

Whether the Commander has been to a system, how many times, and the day of the last visit.

```json
{"type":"object","properties":{"system":{"type":"string","description":"The system to check. Defaults to theirs."}},"required":[],"additionalProperties":false}
```

The answer comes from `VisitedStarsCache.dat`, which Elite writes for each Frontier account under
`%LOCALAPPDATA%\Frontier Developments\Elite Dangerous\<account>`, where `<account>` is the
journal's `FID` without the `F`. d47 reads the file for the Commander playing now, reads it again
when the game rewrites it. Nothing from the file is sent anywhere.

```csharp
public static string? PathFor(string folder, string? frontierId)
```

A system the file does not list is answered as no record of a visit, not as never visited. A
file d47 cannot read, or one whose header does not match the layout it knows, is said to be
unreadable rather than guessed at.

With no `system`, or the name of the system the Commander is in, it checks that system without asking
Spansh. Any other name has to be turned into a system address by Spansh, so without it d47 says it can
only check the system the Commander is in.

#### `find_undiscovered_system`

Name up to three systems near the Commander that are probably undiscovered. It takes no parameters.

```json
{"type":"object","properties":{},"required":[],"additionalProperties":false}
```

Saying "find an undiscovered system", "find an undiscovered system near here" or "find me an
undiscovered system" is answered without a language model. "Set a course" then plots to the first
system named.

Spansh lists only systems somebody has reported, so d47 works out the missing ones from their
numbers. A system's address holds the box of space it is in, called a boxel, and its number in that
box, which is the last number in its name. Numbers run from 0, so one that is missing below the
highest on record is probably a real system nobody has uploaded.

```csharp
public static Boxel Of(long systemAddress)
```

d47 asks Spansh for the 500 recorded systems nearest the Commander, within 100 light years, then asks
once more about every number below the highest in the nearest boxels, up to 500 numbers. What the
second answer leaves out has no record. These boxels are left out:

- mass codes other than b, c and d
- any holding a system with a name of its own, a system that needs a permit, or two sector names
- any whose sector name ends in "Sector", because hand-placed stars leave numbers unused there

Systems the Commander has visited are left out, as is the one they are in. The answer names one
system per boxel. The position of a system with no record is not known, so its distance is given as
"within" the distance to the farthest corner of its boxel:

```csharp
"One system near you has no record on Spansh, so it is probably undiscovered: "
```

Somebody who did not upload may still have been there, and the answer says so.

With no such system, the answer names up to three of the nearest recorded systems that have no
body count, are unpopulated, need no permit and are unvisited. Each one's name has to match its
address, with the same mass code and number. That leaves out records that are not real systems, and
hand-named stars. It does not call those undiscovered.
With none of those either, it says how far it looked and that it found nothing, which is the usual
answer within 500 light years of Sol. In crowded space the nearest 500 systems reach less than 100
light years.

#### `get_bgs_tick`

When the last BGS tick was. It reads the time held from the tick detector and fetches nothing.

```json
{"type":"object","properties":{},"required":[],"additionalProperties":false}
```

Asking "when was the last tick", "when was the bgs tick" or "has the bgs ticked" is answered
without a language model. The time is in-game time, which is UTC. With a time held, and then with
nothing read yet:

```csharp
"The last BGS tick was at 16:14 UTC on 15 October, 23 hours ago."
"I haven't read the tick time yet."
```

Under an hour, the answer gives minutes instead of hours.

#### `suggest_home_system`

Suggest up to three systems the Commander could make their home, each with its reason and its two
strongest careers. It takes no parameters. It reads the Commander's claimed systems, pledged Power,
squadron faction, read from the journal or stored, and career ratings, searches around their position, and ranks what it finds.
It does not set the home system; the Commander asks for that after hearing the suggestion.

```json
{"type":"object","properties":{},"required":[],"additionalProperties":false}
```

The answer names which case applied, in this order:

1. **Architect**: the Commander has deployed a beacon in a system they claimed. Those systems replace every other candidate.
2. **Squadron and power**: systems the squadron's minor faction controls and strongholds of the pledged Power, those in both first.
3. **Squadron**: systems the squadron's minor faction controls.
4. **Power**: strongholds of the pledged Power, and its capital.
5. **Interests**: populated systems within 200 light years, chosen by the careers the Commander rates highest.

When the Commander is in a squadron whose faction d47 does not know, the answer says the squadron case
was skipped so the model can ask for the faction.

```csharp
"Suggesting a home system needs galaxy search, which is not available."
```

#### `set_squadron_faction`

Store the minor faction the Commander says their squadron backs, for the squadron they are in now.
Only the Commander can set it; the model cannot. d47 also reads the squadron's faction from the
journal whenever the Commander is in one of its systems, and the phrase sets it until then. Once the
journal has shown it, that faction is the one d47 uses.

```json
{"type":"object","properties":{"faction":{"type":"string","description":"The minor faction\u0027s exact name, as the Commander said it."}},"required":["faction"],"additionalProperties":false}
```

Say "my squadron's faction is Hutton Truckers", "my squadron's minor faction is Hutton Truckers" or
"our squadron's faction is Hutton Truckers". No language model is involved. d47 asks Spansh whether
a minor faction with that name exists, and stores it only if one does. It is kept for the
Commander who is flying, under the squadron's ID, or under its name when the journal gave no ID.
Leaving the squadron or joining another one returns no faction until the journal shows it or one is named.

```csharp
"Your squadron's minor faction is Hutton Truckers."
"Elite names Hutton Truckers as your squadron's faction, so D47 uses that."
"I found no minor faction called Hutton Trukers, so I have not stored it."
"Checking a faction name needs galaxy search, which is not available."
```

#### `get_faction_report`

How a minor faction is doing, from the rows the Faction page draws. It defaults to the squadron's
faction and fetches the faction's report from Spansh, which is held for an hour. A system the
Commander has seen since Spansh's report answers from that reading.

```json
{"type":"object","properties":{"faction":{"type":"string","description":"The minor faction\u0027s exact name. Defaults to the squadron\u0027s faction."}},"required":[],"additionalProperties":false}
```

Say "how is my squadron's faction doing" or "faction report" for the squadron's faction, or
"faction report for Hutton Truckers" for another. No language model is involved. The answer gives
the government and allegiance, the systems present and controlled, the conflicts active or pending
(three named and the rest counted), the three controlled systems with the lowest influence, and how
many systems have Retreat and Expansion. A count of zero is not said. While an uncached report loads,
the Thinking cue and the thinking bed play, as on every turn.

```csharp
"Hutton Truckers: government Democracy, allegiance Federation. Present in 12 systems, controls 5. Conflicts: War in Sol against Hutton Truckers; War in Alpha against one of 3 factions; War in Beta, opponent not known yet, pending; and 2 more. Lowest influence where it controls: Delta 5%, Beta 12%, Alpha 46%. Retreat in 2 systems. Expansion in 1 system."
"D47 doesn't know your squadron's faction yet. Name one, or say 'my squadron's faction is' and its name."
```

#### `find_stolen_cargo_buyer`

Name the nearest station with a black market that the Commander's ship can land at, for selling stolen
cargo.

```json
{"type":"object","properties":{"near":{"type":"string","description":"Search out from this system. Defaults to theirs."}},"required":[],"additionalProperties":false}
```

Saying "where can I sell this stolen cargo", "where can I sell stolen cargo", "where can I sell stolen
goods" or "where do I sell stolen cargo" is answered without a language model:

> The nearest black market is Example Port in Example System, 12.4 light years away, with a large pad.
> Reported 5 hours ago. A listed black market does not prove the station takes your cargo. Stations run
> by criminal factions may also buy stolen goods on the open market.

"Set a course" then plots to that system. Fleet carriers are left out, as are reports older than 72 hours.

The pad named is the station's largest. A ship that needs a large pad is searched for with `min_pad`
Large. For any other ship, d47 takes the first of the 25 nearest stations that has a pad it fits, because
`min_pad` Medium leaves out stations with only large pads. With the ship unknown, the answer names the
nearest station and says the pad was not checked. Where the station's pad counts are not on record, it
says the landing pads are not known. When no station is found, or none of those found has a pad the ship
fits, it says so and names none.

The sentence about criminal factions comes from Frontier's release notes, and no journal has confirmed it.

#### `find_nearest_station`

Where to buy a named module or ship, nearest first. The Nomad, Rhino, Scarab and Scorpion can be
named as the module: no source reports who sells a vehicle itself, so the answer is based on who
sells a hangar that carries it, and for the Scorpion also on a Military share of the station's
economy, as `search_outfitting` describes. A rare good is answered from a table instead,
since it has one selling station and no other.
An answer with a ship carries the same note, checks the nearest five stations against EDSM's last shipyard report and one more for each station left out, up to fifteen, and names the navy rank the hull needs when the Commander does not hold it.

```json
{"type":"object","properties":{"commodity":{"type":"string","description":"A commodity traded there, by name. Up to five at one station as a list, each with optional tonnes after a colon: \u0022Painite: 40, Gold\u0022."},"include_carriers":{"type":"boolean","description":"Also fleet carriers, whose prices are player-set and can move."},"large_pad":{"type":"boolean","description":"Only stations with a large landing pad."},"limit":{"type":"integer","description":"How many to return, 1 to 100. Default 25."},"max_distance":{"type":"number","description":"How far to look, in light years. Default 500."},"max_price_age_hours":{"type":"integer","description":"How stale a quoted price or station report may be, in hours; 0 for any age. Default 72, three days."},"max_station_distance":{"type":"number","description":"Furthest from the star, in light seconds."},"min_supply":{"type":"integer","description":"Least in stock, or least demand when selling."},"module":{"type":"string","description":"A module to be sold there, by name \u2014 \u0022Frame Shift Drive\u0022 \u2014 or an SRV or ship-launched vehicle: Nomad, Rhino, Scarab or Scorpion."},"module_class":{"type":"string","description":"Module size, 0 to 8.","enum":["0","1","2","3","4","5","6","7","8"]},"module_mount":{"type":"string","description":"A weapon mount.","enum":["fixed","gimballed","turreted"]},"module_rating":{"type":"string","description":"Module rating, A to I.","enum":["A","B","C","D","E","F","G","H","I"]},"near":{"type":"string","description":"Search out from this system. Defaults to theirs."},"order":{"type":"string","description":"asc or desc, over the whole answer rather than the rows shown. Default is nearest first for distance and best price first for price: desc for a seller, asc for a buyer.","enum":["asc","desc"]},"order_by":{"type":"string","description":"Nearest first, or best price first. Default price.","enum":["distance","price"]},"selling":{"type":"boolean","description":"Sell it rather than buy it."},"ship":{"type":"string","description":"A ship to be sold there, by name \u2014 \u0022Krait Mk II\u0022."},"surface_stations":{"type":"boolean","description":"Also planetary ports and settlements. Default false."},"tag":{"type":"string","description":"Internal. Leave unset."},"tonnes":{"type":"integer","description":"How many tonnes, if they said."}},"required":[],"additionalProperties":false}
```

**A rare good is answered from its one station, not from a sweep**
([#118](https://github.com/dseelinger/d47/issues/118)). Each of the 142 rares is sold at exactly one
station, which is usually far outside any radius worth searching, so asking the index for markets
near you returns nothing useful. The station and system come from the shipped table, which
needs no web access and answers when the galaxy search cannot be reached. How much is on offer per visit
is the one thing the table cannot hold — it is set by that station's economic state and can be far
higher during a boom — so it is read as the market's own last report and given with its age. Where
there is no report, or no web access to ask for one, the station is still named and the quantity is
said to be unknown. The ship's hold is no part of the answer: what the station is offering is the
ceiling on a visit, and it is nearly always the smaller of the two. Asking where to *sell* a rare is
a different question, and the ordinary radius sweep still runs for it.

**Several commodities can be searched at one station.** `commodity` takes a comma-separated list
of up to five, each with an optional tonnage after a colon: `"Painite: 40, Platinum: 12, Gold"`. The
colon is the separator because some commodity names contain digits, such as `Hafnium 178`. An item
without a tonnage takes `tonnes`, if given, and a name listed twice is searched once with its
tonnages added. The market index is asked once per commodity, and only a station in every reply that
clears every filter for every commodity is answered. Each station is read out with the price of
every commodity there:

```text
Best for buying 40 tonnes of Painite, 12 tonnes of Platinum and Gold within 50 ly of Sol: Ohm Port (Ohm), 12 ly, Painite 51,870 cr, Platinum 37,205 cr, Gold 9,412 cr a tonne, 2,530,672 cr for the load, 410 Ls from the star — reported 2 hours ago. Searched out to 50 ly.
```

When no station has them all, the answer says how many had each one:

```text
12 stations sell Gold and 3 sell Painite; none sells both within 500 light years of Sol.
```

A rare good in a list is refused when buying, with its one station named, because a radius search
will not find that station; ask for it on its own. When selling, it is searched like any other commodity. On
the Astrometrics tab's Market page, each commodity is added from a type-ahead as a tile with its tonnes, up to
five, and a **Distance in LY** box sets how far out the search looks. The market table gives each commodity a column with its price over its stock, then the total.
Under Navigation, the Market page marks a fleet carrier row as a carrier and, under the heading, has a
How to get it note in the words of `how_to_get`: ring mining and surface mining always, and any other
method except a market sale only when no station answered. For a commodity with ring hotspots the note
has a "Find rings with ... hotspots" tile that opens the Bodies search with Ring hotspot, Near and
Distance in LY filled in and runs it. For a ring-mined commodity the note also names the ring types it
comes from, "Mined from Icy rings." or "Cracked from core asteroids in Icy rings." for a core material.
A ring-mined commodity with no hotspot tile has a "Find Metallic rings" tile instead, named for the first
of its ring types, that opens the Bodies search with Ring type, Near and Distance in LY filled in and runs
it; a hotspot commodity searches by hotspot alone.

**Commodity prices come from a second host** ([#350](https://github.com/dseelinger/d47/issues/350)).
Everything else on this page is spansh; asking where to buy or sell one named commodity goes to
[Ardent Insight](https://ardent-insight.com) instead, which applies each EDDN message as it arrives.
Measured on 2026-09-06 from Ega during a Community Goal rush, spansh's station index carried the
same stations at market figures one to two hours older and, for three of them, weeks older — so
d47's own freshness rule, working exactly as written, threw away stations INARA was showing with a
two-minute-old quote, and the nearest station d47 named was one that had already been emptied.
Nothing about the answer changed: same tool, same knobs, same page, same sentence, and the search
says nothing about which host it asked.

**If Ardent cannot be reached the search fails and says so.** There is deliberately no quiet
fall-back to spansh's figures, because an answer that might have come from either source is one you
have no way to read.

**A station the feed leaves out is not added back from your own visits**
([#350](https://github.com/dseelinger/d47/issues/350)). Your `Market.json` still beats the feed's
figure for a station the feed *did* return, whenever yours is newer — that is the station under
your feet and the one exact price d47 holds. But a station missing from a whole reply is one the
feed is saying no about, since the commodity, the supply floor, the radius and the age bound all
went into the request, and putting it back made d47 name a market that had been emptied hours
earlier. Where a reply comes back cut short it can speak for nothing it left out, so there your
visits still fill the gap — and a station that comes back that way has to clear the same floor,
radius, pad and age as everything else. The sweep behind route planning and a build's sourcing is
paged rather than complete, and still folds your visits in as it always did.

**`order` turns the ranking round.** It is `asc` or `desc` over every station the market feed sent,
not the rows shown, so `order_by: distance` with `order: desc` names the farthest of them. Left out,
distance is nearest first and price is best first: cheapest for a buyer, highest for a seller. A
farthest-first answer does not go on the clipboard or become the system "set a course" takes.
The Distance and Price headers on the Route market page ask this way.

**Four further filters**
([#296](https://github.com/dseelinger/d47/issues/296)): `max_station_distance` in light seconds
from the star, `min_supply` as a floor a station must clear (demand when selling), `surface_stations`
to let planetary ports and settlements back in — they are out unless asked for —
and `order_by`, which is `price` for the ranking this search has always had and `distance` for
nearest first. Only `min_supply` goes into the request, as the least a station must hold to be
answered for at all; the other three are applied here, off the arrival distance and station type
every result already carries. A station whose type or arrival distance the index does not know is
kept: unknown is not surface, and unknown is not far.

**Nearest first changes what is said, not only the order.** When the Commander orders by distance
the nearest station *is* the answer, so the ear gets just enough of it to go — what was searched
for, the winning station, its system, and the distance to it:

```text
Nearest for buying Palladium, Platinum Reach (HR 6012), 53.3 ly. System is on your clipboard.
```

Price, stock, pad distance from the star and quote age used to be read out here too; they are
still on the Astrometrics tab table, along with the rest of the ranking, and reading all of it out was
detail the ear paid for and could not act on ([#325](https://github.com/dseelinger/d47/issues/325)).
The price ordering still reads every station out, as it always did, and still names each one's
distance from the star wherever the index knows it, because a pad 60,000 light seconds out is the
half of "how far" the Commander feels after the jump.

**The winning system goes on the clipboard unconditionally**, the same way `plot_course` puts one
there, so a nearest-first search is also the fastest way to get a system name into the galaxy map.
Saying **"set a course"** afterwards plots to it without the Commander repeating the name, and
**"set a course and take us out"** does the same and then leaves the pad — see
[flight controls](flight-controls.html#set-a-course-and-take-us-out) for both. A nearest-first
station or system search records its first system the same way, so both phrases also work after one.
Neither phrase has anywhere to route with nothing found yet.

The saved **Community Goal search** — the INARA query with every one of these baked in — lives on
the [community goals page](community-goals.html), and runs through this tool.


**Every knob the commodity half has is an argument** ([#157](https://github.com/dseelinger/d47/issues/157)).
It used not to be. `max_distance` was clamped to 250 inside the handler, so *"expand your search
out to 500 light years"* became 250 with nothing said, and the staleness bound was not a parameter
at all, so *"expand your staleness filter"* had no road from the sentence to the search. Both read
as an assistant ignoring an instruction when it was the schema that could not say yes.

So there is **no ceiling on `max_distance`** now. What bounds the radius is what the source honours
and how far the search actually reaches — and it says how far it got in its own words, which
is the truthful version of the sentence the cap was inventing. The market index does hold a horizon
of its own, measured at about 500 light years on 2026-09-06, but d47 does not write that number
down: the number it reports is read off the reply, so ask for 2,000 light years and the answer names
the distance the markets it got back really covered rather than claiming the radius.

**And where the index cuts the reply short, the answer says the reach is unknown.** It sends at most
a thousand markets to a question, offers no second page, and — measured 2026-09-06 — does not cut by
distance: widening one already-full search from 250 to 500 light years dropped 556 markets that were
inside 250, the nearest of them 43 light years out with stock in it. So the furthest market that
arrived measures the cut rather than the search, no distance is claimed at all, and what a best-of
out of a cut list may be missing is *nearer* stock rather than further — which the answer says
outright.

`max_price_age_hours` and `include_carriers` were both decisions taken in the handler and are now
the Commander's to change:
carriers are still out by default, because their prices are player-set and the station itself may
be a hundred light years away by the time anybody arrives, but a carrier is sometimes the only
seller. The Market page marks them.

Two rules ride along with that, and they are the reason the knobs are safe to expose.

**A question that was changed is said back.** A search that swept five hundred light years and one
that swept fifty read identically otherwise, which leaves a Commander no way to hear that their
instruction landed — so a non-default radius, price age or carrier setting is echoed: *"Searched
out to 500 ly, prices up to 60 days old."* An unqualified search says nothing and reads exactly as
it did before this existed.

**A refused widening names its knob and its ceiling.** `max_price_age_hours` stops at 8,760 — a
year — and 0 means any age; asking past the ceiling says so with the parameter's own name attached
rather than narrowing the question in silence. *"That's as far as I search"* is the sentence the change exists to delete.

**And `limit` is under the same two rules** ([#178](https://github.com/dseelinger/d47/issues/178)).
It was not, and it was worse than a clamp: a value outside 1 to 20 was *reset* to 5, so asking for
fifty returned five and the answer said nothing about either number. It now stops at 100 and starts
at 1, says so when it applies — *"You asked for 50; limit stops at 100, so that is what I looked
for."* — and echoes a non-default count that was honoured, the way the radius is echoed. Both
halves of the tool obey it: the commodity search and the module-and-ship search take the same
argument and now owe the same sentence.

Module and ship names are **not** in the schema. There are 134 modules and 49 ships, besides the four vehicles, and an
`enum` that large sits in prompt position 1 where one changed byte invalidates the whole cached
prefix — several kilobytes paid for on every turn to answer a question asked once a session. So
the parameter is free text and the name is matched against the real catalogue here, before a
request is built.

The matcher handles the two ways a spoken name arrives wrong. A **fragment** — "shield
generator" for "Bi-Weave Shield Generator" — is what a Commander says. A **misspelling** —
"Frame Shift Drve" — is what the transcriber does to them. Fragments are offered first.

This matters less than the system filters did and still matters. The service *does* honour a
module name it has never heard of: it returns nothing. So a typo produces "nowhere within 100
light years sells that", which is a false statement about the galaxy rather than a wrong filter.
Catching it here turns it into "I don't know a module called that; did you mean…".

**Stock is crowd-reported**, so every result says when it was last seen. It is not what is
there, it is what somebody last reported was there — and a live search on 2026-08-14 returned a
carrier whose outfitting was last reported in October 2024 alongside two stations reported that
morning. Reading the stale one out as current is how a Commander flies a long way for an empty
shelf.

Getting a position out of a name takes one search: there is no lookup-by-name endpoint —
`api/system/name/Colonia` is a 404, and the by-id endpoint needs an id64 nobody says out loud —
so d47 names the system as a *search reference* and reads back the coordinates the service
resolved it to.

#### `find_body`

The nearest planets, moons and stars matching some criteria.

```json
{"type":"object","properties":{"atmosphere":{"type":"string","description":"Atmosphere by name \u2014 \u0022Thin Ammonia\u0022, \u0022No atmosphere\u0022."},"body_type":{"type":"string","description":"The kind of body, by name \u2014 \u0022Earth-like world\u0022, \u0022Class I gas giant\u0022."},"codex_entry":{"type":"string","description":"A species or geological feature to find, by its codex name \u2014 \u0022Bacterium Cerbrus\u0022, \u0022Water Ice Fumarole\u0022. A colour variant is searched as its species."},"gravity":{"type":"string","description":"Surface gravity in g: \u00220.5\u0022 is up to, \u00220.1-0.5\u0022 between."},"hotspot":{"type":"string","description":"A mining hotspot material in the body\u0027s rings \u2014 \u0022Painite\u0022, \u0022Void Opal\u0022."},"hotspot_count":{"type":"integer","description":"Exactly how many overlapping hotspots \u2014 not a minimum. A triple is 3."},"landable":{"type":"boolean","description":"Only bodies that can be landed on."},"limit":{"type":"integer","description":"How many to return, 1 to 100. Default 25."},"luminosity":{"type":"string","description":"A star\u0027s luminosity band.","enum":["Dwarf","Giant","Supergiant","Hypergiant","White dwarf"]},"material":{"type":"string","description":"A raw surface material the body carries \u2014 \u0022Polonium\u0022."},"max_arrival_distance":{"type":"number","description":"Light seconds from the arrival star, at most."},"max_distance":{"type":"number","description":"How far to look, in light years. Default 500, at most 101,000. A codex_entry search, or a body_type in a region, with no max_distance has no limit."},"near":{"type":"string","description":"Search out from this system. Defaults to theirs."},"order":{"type":"string","description":"asc or desc. Default is the usual direction for order_by: desc for gravity, material, asc for the rest.","enum":["asc","desc"]},"order_by":{"type":"string","description":"What to sort by. Default distance, nearest first. \u0022material\u0022 keeps the richest in the material among the 50 nearest carrying it, and needs material.","enum":["distance","name","system","from_star","gravity","material"]},"page":{"type":"integer","description":"Which page of results, from 1; each page holds limit results. Ask for page 2 and on only to continue the search just answered."},"power":{"type":"string","description":"The Powerplay power controlling the system.","enum":["A. Lavigny-Duval","Aisling Duval","Archon Delaine","Denton Patreus","Edmund Mahon","Felicia Winters","Jerome Archer","Li Yong-Rui","Nakato Kaine","Pranav Antal","Yuri Grom","Zemina Torval"]},"power_state":{"type":"string","description":"The system\u0027s Powerplay state.","enum":["Exploited","Fortified","Stronghold","Unoccupied"]},"region":{"type":"string","description":"Only bodies in this codex region, by name \u2014 \u0022Norma Arm\u0022, \u0022Inner Orion Spur\u0022."},"reserve_level":{"type":"string","description":"How rich the rings are.","enum":["Common","Depleted","Low","Major","Pristine"]},"ring_type":{"type":"string","description":"Ring composition: Icy, Rocky, Metal Rich or Metallic. Several, separated by commas, need a ring of each. None is a body with no rings."},"rings_exactly":{"type":"boolean","description":"With ring_type, only bodies whose rings are of those types and no other."},"signal":{"type":"string","description":"A signal on the body\u0027s surface: \u0022Biological\u0022, \u0022Geological\u0022, \u0022Human\u0022, \u0022Guardian\u0022 or \u0022Thargoid\u0022."},"signal_count":{"type":"integer","description":"Exactly how many of that signal \u2014 not a minimum. Omit unless they asked for a number."},"temperature":{"type":"string","description":"Surface temperature in kelvin, as a range like gravity."},"terraformable":{"type":"boolean","description":"True for terraforming candidates, which are worth far more to map, and bodies being or already terraformed. False for bodies that cannot be terraformed."},"tidally_locked":{"type":"boolean","description":"Only tidally locked bodies."},"volcanism":{"type":"string","description":"Volcanism by name \u2014 \u0022Water Geysers\u0022, \u0022Minor Rocky Magma\u0022."}},"required":[],"additionalProperties":false}
```

One index answers three questions that sound unrelated:

- **where the nearest Earth-like world is** — or neutron star, or water world, for a jump or a
  payday
- **where there is something on a surface** — biological and geological signals, and how many
- **which ring to mine** — a hotspot material, how many overlap, the ring's composition and how
  rich its reserves are

Body types are matched, not listed. There are 61 of them, so the same reasoning applies as for
module names — and the matcher takes a **unique fragment** as well as a spelling: "earth-like"
names exactly one subtype and is what a person says. "gas giant" names nine, so it is refused with
the candidates rather than answered about whichever one came first.

A body the Commander has scanned takes its fields from the scan where the scan is newer than the
galaxy record, by the same rule as Search › System, and is left out when the scan shows it does not
match: a star Spansh lists as an A-type hypergiant that the Commander's scan shows is a B-type is not
an answer to an A-type search. Each body left out lowers the count by one. A filter on something a
scan does not hold, such as material share, codex entry or Powerplay, stays as the service answered it.

A star whose galaxy record gives a class with no subclass ("A", "L", "T", "M") is shown as "type
unconfirmed", under the type on the Bodies tab and after it in the spoken answer: "A (Blue-White
super giant) Star, type unconfirmed". The record is older than the subclass Elite now writes for every
star, so its type may be wrong. The row stays in the results in the same place, and a star the
Commander has scanned takes its class from the scan and is not marked.

Two things about this search were measured and are worth knowing before changing it.

**The radius stops at 101,000 light years.** That is the galaxy's diameter, about 100,000 light
years, plus 1,000 (`GalaxyQuery.FarthestDistance`). The body search budget is 35 s, the same as the
colonisation scan. Measured on 2026-11-25 from Sol, nearest first, size 5:

| Filter | 1,000 LY | 10,000 LY | 101,000 LY |
| --- | --- | --- | --- |
| none | 3.5 s | 10.2 s | 25.5 s |
| landable | 1.7 s | 5.4 s | 11.0 s |
| Earth-like world | 0.6 s | | 0.7 s |
| A (Blue-White super giant) Star | 0.6 s | 0.6 s | 0.6 s |

Unfiltered, it took 8.7 s at 5,000 and 20.0 s at 25,000. A filtered search is fast at any radius;
only a broad one is slow, and 35 s covers every case measured. A `max_distance` above 101,000 is
searched at 101,000 and the answer ends "I searched 101,000 light years, the furthest a body search
goes."

A search with a `codex_entry` and no `max_distance` is the exception: it sends no `distance` filter
and still answers nearest first. Measured on 2026-11-17, a codex entry search with or without a
region took 0.9 to 1.5 s from Sol and from Colonia, while a region beside only a broad filter
(landable, Inner Orion Spur, from Colonia) took 5.5 s. A `max_distance` on a codex entry search is
bounded as above. A `body_type` with a `region` and no `max_distance` is searched the same way, so
a star or planet kind's Search tile finds the nearest in that region from anywhere; a region beside
only a broad filter keeps the 500 light-year default.

**The signal filter has a third wire shape**, different from both the system filters and the
station module group. It is `{"name":{"value":["Biological"]},"count":2}` — a choice member beside
a **bare number**. The obvious spelling, `{"Biological":{"min":"1","max":"40"}}`, is accepted and
ignored: probed before 2026-09-08 within 20 light years of Sol, it returned the unfiltered 1,315 bodies, exactly as a
misspelled key did.

**A signal count is exact, not a minimum.** In the same probe, asking for 1 returned 41 bodies, 2 returned 14, 3
returned none and 4 returned 2 — not a decreasing series, and every result carried precisely the
number asked for. So the schema says "exactly how many" rather than "at least", because a "three
or more" that silently meant "exactly three" would be a wrong answer that reads like a right one.

**Gravity, temperature and arrival distance take the comparison shape.** Like `population`,
each is ignored in the `{"min","max"}` shape and honoured as
`{"value":["min","max"],"comparison":"<=>"}`. Within 20 light years of Sol, against a control of
1,315 bodies, probed on 2026-10-03:

| Filter | Comparison shape | Min/max shape |
| --- | --- | --- |
| `gravity` 0–0.1 g | 362 | 1,147, not a filter |
| `surface_temperature` 0–100 K | 797 | 1,315, ignored |
| `distance_to_arrival` 0–10 Ls | 116 | 1,315, ignored |

`max_arrival_distance` is sent as `distance_to_arrival` from 0. `gravity` and `temperature` take
the same range syntax as the system filters: `0.5` is up to, `0.1-0.5` between.

`volcanism` and `atmosphere` are matched against the 22 and 78 values the service's
`field_values` endpoints list, and sent in its spelling: "water geysers" is sent as
`Water Geysers`. A value that matches none is refused with the nearest names. `tidally_locked`
sends `"true"` or nothing, as `landable` does.

**A material can be asked for, and ordered by share, but only among the nearest.** `material`
is the same `materials` group `find_material` sends. The service carries each body's share of
each material, but it ignores a share bound — probed on or before 2026-10-06, Polonium with a bound of 90–100 returned the same 56
bodies as Polonium alone — and sorting by `materials` is an HTTP 400. So `order_by: material`
asks for the 50 nearest bodies carrying the material and keeps the `limit` with the highest share.
The richest is the richest among those 50, and the answer says so. It sorts highest first only;
`order: asc` is refused. It is one answer, so it has no page 2.

`codex_entry` finds the nearest bodies where the service records that species or geological feature, sent as `landmark_subtype`. The service records the species, not its colour variant, so "Frutexa Flammasis - Red" is searched as `Frutexa Flammasis`, and the answer says the species that was searched. A name the service has no record of matches nothing.

`ring_type` takes one ring type, several separated by commas, or `None`. One type is sent as
`{"rings":{"type":"Icy"}}`; several as a list, `{"rings":[{"type":"Icy"},{"type":"Rocky"}]}`, which
requires a ring of each type (checked on 2026-11-19: Icy and Rocky returned Barnard's Star 6, which
has both). The service has no filter for "no rings" or for "only these types", so `None` sends no
ring filter, and `rings_exactly` with a ring type keeps only the bodies whose rings, read from each
result's `rings[].type`, are of exactly those types. Either cut asks for the 100 nearest and keeps
`limit` of them, so the answer has no page 2 and its count is the bodies kept.

`terraformable` true sends `terraforming_state` Terraformable, Terraforming and Terraformed, the
bodies a terraformable kind covers; false sends Not terraformable. `luminosity` takes a band and
sends `luminosity_class` with the band's classes: dwarf IV, IVa, IVab, IVb, V, Va, Vab, Vb, Vz and
VI; giant III, IIIa, IIIab and IIIb; supergiant I, Ia, Iab, Ib, II, IIa, IIab and IIb; hypergiant
O and Ia0; white dwarf VII. A filter named `luminosity` is ignored by the service.

A star or planet kind's Search tile on the Codex pages sends the kind's own fields as these
arguments: `body_type`, `luminosity` for a banded star, `terraformable`, `atmosphere`, and
`ring_type` with `rings_exactly` for a gas giant, beside the region. A Canonn entry sends
`codex_entry`. A kind group, and the Canonn entries the service has no `landmark_subtype` value for
(Green Gas Giant with Water Life and Green Class V Gas Giant), have no tile. The Bodies form keeps a
ring set or `terraformable` false, which it has no field for, until a field is changed.

`region` restricts the search to one of the 42 codex regions, named as `Regions.tsv` spells them
and matched without regard to case or a leading "The". It is sent as `system_region`; the key
`region` is accepted by the service and ignored. A region alone is not a filter, so it needs another
one beside it. Nothing found in a region reads "Nothing in Norma Arm matches that, with Bacterium
Cerbrus recorded."

The answer names each body's value for whatever was asked — the volcanism, the atmosphere, the
gravity, the temperature, tidally locked, and the material's share. Every answer is kept as the
last bodies search, as for `search_systems`; a search that fails keeps nothing.

Hotspots carry the date they were reported, for the same reason outfitting stock does. They are
crowd-sourced, and only the rings holding what you asked for are listed — a metal-rich ring with
no Painite in it is not part of the answer to "where is Painite", and naming it invites a trip to
the wrong one of two rings around the same planet.

#### `how_to_get`

How anything is acquired — a ship, module, suit, hand weapon, modification, material, ship-locker
item or commodity — asked as one question rather than three.

```json
{"type":"object","properties":{"item":{"type":"string","description":"The thing to get, by name."},"near":{"type":"string","description":"Search out from this system. Defaults to theirs."}},"required":["item"],"additionalProperties":false}
```

Before this, the model chose among `find_nearest_station`, `find_material` and
`find_micro_resource` on its own, and a name that landed on the wrong one was redirected rather
than answered. `how_to_get` asks `AcquisitionGuide` instead, which already resolves a name against
every one of those catalogues, and answers in order: what the thing is, how it is acquired in
words, what has to be reached or held first, and any further detail the table carries. For a
ring-mined commodity the method names the ring types, best first ("mined from Icy rings", "mined from
Metallic or Metal Rich rings", "cracked from core asteroids in Icy rings").

For a Powerplay module, a sentence follows the pledge: the rank the Power unlocks it at, said against
the Commander's own rank and merits. A pledged Commander below the rank hears the shortfall, for
example "Li Yong-Rui unlocks it at rank 34; you are rank 8, 201,708 merits short."; the merits
clause waits until the journal has reported them. At or past the rank it says so, and with a pledge
but no rank reported yet it names the unlock rank alone. With no pledge it says "Every Power unlocks
it; Li Yong-Rui soonest, at rank 34." A pledge to a Power the rank table does not list adds nothing.

At most one search follows, the first of these that applies: a shipyard or outfitting search for a
ship or module, with no distance limit, which names the nearest station at any distance and, when
spansh reports 20 stations or fewer in the whole galaxy, adds "Only N stations are reported to sell
it." (or "No station is reported to sell it." for none); a commodity market search for anything bought or sold by the tonne; a body search
for something with a ring hotspot, with the material as the hotspot filter; a station search for the
nearest material trader of the right kind. A rare good is answered from its one station in the
table and searches nothing, and surface mining is said in words and searches nothing, since neither
question the galaxy search answers is the one being asked. Every search is cut to the nearest one
result — this tool asks where to go first, not for a ranked list.

With no web access, or a search that fails, the method is still the answer; only the "nearest"
half is missing. A name nothing here recognises gets the nearest names instead of a guess.

#### `find_mission_stations`

The five stations likeliest to have one mission type on their boards, near a system.

```json
{"type":"object","properties":{"max_distance":{"type":"number","description":"How far to look, in light years. Default 500, at most 500."},"mission_type":{"type":"string","description":"One mission type as spoken, such as disable or courier, or its internal name such as Mission_Disable."},"near":{"type":"string","description":"Search out from this system. Defaults to theirs."}},"required":["mission_type"],"additionalProperties":false}
```

No source publishes what a mission board holds, so this ranks stations by likelihood. The mission
type is resolved as `get_mission_types` resolves it, by family, spoken words or one exact internal
name, and the search uses the faction states its names were recorded under. A type with no states
uses its governments instead, and a type with neither searches with no faction filter. The filter
goes on `minor_faction_presences`, which matches every faction present in a system rather than only
the controlling one, because every faction present puts missions on the board:

```text
"minor_faction_presences":[{"state":{"value":["Civil Unrest","Civil War","Expansion","Lockdown","Retreat","War"]}}]
```

The search returns the 30 nearest matching systems, each with its factions and stations, and the
ranking happens here. A station without `Missions` in its services is dropped, which drops every
fleet carrier. For an on-foot type, a station without `Social Space` is dropped as well, unless it
is a settlement. Each remaining station scores one for each faction present in a matching state,
one for each under a matching government, and one when the system's primary economy matches. The
answer names the five highest scores, nearest first among equals, each with its system, distance
and how many factions there are in a matching state. When more systems matched than were returned,
it says how many it ranked over.

When some of the type's names need a navy rank the Commander does not hold, the answer says so
before the stations. A type whose every name comes from engineer bases searches nothing and names the three engineer bases nearest the
Commander instead. Every answer says "likeliest".

### Notes for anyone reading the code

There is no published API for this service; the endpoints are reverse-engineered by every third
party that uses them, and the shapes d47 relies on were established against the live service on
2026-08-14. Two that matter:

- a choice filter is `{"value":["Federation"]}` — the bare string is a 400
- a range filter is `{"min":"0","max":"20"}`, with the bounds as **strings**

`search_reference` in a response is a GUID identifying the search, not the system searched from.
The system's name is `reference.name`. Reading the wrong one tells the Commander their distances
were measured from `4FF6E786-9829-11F1-A270-E7F8D53241C7`.
