---
title: Checklists
group: Knowledge
nav_order: 111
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
<p class="intro">Three steps to one list that follows you around.</p>
<section>
<h2><span class="num">1</span> Put something on it, out loud or on the tab.</h2>
<p class="say">Press ADD A LINE on the Checklist page and type the line, such as buy a fuel scoop.</p>
<p class="expect">The line appears on your own list; routes, engineering plans and goals add their own lines too.</p>
<svg viewBox="0 0 880 176" role="img" aria-label="The ask row with something being added to the checklist">
 <rect x="20" y="24" width="840" height="52" fill="var(--surface)" stroke="var(--accent)" stroke-width="2"/>
 <text x="44" y="57" font-size="17" fill="var(--text)">buy a fuel scoop</text>
 <text x="836" y="57" text-anchor="end" font-size="15" fill="var(--text-muted)">Add a line</text>
 <text x="20" y="118" font-size="16" fill="var(--text-muted)">Open Checklist on the Commander tab, press ADD A LINE and type it in.</text>
 <text x="20" y="152" font-size="16" fill="var(--text-muted)">Routes, engineering plans and goals land here on their own.</text>
</svg>
</section>
<section>
<h2><span class="num">2</span> Tick things off, by box or by saying so.</h2>
<p class="say">Tick the line's completed box, or say "mark buy a fuel scoop as done" and answer yes.</p>
<p class="expect">The item shows as done and the next stop becomes the current one.</p>
<svg viewBox="0 0 880 232" role="img" aria-label="The checklist page, with items in three groups and one of them ticked">
 <rect x="20" y="16" width="840" height="200" fill="var(--surface-alt)" stroke="var(--border)" stroke-width="2"/>
 <text x="44" y="52" font-size="15" font-weight="700" fill="var(--text-muted)">HERE</text>
 <rect x="44" y="66" width="22" height="22" fill="var(--accent)"/>
 <text x="84" y="84" font-size="16" fill="var(--text)">buy a fuel scoop</text>
 <text x="836" y="84" text-anchor="end" font-size="15" fill="var(--text-muted)">done</text>
 <text x="44" y="128" font-size="15" font-weight="700" fill="var(--text-muted)">NEXT STOP</text>
 <rect x="44" y="142" width="22" height="22" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="84" y="160" font-size="16" fill="var(--text)">grade 3 dirty drive at Farseer</text>
 <text x="44" y="200" font-size="15" fill="var(--text-muted)">Tick its box, or say "mark buy a fuel scoop as done".</text>
</svg>
</section>
<section>
<h2><span class="num">!</span> The one that stops people.</h2>
<p class="say">Say "remove buy a fuel scoop" and answer yes, or press Delete on a line.</p>
<p class="expect">The line goes once you accept; until then a ticked line stays so you can see what you did.</p>
<svg viewBox="0 0 880 152" role="img" aria-label="Finishing an item is not removing it, so a finished item stays on the list">
 <rect x="20" y="20" width="840" height="112" fill="var(--surface)" stroke="var(--danger)" stroke-width="2.5"/>
 <text x="440" y="62" text-anchor="middle" font-size="19" font-weight="800" fill="var(--danger)">Ticking is not deleting.</text>
 <text x="440" y="100" text-anchor="middle" font-size="16" fill="var(--text)">A finished item stays, so you can see what you did. Say "remove buy a fuel scoop" to take it off.</text>
</svg>
</section>
</div></div>
</details>

<!--
  The ELI5 band. Rules, in the comment on engineers.md at length: no blank lines inside this
  block, never four spaces of indent, well-formed XML with no HTML entities, and no text below
  font-size 14. Colours are the nine Palette roles and nothing else.
-->
<details class="d47-band">
<summary>How it works</summary>
<div class="d47-eli5"><div class="d47-frame">
<p class="intro">One list of everything you are working on, and one place it can be changed.</p>
<section>
<h2><span class="num">1</span> Everything lands in one list.</h2>
<svg viewBox="0 0 880 280" role="img" aria-label="Your own lines, your ship builds and your construction sites all arrive in a single list">
 <rect x="20" y="20" width="300" height="64" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="170" y="59" text-anchor="middle" font-size="17" fill="var(--text)">the lines you write</text>
 <rect x="20" y="104" width="300" height="64" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="170" y="143" text-anchor="middle" font-size="17" fill="var(--text)">your ship builds</text>
 <rect x="20" y="188" width="300" height="64" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="170" y="227" text-anchor="middle" font-size="17" fill="var(--text)">your construction sites</text>
 <line x1="332" y1="52" x2="408" y2="52" stroke="var(--accent-muted)" stroke-width="3" stroke-linecap="butt"/>
 <polygon points="422,52 406,44 406,60" fill="var(--accent-muted)"/>
 <line x1="332" y1="136" x2="408" y2="136" stroke="var(--accent-muted)" stroke-width="3" stroke-linecap="butt"/>
 <polygon points="422,136 406,128 406,144" fill="var(--accent-muted)"/>
 <line x1="332" y1="220" x2="408" y2="220" stroke="var(--accent-muted)" stroke-width="3" stroke-linecap="butt"/>
 <polygon points="422,220 406,212 406,228" fill="var(--accent-muted)"/>
 <rect x="440" y="20" width="400" height="232" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="640" y="126" text-anchor="middle" font-size="30" font-weight="800" fill="var(--text)">ONE LIST</text>
 <text x="640" y="162" text-anchor="middle" font-size="16" fill="var(--text-muted)">grouped by everywhere, this ship, this system</text>
 <text x="440" y="274" text-anchor="middle" font-size="16" fill="var(--text-muted)">Because “what am I working on” should have exactly one answer.</text>
</svg>
</section>
<section>
<h2><span class="num">2</span> Two kinds of line, and you never pick which.</h2>
<svg viewBox="0 0 880 300" role="img" aria-label="Authored items you tick yourself, and derived items D47 works out from your journal">
 <rect x="20" y="20" width="410" height="222" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="225" y="66" text-anchor="middle" font-size="23" font-weight="800" fill="var(--text)">AUTHORED</text>
 <text x="225" y="96" text-anchor="middle" font-size="16" fill="var(--text-muted)">a sentence you wrote</text>
 <rect x="60" y="118" width="330" height="46" fill="var(--surface-alt)" stroke="var(--border)" stroke-width="2"/>
 <text x="225" y="148" text-anchor="middle" font-size="17" fill="var(--text)">buy limpets</text>
 <path d="M92 202 L106 216 L132 188" fill="none" stroke="var(--accent)" stroke-width="4" stroke-linecap="butt"/>
 <text x="150" y="209" font-size="17" fill="var(--text)">you tick it</text>
 <rect x="450" y="20" width="410" height="222" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="655" y="66" text-anchor="middle" font-size="23" font-weight="800" fill="var(--text)">DERIVED</text>
 <text x="655" y="96" text-anchor="middle" font-size="16" fill="var(--text-muted)">worked out from your journal</text>
 <rect x="490" y="118" width="330" height="46" fill="var(--surface-alt)" stroke="var(--border)" stroke-width="2"/>
 <text x="655" y="148" text-anchor="middle" font-size="17" fill="var(--text)">grade 5 dirty drives</text>
 <line x1="524" y1="190" x2="552" y2="216" stroke="var(--danger)" stroke-width="4" stroke-linecap="butt"/>
 <line x1="552" y1="190" x2="524" y2="216" stroke="var(--danger)" stroke-width="4" stroke-linecap="butt"/>
 <text x="574" y="209" font-size="17" fill="var(--text)">it ticks itself — and can untick</text>
 <text x="440" y="284" text-anchor="middle" font-size="16" fill="var(--text-muted)">Which one it is depends on where the line came from, never on a choice you make.</text>
</svg>
</section>
<section>
<h2><span class="num">3</span> Finishing something does not remove it.</h2>
<svg viewBox="0 0 880 300" role="img" aria-label="Open items above the line, finished items kept below it">
 <rect x="40" y="20" width="800" height="110" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="76" y="62" font-size="21" font-weight="800" fill="var(--accent)">STILL OPEN — 6</text>
 <text x="76" y="98" font-size="16" fill="var(--text-muted)">what you are actually working on</text>
 <rect x="40" y="146" width="800" height="110" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="76" y="188" font-size="21" font-weight="800" fill="var(--text-muted)">FINISHED — 40</text>
 <text x="76" y="224" font-size="16" fill="var(--text-muted)">still here, ticked, below the line</text>
 <text x="806" y="188" text-anchor="end" font-size="16" fill="var(--text)">seeing how far you have come</text>
 <text x="806" y="224" text-anchor="end" font-size="16" fill="var(--text-muted)">is most of the point</text>
 <text x="440" y="288" text-anchor="middle" font-size="16" fill="var(--text-muted)">Deleting is a different act — that one is changing your mind.</text>
</svg>
</section>
<section>
<h2><span class="num">4</span> D47 proposes. You commit.</h2>
<svg viewBox="0 0 880 340" role="img" aria-label="D47 writes proposals to its own file and only you can move something into the real list">
 <rect x="30" y="30" width="190" height="88" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <circle cx="125" cy="66" r="17" fill="none" stroke="var(--accent)" stroke-width="2.5"/>
 <circle cx="125" cy="66" r="5" fill="var(--accent)"/>
 <text x="125" y="104" text-anchor="middle" font-size="18" font-weight="700" fill="var(--text)">D47</text>
 <line x1="232" y1="74" x2="258" y2="74" stroke="var(--accent-muted)" stroke-width="3" stroke-linecap="butt"/>
 <polygon points="272,74 256,66 256,82" fill="var(--accent-muted)"/>
 <rect x="286" y="30" width="330" height="88" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="451" y="66" text-anchor="middle" font-size="17" font-weight="700" fill="var(--text)">checklist-proposals.json</text>
 <text x="451" y="94" text-anchor="middle" font-size="15" fill="var(--text-muted)">a suggestion — nothing has moved</text>
 <line x1="451" y1="128" x2="451" y2="168" stroke="var(--accent)" stroke-width="3" stroke-linecap="butt"/>
 <polygon points="451,182 443,166 459,166" fill="var(--accent)"/>
 <text x="475" y="160" font-size="17" font-weight="700" fill="var(--accent)">you accept</text>
 <rect x="30" y="190" width="190" height="88" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <circle cx="125" cy="216" r="12" fill="var(--text-muted)"/>
 <path d="M106 248 Q125 228 144 248 Z" fill="var(--text-muted)"/>
 <text x="125" y="270" text-anchor="middle" font-size="18" font-weight="700" fill="var(--text)">YOU</text>
 <line x1="232" y1="234" x2="258" y2="234" stroke="var(--accent-muted)" stroke-width="3" stroke-linecap="butt"/>
 <polygon points="272,234 256,226 256,242" fill="var(--accent-muted)"/>
 <rect x="286" y="190" width="330" height="88" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="451" y="226" text-anchor="middle" font-size="17" font-weight="700" fill="var(--text)">checklist.json</text>
 <text x="451" y="254" text-anchor="middle" font-size="15" fill="var(--text-muted)">your actual list</text>
 <text x="650" y="134" font-size="17" font-weight="700" fill="var(--accent)">Accepting is</text>
 <text x="650" y="160" font-size="17" font-weight="700" fill="var(--accent)">unreachable</text>
 <text x="650" y="186" font-size="17" font-weight="700" fill="var(--accent)">from the AI.</text>
 <text x="440" y="308" text-anchor="middle" font-size="16" fill="var(--text-muted)">Your journal and your comms panel are text D47 did not write, and anything it can call,</text>
 <text x="440" y="330" text-anchor="middle" font-size="16" fill="var(--text-muted)">a hostile message can try to call. The worst that reaches you is a proposal you decline.</text>
</svg>
</section>
</div></div>
</details>

<div class="d47-eli5"><div class="d47-frame">
<div class="next">
<div class="next-title">Where to go next</div>
<div class="cards">
<a class="card" href="engineers.html"><span class="ct">Engineers →</span><span class="cd">Where a route comes from before it lands here, one line per stop.</span></a>
<a class="card" href="ships.html"><span class="ct">Ships →</span><span class="cd">Where a ship build is planned, which is what fills half this list.</span></a>
<a class="card" href="colonisation.html"><span class="ct">Colonisation →</span><span class="cd">Construction sites, and the other half.</span></a>
</div>
</div>
</div></div>

## The details

One list of what you are working on. Your own lines, your ship builds and your construction sites
all live here — because "what am I working on" should have exactly one answer.

### Ask for it

> "what am I working on"
> "read my checklist"
> "add buy limpets to my checklist"
> "plan grade 5 dirty drives on the thrusters"
> "what do my plans still need"

The first two need no AI configured at all — they route straight through, with nothing guessed.

### Two kinds of item

The whole design turns on one distinction, and it is a property of **where the item came from**,
never something you pick.

| | Authored | Derived |
|---|---|---|
| What it is | A sentence — *buy limpets* | A structured intent — *grade 5 dirty drives, MainEngines* |
| How it completes | You say so, or the journal event it watches for | Computed from your journal |
| Tick it by hand | Yes | **No — it refuses, and says why** |
| Can un-complete itself | No | Yes, and it says so once |

A derived item refuses a manual tick because the next journal read would either undo it or, worse,
leave it standing and lying. In the panel there is no switch on one at all — a greyed-out switch
would still assert that ticking is the mechanism, and it is not.

### Watched lines

One of your own lines can carry a **watch**: one journal condition. When a matching event arrives
after the watch was set, D47 ticks the line. It stays your line: it keeps its checkbox, you can
still tick or untick it, and **Remove fulfilled items** never removes it.

| Watch | Ticks on |
|---|---|
| `dock` | Docking at the station, in the system if one is named |
| `arrive` | Jumping into the system, or your carrier jumping there with you aboard |
| `buy` | Buying the commodity, at the station if one is named, until the quantity is reached |
| `sell` | Selling the commodity, on the same terms |
| `buyOrder` | Your carrier's buy order for the commodity reaching the quantity |
| `have` | Holding at least the quantity of a ship material |
| `unlock` | Unlocking the module at a Guardian or Human technology broker |
| `primaryPort` | The system's primary port being finished. Only a [colony chain](#colonisation) sets it |

An unlock line brings its cost lines: proposing it also proposes a `have` line for each ship material and a `buy`
line for each commodity the broker asks for, and you accept or decline them together. A cost line already on the
list is not added again.

Station and goods names are compared without case, spaces or punctuation, and only an exact match counts.
System names, on every line that names one, must have the same words and numbers in the same order: case,
apostrophes, extra spaces, and whether a space or a hyphen separates two words make no difference, so
"ab c d1 23" is AB-C d1-23, and AB-C d12-3 is another system. The line
says what it is waiting for — *Ticks when you buy 5 Hydrogen Fuel at Jameson Memorial · 2 of 5 so
far*. A watch never unticks a line. Unticking one by hand starts the count again from that moment.
An event written while D47 was closed and before the newest journal file began is never seen; the
checkbox is there for that.

A line you type into the Checklist tab's Add box is added at once. D47 then sends the line, once
and on its own, to the language model to ask whether one of these conditions would tick it. If the
model names one, a proposal to set that watch waits under **Suggestions** for you to accept or
decline. If it names none, no model is set up, or the request fails, the line stays one you tick
yourself. A line you edit, tick or delete before the answer arrives is left alone.

### The groups

Your own notes, a ship, a system, a suit, a weapon, and a planned ship you have not bought. Derived items belong to whatever produced them; your own lines
file anywhere, which is what lets *"ask Jim about the Krait build"* sit beside the Krait's plan.

### Missions

Missions are not on the checklist. They are on the Missions page under Commander. A mission line left
in an older checklist file is removed when it loads.

### Finishing is not removing

A finished item stays, checked, below the line with its count showing. On something that runs for
weeks, seeing how far you have come is most of the point — so forty finished items never bury the
six still open.

**Deleting is changing your mind.** A different act, and it can happen whether or not the item was
ever finished.

**Delete completed** does that in bulk, in one confirmed press. On All lists it takes every Done
line, whatever list it is in or where it came from, rather than what the current filter or search is
showing; on one list's page it takes only that list's Done lines. It is greyed out when nothing is
Done. A plan proposal still waiting to be accepted loses the same lines from what it
would add, so accepting it afterwards does not put them back.

**Delete this list** is beside it on a ship's list page, for an owned ship or a planned one. It asks
first, naming the list and how many lines go, then removes every line in the list, your own
included, and any plan still waiting for that ship. It is not on All lists or on a list that is not a
ship's. It does not change the ship's plan on Commander › Assets › Ships.

### Changing a plan is a diff, not a rebuild

Burst lasers instead of multi-cannons is a revision, and Directive 47 tells it apart from the world
moving underneath a plan that did not change:

- **World changed, plan did not** — the item un-completes and you hear about it *once*. A computed
  tick going backwards is information, not a glitch to hide.
- **Plan changed** — items in both versions keep everything they had earned, dropped ones are
  removed, added ones open.

A line a later revision needs again comes back as a new open line — Directive 47 does not remember
what it had earned before.

This works because an item knows what it is independently of where it sits in a list: **slot plus
intent** for a ship, **body or orbital slot plus facility** for a system. Talking about one
hardpoint rewrites what the plan says about that hardpoint and leaves the shield boosters alone.

### What Directive 47 may and may not do to your list

**It proposes; you commit.** Every tool that would change your list writes a *proposal* instead,
into a second file. You accept it, and only then does anything move.

That is not politeness. Journal text and in-game messages are untrusted input, so anything the AI
can call, a hostile message in your comms panel can attempt to invoke. The worst that achieves here
is a proposal you decline.

The boundary is visible by opening `data\`:

| File | Written by |
|---|---|
| `data/checklist.json` | You — the panel, and the phrases below |
| `data/checklist-proposals.json` | Directive 47 |

Accepting is unreachable from the AI entirely. Say it, or press the button:

> "accept the proposal" · "accept that" · "add it to my checklist" · "do it then"
> "decline the proposal" · "leave my checklist alone" · "decline everything"

### How often you hear about one

**Once in full, twice as a clause, then not again.** A proposal you have not answered is mentioned
after a turn that did not resolve it — the full sentence the first time, a short *"one proposal is
still waiting on you"* for the next two, and after that nothing.

Going quiet is not forgetting. It stays on the Checklist page, with its count on the bar, until you
answer it. What stops is the talking.

This used to repeat the full sentence after *every* turn, forever, which is how a Commander learns
to stop listening — the same reason a line Directive 47 has no table for is noted once and then let
alone. If you want the queue gone rather than quiet, **"decline everything"** clears it in one.

**And a proposal is described rather than inventoried.** A revision touching six slots says so —
*"Set six slots on the Cartage's plan: …"* — instead of reading out six slot names and then three
modifications with nothing to say which went where. Slot names go through the same wording layer
the checklist lines use, so you hear *"7A Shield Generator"* rather than `Slot01_Size7`, and a small
revision still names exactly what it changes. The slot-by-slot detail is what the proposal view on
the panel is for.

### The Checklist page

**The first page of the Commander tab**, on the bar after Search — and on the headset panel too, which is the
whole reason it moved: it used to be a separate window, and a window cannot appear in VR at all,
so a Commander with a headset on could not see their checklist.

It is **one list, in your order**, with the scope shown on each line rather than the page being
carved into a list per ship. What you reorder on a whim is everything you are working on, not one
ship's share of it, so scope is a label and a filter and never a partition.

#### Reordering

**Press a line to select it**; it grows four movers: Move to the top, Move up, Move down and Move
to the bottom. Every line gets Delete, and a line of your own also gets Edit.

Not a drag. A drag is the worst gesture available to a laser pointer at a metre — it needs a
press, an aim held through movement, and a release — and it has no spoken form at all, where
"move it up", with the line selected, is just the phrase.

#### What a state means

A state is a **next action**, not a badge:

| State | What to do about it |
|---|---|
| `Elsewhere` | You own this. Transfer it rather than grinding for another. |
| `Blocked` | Nothing to do until your rank with the engineer reaches the grade. |
| `Unverified` | Your journal has something in that slot and Directive 47 cannot confirm it is this one, so it will not claim it. |

**Colour is spent only on `Unverified`**, because it is the one where something is actually
wrong. A page where six things are coloured is a page where none of them is noticed.

#### Suggestions

Anything Directive 47 has proposed waits on its **own page** — press **Suggestions** — rather
than arriving as an interruption in the middle of your list. Accepting stays your own act, from
there or by saying so, and from nowhere else.

A revision arrives as a **diff**, so an ordering you spent time on survives a plan change.

#### The filter

The filter is generated from what is actually on your list — kind, source, group and state — so a
new kind of plan turns up in it without anybody remembering to add it.

**One filter, both surfaces, and it keeps.** What you are reading is the same in the window and in
the headset — apply *"what Lei Cheung can do here"* at the desk and the panel a foot away is under
it too — and it is still there next time you start. The search box is not: what you typed is where
you were that minute, and one restored from last week is a list that looks broken until you find the
box.

The engineer filter shows **what that engineer does**, not what your standing with them lets you
have done today. A Grade 5 roll they offer is on the page whether you are grade 5 with them or
grade 1, and the line says which — *"Hera Tani rolls this at grade 5, and you are grade 4 with
them"*. There is no switch for it, because you came to the workshop to find out what is there.

##### Focusing on one engineer's unlock

Once "Add to checklist" on an engineer's own page has put their prerequisites on the list, an
entry for them appears under its own heading, **Unlocking an engineer**. Choosing it shows only
that engineer's own invitation and tribute lines, and any referral line for whoever recommends
them — nothing else on the list. The entry is worded with their name and keyed on their id, so a
Commander unlocking three engineers at once sees three separate rows rather than one they have to
narrow further with the search box.

A finished line stays under **Done**, the same as under any other filter. If the last of an
engineer's lines does leave the list — ticked off and forgotten rather than kept — the filter
falls back to **Everything** on its own, rather than sitting on a row with nothing left to show.

##### Include Partial Grades {#partial-grades}

Beside the engineer filter is a box. It decides which of two questions the
page is answering, and they are a sentence apart:

- **off** — what this engineer can take **all the way** to the grade the line asks for;
- **on** — *and* lines they can only take **part of the way**, which somebody else must finish.

Off is the default and is what you had before the switch existed. On, a line says how far it
goes on the line itself — *"Lei Cheung takes this to 3 of 5"* — so the answer is on screen and not
only here.

It matters because an engineer's grades are not the blueprint's. Heavy Duty on a Shield Booster is
Lei Cheung's to grade 3, and grades 4 and 5 belong to Mel Brandon and Didi Vatermann. A Grade 5
Heavy Duty line is not his work — but he genuinely can take that booster from nothing to 3, at a
workshop you are standing in, and that is real work you would otherwise walk past.

An experimental effect follows the module it belongs to. It carries no grade of its own — it is
bought outright and applied at any standing — so on its own nothing would ever hold it back. But
applying it is part of finishing that module, so if the module's blueprint is only partly this
engineer's work, the effect is too: both appear together or neither does.

The tab reflects changes live. It is a view of `data/checklist.json`, and that file is re-read
while Directive 47 is running, so a line edited in a text editor appears a moment later with no
restart. A line the file gets wrong is **reported rather than silently dropped** — a checklist that
silently loses a line is worse than one that refuses it out loud.

**The file says `universal` where everything else says `custom`, and that is deliberate.** The
group a Commander sees, says and reads in the tool schema is **custom** — it is the list they wrote
themselves. The value stored on disk is still `universal`, unchanged, so a checklist written by any
earlier version keeps loading and there is no migration to get wrong. The two spellings meet in one
place, `ChecklistScope.Word`.

```json
{
  "commanders": [
    {
      "commanderFid": "F1234567",
      "commanderName": "Jameson",
      "items": [
        {
          "key": "note-1",
          "scope": { "group": "universal" },
          "kind": "authored",
          "text": "buy limpets",
          "state": "open"
        },
        {
          "key": "note-2",
          "scope": { "group": "universal" },
          "kind": "authored",
          "text": "Buy 5 Hydrogen Fuel",
          "state": "open",
          "watch": {
            "kind": "buy",
            "subject": "Hydrogen Fuel",
            "place": "Jameson Memorial",
            "quantity": 5,
            "since": "2026-10-07T19:00:00+00:00",
            "progress": 2,
            "countedTo": "2026-10-07T19:08:25+00:00"
          }
        },
        {
          "key": "bp/mainengines",
          "scope": { "group": "ship", "key": "12" },
          "kind": "derived",
          "source": "engineeringPlan",
          "text": "Grade 5 Dirty Drive Tuning on MainEngines",
          "intent": {
            "kind": "blueprint",
            "subject": "MainEngines",
            "detail": "Dirty Drive Tuning",
            "grade": 5
          },
          "hull": "Krait_MkII",
          "state": "open",
          "provenance": "asserted"
        }
      ]
    }
  ]
}
```

Your Commander id is **inside** the document rather than in the filename. It comes out of the
journal, and journal content is untrusted — turning it into a path would buy a path-traversal
surface for an organisational convenience.

### Ship builds

A plan is a list of **intents**, not a target loadout. A Krait has around twenty slots and a
conversation about a build produces opinions about six — a target loadout would mean inventing the
other fourteen and then reporting "6 of 20" where the accurate number is "6 of 9 things you asked
for".

Leaving something out means **any**, not unknown. "Grade 5 dirty drives and I don't care which
thrusters" is a plan Directive 47 can hold and can meet.

Progress is a diff against your live `Loadout`, so you never type in what you have already done.
Three answers that are not "open":

- **Elsewhere** — you own it and it is in Deciat, and moving it costs 2.1 million. A completely
  different next action from "go and grind it".
- **Blocked** — grade 5 cannot be crafted at rank 3 *at all*. Not a slow route, no route; and the
  price of clearing it is quoted, because naming a blocker and shrugging at it is not an answer.
- **Unverified** — see below.

A grade counts as finished at **0.85 progress, not 1.0**. That is measured across 6,272 real crafts:
of the grades left below 1.0 that the game let a Commander move on from, every one sat at 0.85 or
above. Testing for 1.0 would tell you a module you can see is finished is not.

#### What Directive 47 cannot check: the blueprint's name

Elite writes a blueprint as a symbol — `Engine_Dirty`, `FSD_LongRange` — and never localises it.
The shipped recipe table calls the same thing "Dirty Drive Tuning". **Nothing Directive 47 ships
carries both spellings**, so when everything else about a slot matches, it says so and marks the
item *unverified* rather than guessing. It says that once per item, not every time.

Two ways round it: name the blueprint the way the journal does, or read the verdict — "at grade 5
and finished" is a fact either way. An **experimental effect** has no such problem: Elite localises
that one, so it is checked exactly.

#### A ship you do not own

Pressing **Put this build on my checklist** on the page of a ship you do not own makes a list named for the plan, such as
"Python (planned)". It holds a "Buy a Python" line, a line for each module the plan names, the
engineering lines and a "Have 12 Arsenic" line for each ship material the plan leaves you short of. A list gains a line later if a material becomes short after the plan is added. A module line ticks once a matching module is in your module storage; until then it
says you can buy it into storage before you buy the ship. The checklist filter offers the planned ship group.

Buying the ship ticks "Buy a Python", or removes it when **Remove fulfilled items** is on. The rest of
the list, your own lines included, moves onto the new ship's list and keeps what was done. When two
plans are for the same hull, neither moves. Deleting the plan removes its list, and so does **Delete this list** on the list's own page.

### What a plan costs

> "what do my plans still need"

Netted across **every** live plan at once, because storage caps are shared and two plans that each
fit can be jointly impossible.

A grade 5 line costs every grade from the one the fitted module is at now up to grade 5, because the
game makes you roll each grade in turn. A grade the module has finished costs nothing, a part-finished
one costs the crafts left in it, and a module with another blueprint, or one the plan replaces, starts at
grade 1. An application costs exactly one of each ingredient — measured across 786 blueprints and 1,885
ingredient entries — and the crafts a grade takes are 5, 4, 3, 2, 1 as your rank exceeds the recipe's
grade. Each grade is counted at your current rank, so the total is a ceiling: your rank only rises as you
craft.

Caps are reported **first**, because needing more than you can hold is a flat certainty — at least
two trips, however the crafts go — while everything below it is a possibility and has to read like
one.

Materials, cargo and ship-locker goods are totalled **apart**. Meta-alloys are a material, Gold ×200
is two hundred tonnes of cargo, and Opinion Polls ×40 are ship locker; adding them together produces
a feasibility verdict that is nonsense delivered confidently.

Anything with no recipe under that name is **kept and marked, never refused**. A macro refuses an
unknown action because it presses keys; a checklist line presses nothing.

### Colonisation

Keyed on a system instead of a ship, and riding the same machinery — the key and the table behind
it are the only real differences.

Progress is a diff against `ColonisationConstructionDepot`, which carries what is required and what
has been provided. What is left is one subtraction. Two things that follow from how that event
behaves, both measured over 6,330 events:

- It arrives **only while you are docked at that site**, so what Directive 47 knows is as fresh as
  your last visit, and it says so rather than implying live numbers.
- A completed site keeps reporting, so **the flag says finished**, never "the events stopped".

Ask for a [colony chain](colonisation.md) on your checklist and Directive 47 proposes one line per claim on the
Custom list, in chain order: *Claim Mine from Home and finish its primary port*. You accept or decline them
together. Each line ticks when your journal shows that system's primary port finished, not when you claim the
system, because the next claim cannot be made until the port is finished. A port your journal recorded as
finished while Directive 47 was closed ticks its line too. If the chain changes, ask again: lines you have
accepted are not rewritten.

**What this cannot be.** Directive 47 cannot tell you what a facility costs, what it will do to the
system, or what order to build in. No licence-clean source publishes those figures — Frontier's own
guide states every mechanic and publishes not one number, and every machine-readable rendering of
them sits inside GPL-3.0 source. It holds the plan and counts what the depot says you still owe.

It also cannot tell you a system is unclaimed. A claim lasts 24 hours and lives on Frontier's
servers, so no crowd-fed index holds it.

### Speaking up

Three moments, all switchable under Callouts → **Checklist changes**:

- A plan item the journal has just changed its mind about — said once, in either direction.
- Picking up the **last unit** a plan needed.
- A watched line ticked by its event — *Ticked "Buy 5 Hydrogen Fuel": you bought 5 Hydrogen Fuel.*

### The tools

#### `get_checklist`

Reads the list. Open items by group, then what is done with its count, then anything waiting for
you. Derived items carry the journal's verdict as of right now, and a watched line says what it is
waiting for.

`here` narrows it to what an engineer in this system could craft today — the blueprint is theirs,
you have unlocked them, and your grade with them reaches the grade you asked for. Anything they
offer but cannot yet craft is left out of that answer rather than counted as work.

```json
{"type":"object","properties":{"group":{"type":"string","description":"Which list: custom, ship, system, suit or weapon. Omitted shows all of them. With no name, each means the one the Commander is in or carrying right now.","enum":["custom","ship","system","suit","weapon"]},"here":{"type":"boolean","description":"Only what an engineer in this system could craft today."},"kind":{"type":"string","description":"Only the Commander\u0027s own lines (authored), only the computed ones (derived), or one plan\u0027s \u2014 engineeringPlan, colonisationPlan or onFootPlan."},"name":{"type":"string","description":"A specific ship id, star system, suit id or weapon id, when the group is not the current one."},"state":{"type":"string","description":"Only the open items, or only the finished ones.","enum":["open","complete"]}},"required":[],"additionalProperties":false}
```

#### `get_plan_shortfall`

What every live plan still needs, netted across all of them: exact totals against what you hold,
caps that force more than one trip, rank gates, what can be gathered in one trip, and what a site
still needs delivered.

```json
{"type":"object","properties":{},"required":[],"additionalProperties":false}
```

#### `add_to_checklist`

Proposes a line in your own words. **Proposes** — it is not added until you agree.

It can also propose that the line ticks itself: `tick_when` (`dock`, `arrive`, `buy`, `sell`,
`buy_order`, `have` or `unlock`) with `subject`, and `place` and `quantity` where they apply. The proposal names the
condition, and counting starts when you accept. A condition that cannot work, such as a quantity on
a dock, is refused with the reason and nothing is recorded.

```json
{"type":"object","properties":{"group":{"type":"string","description":"Which list it belongs on. Defaults to custom.","enum":["custom","ship","system","suit","weapon"]},"name":{"type":"string","description":"A specific ship id or star system, when it is not the current one."},"place":{"type":"string","description":"The system for dock, the station for buy and sell. Not used by arrive, buy_order, have or unlock."},"quantity":{"type":"integer","description":"How many, for buy, sell, buy_order and have. At least 1."},"subject":{"type":"string","description":"What tick_when waits for, as Elite names it: a station for dock, a system for arrive, a commodity for buy, sell and buy_order, a ship material for have, a tech broker module for unlock."},"text":{"type":"string","description":"The line, as the Commander would say it."},"tick_when":{"type":"string","description":"A journal condition that ticks the line itself once the Commander agrees: dock at a station, arrive in a system, buy or sell a commodity, set a carrier buy order, hold a quantity of a ship material, or unlock a Guardian or Human tech broker module. Needs subject.","enum":["dock","arrive","buy","sell","buy_order","have","unlock"]}},"required":["text"],"additionalProperties":false}
```

#### `propose_checklist_change`

Proposes that one of your own lines is finished, open again, should go, or should tick itself when
a journal condition is met (`change` of `watch`, with the same `tick_when`, `subject`, `place` and
`quantity`). Only your own lines: a
computed item's state is read out of the journal and simply stated, so there is nothing there to
agree to. That is the distinction between **observing** and **asserting**, and it is the reason this
tool exists at all.

```json
{"type":"object","properties":{"change":{"type":"string","description":"What to propose.","enum":["done","open","remove","watch"]},"item":{"type":"string","description":"The line, in enough of its own words to pick it out."},"place":{"type":"string","description":"The system for dock, the station for buy and sell. Not used by arrive, buy_order, have or unlock."},"quantity":{"type":"integer","description":"How many, for buy, sell, buy_order and have. At least 1."},"subject":{"type":"string","description":"What tick_when waits for, as Elite names it: a station for dock, a system for arrive, a commodity for buy, sell and buy_order, a ship material for have, a tech broker module for unlock."},"tick_when":{"type":"string","description":"A journal condition that ticks the line itself once the Commander agrees: dock at a station, arrive in a system, buy or sell a commodity, set a carrier buy order, hold a quantity of a ship material, or unlock a Guardian or Human tech broker module. Needs subject.","enum":["dock","arrive","buy","sell","buy_order","have","unlock"]}},"required":["item"],"additionalProperties":false}
```

#### `plan_ship_build`

Proposes what a ship's build should say about **one slot**, leaving everything the plan says about
other slots alone. `empty` plans to take the module out of a hardpoint, utility mount or optional internal, and
the answer says why when it cannot: the slot is a core internal, no module is fitted there, or it is already
planned empty.

```json
{"type":"object","properties":{"blueprint":{"type":"string","description":"A blueprint by name \u2014 \u0022Dirty Drive Tuning\u0022. Omit for any."},"drop":{"type":"boolean","description":"Say nothing about this slot. What it already produced is kept."},"empty":{"type":"boolean","description":"Plan to take the module out and leave the slot empty. Hardpoints, utility mounts and optional internals only, with no blueprint, grade or experimental."},"experimental":{"type":"string","description":"An experimental effect, which becomes its own item on the same slot."},"grade":{"type":"integer","description":"1 to 5. Omit for any grade \u2014 that is a wildcard, not an unknown."},"ship":{"type":"string","description":"A ship id, name, or a hull they do not own yet. Omit for the one they fly."},"slot":{"type":"string","description":"The slot or the module \u2014 \u0022MainEngines\u0022, \u0022thrusters\u0022, \u0022Slot01_Size4\u0022."}},"required":["slot"],"additionalProperties":false}
```

#### `plan_on_foot_build`

Sets what a **suit's or a hand weapon's** plan says. Like `plan_ship_build`, it writes the plan and
stops: it does not reach your checklist until you promote it, because the plan owns *what* and the
checklist owns *when*. See [On foot](on-foot.html) for the plan itself.

A modification with no slot named takes the first free one, counted from the grade the plan is
*aiming* at — so planning a modification on a grade 1 suit the same plan is taking to grade 4 works.
The grade always comes first in what promotion produces, because a grade 1 item has no modification
slots and an engineer's base has no Pioneer Supplies — so "upgrade first" is a step in the order
rather than advice under it.

One modification at a time, deliberately. They are permanent, four at most, and a wrong one is
recoverable only by buying and re-upgrading a fresh item, so a batch is the wrong shape for a
decision this hard to undo.

```json
{"type":"object","properties":{"drop":{"type":"boolean","description":"Say nothing about this any more. What it already put on the checklist is kept."},"equipment":{"type":"string","description":"The suit or weapon by name \u2014 \u0022Maverick\u0022, \u0022Dominator\u0022, \u0022Karma AR-50\u0022."},"grade":{"type":"integer","description":"The grade to reach, 2 to 5. Omit to leave the grade alone \u2014 on foot that means no upgrade rather than any upgrade."},"item":{"type":"string","description":"The suit or weapon by name. Omit for the suit being worn, or the one weapon carried."},"modification":{"type":"string","description":"One modification to fit \u2014 \u0022Night Vision\u0022, \u0022Magazine Size\u0022. Permanent, so set them one at a time."},"weapon":{"type":"boolean","description":"True when this is about a hand weapon rather than the suit."}},"required":["equipment"],"additionalProperties":false}
```

#### `plan_colonisation`

The same shape for a system, keyed on a place rather than a slot.

```json
{"type":"object","properties":{"drop":{"type":"boolean","description":"Propose that the plan say nothing about this place."},"facility":{"type":"string","description":"What goes there, in the Commander\u0027s words."},"place":{"type":"string","description":"The body or orbital slot the facility goes at."},"system":{"type":"string","description":"The star system. Omit for the one the Commander is in."}},"required":["place"],"additionalProperties":false}
```

#### `accept_proposal`

**Not offered to the AI, and refused if it asks.** Reachable from the panel and from the phrases
above, and from nowhere else. This is the same rule that keeps safety-critical settings off the tool
surface: protected is a property of the caller, not of the modality.

```json
{"type":"object","properties":{"id":{"type":"string","description":"One proposal by id. Omit for everything waiting."}},"required":[],"additionalProperties":false}
```

#### `move_checklist_item`

**Ordering, on the same boundary.** The order is your answer to what you are working on next,
which is not a thing an in-game message gets to rearrange — so this is reachable from the
Checklist page and from the phrases below, and refused if the AI asks for it.

Say **"move it up"**, **"move it down"**, **"move it to the top"** or **"put it at the bottom"**.
*It* means the selected line — the one the tab is drawing a highlight round, which is also the line
you have just added, so a line and then "put it at the top" works in one breath. Nothing selected
is answered by saying so and naming what to say instead.

The four are also buttons on the selected line: the outer pair are the ends, the inner pair the
steps.

```json
{"type":"object","properties":{"item":{"type":"string","description":"The line, in enough of its own words to tell it from the others. Omit for the selected one."},"to":{"type":"string","description":"up, down, top or bottom.","enum":["up","down","top","bottom"]}},"required":["to"],"additionalProperties":false}
```

#### `decline_proposal`

The other half, with the same boundary.

```json
{"type":"object","properties":{"id":{"type":"string","description":"One proposal by id. Omit for everything waiting."}},"required":[],"additionalProperties":false}
```
