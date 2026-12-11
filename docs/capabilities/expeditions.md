---
title: Expeditions
group: Knowledge
nav_order: 172
---

<details class="d47-band" open>
<summary>How to use it</summary>
<div class="d47-howto"><div class="d47-frame">
<p class="intro">Four steps to a list of systems you mean to visit.</p>
<section>
<h2><span class="num">1</span> Start an expedition.</h2>
<p class="say">Say "start an expedition".</p>
<p class="expect">D47 says it started "Expedition 1" and made it the active expedition.</p>
<svg viewBox="0 0 880 176" role="img" aria-label="The ask row with a start command typed into it">
 <rect x="20" y="24" width="840" height="52" fill="var(--surface)" stroke="var(--accent)" stroke-width="2"/>
 <text x="44" y="57" font-size="17" fill="var(--text)">start an expedition</text>
 <text x="836" y="57" text-anchor="end" font-size="15" fill="var(--text-muted)">Ask</text>
 <text x="20" y="118" font-size="16" fill="var(--text-muted)">Without a name it is called Expedition 1, then Expedition 2.</text>
</svg>
</section>
<section>
<h2><span class="num">2</span> Add the system you are in.</h2>
<p class="say">Say "add this system to the expedition".</p>
<p class="expect">D47 says, for example, "Added Colonia as stop 1 of "Expedition 1"."</p>
<svg viewBox="0 0 880 176" role="img" aria-label="The ask row with an add command typed into it">
 <rect x="20" y="24" width="840" height="52" fill="var(--surface)" stroke="var(--accent)" stroke-width="2"/>
 <text x="44" y="57" font-size="17" fill="var(--text)">add this system to the expedition</text>
 <text x="836" y="57" text-anchor="end" font-size="15" fill="var(--text-muted)">Ask</text>
 <text x="20" y="118" font-size="16" fill="var(--text-muted)">The stop goes on the end of the active expedition.</text>
</svg>
</section>
<section>
<h2><span class="num">3</span> Add a system you are not in.</h2>
<p class="say">Ask D47 to add a system to the expedition by name, or by the name of a bookmark.</p>
<p class="expect">D47 names the stop and its number. If no system has exactly that name, it adds nothing and names up to three near matches. This one needs the language model.</p>
<svg viewBox="0 0 880 176" role="img" aria-label="The ask row with a system named in it">
 <rect x="20" y="24" width="840" height="52" fill="var(--surface)" stroke="var(--accent)" stroke-width="2"/>
 <text x="44" y="57" font-size="17" fill="var(--text)">add Sagittarius A* to the expedition</text>
 <text x="836" y="57" text-anchor="end" font-size="15" fill="var(--text-muted)">Ask</text>
 <text x="20" y="118" font-size="16" fill="var(--text-muted)">A bookmark's name works as well as a system's.</text>
</svg>
</section>
<section>
<h2><span class="num">4</span> List what you have.</h2>
<p class="say">Say "list my expeditions".</p>
<p class="expect">D47 gives each expedition's name and how many of its stops you have arrived at, and says which is active.</p>
<svg viewBox="0 0 880 176" role="img" aria-label="The ask row with a list command typed into it">
 <rect x="20" y="24" width="840" height="52" fill="var(--surface)" stroke="var(--accent)" stroke-width="2"/>
 <text x="44" y="57" font-size="17" fill="var(--text)">list my expeditions</text>
 <text x="836" y="57" text-anchor="end" font-size="15" fill="var(--text-muted)">Ask</text>
 <text x="20" y="118" font-size="16" fill="var(--text-muted)">"What are my expeditions" works too.</text>
</svg>
</section>
</div></div>
</details>

<details class="d47-band">
<summary>How it works</summary>
<div class="d47-eli5"><div class="d47-frame">
<p class="intro">An expedition is a list of systems in order, and one list is active at a time.</p>
<section>
<h2><span class="num">1</span> A stop is a system with a position.</h2>
<svg viewBox="0 0 880 128" role="img" aria-label="A stop keeps the system name, its address and its position">
 <rect x="20" y="16" width="840" height="96" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="440" y="56" text-anchor="middle" font-size="16" fill="var(--text-muted)">A name, Frontier's address for the system and where it is in the galaxy.</text>
 <text x="440" y="90" text-anchor="middle" font-size="18" font-weight="700" fill="var(--text)">D47 finds them from your bookmarks, then the galaxy search.</text>
</svg>
<p class="body">With no galaxy search, the stop keeps the name you gave and has no position, and D47 says so.</p>
</section>
<section>
<h2><span class="num">2</span> Adding goes to the active expedition.</h2>
<svg viewBox="0 0 880 128" role="img" aria-label="New stops go on the end of the active expedition">
 <rect x="20" y="16" width="840" height="96" fill="var(--surface)" stroke="var(--accent)" stroke-width="2"/>
 <text x="440" y="56" text-anchor="middle" font-size="16" fill="var(--text-muted)">Starting an expedition makes it the active one.</text>
 <text x="440" y="90" text-anchor="middle" font-size="18" font-weight="700" fill="var(--text)">Switching makes another one active.</text>
</svg>
<p class="body">Arriving at a stop of the active expedition ticks it, and D47 calls it out.</p>
</section>
</div></div>
</details>

## The details

An expedition is an ordered list of systems a Commander wrote, kept in `data\expeditions.json`. A system may be on
the list more than once. Each Commander has their own expeditions, and at most one is active.

### Starting one

> "start an expedition"

> "new expedition"

```text
Started "Expedition 1" and made it the active expedition. Say 'add this system to the expedition' to add its first stop.
```

A name can be given, such as "Colonia run". Without one it is "Expedition N", N the lowest number not in use. A
name another of your expeditions already has is refused. The new expedition becomes the active one.

### Adding a stop

> "add this system to the expedition"

The stop goes on the end of the active expedition. Without a system it is the system you are in, with its
address and position. A named system, and an optional note, can be given to the language model. A named system is
looked up in this order:

1. A bookmark of yours with that name: its system, address and position. Its place becomes the note when you gave none.
2. The galaxy search, when the name matches a system exactly: the name as the galaxy spells it, the address and the position.
3. No exact match: nothing is added, and D47 names up to three near matches.
4. No galaxy search, or the lookup failed: the stop is added as named with no position, and D47 says its position is unknown.

```text
Added Colonia as stop 2 of "Expedition 1".
```

With no expedition active, D47 says so and gives the phrase that starts one.

### Seeing what you have

> "list my expeditions"

> "what are my expeditions"

```text
Expedition 1, 1 of 3 stops arrived, active. Colonia run, 0 of 5 stops arrived.
```

### Switching

Ask D47 to switch to an expedition by its name. It becomes the active one.

### Removing a stop and deleting

> "remove the last expedition stop"

> "delete this expedition"

The first removes the last stop of the active expedition, and the second deletes the active expedition. Neither
takes a name, and neither is reachable by the model, only by these phrases, the panel or a hotkey: a misheard
request would remove a stop or an expedition with no way back.

### Flying it

> "expedition status"

> "how is my expedition going"

> "what is my next expedition stop"

```text
"Run": 1 of 4 stops arrived, 1 skipped. Next is stop 3, Colonia, 1,204.3 light years away. 5,830.0 light years left through the open stops.
```

The distances are straight lines from where you are, through every open stop in order. A distance that needs a
position D47 does not have is left out. With no open stop left, D47 says the expedition is complete.

> "plot next expedition stop"

Plots the next open stop through the galaxy map, as "plot next riches stop" does for a route plan, and says which
stop it is, such as "Stop 3 of 4."

> "skip the next expedition stop"

Skips the next open stop, names it and names the new next stop.

> "restore skipped expedition stops"

Opens every skipped stop of the active expedition again and says how many. Restoring one named stop is done on the page.

> "restart the expedition"

Clears the arrival and skip of every stop of the active expedition. Like removing a stop, it is not reachable by the
model: a misheard request would lose every arrival.

### The Expeditions page

The page, Astrometrics › Expeditions, lists your expeditions, each with its stops arrived of total, its next stop and its start
date, and marks the active one. From the list you can make a new expedition, rename one, delete one, make one active
and open one. Delete asks in the row before it deletes.

An expedition's page shows the stops arrived, the distance left and the next stop, then its stops in order. Each stop
has its leg from the stop before, its note and its state: open, next, arrived, skipped or no position. The distance
left adds the legs into every stop that is neither arrived nor skipped; where some of those legs have no distance,
the label says how many the figure covers. Each stop moves up or down, is skipped or un-skipped, takes a note, and is
removed after the row asks. While any stop has no position, a warning names the first three.

The page's tiles plot the next stop (on the active expedition only), show the expedition on the Galaxy map, add a
stop, import a list, copy the stops as text, save them to a file and restart the expedition after asking. Add a stop
takes a typed system name, a bookmark, a pin or your current system, at the end or before a stop you pick. Import a
list takes pasted text or a file of up to 500 stops, one system to a line or a table with a System Name column and a
Note column, and looks each name up first; a name it cannot find is kept as written. From the list it makes a new
expedition; from an expedition it adds the stops at the end.

On the headset's big panel the pages are the same, 25 stops at a time, except that opening and saving a file are done
from the desktop window.

<details markdown="1">
<summary>The tool surface, for contributors</summary>

#### `start_expedition`

Create an expedition, an ordered list of systems to visit, and make it the active one. Without a name it is called "Expedition N".

```json
{"type":"object","properties":{"name":{"type":"string","description":"What to call the expedition. Optional."}},"required":[],"additionalProperties":false}
```

#### `add_expedition_stop`

Add a stop to the end of the active expedition. Without a system it is the Commander's current system. A system name is looked up in the Commander's bookmarks, then in the galaxy.

```json
{"type":"object","properties":{"note":{"type":"string","description":"A note to keep with the stop. Optional."},"system":{"type":"string","description":"A system or bookmark name. Optional; omit for the current system."}},"required":[],"additionalProperties":false}
```

#### `list_expeditions`

List the Commander's expeditions, each with its stops arrived of total and which is active.

```json
{"type":"object","properties":{},"required":[],"additionalProperties":false}
```

#### `switch_expedition`

Make the named expedition the active one.

```json
{"type":"object","properties":{"name":{"type":"string","description":"The expedition\u0027s name, as listed."}},"required":["name"],"additionalProperties":false}
```

#### `remove_last_expedition_stop`

Remove the last stop of the active expedition.

```json
{"type":"object","properties":{},"required":[],"additionalProperties":false}
```

#### `delete_expedition`

Delete the active expedition.

```json
{"type":"object","properties":{},"required":[],"additionalProperties":false}
```

#### `get_expedition`

Report the active expedition: its name, stops arrived of total, the number skipped, the next open stop with its distance from the Commander, and the distance left through every open stop.

```json
{"type":"object","properties":{},"required":[],"additionalProperties":false}
```

#### `plot_next_expedition_stop`

Plot the next open stop of the active expedition through the galaxy map.

```json
{"type":"object","properties":{},"required":[],"additionalProperties":false}
```

#### `skip_expedition_stop`

Skip the next open stop of the active expedition.

```json
{"type":"object","properties":{},"required":[],"additionalProperties":false}
```

#### `restore_expedition_stops`

Open every skipped stop of the active expedition again.

```json
{"type":"object","properties":{},"required":[],"additionalProperties":false}
```

#### `restart_expedition`

Clear the arrival and skip of every stop of the active expedition.

```json
{"type":"object","properties":{},"required":[],"additionalProperties":false}
```

</details>
