---
title: Exobiology
group: Knowledge
nav_order: 118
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
<p class="intro">Two steps to knowing what a plant is worth before you land.</p>
<section>
<h2><span class="num">1</span> Scan a body, then ask what is on it.</h2>
<p class="say">Scan a body, then say "what biology is on this body".</p>
<p class="expect">Before mapping you hear the possible genera and a best case; after mapping, a low to high range.</p>
<svg viewBox="0 0 880 176" role="img" aria-label="The ask row with a question typed into it">
 <rect x="20" y="24" width="840" height="52" fill="var(--surface)" stroke="var(--accent)" stroke-width="2"/>
 <text x="44" y="57" font-size="17" fill="var(--text)">what biology is on this body</text>
 <text x="836" y="57" text-anchor="end" font-size="15" fill="var(--text-muted)">Ask</text>
 <text x="20" y="118" font-size="16" fill="var(--text-muted)">Before mapping, it names the possible genera and a best case.</text>
 <text x="20" y="152" font-size="16" fill="var(--text-muted)">After mapping, it narrows to a low–high range over the named genera.</text>
</svg>
</section>
<section>
<h2><span class="num">2</span> Read which half the answer came from.</h2>
<p class="say">Listen for which half of the answer came from where.</p>
<p class="expect">Species values come from the shipped tables. What other Commanders logged on the body comes from Canonn and needs the network.</p>
<svg viewBox="0 0 880 308" role="img" aria-label="Bacterium Aurasus">
 <rect x="20" y="16" width="840" height="268" fill="var(--surface-alt)" stroke="var(--border)" stroke-width="2"/>
 <text x="44" y="52" font-size="17" font-weight="700" fill="var(--text)">Bacterium Aurasus</text>
 <rect x="44" y="70" width="792" height="42" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="68" y="98" font-size="16" fill="var(--text)">Value</text>
 <text x="812" y="98" text-anchor="end" font-size="16" fill="var(--text)">1,000,000 cr</text>
 <rect x="44" y="126" width="792" height="42" fill="var(--surface)" stroke="var(--border)" stroke-width="1.5"/>
 <text x="68" y="154" font-size="16" fill="var(--text)">Where it grows</text>
 <text x="812" y="154" text-anchor="end" font-size="16" fill="var(--text-muted)">from the shipped tables</text>
 <rect x="44" y="182" width="792" height="42" fill="var(--surface)" stroke="var(--border)" stroke-width="1.5"/>
 <text x="68" y="210" font-size="16" fill="var(--text)">Earlier finds on this body</text>
 <text x="812" y="210" text-anchor="end" font-size="16" fill="var(--text-muted)">needs the setting and the network</text>
 <text x="44" y="278" font-size="15" fill="var(--text-muted)">The two halves come from two places, and the answer says which.</text>
</svg>
</section>
<section>
<h2><span class="num">!</span> The one that stops people.</h2>
<p class="say">Treat the figure as the base sale, and remember a first footfall multiplies it.</p>
<p class="expect">The values are base values. A first footfall pays five times as much, and the footfall callout says when a body has one.</p>
<svg viewBox="0 0 880 152" role="img" aria-label="First-footfall bonuses are not in the shipped figure.">
 <rect x="20" y="20" width="840" height="112" fill="var(--surface)" stroke="var(--danger)" stroke-width="2.5"/>
 <text x="440" y="62" text-anchor="middle" font-size="19" font-weight="800" fill="var(--danger)">First-footfall bonuses are not in the shipped figure.</text>
 <text x="440" y="100" text-anchor="middle" font-size="16" fill="var(--text)">The number is the base sale. Being first multiplies it.</text>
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
<p class="intro">Two sources answer two questions, and only the scan may speak of a species.</p>
<section>
<h2><span class="num">1</span> The scan and the index are kept apart.</h2>
<svg viewBox="0 0 880 252" role="img" aria-label="The scan half names genera and can only give a range; the route half names species and can quote figures">
 <rect x="20" y="40" width="400" height="124" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="220" y="78" text-anchor="middle" font-size="17" font-weight="800" fill="var(--text)">AFTER THE SCAN</text>
 <text x="220" y="108" text-anchor="middle" font-size="15" fill="var(--text-muted)">the game’s own answer</text>
 <text x="220" y="130" text-anchor="middle" font-size="15" fill="var(--text-muted)">names the genus</text>
 <text x="220" y="152" text-anchor="middle" font-size="14" font-weight="700" fill="var(--danger)">so it gives a range, not a price</text>
 <rect x="460" y="40" width="400" height="124" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="660" y="78" text-anchor="middle" font-size="17" font-weight="800" fill="var(--text)">BEFORE YOU GO</text>
 <text x="660" y="108" text-anchor="middle" font-size="15" fill="var(--text-muted)">an index of what others found</text>
 <text x="660" y="130" text-anchor="middle" font-size="15" fill="var(--text-muted)">names the species</text>
 <text x="660" y="152" text-anchor="middle" font-size="14" font-weight="700" fill="var(--accent)">so it may</text>
 <text x="440" y="210" text-anchor="middle" font-size="17" font-weight="700" fill="var(--accent)">The species is what sets the price.</text>
 <text x="440" y="240" text-anchor="middle" font-size="15" fill="var(--text-muted)">Mixing the halves would hide which figures rest on a survey and which rest on nothing.</text>
</svg>
</section>
<section>
<h2><span class="num">2</span> The scan names the genus and stops there.</h2>
<svg viewBox="0 0 880 240" role="img" aria-label="A surface scan reports a genus such as Brain Trees, never the species that would set its value">
 <rect x="20" y="36" width="840" height="94" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="46" y="74" text-anchor="start" font-size="16" fill="var(--text)">1 biological signal: Brain Trees.</text>
 <text x="46" y="108" text-anchor="start" font-size="15" fill="var(--text-muted)">Also down there: 3 Geological.</text>
 <text x="440" y="170" text-anchor="middle" font-size="16" fill="var(--text)">The signal names a genus, and never a species.</text>
 <text x="440" y="200" text-anchor="middle" font-size="16" fill="var(--text)">Bacterium Alcyoneum and Bacterium Acies are very different money.</text>
 <text x="440" y="230" text-anchor="middle" font-size="17" font-weight="700" fill="var(--accent)">So this half lists what is there and quotes no single price.</text>
</svg>
<p class="body">A scan that found nothing is an answer: <em>no biological signals, nothing here to sample</em>. D47 words that differently from “I have not looked”.</p>
</section>
<section>
<h2><span class="num">3</span> It says how far you still have to walk.</h2>
<svg viewBox="0 0 880 252" role="img" aria-label="Sampling progress reports the genus' colony distance and how many metres are still to go">
 <rect x="20" y="36" width="840" height="110" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="46" y="72" text-anchor="start" font-size="16" fill="var(--text)">Stratum Paleas — 2 of 3, 1 to go.  341 metres from your last specimen.</text>
 <text x="46" y="102" text-anchor="start" font-size="15" fill="var(--text)">Stratum needs 500 metres between samples. 159 m to go.</text>
 <text x="440" y="192" text-anchor="middle" font-size="17" font-weight="700" fill="var(--accent)">The distance is a community figure, per genus.</text>
 <text x="440" y="222" text-anchor="middle" font-size="16" fill="var(--text)">Frontier publishes no table; the Codex entry is the authority.</text>
</svg>
<p class="body">For a genus with a listed colony distance, it says how many metres are left, or that you are far enough. For any other genus it says how far you have moved and the closest gap the game has accepted: an upper bound, not the requirement.</p>
</section>
<section>
<h2><span class="num">4</span> A plotted route cannot include a first footfall.</h2>
<svg viewBox="0 0 880 226" role="img" aria-label="An index only holds visited systems while a first footfall only happens where nobody has been">
 <rect x="20" y="40" width="400" height="110" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="220" y="78" text-anchor="middle" font-size="17" font-weight="800" fill="var(--text)">A PLOTTED ROUTE</text>
 <text x="220" y="110" text-anchor="middle" font-size="15" fill="var(--text-muted)">only holds what somebody</text>
 <text x="220" y="134" text-anchor="middle" font-size="15" fill="var(--text-muted)">has already visited</text>
 <line x1="432" y1="86" x2="448" y2="104" stroke="var(--danger)" stroke-width="3" stroke-linecap="butt"/>
 <line x1="448" y1="86" x2="432" y2="104" stroke="var(--danger)" stroke-width="3" stroke-linecap="butt"/>
 <rect x="460" y="40" width="400" height="110" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="660" y="78" text-anchor="middle" font-size="17" font-weight="800" fill="var(--text)">A FIRST FOOTFALL</text>
 <text x="660" y="110" text-anchor="middle" font-size="15" fill="var(--text-muted)">only happens where</text>
 <text x="660" y="134" text-anchor="middle" font-size="15" fill="var(--text-muted)">nobody has been</text>
 <text x="440" y="196" text-anchor="middle" font-size="17" font-weight="700" fill="var(--accent)">So every plot says so in its own last line.</text>
</svg>
<p class="body">A route holds only systems someone has already surveyed, so the plan says so: “Every stop has already been surveyed by somebody, so none of it is a first footfall.” For undiscovered systems, say “find an undiscovered system” instead.</p>
</section>
</div></div>
</details>

<div class="d47-eli5"><div class="d47-frame">
<div class="next">
<div class="next-title">Where to go next</div>
<div class="cards">
<a class="card" href="system-names.html"><span class="ct">System names →</span><span class="cd">The half of exploring an index cannot help with, read off the name alone.</span></a>
<a class="card" href="routes.html"><span class="ct">Routes →</span><span class="cd">The other plots that ride the same job-and-poll protocol.</span></a>
<a class="card" href="journal.html"><span class="ct">Journal →</span><span class="cd">Where the scan and the sampling run are read from.</span></a>
</div>
</div>
</div></div>

## The details

Plot a circuit through known biology, and read back what your own surface scan found on the body you
are at.

> "plot me an exobiology route"
> "what biology is on this body"
> "is this body worth landing on"
> "what did the scan find here"
> "how much exobiology data am I carrying"
> "reset unsold exobiology"
> "what's left to sample"

Two halves, from two different sources, answering two different questions. Keeping them apart is the
whole design — because one of them can quote a figure for a species and the other can only give a range.

### After the scan: what the game already told you

Once you have mapped a body with the detailed surface scanner, Elite writes `SAASignalsFound` and it
says what is down there outright: the game's own answer, which outranks anything D47 could work out
from the body's `Scan`.

```text
HR 3230 3 a a, surface-scanned 2026-08-16 10:00 game time.
  1 biological signal: Brain Trees.
  Also down there: 3 Geological.

Elite names the genus and not the species. The candidates are a prediction from the body's
conditions, and the sample decides.
```

**The game's own answer stops at the genus.** The signal event names a *genus* —
`Bacterium`, `Stratum`, `Brain Trees` — and never a species. *Bacterium Alcyoneum* and *Bacterium Acies*
are very different money, and the game does not say which you are looking at until you take the
sample. For a mapped body whose `Scan` D47 holds, it lists under each genus the species the body's
conditions admit, most valuable first, each with its value. Those are a prediction and the sample
decides; D47 does not rank them by likelihood.

D47 does estimate a range, from the body's own scan. `ExobiologyCatalogue.Possible` keeps the species
whose surveyed conditions — planet class, atmosphere, volcanism, gravity, temperature, pressure and,
where known, the galactic region — contain the body's, and `BiologyPotential` turns them into a value
range. Before a surface scan it sums the most valuable species in the highest-valued genera, as many
genera as the FSS counted signals. After one it takes the named genera alone, and the range runs from
the cheapest species of each to the dearest. The
[high-value biology callout](callouts.md#biology) says it on the body's `Scan` when the best case
reaches its threshold, as "up to 18.2 million" before a surface scan and as "X to Y" after one:

```text
3 b could hold up to 18.2 million in biology: Stratum, Bacterium.
```

When a DSS names the genera on a landable body whose best case reaches the threshold, the callout says
the candidate species once per body, before you land. Per genus: one candidate is named; two are named
with the genus said once where both start with it; three give the genus and "one of three"; none give
the genus alone. At most three genera are said, by value, then a count of the rest. The `Scan` that
follows says nothing for that body.

```text
B 3 a could hold 2.1 to 21 million in biology: Tussock Pennatis, Stratum Paleas or Excutitus, and Bacterium, one of three.
```

That is what the body's conditions allow, not a price: the species actually there may be the
cheapest of its genus. `ExobiologyCatalogue.Possible` widens each gravity, temperature and pressure
band by 2% of its width on both sides, because a surveyed range is a sample of the bodies that carry
the species and not its edge.

A scan that found nothing is a real answer and the one that saves you a landing:

```text
Fixture 1, surface-scanned 2026-08-16 10:00 game time.
  No biological signals. Nothing here to sample.
```

That is different from "I have not looked", and the two are worded differently on purpose.

### Before you go: a circuit through known biology

```text
1 system from Sol, 3 jumps, 6,904,100 credits of biology in all:

Opet — 3 jumps, 1 body, 6,904,100 cr.
  Opet 7 b (Rocky body, 2,536 ls out) — 6,904,100 cr
    Frutexa Flabellum — 1,808,900 cr
    Tussock Cultro — 1,766,600 cr
    Fungoida Setisis — 1,670,100 cr
    Bacterium Alcyoneum — 1,658,500 cr

Every system here has already been surveyed by somebody, so none of it is a first footfall —
that pays five times as much and only happens where nobody has been.
```

**Here the species *are* named, and that is why this half may quote figures.** The plotter is reading
an index of bodies people have already scanned and uploaded, and that index knows down to the
species. Values come from the response, never computed — a Commander's own sale history cannot price
a species, because a sale row's total covers an unstated number of specimens.

### On the surface: how many, and how far

Once you take the first specimen, Directive 47 tracks the run and speaks each one as it lands. The first specimen says what the run will be worth:

```text
Stratum Paleas, 1 of 3. 2 to go, 500 metres from here. Worth 1.4 million once analysed. No first footfall bonus.
Stratum Paleas, 2 of 3. 556 metres from the last one. 1 to go, 500 metres from here.
Stratum Paleas analysed. That run is complete. Worth 1.4 million. No first footfall bonus. 21.4 million unsold. One species left on this body.
```

Ask at any point and it will answer from where you are standing right now, which is the question you
actually have while driving away from the last specimen:

```text
Stratum Paleas — 2 of 3, 1 to go.
  341 metres from your last specimen.
  Stratum needs 500 metres between samples. 159 m to go.

Finished here: Bacterium Cerbrus.
```

**The colony distance is a community figure.** Frontier publishes no table of it; the species' own
Codex entry in the game is the authority. `Exobiology.tsv` holds one value per genus in its
`colony_distance` column, taken from community tools and wiki pages, which the file's header
lists. A genus with no value is answered without a distance.

**It says when you are far enough, and when a set is lost.** With a colony distance and a surface
position, Directive 47 keeps the position of every specimen in the set and, after each of the first two
specimens, says as you cross the distance from all of them, "Far enough for the next Stratum Paleas sample." If you
then come back inside it on the ground, it says "Too close again for Stratum Paleas." Logging a different
species while a set holds one or two specimens loses that set, and it says so as the scan lands:
"That abandoned your 2 Stratum Paleas samples." When you leave a body, or jump away from it, while a set
taken there holds one or two specimens, it says "Leaving Smojue EB-O d6-37 AB 1 b with Stratum Paleas
at 2 of 3." Leaving keeps the set; the next species logged elsewhere loses it. Approaching a body with biological signals that
nobody has walked, it says "Nobody has set foot on Smojue EB-O d6-37 AB 1 b. First footfall bonus is
there." Each has its own switch:
[Far enough to sample](callouts.md#sampling-range),
[Abandoned samples](callouts.md#sampling-abandoned),
[Unfinished samples](callouts.md#sampling-unfinished) and
[First footfall on approach](callouts.md#footfall-approach).

**Where there is no value, it learns.** A specimen the game accepted is proof that the distance you
travelled was sufficient, so the smallest accepted gap is an upper bound on the requirement —
measured from your own play, carried with its sample size, and never presented as the figure itself.

Three things this rests on:

- **`ScanOrganic` carries no position at all** — it has no latitude or longitude. Directive 47
  stamps one from `Status.json` as the event lands, so the distance is only as good as how closely
  those two writes track each other. A specimen taken with no position still counts; it simply
  carries no distance, because reporting zero would read as "you have not moved".
- **A run is `Log`, `Sample`, `Sample`, `Analyse`**. That is three specimens and
  a fourth event that banks them, so `Analyse` completes rather than counting as a fourth.
- **The body radius comes from `Status.json`**, not from a `Scan`, so the distance can be worked out
  on a body you have not scanned.
  Distances are great-circle, so the same angle is a shorter drive on a small moon than on a large
  planet.

### What you are carrying and have not sold

Every analysis adds to a running total of organic data not yet sold, and the analysis callout says
what that one is worth and what the total now is. The value is the species' figure from the shipped
table, five times over where the body's scan said nobody had walked there. Where the scan said
somebody had, it is the figure alone; where no scan of the body said either way, it is the figure
alone and the callout says the bonus is not known. When an AutoScan and a Detailed scan of the same
body disagree, the one that says the body has been walked on is taken, because a footfall is not
undone.

```text
Cactoida Cortexum analysed. That run is complete. Worth 18.3 million with the first footfall bonus. 138.2 million unsold. Five species left on this body.
```

Where Elite has counted the body's biological signals, the line ends with how many species are left to analyse there. The count of what is done is every species you have analysed on that body, sold or not, from any session, each counted once. When the analysis completes the last one, the unsold total is replaced by the body's total:

```text
Osseus Spiralis analysed. That run is complete. Worth 2.4 million. No first footfall bonus. Every species on this body is done: 6 species, 58.1 million in total.
```

The body total prices each analysis the way the analysis line does, and says how many it leaves out for want of a value. Nothing is said about species left or the body total while the body's signal count is unknown or lower than the species analysed.

The total goes down when you sell at Vista Genomics: `SellOrganicData` removes every held analysis
of each species it lists. It goes to zero when you die, since unsold data is lost, and when you say
"reset unsold exobiology". It is rebuilt from your journals at every start — each analysis after the
latest death, reset, or sale that covered it — so it is right after a restart and on the first run.
A species the table has no value for is named and left out of the total, and the total says how many
it leaves out.

### The trade-off nobody should discover after the flight

**A plotted route structurally cannot contain a first footfall.** An index only holds what has been
visited and uploaded; the 5× first-footfall bonus only happens where nobody has been. Those two facts
cannot both be satisfied, so every plot says so in its own last line rather than leaving you to work
it out somewhere expensive.

If undiscovered systems are what you are after, say "find an undiscovered system" instead:
[`find_undiscovered_system`](galaxy.md#find_undiscovered_system) names systems near you that nobody has
put on record.

A plotted route is kept as the last exobiology plan, the way a Road to Riches loop is. The
**Exobiology** card on the Astrometrics tab's Plan page plots one and shows it again with **Show most
recent**; arriving at a stop marks it reached; "plot next exobiology stop" puts the next system in
the galaxy map through `plot_next_stop` on [route planning](routes.md).

### Wire notes

The plotter is spansh's `api/exobiology/route`, submitted as a job and polled — the same protocol as
the neutron, Road to Riches and trade plots. Two traps here that the others do not have, both
established against the live service rather than guessed:

- **`from` is required, works, and comes home as `source`.** The endpoint echoes back the parameters
  it understood, and re-emits `from` under a different name. A caller checking its own parameters
  against that echo would conclude the origin was ignored and "fix" it into something that really is
  ignored.
- **`use_mapping_value` is silently dropped**, even though the Road to Riches plotter honours it. A
  dropped parameter is not an error — the plot just runs with the default.

The origin comes back as a stop with **no bodies**, and a loop adds the return leg the same way.
Dropping bodyless stops is what keeps "three systems worth landing on" from reading as five.

### Tools

#### `get_body_biology`

What your own surface scan found. For a mapped body it also lists the species of each genus with
each one's value: the species other Commanders reported on the body come first, then a genus none
reported keeps the species its conditions admit, a prediction the sample decides. A body only other
Commanders reported is answered from that report.

```json
{"type":"object","properties":{"body":{"type":"string","description":"The body name, or its short form such as \u00227 b\u0022. Leave out for the targeted body, or else the most recently scanned body that has biology on it."}},"required":[],"additionalProperties":false}
```

#### `get_earlier_finds`

What other Commanders have logged on a body, from other Commanders' logged finds: each variant and how many finds there are
of it, most first, from Canonn.

```json
{"type":"object","properties":{"body":{"type":"string","description":"The body name, or its short form such as \u00227 b\u0022. Leave out for the body the Commander is at, else the targeted body, or else the most recently scanned body that has biology on it."}},"required":[],"additionalProperties":false}
```

#### `get_biology_left_in_system`

What is left to sample in the system you are in: up to three genera that surface scans or Spansh's report
named and no completed set covers, open sets first with their count such as "Bacterium Tela, 2 of 3", then
genera Spansh reports a value for, highest first, each with its value such as "Stratum Cucumisis on 7 e,
16.2 million", then a count of the rest. Bodies with biological signals, no surface scan and no report are
said as not mapped. With no scan of the system on record and no report from Spansh it says so rather than
saying nothing is left. "What's left to sample" and "what is left to sample" reach it without the model.

```json
{"type":"object","properties":{},"required":[],"additionalProperties":false}
```

#### `get_sampling_progress`

How many specimens you have taken on this body, how far you have moved since the last one, and what
is already finished here. For a genus with a known colony distance, also says how far is still to go,
measured from every specimen of the set. While a set is open on the body you are on, "how much further" and
"how much farther" reach it without the model and answer in one short line per genus.

```json
{"type":"object","properties":{},"required":[],"additionalProperties":false}
```

#### `get_unsold_exobiology`

The organic data you have analysed and not sold: the total, how many analyses, how many carry the
first footfall bonus, and any left out because it has no value.

```json
{"type":"object","properties":{},"required":[],"additionalProperties":false}
```

#### `clear_unsold_exobiology`

Sets the total to zero from now. Protected: the keyword phrase, the panel and a hotkey reach it, and
the model is refused.

```json
{"type":"object","properties":{},"required":[],"additionalProperties":false}
```

#### `plot_exobiology_route`

A circuit through surveyed biology, with species and values. It avoids Thargoid systems.

```json
{"type":"object","properties":{"from":{"type":"string","description":"System to start from. Leave out to start where the Commander is."},"jump_range":{"type":"number","description":"Jump range in light years. Defaults to the ship\u0027s own range."},"loop":{"type":"boolean","description":"Whether the circuit returns to the start. Defaults to true."},"max_distance_to_arrival":{"type":"number","description":"How far in-system a body may sit, in light seconds. Defaults to 10,000."},"max_results":{"type":"integer","description":"How many systems to visit. Defaults to 10."},"min_value":{"type":"integer","description":"The least a species must be worth to be listed, in credits; a body is a stop when any of its species clears it. Defaults to no minimum."},"radius":{"type":"number","description":"How far from the origin to look, in light years. Defaults to 200."}},"required":[],"additionalProperties":false}
```
