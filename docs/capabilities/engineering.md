---
title: Engineering
group: Knowledge
nav_order: 109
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
<p class="intro">Three steps to knowing what a blueprint really costs you.</p>
<section>
<h2><span class="num">1</span> Ask about a blueprint by name.</h2>
<p class="say">Say "what does a grade 5 dirty drive cost".</p>
<p class="expect">D47 gives the top grade's effects and the materials per application for each grade, with no network.</p>
<svg viewBox="0 0 880 176" role="img" aria-label="The ask row with a question typed into it">
 <rect x="20" y="24" width="840" height="52" fill="var(--surface)" stroke="var(--accent)" stroke-width="2"/>
 <text x="44" y="57" font-size="17" fill="var(--text)">what does a grade 5 dirty drive cost</text>
 <text x="836" y="57" text-anchor="end" font-size="15" fill="var(--text-muted)">Ask</text>
 <text x="20" y="118" font-size="16" fill="var(--text-muted)">No setup. The tables ship with D47 and need no network.</text>
 <text x="20" y="152" font-size="16" fill="var(--text-muted)">It answers with the materials per roll, not just per grade.</text>
</svg>
</section>
<section>
<h2><span class="num">2</span> Ask how the engineering you already have turned out.</h2>
<p class="say">Say "how good is my roll".</p>
<p class="expect">D47 sums up the engineering on the ship you are flying, naming at most three modules aloud.</p>
<svg viewBox="0 0 880 176" role="img" aria-label="The ask row with a question typed into it">
 <rect x="20" y="24" width="840" height="52" fill="var(--surface)" stroke="var(--accent)" stroke-width="2"/>
 <text x="44" y="57" font-size="17" fill="var(--text)">how good is my roll</text>
 <text x="836" y="57" text-anchor="end" font-size="15" fill="var(--text-muted)">Ask</text>
 <text x="20" y="118" font-size="16" fill="var(--text-muted)">It reads the modules fitted to the ship you are flying.</text>
 <text x="20" y="152" font-size="16" fill="var(--text-muted)">More than three engineered modules are counted aloud, and listed in full on screen.</text>
</svg>
</section>
<section>
<h2><span class="num">!</span> The one that stops people.</h2>
<p class="say">Remember that a grade takes several rolls, and read the cost per roll.</p>
<p class="expect">The materials are per application. How many rolls a grade takes is said when D47 knows your rank with an engineer who offers it.</p>
<svg viewBox="0 0 880 152" role="img" aria-label="Rolls are not grades.">
 <rect x="20" y="20" width="840" height="112" fill="var(--surface)" stroke="var(--danger)" stroke-width="2.5"/>
 <text x="440" y="62" text-anchor="middle" font-size="19" font-weight="800" fill="var(--danger)">Rolls are not grades.</text>
 <text x="440" y="100" text-anchor="middle" font-size="16" fill="var(--text)">A grade takes several rolls, and the cost quoted per roll is the one that surprises people.</text>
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
<p class="intro">What a blueprint costs, what it costs you, and how your own craft actually went.</p>
<section>
<h2><span class="num">1</span> Two halves, and only one of them is about you.</h2>
<svg viewBox="0 0 880 268" role="img" aria-label="A shipped table and your journal combine into one answer">
 <rect x="30" y="20" width="380" height="98" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="220" y="60" text-anchor="middle" font-size="20" font-weight="800" fill="var(--text)">THE TABLES</text>
 <text x="220" y="90" text-anchor="middle" font-size="16" fill="var(--text-muted)">what a grade costs anybody</text>
 <rect x="470" y="20" width="380" height="98" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="660" y="60" text-anchor="middle" font-size="20" font-weight="800" fill="var(--text)">YOUR JOURNAL</text>
 <text x="660" y="90" text-anchor="middle" font-size="16" fill="var(--text-muted)">your rank with the engineer</text>
 <path d="M220 130 L400 168" fill="none" stroke="var(--accent-muted)" stroke-width="3" stroke-linecap="butt"/>
 <polygon points="414,171 396,161 392,175" fill="var(--accent-muted)"/>
 <path d="M660 130 L480 168" fill="none" stroke="var(--accent-muted)" stroke-width="3" stroke-linecap="butt"/>
 <polygon points="466,171 488,175 484,161" fill="var(--accent-muted)"/>
 <rect x="250" y="180" width="380" height="62" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="440" y="219" text-anchor="middle" font-size="21" font-weight="800" fill="var(--text)">ONE ANSWER</text>
 <text x="440" y="262" text-anchor="middle" font-size="16" fill="var(--text-muted)">Neither half touches the network. The tables ship with D47.</text>
</svg>
</section>
<section>
<h2><span class="num">2</span> A full grade is arithmetic, not a grind.</h2>
<svg viewBox="0 0 880 276" role="img" aria-label="Rank and grade give an exact craft count, which multiplies the recipe into a shopping list">
 <rect x="20" y="30" width="230" height="84" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="135" y="66" text-anchor="middle" font-size="17" font-weight="700" fill="var(--text)">YOUR RANK</text>
 <text x="135" y="94" text-anchor="middle" font-size="16" fill="var(--text-muted)">5 with Farseer</text>
 <text x="274" y="80" text-anchor="middle" font-size="26" font-weight="800" fill="var(--text-muted)">+</text>
 <rect x="298" y="30" width="200" height="84" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="398" y="66" text-anchor="middle" font-size="17" font-weight="700" fill="var(--text)">THE GRADE</text>
 <text x="398" y="94" text-anchor="middle" font-size="16" fill="var(--text-muted)">5</text>
 <line x1="512" y1="72" x2="536" y2="72" stroke="var(--accent-muted)" stroke-width="3" stroke-linecap="butt"/>
 <polygon points="550,72 534,64 534,80" fill="var(--accent-muted)"/>
 <rect x="564" y="30" width="290" height="84" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="709" y="66" text-anchor="middle" font-size="20" font-weight="800" fill="var(--accent)">5 ROLLS</text>
 <text x="709" y="94" text-anchor="middle" font-size="16" fill="var(--text-muted)">exactly, every time</text>
 <line x1="709" y1="126" x2="709" y2="152" stroke="var(--accent-muted)" stroke-width="3" stroke-linecap="butt"/>
 <polygon points="709,166 701,150 717,150" fill="var(--accent-muted)"/>
 <rect x="20" y="176" width="834" height="66" fill="var(--surface-alt)" stroke="var(--border)" stroke-width="2"/>
 <text x="437" y="216" text-anchor="middle" font-size="17" fill="var(--text)">5 × Arsenic     5 × Chemical Manipulators     5 × Datamined Wake Exceptions</text>
 <text x="440" y="268" text-anchor="middle" font-size="16" fill="var(--text-muted)">Not luck and not a rate. A shopping list you can go and fill.</text>
</svg>
</section>
<section>
<h2><span class="num">3</span> Below the rank it is a gate, not a longer grind.</h2>
<svg viewBox="0 0 880 250" role="img" aria-label="Grade five cannot be crafted below rank five at all">
 <rect x="20" y="26" width="280" height="94" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="160" y="64" text-anchor="middle" font-size="17" font-weight="700" fill="var(--text)">YOU NEED GRADE 5</text>
 <text x="160" y="94" text-anchor="middle" font-size="16" fill="var(--text-muted)">you are rank 2</text>
 <line x1="360" y1="14" x2="360" y2="132" stroke="var(--danger)" stroke-width="5" stroke-linecap="butt" stroke-dasharray="12 10"/>
 <text x="392" y="62" font-size="17" font-weight="700" fill="var(--danger)">grade 5 needs rank 5</text>
 <text x="392" y="90" font-size="16" fill="var(--text-muted)">not slower — not at all</text>
 <rect x="20" y="152" width="834" height="62" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="437" y="190" text-anchor="middle" font-size="17" fill="var(--text)">So you are told the rank you need, not a list of materials.</text>
 <text x="440" y="240" text-anchor="middle" font-size="16" fill="var(--text-muted)">Never a shopping list for something you could not craft today.</text>
</svg>
</section>
<section>
<h2><span class="num">4</span> 0.85 is finished. Not 1.0.</h2>
<svg viewBox="0 0 880 250" role="img" aria-label="A grade counts as finished from 0.85, where the game stops insisting">
 <text x="60" y="46" font-size="16" fill="var(--text-muted)">how far your grade got</text>
 <rect x="60" y="62" width="760" height="48" fill="var(--surface-alt)" stroke="var(--border)" stroke-width="2"/>
 <rect x="60" y="62" width="646" height="48" fill="var(--accent-muted)"/>
 <line x1="706" y1="56" x2="706" y2="130" stroke="var(--accent)" stroke-width="3" stroke-linecap="butt"/>
 <text x="706" y="152" text-anchor="middle" font-size="17" font-weight="700" fill="var(--accent)">0.85</text>
 <line x1="820" y1="56" x2="820" y2="130" stroke="var(--text-muted)" stroke-width="2" stroke-linecap="butt"/>
 <text x="820" y="152" text-anchor="middle" font-size="17" font-weight="700" fill="var(--text-muted)">1.0</text>
 <text x="440" y="196" text-anchor="middle" font-size="16" fill="var(--text)">Anything from 0.85 up is called finished — that band is where the game stops insisting.</text>
 <text x="440" y="222" text-anchor="middle" font-size="16" fill="var(--text-muted)">926 of 994 completed grades reach a full 1.0. Of the 68 that stopped short, the 45 you</text>
 <text x="440" y="244" text-anchor="middle" font-size="16" fill="var(--text-muted)">could move on from were every one of them above 0.85.</text>
</svg>
<p class="body">Rolls remaining are still counted towards a full 1.0 rather than towards 0.85, because the band is where the game stops insisting rather than something to aim at.</p>
</section>
</div></div>
</details>

<div class="d47-eli5"><div class="d47-frame">
<div class="next">
<div class="next-title">Where to go next</div>
<div class="cards">
<a class="card" href="engineers.html"><span class="ct">Engineers →</span><span class="cd">Who can craft this, where they are, and how to reach them.</span></a>
<a class="card" href="ships.html"><span class="ct">Ships →</span><span class="cd">The build a blueprint is planned against, slot by slot.</span></a>
<a class="card" href="checklists.html"><span class="ct">Checklists →</span><span class="cd">Where a planned craft waits until the materials are in.</span></a>
</div>
</div>
</div></div>

## The details

What a blueprint costs and changes, and how the craft on a fitted module actually went.

> "what does increased FSD range cost"
> "how good is my frame shift drive roll"
> "what can I engineer on a power plant"

The blueprint and farming answers touch no network; finding a material or a material trader uses the galaxy search. Two halves, and they answer different questions. **What a grade 5
costs** is a fact about the game and comes from shipped tables. **What it costs *you*** depends on
your rank with the engineer who would craft it, and only your journal knows that — so the two arrive
together, the way [engineers](engineers.md) pairs a directory with your own standing.

### What a blueprint costs

```text
Increased FSD Range — Frame Shift Drive blueprint, grades 1 to 5.

At grade 5: Power Draw +15% (worse), Optimal Mass +55%, Integrity -15% (worse), Mass +30% (worse).

Per application:
  Grade 1: 1 × Atypical Disrupted Wake Echoes
  Grade 2: 1 × Atypical Disrupted Wake Echoes, 1 × Chemical Processors
  Grade 3: 1 × Chemical Processors, 1 × Phosphorus, 1 × Strange Wake Solutions
  Grade 4: 1 × Chemical Distillery, 1 × Eccentric Hyperspace Trajectories, 1 × Manganese
  Grade 5: 1 × Arsenic, 1 × Chemical Manipulators, 1 × Datamined Wake Exceptions

Offered by: Elvira Martuuk to grade 5, Felicity Farseer to grade 5, Mel Brandon to grade 5, Chloe Sedesi to grade 3, Colonel Bris Dekker to grade 3, Professor Palin to grade 3.

You are grade 5 with Felicity Farseer, at Farseer Inc in Deciat: a full grade 5 is 5 crafts, so 5 × Arsenic, 5 × Chemical Manipulators, 5 × Datamined Wake Exceptions.

Experimental effects for Frame Shift Drive: Deep Charge, Double Braced, Mass Manager, Stripped Down, Thermal Spread.
```

The recipe is quoted **per grade**, because it changes as the grade climbs and somebody gathering
for grade 3 needs that row rather than the top one.

The last paragraph before the experimentals is the one that needed the journal. **A full grade is an
exact total, not a rate.** How many crafts a grade takes is `5 − (rank − grade)` and nothing else —
not luck, not the module — so once your rank with an engineer is known, `ingredients × crafts` is
arithmetic. Five crafts of a three-material recipe is fifteen units, and that is a shopping list.

### A grade you cannot craft yet is a gate, not a grind

```text
You are grade 2 with Elvira Martuuk, at Long Sight Base in Khun, and grade 5 needs rank 5. Rank rises by working with them, and it compounds: every rank you gain makes each later craft count for more.
```

Grade *N* cannot be crafted below rank *N* **at all**. So the answer is the rank you need, never a
large shopping list you cannot use.

### How your own craft went

```text
5 of 6 modules engineered on Fixture, a Krait Mk II.

  Frame Shift Drive — FSD LongRange, grade 5, finished (1.0)
  Thrusters in Main Engines — Engine Dirty, grade 3, 3 crafts to go (0.4)
  Cargo Rack in Slot01 Size6 — CargoRack IncreasedCapacity, grade 5, finished (1.0)
  Shield Booster in Tiny Hardpoint1 — ShieldBooster HeavyDuty, grade 5, finished (1.0)
  Shield Booster in Tiny Hardpoint2 — ShieldBooster HeavyDuty, grade 3, 3 crafts to go (0.2)
```

Name one and it opens up:

```text
Frame Shift Drive.
FSD LongRange at grade 5, crafted by Felicity Farseer.
The grade is finished at 1.0, where 0.85 is as far as the game requires.
Experimental effect: Mass Manager.

What the craft did:
  Mass 26, was 20 (+6, worse)
  FSD Optimal Mass 1692.75, was 1050 (+642.75, better)
```

**The last block is the only place your actual craft exists.** The blueprint and the grade say what
was attempted; these say what came out, in real units, with the figure before engineering beside it
so the change is subtraction rather than a claim. Which direction counts as better comes from the
game — mass going up is worse, optimal mass going up is better — and it is read from a field Elite
writes as `0` or `1`. Read as a true/false it answers false every time, and every improvement on
mass, heat and power draw reports backwards.

Ask about something a ship has several of and both come back, each with its own state, rather than
one being picked for you:

```text
2 fitted modules match 'shield booster':
  Shield Booster in Tiny Hardpoint1 — ShieldBooster HeavyDuty, grade 5, finished (1.0)
  Shield Booster in Tiny Hardpoint2 — ShieldBooster HeavyDuty, grade 3, 3 crafts to go (0.2)
```

### 0.85 is finished, not 1.0

This is the number that would have shipped a bug. Of 994 completed grades measured across a
912-journal corpus, 926 reach exactly 1.0 — so gating "done" on 1.0 looks right in testing and is
wrong in the last 7%. Of the 68 that stop short, the **45 the game let the Commander move on from**
all sat at 0.85 or above, and the 23 genuinely abandoned all sat at 0.8 or below. Nothing falls
between.

So a module you can see is finished is called finished. 0.85 is the **lowest observed completion in
that sample rather than a proven threshold**, and it is carried with its sample size so a larger
corpus can move it.

Rolls remaining are counted towards a **full 1.0**, not towards 0.85: the band is where the game
stops insisting, not a target to aim at. They are quoted only when your rank with the engineer who
crafted it is known, because the step size depends on `rank − grade` and on nothing else — with no
rank, the fill is reported and the craft count is not.

### Why a fitted module says "FSD LongRange"

Because that is what Frontier calls it, and the alternative is inventing a name.

The journal writes the blueprint as a symbol and **never localises it**. Every key of every
`Engineering` block was enumerated across the corpus — 20,526 engineered modules in `Loadout` events
and 6,272 `EngineerCraft` events — and there is `BlueprintName`, `BlueprintID`, and no readable name
anywhere. The experimental effect *does* arrive with one, on all 13,660 that have an effect, which
is why "Mass Manager" reads properly and "FSD LongRange" does not.

Three sources were checked for a way to turn one into the other, and each fell short in its own way:

- **EDEngineer**, which the blueprint table is built from, carries seven fields per recipe and no
  symbol among them.
- **coriolis-data** keys its records on exactly those symbols, and joining on the shared guid reaches
  31 of the 35 blueprint symbols this corpus contains — missing the commonest one of all.
- **EDDiscovery** reaches all 35, but its display names agree with the blueprint table's on only 15
  of them. It says "Heavy Duty Armour" where the table says "Heavy Duty", so adopting them would have
  `get_module_engineering` name a blueprint that `get_blueprint` cannot find.

So the symbol goes out with its underscores taken out and nothing else done to it — the same
treatment stored modules already get. Ugly and true beats invented, and a name the other tool cannot
look up would be worse than either.

### Where to get it

```text
Yttrium — a grade 4 raw material.
You hold 60 of a possible 150.
Found at: Surface prospecting.
Richest of the 20 nearest landable bodies carrying it, from Sol:
  Rich Rock — 1.9%, 9.0 ly
  Poor Rock — 0.4%, 1.0 ly
```

Three kinds of material are found in three genuinely different ways, so this is three answers behind
one question.

**Raw** is a body search. The index will filter on whether a body carries a material and it will
**not** rank on how much — `percentage`, `value` and `count` beside the name are all silently
ignored, and a sort on the material is dropped. So the filter is remote and the ranking is local,
and the sentence says what it ranked over: *the richest of the twenty nearest*, never the richest in
the galaxy, because it provably is not.

**Three raw materials are declined by name.** Rhenium, Lead and Boron are not in the body index at
all — 25 of the game's 28. A search for one comes back empty, and an empty result reads as "there is
none near you", which is a wrong answer wearing the shape of a right one. So it says the index does
not carry it, which is a fact about the index.

**Manufactured and Encoded** come from the shipped origin list, and where a material is one a system
state yields, the answer becomes a system search:

```text
Nearest systems reported Independent-aligned or Alliance-aligned, controlling faction in Boom, listed as active, over 1,000,000 people, 10 or more bodies, the furthest at least 20,000 ls out, in reports from the last 3 days:
  Alpha Centauri — 4.4 ly, population 12,000,000
```

*Reported* in Boom, with Boom also among the active states Spansh lists for the controlling faction; not a promise
that it is in Boom now. State turns over on the background simulation's own tick and the
index is a snapshot — the same crowd-report framing the station stock carries.

### What a trader could make out of what you have

```text
A material trader — the station service, never an engineer and never anybody named elsewhere in
this turn — could make it out of what you already hold:
  300 × Iron at 6 for 1 — up to 50
```

**The trader is named because an unnamed one got borrowed.** Headed only by *"a trader"*, these
rates once went out in the same breath as the opening callout naming the engineer the Commander was
docked beside — and came back to him as *that engineer* offering the trade. Every figure was right
and the sentence was false. A rate is a fact about a station service, and saying so is what stops it
attaching to the nearest name.

The rate is published and was confirmed across 1,096 real trades, so this is arithmetic rather than
a guess. Two rules it will not break.

**Never across a type.** Each trader deals in Raw, Manufactured or Encoded and only one of them, so
a Raw surplus cannot become a Manufactured shortfall at any price. No trade in those 1,096 ever
crossed.

**The line decides the rate, not the type.** Within a line a grade names exactly one material, so a
same-grade exchange is always cross-line and costs the extra six. Reading the journal's `Category`
instead would price the commonest trade there is at a sixth of its cost.

Trades the rules define but the storage cap forbids — grade 1 to grade 5 within a line needs 1,296
units against a cap of 300 — are simply not offered.

### Traders

```text
Nearest traders dealing in raw materials, from Sol:
  Broglie Terminal in 61 Cygni — 11.1 ly, raw, 963 ls in
  Nowhere Dock in Nanomam — 12.0 ly, kind unrecorded
```

**The index knows the trader type outright**, which retires a heuristic this project had already
measured and disliked: reading the published economy rule literally classified 152 of 200 real
traders as Raw, and no galaxy anybody plays in looks like that. Every station carries a
`material_trader` field of Raw, Manufactured or Encoded, and filtering on it returns exactly the
stations that carry the service — 209 either way within 150 light years of Sol.

"Kind unrecorded" is a real state and not a failure: about one trader in fifty carries the service
and no type, which is the same station the economy rule could not place either.


### Tools

#### `get_blueprint`

```json
{"type":"object","properties":{"blueprint":{"type":"string","description":"A blueprint by name \u2014 for example \u0022Increased FSD Range\u0022, \u0022Dirty Drive Tuning\u0022 or \u0022Lightweight\u0022."},"module":{"type":"string","description":"A kind of module \u2014 for example \u0022Frame Shift Drive\u0022 or \u0022Power Plant\u0022. Alone it lists what that module can take; with a blueprint it says which of several modules that blueprint is meant for."}},"required":[],"additionalProperties":false}
```

Both parameters are optional and either one alone is an answer, which is the shape
[`find_engineer`](engineers.md) already uses. A module on its own lists what it can take:

```text
Frame Shift Drive takes 3 blueprints:
  Faster FSD Boot Sequence — to grade 5
  Increased FSD Range — to grade 5
  Shielded FSD — to grade 5

Experimental effects: Deep Charge, Double Braced, Mass Manager, Stripped Down, Thermal Spread.
```

A blueprint name that belongs to several modules — "Lightweight" is on armour, sensors and a dozen
other things, with a different recipe each — takes the module as well to say which is meant.

#### `get_module_engineering`

```json
{"type":"object","properties":{"module":{"type":"string","description":"A fitted module or its slot \u2014 for example \u0022frame shift drive\u0022, \u0022MainEngines\u0022 or \u0022power plant\u0022. Omit for every engineered module."}},"required":[],"additionalProperties":false}
```

Matches against both the module's name and its slot, because "frame shift drive" is one and
"MainEngines" is the other and you use whichever you can see.

Spoken, an answer with no slot asked gives the count of engineered modules and at most three
named; the no-match fallback names at most three. The model still receives every engineered
module.

#### `find_material`

```json
{"type":"object","properties":{"material":{"type":"string","description":"The material, by name \u2014 \u0022Yttrium\u0022, \u0022Imperial Shielding\u0022."},"near":{"type":"string","description":"Search out from this system. Defaults to the Commander\u0027s own."}},"required":["material"],"additionalProperties":false}
```

#### `find_material_trader`

```json
{"type":"object","properties":{"near":{"type":"string","description":"Search out from this system. Defaults to the Commander\u0027s own."},"type":{"type":"string","description":"Which kind of trader.","enum":["Raw","Manufactured","Encoded"]}},"required":[],"additionalProperties":false}
```

#### `get_material_farming_route`

```json
{"type":"object","properties":{"type":{"type":"string","description":"Which kind of material to route for.","enum":["Raw","Manufactured","Encoded"]}},"required":[],"additionalProperties":false}
```

The sites in [the farming table](#hand-picked-farming-sites) below, nearest first from the Commander's
own position, or in the table's own order where that is not known. Each step says what to collect,
whether a relog brings it back or that none is needed, and the trades that turn it into the rest of its
group:

```text
Fastest route, nearest first:
  HIP 36601 C 3 b — collect Tellurium (shards), -17.6769, -55.18. Does not reliably respawn on a relog — move on to the next cluster or tree. Trades down: 1 for 27 into grade 1, 1 for 9 into grade 2, 1 for 3 into grade 3.
  Outotz LS-K d8-3 B 5 a — collect Yttrium (shards), -1.9216, -145.7013. Does not reliably respawn on a relog — move on to the next cluster or tree. Trades down: 1 for 27 into grade 1, 1 for 9 into grade 2, 1 for 3 into grade 3.
```

Both steps also end with the jump-range advice quoted under the farming sites below, left out here.

#### Hand-picked farming sites

`find_material` gains two tiers ahead of the origins text, before the "galaxy is null" answer that
covers everything below them — neither needs the network. **General** names the methods that yield a
material's kind at all: crystalline shards or brain trees for a raw material, a High Grade Emission for
a manufactured one, data points at crash sites for an encoded one. **Fastest** names the one site the
maintainer's own journals confirmed for the top grade of that material's trade group, and the trade
that turns it into the grade actually asked about. Where a table site also yields the material itself, as the HR 3230 brain
trees yield Manganese and Zirconium, that site comes first and the group's site follows on an `Otherwise:` line. Technetium
keeps its shard site first, and a line after it names the HR 3230 brain trees as the nearer site for a small amount:

```text
General: crystalline shards or brain trees for grade 4 raws, then trade down.
Fastest: Outotz LS-K d8-3 B 5 a, shards, -1.9216, -145.7013 — does not reliably respawn on a relog; move on to the next cluster or tree. Farm Yttrium there and trade 1 for 27 into Carbon.
```

The table is hand-written, not generated — Frontier defines no such list. Six sites, in two systems, need a longer
jump range than most ships carry unengineered, so their answer, and the route tool's steps there, name
the confirmed figures rather than guess at a minimum:

```text
Your ship's jump range is 30 ly; the confirmed route's longest jump was 45.74 ly. The cheapest ship to start with is the Diamondback Explorer, and it still needs one of: FSD engineering, FSD Injection synthesis, or a Guardian FSD Booster, unlocked at a Guardian tech broker. FSD Injection is +25% at grade 1 (Carbon, Vanadium, Germanium) and +50% at grade 2 (adds Cadmium, Niobium); the +100% grade 3 recipe needs Yttrium and Polonium.
```

It never says a shorter range cannot make the trip — nothing shorter has actually been tried.


#### Where a grade 5 material is found

Ask where to get one of the ten materials that come from High Grade Emissions and D47 searches on
the conditions in [the callout's table](callouts.md#emissions) — the system's allegiance, the
controlling faction's state where the material has one, a population over a million, 10 or more
bodies, and a furthest body at least 20,000 light seconds from arrival. The state must be confirmed:
Spansh must list it among the faction's active states, because a main state it does not list there is
usually wrong. D47 checks at most the first 300 matches, and the answer says so when it stopped there
with fewer than five systems. Stars count as bodies. A
minority faction's state can produce its materials too, but rarely, so the search leaves those systems
out. A faction's state is often over within days, so a search on one considers only reports from the
last 3 days; a search on allegiance alone takes a report of any age:

```
Nearest systems reported Empire-aligned, over 1,000,000 people, 10 or more bodies, the furthest at least 20,000 ls out:
  Cubeo — 12.4 ly, population 20,000,000
```

**The filter is stated in the answer**, so a wrong one is visible to you rather than only to a test.
If nothing within 500 light years matches, D47 says which filter found nothing rather than offering
the best of a bad list.

#### Both searches offer the clipboard

Either answer ends with an offer naming the best system it found — nearest for a material, or the
trader's own:

```
Say "copy that" and I will put Cubeo on your clipboard.
```

Say **"copy that"**, **"copy it"** or **"put it on my clipboard"** and the system goes on the
clipboard, ready to paste into the galaxy map. That route needs no model: the phrase carries the
system name with it.

For a raw material the offer is the **system**, not the body — a body name is not something the
galaxy map takes, and pasting a destination into it is the errand this ends.

An offer stands until the next answer replaces it, so saying it twice copies it twice. A trader
search that found nothing leaves the previous offer standing.

### Notes for anyone reading the code

**Only a modification may be multiplied by a craft count.** The blueprint table keeps six different
kinds of recipe in one list and only modifications cost their ingredients *per application*; a
synthesis recipe is a one-off. Multiplying one by a craft count produces a number with no meaning,
delivered with the same confidence as a correct one, so `Blueprint.TotalFor` returns nothing at all
for anything that is not a modification and the rank paragraph never appears for one.

**The trade rate is not this capability's business yet.** Netting a shortfall through a material
trader arrives with the sourcing tools, and it must never cross ledgers or types.

**The engineer chosen for the rank paragraph is the highest-ranked one who offers the top grade**,
not the nearest and not the first. Where nobody unlocked can reach it, an outstanding invitation is
mentioned instead, because that is the next step rather than a dead end.

The blueprint, roll and farming answers have no setting and send nothing off the machine. The
material and trader searches use the galaxy search, and say so when it cannot be reached.
