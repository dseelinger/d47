---
title: Callouts
group: Voice
nav_order: 126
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
<p class="intro">Three steps to being told what you want and nothing else.</p>
<section>
<h2><span class="num">1</span> Turn callouts on, then pick the ones you want.</h2>
<p class="say">Turn Speak without being asked on, then switch on the rows you want, such as Arrivals or Limpet reminders.</p>
<p class="expect">The individual rows appear once the master switch is on.</p>
<svg viewBox="0 0 880 254" role="img" aria-label="The master callouts toggle above a list of individual callout toggles">
 <rect x="20" y="20" width="840" height="60" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="46" y="57" font-size="17" font-weight="700" fill="var(--text)">Speak without being asked</text>
 <rect x="746" y="35" width="68" height="30" fill="var(--accent)"/>
 <circle cx="799" cy="50" r="11" fill="var(--background)"/>
 <rect x="60" y="96" width="800" height="48" fill="var(--surface)" stroke="var(--border)" stroke-width="1.5"/>
 <text x="86" y="126" font-size="16" fill="var(--text)">Arrivals</text>
 <rect x="756" y="107" width="60" height="26" fill="var(--accent)"/>
 <circle cx="803" cy="120" r="9" fill="var(--background)"/>
 <rect x="60" y="156" width="800" height="48" fill="var(--surface)" stroke="var(--border)" stroke-width="1.5"/>
 <text x="86" y="186" font-size="16" fill="var(--text)">Limpet reminders</text>
 <rect x="756" y="167" width="60" height="26" fill="var(--border)"/>
 <circle cx="769" cy="180" r="9" fill="var(--surface)"/>
 <text x="60" y="238" font-size="15" fill="var(--text-muted)">The individual rows are not there until the master one is on.</text>
</svg>
</section>
<section>
<h2><span class="num">2</span> Or just say it.</h2>
<p class="say">Say "stop calling out limpet reminders", or "start calling out limpet reminders".</p>
<p class="expect">D47 names the row it switched off or on.</p>
<svg viewBox="0 0 880 168" role="img" aria-label="Spoken phrases that turn callouts on and off">
 <rect x="20" y="24" width="840" height="52" fill="var(--surface)" stroke="var(--accent)" stroke-width="2"/>
 <text x="44" y="57" font-size="17" fill="var(--text)">stop calling out limpet reminders</text>
 <text x="20" y="118" font-size="16" fill="var(--text-muted)">"stop warning me about arrivals" — "start calling out arrivals" — "stop calling things out"</text>
 <text x="20" y="152" font-size="16" fill="var(--text-muted)">Each one names a row. Nothing here needs the panel.</text>
</svg>
</section>
<section>
<h2><span class="num">!</span> The one that stops people.</h2>
<p class="say">Check the row for the callout you are missing, not just the master switch.</p>
<p class="expect">The row is on, and the callout is spoken the next time it applies.</p>
<svg viewBox="0 0 880 152" role="img" aria-label="A callout that never fires is usually a callout whose own row is off">
 <rect x="20" y="20" width="840" height="112" fill="var(--surface)" stroke="var(--danger)" stroke-width="2.5"/>
 <text x="440" y="62" text-anchor="middle" font-size="19" font-weight="800" fill="var(--danger)">Silence usually means its own row is off.</text>
 <text x="440" y="100" text-anchor="middle" font-size="16" fill="var(--text)">The master switch being on is not enough. Check the row for the one you are missing.</text>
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
<p class="intro">D47 reads Elite's journal and message ids, decides what is worth saying, and speaks it without waiting for the language model.</p>
<section>
<h2><span class="num">1</span> An NPC message id picks the warning.</h2>
<svg viewBox="0 0 880 200" role="img" aria-label="A message id from Elite is looked up in a fixed list and becomes one fixed sentence">
 <rect x="20" y="30" width="250" height="110" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="145" y="72" text-anchor="middle" font-size="16" font-weight="700" fill="var(--text)">Pirate_StartInterdiction</text>
 <text x="145" y="104" text-anchor="middle" font-size="15" fill="var(--text-muted)">the id Elite writes</text>
 <line x1="282" y1="85" x2="302" y2="85" stroke="var(--accent-muted)" stroke-width="3" stroke-linecap="butt"/>
 <polygon points="316,85 300,77 300,93" fill="var(--accent-muted)"/>
 <rect x="325" y="30" width="230" height="110" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="440" y="72" text-anchor="middle" font-size="18" font-weight="800" fill="var(--text)">FIXED LIST</text>
 <text x="440" y="104" text-anchor="middle" font-size="15" fill="var(--text-muted)">NPC chatter only</text>
 <line x1="567" y1="85" x2="587" y2="85" stroke="var(--accent-muted)" stroke-width="3" stroke-linecap="butt"/>
 <polygon points="601,85 585,77 585,93" fill="var(--accent-muted)"/>
 <rect x="610" y="30" width="250" height="110" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="735" y="72" text-anchor="middle" font-size="16" fill="var(--text)">Pirate lining up</text>
 <text x="735" y="96" text-anchor="middle" font-size="16" fill="var(--text)">an interdiction.</text>
 <text x="735" y="124" text-anchor="middle" font-size="15" fill="var(--accent)">spoken with its alarm</text>
 <text x="440" y="180" text-anchor="middle" font-size="15" fill="var(--text-muted)">The words in the message are never read.</text>
</svg>
<p class="body">Each id on the list has one sentence and one alarm. The message text is never repeated, shown or sent to a model, because anyone in range can write in-game chat.</p>
</section>
<section>
<h2><span class="num">2</span> Danger and fuel interrupt. Routine lines wait.</h2>
<svg viewBox="0 0 880 170" role="img" aria-label="Danger and fuel speak over whatever is being said; routine lines like a core asteroid wait">
 <rect x="20" y="30" width="400" height="110" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="220" y="70" text-anchor="middle" font-size="17" font-weight="800" fill="var(--text)">URGENT CUTS IN</text>
 <text x="220" y="102" text-anchor="middle" font-size="15" fill="var(--text-muted)">danger and fuel</text>
 <text x="220" y="126" text-anchor="middle" font-size="14" fill="var(--text-muted)">over whatever is being said</text>
 <rect x="460" y="30" width="400" height="110" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="660" y="70" text-anchor="middle" font-size="16" font-weight="800" fill="var(--text)">ROUTINE WAITS ITS TURN</text>
 <text x="660" y="102" text-anchor="middle" font-size="15" fill="var(--text-muted)">a core asteroid</text>
 <text x="660" y="126" text-anchor="middle" font-size="14" fill="var(--text-muted)">after the current line</text>
</svg>
<p class="body">Every callout is urgent or routine. An urgent one speaks over the current line. A routine one waits. Each event is said once, when it happens, not again while the condition lasts.</p>
</section>
<section>
<h2><span class="num">3</span> The model can read the list but not change it.</h2>
<svg viewBox="0 0 880 170" role="img" aria-label="The model can ask what is switched on but cannot switch a warning off">
 <rect x="20" y="30" width="400" height="110" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="220" y="70" text-anchor="middle" font-size="17" font-weight="800" fill="var(--text)">IT CAN BE ASKED</text>
 <text x="220" y="102" text-anchor="middle" font-size="15" fill="var(--text-muted)">what it is watching for</text>
 <rect x="460" y="30" width="400" height="110" fill="var(--surface)" stroke="var(--danger)" stroke-width="2.5"/>
 <text x="660" y="70" text-anchor="middle" font-size="15" font-weight="800" fill="var(--danger)">IT CANNOT SWITCH ONE OFF</text>
 <text x="660" y="102" text-anchor="middle" font-size="14" fill="var(--text-muted)">only you can</text>
 <text x="660" y="126" text-anchor="middle" font-size="14" fill="var(--text-muted)">panel, key or spoken phrase</text>
</svg>
<p class="body">Switching a callout off is a protected action. The panel, a key and a spoken phrase can do it. A model request cannot, so in-game chat cannot talk a warning off.</p>
</section>
<section>
<h2><span class="num">4</span> What you hear is a fixed sentence.</h2>
<svg viewBox="0 0 880 130" role="img" aria-label="The sentence spoken for an interdiction announcement">
 <rect x="20" y="24" width="840" height="82" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="440" y="72" text-anchor="middle" font-size="19" font-weight="700" fill="var(--text)">“Pirate lining up an interdiction. Boost or high-wake now.”</text>
</svg>
<p class="body">That sentence is a constant in <code>AnnouncedAttackCallout.cs</code>. Which id arrived decides which sentence is spoken.</p>
</section>
</div></div>
</details>

<div class="d47-eli5"><div class="d47-frame">
<div class="next">
<div class="next-title">Where to go next</div>
<div class="cards">
<a class="card" href="audio.html"><span class="ct">Audio →</span><span class="cd">The alert category these ride, and what everything else ducks under.</span></a>
<a class="card" href="settings.html"><span class="ct">Settings →</span><span class="cd">Every switch on this page, and what protected means for them.</span></a>
</div>
</div>
</div></div>

## The details

What Directive 47 says without being asked: danger, fuel, route progress, arrivals, material
milestones, and an attack somebody has announced but not yet made.

All of it comes from the files Elite already writes, as they change. Nothing here waits on the
language model, so a warning arrives when the thing happens rather than after something has
finished thinking about it — which for an interdiction is after it is over.

### Ask for it

> "what are you watching for"
> "stop calling things out"
> "start calling things out"

A shortened example; the real answer lists every callout:

```text
I speak up about:
  danger: on
  announced-attack: on
  fuel: on
  route: on
  hyperspace-tunnel-delay: on
  arrival: on
  materials: on
  rival-territory: on
Route progress every 3 jumps.
Home system is Shinrarta Dezhra.
```

### What it speaks up about

#### Danger {#danger}

Interdiction, hyperdiction, shields down, hull damage, overheating and a full cargo hold.

Said once as it happens rather than repeatedly while it lasts — your shields going down is news;
your shields still being down half a second later is not. Submitting to an interdiction was your
decision and is not read back to you as an emergency.

A hyperdiction is Thargoids pulling you out of a hyperspace jump. On a plotted route the warning
comes partway through the tunnel, before you drop out:

```text
Hyperdiction. Thargoids are pulling us out of the jump.
```

With no route plotted, Elite writes nothing until you arrive, so the line comes then and names
where you are and where you were going.

An urgent warning cuts in rather than waiting its turn. A warning that arrives after Directive 47
has finished reading you a commodity list has arrived too late to be one.

**Every urgent one is preceded by an alarm**, so you know what kind of trouble it is before the
sentence has finished arriving. There are three, and which you hear tells you where to look:

| Sound | What it means | The answer |
|---|---|---|
| Three rising whoops | Something is pulling you out of supercruise, or about to | Boost, high-wake, or follow the escape vector |
| Falling three-note tumble | Somebody is hurting you — shot at, shields gone, hull opened | Fight, run, or high-wake |
| Three pulses on one note | The ship is cooking itself | The throttle, not the trigger |

Being *pulled out of supercruise* uses the same sound as the warning that one was coming, because
it is the same situation a moment later. A hyperdiction uses it too.

A breached canopy is an urgent warning with the attack alarm, and it names the minutes of oxygen
left on your life support, to the half minute:

```text
Canopy breach. Seven and a half minutes of oxygen.
```

If the life support's oxygen time is not known the line is "Canopy breach. We are on emergency
oxygen." Dock with the canopy still broken and D47 says "The canopy is still breached. Repair it
before launching." Both belong to the Danger row.

The lines that are not emergencies stay quiet. A full cargo hold and the rebuy screen are worth
saying and are not worth an alarm, so neither gets one.

**Two alarms of the same kind seconds apart sound once.** A pirate announcing an interdiction and
then interdicting you is two warnings, both worth saying — but only one of them is worth a noise,
because by the second one you are already looking. The words still come; the sound does not repeat.

#### Announced attacks {#announced-attack}

NPCs say what they are about to do before they do it. Directive 47 listens for that and tells you
while there is still time to act:

```text
Pirate lining up an interdiction. Boost or high-wake now.
```

In the journals measured for it (the figures are recorded in a comment in `AnnouncedAttackCallout.cs`), that line came a **median of six seconds** before the first shot and was
right **88%** of the time. A pirate demanding cargo is right 67%. A hunter that has found you in
supercruise is followed by an interdiction a **median of 44 seconds** later, and within 29 seconds a
quarter of the time. Each
situation gets its own sentence and its own sound, so you can tell an interdiction from a cargo
demand from somebody who is here for you before the sentence has finished.

**A hitman who has found you warns too**, and shares the bounty hunter's sound — because the answer
is the same one, and cargo will not buy either of them off. That was measured the same way as the
rest: the family that fires when a hunter spots you is followed by an attack **7 times out of 7**,
the strongest signal in the whole corpus.

**A hunter that finds you in supercruise warns about thirty seconds ahead.** A pirate gets the
interdiction sound and a bounty hunter or hitman gets the bounty hunter's, each with a line that
says to jump out now or get ready to fight. Every repeat of the hunter's line warns again, and your
core adds one remark of its own, once per hunt.

##### Being hunted, which is not an emergency {#hunted}

One hitman family is a hunter *talking about you* rather than closing on you, such as a line
reporting a hit on you. Warning you about it would be a false alarm most times, so Directive 47 does
not.

It does not ignore them either. Being hunted is a situation rather than an event, so you get a
remark on it in your core's own voice — no alarm, never interrupting, and once every ten minutes
however much chatter arrives. It will not tell you why somebody is hunting you: the journal does not
say, and inventing a reason is the one thing it must not do.

**Directive 47 matches on Elite's message ids, never on the words.** That is not tidiness — it is
the difference between a useful warning and an unusable one. The obvious approach, warning about
anything that *sounds* hostile, was measured (`Phase15WarningTests` names the two worst): one such message fires 2,399 times and is followed
by an attack 1.3% of the time, and another is wrong 48 times out of 48. Dozens of false alarms per real event is a
warning you switch off within the hour and then do not have when it matters.

It is also what keeps it safe. In-game chat can be written by anyone in range, and matching on the
text would mean matching on a string somebody else chose. The ids come from a fixed list, only NPC
chatter is considered, and **nothing the message says is repeated, shown, or passed to the language
model** — the spoken line is chosen by which id arrived and is otherwise a constant.

#### Commanders met before {#met-before}

When you target another Commander you met in an earlier game session, your core says who, how long ago,
where, and the most notable thing that happened, in this order: they killed you, you killed them, they
interdicted you, you interdicted them, a crime against you, a wing together, messages, a target. It speaks
once per Commander per game session. A first meeting, a Commander met only in this session, and any time you
are under threat are silent; the Commander is not marked as told, so a later target speaks. Nothing is said
until the journal history has been read after a start. The Commander's name goes to the voice provider that
speaks for your ship.

```text
Commander Arden Vale — you met three weeks ago in Shinrarta Dezhra; they assaulted you.
```

#### Target bounties {#target-unconfirmed-bounty}

When you lock a target whose unconfirmed bounty is above zero, your core says it once for that lock
([#2875](https://github.com/dseelinger/d47/issues/2875)). Elite 4.5 writes `LocalUnconfirmedFactionBounty`
and `LocalUnconfirmedPowerBounty` on `ShipTargeted` from scan stage 2, and the two are added. The setting
is "Target bounties", on by default.

```text
Target carries an unconfirmed bounty, 1,000 credits.
```

Later scans of the same lock say nothing, and a new lock starts again. A Commander's ship is said the same
way, with no name. The line does not say the target is legal to attack. Nothing is said while d47 is
catching up on older journals.

#### Notable kills {#kills}

When you destroy a ship, your core remarks on it if the kill is a notable one:

- the first kill of the game session
- a reward bigger than any other this session
- a kill within thirty seconds of the one before, and each further one in that run
- every fifth kill
- across every journal on this PC: the 100th, 250th and 500th kill and every 1,000th, the first of a
  ship type, and a reward bigger than any before it

Kills on foot are counted apart and are not remarked on one by one: only every 25th kill on foot of
the session, which says the total and nothing else. They do not count toward the ship rules above.

Other kills pass without a word. The line names the ship, the pilot when Elite gives one, and the
reward. A combat bond names the faction instead, because Elite writes no pilot or ship for it. Another player is called "A Commander", because their name is
one they chose and it is not passed to the language model. When it is not reworded in your core's voice, it is said like this:

```text
First kill of the session. Tarun Okafor's Eagle destroyed, 59,330 credits.
Two kills inside thirty seconds. Mira Holloway's Eagle destroyed, 60,602 credits.
```

If the pilot sent you a message in the five minutes before the kill, the remark may refer back to
it. Only NPC messages that Elite wrote are remembered, and the fixed line never quotes one. The
count, the best reward and the last kill's time start again when you load the game.

#### Fuel and range {#fuel}

Three separate warnings, each answering a different question.

**How much is in the tank.** Low fuel at 25%, critical at 10%, said once as the level crosses
each line.

**Whether your fuel reaches somewhere to refuel.** On a plotted route, Directive 47 works out how
many more jumps the fuel in your tank covers, and warns when the route runs longer than that with
nowhere to refuel inside it:

```text
Fuel warning. At 2.1 tonnes a jump there is fuel for 4 jumps, and the route has 9 jumps left.
Refuel at Ray Gateway in Diaguandji, 3 jumps ahead.
```

That is the wording for a ship with no Fuel Scoop: nothing in it is about stars. The station is in the
furthest system on the route that leaves you a jump in reserve. It sells fuel and has a pad your ship
fits, and it is never a fleet carrier. When the only such station is as far as the fuel goes, the line
ends "with no fuel to spare". When there is none, the line is:

```text
Fuel warning. At 2.1 tonnes a jump there is fuel for 4 jumps, and the route has 9 jumps left.
No station ahead on the route within reach is known to refuel. Replot through a station to refuel.
```

With a scoop fitted, the nearest scoopable star on the route counts as a refuel, and the warning says how far
away it is:

```text
Fuel warning. At 2.1 tonnes a jump there is fuel for 2 jumps, and the nearest scoopable star on
the route is 3 jumps away. Refuel or replot.
```

It is said once per route, and again when the fuel covers only one more jump or none. A new route
or a different ship is checked afresh. It needs one jump in the ship you are flying to know what a
jump costs, and says nothing before then. For a ship with no scoop, the stations in the systems your
fuel reaches are looked up on Spansh. If a lookup fails or takes more than four seconds, the line says
only "Replot through a station to refuel".

**Whether the next star strands you.** With a scoop fitted, an unscoopable next star is mentioned,
and it becomes urgent when the jump beyond it is further than your range:

```text
Route warning. Hyades Sector DB-X d1-112 is a brown dwarf and cannot be scooped, and the jump beyond
it is 61.2 light years against a maximum range of 52.3. Replot before you jump.
```

That is not about fuel at all: your tank can be full when it becomes true.

Every number in these came from your own game: the route and star classes from the route file,
your jump range from your ship's loadout, your fuel from the status file, and how much you burn
per jump averaged from the jumps you have made this session. Only the station to refuel at is looked up.

**Fly without a Fuel Scoop and the star lines are not said.** Each one is about scooping, and if
you cannot scoop at all then every star on the route is one you cannot scoop. The tank warnings
and the fuel-reach warning still speak, because they are about your fuel. Leaving the star lines
out needs a loadout Directive 47 can see, and it remembers what every ship of yours was last carrying, so joining a
session already in flight still counts. A ship it has never watched you fly hears all three.

#### Landing hazards {#approach-hazard}

On the approach to a body you have scanned, D47 warns when its surface gravity is over 1 g, its
surface temperature is 700 K or more, or both:

```text
High gravity on Col 285 Sector AB-C d1-2 3 a: 1.42 g.
Hot surface on Col 285 Sector AB-C d1-2 3 a: 812 K.
High gravity and a hot surface on Col 285 Sector AB-C d1-2 3 a: 1.42 g, 812 K.
```

It reads your scans. A body you have not scanned is read from the galaxy record instead, and the
warning is said once the record answers; it says nothing when the record does not have the body, or
when you have landed or left the system by then. It is said on every approach, not
once per body, and nothing is said for a body below both limits.

#### Rebuy cover {#rebuy}

When your balance drops below the rebuy on the ship you are flying, your core says so once, with
both figures and nothing else:

```text
Rebuy on this ship is 3.2 million credits. You have 1.1 million.
```

It is said on the first moment it becomes true: after buying or outfitting a ship, after spending
down, or when D47 starts and you are already short. It is not said again until your balance covers
the rebuy and then falls short once more, or you change ship. Nothing is said while you are crewing
on another Commander's ship or riding in a taxi. The line is never reworded, so the figures are
always the ones Elite wrote.

#### Fighter bay crew {#fighter-crew}

When you dock at a station with a crew lounge, or at a fleet carrier that lists one, in a ship with a
fighter bay, your core checks that a hired pilot is posted to that hull. It checks the same way after
you swap into or buy a ship with a fighter bay while docked. It is said at most once per hull per
docking, and not while you crew another Commander's ship. A hangar that holds only the Nomad is not
checked. It is on by default.

```text
No pilot for this ship's fighter bay. The crew lounge here can hire one.
No pilot in this ship's fighter bay. Make Ines Varga active in the crew lounge, or hire one here.
No pilot in this ship's fighter bay. Make one of your 2 pilots active in the crew lounge, or hire one here.
Make Ines Varga active in the crew lounge.
```

The first three are for a hull no pilot is posted to. At a fleet carrier the lines never offer hiring.
The last is for a hull a pilot was posted to when you have swapped to another hull since. Elite
sometimes keeps the pilot on duty when you come back and sometimes does not, and writes nothing
either way, so the line is a plain reminder. Nothing is said while a pilot is posted to this hull and
you have not swapped away since.

#### Power overdraw {#power-overdraw}

When you board a ship, or change its loadout, and it draws more with the hardpoints out than its power
plant makes, your core says by how much and which modules will shut down:

```text
With hardpoints out this ship draws 1.4 megawatts more than its plant makes. The shield generator will shut down.
```

At most three modules are named, the ones you need in a fight first, and the rest are a count. The
figures come from Elite's journal and D47's module table. A module you have switched off is not counted.

It is said once per ship and loadout. Boarding the same ship unchanged says nothing, and neither does
starting D47 again. Nothing is said when:

- your power priorities only shut down modules you do not need in a fight, such as the Fuel Scoop or the
  cargo hatch;
- a module's draw or its priority is not known;
- you are crewing on another Commander's ship or riding in a taxi.

To change which modules shut down first, open the power page for the ship. Switch the line off with the
Power overdraw row (`Callouts.PowerOverdraw`), or say "stop calling out power overdraw".

#### Landing pad {#docking}

When docking is granted at a Coriolis, Orbis, Ocellus, Bernal or asteroid base, your core says where the pad
is, as a clock hour and how far in ([#574](https://github.com/dseelinger/d47/issues/574)). It is on
by default.

```text
Pad ten, eight o'clock, halfway in.
```

The clock is seen as you fly in with the green lights on your right: six o'clock is straight below
you, and the hours run round from there. "Near the entrance", "halfway in" and "at the back" say
how deep into the station the pad is. The line comes four seconds after the grant, so it follows the
station's own "Docking request granted". It is dropped if you dock, cancel, are denied or time out
before then, and a second grant replaces the first. Nothing is said at a fleet carrier, an outpost,
a surface port or a settlement.

#### Pad too small {#pad-too-small}

Before the trip, when the station you are heading for has no pad your ship fits, your core says so
once ([#2782](https://github.com/dseelinger/d47/issues/2782)). It is on by default.

```text
Hutton Orbital does not have a landing pad size to accommodate your current ship.
```

It is said at two moments: when a station becomes your selected target, and when you accept a mission
whose destination is a station. The station's pads come from the galaxy record, which is asked in
the background, so the line follows the selection by a moment. The same station is not said twice in
a row; selecting it again after another target, or swapping ships, says it again. Nothing is said
when the station or its pads are not in the record, when D47 does not know your ship's pad size, at a
fleet carrier or a settlement, or when a station was already selected as D47 started.

#### Station damage {#station-damage}

When you dock at a station that is under attack, damaged, under repairs or abandoned, your core says
so once ([#1060](https://github.com/dseelinger/d47/issues/1060)). It is on by default.

```text
Galileo is under repairs.
```

A station under construction, one in its normal state and one whose state D47 does not know are not
mentioned. Nothing is said when D47 starts while you are already docked.

#### Route progress {#route}

Jumps remaining, what is next, and what is coming:

```text
14 jumps remaining. Next is Wredguia WD-K d8-30, scoopable.
Ahead on the route: Praea Euq QI-T d3-3 (a neutron star).
```

A hazard on the *very next* jump is always mentioned, whether or not it was a reporting jump. On a
reporting jump the two are one line:

```text
2 jumps remaining. Next is a white dwarf, LHS 4058. Throttle down on arrival.
```

Arriving unprepared at a neutron star is the thing this exists to prevent, and every-five-jumps
would miss it four times out of five.

Whether a star can be scooped is worked out properly rather than from the first letter of its
class. The KGBFOAM rule gets two cases wrong in opposite directions, and both matter: Herbig AeBe
stars start with A and cannot be scooped, while orange giants carry a suffix and can. A class
Directive 47 does not recognise is never called unscoopable, and nothing is said about scooping it —
routing you around a star that would have refuelled you is its own kind of harm.

**Fly without a Fuel Scoop and the clause is dropped entirely**, so the line is just `14 jumps
remaining. Next is Wredguia WD-K d8-30.` Reworded is no better than said: "scoopable" promises fuel
you cannot take, and "not scoopable" would imply the rest of the route would have been. It takes a
loadout Directive 47 can see, and the one it remembers for the ship you are in answers when this
session's has not arrived — so only a ship it has never watched you fly leaves the clause as
before.

When you arrive at a neutron star or a white dwarf and the system has an ordinary star close by, your
core says where to refuel ([#3087](https://github.com/dseelinger/d47/issues/3087)):

```text
You can refuel here: the B star is scoopable, 420 light seconds out.
```

It names the nearest scoopable star within 1,000 light seconds of where you arrive, once for each
arrival. The stars come from the galaxy record, which is asked in the background, so the line follows
the arrival by a moment and comes after any warning said as you arrive. Nothing is said when:

- there is no such star, the system is not on record or the record cannot be read;
- the record gives the star's class without its subclass, because the class may then be wrong;
- your tank is at least 90 percent full;
- your ship has no Fuel Scoop, or D47 has never seen its loadout;
- you start another jump or leave before the answer arrives.

#### Hyperspace tunnel delays {#long-jump}

A little conversation during a longer-than-usual jump. It starts once you are actually in
hyperspace, not when the drive begins charging — throttle up and cancel and you will hear
nothing.

With personality on and a language model set, many of these lines are said in your core's own words instead, keeping every name and number. [Variations](#variations) sets how often.

#### Arrivals {#arrival}

Your home system or, anywhere else you arrive, that your carrier is there and which of your ships are
stored there. Arriving home is one line; the carrier and the stored ships are not said there:

```text
Home. Welcome back to Shinrarta Dezhra.
```

With personality on and a language model set, many of these lines are said in your core's own words instead, keeping every name and number. [Variations](#variations) sets how often.

#### Criminal systems {#criminal-system}

On arrival in a system whose security is Low, Medium or High Criminal, your core says the level, the faction
that runs it and your standing with that faction ([#2876](https://github.com/dseelinger/d47/issues/2876)).
Elite 4.5 writes `$GALAXY_MAP_SECURITY_low_criminal;` or `$GALAXY_MAP_SECURITY_high_criminal;` in `SystemSecurity`
on `FSDJump`, `CarrierJump` and `Location`; the Medium symbol is taken from Spansh and has not been seen in a
journal. The setting is "Criminal systems", on by default.

```text
Low Criminal system. Turner Research Group runs it; you are Neutral with them.
```

When your standing is Hostile or Unfriendly it adds "They may demand a toll on valuable cargo." The toll rests on
Frontier's release notes; no journal shows one, and the reputation at which it starts is not known. With no
`MyReputation` for the controlling faction, the standing is left out. A system is said at most once an hour, and
nothing is said while d47 is catching up on older journals.

#### Expedition stops {#expedition-stop}

When a jump brings you to a stop of your active expedition, which stop it is, its note if it has one, and the next
open stop with the straight-line distance. On the last open stop it says the expedition is complete. The distance is
left out where either system has no known position. A stop ticked by logging in, activating, restarting or adding it
is not said, and catching up on the session at startup says nothing.

```text
Stop 3 of 12. Refuel here. Next is Colonia, 1,240 light years.
```

#### Material milestones {#materials}

Your first unit of a material, then half full and full. Each milestone is measured from what you
already hold: it is said only when a pickup carries you across it, so a material you already hold in
quantity is not announced as a first, and a pickup between half full and full says nothing. Lines
that arrive within two seconds of each other are spoken together, fullest material first.

```text
Iron, 151 of 300.
Iron is full. 300 of 300.
```

Start Directive 47 after Elite and it catches up on the session so far first, so materials you
already had do not all announce themselves as firsts.

Elite never reports how much of a material you can carry — the game simply stops accepting more —
so the capacities come from a table of material grades built from the community-maintained id
list that Coriolis and EDEngineer use, rather than from anyone's memory. A material too new for
that table still announces your first unit; the half full and full lines stay quiet rather than being counted
against a number nobody checked.

#### Promotions {#promotion}

When you are promoted, your core makes one remark about it in its own voice. Two ranks gained at once in one career are said as the higher rank only. That covers the six
career ladders (Combat, Trade, Exploration, Mercenary, Exobiology and CQC), both navies and your
Powerplay rank. It keeps the career, the rank number and the rank name as Elite gives them.
With personality off, or no model, the plain line is spoken:

```text
Promoted. Trade Rank 12 of 13, Elite IV.
Promoted. Imperial Navy Rank 2 of 14, Serf.
Powerplay rank 8 with Li Yong-Rui.
```

Joining a Power is not a promotion, and nothing is said about it. Start Directive 47 partway
through a session and it says nothing about promotions already in the journal.

#### Rival Power territory {#rival-territory}

If you fly for a Power, Directive 47 tells you when you arrive at or undock from an orbital station or
carrier in a system another Power controls:

```text
Yuri Grom controls this system, and you fly for Edmund Mahon. You are exposed here.
```

Said on arriving at or undocking from one, then not again in that system for 15 minutes. And **explained once
per day, full stop** — across restarts and whichever core is aboard, remembered in
`view-state.json`. Every exposure after the first that day, whoever controls the space, is five
words rather than the lecture:

```text
Hostile territory. Be on guard.
```

With personality on and a language model set, many of these lines are said in your core's own words instead, keeping every name and number. [Variations](#variations) sets how often. It stays a warning and
takes no humor.

One name is trimmed for the ear: the journal writes *A. Lavigny-Duval*,
and a voice reading "A." is reading punctuation, so she is spoken as *Lavigny-Duval*.

It speaks at orbital stations, fleet and squadron carriers and Stronghold Carriers, and nowhere else in
rival space: Power security attacks happen on approach to a station or carrier, not at planetary ports or
in open space, so a drop at a star, planet or ring, a glide to a planetary port and a liftoff are silent.

It also **stands down for anything dangerous**. A remark about enemy territory arriving as somebody
opens fire is worse than silence, so if you are already being shot at, interdicted, or have just
been told an attack is coming, this one is dropped rather than delivered late.

Your pledge is followed as it changes rather than read once at startup, so defecting does not leave
Directive 47 calling your new Power's space hostile.

**What this is not.** What you actually want is a warning when a Power Security ship shows up in
your contacts panel — and no third-party app can see that. There is no event for a ship appearing,
no file listing your contacts, and every signal about another ship requires it to have already done
something to you. The message a Power's security sends does exist and does name the Power, but it
arrives about a second before the shot, which is a caption rather than a warning. So this says the
thing it actually knows — that where you are is hostile — instead of implying somebody is close.

#### Powerplay merits {#powerplay-merits}

If you fly for a Power, Directive 47 says which way the merit modifier leans when you enter
normal space after arriving in a Powerplay system, at most once a day in each system. Leaving and coming
back the same day does not say it again, and neither does restarting Directive 47 or the game; coming
back the next day, by your local date, does. The days are kept in `view-state.json`. It says nothing in an unoccupied system, and nothing for a
Powerplay state it has no rule for.

```text
Reinforcing here earns reduced merits. Nobody has undermined this system this cycle.
Rivals have undermined this system this cycle. Reinforcing pays more here than in a quiet system, while that lasts.
Undermining here earns fifteen percent more merits.
```

The first two are for your own Power's system, the third for a rival's. In your own system the
journal gives the undermining total for the cycle, not for the past 24 hours, so it can say whether
anything undermined the system but not where on the sliding scale the system sits. Ask "what's the
merit multiplier here" and the model answers from the situation line, which carries the figures:

```text
Merits here: reinforcing −35%, and −20% more because nobody has undermined this system this cycle; +35% more if the galaxy map marks it for reinforcement.
```

The galaxy map's marked systems are not in the journal, so those bonuses always carry "if". The rules
come from Frontier's update notes, last checked against game version 4.4.1.1 on 2026-09-28:

| Rule | Modifier | Since |
| --- | --- | --- |
| Reinforcing your own Power's system | −35% | 4.1.2.0 |
| Reinforcing, in addition, in a system nothing undermined in the past 24 hours | −20% | 4.1.2.103 |
| Reinforcing, in addition, in the most undermined systems | +30% | 4.1.2.103 |
| Undermining a rival Power's system | +15% | 4.1.2.103 |
| Acquiring an unoccupied system | 0% | 4.1.2.103 |
| Undermining, in addition, in a system marked for undermining | +25% | 4.3.0.0 |
| Reinforcing, in addition, in a system marked for reinforcement | +35% | 4.3.0.0 |
| Salvage scooped in your own Power's system, handed in at a Power contact in that system | reinforcement merits; escape pods earn none | 4.2.2.0 |

In a rival's system this and Rival Power territory both speak. Turn this one off with the
Powerplay merits row.

#### Powerplay salvage {#powerplay-salvage}

Salvage scooped in a system your own Power controls earns reinforcement merits only when you hand
it in at a Power contact in that same system. Directive 47 counts the salvage you scoop there and,
when you start a hyperspace jump with some of it still aboard, says so before the jump commits, while
you can still cancel the countdown.

```text
You are leaving 47 Arietis with nine Wreckage Components and one Black Box scooped here. They only earn merits handed in at a Power contact in this system.
```

At most three commodities are named; the rest are a count. A hand-in at a station, ejecting the
cargo, dying or arriving in another system (a carrier jump included) removes it from the count, and
the count never exceeds what your cargo manifest holds. Occupied and damaged escape pods are counted
but never warned about, because Frontier suspended their merits on 2024-11-19. Salvage scooped in an
unoccupied or rival system is not counted, and a supercruise jump says nothing. Undermining salvage
is not covered: no source names where it is handed in. The rule is in the table above, last checked
against game version 4.4.1.1 on 2026-09-28. Turn this one off with the Powerplay salvage row.

#### Powerplay cycle {#powerplay-cycle}

While you are pledged, twelve hours before the Powerplay cycle ends, how many merits you have earned
for your Power since it began
([#603](https://github.com/dseelinger/d47/issues/603)).

```text
The Powerplay cycle ends in twelve hours. You have earned 1,029 merits for Li Yong-Rui this cycle.
```

With none earned it says *"The Powerplay cycle ends in twelve hours, and you have earned no merits
this cycle."* The cycle turns over on [the week boundary](community-goals.html#week-boundary),
Thursday 07:00 UTC by default, so changing that setting moves this reminder too. The total is the
sum of the merits each `PowerplayMerits` event says you gained for your Power since the boundary,
including those in earlier sessions of the same cycle; joining, defecting or leaving starts it at
zero. It is said at most once per cycle, even across restarts. If d47 starts inside the last twelve
hours, it is said once it has caught up on the journal, with the hours that are left. A cycle that
ended while d47 was not running is not mentioned. The same total and the time to the boundary are in
the game state the model reads, so *"how many merits have I earned this week"* has an answer. Turn
this one off with the Powerplay cycle row.

#### Powerplay handler {#powerplay-handler}

When you take a Powerplay order (see [Take one order](powerplay.md#take-one-order)), your Power's
handler briefs it over comms: the order and the reason it ranks, up to three activities that count
for it with your Power's favoured ones first and a count of the rest, and what the first of them
involves.

```text
The order is to defend Lave. Undermining leads reinforcement by 1,200 this cycle. These activities count there: Sell exobiology data, Sell cartography data and Sell high-profit goods, and 13 more. Sell exobiology data: Sell exobiology data at Vista Genomics in the system.
```

An Undermine order is briefed the same way from the undermining activities, then names up to two
activities the controlling Power is weak to. When the system is a Stronghold, the briefing adds what counts
at that Power's Stronghold Carrier: power kills, holoscreen hacking, bounty hunting when the Power is
Archon Delaine, and the activities particular to the carrier; other undermining does not count against the
carrier.

```text
The order is to undermine Ross 128. Aisling Duval controls it as a Fortified system. At these figures about 41,000 control points of undermining drop it to Exploited at the cycle end. These activities count there: Aid missions, Salvage and Transfer political data, and 11 more. Aid missions: Complete aid missions in the system. Aisling Duval is weak to Holoscreen hacking and Transfer political data.
```

The handler's part follows the kind of order: defence coordinator for Defend, field coordinator for
Contest, expansion coordinator for Acquire, strike coordinator for Undermine. Its manner follows your Power, written in code, so it is
the same in every session. The model rewords the facts and may add none; with no model, or when its
line fails the checks, the facts are said as written. It speaks in the comms voice credited to
"Handler", in a voice picked by your Power's name. It speaks when the order taken changes, not for the
order already taken when d47 starts, and waits while you are in a fight, in supercruise or a jump, or
in an Operation. It speaks while a stock core is aboard. Turn this one off with the Powerplay handler
row.

The handler has four more beats, each waiting as the briefing does:

- **Merits.** When the merits you have earned while in the order's system since you took the order
  have risen since it last said them: "You have earned N merits while in X since you took the order."
  At most once every 30 minutes. Merits earned before you took the order are not counted.
- **Standing.** For a Defend order, when a reading from this cycle shows reinforcement at or above
  undermining after one that showed it below: "Reinforcement now leads undermining in X."
- **Cycle report.** When a new cycle has started and the order was taken in the cycle before: the merits
  you earned while in that system that cycle, and your merits for your Power in all. It is said once,
  also when d47 starts after the cycle turned over. An order taken two or more cycles back is dropped
  without a word.
- **Assignments.** After you have D47 read your weekly assignments (see
  [Read your weekly assignments](powerplay.md#read-your-weekly-assignments)), once 15 seconds have passed
  since the last row was recorded and the rows differ in activity or place from the ones last explained.
  It says how many assignments there are, then up to three, unfinished ones first, and a count of the
  rest. For each: what the activity involves, from the activities table; where it counts, a kind of system
  or the named system with its state and controlling Power and how old that reading is; why, that it
  strengthens your Power's control, weakens a rival's, or builds your Power's claim; and its progress of
  target. A named system whose state could not be read is said by name alone. A row D47 has no entry for is
  said as such with its progress. An assignment in the system of one of your orders adds that it is on your
  orders. A change in progress alone does not repeat it, and assignments from an earlier cycle or already
  recorded when d47 starts are not explained. It is built from the stored fields and the table, never from
  text read off the picture.

The merits are the ones the journal reports while you are in the system, which is where you were, not
the system they counted for. The handler states them beside what moved and never as its cause: the
brief for the merits and standing beats tells the model to give no share, ratio or percentage.

#### BGS tick {#bgs-tick}

When the BGS ticks, once per tick, soon after the [tick detector](galaxy.md#bgs-tick-time) reports it.

```text
The BGS has ticked.
```

A tick more than fifteen minutes old is said with its age, rounded to the nearest five minutes:
*"The BGS ticked forty minutes ago."* A tick more than an hour old is not said, so a restart or a long
gap stays quiet. A tick within an hour after the one already said is treated as the same tick and is not said again.
Turn this one off with the BGS tick row.

#### Campaign warnings {#campaign-warnings}

When work helps a rival of the campaign faction or hurts the faction, once per kind per session. Nothing is said
until a campaign faction is known or while the campaign is off, and nothing while d47 catches up on the journal at startup.

```text
That bounty voucher raises Lave Pirates here, where Lave Revolutionary Party is present. It works against the campaign.
```

Five kinds are said: a bounty voucher handed in for a rival where the campaign faction is present (a voucher naming no
faction is not said); a mission failed for the faction; a mission accepted against the faction by another issuer; a
murder in the faction's jurisdiction; and a sale to a fleet carrier where the faction is present, which does not count
toward the BGS. Turn this one off with the Campaign warnings row.

#### Binding conflicts with Elite {#binding-conflicts}

When D47 starts and Elite binds one of its keys or buttons too, once. The count covers every conflict the Binding
conflicts page lists (Settings › Screens › Window).

```text
Commander, Elite also binds four of my keys and buttons. They are on the Binding conflicts page.
```

Nothing is said until Elite's bindings and the controllers have been read, and nothing when there is no conflict. A
conflict that appears while D47 runs, because Elite's bindings or D47's settings changed, is said once: *"Elite now
binds one more of my buttons. It is on the Binding conflicts page."* A conflict already said is not said again in the
same run, even after it goes away and comes back. While any conflict exists, the Transcript tab shows a warning above
the messages with a tile that opens the page, whether or not the line was said. Turn this one off with the Binding
conflicts with Elite row.

#### Lost controllers and bindings {#binding-loss}

When Elite starts without a controller your bindings use, it loads your bindings without it or falls back to a default
set. Rebinding then overwrites the bindings you still have. D47 warns you of each.

```text
Elite could not find a controller your bindings use. Do not rebind: close Elite, connect it and start again.
Elite has switched from your Custom bindings to a default set. Do not rebind. Your saved profiles are sim pit and travel.
Elite has switched from your Custom bindings to a default set. Do not rebind. I kept a copy: say "list my binding profiles".
```

The first is said once for each run of Elite, when the `BindingLoadingErrors.log` Elite wrote in that run lists a missing
device. The others are said when any of Elite's general, ship, SRV or on-foot presets changes from one of yours to one
that Elite ships while D47 is running. The line names your [saved binding profiles](binding-profiles.md). When you have none but D47
[copied your bindings by itself](binding-profiles.md) before the change, it says that it kept a copy, or copies. With
neither, it ends at "Do not rebind." A
change between two of your own presets is not said, and neither is a profile you have D47 load. Turn this one off with
the Lost controllers and bindings row.

#### BGS callouts: the Liaison {#bgs-callouts}

The campaign faction's Liaison, on comms, about the front you work: a briefing when you choose it, a request to fly
in for the morning report, a line saying the system has not changed since the tick, or the dispatch after each BGS tick, an acknowledgement when you hand in work that counts
there (at most once every 30 minutes), when the faction wins its first day in a conflict and when a margin is back
within its threshold, and the outcome when the front resolves, with the next front proposed.

```text
Since the tick you have completed 3 missions for Lave Revolutionary Party in Lave. By your reading from 2 hours ago, Lave Revolutionary Party's influence in Lave moved from 41.2% before the tick to 43%.
```

D47 decides every fact and the model words them; with no model, or when the model's line fails its checks, the facts
are said as written. The dispatch never says how much of a change your work caused, and in a conflict it gives days
won, never influence. The Liaison speaks under a stock core, since it is not your core, and waits while you are in a
fight, in supercruise or a jump, or in an Operation. What is already true when d47 starts is not said, except
what the last tick owes: the request to fly in, the line saying the system is unchanged, or the dispatch. Three rows switch it by topic: War callouts, Election callouts and
Other BGS callouts. A line about a war or civil war front is a war line, one about an election front is an election line,
and the rest are other; the conflicts briefing counts and names only the conflicts whose topic is on, naming three at most, and is not said when none is.
The [Liaison voice](speech.md#liaison-voice) row picks its voice. Nothing is said while the campaign is off. See [The Liaison](campaign.md#the-liaison).

#### BGS callouts: the Nemesis {#bgs-nemesis}

The leader of the rival faction D47 picks as your campaign faction's Nemesis, on an open broadcast: an introduction when
it first leads a front against the faction, a broadcast when it wins a day in a conflict or moves ahead of the faction,
and a concession, or a vow of revenge in a system contested before, when the faction wins a conflict against it.

```text
Lave Purple Gang has won a day in the war in Lave. Days won stand at 2 for Lave Purple Gang and 1 for Kestrel Reach Compact.
```

A day won is broadcast when your reading first shows it, which can be hours after the tick.

D47 decides every fact and the model writes the leader's words, free to invent a motive or a grudge but no number,
state, outcome or place. A lead or a day won that the Nemesis already held when d47 started is not broadcast. The same three rows switch it, and the Informant's leaks, the Ideology arc, the council, the Crisis arc and the reveals
of the Nemesis's secret, by the topic of each line. A line whose topic is off is left out before the lines are ranked, its
state is not saved and it does not start the two-hour wait. Nothing is said while the campaign is off. See [Arcs](campaign.md#arcs).

#### Background watches {#watches}

When a stock watch's condition holds, the commodity, the station, the system and the stock, at most once per BGS
tick.

```text
Soontill Relics at Cheranovsky City, Ngurii: 240 in stock.
```

Watches are checked against the market index at `api.ardent-insight.com`, one market at a time and each watch at most
once every thirty minutes, whether or not Elite is running. A watch is checked only while it has not yet spoken for the
current BGS tick, so after it speaks it is next checked once the BGS ticks again. The condition holds when the stock is
above or below the watch's threshold, by a report no older than eight hours; a market with no report does not
hold. A commodity the index does not know, or a failed check, says nothing. Turn this one off with the Background
watches row; while it or all callouts are off, no watch is checked.

#### Friends online {#friends}

When a friend comes online, once, with a five-second wait so a burst is one line. Going offline is
not said: Elite writes `Offline` for only some friends who leave.

```text
Arcturus, Vega, Rigel and two others are online.
```

One name is *"Arcturus is online."*; two are *"Arcturus and Vega are online."* Three names are said at
most, and the rest are a count. A friend already reported online is said again only when the last report is more
than thirty minutes old, so the restatement Elite writes shortly after login stays quiet. Nothing is
said during the startup replay. The names are spoken by your ship's voice provider. Turn this one off
with the Friends online row.

#### Wing changes {#wing}

When you join a wing, the members already in it; when a wingmate joins, who, with a five-second wait so
a burst is one line. Leaving is not said: Elite writes `WingLeave` every time you quit to the main menu.

```text
We're in a wing with Arcturus and Vega.
Arcturus joined the wing.
```

Three names are said at most, and the rest are a count. A `WingAdd` within sixty seconds after
`LoadGame` restores the wing after a reload and is not said. Nothing is said during the startup replay.
Turn this one off with the Wing changes row.

#### GalNet headlines {#galnet}

When new GalNet articles arrive, the headlines, newest first and never the articles.

```text
GalNet: Faulcon DeLacy Announces Anaconda Mk II.
```

Two articles are *"New on GalNet: {title}; and {title}."* Three are *"New on GalNet: {title}; {title}; and {title}."* More than three are a count and
the three newest: *"Five new GalNet articles. The latest: {title}; {title}; and {title}."* An article counts
as new when it is new to the archive, so a restart does not repeat a headline, and articles published while
d47 was closed are said at the next start. Nothing is said for the first backfill, and articles that arrive
while this callout is off are not said when it is switched back on. At launch, headlines wait for the opening lines: the
greeting and the recap, when those are on. They are said right after the recap, or after the greeting when the
recap is off. Turn this one off with the GalNet headlines row.

#### Server status {#server-status}

When Elite's servers go down or come back. It works with Elite closed.

```text
Elite's servers are down for maintenance.
```

*"Elite's servers are down for maintenance."* and *"Elite's servers are offline."* are said when the servers go
from Online to that state, or when the first answer is not Online. *"Elite's servers are back up."* is said only
when they come back from Maintenance or Offline. A failed request is not a state: it says nothing and does not
reset what d47 last knew. Turn this one off with the Server status row.

#### Checklist changes {#checklist}

Two moments from your checklist, both of which happen while you are doing something else.

**A plan item the journal has changed its mind about.** Selling the engineered multi-cannon
un-completes the item that was tracking it, and Directive 47 says so — *once*, because the new
verdict is written down as it is announced:

```text
"Grade 5 Overcharged on Hardpoint 1" is no longer done. Nothing is fitted in Hardpoint 1.
```

A computed tick going backwards is information rather than a glitch to hide. You would otherwise
find out by reading a list that had silently changed under you.

**The last unit a plan needed.** Netted across every live plan, because storage caps are shared and
a shopping trip is a trip for everything:

```text
That is the last Cadmium your plans needed. 12 of 12.
```

A plan line added with its materials already in the hold says nothing. Only an event that takes a
material from short to covered is announced: a pickup, a trade, or a mission reward. This is also the
notice for a material line on the checklist ticking, which adds no "Ticked" sentence of its own.

Switching this off silences both. It does not freeze the list — the verdicts stay up to date and the
panel keeps showing them; a setting that did two things, one of them invisible, would be the wrong
setting.

#### High grade emissions {#emissions}

When you arrive somewhere that could be running High Grade Emissions, which grade 5 materials would
be in them:

```
Shinrarta Dezhra could be running high grade emissions for Improvised Components and
Pharmaceutical Isolators.
```

The first two rows go by the system's allegiance. The other four go by the state of the **controlling
faction**, in an Independent or Alliance system:

| The system | Emissions hold |
|---|---|
| Federal | Core Dynamics Composites, Proprietary Composites |
| Imperial | Imperial Shielding |
| Independent or Alliance, controlling faction in Civil Unrest | Improvised Components |
| Independent or Alliance, controlling faction in War or Civil War | Military Grade Alloys, Military Supercapacitors |
| Independent or Alliance, controlling faction in Boom | Proto Heat Radiators, Proto Light Alloys, Proto Radiolic Alloys |
| Independent or Alliance, controlling faction in Outbreak | Pharmaceutical Isolators |

A minority Federal faction in an Independent system does not make it Federal, and a minority faction
at war does not get the system named for military materials. Systems under a
million people are not mentioned at all; that floor is D47's, so it only names systems busy enough to
be worth the trip.

A system can offer several unrelated groups, when its controlling faction is in two states at once.
Civil Unrest *and* Boom gives you Improvised Components and all three
Proto materials. An emission can also belong to a minority faction, so a system can hold materials
D47 did not name. That is rare in real journals, so D47 leaves those out.

**Nothing is said about a material you are already full of**, and a system whose materials are all
full says nothing. So once you have finished gathering, this goes quiet on its own without your
switching it off. Where D47 does not know a material's cap it says it anyway rather than guessing
you are full.

Said once on each arrival in a system: supercruise and re-reading the journal in the same system do
not repeat it, and coming back after another system says it again. It is never said for the backlog
D47 reads at startup, because the only jump in that backlog you could still act on is the last one.

**Nothing is said at all to a ship with no limpet controller fitted.** The materials come out of an
emission by limpet or not at all, so this is the same rule as the full hold at the other end of the
same job. A Multi Limpet Controller counts, whichever kind it is — D47 does not work out which
limpets each one carries, because going quiet on a ship that could have collected costs more than
one sentence does to a ship that cannot. It takes a loadout D47 can see, and the one it remembers
for the ship you are in answers when this session's has not arrived — so only a ship it has never
watched you fly leaves it telling you anyway.

**And nothing is said with no limpets in the hold either**, controller or no controller. A rack
with nothing in it collects exactly as much as no controller does, so the callout treats the two the
same rather than naming the emissions and adding a note about your hold. Only a `Cargo.json` D47
has read, written for the ship rather than for the SRV under it, counts as empty. An unread hold is
not treated as empty, so the callout still speaks.

#### Limpet reminders {#limpets}

**Off by default** — this is for Commanders who fly limpets, and one who never does should not have
to switch it off.

When you dock somewhere that sells limpets, with a big enough hold and few enough aboard:

```
No limpets aboard, and this station sells them. You have 256 tonnes to fill. Buy 13 and I'll stop asking.
```

The reminder is not given to a ship with no limpet controller fitted, of any kind. Where D47
cannot tell what is fitted, it is given. It is also not given when cargo you did not just mine fills
half the hold or more.

Limpets are bought through **Advanced Maintenance**, not the commodity market — which is why D47
looks for the station's re-arm service rather than reading its market. Most stations have it; the
ones that do not are on-foot settlements, small outposts, and carriers whose owner has not fitted
it. **Your own carrier may not be recognised**, which is a known and accepted gap rather than a
fault: a carrier can report no re-arm service even when limpets are sold there.

No price is quoted. D47 has no reading of this station's limpet price until after you have bought some.

##### Only remind me about limpets above {#limpet-floor}

Cargo capacity, in tonnes. Default **64**. Below it you are not running a limpet operation and the
reminder is noise.

##### Remind me when limpets are under {#limpet-percent}

A percentage **of your cargo capacity**. Default **5**, so twelve limpets in a 256 tonne hold is low
and thirteen is not.

#### Material trader reminders {#material-trader}

On by default. When you dock at a station with a material trader, and trading a material down there
would leave you with more units than before:

```
You can trade materials down for more here. Visit the material trader.
```

It is said when at least one trade meets all of these:

- both materials are ones this trader deals in: Raw, Manufactured or Encoded;
- you receive a lower grade than you pay, and more units than you pay. In the same line of the
  trader's grid, one unit returns three of the next grade down. In another line, it takes a drop of
  two grades or more;
- you have enough for one exchange, and what you receive fits under the lower material's cap.

Elite does not say which kind of trader a station has when you dock. D47 knows it from your own
trades there, or from the table of traders it ships with. Where neither has the station, the line is
said only if you have such a trade in each of Raw, Manufactured and Encoded.

It does not name the materials or the amounts. It is not repeated within 20 minutes, and nothing is
said when the game loads with you already docked.

#### Prospector results {#prospector}

What a prospector limpet found, spoken in the ring so you can keep your eyes on the rock instead of
the panel. Richest material first:

```text
Platinum, 58.3%.
Tritium, 23.5%, plus Liquid oxygen at 5.1%.
Platinum, 66.7%. Best you have found this session.
```

**Directive 47 never repeats Elite's own `Material Content` grade.** A rock graded `Low` can hold a
high proportion of the material you are mining, and a `High` one a low proportion. That grade is about the
engineering-material fragments a collector limpet picks up, not the commodity you are refining: two
different questions sharing a word. Passing it on would fly you past the best rock in the cluster.

**"Best you have found this session" is relative, and says so.** There is no fixed percentage that
means "good": a typical Platinum rock holds more than a good Water rock, so a single threshold would be
wrong for each material. What you have actually seen this session needs no table
and adapts to whatever you are mining. The first rock is never announced as a best, because it is the
only one.

Every rock you prospect gets a line, which is many lines in an hour of mining. That is why this has
its own switch, separate from the one below.

**With a [mining target](mining.md) set, only the target material is read out**, judged against the
target's percentage where it has one:

```text
Platinum, 58.3%. Above your target.
Platinum, 18%. Below your target.
No platinum.
```

A rock someone has already mined from ends its line with "Already mined", target or no target.

#### Core asteroids {#core-asteroid}

```text
Core asteroid. Alexandrite.
```

**Its own setting, because a core is rare.** Turning the running commentary off must
not cost you the one announcement you are actually mining for.

It is spoken as a routine line rather than an urgent one — urgent speaks over the top of whatever is
being said and is reserved for danger and fuel. A core is exciting; it is not a safety matter, and
announcing one across a hull warning would be the priority exactly backwards.

#### Ring hotspots {#ring-hotspots}

When you map a ring with the Detailed Surface Scanner, its hotspots, most first, at most three, with
the rest as a count. A ring is said once per session:

```text
A Ring: 6 Monazite, 4 Platinum, 3 Serendibite, and 2 more.
```

With a [mining target](mining.md) set, the target leads when the ring has it, and still counts toward
the three. When the ring lacks it, the line says so:

```text
A Ring: 4 Platinum. Also 6 Monazite, 3 Serendibite, and 2 more.
A Ring: no Void Opal. 6 Monazite, 4 Platinum, 3 Serendibite, and 2 more.
```

Planets and belts are not spoken. Hotspots of rings you have not mapped are not known to the journal;
ask "find me a painite hotspot" for those.

#### Mining run summary {#mining-summary}

When a mining run ends on docking with at least one refined tonne, its tonnes, rate, materials and
limpets. The rate runs from the run's first mining event to its last refined tonne, so the flight
back does not lower it. At most three materials are named, most first, the rest as a count; cores
found are added when there were any:

```text
Mining run: 108 tonnes in 1 hour 11 minutes, about 91 an hour. 90 Platinum, 12 Samarium, 6 Praseodymium. 33 prospectors and 19 collectors.
```

A run that ends in a death, or refined nothing, says nothing.

#### Operation run summary {#operation-summary}

When an Operation run ends: what it was, whether it was finished, how long it took, what it paid,
the kills and who flew it. A run is finished when your credits rose across it. d47 waits for the
merc coins the game reports after the run, and speaks without them after sixty seconds:

```text
Mission_Fixture_Name finished in 30 minutes: 50,000 credits and 20 merc coins. 2 kills. Flown with Alpha and Bravo.
Left Mission_Fixture_Name after 14 minutes, unfinished. 6 kills.
```

Parts that are missing are left out: with no name the line says "the Operation", and with no kills,
no squad or no merc coins that part is not said. A run that ended with no credit figure is neither
finished nor unfinished. At most three squad names are said. Nothing is said while d47 is catching
up on older journals, and each run is said once.

#### Hold full while mining {#hold-full}

Once per mining run, when the hold has no free space. Limpets count toward the hold. With no run
open, a full hold says nothing:

```text
Hold full. 108 tonnes refined this run.
```

#### Stolen cargo {#stolen-cargo}

When stolen cargo comes aboard your ship. Collector limpets pick up any cargo in reach, stolen or not,
and Elite marks each pickup. The setting is "Stolen cargo", on by default, under **Settings › Your core ›
In flight**:

```text
That gallite is stolen. A security scan with it aboard can mean a fine.
The aluminium and cobalt you picked up are stolen. A security scan with them aboard can mean a fine.
```

The line comes ten seconds after the first stolen pickup, so that other stolen cargo picked up in that time
joins it. At most three commodities are named, the rest as a count. Each commodity is said once, and not again
until your hold has no stolen cargo.

Nothing is said for:

- a commodity that an active piracy, smuggling, heist or other illegal mission asks for;
- cargo picked up in an SRV;
- more of a stolen commodity that was already aboard when d47 started;
- anything picked up while d47 is catching up on older journals.

It does not cover cargo you own legally that a station prohibits. Say "stop calling out stolen cargo" to turn
it off. Ask *"is any of my cargo stolen"* at any time to hear what is aboard.

#### Unsold data at risk {#unsold-data-at-risk}

When you go into danger carrying unsold exploration data worth five million credits or more
([#638](https://github.com/dseelinger/d47/issues/638)). The value is your held DSS maps plus your
analysed organic samples, the same figure as *"how much unsold data do I have"*. Three things count
as danger: dropping out of supercruise at a war zone, dropping out at a hazardous resource
extraction site, and your own hull falling below sixty percent.

```text
You are carrying 6.2 million credits of unsold data into a fight.
Hull is failing with 6.2 million credits of unsold data aboard.
```

Each of the three is said at most once every thirty minutes. Nothing is said while d47 is catching up
on older journals. Data from the discovery scanner and the FSS alone, with no surface map, is not
counted. Switching this off silences this warning and nothing else.

#### Unpaid fines and bounties {#outstanding-crimes}

When you arrive in a system where a faction you owe fines or bounties is present
([#639](https://github.com/dseelinger/d47/issues/639)). d47 reads every journal you have, so a debt
left unpaid for weeks still counts. A debt from flying is held against the ship you committed it in,
and is said only while you fly that ship. A debt from on foot follows you into any ship. A bounty the
game has not confirmed is not counted.

```text
You owe Sirius Inc 150 credits in fines on this ship.
You owe Turner Research Group 1,000 credits in bounties on foot.
```

One line per arrival, naming the largest debt, and at most once an hour for each system. A payment
clears that faction's debt in full. Paying a faction's bounties also clears its on-foot fines. Losing a
ship clears its debts, and selling a ship clears them too; dying on foot does not clear on-foot debts. Nothing is said while d47 is catching up
on older journals. Switching this off silences this warning and nothing else.

#### Crimes as they happen {#crime-committed}

When you commit a crime the game has not yet confirmed, when a faction turns hostile, and when a
bounty is confirmed ([#2873](https://github.com/dseelinger/d47/issues/2873)). Elite 4.5 writes each
crime's factions in a `Jurisdictions` array, with `Confirmed` and `Hostile` on each entry. The setting
is "Crimes as they happen", on by default.

```text
Unconfirmed bounty with Turner Research Group, 1,000 credits. Leave unreported and it lapses.
Unconfirmed fine with Sirius Inc, 400 credits. Leave unreported and it lapses.
Turner Research Group is now hostile.
Bounty confirmed with Turner Research Group, 1,000 credits.
```

The first unconfirmed crime against a faction is said. Later ones against the same faction add to a
running total and are not said. A faction turning hostile is said once, in the same line when it
happens on the same crime. The totals are dropped on entering supercruise, on a jump, on dying and at
the start of a session, because the journal writes nothing when an unconfirmed bounty lapses. They are
kept in memory only, and *"am I wanted"* reads them (see `get_crime_status`). Switching this off
silences these lines and not the totals. Nothing is said while d47 is catching up on older journals.

#### Sampling progress {#sampling}

Each organic specimen as it lands, with the distance you covered to get it:

```text
Stratum Paleas, 1 of 3. 2 to go, 500 metres from here. Worth 1.4 million once analysed. No first footfall bonus.
Stratum Paleas, 2 of 3. 556 metres from the last one. 1 to go, 500 metres from here.
Stratum Paleas analysed. That run is complete. Worth 1.4 million. No first footfall bonus. 21.4 million unsold. One species left on this body.
```

The first specimen line says what the run will be worth once analysed, as the analysed line does. The analysed line then adds what the species is worth, whether the first footfall bonus applies,
and your unsold total, where D47 has a value for it. Where Elite has counted the body's biological signals, it ends with how many species are left on the body; the analysis that completes the last one says the body's total in place of the unsold total.

The distance is what the callout is for — you can see the genus and you can count to three, but nobody can
judge four hundred metres across a ridge, and getting it wrong wastes the sample. While specimens
remain, the callout also says the genus' colony distance from here, which is how far the next one must
be from every earlier one. See [Exobiology](exobiology.md).

#### Far enough to sample {#sampling-range}

While a set holds one or two specimens, once you are the genus' colony distance from every specimen in
it, measured along the surface:

```text
Far enough for the next Stratum Paleas sample.
```

If you then come back inside that distance of any specimen in the set:

```text
Too close again for Stratum Paleas.
```

Going out again says the first line again. After the first "Far enough", a crossing counts once you are
20 metres past the distance: 20 metres inside it for "Too close again", 20 metres outside it for "Far
enough" to be repeated. Each line is said at most once every 30 seconds for a set. The next specimen
starts over, so "Too close again" is never said until you have been far enough from that one too. Two
genera open at once are followed separately.

In flight, in the ship or the Nomad, only the first "Far enough" after a specimen is said: passing over a
specimen is not walking back to it. Anything else waits until you land, and is said then if it is still
true. Both lines are silent while Elite reports no surface position, and for a set where any specimen was
taken without one.

#### Abandoned samples {#sampling-abandoned}

The genetic sampler holds one species. When you log a specimen of a different species while a set
holds one or two, that set is lost, and Directive 47 says so as the new scan lands:

```text
That abandoned your 2 Stratum Paleas samples.
```

Directive 47 cannot see the new scan coming, so this comes after the loss, not before it.

#### Unfinished samples {#sampling-unfinished}

When you leave a body while a set taken there holds one or two specimens:

```text
Leaving Smojue EB-O d6-37 AB 1 b with Stratum Paleas at 2 of 3.
```

It is said as you climb out of orbital cruise (`LeaveBody`), and when a hyperspace jump starts while
you are still near the body, since a jump from orbital cruise writes no `LeaveBody`. The jump line
comes during the countdown, while the jump can still be cancelled. Leaving does not lose the set:
the sampler keeps it until you log a different species. Lifting off and entering supercruise between
specimens on the same body say nothing.

#### Leaving work behind {#system-left}

When a hyperspace jump starts and the system you are leaving still has planets worth mapping or biology
you have not sampled, Directive 47 says how many, during the countdown while the jump can still be
cancelled:

```text
Leaving two bodies worth mapping and one with biology.
```

It gives counts only, never body names, and counts only mapping and biology: geology, unusual signals
and first discoveries are left to **FSS closed**. A planet counts for mapping on the same terms as
`get_system_worth`: at or above the "Call out bodies from (credits)" setting, not yet mapped by you, and
only with a Detailed Surface Scanner fitted.

This line and **Unfinished samples** divide the cases. A body where a set of samples is partly taken is
left out here, because that line names it. Everything else, such as a body whose biology is untouched,
counts here. It says nothing while d47 is catching up on the journal, when nothing is left, or on a
supercruise jump. A cancelled jump followed by a new one may say it again.

#### First footfall {#footfall}

The first time you step onto a body whose scan has not yet recorded a footfall there:

```text
Congratulations. You are the first human to set foot on this body.
```

With personality on and a language model set, many of these lines are said in your core's own words instead, keeping every name and number. [Variations](#variations) sets how often.

Elite writes no event for a first footfall; Directive 47 infers it from `WasFootfalled` on the
body's `Scan` and the `Disembark` that follows it. A second `Disembark` on the same body says
nothing, since the body's scan is marked the moment the first one lands.

#### First footfall on approach {#footfall-approach}

On approaching a body that has biological signals and whose scan shows nobody has walked it yet:

```text
Nobody has set foot on Smojue EB-O d6-37 AB 1 b. First footfall bonus is there.
```

Once per body per session. A body you have not scanned, or one without biological signals, says
nothing.

#### Mapped body value {#mapping}

When you finish mapping a body with the Detailed Surface Scanner:

```text
Praea Euq BF-A d95 5 e mapped, efficiently. About 2,258 Cr. About 3.3 million unsold.
```

"Efficiently" means you used no more probes than the target, which raises the value by a quarter.
Both figures are estimates: Elite writes no value for a body, so it is computed from the body's
scan (see [Journal](journal.md) for how), and "about" is said every time. The total counts only
bodies you have mapped, so Universal Cartographics pays more than it, for the stars and the bodies
you scanned without mapping. The line waits for the Detailed scan Elite writes straight after the
mapping, since that is where the body's class and mass come from.

#### Valuable bodies {#body-value}

When you scan a planet that would pay at least the [threshold](#body-value-threshold) if you mapped
it efficiently:

```text
Eorl Aod YK-D c40 2: a terraformable high metal content world, about 2.4 million if mapped.
```

It speaks on the first scan of a body in a session, of any kind, once per body. A body you map
before scanning it is left to the [mapped body](#mapping) line. Stars and belt clusters say nothing.
The figure is an estimate and includes the first-discovery and first-mapping bonuses when the scan
shows nobody has them, so a body someone else has mapped is worth less and may fall under the
threshold. Bodies in the journal backlog are recorded and not said. A ship with no Detailed Surface
Scanner fitted hears nothing, since it cannot map the body.

#### Notable bodies {#notable-bodies}

When you scan a body with a rare trait, in the FSS, the discovery scan or the Detailed Surface
Scanner:

```text
Smojue EB-O d6-37 AB 1 b: on a highly eccentric orbit.
```

Each trait is said once per body, at most three to a line, rarest first. A later scan can complete a
trait of a body scanned earlier, such as the ringed parent of a moon or the second body of a
binary, and then that body is said again with the new trait. Bodies in the journal backlog are
recorded and not said. Each trait has its own switch under the callout:

- **Colliding binaries**: two bodies sharing a barycentre whose orbits touch at their closest.
- **Shepherd moons**: a moon whose orbit lies inside its parent's rings.
- **Eccentric orbits**: an eccentricity of 0.8 or more.
- **Fast rotators**: not tidally locked, turning once in under six hours.
- **Wide rings**: a ring wider than ten times the body's radius.
- **Premium FSD injection materials**: a landable body with at least five of the six materials
  for the premium FSD injection, naming the one it lacks. With all six it says so and names none.
- **Landable with an atmosphere**: starts off.

#### High-value biology {#biology}

When you scan a landable body the FSS has already counted biological signals on:

```text
3 b could hold up to 18.2 million in biology: Stratum, Bacterium.
```

A body holds at most one species per genus. Directive 47 takes the species the body's scanned
conditions admit, keeps the most valuable one in each genus, and adds up as many genera as the FSS
counted signals, highest first. It speaks when that best case reaches the
[threshold](#biology-threshold), once per body. Once a surface scan has named the genera, the line
gives a range drawn from those genera alone. It is what the biology could fetch at best, not what the
body is worth: the species actually there may be the cheapest of its genus.

#### Geology missing from your codex {#geology}

When you scan a landable body the FSS has counted geological signals on, and its likely features
include some you have not logged in the codex for the region you are in:

```text
B 3 could have water ice fumaroles or water ice geysers, not in your codex for this region.
```

It names up to three, in table order, and counts the rest. It says nothing until your codex history
has loaded, and speaks once per body.

#### New codex entries {#codex-discovered}

When you log a new codex entry of any kind, a star, a planet, an organic, a geological feature or an
anomaly:

```text
Discovered T Tauri Star and Q09-Type Anomaly.
```

Entries logged in the same moment make one line. It says nothing for an entry you had already logged,
for an entry with no name, or while the journal is being read on start. It is separate from
[possible region firsts](#region-first), so either can be turned off alone; when both apply, the
region-first line comes first. Nothing leaves your machine.

#### Possible region firsts {#region-first}

When you log a new organic, geology and anomaly, Guardian or gas giant codex entry that the Canonn table
shipped in this build does not list for the region you are in:

```text
No Commander has reported Fonticulua Fluctus - Yellow in the Inner Orion Spur. It may be a first for the region. Say 'report it to Canonn' and I'll send it.
```

For an organic entry the table has no report of in any region, it says "anywhere" and "a first in the galaxy"
instead. Geology and anomaly, Guardian and gas giant entries get the region line only, and only when the
table has a report of the entry in another region. It says nothing when the region is listed, for stars and
other planets, for an entry you had already logged in that region, or for a repeat in the same session.
A short rising fanfare plays just ahead of the line, whatever the Sound cues setting says; replace it with files in
`data\audio\alerts\region-first\`. The line cuts in ahead of other callouts and is said in your core's own words, keeping the entry, the
region and the "may be", and ending with the offer word for word. It waits until your codex history has
loaded. The table is only as current as the build, so the line says "may be". The line itself sends
nothing; a find leaves your machine only when you ask for it to be
[reported to Canonn](#report-region-first).

Each possible first is also kept, per Commander, in `data\region-firsts.json`, whether or not this
callout is on. It is judged once, when the entry is first seen, against the table shipped in that
build, and the record keeps the table's date. A later build whose table lists the region does not
remove it. On the first start with this record, every earlier entry the current table does not list
is recorded too. A [Commander's log](logbook.md) says "Logged a possible region first" or "Logged a
possible first in the galaxy" for the entry, in place of "Logged a codex entry".

#### Reporting a region first to Canonn {#report-region-first}

Say "report it to Canonn", "report that to Canonn" or "report my region first" and D47 sends the newest
possible first you have not reported to [Canonn](https://canonn.science), so the find is in their codex
record under your name. Speech-to-text writes the name as "cannon", and that works too. Only you can ask
for this: the language model is refused if it tries.

What is sent, in one request to `us-central1-canonn-api-236217.cloudfunctions.net`, the host the
[earlier biology finds](galaxy.md#earlier-biology-finds-from-canonn) are read from:

- the `CodexEntry` line from your journal, as Elite wrote it;
- the system's name and its position, the body, and the latitude and longitude;
- your Commander name as the game gives it now, so Canonn credits the find to you;
- the D47 version, that the game is on PC, and whether it is Odyssey.

The replies:

```text
Sent to Canonn.
I could not reach Canonn just now.
There is no region first waiting to be reported.
That region first was already sent to Canonn.
I need your Commander name from the game first.
I have no region first for that entry in that region.
That region first has no journal line or position to send.
A region first is being sent to Canonn now.
```

"Sent to Canonn." means Canonn answered; it does not confirm that Canonn recorded the find. A find is
marked as sent in `data\region-firsts.json` and is never sent twice. When the request fails, the find
stays waiting and can be asked for again. A find from a journal that never said where its system is
cannot be sent, because Canonn needs the position. Nothing is sent for a find you do not ask to
report. The **Privacy and egress** section of the panel lists it as Region first reports.

#### Surveyed biology on arrival {#surveyed-biology}

When you arrive in a system, from the [galaxy search](galaxy.md):

```text
Commanders have surveyed biology here: 3 b at 15 million, 3 c at 12 million.
```

Directive 47 asks Spansh which bodies in the system have reported biology, and names those whose
surveyed species together reach the [threshold](#biology-threshold), highest first. It says nothing
when none do, when the lookup fails, or when the answer arrives after you have jumped to another
system. A body named here is not said again by the [high-value biology](#biology) callout when you
scan it, and a body that callout has already named is left out here.

The lookup sends the system's address to spansh.co.uk on every jump while this callout is on. The
**Privacy and egress** section of the panel lists it under galaxy search.

#### Earlier biology finds on mapping {#earlier-finds}

When you map a body with biological signals, the Science Officer names the variants other Commanders have
logged on it in [Canonn's records](galaxy.md#earlier-biology-finds-from-canonn):

```text
Commanders have logged earlier finds on this body: Bacterium Aurasus - Green, Stratum Tectonicas - Lime, Osseus Fractus - Indigo and two more.
```

The variants with the most finds come first. Up to three are named and the rest are a count. A body
with no finds says nothing, and each body is named once a session. The line is said once the answer
arrives, if you are still in that system. The setting is "Earlier biology finds on mapping", on by default.

Directive 47 asks when a body's surface signals are found, not on arrival, so the name of a system you
only pass through is not sent. One request covers the system, and a system is asked at most once a
session. The **Privacy and egress** section of the panel lists it as Earlier biology finds.

#### Trading Mode {#trading-mode}

When you are docked with a route plotted, from the [galaxy search](galaxy.md):

```text
Best cargo for Sothis: Gold to Sothis Mining Post, 8,204 Cr a tonne, 2.3 million for 280 tonnes; then Silver to Newholm Station, 5,110 Cr a tonne, 1.4 million for 280 tonnes.
```

Directive 47 asks Spansh for the markets in the last system on your route — not the next jump — and
ranks what the market you are standing in sells against what they pay for it. It names the two
commodities that earn the most, the station at the destination that pays, the profit a tonne, and the
total for the hold. The tonnage is what you could actually move: the free hold, the supply here, or
the demand there, whichever is least. When nothing there pays more than it costs here, it says so:

```text
Nothing here sells at a profit in Sothis.
```

The free hold is your cargo capacity less the limpets aboard, and the callout stays silent below the
[hold it needs](#trading-mode-min-hold). It speaks once for each pair of station and destination, so
plotting the same route again from the same pad says nothing, and it uses the price age, large pad,
planetary and star distance filters saved on the Trade route page. Your credit balance is not read
anywhere in Directive 47, so the ranking never considers what you can afford.

The lookup sends the destination system's name to spansh.co.uk while this callout is on. The
**Privacy and egress** section of the panel lists it under galaxy search.

#### Unusual signals {#unusual-signals}

As the FSS finds them, Directive 47 says when a system has notable stellar phenomena and when a body has
Guardian or Thargoid signals:

```text
Notable stellar phenomena in this system.
A 4: two Guardian signals.
B 1: Thargoid signals.
```

The phenomena line is said once per system, however many `Codex` signals the FSS lists. A Guardian or
Thargoid line is said once per body and kind, from whichever of `FSSBodySignals` or `SAASignalsFound`
comes first, and names the count when it is above one. Combat and carrier signals are not said. What d47
read from the backlog at startup is not said again. It reads the journal only.

#### Guardian sites {#guardian-site}

On approach to Guardian ruins or a Guardian structure, Directive 47 says the site's type, then its logs or
what it gives:

```text
Guardian ruins, Beta type. Eight logs at this site.
Guardian ruins, Beta type. Two logs here you have not decoded: two History. Bring a Guardian Casket and a Guardian Totem.
Guardian ruins, Beta type. Nothing left to decode at this site.
Guardian structure, Turtle. Module blueprints, needs a Guardian Relic.
Guardian structure, Turtle. Module blueprints, needs a Guardian Relic. I have no record of its logs.
Guardian ruins. I have no record of this site.
```

With Ram Tah's ruins mission live, ruins give the logs you have not
[marked decoded](guardian-logs.md) there and the items to bring, naming at most three and counting the
rest. With the logs mission live, a structure adds the same sentence. A body can hold a second structure
whose logs D47 does not have: there it says the layout, taken from the approach, and with the logs mission
live that it has no record of its logs. A site is said once in a game
session, and an approach read from the backlog at startup is not said. It reads the journal and the
tables shipped with D47.

#### Decoded Guardian logs {#guardian-log}

When you scan an obelisk at Guardian ruins from the SRV, Directive 47 marks the log you decoded where the
site, the items in your SRV and the pattern material leave only one, and says so. Where more than one
fits, it names up to three and marks nothing. With this off, no log is marked from a scan.

```text
The ruins log History 8 is marked decoded. 20 History logs remain.
That scan fits more than one ruins log: History 8 and Technology 7. Say which you decoded and I will mark it.
```

It waits up to five seconds for the pattern material. Guardian structure logs are not marked this way.
See [Guardian logs](guardian-logs.md).

#### Undiscovered systems {#discovery}

On arrival, the game auto-scans the star you jumped to:

```text
Congratulations. You have discovered a new system.
```

`WasDiscovered` is false until a Commander sells data on the star — it means nobody has sold it, not
nobody has been there. The callout fires on the arrival star's own autoscan only: a `NavBeaconDetail`
scan can carry the same flag in a populated system, and a scan of any other body in the system is not
the arrival.

#### FSS closed {#fss-close}

When you close the FSS, Directive 47 says what in the system is still worth doing, in the order
`get_system_worth` gives:

```text
Worth doing here: A 2 biology, up to 14 million; A 3 to map, first mapping; notable stellar phenomena; and two more. Six first discoveries.
```

It names at most three items and counts the rest. A body or signal whose own line (value, biology,
geology or unusual signals) was said in the last 60 seconds is counted but not named again. It says nothing when nothing is left,
and when the FSS was already open as d47 started. Reopening and closing the FSS says it again only if
the list has changed. It reads the journal only.

#### F and G stars {#organics-stars}

On arrival at an undiscovered F or G star (including the white supergiant forms), the game's autoscan
of the arrival star triggers:

```text
Class F star. Worth a full scan for organics.
```

With personality on and a language model set, many of these lines are said in your core's own words instead, keeping every name and number. [Variations](#variations) sets how often.

In a sample of 322,892 fully scanned systems, F and G systems had a body with four or more organic
signals about twice as often as K systems. Undiscovered means nobody has sold data on the star, which
does not prove that no organics were logged there. It is said once per system, whether or not
**Undiscovered systems** is on, and reads only the journal.

#### Unrecorded targets {#unrecorded-target}

When a system is targeted for a jump, by hand or by a plotted route moving to its next hop, D47 asks
Spansh about it once per session. When Spansh has no record of it, D47 plays a short chime and says,
before the jump:

```text
Next jump: undiscovered system.
After this jump: undiscovered system.
```

The second line is said while a hyperspace jump is under way, when the target is the hop after the
one being flown. Spansh holds what Commanders running an uploader have sent, so no record on
Spansh does not mean nobody has been there. Nothing is asked while you are in a populated system, or
about a system you have already visited, by Elite's visited-systems list or this session's journal.
Nothing is said when Spansh has a record, when the lookup fails, or when the target has changed, the
jump has started or you have arrived by the time Spansh answers. Replace the chime with files in
`data\audio\alerts\no-record\`.

#### Unscanned targets {#unscanned-target}

Off by default. With **Unscanned targets** on, a targeted system that Spansh holds without a full scan
is said before the jump, under the same rules as **Unrecorded targets**: once per system per session,
no chime, nothing from a populated system or about a system you have visited, and "The system after
this jump" in place of "Next system" while a hyperspace jump is under way:

```text
Next system has 25 unscanned bodies.
Next system has unscanned bodies.
```

Nothing is said when the known bodies reach the body count, or when the system is populated. Most
Spansh records outside inhabited space carry no body count, so D47 often leaves
the number out. Each row silences only its own line.

#### Picking up where you left off {#continuity}

One line at the start of a session — a greeting on your own clock, and a readiness:

```text
Good evening, Commander. Ready to go.
```

That is the whole of it, since 2026-08-21. It used to carry how long you had been away, the
engineer in the system you were sitting in, and the top three items of your checklist read out in
full — *"Top of your list: Grade 5 Efficient Weapon on 2F Pulse Laser on Hammer (Type-11
Prospector); then…"* — which is long, and arrives while you are still putting the headset on. If
you want to know about your [checklist](checklists.md), ask; it is all still there.

It waits a few seconds after launch so the journal backlog has been folded, says its line once, and
does not speak again for the life of the process. With a stock core such as COVAS aboard it is not said.

The first sentence is written by Directive 47. The second is one of ten: *"Ready to go."*,
*"Standing by."*, *"Ready when you are."*, *"All systems ready."*, *"Ready for orders."*,
*"Let's get to work."*, *"Good to have you back."*, *"At your service."*, *"Let's fly."* and
*"Standing by for orders."* The pick varies between launches. Where a persona is on, the core may
reword the first sentence in its own voice and keeps the picked sentence exactly; with personality
off both are said as written.

#### Last session recap {#recap}

One line after the opening line, about the last session: where it ended, the ship or suit, and the
most notable rank, engineer, death, rebuy or interdiction in it.

```text
Last session you finished docked at Garay Terminal, Deciat in the Python "Directive", and earlier you were promoted: Combat Rank 5 of 13, Master.
```

Directive 47 writes that line from the journals of the session before this launch, from its
`LoadGame` to its last event. Started while Elite is running a game session, D47 recaps that session
instead, and the line opens *"Earlier this session"*. A session whose journal stops without a `Shutdown`
counts as over while Elite is not running, or once the game opens a new journal. With a language model
and personality on, the core aboard always says it again in its own voice, keeping every name and
figure; that is one priced call per launch, counted in spend. With no model, or personality off, the
line is said as written. Your Backstory and the active story are not sent with it.

It is not said when there is no earlier session in the last eight journals, when that session holds
nothing beyond where it started and ended, or with a stock core aboard. Turn it off with the `recap`
row; the **Last session recap** entry under **Privacy and egress** goes silent with it.

#### Story objectives {#adventure}

An objective of the story you are following, said when you reach the place it waits for
(list.md Phase 47). A short story is one the core tells you across a flight — a spine,
a handful of objectives, each anchored to a real place by the one thing the journal can prove: you
arrived in a system, docked at a station, landed on or scanned a body, or were promoted. The
Stories tab is where you ask for one; this is the voice it reaches you by.

**A short acknowledgement lands the moment the objective fires** — one of ten stock lines
(*"That's it."*, *"There it is."*) followed by what you did: *"That's it. You docked at Ossen's
Lantern."* — so you know at once that you did the thing, rather than sitting through the wait
below wondering. Where the objective has no name to say, you hear the stock line alone. It is never
written by a model and never rewritten by one: a
round trip is the delay it exists to arrive ahead of. The objective itself follows when it is ready.

The objective waits twenty seconds after it fires, so the line is not read over the jump it arrived
on and three objectives in a minute are not three model calls. An objective that comes due while you are
being interdicted or the game says you are in danger is **held until you are clear**. Then only its
hand-off is said, unless it offers a choice or ends a chapter, which are said in full; one that a later
objective has overtaken is not said. The story is still in the conversation, so ask and the core
picks it up. The opening, said when you
accept a story, does not wait: you just pressed Begin.

With a language model configured the core aboard says the objective in its own voice, keeping every
fact in it and adding none; without one, or with personality off, the authored line is read as
written. The core knows what you know: the story's premise and stake ride with every turn, the
turn and the ending arrive only when their objectives fire, and the objectives ahead never do — so it can
foreshadow, because the lines it was given do, and it cannot spoil what it has not been told.

```text
Ossen's Lantern. The nebula is what is left of the star this white dwarf used to be. Scoop here.
```

Off leaves the story in the conversation and stops it being read out — the acknowledgement with
it, since both belong to this callout.

#### Backstory reminder {#backstory-nudge}

After an objective whose function is a turn or a setback, one more plain line says the story has turned and your Backstory still describes
where it began. It is said only when a Backstory is set and only if the objective itself was said. No model is called and nothing writes to your Backstory.

While an objective is between firing and being said, the Stories tab shows that the core is
composing, on the desktop window and in the headset alike.

#### Community Goal sales {#community-goal-sales}

After every sale of the Community Goal commodity, where that leaves you this session, net of what
the cargo cost ([#296](https://github.com/dseelinger/d47/issues/296)). The total rather than the
sale, because the sale's own figure is on your screen at that moment and the running position is
not.

```text
That's 2.1 million this session.
```

The commodity is the one the saved Community Goal search names, Palladium, and the figures come from the ledger described on the
[community goals page](community-goals.html). Nothing is said while d47 is catching up on a journal
it did not watch being written. Switching this off stops the sentence and nothing else: the ledger
keeps counting for the page and for *"how have I done today"*.

#### Community Goal expiry {#community-goal-expiry}

When a community goal you have joined has eight hours or less left
([#640](https://github.com/dseelinger/d47/issues/640)). A goal counts when you have contributed to it
or joined it and not been paid, it is not complete and it has not expired. Hours are rounded down,
and the line says one hour at the last.

```text
The Hope of the Void community goal ends in 7 hours.
```

It is said once for each goal until d47 is restarted, and says only that the goal ends soon: the
journal does not record whether your vouchers are handed in. A goal already inside the eight hours
when d47 starts is said on the first tick after it has caught up. Nothing is said while d47 is
catching up on a journal it did not watch being written. Switching this off silences this warning and
nothing else.

#### Colonisation deadlines {#colonisation}

At a colonisation claim, the beacon and primary port deadlines and, when you are in no squadron, the
squadron rule ([#580](https://github.com/dseelinger/d47/issues/580)). Reminders follow two hours
before the beacon deadline and at seven days and 48 hours before the primary port deadline. When a
construction site's depot reports, it says how many trips the remaining tonnes need in this ship. It
is on by default.

```text
You have 24 hours to deploy the beacon in Wolf 359, and four weeks to finish its primary port.
```

The rules and the date they were checked are on the [colonisation page](colonisation.html).
Switching this off silences all of it and nothing else.

#### Fighter pilot {#fighter}

Your active hired pilot says so when the fighter launches, docks, is lost or is rebuilt
([#848](https://github.com/dseelinger/d47/issues/848)). It is on by default.

```text
Fighter away. I'll stay on your wing.
```

The line is in the pilot's own voice and says only what the journal states. When you launch the fighter
and fly it yourself, the pilot says they have the ship instead. Nothing is said while no pilot is
assigned to the fighter bay, and nothing is said on a timer while the fighter is out.

#### Discord mention {#community}

One line pointing at the D47 Discord, said once every 14 days. The first mention comes 14 days
after the first launch with this row on.

```text
If you have a question or an idea for me, the D47 Discord is where the other Commanders are.
```

It waits for a quiet moment: at least 10 minutes into the session, and docked, landed or in
supercruise for 90 seconds. It is said at most once per launch, and by whichever core is aboard.

At each launch the In Ship transcript also shows one line from the core, written and not spoken:

```text
Join the D47 Discord to ask questions, report bugs and meet the other Commanders.
```

"D47 Discord" in either line is a link. The row is "Mention the Discord", on by default, and it
turns off both lines. Neither line appears while Speak without being asked is off.

#### Break reminder {#session-length}

A reminder to take a break, said once, when a session has run for the length you choose: 2, 3, 4 or
6 hours, 4 by default ([#641](https://github.com/dseelinger/d47/issues/641)). It is off by default.

```text
You have been flying 4 hours, Commander. Time to take a break.
```

A session starts at the latest `LoadGame` in the journal and ends at `Shutdown`, or when the game opens
a new journal before the next `LoadGame`. Nothing is said while Elite is not running. Starting the game
again re-arms the reminder. Restarting d47 in the middle of a session keeps the start the journal
recorded. Nothing is said while d47 is catching up on a journal it did not watch being written. It is
separate from the welcome-back line, so either can be switched off without the other.

#### Carrier jumps {#carrier-jumps}

The carrier captain speaks when you plot your own carrier's jump, and again when the carrier arrives.

```text
Jump plotted for LTT 7786, Commander Fixture. We will be under way on your order.
We've arrived at LTT 7786, Commander Fixture.
```

Aboard, the arrival line is said when the jump ends. Away from the carrier, it is said a little over a
minute after the carrier leaves. It is said only when the carrier is seen at its booked destination
within ten minutes of the booked departure. A carrier first seen there at a later login clears the
booking without a line. One jump gets one arrival line. A squadron carrier is not announced, and
nothing is said while d47 is catching up on a journal it did not watch being written.

#### Carrier fuel {#carrier-fuel}

When your own carrier's tritium is less than two full-range jumps at its current load, the carrier
captain says so, on docking at it and on plotting its jump
([#834](https://github.com/dseelinger/d47/issues/834)). A full jump costs
`5 + range × (25,000 + used + tritium) / 200,000` tonnes, where used is the carrier's capacity less
its free space, so the threshold moves with the load. The formula is an estimate fitted to a measured
Sol to Colonia plot ([#25](https://github.com/dseelinger/d47/issues/25)), within about a quarter.

```text
Sacred Fire has 150 tonnes of tritium; a full jump at this load burns 88.
```

It is said once for each tritium reading, and again after the game is loaded. Where the carrier has
jumped since the reading, the line adds how old the reading is and that the tank can only be lower.
A squadron carrier, or one you do not own, is not announced. Nothing is said while d47 is catching up
on a journal it did not watch being written.

#### Ship transfers {#ship-transfer}

When a ship you transferred arrives, D47 says so. Elite writes no event on arrival, so the time comes
from the transfer: the event's timestamp plus its transfer time.

```text
Your Type-6 Transporter has arrived at Jameson Memorial.
```

With personality on and a language model set, many of these lines are said in your core's own words instead, keeping every name and number. [Variations](#variations) sets how often.

The line uses the ship's own name where the fleet has one. It is said once. A transfer still in
transit when d47 restarts is announced on time; one that fell due before d47 finished catching up on
the journal is dropped without a line, and a transfer time of zero says nothing. Switch it off with
the Ship transfers row (`Callouts.ShipTransfers`), under Plans and reminders, or say "stop calling out
ship transfers".

#### Free Lynx Highliner {#lynx-highliner}

Frontier put the Lynx Highliner in Elite's store for 0 ARX, and nothing in the game points to it. When
your journals show you have never had one, D47 says so at the start of a session.

```text
The Lynx Highliner has been free in Elite's store, and I don't see one in your fleet. If it is still offered, you can claim it there.
```

D47 cannot see the store, so it does not say the offer is still open. If you have claimed the ship there
and not yet taken delivery at a shipyard, your journal does not show it and you can still hear the line.

It is said once for each Commander, ever. It is not said when you fly or store a Lynx Highliner, or when
any of your journals shows one redeemed, bought or sold. It waits until D47 has read your older journals,
and for a later session when no journal lists your stored ships yet. Elite writes that list when you
open a shipyard. Switch it off with the Free Lynx Highliner row (`Callouts.LynxHighliner`), under Plans
and reminders, or say "stop calling out the Lynx Highliner".

#### Carrier upkeep {#carrier-upkeep}

When your own carrier's balance covers less than four weeks of upkeep, the carrier captain says so,
on docking at it and on plotting its jump ([#835](https://github.com/dseelinger/d47/issues/835)).
The balance is the recorded one less the weekly upkeep for each weekly tick since.

```text
Sacred Fire's account covers three more weeks of upkeep at 9,700,000 a week.
```

Where upkeep has been taken off the recorded figure, the line adds that it is the recorded balance
less the upkeep since. It is said once for each recorded balance, and again after the game is loaded.
Nothing is said before d47 has a weekly figure, for a squadron carrier or one you do not own, or
while d47 is catching up on a journal it did not watch being written.

#### Carrier payroll {#carrier-payroll}

The first time you dock at your own carrier after the weekly tick (Thursday 07:00 UTC), the carrier
captain mentions that the week's payroll has gone out, made out to the name Elite has on file for the
captain ([#1184](https://github.com/dseelinger/d47/issues/1184)). What the captain says about the name
depends on the Captain name setting. The comparison ignores case and surrounding spaces, and the first
or last word of Elite's name counts as the same name.

```text
Setting empty:      Payroll's gone through, Commander Hale. Made out to me, Jane Doe.
Setting "Doe":      Payroll's gone through, Commander Hale, made out to me, as it should be.
Setting "Reyes":    Payroll's gone through. The cheque says Jane Doe, of course. My nom de plume.
```

Where d47 knows the carrier's weekly upkeep, the line adds it as the carrier's upkeep, not the
captain's pay. It is said once for each tick week, including after d47 restarts, and after the
captain's welcome. The captain also answers questions about the payroll or the Elite name in line with
the table. Nothing is said for a jump request, for a squadron carrier or one you do not own, when
Elite names no captain, or while d47 is catching up on a journal it did not watch being written.

#### Reminders {#reminders}

A reminder waits for a moment in the game and is said once when the journal reaches it
([#642](https://github.com/dseelinger/d47/issues/642)). The moments are your next docking, docking at
a named station, arriving in a named system, docking at your own carrier, your hold becoming empty or
full, a named material reaching its capacity, and your next session.

```text
You asked me to remind you when you docked. Buy limpets before you leave.
```

The first sentence is about the moment, and the core aboard may say it in its own words. The rest is
your sentence, said exactly as you gave it and never sent to a language model. Station and system names
match the whole name, ignoring case. A squadron carrier is not your own carrier. The hold and material
moments are the change, not the state: a reminder for a full hold set while the hold is full waits for
it to empty and fill again, and none is said before d47 has read the hold. Nothing is said while d47 is
catching up on a journal it did not watch being written.

Reminders are kept per Commander in `journal-reminders.json` in the `data` folder, and another
Commander's are never said. A reminder that has been said is removed at the next game load.

#### Mission hand-ins and expiry {#missions}

D47 speaks about the missions on your [mission board](missions.html) at six moments
([#662](https://github.com/dseelinger/d47/issues/662)). Docking where one or more missions hand in
says how many and what they pay together. Undocking from that station with one still unclaimed says
so. An hour before a mission expires, and again ten minutes before, it names the mission. When the
hold first covers a collect, mining, altruism or piracy mission, it says the cargo is aboard and where
to hand it in. When you accept a mission whose passengers are wanted, it warns you.

```text
Two missions conclude here. 2.9 million waiting.
```

When the cargo of a collect, mining, altruism or piracy mission is all aboard, D47 says so once, and
where it goes. Delivery and smuggling missions load their cargo on accept, so they are not announced.
A hand-in in another system also offers to plot it:

```text
All 20 tons of Gold aboard. Hand in at Jameson Memorial in Sol. Say plot it to set the course.
```

When you accept a mission whose passengers are wanted, D47 says so at once, while you are still docked
and can abandon it ([#3027](https://github.com/dseelinger/d47/issues/3027)). The mission's title does
not say that they are wanted. Each such mission is named, once:

```text
The passengers for Transport Mira Voss are wanted. A security scan can put a bounty on you.
```

A mission accepted before D47 started is not mentioned.

A mission counts as handing in only when it can be handed in now. A courier or passenger mission is
ready on arrival. A cargo mission (collect, delivery, altruism, mining, piracy, smuggle) waits until
the ship's hold holds the commodity still owed in full, shared out across missions for the same
commodity soonest expiry first; a part load, an unknown hold or the SRV's manifest is not ready. Any
other mission, such as a kill, salvage or on-foot mission, waits until the game redirects it, which
it does when the work is done. A mission that is not ready is not counted, so with none ready, docking
and undocking say nothing.

Docking anywhere else says nothing, and neither does a mission you have already handed in. Each
expiry warning is said once per mission. A mission already inside the hour when D47 starts gets no
hour warning, and gets the ten-minute one only if that mark passed less than a minute ago. The
warnings are fixed at an hour and ten minutes. Switching this off stops all six and leaves the
mission board as it was.

On accepting a mission with an expiry, D47 asks the galaxy search how far the destination is
([#666](https://github.com/dseelinger/d47/issues/666)), divides by your ship's jump range and allows
five minutes a jump. Only when that is longer than the time left does it speak:

```text
Wadjuk is about 40 jumps. That's tight for a 12-hour deadline.
```

A trip that fits and a destination whose position cannot be found both say
nothing. The lookup runs off the game's tick, so it never delays other callouts.

When a mission is redirected, D47 also says where the hand-in moved
([#663](https://github.com/dseelinger/d47/issues/663)):

```text
Mission done: Courier 4. Hand-in moved to Jameson Memorial in Sol. Say plot it to set the course.
```

Saying "plot it", "plot the hand-in" or "set course for the hand-in" then plots that system, or copies
it to the clipboard when auto-plot is off. The offer stands until another redirect replaces it or the
mission leaves the board, and nothing is plotted until you say so.

When the new hand-in is in the system you are in, D47 says where it moved and makes no offer. When you
are on foot or in the SRV, the offer waits until you board the ship:

```text
Hand-in for Courier 4 is in Sol. Say plot it to set the course.
```

#### Your core's own subject {#domain}

Some cores pay attention to a subject of their own, and remark on it with a figure from this session
([#611](https://github.com/dseelinger/d47/issues/611)). The subject comes from the core's tagline.
Quartermaster, *"Efficiency in ledgers"*, says what the session is earning: after a sale, a paid
mission, a cashed voucher or sold exploration or organic data, once the session is at least thirty
minutes old and has earned something, and at most once an hour.

Sentinel says what combat is earning: after a bounty, a combat bond or a cashed voucher, under the
same thirty-minute and once-an-hour limits, from bounties, combat bonds and vouchers alone
([#613](https://github.com/dseelinger/d47/issues/613)). Kills stay with the kill callout.

Chart, *"Correction"*, says what exploration is earning, cartographic and organic data together, and which of the two paid more: after sold exploration or organic data,
under the same limits
([#614](https://github.com/dseelinger/d47/issues/614)). Mender, *"Preservation"*, says what repairs
have cost this session, after a repair once the total reaches 100,000 credits, at most once an hour.
Archivist, *"Accuracy"*, counts the firsts this session: arrival stars nobody had discovered, first
footfalls, and bodies mapped before anyone else had, after the third first, at most once an hour.

```text
4.2 million credits an hour this session, the largest share from trade. At the last count it was 3.8 million an hour.
```

```text
1.2 million credits an hour in combat this session, the largest share from bounties.
```

```text
900,000 credits an hour from exploration this session, the largest share from exobiology.
```

```text
300,000 credits on repairs this session.
```

```text
4 firsts this session: 2 undiscovered stars, 1 first footfall, 1 body mapped first.
```

The figure is worked out from the journal; with a language model configured the core says it in its
own voice, keeping every figure and adding nothing. Warden and every core you write have no subject
and say nothing here. Choosing a core never switches this row on or off, and it is silent with
personality off.

#### Notable ships {#notable-ships}

The core aboard remarks when a notable ship hails nearby ([#1444](https://github.com/dseelinger/d47/issues/1444)):
a wedding or funeral convoy, a nomad convoy, a refugee flotilla fleeing a war, a tour liner, a protester,
a propagandist or a security academy training flight. It reads the ship's own message key, so it speaks
whether or not NPC messages are read aloud, once per kind per game session. The remark names the kind and
nothing from the message. With personality off the authored line is said as written. **Notable ships** in
the callout settings turns it off.

### Settings

#### Speak without being asked {#enabled}

Off means Directive 47 only ever answers. Every line on this page stops with it, the
chatter and the Narrator included. Answers to what you ask keep working.
While you are away, these lines are not spoken on a voice that charges; see
[Away after (minutes)](privacy.md#away-minutes).

> "stop calling things out"
> "start calling things out"

#### Variations {#variations}

A percentage from 0 to 100, default 75. It is the chance that a line which can be varied is put to your
language model and said in the speaker's own words; the rest are spoken as written. One setting covers
the callouts that can be varied, such as the session greeting and kills, the stock lines that Elite's
NPCs, stations and carrier crews say, and the replies to ship controls.

At `0` none of those lines is put to the model. At `100` all of them are. A line is still spoken as
written when no model is set, when the model does not answer within four seconds, or when its answer gets
a fact wrong, so you may hear fewer reworded lines than the number says. Your core's own lines are also
spoken as written while a stock core is aboard. A higher number makes more language model calls.

Some lines are put to the model at every percentage, `0` included:

- idle remarks, the Narrator and a speaker's remark on repeating themselves;
- promotions, a codex entry that may be a first for its region, and notable ships;
- the recap of your last session and the figures your core pays attention to;
- briefings from your Power's handler and your campaign contacts, and a mission line tied to your story;
- the stock lines your own carrier sends by radio, except its greeting as you dock, which is always "Welcome
  back" and your name.

A message another player typed is never reworded, at any percentage, and neither is a callout that is
always said as written, such as fuel, danger and route progress. A station's notice that you have entered
or left the no-fire zone can be varied, and a wording that gets the notice wrong is not said.

The row is hidden while **Speak without being asked** is off. It is greyed out while **Personality** is
off, when every line is spoken as written.

#### Route progress interval {#route-interval}

In jumps. The right answer depends entirely on the trip: every 3 jumps is reassuring over 20 and
unbearable over 300. Set it to `0` to silence the progress line and the warning of a hazard further along the route,
keeping the warning for the next jump.

#### Hyperspace tunnel delay {#long-jump-threshold}

In seconds, counted from entering hyperspace.

#### Biology threshold {#biology-threshold}

In credits, default 10,000,000. The least best case the [high-value biology](#biology) callout says,
and the least surveyed value the [surveyed biology](#surveyed-biology) callout says.

#### Valuable bodies threshold {#body-value-threshold}

In credits, default 500,000. The least a planet would pay if mapped efficiently before the
[valuable bodies](#body-value) callout says it when scanned.

#### Trading Mode hold {#trading-mode-min-hold}

In tonnes, 1 to 50, default 25. [Trading Mode](#trading-mode) says nothing when your cargo capacity
less the limpets aboard is under this, which keeps it quiet in a ship you are not trading in. It also leaves out a
commodity it could move fewer tonnes of than this, and says nothing when that leaves none. Asking for the
best cargo still names it.

#### Home system {#home-system}

Where you consider home, for the arrival callout. It is per Commander: each Commander on the
machine has their own, and it is blank until they set one. There is no
default — no journal event reports that.

Ask for it, and D47 answers without a language model:

> "what's my home system" / "where is home"

```
Your home system is Sol.
```

---

**The model can ask what Directive 47 is watching for; it cannot switch a warning off.** Every
toggle here is changeable from the panel, by a bound key, or by saying one of the phrases above —
and not by anything the model calls. Directive 47 reads in-game messages from anyone in range,
and a model that could disable the interdiction warning is one that could be told to by the
Commander doing the interdicting.

#### In Ship chatter {#ambient}

It is silent while Elite is not running.

**Who it is: your core and your crew** — the voices inside your ship, as against the
[NPC chatter](#npc-chatter) below, which is everybody outside it. Only the AI speaks unasked; your
crew answer on comms.

The occasional in-character line **to you**, said because *nothing* has happened. Everything else
on this page speaks because something did. Spoken to you rather than narrated, on purpose: the
brief tells the core it is talking to its Commander, not describing the view, so a remark is a
short aside in the cockpit and never a scene from a novel.

Three rules keep it from being noise. It waits out an interval — and that interval is a range, not
a tick: each gap lands somewhere between the least and the most time rows, five to ten minutes out
of the box, because the same voice arriving on a beat is the most clocklike thing this
app could do. Setting the two equal pins it; 0 on the least silences it. In seconds rather than
minutes because the interesting end of the range is finer than a minute.
It waits for the situation to have settled for ninety seconds rather than firing on the
transition, because Status.json changes repeatedly during an approach and a remark
about being docked that arrives as you are lifting off is worse than silence. And it never
remarks on the same situation twice running.

A fourth rule is not this feature's own: a line from inside your ship and an exchange from outside
it are never spoken back to back. That one is a rule *between* the two, and it is explained under
[NPC chatter](#npc-chatter) below.

Eight situations are covered: docked, landed, supercruise, normal space, fuel scooping, in the
SRV, on foot on a planet, and on foot in a station.

**A stock core makes no idle remarks.** While COVAS is aboard, this line, the
[opening line](#continuity) and the word on getting into or leaving a game are not said; the
[Narrator](#narrator) speaks in their place.

The core aboard writes every remark itself and it is genuinely theirs — Chart will tell you about
the sky, the Quartermaster about what the run cost. It also knows who it is flying with: your
[character sheet](conversation.md#character-sheet) goes with every remark, and your
[Backstory](conversation.md#backstory) with about one in four, so the remarks differ by who is
flying and not just by wording.

About one remark in three may touch on the system the Commander is in: its economy, the controlling faction's situation, the Power that holds it, its government, its security. It does not mention how many people live there.

**Chatter is model-written or it is nothing.** With no language model configured there are no
In Ship chatter at all, and these rows are absent from this page — a switch governing something
that cannot happen would be a switch that does nothing. The ten authored lines per situation are
what the model is shown as a sample of the register, never a stand-in read out in its place: a
remark the model did not write for this moment is not spoken.

```text
The drive note has not changed in some minutes. That is what it sounds like when it is right.
```

#### NPC chatter {#npc-chatter}

It is silent while Elite is not running.

**Who it is: anybody outside your ship** — as against [In Ship chatter](#ambient) above, which
is your own AI and crew.

Made-up radio traffic from people who do not exist: two crews on the local channel about their own
small business (sometimes something about the system: its economy, the controlling faction's situation, its population or the Power that holds it), the dock telling an invented pilot off when you are docked somewhere, and — about
one exchange in four — a line or two said to *you* over the open channel. Traffic between other people
sounds further off than a hail and has its own row, Overheard chatter, in the audio mixer.

It plays docked, in normal space and in supercruise, and never in a hyperspace jump. In supercruise the voices are other commanders crossing the system.

About one exchange in three between passers-by is about the system. Each of the others, and each one with the dock, is about one of 400 situations, such as a crate labeled "do not label". Some fit only a station, open space or supercruise, and some only a system at war, an outpost and so on. A situation does not repeat until all the others that fit the place have been used, and restarting d47 does not reset that. The last 40 names made up are not given to anybody new. A pirate, or anybody who has attacked, interdicted or threatened you in the system, is not cast as a bystander.

**You can answer them on comms.** Everyone you hear is on the System
[comms channel](comms.md#choose-who-your-comms-key-reaches) until you jump or they sign off, and a
hail moves the selection to the hailer. What you say on the comms push-to-talk goes to whoever the
System channel selects, and they reply in the voice you heard them in, knowing what was said in
their exchange. There is no time limit and no limit on replies: a stranger leaves when you end the
conversation or when they have a reason to go. Push-to-talk still goes to your
core, even when you start with their name. A reply that would contradict your ship or claim
something the game would log — a scan, a fine, a docking decision — is replaced with
*"Got to go. Vance out."* A stranger who signs off, either way, leaves the System channel.

Each reply is a turn of its own on the background model, billed like any other turn. A tower
controller's traffic and passers-by talking only to each other are never answered.

An exchange you can answer appears on the **In Ship** page, so you can read the names; its
speakers, and their replies, are shown as *"Courier Vance (invented)"* to keep them apart from a
real Commander's direct message. The rest of the chatter stays off that page and out of
the comms record — it is heard once.

**Parked on your own carrier, it knows whose deck it is standing on.** Its tower controller and its
captain are cast as real people rather than invented, and everyone in the scene is told how to
regard you: your own crew are not surprised you are aboard, and write it as deference or an easy
grumble made *to* you; a visiting pilot docked at somebody else's carrier is the one who can be
surprised, careful, or embarrassed to have been overheard. Ownership colours at most one exchange
per visit as the thing actually being talked about — the rest may show it without a line remarking
on it — and none of this fires at all until you are actually on the carrier's deck.

**Bystanders react to your kills.** When you destroy a ship in normal space and the fight has been
quiet for 20 seconds, two invented bystanders exchange two to four lines about it, naming how many
ships you have destroyed in the system and the last one's ship and faction. A destroyed NPC pilot is
named only as destroyed and never speaks, and a player pilot is never named. It reacts only to a kill
under two minutes old, no more often than the least time row allows, and it restarts the ordinary
gap. It is not made docked, landed, on foot or in supercruise, and is dropped if you dock, land or
enter supercruise before it is written. It has no setting of its own.

**This is not the game's own NPC traffic.** Elite's real messages — station chatter, pirates,
your wing — are re-voiced by *Speak incoming messages* in Settings › Other voices › Chatter and messages, and they are somebody else's
words. NPC chatter is Directive 47's own fiction, on its own switch, so you can have either
without the other.

Each invented speaker gets their own voice from the NPC pool for as long as you stay in the
system, the same way the real traffic is cast — and keeps it through the exchange even when the
model shortens *Courier Vance* to *Vance* on his next line, because the two spellings are read
as one person before either is voiced. The speaker's sex is settled on their first line and kept
while they are in the system, so a reply to you does not contradict their voice. The exchange is written by the model against where
you actually are; with no language model configured there is no chatter and these rows are absent,
the same rule as the In Ship chatter above — there are no canned conversations, on purpose.

**Each speaker is given a manner of speaking** for the exchange: terse to the point of rudeness,
over-explains everything, talks in questions, formal to the point of stiffness, and eight more. Two
people in one exchange never share one, and the manner is not remembered afterwards. A manner is how
someone talks — pace, register, verbal habits. It is never where they are from or how well they
speak: no manner names a nationality, a language, a region or a fluency, and the model is told to
write every line in standard English grammar, with no phonetic spelling and no dropped articles or
other non-native grammar, whatever the speaker's accent.

The gap between exchanges is a range, not a tick: each wait lands somewhere between the least and
the most time rows — five to ten minutes out of the box — because overheard traffic on a
fixed cadence stops sounding overheard. Setting the two equal pins it; 0 on the least silences it.
The two pairs carry the same numbers on purpose, so the two kinds of chatter arrive at the same
rate and what varies is the mix.

**It waits out a fight.** An exchange that falls due while Elite shows you in danger, or within a
minute of you being attacked or making a kill, is held until the fight has been quiet for a minute,
then plays.

**And the two are kept apart from each other.** They used to be timed independently and blind to
one another — two clocks, neither able to see the other — so nothing stopped a remark from inside
the ship and a four-line scene from outside it arriving nose to tail. Worse, the two were due on
the same tick at the start of every session, by construction. Now there is a floor of ninety
seconds between any two unprompted lines, whichever kind either of them is, and the two schedules
no longer move together.

Three things about that floor are worth saying plainly. It never reaches anything urgent — danger,
fuel and the rest exist to interrupt, and none of them ever waits on chatter. It is never longer
than the shorter of your two "least time" rows, so it cannot overrule a setting: turn either kind
down to twenty seconds and the floor is twenty, both ways round. That matters in both directions —
a voice you have set to speak every twenty seconds cannot claim ninety seconds of quiet behind it,
because it would be breaking that quiet itself long before it was up, and the other kind would go
silent instead of being spaced out. And the one that does not go is held rather than lost — it
arrives as soon as the air clears, keeps its turn, and costs nothing, because an exchange stopped
this early is never written in the first place.

When both fall due at the same moment the exchange goes and the remark waits, because a remark will
be along again shortly and an exchange will not.

It is not a settings row, for the same reason the beat inside an exchange is not one: it is
something to get right rather than something to adjust. What you set is the rate.

The lines of one exchange are spoken with air between them — somewhere between six tenths of a
second and one and seven tenths, and never the same gap twice, because two people who never once
leave a pause read as a script being performed rather than as traffic overheard. It is not a
settings row on purpose: the beat is something to get right rather than something to adjust. **An
urgent callout waiting behind an exchange cuts those pauses short**, so a fuel or danger warning is
never held up by a courier chatting.

**Talking to Directive 47 ends the exchange.** The moment you open the microphone, the chatter line
being spoken is cut off mid-word and the rest of the exchange is dropped rather than kept for
afterwards — you are asking, so the answer comes first, and losing half an overheard remark does not
matter. It happens when you start talking rather than when the answer arrives, because
transcription and the model together take several seconds and an exchange runs to its end inside
them. And chatter stays shut off until the answer is done and the loop is quiet again, because the
next speaker is written and voiced while the first is still talking, and would otherwise arrive a
second after you cut them off. Nothing else goes with it: a message the game sent you and a callout
you switched on both keep their place in the queue and are still spoken. And only you do this — an
unprompted line of Directive 47's own waits its turn like anything else.

> "stop calling out npc chatter" / "start calling out npc chatter"

**Switching personality off silences these entirely**, as it does In Ship chatter, scenes, story
lines and the Narrator: plain answers, no flavour, no chatter of either kind.

Set the interval to `0` if you want the switch without finding the switch.

#### Scene chatter {#scenes}

It is silent while Elite is not running.

**Who it is: the people of a settlement you are on foot at, the pilots of a fight you are in, or the
people of a faction whose mission you took**, heard on their own radio reacting to what the journal says
just happened. It needs a
[current scenario](conversation.md#current-scenario): with none set there are no scenes.

##### On foot

A scene opens when you disembark on the body of the settlement you last approached, other than from a
taxi, and closes when you enter supercruise, jump, reload, die or approach another settlement. Inside
it, these moments are heard:

| Moment | When | What they know |
| --- | --- | --- |
| Arrival | the scene opens | nothing: they are going about their shift, and sometimes talk about the system |
| Found | the first attack on you in the scene | an intruder is in the settlement |
| A killing | a kill on foot, or a murder | who died and how many so far; if nobody has attacked you yet, nobody has seen you |
| Your death | you are killed on foot | they got the intruder, and who fired |
| Escape | you board a ship, an SRV or a taxi after being found or killing | the intruder got away |

##### In a ship

A ship scene opens when you drop into a conflict zone, a power conflict zone, a resource extraction
site or pirate activity, when a pilot who is not a player interdicts you, or at the first attack on you
in normal space when no scene is open. It closes when you enter supercruise, jump, reload, die, dock
or disembark. Inside it, these moments are heard:

| Moment | When | What they know |
| --- | --- | --- |
| Arrival | you drop into one of those sites | nothing: a ship has dropped in and nobody has noticed |
| Interdiction | a pilot pulls you out of supercruise | who did it, for which faction, and whether you submitted |
| Engaged | the first attack on you in the scene | they are shooting at a ship they do not know |
| A kill | a ship bounty or a combat bond | the pilot's name and ship for a bounty, only the faction for a bond, and how many so far |
| Your death | a ship destroys yours | they got the ship, and who fired, in what |
| Escape | you enter supercruise after being attacked or killing | the ship got away |

The speakers fly for the victim's or the interdictor's faction. At a conflict zone, the exchange names
both sides from your combat bonds and the speakers may fly for either. While a ship scene is being
heard, the [combat exchange](#npc-chatter) after a kill is not made, so the same kill is never answered
twice; with no scenario, it is made as before. Frontier's own lines, such as a pirate's threat, are
spoken as they are and are not part of a scene.

##### Missions

| Moment | When | What they know |
| --- | --- | --- |
| Taken | you accept a mission | the mission, who gave it, who it is against and where it goes |
| Done | you complete a mission | the same, from the completion |
| Lost | you fail or abandon a mission | the same, from the missions D47 keeps track of, because Elite does not say which faction it was |

The speakers are people of the faction that gave the mission. Missions taken, done or lost within a
minute of the first of their kind are answered as one exchange, naming at most three and counting the
rest, so the exchange comes a minute after the first mission. A lost mission D47 has no record of is not answered.
The model is told to write nothing unless the missions bear on your scenario, and an exchange with no
lines is not spoken, so most missions for unrelated factions cost one request and say nothing.

At a settlement, the exchange is also told about your live missions whose destination is that
settlement or whose target is the faction that runs it, and that the people there do not know of them.

##### All scenes

At a settlement or in a ship, at most one exchange every 45 seconds. A moment that falls inside the
wait replaces the one waiting, and kills in that time are counted together into one. Your death is never held back. An exchange for a
scene you have already left is dropped, except your escape and your death, which are heard even after
you reach supercruise.

**The scenario reaches them whatever [Who knows about it](conversation.md#who-knows-about-it) is set
to**, because in a secret scenario the people in the scene are part of it. They are given it as
who they are and what is going on around them, and are told they do not know who you are or why you
are there. It is sent with each exchange, and [Privacy and egress](privacy.md) says so.

The speakers are invented, cast from the NPC voices and captioned *Comms*. They talk to each other,
never to you, and you cannot answer them. The dead never speak. Every exchange is written by the
model; with no language model configured this row is absent, and with personality off, or Overheard
chatter muted in the mixer, there are no scenes.

> "stop calling out scene chatter" / "start calling out scene chatter"

#### Narrator {#narrator}

It is silent while Elite is not running.

**Who it is: a voice of its own**, neither your core nor anybody outside the ship. It tells your
story in the third person and the past tense, the way a novel's narrator writes, from your
[character sheet](conversation.md#character-sheet), your [Backstory](conversation.md#backstory) and
your [current scenario](conversation.md#current-scenario), connected to where you are now. It names you as the
character sheet does, with the pronouns it gives; with none given, it uses your name and no pronouns.
It invents no events, writes no dialogue, asks nothing and gives no advice or instruction.

It speaks only during a lull. The situation has to have held for ninety seconds, there is no fight
going on, it is never in supercruise, and it keeps the same ninety seconds from any other chatter.
Each gap lands somewhere between the least and the most time rows, thirty to sixty minutes out of the
box, and the first narration of a session waits one full gap. A stock story that is running and
switched on counts as a story to tell, and so does an adventure under way. With neither, it says
nothing, whatever the character sheet, backstory and scenario hold.

**With a stock core aboard, the core makes no idle remarks.** While the core actually aboard is a
stock core such as COVAS, In Ship chatter is silent, and the Narrator speaks only on the rules
above. With no character sheet it names you as the journal does. With a Guardian core or one of
your own aboard, In Ship chatter runs as usual.

**Every narration is written by the model, and sends the whole backstory**, one call to the
background model for each narration. With no
character sheet it also sends your Commander name from the journal. When the model is unreachable or returns nothing,
the Narrator says nothing: there are no stock narrations. With no language model configured these
rows are absent; with personality off, it is silent.

It is captioned *Narrator* and spoken in its own voice from the provider that speaks for your ship,
chosen with [Narrator voice](speech.md#narrator-voice) in Settings › Other voices › Narrator and stories. It is never the ship's voice.

**A narration is not answered.** The Narrator is not on the Story
[comms channel](comms.md#choose-who-your-comms-key-reaches), and push-to-talk goes to your core, so
nothing you say reaches it. Saying "Narrator" starts no conversation with it.

> "stop calling out the narrator" / "start calling out the narrator"

<details markdown="1">
<summary>The tool surface, for contributors</summary>

#### `get_callouts`

Read-only. Takes no arguments.

```json
{"type":"object","properties":{},"required":[],"additionalProperties":false}
```

#### `get_home_system`

Read-only. Takes no arguments. Reads the [Home system](#home-system) row, or says none is set.

```json
{"type":"object","properties":{},"required":[],"additionalProperties":false}
```

#### `report_region_first`

Protected: the keyword router, the panel and a hotkey reach it, and the model is refused. With no arguments it
sends the newest record in `RegionFirstBook` that is not yet reported and holds its journal line and position;
with `entry_id` and `region_id`, that record. It posts once to Canonn's `postEvent` through
`IRegionFirstReport`, which `CanonnBiologyService` implements, off the tick, and marks the record reported only
on a 200. See [Reporting a region first to Canonn](#report-region-first).

```json
{"type":"object","properties":{"entry_id":{"type":"integer","description":"The EntryID of the codex entry; with region_id, reports that record."},"region_id":{"type":"integer","description":"The number of the galactic region, 1 to 42; with entry_id, reports that record."}},"required":[],"additionalProperties":false}
```

Two sources feed the warnings, deliberately. The journal reports **transitions** — shields went
down, hull was hit — and `Status.json` reports **conditions** — shields are *still* down. A
warning built on events alone goes quiet the moment the game stops repeating itself; one built on
conditions alone cannot tell a new emergency from an ongoing one. Conditions announce on the edge
into the condition, because `Status.json` is rewritten many times while a condition lasts and announcing on
the level would be a warning per tick.

The material grade table is **derived, not written**. `tools/gen-material-grades.py` generates
`MaterialGrades.g.cs` from [EDCD/FDevIDs](https://github.com/EDCD/FDevIDs) `material.csv`. The
generator is not part of the build and the app never runs it or reaches the network for it; its
output is committed and regenerated when Frontier adds or reclassifies a material. This is not
academic: the first draft of the tests asserted Antimony was grade 5, from memory. The derived
table said grade 4, and it was right — raw materials come in categories of four graded 1–4, so no
raw material is grade 5 at all. A hand-written table would have shipped that error, and it would
have surfaced as a milestone firing at the wrong count with nothing reporting a problem.

The grade-to-capacity rule — 300/250/200/150/100 for grades 1–5 — lives beside the generated
table rather than in it: five numbers that do not change when Frontier adds a material, so
regenerating cannot disturb them.

The tick loop is synchronous and must not block, so a callout does not speak. It returns an
`Announcement`, the engine queues it, and the app drains that queue onto the thread pool.
Announcements are spoken one at a time in the order queued — two synthesised concurrently would
arrive in whichever order the network returned them, and "shields are down" is not
interchangeable with "route complete". An urgent one silences the queue before speaking, on the
`Alert` channel above `Speech` in the one audio arbiter.

Condition-based warnings carry a cooldown keyed by what they are about, coarse enough that a
repeat is suppressed and specific enough that a different warning is not. A callout that throws
is logged and skipped and the rest still run: one broken callout must not take the danger
warnings down with it.

An announcement may also name an **alert cue** — a short sound played immediately ahead of it, on
the same channel, so the queue orders the two. Cue names are bound to the `AlertCue` members the
same way loop-state cues are bound to `LoopState`: the file is named for the member and the library
asserts the shipped set matches the enum, so a member added without a clip fails at startup rather
than going wrong as silence. That matters more here than it does for the loop states, because a
warning that did not fire and a warning whose cue would not load sound identical.

</details>
