---
title: Missions
group: Ship
nav_order: 148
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
<p class="intro">One question, answered from the missions you have accepted. The same board, in the same order, is drawn under Commander › Missions. The Optimum route button there opens one flying order for all your missions.</p>
<section>
<h2><span class="num">1</span> Ask for the mission board.</h2>
<p class="say">Say "what missions do I have" or "what am I hauling".</p>
<p class="expect">D47 reads the board from the missions you have accepted, with no model, key or network.</p>
<svg viewBox="0 0 880 176" role="img" aria-label="The ask row with a question typed into it">
 <rect x="20" y="24" width="840" height="52" fill="var(--surface)" stroke="var(--accent)" stroke-width="2"/>
 <text x="44" y="57" font-size="17" fill="var(--text)">mission board</text>
 <text x="836" y="57" text-anchor="end" font-size="15" fill="var(--text-muted)">Ask</text>
 <text x="20" y="118" font-size="16" fill="var(--text-muted)">"what missions do I have" — "read my missions" — "what am I hauling" — "what's on the slate"</text>
 <text x="20" y="152" font-size="16" fill="var(--text-muted)">No model is asked. It works with no key and no network.</text>
</svg>
</section>
<section>
<h2><span class="num">2</span> Hear the three that matter most.</h2>
<p class="say">Listen to the first three missions.</p>
<p class="expect">They are ordered as expiring within the hour, handed in at this station, then soonest expiry, with destination and time left; the rest are a count with the total reward.</p>
<svg viewBox="0 0 880 190" role="img" aria-label="Three missions named in order, then a count of the rest">
 <rect x="20" y="20" width="840" height="100" fill="var(--surface)" stroke="var(--accent)" stroke-width="2"/>
 <text x="44" y="56" font-size="16" font-weight="700" fill="var(--text)">1. Expiring within the hour</text>
 <text x="44" y="82" font-size="16" font-weight="700" fill="var(--text)">2. Handed in at the station you are docked at</text>
 <text x="44" y="108" font-size="16" font-weight="700" fill="var(--text)">3. Everything else, soonest expiry first</text>
 <text x="20" y="160" font-size="16" fill="var(--text-muted)">Each names its destination and time left. The rest become a count, with the total reward.</text>
</svg>
</section>
<section>
<h2><span class="num">!</span> The one that stops people.</h2>
<p class="say">Accept a mission in the game before you ask about it.</p>
<p class="expect">It appears on the board; D47 cannot list what a station offers because the journal does not.</p>
<svg viewBox="0 0 880 152" role="img" aria-label="Only accepted missions are on the board">
 <rect x="20" y="20" width="840" height="112" fill="var(--surface)" stroke="var(--danger)" stroke-width="2.5"/>
 <text x="440" y="62" text-anchor="middle" font-size="19" font-weight="800" fill="var(--danger)">"I only see missions after you accept them."</text>
 <text x="440" y="100" text-anchor="middle" font-size="16" fill="var(--text)">The journal does not list what a station offers, so "what should I take" cannot be answered.</text>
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
<p class="intro">A short list you can listen to, ordered by what you can do about it.</p>
<section>
<h2><span class="num">1</span> Three named, the rest counted.</h2>
<p class="body">"What missions do I have" reads the three you can act on first: those expiring within the hour, then those handed in at the station you are docked at, then the soonest expiry. The rest are a count and the total reward.</p>
</section>
<section>
<h2><span class="num">2</span> The board is only what you accepted.</h2>
<p class="body">The journal records a mission when you accept it, not when a station offers it. "What missions should I take" begins "I only see missions after you accept them." and then reads your board.</p>
</section>
<section>
<h2><span class="num">3</span> A mission with no detail is named and left at that.</h2>
<p class="body">If the journal has not shown the accept, the mission is read by its internal name alone. With no missions the answer says so.</p>
</section>
</div></div>
</details>

<div class="d47-eli5"><div class="d47-frame">
<div class="next">
<div class="next-title">Where to go next</div>
<div class="cards">
<a class="card" href="journal.html"><span class="ct">Journal →</span><span class="cd">What D47 reads to know where you are.</span></a>
<a class="card" href="carrier.html"><span class="ct">Carrier →</span><span class="cd">The same kind of spoken report, for a fleet carrier.</span></a>
</div>
</div>
</div></div>

## The details

The missions you have accepted, read aloud. Part of every run.

### Ask for it

> "mission board"
> "what missions do I have"
> "read my missions"
> "what am I hauling"
> "what's on the slate"

```text
You have five missions. First, Courier Job Available, to Merchiston Dock, Kweleutahe, 32 minutes left. Second, Delivery, to Jameson Memorial, Shinrarta Dezhra, 5 hours 10 minutes left. Third, Massacre, to Kweleutahe, 9 hours left. And two more. 412,000 credits in rewards.
```

Missions expiring within the hour come first, then those handed in at the station you are docked at,
then the rest, soonest expiry first in each group. A mission whose accept the journal has not shown is
named by its internal name alone. With no missions the answer says so.

> "where do I source my missions"

Asking about one mission, or for more than the three, reads every mission one line each, with its
faction, cargo, destination, progress, time left and reward. "Where do I source my missions" says where to buy the cargo of the collect missions: the buy stops in flying
order with what to buy at each, then the hand-in stations, the total light years, what could not be
found, and how many full loads it is.

> "optimum route for missions"
> "optimum route for my missions"
> "best route for my missions"
> "route my missions"

```text
You have four missions, 7 stops, 92.0 ly. In flying order:
  1. Hand in at Example Port (Alpha), 12.1 ly: Courier Job Available.
  2. Buy at Trade Dock (Beta), 8.4 ly: 48 tonnes Tea at 1,500 cr, 16 tonnes Fish at 450 cr.
  3. Hand in at Sample Terminal (Gamma), 14.0 ly: 48 tonnes Tea, 16 of 40 tonnes Fish.
  4. Buy at Trade Dock (Beta), 14.0 ly: 24 tonnes Fish at 450 cr.
  5. Hand in at Sample Terminal (Gamma), 14.0 ly: 24 tonnes Fish.
  6. Go to Delta, 9.5 ly: Massacre Delta Pirates.
  7. Hand in at Example Port (Alpha), 20.0 ly: Massacre Delta Pirates.
The time I allow is 5 minutes a jump, and leaves out the work itself for: Massacre Delta Pirates.
Say 'plot the first mission stop' to set it in the galaxy map.
```

This is one flying order for every mission you have accepted that has a place to go. Missions with the same stop
share it.

- A courier or passenger mission has its hand-in station. A sightseeing mission has its systems, then its hand-in.
- A collect mission has a place to buy the cargo, then its hand-in. Cargo already aboard is used first, and cargo
  already delivered is not counted.
- A delivery has the station that issued it, to load the cargo, until all of it is loaded, then its hand-in.
- A mining, piracy, smuggling or goods donation mission has its hand-in only.
- Any other mission, such as a massacre, assassination, salvage or scan, has its destination, then the station that
  issued it.
- Once Elite gives a mission a new destination, that is its only stop.

The order has as few late missions as possible, then the fewest jumps and landings added together, then the fewest
light years, then the lowest price for the cargo. So a dearer station that saves a landing is chosen over a cheaper one
that adds one. Without a known jump range, each leg counts as one jump and the order does not allow for expiry; the
answer says so. Time is estimated at five minutes a jump and leaves out the work itself, such as the fighting in a
massacre mission. A mission expected late is still on the route, and is named.

What you buy and load never takes more than the free space in your hold, which is its capacity less everything in it
now, limpets included. When the cargo does not fit, buying and handing in are split across trips. When your ship's
capacity is not known or the hold has not been read, the answer says it has not allowed for it. With no free space, it
leaves out the cargo you still have to buy or load and says so.

Sellers are looked up on Ardent, around the hand-in systems and the system you are in, with prices at most 72 hours
old. Fleet carriers and stations on a planet's surface are left out, and so are stations without a large pad when your
ship needs one. Cargo that no market in range sells, or not enough of, is named with the tonnes that are short.

With up to 8 stops D47 compares every order. With more it does not, and the answer says that a shorter order may exist;
expiry still counts. A mission is named as left out when the journal has not shown you accepting it, when it has no
destination, and when it has expired. If the market lookup fails, the other missions are still routed and the missing
purchases are named. If system positions cannot be looked up, the stops are listed by expiry without distances.

"Plot the first mission stop" plots the first stop after an answer, until you plot or clear a route in the game; it is
not offered when that stop is in the system you are in. Ask for the route again at any time to hear what remains, from
where you are.

The same route can be opened from **Commander › Missions**, in the window and on the VR big panel. Press **Optimum
route** there, or ask by voice, and the page **Optimum route** opens below Missions. It shows the stops done, the
distance left and the next stop, then each stop with what to do there and, under them, the missions that are not on the
route and why.

At a stop you have not finished, a line that is done turns grey and says "✓ Done", and one with some of its tonnes done
says "Part done" and counts them, such as "16 of 48 t". When the route does not cover all of a mission's cargo, a
sentence under the mission's last line names the cargo, the tonnes short and why; if the market lookup failed, the
notice **Purchases missing** says so instead. A mission whose return station the journal has not shown says that in the
same place. When D47 doesn't know your ship's jump range, the text under the page's title says that the order does not
allow for expiry.

**Plot next stop** and the **Plot** button on each stop do what "plot a course" does; the stop in the
system you are in says "You are here" in place of its buttons. **Work it out again** replaces the route with what
remains, and **Cancel** stops the lookup and keeps the route you have. While a route has stops left, the button on
Missions reads **Open the route**.

The route is kept in `data\mission-route.json`, one for each Commander. Asking again replaces it with what remains. An
answer that fails, is cancelled or has no stops leaves the kept route as it was. Work is marked done from the journal,
and only for what you do after the route was worked out:

- Cargo to buy is done when you have bought its tonnes, at any station. Buying more counts towards the next stop that
  buys the same cargo.
- Cargo to load is done when you have collected its tonnes from the mission depot.
- A place to go is done when Elite gives the mission a new destination. A system to see is done then too, or when you
  scan a tourist beacon in it. Arriving in the system is not enough.
- A hand-in is done when you have delivered its tonnes, or when the mission is completed. Completing a mission finishes
  all its work except cargo to buy.

A stop is done when all its work is, and the next stop is the first one not done. You can do them in any order. A
mission that fails or that you abandon is taken off the route, with any stop that has no work left. Cargo to buy for it
stays until you ask again. D47 also records that your missions have changed: when that happens, when you accept
another, when the list Elite writes at login does not match, and when Elite sends one to a station other than its
hand-in stop.

> "route my passenger missions"
> "best route for my passenger missions"

```text
You have four passenger missions, 3 stops, 61.4 ly. In flying order:
  1. Hand in at Example Port (Alpha), 12.1 ly: 9 Tourists Seeking Transport, 6 Refugees Seeking Transport.
  2. See the sights at Beta, 20.3 ly: Mira Voss Seeks Sightseeing Adventure.
  3. Hand in at Sample Terminal (Gamma), 29.0 ly: Mira Voss Seeks Sightseeing Adventure, 4 Pilgrims Seeking Transport.
Say 'plot the first passenger stop' to set it in the galaxy map.
```

The order is the shortest one that hands every passenger mission in before it expires. When no order does,
it is the one with the fewest late missions, and the answer names each mission it expects to be late. The
time is an estimate: five minutes a jump at your ship's jump range. Without a known jump range the order
does not allow for expiry, and the answer says so. With more than 8 stops D47 takes the nearest stop next
each time instead, and the order does not allow for expiry; the answer says that too.

A sightseeing mission has a stop for each system it names, in either order, then its hand-in at the station
that issued it. A system is left out once you have scanned a tourist beacon there since accepting the
mission. If you have scanned one in every system and Elite has not sent you back yet, all of them are stops
again, because a system can have more than one beacon. Once Elite gives a mission a new destination, that is
its only stop.

System positions are looked up on Spansh by name. A system it does not know goes last, with its distance
unknown. When the lookup fails, the stops are listed by expiry without distances. "Plot the first passenger
stop" plots the first stop after an answer, until you plot or clear a route in the game; it is not offered
when that stop is in the system you are in.

> "what kinds of missions are there"
> "where would I find a disable mission"

The first lists the board's groups with their mission types. The second says the circumstances the
type's names were recorded under: faction states, governments, economies, whether it needs a navy rank
and whether you hold one, and whether it comes from engineer bases. These are the likeliest
circumstances, never a statement that a board offers it. A type D47 does not know is answered with the
nearest names.

> "where is my mission target"
> "I can't find the target"

For each assassination or pirate lord mission the answer names the target and its system, then the next
step not yet done: go to the system; scan the nav beacon there; or, once it is scanned and a mission
target signal has shown, look for "Target" in the contacts list. When the beacon is scanned and no
signal has shown, it says so and that the mission can be abandoned from the board. A scan or signal
from before the latest jump into the system does not count. Missions with no named target, such as
massacres, are left out.

> "what missions should I take"

The missions a station offers are not in the journal, so the answer begins "I only see missions
after you accept them." and then reads your board.

<details markdown="1">
<summary>The tool surface, for contributors</summary>

#### `get_mission_board`

Reads the Commander's accepted missions: up to three, ranked by what can be acted on, each with its
destination and time left, then a count of the rest and the total reward. With `all` set it lists every
mission, one line each, with its faction, cargo, destination, progress, time left and reward. With
`where_to_buy` set it says where to buy the cargo of the collect missions: the buy stops in flying order with what to buy at each, then the hand-in stations, the total light years, what could not be found, and how many full loads it is. With `passenger_route` set it gives the stops of the passenger missions in
flying order, with the light years to each, and names any mission it expects to be late. With `route` set it gives one
flying order for every accepted mission: what to buy, load, do and hand in at each stop, split into trips that fit the
free hold, then any mission it expects to be late, what it left out and what it could not allow for.

```json
{"type":"object","properties":{"all":{"type":"boolean","description":"Set when the Commander asks about a particular mission, or about more than the three most urgent; lists every mission, one line each, in the same order."},"offered":{"type":"boolean","description":"Set when the Commander asks which missions to take; the answer then says that missions on offer at a station are not in the journal."},"passenger_route":{"type":"boolean","description":"Set when the Commander asks what order to fly their passenger or sightseeing missions in; the answer is the stops in flying order with the light years to each."},"route":{"type":"boolean","description":"Set when the Commander asks for the best or optimum route for all their missions, or what order to do them in; the answer is every stop in flying order with what to buy, load, do and hand in there."},"where_to_buy":{"type":"boolean","description":"Set when the Commander asks where to source the cargo for their collect missions; the answer is the buy stops in order, then the hand-in stations."}},"required":[],"additionalProperties":false}
```

#### `get_mission_types`

Says which mission types the board has, group by group, or where one type is likeliest to turn up: the faction states, governments and economies its names were recorded under, whether it needs a navy rank and whether the Commander holds one, and whether it comes from engineer bases.

```json
{"type":"object","properties":{"mission_type":{"type":"string","description":"One mission type as spoken, such as disable or planetary scan, or its internal name such as Mission_Disable. Leave out to list every group with its types."}},"required":[],"additionalProperties":false}
```

#### `get_mission_target`

Says where the named target of each assassination or pirate lord mission is, and the next step to find it: jump to the system, scan the nav beacon there, then look for the "Target" signal in the contacts list. Missions with no named target, such as massacres, are left out.

```json
{"type":"object","properties":{},"required":[],"additionalProperties":false}
```

</details>
