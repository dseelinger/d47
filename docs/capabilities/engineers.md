---
title: Engineers
group: Knowledge
nav_order: 108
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
<p class="intro">Three steps from locked to a route you can fly.</p>
<section>
<h2><span class="num">1</span> Open Engineers on Commander › Assets and read the directory.</h2>
<p class="say">Open Engineers on Commander › Assets and read the directory.</p>
<p class="expect">The directory is a table. Its Status column gives Ready for Unlock, then Unlocked, then Needs a Referral, and any header re-sorts it.</p>
<svg viewBox="0 0 880 246" role="img" aria-label="The Engineers table">
 <rect x="20" y="16" width="840" height="210" fill="var(--surface-alt)" stroke="var(--border)" stroke-width="2"/>
 <rect x="20" y="16" width="840" height="42" fill="var(--surface)"/>
 <text x="44" y="44" font-size="16" font-weight="700" fill="var(--accent)">Engineers</text>
 <text x="44" y="84" font-size="13" fill="var(--text-muted)">ENGINEER</text>
 <text x="220" y="84" font-size="13" fill="var(--accent)">STATUS ▲</text>
 <text x="420" y="84" font-size="13" fill="var(--text-muted)">MODULES AND GRADES</text>
 <text x="836" y="84" text-anchor="end" font-size="13" fill="var(--text-muted)">DISTANCE</text>
 <text x="44" y="120" font-size="16" fill="var(--text)">Felicity Farseer</text>
 <text x="220" y="120" font-size="14" fill="var(--text)">READY FOR UNLOCK</text>
 <text x="420" y="120" font-size="14" fill="var(--text-muted)">Frame Shift Drive 5 · Sensors 3 …</text>
 <text x="836" y="120" text-anchor="end" font-size="14" fill="var(--text)">131 ly</text>
 <text x="44" y="158" font-size="16" fill="var(--text)">Liz Ryder</text>
 <text x="220" y="158" font-size="14" fill="var(--text)">UNLOCKED AT GRADE 5</text>
 <text x="836" y="158" text-anchor="end" font-size="14" fill="var(--text)">34 ly</text>
 <text x="44" y="196" font-size="16" fill="var(--text-muted)">Marco Qwent</text>
 <text x="220" y="196" font-size="14" fill="var(--text-muted)">NEEDS A REFERRAL</text>
 <text x="836" y="196" text-anchor="end" font-size="14" fill="var(--text)">67 ly</text>
</svg>
</section>
<section>
<h2><span class="num">2</span> Press a name to see what unlocking them takes.</h2>
<p class="say">Press an engineer's name, or say "what is left for Felicity Farseer".</p>
<p class="expect">You hear what is still needed. The engineer's page shows their system and how far away it is.</p>
<svg viewBox="0 0 880 176" role="img" aria-label="The ask row with a question typed into it">
 <rect x="20" y="24" width="840" height="52" fill="var(--surface)" stroke="var(--accent)" stroke-width="2"/>
 <text x="44" y="57" font-size="17" fill="var(--text)">what is left for Felicity Farseer</text>
 <text x="836" y="57" text-anchor="end" font-size="15" fill="var(--text-muted)">Ask</text>
 <text x="20" y="118" font-size="16" fill="var(--text-muted)">Or press the name anywhere it appears — both reach the same page.</text>
 <text x="20" y="152" font-size="16" fill="var(--text-muted)">It says what is still needed; the page shows the system and the distance.</text>
</svg>
</section>
<section>
<h2><span class="num">3</span> Press Route for the order to unlock them in.</h2>
<p class="say">Press Route on the Engineers page.</p>
<p class="expect">Each step is listed with its distance. On an engineer's own page, Add to checklist puts their unmet requirements on your checklist.</p>
<svg viewBox="0 0 880 208" role="img" aria-label="The Route page">
 <rect x="20" y="16" width="840" height="172" fill="var(--surface-alt)" stroke="var(--border)" stroke-width="2"/>
 <rect x="20" y="16" width="840" height="42" fill="var(--surface)"/>
 <text x="44" y="44" font-size="16" font-weight="700" fill="var(--accent)">Route</text>
 <text x="44" y="92" font-size="16" fill="var(--text)">1. Felicity Farseer — Deciat</text>
 <text x="836" y="92" text-anchor="end" font-size="16" fill="var(--text-muted)">48 ly</text>
 <text x="44" y="130" font-size="16" fill="var(--text)">2. The Dweller — Wyrd</text>
 <text x="836" y="130" text-anchor="end" font-size="16" fill="var(--text-muted)">31 ly</text>
 <text x="44" y="184" font-size="15" fill="var(--text-muted)">Add to checklist, on an engineer's page, writes their unmet requirements.</text>
</svg>
</section>
<section>
<h2><span class="num">!</span> The one that stops people.</h2>
<p class="say">Ask for the route again after you change ships.</p>
<p class="expect">The order of stops is recalculated for the jump range of the ship you are in.</p>
<svg viewBox="0 0 880 152" role="img" aria-label="The Route solves for a ship, not for you.">
 <rect x="20" y="20" width="840" height="112" fill="var(--surface)" stroke="var(--danger)" stroke-width="2.5"/>
 <text x="440" y="62" text-anchor="middle" font-size="19" font-weight="800" fill="var(--danger)">The Route solves for a ship, not for you.</text>
 <text x="440" y="100" text-anchor="middle" font-size="16" fill="var(--text)">It uses your current jump range. Swap ships and ask again — the order can change.</text>
</svg>
</section>
</div></div>
</details>

<!--
  The ELI5 band. Editing rules, both about kramdown rather than taste: no blank lines inside
  this block, and never indent a line by four spaces or more — either can end the raw HTML
  span early and leave half a diagram rendered as text.

  This band is also read by the app and drawn in the panel, which adds two rules the general
  help pages do not have. It must stay well-formed XML — no HTML entities beyond the five XML
  ones, so write → and — as themselves. And no text below font-size 14: the big headset panel
  is 19 pixels per degree, so 14 px is about 31 arcminutes of cap height against a 20 arcminute
  floor for text meant to be read (list.md Phase 39).

  Colours are the nine Palette roles and nothing else — see .d47-eli5 in assets/main.scss. In
  the panel those same role names resolve against the Commander's live theme instead.
-->
<details class="d47-band">
<summary>How it works</summary>
<div class="d47-eli5"><div class="d47-frame">
<p class="intro">Who can improve your ship, where they are, and who to go and get next.</p>
<section>
<h2><span class="num">1</span> Two lists.</h2>
<svg viewBox="0 0 880 250" role="img" aria-label="Two lists: the directory, and the Route opened from it">
 <rect x="30" y="30" width="390" height="160" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="225" y="90" text-anchor="middle" font-size="24" font-weight="800" fill="var(--text)">DIRECTORY</text>
 <text x="225" y="126" text-anchor="middle" font-size="16" fill="var(--text-muted)">everybody — all 38 of them</text>
 <text x="225" y="156" text-anchor="middle" font-size="16" fill="var(--text-muted)">reachable first, then most work</text>
 <rect x="460" y="30" width="390" height="160" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="655" y="90" text-anchor="middle" font-size="24" font-weight="800" fill="var(--text)">ROUTE</text>
 <text x="655" y="126" text-anchor="middle" font-size="16" fill="var(--text-muted)">who to unlock next</text>
 <text x="655" y="156" text-anchor="middle" font-size="16" fill="var(--text-muted)">worked out for you</text>
 <text x="440" y="226" text-anchor="middle" font-size="16" fill="var(--text-muted)">Press any name, anywhere, to open that engineer.</text>
</svg>
</section>
<section>
<h2><span class="num">2</span> The Status column sorts by what you can do today.</h2>
<svg viewBox="0 0 880 300" role="img" aria-label="Status column: reachable now, already yours, behind somebody else">
 <rect x="40" y="24" width="800" height="68" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="72" y="66" font-size="21" font-weight="800" fill="var(--accent)">READY FOR UNLOCK</text>
 <text x="808" y="66" text-anchor="end" font-size="16" fill="var(--text-muted)">nothing standing in your way</text>
 <rect x="40" y="110" width="800" height="68" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="72" y="152" font-size="21" font-weight="800" fill="var(--text)">UNLOCKED AT GRADE 3</text>
 <text x="808" y="152" text-anchor="end" font-size="16" fill="var(--text-muted)">grade from your journal</text>
 <rect x="40" y="196" width="800" height="68" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="72" y="238" font-size="21" font-weight="800" fill="var(--text-muted)">NEEDS A REFERRAL</text>
 <text x="808" y="238" text-anchor="end" font-size="16" fill="var(--text-muted)">somebody else has to introduce them</text>
 <text x="440" y="290" text-anchor="middle" font-size="16" fill="var(--text-muted)">Each engineer has one status; press a header to re-sort.</text>
</svg>
</section>
<section>
<h2><span class="num">3</span> Most of them are behind somebody else.</h2>
<svg viewBox="0 0 880 262" role="img" aria-label="Twenty-seven of thirty-eight engineers are reached through another engineer">
 <text x="440" y="56" text-anchor="middle" font-size="32" font-weight="800" fill="var(--accent)">27 of the 38</text>
 <text x="440" y="88" text-anchor="middle" font-size="17" fill="var(--text-muted)">are reached through somebody else</text>
 <rect x="40" y="120" width="230" height="86" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="155" y="172" text-anchor="middle" font-size="22" font-weight="800" fill="var(--text)">YOU</text>
 <line x1="282" y1="163" x2="302" y2="163" stroke="var(--accent-muted)" stroke-width="3" stroke-linecap="butt"/>
 <polygon points="316,163 300,155 300,171" fill="var(--accent-muted)"/>
 <rect x="325" y="120" width="230" height="86" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="440" y="158" text-anchor="middle" font-size="18" font-weight="700" fill="var(--text)">SELENE JEAN</text>
 <text x="440" y="186" text-anchor="middle" font-size="16" fill="var(--accent)">reach grade 3 with her</text>
 <line x1="567" y1="163" x2="587" y2="163" stroke="var(--accent-muted)" stroke-width="3" stroke-linecap="butt"/>
 <polygon points="601,163 585,155 585,171" fill="var(--accent-muted)"/>
 <rect x="610" y="120" width="230" height="86" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="725" y="158" text-anchor="middle" font-size="18" font-weight="700" fill="var(--text)">BILL TURNER</text>
 <text x="725" y="186" text-anchor="middle" font-size="16" fill="var(--text-muted)">then he invites you</text>
 <text x="440" y="248" text-anchor="middle" font-size="16" fill="var(--text-muted)">D47 tells you how far along that path you already are.</text>
</svg>
</section>
<section>
<h2><span class="num">4</span> The Route picks the one unlock that helps most.</h2>
<svg viewBox="0 0 880 290" role="img" aria-label="The solver takes your planned modifications and names the unlock that is easiest to reach and does the most per jump">
 <text x="30" y="40" font-size="15" font-weight="700" fill="var(--text-muted)">WHAT YOU PLANNED</text>
 <rect x="30" y="56" width="250" height="52" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="155" y="88" text-anchor="middle" font-size="16" fill="var(--text)">Dirty Drive Tuning</text>
 <rect x="30" y="118" width="250" height="52" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="155" y="150" text-anchor="middle" font-size="16" fill="var(--text)">Increased FSD Range</text>
 <rect x="30" y="180" width="250" height="52" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="155" y="212" text-anchor="middle" font-size="16" fill="var(--text)">Long Range Sensors</text>
 <line x1="292" y1="144" x2="308" y2="144" stroke="var(--accent-muted)" stroke-width="3" stroke-linecap="butt"/>
 <polygon points="322,144 306,136 306,152" fill="var(--accent-muted)"/>
 <rect x="332" y="86" width="228" height="116" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="446" y="130" text-anchor="middle" font-size="20" font-weight="800" fill="var(--accent)">ROUTE</text>
 <text x="446" y="160" text-anchor="middle" font-size="16" fill="var(--text-muted)">which single unlock</text>
 <text x="446" y="184" text-anchor="middle" font-size="16" fill="var(--text-muted)">does the most per jump?</text>
 <line x1="572" y1="144" x2="588" y2="144" stroke="var(--accent-muted)" stroke-width="3" stroke-linecap="butt"/>
 <polygon points="602,144 586,136 586,152" fill="var(--accent-muted)"/>
 <rect x="612" y="86" width="238" height="116" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="731" y="126" text-anchor="middle" font-size="18" font-weight="700" fill="var(--text)">PROFESSOR PALIN</text>
 <text x="731" y="154" text-anchor="middle" font-size="16" fill="var(--text-muted)">3 steps, about 3 jumps</text>
 <text x="731" y="182" text-anchor="middle" font-size="16" fill="var(--accent)">covers 2 of the 3</text>
 <text x="440" y="252" text-anchor="middle" font-size="16" fill="var(--text-muted)">Easiest to reach first, then the most planned jobs per jump.</text>
 <text x="440" y="278" text-anchor="middle" font-size="16" fill="var(--text-muted)">Counted in jumps, at your ship's range, from where you are standing.</text>
</svg>
<p class="body">Route counts each unlock in jumps at your ship's range, then ranks by planned jobs covered per jump. It shows every step, and the summary line reads <code>3 steps, 84 ly, about 3 jumps, and 2 planned jobs covered.</code></p>
</section>
</div></div>
</details>

<div class="d47-eli5"><div class="d47-frame">
<div class="next">
<div class="next-title">Where to go next</div>
<div class="cards">
<a class="card" href="engineering.html"><span class="ct">Engineering →</span><span class="cd">The blueprints themselves, and what each grade costs.</span></a>
<a class="card" href="ships.html"><span class="ct">Ships →</span><span class="cd">Where a plan is made, which is what the Route is solving for.</span></a>
<a class="card" href="checklists.html"><span class="ct">Checklists →</span><span class="cd">Where an engineer's unmet requirements land when you add them.</span></a>
</div>
</div>
</div></div>

## The details

Where each engineer is, what they grade, how far along you are with them, and who to go and get
next.

> "which engineers have I unlocked"
> "who grades frame shift drives"
> "where is Felicity Farseer"
> "who should I unlock next"

Nothing here touches the network. Two halves that only mean something together: a shipped
**directory** — who works where and modifies what — and your **standing**, folded from your own
journal.

"Who grades frame shift drives" has one answer for everybody. "Who can grade *mine*" has one
answer for you, and it is the question people are actually asking, so both answers arrive
together.

### Where you stand

```text
1 engineer unlocked of 38 that exist.

  Felicity Farseer — grade 5, at Farseer Inc in Deciat

Invited and not yet unlocked: Elvira Martuuk.

Heard of, no invitation yet: The Dweller.

Not met at all: Baltanos, Bill Turner, Broo Tarquin, ...
```

Four buckets that account for everybody. Unlocked ones are listed highest grade first, because the
grade is what decides who is worth flying to; an alphabetical list makes you work that out
yourself.

### Who grades what

```text
5 engineers grade Thrusters, best first:
  Chloe Sedesi — to grade 5, at Cinder Dock in Shenve; not met, reached through Marco Qwent
  Mel Brandon — to grade 5, at The Brig in Luchtaine; not met, reached through Elvira Martuuk
  Professor Palin — to grade 5, at Abel Laboratory in Arque; not met, reached through Marco Qwent
  Felicity Farseer — to grade 3, at Farseer Inc in Deciat; unlocked at grade 5, 40% to the next
  Elvira Martuuk — to grade 2, at Long Sight Base in Khun; invited, not yet unlocked
```

Best grade first, with your own standing beside each one. The best engineer for a job and the best
one *you can reach today* are frequently not the same person, and an answer that only gave you the
first would send you somewhere you cannot go.

The ones you have not met carry the next step rather than a dead end, which turns a list of people
you cannot use into a list of paths you can start.

### One engineer

```text
Felicity Farseer works out of Farseer Inc in Deciat, on 6 A.
Grades: Frame Shift Drive to 5, Sensors to 3, Surface Scanner to 3, Thrusters to 3, ...
Nobody has to recommend them — public data sources.
Earning the invitation: Gain exploration rank Scout or higher.
Their invitation asks for Meta-alloys ×1.
The Commander has them unlocked at grade 5, 40% to the next.
```

"Nobody has to recommend them" is said out loud rather than left silent. Eleven engineers need
nobody, and for those eleven that *is* the answer — silence reads as a missing referral rather than
as an absent one.

An answer about one engineer also opens that engineer's page on the panel and in the headset,
whatever they were showing. `find_engineer` does this when it settled on one engineer, by name or as
the only one in a system, and `get_engineer_prerequisites` does it for the engineer named. A list of
engineers, or a name d47 does not know, leaves the panel where it was. A surface holding a chooser
open does not move.

### The chain of unlocks

```text
Bill Turner works out of Turner Metallics Inc in Alioth, on 4 A.
Grades: Plasma Accelerator to 5, Sensors to 5, Surface Scanner to 5, Auto Field-Maintenance Unit to 3, ...
Reached through Selene Jean at grade 3.
The Commander is grade 2 with Selene Jean, and the referral needs grade 3, plus roughly half the bar to the grade after it. Rank rises by working with them, and it compounds: every rank you gain makes each later craft count for more.
Earning the invitation: Gain Friendly status with Alliance. You will also need Allied status with Alioth Independents to get a permit to access the Alioth starsystem.
Their invitation asks for Bromellite ×50.
The Commander has not met them.
```

**27 of the 38 engineers are reached through somebody else**, and the middle two lines are the point
of the whole feature: who introduces them, and how far along that path you already are. The "roughly
half the bar" is stated in words because that is how
both sources state it and nobody published it as a number.

Several referrers mean **any** of them, not all — reading three names as three requirements would
describe a wall where there is a door:

```text
Yi Shen works out of Eidolon Hold in Einheriar, on 1 A.
I have no record of what they modify.
Reached through any of Baltanos, Eleanor Bresa or Rosa Dayette.
On-foot engineers have no grade; unlocking the referrer is the referral.
Earning the invitation: Complete referral tasks for Baltanos, Eleanor Bresa and Rosa Dayette.
The Commander has not met Baltanos, Eleanor Bresa or Rosa Dayette.
```

And a referral with no grade says so. The whole Odyssey chain states one nowhere, because those
engineers unlock on a count of modifications instead; filling in the ship chain's grade 3 there would
be a requirement Directive 47 invented.

### The chain has a source, and it did not always

This page used to say the referral graph was unobtainable — that no permissive machine-readable
source carried it, and that writing it from memory would be the invented game data every table here
exists to avoid. **The first half was a correct measurement of three files and a wrong claim about
the world.** FDevIDs, coriolis-data and EDEngineer's ship rows genuinely do not carry it; EDDiscovery's
`EliteDangerousCore` (Apache-2.0) does, and names both the referring engineer and the grade needed
with them.

The two sources that have it agree on 37 of 38. The conflict is Bill Turner, whom EDDiscovery files
as common knowledge and the wiki as learned from Selene Jean, and one Commander's journal settles it
in the wiki's favour: the invitation lands eleven seconds after Selene Jean reaches rank 3 and before
she reaches rank 4, which is precisely the documented threshold. That override is written into the
generator and asserted by a test, so it cannot silently stop applying.

**The observed half still comes first where the two meet.** An engineer who has invited you *is* a
referral that has already happened, and no table can be more right about that than your own journal.

### The Engineers page

The last page of Commander › Assets. The directory is everybody in one table, ordered by what you
can act on today; every header but Portrait sorts it, and the column widths can be dragged and are
remembered. Columns are added, moved and removed with COLUMNS; System, Station and Referred by can be added. **FILTER**, then MODULES AND GRADES,
shows only the engineers who modify the modules you tick. Each row shows the engineer's portrait, and pressing it shows the whole picture full size. A cell that does not fit ends in an ellipsis and shows its whole value in a tooltip.
In the headset the same table has no grips or tooltips and shows 25 rows a page. Its **Route** button opens the solver as a level beside it, and Back returns to the
directory. Drilling a directory row opens the one engineer behind it. The search box filters on
the name, the system and what they grade.

#### Who can I go and get

```text
9 of 38 unlocked. 16 in progress. 13 not started.

Engineer          Status               Modules and grades               Planned  Opens            Distance
Felicity Farseer  READY FOR UNLOCK     Frame Shift Drive 5 · Sensors 3 …      1                    131 ly
Elvira Martuuk    READY FOR UNLOCK     Sensors 5 · Thrusters 5 …                                   182 ly
Liz Ryder         UNLOCKED AT GRADE 5  Power Plant 5 · Thrusters 5 …                                34 ly
Marco Qwent       NEEDS A REFERRAL     Frame Shift Drive 3 …                   Grade 3 opens …      67 ly
```

The Status column, ascending, is the default order — **within reach, then already yours, then
behind somebody else** — rather than alphabetical, because the question is nearly always *who can
I go and get*. A header press sorts by that column, a second press reverses it, and a third
returns to the default order.

The line at the top counts the game's own three states — unlocked, in progress (known about or
invited), not started — against the whole directory. It does not distinguish a plan blocked on an
engineer from one blocked on materials; the gap analysis on Commander › Assets cannot tell the two
apart either.

One pane rather than two: a row holds the name, status, every module they modify with its top
grade, what is planned, who they open and how far they are.

#### How do I get everything my plans need

```text
Felicity Farseer — 1 step, 131 ly, about 5 jumps, and 1 planned job covered.
  Felicity Farseer at Farseer Inc in Deciat — 131 ly, about 5 jumps
      first: Gain exploration rank Scout or higher.
      hand over: Meta-alloys ×1
      grade 3 with them is rank you still have to earn
      covers: grade 3 Increased FSD Range

Professor Palin — 3 steps, 466 ly, about 18 jumps, and 1 planned job covered.
  Elvira Martuuk at Long Sight Base in Khun — 182 ly, about 7 jumps
      first: Attain a maximum distance from your career start location of at least 300 light years.
      hand over: Soontill Relics ×3
  Marco Qwent at Qwent Research Base in Sirius — 186 ly, about 7 jumps
      first: Gain invitation from Sirius Corporation.
      hand over: Modular Terminals ×25
  Professor Palin at Abel Laboratory in Arque — 98 ly, about 4 jumps
      first: Attain a maximum distance from your career start location of at least 5,000 light years.
      hand over: Sensor Fragment ×25
      covers: grade 5 Dirty Drive Tuning
```

**A solver rather than a display.** Walking one engineer's referral chain is exact and cheap, and it
answers the wrong question — a blueprint usually lists several engineers, and one unlock covers many
plans. Marsha Hicks crafts multi-cannons, cannons, fragment cannons, fuel scoops, refineries and four
limpet controllers, all at grade 5. So the best next unlock is the one that satisfies the most of
what you have planned, not the shortest chain.

**Effort first.** Each candidate gets a tier from the hardest stop in its chain: 0 when every stop
is travel and rolling (already invited, already unlocked with rank to earn, or every requirement met
and the hand-over aboard), 1 when a hand-over is still to gather, 2 when an invitation requirement is
not met or cannot be read. A lower tier always ranks first. A commodity or material hand-over counts
as held when the hold or the material lockers carry enough, plus what has already been handed over;
an on-foot tribute counts as held when your suit locker carries enough; bonds and bounty vouchers
cannot be read, so they count as still to gather.

**Then value per jump.** Work is counted in jobs — one blueprint at one grade on one module kind —
so grade 5 Long Range on twenty multi-cannons is one job over twenty slots:

```text
V = J + log2(1 + S) + B

J = distinct jobs freed
S = slots freed
B = for each build, the jobs freed there over the jobs still blocked there
```

The score is `V / (1 + jumps)`, or light years where no jump range is known. Distance converts at the
range of the ship you are actually flying, and each stop carries its own leg, so a long chain of
short hops and one long haul are compared on the same scale. **Colonia needs no rule of its own**:
22,000 light years is hundreds of jumps, and because the distance is measured from where you are
standing, being in Colonia flips it automatically.

**One at a time.** The best candidate is taken, what it frees leaves the outstanding set, and the
rest are valued again. Two engineers who roll the same job do not both get credit for it; the one
ranked lower lists only what nobody above it covers, and one left covering nothing joins the
candidates that cover nothing, ranked by tier and then distance.

The whole working is on the page: a ranking nobody can inspect is an oracle, and when it is wrong —
or when you would rather go somewhere else — you cannot tell a bad answer from a bug.

### Distance is arithmetic, and that is deliberate

The coordinates ship in `Engineers.tsv`, generated rather than hand-written. Distance is computed
from them on the machine; a network lookup for it would make ranking thirty-eight people through one every
time a plan changes is a tab that is useless in flight and unusable offline.

Your own position comes out of the journal: `Location`, `FSDJump` and `CarrierJump` each carry a
`StarPos`, and across a 912-journal corpus all three carried one every time, 9,332 of 9,332. Nothing
else does — so docking, which names your system and states no position, deliberately leaves it alone
rather than making it unknown the moment you land.

Where either end is unknown the answer is "distance unknown" rather than zero. Zero would sort an
engineer nobody can place to the top of a list whose entire subject is who is nearest.

### Tools

`get_engineer_route` is `Protected`: reachable from the panel and from a phrase, never from the
model. Cost rather than safety is the reason — the advertised tool surface is re-billed on every
turn and the largest profile sat at 39,639 bytes against a 40,000 ceiling. Nothing is lost by it:
"who should I unlock next" is a fixed question with no free-text argument in it, which is exactly
the shape the keyword router handles with no round trip at all.

#### `get_engineer_progress`

```json
{"type":"object","properties":{},"required":[],"additionalProperties":false}
```

#### `get_engineer_unlock_requirements`

Every engineer's chain in one call, for a question that spans them — who needs a given material,
who asks for a rank, who is closest to unlocked. `find_engineer` and `get_engineer_prerequisites`
each answer for one engineer; this is the one that reads all 38 at once.

```text
38 engineers.

Chloe Sedesi — known
  Referred by: Marco Qwent. — not met
  Meeting: Attain a maximum distance from your career start location of at least 5,000 light years. — undetermined
  Unlock: Provide 25 units of Sensor Fragments. — undetermined

Professor Palin — known
  Referred by: Marco Qwent. — not met
  Meeting: Attain a maximum distance from your career start location of at least 5,000 light years. — undetermined
  Unlock: Provide 25 units of Sensor Fragments. — undetermined
```

Both need Sensor Fragments, and both name the quantity — 25 — in the unlock line, whether or not
the test behind it parsed cleanly. With no journal loaded a referral reads not met and every
other criterion reads undetermined, rather than the tool refusing to answer.

```json
{"type":"object","properties":{},"required":[],"additionalProperties":false}
```

#### `find_engineer`

Say *"engineer in this system"*, *"who's the engineer here"* or *"which engineer is here"* to ask
about the Commander's own system without naming it.

```json
{"type":"object","properties":{"engineer":{"type":"string","description":"An engineer by name \u2014 for example \u0022Farseer\u0022 or \u0022Hera Tani\u0022."},"grades":{"type":"string","description":"A kind of module to find engineers for \u2014 for example \u0022Frame Shift Drive\u0022, \u0022Thrusters\u0022 or \u0022Shield Generator\u0022."},"system":{"type":"string","description":"A system to find the engineer based there, by name \u2014 the Commander\u0027s current system when left out."}},"required":[],"additionalProperties":false}
```

#### `get_engineer_prerequisites`

Say *"what is left for Liz Ryder"*, *"what's left for Liz Ryder"* or *"what does Liz Ryder still
need"* — one set of phrases per engineer, generated at startup so every name in the directory
routes without the model. An unlocked engineer answers that nothing is left.

```json
{"type":"object","properties":{"engineer":{"type":"string","description":"An engineer by name \u2014 for example \u0022Farseer\u0022 or \u0022Hera Tani\u0022."}},"required":["engineer"],"additionalProperties":false}
```

#### `get_engineer_route`

Say *"who should I unlock next"*, *"what is the fastest way in"* or *"which engineer next"*.

```json
{"type":"object","properties":{},"required":[],"additionalProperties":false}
```

### Notes for anyone reading the code

`tools/gen-engineers.py` builds the directory from four sources, each the authority on exactly
one thing:

- **EDCD/FDevIDs** `engineers.csv` is the identity — the engineer id the journal writes, the name,
  the id64 of the system and the market id of the base. It names neither place.
- **spansh.co.uk** turns those two ids into names, at *generation* time. That one network call per
  engineer is made in the tool precisely so that asking "where is Farseer" at the controls reaches
  nothing at all. The same record carries the system's coordinates, so the ranking costs no call
  the tool was not already making.
- **msarilar/EDEngineer** (MIT) `blueprints.json` is what they grade: every blueprint names the
  engineers who offer it and the grade it reaches.
- **EDDiscovery/EliteDangerousCore** (Apache-2.0) is the chain and the prose around it — who refers
  whom and at what grade, the body the base orbits, and how each is discovered and met. Parsed out
  of C# source rather than read from data, so the generator asserts a hard count of 38 rows and
  fails the run outright if that shape changes.

A speciality's grade is **0 where the source states none**, which is every Odyssey suit and weapon
row — those blueprints are ungraded in the game rather than missing a figure. Zero is not a grade
and is never spoken as one.

The join needs a name that two sources agree on. The id list writes `Tod 'The Blaster' McQuinn` and
the blueprint list writes `Tod McQuinn`; without normalising the quoted nickname away his entire
speciality list is silently lost, which reads as an engineer who grades nothing. The same rule
works at runtime, so asking for "Tod McQuinn" finds him.

`EngineerProgress` **comes in two shapes and they mean different things.** At startup Elite writes
one carrying an `Engineers` array — a complete snapshot — and during play it writes one naming a
single engineer whose standing just changed. Treating the second as a snapshot would wipe the other
thirty-seven the first time somebody ranked up; treating the first as a delta would keep an
engineer you no longer have. So the array replaces and the single merges, which is the same
distinction the materials inventory draws. When a session has no startup snapshot, the last earlier
one stands in for it.

Standings are keyed by engineer id rather than by name. A name is a string two sources can spell
differently; an id is not.

**Coordinates are agreed by two sources and checked against a third.** spansh states them and
EDDiscovery states them, both exactly, on Elite's 1/32 ly grid — so a difference wider than one grid
step is not rounding, and the generator refuses to write the table at all rather than ship a distance
nobody can check. Run it with `--corpus` and Frontier's own `StarPos` becomes a third opinion
wherever you have been there; the shipped table had all 38 placed and 31 of them confirmed that way.

**Several referrers mean any of them, and one row argues with that.** Yi Shen's own meeting text
reads "Complete referral tasks for Baltanos, Eleanor Bresa and Rosa Dayette" — three requirements
rather than a choice of three. The directory has read it as a choice since the chain arrived and the
solver keeps that reading; what it does about it is name the referrer it picked and print the meeting
text underneath, so you read Frontier's sentence rather than only Directive 47's count of it. That is
the whole reason a ranking has to show its work.

**Who can craft a thing is read per grade**, because the blueprint table states it per grade: six
engineers offer Increased FSD Range at grade 3 and three of them at grade 5. Deriving the list from
an engineer's top grade instead would send you to Professor Palin for a grade 5 drive he does not
craft. The directory's own speciality lists are unioned in beside it, and that half is not
redundant — the four Colonia on-foot engineers have no rows in the blueprint table at all, so reading
it alone tells a Colonia Commander that nobody within twenty-two thousand light years can do the
thing three people next door do.

Yi Shen has a location and no blueprint data. The entry is kept, and the answer says "I have no
record of what they modify" rather
than implying they do nothing. Dropping the entry would have Directive 47 deny that a real person
exists.
