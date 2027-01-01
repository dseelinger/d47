---
title: Ships
group: Knowledge
nav_order: 112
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
<p class="intro">Three steps to a build you are working towards.</p>
<section>
<h2><span class="num">1</span> Open the Ships tab. Your fleet is already there.</h2>
<p class="say">Open the Ships tab.</p>
<p class="expect">Your fleet is listed from the journal, the ship you are flying marked CURRENT SHIP and a hull you only mean to buy marked intended.</p>
<svg viewBox="0 0 880 300" role="img" aria-label="The Ships tab">
 <rect x="20" y="16" width="840" height="264" fill="var(--surface-alt)" stroke="var(--border)" stroke-width="2"/>
 <rect x="20" y="16" width="840" height="42" fill="var(--surface)"/>
 <text x="44" y="44" font-size="16" font-weight="700" fill="var(--accent)">Ships</text>

 <rect x="44" y="78" width="256" height="152" fill="var(--surface)" stroke="var(--accent)" stroke-width="3"/>
 <path d="M78 130 L214 120 L266 148 L214 166 L112 168 Z" fill="var(--text-muted)"/>
 <path d="M112 168 L214 166 L196 186 L128 184 Z" fill="var(--border)"/>
 <text x="60" y="206" font-size="15" fill="var(--text)">Ptarmigan (Anaconda)</text>
 <text x="60" y="224" font-size="13" fill="var(--text-muted)">Solati</text>

 <rect x="312" y="78" width="256" height="152" fill="var(--surface)"/>
 <path d="M346 134 L462 122 L512 146 L462 164 L378 168 Z" fill="var(--text-muted)"/>
 <text x="328" y="206" font-size="15" fill="var(--text)">Sparrow (Krait Mk II)</text>
 <text x="328" y="224" font-size="13" fill="var(--text-muted)">Jameson Memorial</text>

 <rect x="580" y="78" width="256" height="152" fill="var(--surface)" stroke="var(--text-muted)" stroke-width="2" opacity="0.55"/>
 <path d="M614 132 L730 122 L778 146 L730 164 L646 168 Z" fill="var(--text-muted)" opacity="0.55"/>
 <text x="596" y="206" font-size="15" fill="var(--text-muted)">Python</text>
 <text x="596" y="224" font-size="13" fill="var(--text-muted)">intended</text>

 <text x="44" y="266" font-size="15" fill="var(--text-muted)">Read out of the journal. The one you are flying is marked CURRENT SHIP; a hull you mean to buy is marked intended.</text>
</svg>
</section>
<section>
<h2><span class="num">2</span> Open one and change a module.</h2>
<p class="say">Open a ship and change a module.</p>
<p class="expect">The gauges, such as jump range, move to match the plan once you choose.</p>
<svg viewBox="0 0 880 308" role="img" aria-label="Ptarmigan">
 <rect x="20" y="16" width="840" height="268" fill="var(--surface-alt)" stroke="var(--border)" stroke-width="2"/>
 <text x="44" y="52" font-size="17" font-weight="700" fill="var(--text)">Ptarmigan</text>
 <rect x="44" y="70" width="792" height="42" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="68" y="98" font-size="16" fill="var(--text)">Power plant</text>
 <text x="812" y="98" text-anchor="end" font-size="16" fill="var(--text)">7A Guardian Hybrid</text>
 <rect x="44" y="126" width="792" height="42" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="68" y="154" font-size="16" fill="var(--text)">FSD</text>
 <text x="812" y="154" text-anchor="end" font-size="16" fill="var(--text)">6A — dirty drive grade 5</text>
 <rect x="44" y="182" width="792" height="42" fill="var(--surface)" stroke="var(--border)" stroke-width="1.5"/>
 <text x="68" y="210" font-size="16" fill="var(--text)">Jump range</text>
 <text x="812" y="210" text-anchor="end" font-size="16" fill="var(--text-muted)">62.4 ly</text>
 <text x="44" y="278" font-size="15" fill="var(--text-muted)">The gauges follow the plan, so you see what a change does to the ship.</text>
</svg>
</section>
<section>
<h2><span class="num">3</span> Accept the plan, and it lands on your checklist.</h2>
<p class="say">Accept the plan, or say "what am I short of".</p>
<p class="expect">The shortfall is on the Gap page, with one build per ship.</p>
<svg viewBox="0 0 880 176" role="img" aria-label="The ask row with a question typed into it">
 <rect x="20" y="24" width="840" height="52" fill="var(--surface)" stroke="var(--accent)" stroke-width="2"/>
 <text x="44" y="57" font-size="17" fill="var(--text)">what am I short of</text>
 <text x="836" y="57" text-anchor="end" font-size="15" fill="var(--text-muted)">Ask</text>
 <text x="20" y="118" font-size="16" fill="var(--text-muted)">The shortfall goes to the Gap page with everything else.</text>
 <text x="20" y="152" font-size="16" fill="var(--text-muted)">One build per ship, kept per Commander.</text>
</svg>
</section>
<section>
<h2><span class="num">!</span> The one that stops people.</h2>
<p class="say">Read the modifications as D47's own working out.</p>
<p class="expect">They come from the modules themselves, because Elite does not write a loadout after engineering.</p>
<svg viewBox="0 0 880 152" role="img" aria-label="Elite never writes a loadout after engineering.">
 <rect x="20" y="20" width="840" height="112" fill="var(--surface)" stroke="var(--danger)" stroke-width="2.5"/>
 <text x="440" y="62" text-anchor="middle" font-size="19" font-weight="800" fill="var(--danger)">Elite never writes a loadout after engineering.</text>
 <text x="440" y="100" text-anchor="middle" font-size="16" fill="var(--text)">D47 works your modifications out from the modules themselves, because the game does not tell it.</text>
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
<p class="intro">Your fleet, the hulls you mean to buy, and one build per ship.</p>
<section>
<h2><span class="num">1</span> The build owns what. The checklist owns when.</h2>
<svg viewBox="0 0 880 232" role="img" aria-label="A build and a checklist are separate, and nothing crosses between them unasked">
 <rect x="20" y="20" width="300" height="120" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="170" y="62" text-anchor="middle" font-size="20" font-weight="800" fill="var(--text)">THE BUILD</text>
 <text x="170" y="92" text-anchor="middle" font-size="16" fill="var(--text-muted)">what a ship should be</text>
 <text x="170" y="120" text-anchor="middle" font-size="15" fill="var(--text-muted)">one entry per slot</text>
 <text x="440" y="62" text-anchor="middle" font-size="15" fill="var(--text-muted)">you promote it</text>
 <line x1="336" y1="80" x2="530" y2="80" stroke="var(--accent-muted)" stroke-width="3" stroke-linecap="butt"/>
 <polygon points="544,80 528,72 528,88" fill="var(--accent-muted)"/>
 <text x="440" y="108" text-anchor="middle" font-size="15" fill="var(--text-muted)">and accept it</text>
 <rect x="560" y="20" width="300" height="120" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="710" y="62" text-anchor="middle" font-size="20" font-weight="800" fill="var(--text)">THE CHECKLIST</text>
 <text x="710" y="92" text-anchor="middle" font-size="16" fill="var(--text-muted)">what you are doing next</text>
 <text x="710" y="120" text-anchor="middle" font-size="15" fill="var(--text-muted)">in the order you put it in</text>
 <text x="440" y="180" text-anchor="middle" font-size="17" font-weight="700" fill="var(--text)">Nothing crosses between them unasked.</text>
 <text x="440" y="212" text-anchor="middle" font-size="16" fill="var(--text-muted)">So a build can be rearranged without your checklist reordering itself underneath you.</text>
</svg>
</section>
<section>
<h2><span class="num">2</span> Changing your mind about a slot is an edit.</h2>
<svg viewBox="0 0 880 272" role="img" aria-label="Replacing a module in a slot edits that slot rather than deleting it and adding another">
 <rect x="20" y="40" width="300" height="92" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="170" y="78" text-anchor="middle" font-size="17" font-weight="700" fill="var(--text)">HARDPOINT 3</text>
 <text x="170" y="108" text-anchor="middle" font-size="16" fill="var(--text-muted)">long range pulse laser</text>
 <text x="448" y="66" text-anchor="middle" font-size="15" fill="var(--text-muted)">you change your mind</text>
 <line x1="336" y1="86" x2="530" y2="86" stroke="var(--accent-muted)" stroke-width="3" stroke-linecap="butt"/>
 <polygon points="544,86 528,78 528,94" fill="var(--accent-muted)"/>
 <rect x="560" y="40" width="300" height="92" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="710" y="78" text-anchor="middle" font-size="17" font-weight="700" fill="var(--text)">HARDPOINT 3</text>
 <text x="710" y="108" text-anchor="middle" font-size="16" fill="var(--text-muted)">overcharged multi cannon</text>
 <rect x="20" y="164" width="410" height="76" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="225" y="196" text-anchor="middle" font-size="17" font-weight="700" fill="var(--accent)">The same slot, edited</text>
 <text x="225" y="222" text-anchor="middle" font-size="15" fill="var(--text-muted)">it keeps everything it had been through</text>
 <rect x="450" y="164" width="410" height="76" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="655" y="196" text-anchor="middle" font-size="17" font-weight="700" fill="var(--text-muted)">Not a delete and an add</text>
 <text x="655" y="222" text-anchor="middle" font-size="15" fill="var(--text-muted)">which used to bury the history beside it</text>
 <text x="440" y="266" text-anchor="middle" font-size="16" fill="var(--text-muted)">A slot holds one plan, because a slot holds one module.</text>
</svg>
</section>
<section>
<h2><span class="num">3</span> You can plan a ship you have not bought.</h2>
<svg viewBox="0 0 880 250" role="img" aria-label="An intended hull becomes owned and the plan is pointed at it automatically">
 <text x="300" y="28" text-anchor="middle" font-size="15" fill="var(--text-muted)">you buy one</text>
 <text x="610" y="28" text-anchor="middle" font-size="15" fill="var(--text-muted)">D47 notices</text>
 <rect x="20" y="40" width="250" height="92" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="145" y="78" text-anchor="middle" font-size="18" font-weight="700" fill="var(--text)">CORSAIR</text>
 <text x="145" y="108" text-anchor="middle" font-size="15" fill="var(--text-muted)">intended, not bought yet</text>
 <line x1="282" y1="86" x2="304" y2="86" stroke="var(--accent-muted)" stroke-width="3" stroke-linecap="butt"/>
 <polygon points="318,86 302,78 302,94" fill="var(--accent-muted)"/>
 <rect x="330" y="40" width="250" height="92" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="455" y="78" text-anchor="middle" font-size="18" font-weight="700" fill="var(--text)">CORSAIR</text>
 <text x="455" y="108" text-anchor="middle" font-size="15" fill="var(--text-muted)">yours now</text>
 <line x1="592" y1="86" x2="614" y2="86" stroke="var(--accent-muted)" stroke-width="3" stroke-linecap="butt"/>
 <polygon points="628,86 612,78 612,94" fill="var(--accent-muted)"/>
 <rect x="640" y="40" width="220" height="92" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="750" y="78" text-anchor="middle" font-size="18" font-weight="700" fill="var(--text)">THE PLAN</text>
 <text x="750" y="108" text-anchor="middle" font-size="15" fill="var(--text-muted)">points at it</text>
 <rect x="20" y="158" width="840" height="56" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="440" y="193" text-anchor="middle" font-size="17" fill="var(--text)">“That Corsair is yours now, and the plan you had for one is pointed at it.”</text>
 <text x="440" y="244" text-anchor="middle" font-size="16" fill="var(--text-muted)">Only when exactly one intended build matches. Two planned and one bought moves neither.</text>
</svg>
<p class="body">Buying the hull is the plan's first step, so you can plan before you own it. The list's first line is made here: <code>Text = $"Buy {IndefiniteArticle.With(build.HullName)}",</code></p>
</section>
</div></div>
</details>

<div class="d47-eli5"><div class="d47-frame">
<div class="next">
<div class="next-title">Where to go next</div>
<div class="cards">
<a class="card" href="engineering.html"><span class="ct">Engineering →</span><span class="cd">What a planned roll costs, and how the one you already made went.</span></a>
<a class="card" href="checklists.html"><span class="ct">Checklists →</span><span class="cd">Where a promoted plan lands, and what it does once it is there.</span></a>
<a class="card" href="engineers.html"><span class="ct">Engineers →</span><span class="cd">Who can roll what a build asks for, and how far away they are.</span></a>
</div>
</div>
</div></div>

## The details

Your fleet, the hulls you intend to buy, and one build per ship.

### Ask for it

> "what have I planned"
> "plan grade 5 dirty drives on the thrusters"
> "plan an overcharged multi-cannon on the third hardpoint of my Corsair"
> "put that on my checklist"
> "standard A rate this ship"
> "standard engineer this ship"

The first and the last three need no AI configured at all.

### The plan owns what. The checklist owns when.

These are two different questions and Directive 47 keeps them apart:

- **A build** is what a ship should be. It lives in `data/ships.json`, it has one entry per slot,
  and changing it disturbs nothing else.
- **Your checklist** is what you are working on next, in the order you put it in.

**Nothing crosses between them unasked.** Planning a slot writes the build and stops. It reaches
your checklist only when you promote it.

Double-clicking a slot row on a ship's page opens the same prompt as **Plan this slot** (or **Change the plan**).

Right-clicking a slot row in the window opens a menu with **Plan this slot** (or **Change the plan**),
**Remove the planned engineering**, which keeps the planned module, **Remove the module**, which plans the
slot empty, and **Clear the plan**. A row you cannot use is greyed and says why. The slot's own page has the
same actions.

That separation is what lets you rearrange a build without your checklist reordering itself under
you, and reorder your checklist without the build forgetting what you decided.

### What is fitted, remembered {#remembered}

**What is actually fitted is a third thing, in a third file.** `data/loadouts.json` holds what each
of your ships was last seen carrying, straight from the game — every ship you have sat in, not just
the one you are in now. A purchase, sale, store, retrieve or swap of a module updates it at once,
without waiting for the game's next loadout. Intent is authored and a loadout is derived, so the two never borrow from
each other.

**It is a cache and nothing depends on it surviving.** Delete it and Directive 47 rebuilds what it
can from your journals; it exists so that a ship you last flew a year ago is still answerable
today, which reading the newest journals alone could never manage. A ship you sell is dropped from
it at the sale — and dropped again if the game ever hands its id to something new, because Elite
reuses ship ids and an inherited module list would be worse than knowing nothing.

**A sale you made while Directive 47 was closed still lands.** The file records how far through
your journals it has been read, so the next start picks up exactly where it left off — however
long that is. Come back after a year away and the first start takes a few seconds longer while it
reads the gap, and says so in the log.

**Not look right? Rescan.** Commander › Assets › Ships' own "Page settings" strip says how many ships
are remembered and how stale the oldest of them is, and offers **Rescan my journals**: it reads
every journal on disk again and rebuilds the lot from scratch. A ship nothing in your journals
supports stops existing, and one that has been sitting there wrong is put back the way the game
described it. It takes a few seconds — about three on a year of flying — and you can do it as
often as you like.

Nothing else is touched. Your plans, your checklist and your settings are not read and not written,
and a rescan that finds no journals at all changes nothing rather than emptying the file: a journal
folder that has moved reads exactly like a fleet that has been sold, and only one of those should
be believed.

### Copying a ship out

An owned ship's page has a **Copy as SLEF** press beside **Put this build on my checklist**. It puts the ship as it is fitted
now on the clipboard, for pasting into an outfitting website's import: the loadout live while you are
aboard, the one last remembered otherwise. A hull you only intend has no press, since a plan can leave
slots open and a site needs every slot filled. A ship whose modules d47 has not seen says so on the
line under the heading and leaves the clipboard alone. Nothing is sent anywhere; the clipboard is local.

The text is a one-element SLEF array whose `data` has the shape of the journal's `Loadout` event:

```csharp
public static string Write(ShipLoadout loadout, string appVersion)
```

### Standard A-Rating

A ship's page has a **Standard A-Rating** press. It plans the ship's power plant, thrusters, frame
shift drive and power distributor at A and its life support and sensors at D, each at the slot's own
size, and writes the plan at once. Saying "standard A rate this ship" does the same for the ship you
are flying. Armour, the fuel tank, hardpoints, utility mounts and optional internals are left alone.

Each slot keeps its family: the module its plan names, else the one fitted. An SCO drive becomes an
A-rated SCO drive, and a Guardian Hybrid Power Plant stays one. Where nothing is planned or fitted,
the family is the hull's stock module for that slot. Where the family has no module at the slot's size
and rating, the plain module is planned instead.
Blueprints, grades, experimental effects and priorities already planned on a slot are kept. A slot
already fitted with its target is not written, and the line under the heading counts it as already
there.

```csharp
public string StandardA(string buildId)
```

### Standard Engineering

The **Standard Engineering** press beside it plans engineering on three slots and writes the plan at
once. Saying "standard engineer this ship" does the same for the ship you are flying.

| Slot | Blueprint | Grade | Experimental effect |
| --- | --- | --- | --- |
| Armour | Heavy Duty | 5 | Deep Plating |
| Thrusters | Dirty Drive Tuning | 5 | Drag Drives |
| Frame shift drive | Increased FSD Range | 5 | Mass Manager |

A different blueprint, grade or effect already planned on one of these slots is replaced. The planned
module and priority are kept, and where no module is planned the engineering applies to whatever is in
the slot. Every other slot is left alone. A slot that already plans this engineering is not written,
nor is one with nothing planned whose fitted module already has it. The line under the heading counts
both as already having it.

```csharp
public string StandardEngineering(string buildId)
```

### Planning a slot empty

**Remove the module** on a hardpoint, utility mount or optional internal plans that slot to be left empty,
replacing any plan it had. The plan column says **leave empty**, and the power, jump range, cargo, shield and
damage figures are worked out without the module, so you can see what the ship gains before you go to
outfitting. Directive 47 does not take the module off the ship: only Elite's outfitting does that.

The press is greyed for a core internal, for a slot with no module Directive 47 can see, and for a slot
already planned empty. By voice, ask for the slot to be left empty: "plan the large hardpoint 1 slot to be
left empty".

**Put this build on my checklist** adds one line for the slot, such as "Remove the module from Large
Hardpoint 1". The line ticks, and the plan counts as complete, once the journal shows the slot empty. On a
ship Directive 47 has never seen inside, the plan stays outstanding. **Clear the plan** undoes it, and so
does choosing to keep the fitted module without engineering in **Change the plan**. Ctrl-dragging a slot
planned empty copies nothing and says why.

```csharp
public string? LeaveEmpty(string buildId, string slot)
```

A fitted module you have switched off in Elite is not counted in the power figures, unless you have planned a
module, blueprint or experimental effect for its slot.

### Clear completed

A slot whose fitted module already carries out its plan shows a tick in the plan column. While any
slot of a ship shows one, the ship's page has a **Clear completed** press. It removes the plan from
every ticked slot at once and says how many it cleared on the line under the heading. Slots without
a tick keep their plans, and what the cleared plans put on your checklist is kept. With **Remove
fulfilled items** on, ticked slots are cleared on their own, so the press rarely shows.

```csharp
public int DropMetSlots(string buildId)
```

### One build per ship

Comparing a combat fit against an exploration fit for the same hull is a planner feature this
deliberately does not have. A slot holds one plan, because a slot holds one module.

**A build is deleted with its ship.** Sell the ship, or come back to find its id reporting a different
hull — Elite gives a sold ship's id to the next one you buy — and the build is deleted, with every
line it put on your checklist. Nothing is said about it, and it cannot be undone. Notes you wrote
yourself on that ship's list are left where they are.

**Changing your mind about a slot is an edit, not a delete and an add.** Swapping a long-range
pulse laser for an overcharged multi-cannon leaves you with the same third hardpoint on the same
hull — with whatever history it had.

### The fleet, and the fleet you intend

Commander › Assets opens on your fleet and answers where each ship is before you drill into anything.

**A hull you do not own is not in the fleet.** It is its own thing, with no ship id, because
Elite's id is what a ship list is keyed by and a Corsair nobody has bought has none. So
**acquiring the hull is the plan's first step** rather than a precondition sitting outside it:

```text
Corsair, intended — not bought yet
```

**Buying one adopts the plan rather than making you re-point it.** When the journal reports a new
hull of a type you had planned for, Directive 47 binds the plan to it and says so:

```text
That Corsair is yours now, and the plan you had for one is pointed at it.
```

Only when exactly one intended build matches the hull. With two Corsairs planned and one bought,
neither plan is moved.

### What is left to buy

A ship's page has a **To buy** block between the ship's figures and **Plan** while its plan still needs
something bought: the hull, if you do not own it yet, and each planned module that is neither fitted in
its slot nor in module storage. It names three items and counts the rest. **Plot a route to buy them**
plots a route from your system and opens it on Astrometrics › Plan. The page then says how many stops there
are, which one is first and how far it is, with **Open the route** to open it again. The block also gives what the list costs at list price: the hull with its stock fitting, and each planned
module at its own price, with nothing back for the modules they replace. Your balance sits beside the cost, and a third tile says what is
left after buying, or how far short you are. A "(free)" module is searched for by its
standard name, and its price is still that of the free one. The block then says that
the route finds stations selling the standard module and that the free one may not be in stock there. Modules D47 cannot search for, armour
among them, are named in a notice, and the route leaves them out. When nothing on the list can be searched for there
is no button. Items D47 has no price for are named in a notice and left out of the figure, and with one
unpriced the comparison is left out. Opening module storage takes what you have stored off the
list, and until D47 has seen your storage the block says **STORAGE NOT CHECKED**. The mini panel does not
show the block.

### The pictures {#hull-art}

Every card carries a drawing of the hull, and it is a render of Elite's own geometry rather than
artwork somebody drew: the shipyard preview, captured, posed in the game's camera and drawn as
orange lines over a dark hull.

**The small one came with Directive 47.** All forty-eight fit in eleven megabytes, so a fresh
installation has a fleet with pictures on it before anything is downloaded.

**The large ones did not, and there are three of them per hull.** A ship's own page shows the same
drawing at 3840 by 2160 — rendered again at that size rather than blown up, so the lines are the
weight they always were — and opening a ship plays its turntable once through on the card you came
from. The third is the hull's 3D mesh, for the hull viewer. Together those are about 850 MB for the fleet, which is not something to hand a
Commander who flies a Sidewinder. So the first time you open a ship, Directive 47 fetches the three
files for that hull, from a release on the same GitHub repository it updates itself from, and keeps them in
`data/ships`. Each hull is asked for once.

The hull symbol is all that is sent. Not your Commander name, not which ships you own, not where
you are, nothing from your journal.

**One switch, and turning it off puts every picture away.** Commander › Assets › Ships' own settings strip has
**Hull pictures**; off, fleet cards are text only, a ship's own page shows no picture and plays no
turntable, and nothing is fetched — even for a hull whose files are already in `data/ships`. The
files themselves stay on disk; the setting only stops them being shown. Offline behaves the same
way without the setting: nothing new arrives, and the log says why.

**Three sizes, above the picture.** Small is where it opens: on a pane at least 1000 pixels wide, a
column 400 pixels wide sits beside the top of the page, with the picture and, under it, the hull's
figures, and To buy, the plan and the slot table run the full width below it; on a narrower pane the picture takes half the width with the figures beside it. Large is at most
900 pixels wide, with the figures under the picture. The third is Full screen. The size you last chose is the size the next ship opens at.

**Full screen is a picture you can get into.** The wheel zooms where you are pointing,
dragging moves it, a double click fits it again, and Escape puts it back. It stops at one image
pixel to one screen pixel — on a 4K monitor that is the whole ship, and on a 1080p monitor the
canopy fills the screen. Clicking the picture does the same thing.

**A hull with no picture is an ordinary thing.** The card is the card it always was and the page
reads exactly as it did before — the figures on their own, no marks and no gap. This is a picture,
not a viewer: one pose, no orbit, no lighting and no model — anything you can do to a photograph
and nothing you could only do to a mesh.

**The ship you are flying wears a badge.** It used to be an outlined card, which is what every list
everywhere uses for *the row you have selected* — so the fleet opened looking as though Directive
47 had already picked a ship for you. **CURRENT SHIP** on the drawing says the one thing it means.

### The hull viewer on the graphics card {#hull-gpu}

A hull with a mesh is drawn by the processor unless **Hull viewer on the graphics card** is on, in
Commander › Assets › Ships' own settings strip. On, the viewer and its whole-window size are drawn through
OpenGL, multisampled, so a large window turns smoothly. It is off unless you turn it on.

**Best with Elite not running, since the two share the graphics card.** The window already draws
through the graphics card, so this adds work to it rather than starting it. The viewer draws only
while it is being moved; a still viewer costs nothing. The case where the sharing matters is a
whole-window viewer left open while you play.

**With no graphics card path, the processor draws.** Where the window has no GPU interop — software
rendering, or a driver that cannot set the viewer up or loses it — the viewer is drawn by the processor
at the same pose, and the log says why, once per reason per session.

### Owned is derived. Intended is authored.

The same rule your checklist already draws between a line the journal settles and a line a person
does — so it looks like the same rule, because it is one.

### Dropping a build

Drop the plan for a ship you own and whatever it already put on your checklist **stays there**, the material
lines with the engineering lines. You ordered your list around those lines, and silently removing them
makes the history wrong. Drop the
plan for a hull you have not bought and its "(planned)" list on the Checklist tab goes with it.

### Importing a build from the clipboard

Copy a SLEF loadout from an outfitting site, open the build's page and press **Import from
clipboard**. The press is on the page of an owned ship and of an intended hull, and it is a panel
action only: the model has no tool for it and nothing is said aloud. The loadout must be for the
same hull as the build. Where the build already plans slots, d47 asks first, saying how many slots
it plans now, how many the import plans and how many could not be read. **Replace it** replaces the
plan; **Keep this plan** changes nothing.

```csharp
if (mode.ImportLabel(item) is { Length: > 0 } importLabel)
{
    actions.Children.Add(LoadoutPages.Press(importLabel, ImportFromClipboard));
}
```

### Talking through a build

A ship's own page opens with **Talk through this build**. It is answered by the catalog's high model for your provider (Claude Opus 5.6 or GPT-6.3 Astra) at High effort, or by your conversation model when you use a custom endpoint. Type a remark into the field, or say it:

- a question about one slot, such as "why that thruster";
- a critique, such as "is this build any good";
- a goal, such as "make it jump further";
- which ship is best for these roles with this much, such as "which ship is best for exploring and hauling with fifty million".

A question or a critique gets an answer from the figures d47 computes for the plan: jump range, power, shields, hull, damage and cargo, and what the To buy list costs. A goal gets a **proposal** that d47 found for the goal the model read from your remark: the model reads
the goal, d47 searches for the modules, and the model explains the result. Where the remark does not say
how far to take it, d47 asks whether you mean to maximise it at the expense of everything else, to maximise
it without giving up the rest, or any improvement at all; your answer is your next remark. The proposal has one row per slot that would
change, each with the slot's plan now, the plan proposed and a one-line reason, and **Accept** and
**Reject** beside it. Above the rows is what the proposal costs with every change accepted: the
engineer ranks it is locked behind and each material, held against needed.

**Nothing reaches the plan until you accept it.** Accepting a row writes that slot's plan, exactly
as editing the slot yourself would, and the checklist and the gap follow. Rejecting writes nothing.
Neither can be undone from the row; to change your mind, edit the slot or ask again. **Accept all**
and **Reject all** decide every row still open.

If you edit a slot after the proposal was made, its row says **Plan changed since** and can only be
rejected: the proposal was made against a plan that is no longer there, so ask again.

**By voice**, the remark is about the ship open on the Ships page, or the ship you are flying when
no ship's page is open. The reply names at most three modules; the full proposal is on the page.

The exchange is kept for each ship until you press **Clear**, and is forgotten when Directive 47
closes. The goal is held with it, so a later remark such as "a bit more cargo" amends it. Advice comes
from your language model, so it needs one configured. A question or a critique costs one request, and a
goal two: one to read it and one to explain the result.

Asking which ship is best names at most three hulls, best first, each with its cost and the figures for
the roles you named. d47 leaves out hulls you cannot buy: those without a price, early-adoption and
ARX-only hulls you do not own, and hulls behind a navy rank you do not hold. It searches each remaining hull from empty,
pricing every module at full cost with nothing back for stock modules, so a cost is the most it would be;
a hull you already own costs nothing for the hull. A hull is kept only when the hull, its modules and the
5% rebuy reserve fit the amount you named, else your balance. Each role is compared across all the hulls
kept. The answer costs one request, proposes nothing and holds no goal; to plan one of the hulls, say so
next.

<details markdown="1">
<summary>The tool surface, for contributors</summary>

**This capability advertises one tool, and the reason is cost as much as safety.** Every tool a
mode advertises is sent, and billed, on every turn in that mode, whether or not the model uses it.

So the routes that genuinely need a model to understand free English are
[`plan_ship_build`](checklists.md), which writes to the build, and `talk_about_build`, which
proposes and writes nothing. Everything else below is `Protected`: reachable from the panel and
from a phrase, and never from the model.

#### `talk_about_build`

Pass the Commander's remark about a ship's build to the build adviser: a question about a slot, a
request for a critique, a goal such as making it jump further, or which hull best suits roles and a
budget. It answers for the ship open on the Ships page, else the one being flown, and proposes changes
on that ship's page without applying any.

```json
{"type":"object","properties":{"remark":{"type":"string","description":"The Commander\u0027s words."}},"required":["remark"],"additionalProperties":false}
```

The reply is relayed as written, so the three-module limit holds. The proposal is held in
`BuildTalk`, and only `BuildTalk.Accept` writes it, one slot at a time through
`ShipPlanService.Plan`.

#### `get_ship_plans`

Every ship the Commander owns and every hull they intend to buy, with where each one is and how
many slots its build has an opinion about.

```json
{"type":"object","properties":{},"required":[],"additionalProperties":false}
```

Not `get_fleet`, which `JournalCapability` already has and which answers a different question:
that one reports what the journal saw in the racks, and this one reports what the Commander means
to do about it.

#### `promote_ship_plan`

Put a ship's build on the checklist. The Commander's own act: each planned slot becomes a line for
its blueprint and grade, plus a second line when the slot names an experimental effect, plus a line
for each ship material the plan leaves you short of, and the lines are written at once.

```json
{"type":"object","properties":{"ship":{"type":"string","description":"Which ship, by name or hull. Omit for the one the Commander is flying."}},"required":[],"additionalProperties":false}
```

**Promotion is one-to-many.** A slot produces a module line when it names a module, a blueprint
line, and an experimental line when it names an experimental effect. Each carries its slot in its intent,
which is what lets a later revision find them again. Promotion adds no engineer unlock or rank
lines.

#### `standard_a_core_internals`

Plan a ship's core internals to the Standard A-Rating: power plant, thrusters, frame shift drive and power
distributor at A, life support and sensors at D, each at the slot's size and in the family already
planned or fitted. Written at once; armour, the fuel tank and every other slot are left alone.

```json
{"type":"object","properties":{"ship":{"type":"string","description":"Which ship, by name or hull. Omit for the one the Commander is flying."}},"required":[],"additionalProperties":false}
```

#### `standard_engineering`

Plan Standard Engineering on a ship, each at grade 5: Heavy Duty with Deep Plating on the armour,
Dirty Drive Tuning with Drag Drives on the thrusters, and Increased FSD Range with Mass Manager on the
frame shift drive. Written at once, replacing other engineering planned on those three slots; planned
modules and every other slot are left alone.

```json
{"type":"object","properties":{"ship":{"type":"string","description":"Which ship, by name or hull. Omit for the one the Commander is flying."}},"required":[],"additionalProperties":false}
```

#### `drop_ship_plan`

Drop a ship's build. The Commander's own act: not offered to the model, and refused if it asks. For
a hull the Commander does not own, the plan's list on the checklist is removed with it; for an
owned ship, what the plan already put there is kept. An owned ship's page offers the same action as **Clear this plan**, and the page stays on the ship, with nothing planned. A ship the journal shows sold is offered as **Delete this ship**, which also removes what its plan put on the checklist.

```json
{"type":"object","properties":{"ship":{"type":"string","description":"Which ship, by name or hull. Omit for the one the Commander is flying."}},"required":[],"additionalProperties":false}
```

#### The file

```json
{
  "ships": [
    {
      "id": "ship-1",
      "hull": "python",
      "shipId": 12,
      "name": "Bad Idea",
      "slots": [
        {
          "slot": "MainEngines",
          "blueprint": "Dirty Drive Tuning",
          "grade": 5,
          "experimental": "Drag Drives"
        }
      ]
    }
  ]
}
```

`id` is the build's own identity and is **independent of `shipId` from the moment it is created** —
that independence is what there is to rebind when the hull is bought. A build with no `shipId` is
an intended one.

Hand-edited, it takes effect without a restart, and a line the file gets wrong is reported rather
than silently dropped.

</details>
