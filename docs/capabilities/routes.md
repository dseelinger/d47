---
title: Route planning
group: Knowledge
nav_order: 106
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
<p class="intro">Two steps to a route worth flying.</p>
<section>
<h2><span class="num">1</span> Ask for the kind of route you want.</h2>
<p class="say">Say "plot a neutron route to Colonia", or ask for a Road to Riches loop or a trade run.</p>
<p class="expect">D47 plans the route for the ship you are in and reads you the stops.</p>
<svg viewBox="0 0 880 176" role="img" aria-label="The ask row with a question typed into it">
 <rect x="20" y="24" width="840" height="52" fill="var(--surface)" stroke="var(--accent)" stroke-width="2"/>
 <text x="44" y="57" font-size="17" fill="var(--text)">plot a neutron route to Colonia</text>
 <text x="836" y="57" text-anchor="end" font-size="15" fill="var(--text-muted)">Ask</text>
 <text x="20" y="118" font-size="16" fill="var(--text-muted)">"find me a Road to Riches loop" — "a trade run for 200 tonnes"</text>
 <text x="20" y="152" font-size="16" fill="var(--text-muted)">Say the range and the hold and it solves for the ship you are in.</text>
</svg>
</section>
<section>
<h2><span class="num">2</span> Fly it one stop at a time.</h2>
<p class="say">Say "plot next neutron jump".</p>
<p class="expect">D47 sets the next stop in the galaxy map and says which stop it is, such as "Stop 2 of 21".</p>
<svg viewBox="0 0 880 208" role="img" aria-label="The ask row with the next-stop phrase typed into it">
 <rect x="20" y="16" width="840" height="172" fill="var(--surface-alt)" stroke="var(--border)" stroke-width="2"/>
 <rect x="20" y="16" width="840" height="42" fill="var(--surface)"/>
 <text x="44" y="44" font-size="16" font-weight="700" fill="var(--accent)">plot next neutron jump</text>
 <text x="44" y="92" font-size="16" fill="var(--text)">Stop 2 of 21, set in the galaxy map.</text>
 <text x="44" y="130" font-size="16" fill="var(--text)">"plot next riches stop" and "plot next trade stop" work the same way.</text>
 <text x="44" y="184" font-size="15" fill="var(--text-muted)">Each stop is planned in advance; this sets the next one.</text>
</svg>
</section>
<section>
<h2><span class="num">!</span> The one that stops people.</h2>
<p class="say">Ask again after you change ships.</p>
<p class="expect">The route is replanned for the new jump range.</p>
<svg viewBox="0 0 880 152" role="img" aria-label="A route is planned for the ship you are in now.">
 <rect x="20" y="20" width="840" height="112" fill="var(--surface)" stroke="var(--danger)" stroke-width="2.5"/>
 <text x="440" y="62" text-anchor="middle" font-size="19" font-weight="800" fill="var(--danger)">A route is planned for the ship you are in now.</text>
 <text x="440" y="100" text-anchor="middle" font-size="16" fill="var(--text)">Swap to something with a different jump range and it is the wrong route. Ask again.</text>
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
<p class="intro">A neutron route, a Road to Riches loop, or a trade run that does not have to empty the hold.</p>
<section>
<h2><span class="num">1</span> Plotting is not searching. It is a job.</h2>
<svg viewBox="0 0 880 240" role="img" aria-label="A search is a request and a reply; a plot is submitted and waited on; a trade route is computed locally">
 <rect x="20" y="44" width="250" height="100" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="145" y="80" text-anchor="middle" font-size="17" font-weight="800" fill="var(--text-muted)">A SEARCH</text>
 <text x="145" y="108" text-anchor="middle" font-size="14" fill="var(--text-muted)">a request and a reply</text>
 <text x="145" y="130" text-anchor="middle" font-size="14" fill="var(--text-muted)">waits 15 seconds</text>
 <rect x="315" y="44" width="250" height="100" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="440" y="80" text-anchor="middle" font-size="17" font-weight="800" fill="var(--text)">A PLOT</text>
 <text x="440" y="108" text-anchor="middle" font-size="14" fill="var(--text-muted)">submitted, queued, waited on</text>
 <text x="440" y="130" text-anchor="middle" font-size="14" fill="var(--text-muted)">waits 90 seconds</text>
 <rect x="610" y="44" width="250" height="100" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="735" y="80" text-anchor="middle" font-size="17" font-weight="800" fill="var(--text)">A TRADE ROUTE</text>
 <text x="735" y="108" text-anchor="middle" font-size="14" fill="var(--text-muted)">not a plot at all —</text>
 <text x="735" y="130" text-anchor="middle" font-size="14" fill="var(--text-muted)">the arithmetic happens here</text>
 <text x="440" y="190" text-anchor="middle" font-size="16" fill="var(--text)">A Commander who asks for a route across the galaxy has knowingly asked for arithmetic.</text>
 <text x="440" y="220" text-anchor="middle" font-size="15" fill="var(--text-muted)">Past ninety seconds it says so, and says what to change: a shorter route, fewer hops, a smaller radius.</text>
</svg>
</section>
<section>
<h2><span class="num">2</span> Your ship fills in its own numbers. You are not your ship.</h2>
<svg viewBox="0 0 880 236" role="img" aria-label="Jump range, origin and cargo capacity come from the journal, but the credit balance is always asked for">
 <rect x="20" y="40" width="400" height="112" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="220" y="78" text-anchor="middle" font-size="16" font-weight="800" fill="var(--text)">READ FROM THE JOURNAL</text>
 <text x="220" y="110" text-anchor="middle" font-size="14" fill="var(--text-muted)">jump range · origin · cargo capacity</text>
 <text x="220" y="134" text-anchor="middle" font-size="14" fill="var(--text-muted)">all properties of the hull</text>
 <rect x="460" y="40" width="400" height="112" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="660" y="78" text-anchor="middle" font-size="16" font-weight="800" fill="var(--text)">ASKED FOR, EVERY TIME</text>
 <text x="660" y="110" text-anchor="middle" font-size="15" fill="var(--text)">your credit balance</text>
 <text x="660" y="134" text-anchor="middle" font-size="14" fill="var(--text-muted)">even though it is in the journal</text>
 <text x="440" y="196" text-anchor="middle" font-size="17" font-weight="700" fill="var(--accent)">The route means nothing without the hold. What you are worth is nobody’s business.</text>
 <text x="440" y="226" text-anchor="middle" font-size="15" fill="var(--text-muted)">It is the one figure here that is about you rather than about your ship.</text>
</svg>
</section>
<section>
<h2><span class="num">3</span> The hold does not have to be emptied.</h2>
<svg viewBox="0 0 880 252" role="img" aria-label="A trade plan reads as stops rather than legs, and a keep line says what declining to sell is worth">
 <rect x="20" y="30" width="840" height="140" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="46" y="66" text-anchor="start" font-size="16" fill="var(--text)">Abraham Lincoln in Sol</text>
 <text x="76" y="96" text-anchor="start" font-size="15" fill="var(--text-muted)">buy 384 × Gold at 9,400</text>
 <text x="46" y="128" text-anchor="start" font-size="16" fill="var(--text)">Diaz Chemical Holdings in RR Caeli — 20.9 ly</text>
 <text x="76" y="156" text-anchor="start" font-size="15" fill="var(--accent)">keep 384 × Gold — this station only pays 11,200</text>
 <text x="440" y="208" text-anchor="middle" font-size="17" font-weight="700" fill="var(--accent)">A keep line always says what declining to sell here is worth.</text>
 <text x="440" y="240" text-anchor="middle" font-size="15" fill="var(--text-muted)">A Commander not told why they are flying past a buyer will sell there — and then the plan stops being the plan.</text>
</svg>
<p class="body">This is the thing no other planner does. Every planner assumes a leg sells everything, and that is not always the best move: holding a commodity past a station that pays poorly, to a later one that pays well, can beat taking the money now.</p>
</section>
<section>
<h2><span class="num">4</span> Efficiency is backwards from how it sounds.</h2>
<svg viewBox="0 0 880 244" role="img" aria-label="Lower efficiency values produce fewer jumps, and 100 finds no route at all">
 <rect x="30" y="44" width="190" height="86" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="125" y="80" text-anchor="middle" font-size="20" font-weight="800" fill="var(--text)">10</text>
 <text x="125" y="108" text-anchor="middle" font-size="15" fill="var(--text)">156 jumps</text>
 <rect x="240" y="44" width="190" height="86" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="335" y="80" text-anchor="middle" font-size="20" font-weight="800" fill="var(--text)">25</text>
 <text x="335" y="108" text-anchor="middle" font-size="15" fill="var(--text)">157 jumps</text>
 <rect x="450" y="44" width="190" height="86" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="545" y="80" text-anchor="middle" font-size="20" font-weight="800" fill="var(--text)">60</text>
 <text x="545" y="106" text-anchor="middle" font-size="15" fill="var(--text)">168 jumps</text>
 <text x="545" y="126" text-anchor="middle" font-size="14" fill="var(--text-muted)">the default</text>
 <rect x="660" y="44" width="190" height="86" fill="var(--surface)" stroke="var(--danger)" stroke-width="2.5"/>
 <text x="755" y="80" text-anchor="middle" font-size="20" font-weight="800" fill="var(--danger)">100</text>
 <text x="755" y="108" text-anchor="middle" font-size="15" fill="var(--text)">no route at all</text>
 <text x="440" y="180" text-anchor="middle" font-size="17" font-weight="700" fill="var(--accent)">Lower lets it wander further, find more neutron stars, and finish in fewer jumps.</text>
 <text x="440" y="212" text-anchor="middle" font-size="16" fill="var(--text)">So Directive 47 clamps the parameter to 99.</text>
 <text x="440" y="238" text-anchor="middle" font-size="15" fill="var(--text-muted)">At 100 the service accepts the job and then fails to route, which reads as “there is no way to get there”.</text>
</svg>
</section>
</div></div>
</details>

<div class="d47-eli5"><div class="d47-frame">
<div class="next">
<div class="next-title">Where to go next</div>
<div class="cards">
<a class="card" href="navigation.html"><span class="ct">Navigation →</span><span class="cd">Getting the first waypoint out of the plan and into the galaxy map.</span></a>
<a class="card" href="galaxy.html"><span class="ct">Galaxy search →</span><span class="cd">The same service, asked a different kind of question.</span></a>
<a class="card" href="exobiology.html"><span class="ct">Exobiology →</span><span class="cd">The fourth plot, and the one that says what it structurally cannot contain.</span></a>
</div>
</div>
</div></div>

## The details

Plot a neutron route, a Road to Riches loop, or a trade run.

**This page describes a route. It drives nothing.** What comes back is the route itself — the
jumps, the waypoints, where to supercharge — read out to you. Nothing here touches the galaxy map.
If what you want is the course actually set in the game, that is [navigation](navigation.md), which
opens the map and plots it.

**Say "neutron" when you want this one.** The neutron plot is the thing this page has that the
galaxy map has not: a route that routes you through jet cones and supercharges on the way, which
the map will not work out for you. "Plot neutron jumps to my carrier" describes that route. Every
other way of asking — "set course for my carrier", "plot a course to my carrier", and plain "route
to my carrier" — plots in the map instead, because that is what a Commander means by it.

> "plot me a route to Colonia"
> "plan a road to riches loop"
> "find me a trade route with fifty million"

This asks [spansh.co.uk](https://spansh.co.uk), the same service the
[galaxy search](galaxy.md) uses.

### Plotting is not searching

A search is a request and a reply. A plot is a **job**: it is submitted, queued, and waited on.
Measured on 2026-08-14, a Sol-to-Colonia neutron route came back in about three seconds and a Road
to Riches loop on the first poll.

So the wait here is longer than a search gets — ninety seconds, against fifteen. A Commander who
asks for a route across the galaxy has knowingly asked for arithmetic. Past that, the answer says
so and says what to change: a shorter route, fewer hops, a smaller radius.

A plot from one of these pages that takes longer than a second plays the
[waiting bed](speech.md#waiting-bed) until the answer appears.

**The trade route is the exception, and it is not a plot at all.** It asks for markets and then
does the arithmetic here, which is what lets it hold cargo past a station and come home again — see
[`plot_trade_route`](#plot_trade_route) below.

### Your ship fills in its own numbers

Nobody says "plot me a route to Colonia from Sol at 52.31 light years a jump". Jump range, origin
and cargo capacity come from the journal.

**Your credit balance does not.** It is in the journal, and it is the one figure here that is
about you rather than about your ship — so a trade route asks for the number instead of reading
it. Cargo capacity is a property of the hull and the route means nothing without it; what you are
worth is nobody's business but yours.

### What comes back

A Sol-to-Colonia plot at a 50 ly range, measured on 2026-08-14, is 131 waypoints and 168 jumps. Reading that out is not an answer, so the
totals come first and the next handful of waypoints follow — which is how the route is flown
anyway. You plot the next waypoint when you reach this one.

**That cap belongs to speech, not to the plan.** The whole route is kept, and the **Astrometrics** tab
in the window draws all of it — see [the panel](interface.md#panel). The same tab plots without
speaking, and a route plotted by voice appears there the moment it is worked out, because both
paths write and read one plan rather than each keeping their own.

```text
Sol to Colonia: 22,000 light years, 168 jumps across 131 waypoints.

The first 5:
  PSR J1752-2806 — 10 jumps, 371 ly; neutron, supercharge here; 21,629 ly left
  Nova Aquila No 3 — 6 jumps, 279 ly; neutron, supercharge here; 21,350 ly left
  ...

126 more after that. Ask again from further along and I will plot the rest.
```

The neutron flag is the only line that changes what you do on arrival, so it is on the waypoint
rather than in a preamble.

Trade stops carry **when the market was last reported**, for the same reason outfitting stock does.
A route can be arithmetically perfect against a four-year-old price and worth nothing at all.

#### `plot_next_stop`

Plots the next stop on a stored plan — the Neutron Plotter's waypoints, a Road to Riches loop's
stops, a trade run's stops, an [exobiology route](exobiology.md)'s systems, or an outfitting route's stations — through the galaxy
map, the same way `plot_course` does. "Plot next neutron jump", "plot next riches stop", "plot next
trade stop" and "plot next exobiology stop" reach this with no model involved, through the keyword
router.

```json
{"type":"object","properties":{"kind":{"type":"string","description":"Which stored plan to plot the next stop from.","enum":["neutron","riches","trade","exobiology","outfitting"]}},"required":["kind"],"additionalProperties":false}
```

The next stop is the first one after the furthest reached (kept by the plan, see
[navigation](navigation.md)) whose system is not the one the Commander is standing in — so a
trade plan's first stop, the station it was plotted from, is never plotted back to. Where nothing
has been reached, the search starts at the first stop.

The answer says where the stop sits on the plan, "stop 2 of 21", and a trade stop's answer also
names the station:

```text
Course plotted to PSR J1752-2806. Stop 2 of 21.
```

Asking for a kind with nothing stored says so rather than plotting anything, and so does asking
past the last stop. Only an arrival moves the reached stop forward — asking for the next one
again before then plots the same system again.

#### `save_route`

"Save this trade route as tritium loop" keeps a copy of the plotted route under that name, as **Save
this route** on its page does. With no kind named it is the route plotted most recently. The copy has
no stop reached and nothing bought. With nothing plotted, d47 says so and saves nothing.

```json
{"type":"object","properties":{"kind":{"type":"string","description":"Which plotted route to save.","enum":["neutron","riches","trade","exobiology","carrier","outfitting"]},"name":{"type":"string","description":"What to call it, in the Commander\u0027s words. Defaults to the route\u0027s own headline."}},"required":[],"additionalProperties":false}
```

#### `list_saved_routes`

"List my saved routes" gives each saved route's name and kind, the newest plotted first. The spoken
answer names three at most and counts the rest. It reaches this with no model involved. Only the
routes of the Commander who is flying are listed, opened or followed.

```json
{"type":"object","properties":{},"required":[],"additionalProperties":false}
```

#### `open_saved_route`

"Open the tritium loop route" shows it on the panel, view only. It is the same page as pressing **Open**
in the Saved routes list on **Astrometrics › Plan**. The route being followed does not change.

```json
{"type":"object","properties":{"kind":{"type":"string","description":"The route\u0027s kind, when two share the name.","enum":["neutron","riches","trade","exobiology","carrier","outfitting"]},"name":{"type":"string","description":"The saved route\u0027s name, as listed."},"plotted":{"type":"string","description":"When it was plotted, as listed, when two share the name and kind: yyyy-MM-dd HH:mm."}},"required":["name"],"additionalProperties":false}
```

A name is matched ignoring case. When several saved routes have the name, d47 asks which one, by kind
and then by plot date. When none has it, d47 lists what is saved and opens nothing.

#### `follow_saved_route`

"Follow the tritium loop route" copies the saved route over the plotted route of the same kind, with
no stop reached and nothing bought. From then on it is that kind's plotted route: `plot_next_stop`
plots from it, arrivals move it on, and the panel marks its next stop. The saved route does not
change, so it can be followed again.

```json
{"type":"object","properties":{"kind":{"type":"string","description":"The route\u0027s kind, when two share the name.","enum":["neutron","riches","trade","exobiology","carrier","outfitting"]},"name":{"type":"string","description":"The saved route\u0027s name, as listed."},"plotted":{"type":"string","description":"When it was plotted, as listed, when two share the name and kind: yyyy-MM-dd HH:mm."}},"required":["name"],"additionalProperties":false}
```

The name is matched as for `open_saved_route`. The reply names the route and its first stop:

```text
Following the saved trade route "Tritium loop". The first stop is Sol, Abraham Lincoln. It was plotted 12 days ago, so what the stations buy and sell may have changed. Say 'plot next trade stop' to plot the next stop.
```

The plot's age is given for a trade or outfitting route plotted more than a day ago. A carrier route
can be followed too, but `plot_next_stop` does not plot a carrier's jumps, so the reply does not offer
it.

### The Galaxy map page

The **Astrometrics** tab's **Galaxy map** is d47's own drawing, not Elite's galaxy map. It draws the
42 regions, every system you have arrived in, the route Elite plotted and where you are, top-down,
from journals already on this machine. Nothing is fetched. Two optional pictures, Star density and
Reported systems, are laid under the marks; they come with d47 and are as old as the release.

- **GALAXY**, **HERE** and **ROUTE** frame the view: the whole galaxy, 400 ly around you, or the
  plotted route. HERE needs your position and ROUTE a route with two positioned stops; without
  them the button is greyed.
- **+** and **−** zoom in steps from 100 ly to 102,400 ly across, and the four arrows move a quarter
  of the view.
- The four corner tiles of the arrow pad turn the map 15° anticlockwise or clockwise and tilt it
  15° down or up, from top-down (0°) to edge-on (90°). The middle tile, Top down, sets the turn and
  tilt back to 0. A tile that would not move the view is greyed. The map shows "heading … · tilt …"
  while it is turned or tilted, and at 90° it marks the galactic plane with a line. GALAXY, HERE and
  ROUTE keep the turn and tilt.
- On the desktop the mouse wheel zooms, a left drag turns and tilts the map, and a right or middle
  drag pans it. A left click without a drag selects a system. A right click without a drag opens a
  menu at the pointer whose first line names what is under it. **Pin here** on empty map marks the
  point of the galactic plane under the pointer, finds the system nearest it with galaxy search and
  pins that system; on a system the map draws it pins that system with no search. **Bookmark** on a
  system the map draws bookmarks it under its own name, as the strip's **Bookmark** tile does; over
  empty map it is greyed. On a pin the menu offers **Bookmark** and **Remove pin**, which deletes the
  pin at once. On a system that has bookmarks the menu offers **Edit** and **Delete** for each, newest
  first and labelled with the bookmark's name, and no Pin here or Bookmark: Edit opens the bookmark's
  edit page and Back returns to the map, and Delete deletes it at once. Pin here is greyed, with a line saying why, when
  the map is edge-on, when the point is past the galaxy's edge, when d47 does not know who is
  flying, when galaxy search is off and no system is under the pointer, and while the last Pin here
  is still searching. While the search runs the row under the map says so; a search that fails or
  finds nothing adds no pin, and the row says which, with **Retry** after a failure and ✕ to clear
  it. After a pin is added its system is selected. None of this works on the headset.
- On the desktop the map has keyboard focus when the page opens and when you click it. The arrow
  keys pan a quarter of the view, **+** and **−** zoom a step, **[** and **]** turn it, **Page Up**
  and **Page Down** tilt it, and **Home** is Top down.
- **30 DAYS**, **1 YEAR** and **ALL** choose how far back the travels go, and the line under the map
  counts the jumps and systems in that range.
- The layers on the map are chosen on the Layers picker, opened by **LAYERS · N** at the right of the
  toolbar, where N is how many are on the map. A layer taken off is not drawn and leaves the rail.
  Each row of the rail switches its layer off and on. Past eight layers the rail shows seven and
  pages: a ◄ tile, a readout such as "1–7 of 12" and a ► tile fill the eighth slot, and the page
  opens on the first. The layers, the switches and the travels
  range are kept across a restart; with nothing saved all eight are on the map and ticked, and the
  range is **ALL**.
- The **Last search** group on the Layers picker lists **Systems search**, **Stations search** and
  **Bodies search**. Each draws the last answer of that search this session, asked by voice or on
  the **Search** tab: a hollow triangle, box or octagon in each system the answer names, at every
  zoom. The map makes no search of its own; a new answer, or a further page loaded on the Search
  tab, redraws the layer. Rows the answer gave no position are counted in the line under the map.
  Where the answer has more matches than rows, the line says how many of how many the map has and
  that the Search tab's page has the rest. With no search of that kind made yet, the line says so.
  Selecting a system names the result kind and, for stations and bodies, the rows in that system.
- The same group lists **Signals search**, **Outfitting search** and **Rares search**, drawn from the
  last signals, outfitting and rares answers as a filled square between two open angles, a notched
  box and a gem with a line across it. Outfitting and rares answers carry their own positions. A
  signal is placed by the travel log and then by the position lookups the map already makes; one
  that neither places is counted in the line under the map. The map makes no search for these layers.
- **Show on galaxy map**, on the Systems search page and on the System page of the Search tab, opens
  this page centred on the system with it selected, at the zoom, heading and tilt the map has. The selection is marked
  even where no layer draws the system: the white brackets, the name and a centre point, a grey
  outline for a system the Commander has not visited and a small accent square for one they have.
- **Pins**, in the **Yours** group after **Bookmarks**, draws a cyan tack on each system the
  Commander pinned, at the position stored with the pin, which can be above or below the plane.
  Pins are kept per Commander across a restart and are drawn on the headset too. The layer is off
  the map until the first pin, which puts it on the map ticked. Selecting a pinned system names
  **Pin** in the strip. Bookmarking a pinned system on the map, from the menu or the strip, removes
  its pin, and the bookmark keeps the position the map drew the system at.
- **Exobiology**, in the **Galaxy** group on the Layers picker, fills each region's ground by how many
  species d47's exobiology catalogue lists for it: the range from the fewest to the most is divided
  into four equal steps, drawn in the accent mixed into the background at 14, 24, 34 and 46%. The
  borders and names stay with **Regions**; with Regions unticked the fill is drawn alone. Names over
  the two highest steps are drawn white. While it is ticked the legend reads "Exobiology species
  known: fewer", the four steps, then "more". Saying "show exobiology by region" adds it and shows
  the whole galaxy.
- **Star density**, in the **Galaxy** group, draws the stars the game estimates in each cell of the
  region grid, in white over the ground at fifteen opacities from 3% to 38%, smoothed at every zoom;
  a cell with no data is left as the ground. It shows the spiral arms and the gaps between them.
  It is off the map until the Layers picker adds it. While it is ticked the legend reads "Stars
  estimated: fewer", the fifteen steps, then "more". Saying "show star density" or "show the
  galactic arms" adds it and shows the whole galaxy.
- **Reported systems**, in the same group, draws how many systems Commanders have reported in each
  cell, from the Spansh dump, in blue at fifteen opacities from 2% to 62%, drawn over Star density
  when both are ticked. It shows the routes Commanders fly and the places few have been; it is not
  your own jumps, which are **Travels**. While it is ticked the legend reads "Systems reported as
  of", the date of the dump, ": fewer", the fifteen steps, then "more". Saying "show reported
  systems" or "show where Commanders have been" adds it and shows the whole galaxy. While either
  picture is drawn every region name is white.

Region names are drawn at 6,400 ly across and wider. The route's stops, the destination's name and
your system's name are drawn at 6,400 ly and closer.

### Mining routes

There are none, and that is a measurement rather than an omission: `api/mining/route` was a **404** when checked before 2026-09-08.
The service has no mining route planner.

What it does have is the ring index, and that is `find_body` on the [galaxy search](galaxy.md) —
a hotspot material, how many overlap, the ring's composition and how rich its reserves are. Naming
a mining-route tool here that silently ran a body search would be a worse answer than not having
one.

### Tools

#### `plot_route`

A route between two systems that detours through neutron stars where they help — the **Neutron
Plotter** card on the Astrometrics tab, and [a page of its own](../neutron-plotter.html).

```json
{"type":"object","properties":{"efficiency":{"type":"integer","description":"How strictly to hold to the direct line, 1 to 99. Lower finds more neutron stars and so fewer jumps, at the cost of flying further off course. Defaults to 60."},"from":{"type":"string","description":"Where to plot from. Defaults to where the Commander is now."},"jump_range":{"type":"number","description":"The ship\u0027s jump range in light years. Defaults to this ship\u0027s, from the journal. Must be over 10."},"to":{"type":"string","description":"The destination system."}},"required":["to"],"additionalProperties":false}
```

**Efficiency is backwards from how it sounds.** It is how strictly the plotter holds to the direct
line, so a *lower* number lets it wander further, find more neutron stars, and finish in fewer
jumps. Measured Sol to Colonia at a 50 ly range on 2026-08-14:

| Efficiency | Jumps |
|---|---|
| 10 | 156 |
| 25 | 157 |
| 60 (the default) | 168 |
| 100 | no route found at all |

That last row is why d47 clamps the parameter to 99. At 100 the service accepts the job and then
fails to route, which reads to a Commander as "there is no way to get there".

A jump range of 10 light years or less is refused here rather than there. The service answers
`range must be greater than 10 LY`, which is a sentence about a parameter; d47 says the ship is too
short-ranged for the plotter, which is a sentence about the ship.

#### `plot_exploration_route`

A Road to Riches loop — nearby systems holding bodies worth scanning and mapping, ordered so the
trip is short and the payout is high.

```json
{"type":"object","properties":{"from":{"type":"string","description":"Where to start. Defaults to where the Commander is now."},"jump_range":{"type":"number","description":"The ship\u0027s jump range in light years. Defaults to this ship\u0027s."},"loop":{"type":"boolean","description":"Come back to where the route started. Defaults to true."},"max_distance_to_arrival":{"type":"number","description":"How far in-system a body may sit, in light seconds. Defaults to 10,000."},"minimum_value":{"type":"integer","description":"The least a body must be worth mapping to be worth stopping for, in credits. Defaults to 500,000."},"radius":{"type":"number","description":"How far from the start to look, in light years. Defaults to 500."},"stops":{"type":"integer","description":"How many systems to visit, 1 to 50. Defaults to 10."}},"required":[],"additionalProperties":false}
```

Stops with nothing to scan are dropped. The plotter includes the system you started from, and a
loop includes the return leg; both come back with an empty body list and would read as "stop here
and scan nothing". Bodies within a stop are read out worth-most first, because that is the number
that decides whether the stop is worth making at all. The spoken answer reads the first three stops
and four bodies at each, then counts the rest: "and 2 more here." and "7 more stops after those."

#### `plot_trade_route`

A chain of buy-and-sell runs starting from the station you are docked at — **worked out here**,
over markets d47 fetched, rather than handed to somebody else's planner.

```json
{"type":"object","properties":{"avoid_permit_systems":{"type":"boolean","description":"Leave out markets in systems that need a permit to enter. Defaults to true."},"capital":{"type":"integer","description":"How many credits to trade with. Required; never inferred."},"cargo_capacity":{"type":"integer","description":"The hold\u0027s size in tonnes. Defaults to this ship\u0027s, from the journal."},"hops":{"type":"integer","description":"How many legs to plan, 1 to 10. Defaults to 5."},"jump_range":{"type":"number","description":"This ship\u0027s laden jump range in light years \u2014 full tank, full hold. Defaults to this ship\u0027s, worked out from the journal."},"large_pad":{"type":"boolean","description":"Only stations with a large landing pad."},"loop":{"type":"boolean","description":"End back where it started. Defaults to false."},"max_jumps":{"type":"integer","description":"The most jumps a single leg may take, 1 to 10. Defaults to 2."},"max_price_age_hours":{"type":"integer","description":"How stale a reported price may be, in hours; 0 for any age. Defaults to 72, three days."},"max_station_distance":{"type":"number","description":"How far in-system a station may sit, in light seconds. Defaults to 1,000."},"planetary":{"type":"boolean","description":"Also consider planetary ports, outposts and settlements, not just orbital stations. Defaults to false."}},"required":["capital"],"additionalProperties":false}
```

It cannot be planned from supercruise. The whole plan is anchored on the market you are standing
in, so there is no version of this question that can be asked in flight — and d47 says that rather
than making a request it knows is pointless.

##### How far one leg reaches

A leg is limited by jumps, not light years: `max_jumps` times the laden jump range — full tank,
full hold — is the ceiling on any one hop and the radius the sweep searches out to. The laden range comes
from the ship you are flying unless `jump_range` says otherwise, and where neither is known d47 asks
for it rather than sending a request it cannot size.

##### The hold does not have to be emptied

The thing no other planner does. A leg that sells everything is what every planner assumes, and it
is not always the best move: holding a commodity past a station that pays poorly for it, to a later
one that pays well, can beat taking the money now.

That is why the plan reads as a sequence of **stops** rather than of legs — sell these, keep those,
buy that, go:

```text
3 hops from Abraham Lincoln, 412,800 credits on 50,000,000 in a 384 tonne hold, over 44 light
years, up to 2 jumps a leg at 60 light years.

Abraham Lincoln in Sol
  buy 384 × Gold at 9,400 — 3,609,600 cr
  your own prices, read 2026-08-19

Diaz Chemical Holdings in RR Caeli — 20.9 ly, 1 jump, 120 ls in
  keep 384 × Gold — this station only pays 11,200
  prices reported 2026-08-18
```

A `keep` line always says what declining to sell here is worth. A Commander who is not told why
they are flying past a buyer will sell there, and then the plan they were given stops being the
plan.

The hold it planned with is always in that opening line, because the figure it planned with and the
figure on the ship do not always match — see limpets, below.

##### Round trips

`loop` ends the route back at the station it started from, so an evening's trading finishes at your
own base rather than four systems away. A shorter loop that pays better than the long one you asked
for is a better answer, not a shortfall, so it is taken.

##### Limpets never sell here

`cargo_capacity` defaults to the hold's size minus the limpets aboard, read from `Cargo.json`. A
trade route never sells limpets, so counting them as freight would plan for tonnage that is never
for sale. Say `cargo_capacity` yourself and it is taken exactly as given, limpets or no.

##### Planetary ports

`planetary` also considers surface stations — planetary ports, outposts and settlements — rather
than orbital stations alone. Off by default, because a leg that lands is a leg with a different
approach than a leg that docks, and a Commander who did not ask for that should not be routed
through it.

##### Permit systems

`avoid_permit_systems` drops markets in systems that need a permit to enter. **On by default**: a
stop you cannot fly to is not a stop, and the plan gives no warning at the point of plotting.

This one is answered from a shipped table rather than from the search, because the station index
has no permit field to ask about. Measured on 2026-09-20 against a station search anchored on
Alioth, which is permit-locked: no `needs_permit` on any result, and `permit`, `system_permit`,
`requires_permit` and `permit_name` all answer `field_values` with a 500. The flag lives on the
*system* index, where it is both a result field and a working filter — so `tools/gen-permits.py`
reads it from there and writes `src/D47.Core/Knowledge/PermitSystems.tsv`, 2,702 systems as of that
date.

A table rather than a second request, for two reasons. The rule has to apply to the markets you
have stood in yourself, which are merged in from `data/markets.json` and were never returned by any
search. And a permit list fetched per plan can fail, which would leave the plan either silently
unfiltered or refused outright; a shipped table always answers, with no network at all.

**The station you are docked at always survives it.** Sol and Shinrarta Dezhra both need permits,
and both are among the busiest markets in the game — refusing to plan from where you are already
standing would be the rule breaking the feature. The filter applies to every other stop.

Re-run the generator when Frontier locks or unlocks a system. A stale table routes you to a stop
you cannot reach and says nothing about why, which is the one way this switch can be wrong.

##### What it will not promise

**It does not model market saturation.** Selling far more of a commodity than a station has demand
for drops what the rest of it fetches, and by how much is *not known*. A constant guessed here
would make every profit in every plan wrong in a way that reads exactly like the feature working,
so no leg ever sells more than a station asked for, and the plan says so every time. An accurate
version of that figure is derivable from your own `MarketSell` events, and that is a different
piece of work.

**Fleet carriers are left out**, and the plan says how many. They set their own prices and then
move: measured on 2026-08-19, the best Gold price within 50 light years of Sol was 4,760,900
credits at a carrier against 52,282 at the best station. A planner that ranks on price and does not
know what a carrier is builds every plan around one, and half of them have jumped by the time you
get there.

**Rares are left out.** They are priced per station, capped at a handful of tonnes by the game
itself, and worth less the closer they are sold to home — none of which is modelled, so they are
not planned with rather than mispriced.

##### Where the prices come from

Two places, and each stop says which.

Everything beyond where you have been is [spansh.co.uk](https://spansh.co.uk) — the same host, the
same setting and the same disclosure as the searches, because it is the same decision you are
making. Every station in a search result carries its whole market, so this needs no galaxy dump and
no extra permission; it is third-party data and it is treated as untrusted, like the journal and
in-game comms.

**One question asks somewhere else.** *Where do I buy this* and *where do I sell this* — the
commodity search on the [galaxy page](galaxy.html#find_nearest_station) — read
[Ardent Insight](https://ardent-insight.com) instead since
[#350](https://github.com/dseelinger/d47/issues/350), because it applies each EDDN message as it
arrives and a Community Goal rush moves a market faster than a station index is rebuilt. A **trade
route** is not that question and still comes from spansh, whose search returns whole markets for
every station at once, which is what a route needs and what one commodity's index cannot give.

Where you have docked and opened the commodity board, Elite wrote `Market.json` and d47 kept it.
Those are your own prices — exact, free, and covering almost nothing of the galaxy. The rule is
**newer wins**: your reading of the board an hour ago beats a report from last week, and a report
from this morning beats what you saw a month ago. The last 25 markets you have seen live in
`data/markets.json`, which is readable and hand-editable like everything else in `data/`.

Every stop carries when its prices were reported, for the same reason outfitting stock does. A
route can be arithmetically perfect against a four-year-old market and worth nothing at all.

##### How long it takes

Ten hops, and in seconds rather than minutes.

The arithmetic was never the problem. Holding cargo makes the state carried between hops *credits
and cargo* rather than credits, so a plain search over ten hops is the reachable set raised to the
tenth power — the version that does not finish. d47 runs a bounded one instead: a beam of the best
200 partial routes carried hop to hop, with each leg's buy-and-sell decision solved inside it.
Measured before 2026-09-08 at the real shape — ten hops, 150 markets, 30 commodities — that is 300,000 leg
evaluations and tens of milliseconds.

What costs is asking. A station search answered in 1.1 to 1.3 seconds whatever it returned, measured before 2026-09-08, so the
bill is the number of requests and hardly the size of them: d47 asks for the largest pages the
service gives, and caches what comes back, because a market does not move between two plans made a
minute apart.

#### `best_commodities_for`

"Best commodities to buy for Sol" says what to buy at the station you are docked at to sell in
Sol — the same answer [Trading Mode](callouts.md#trading-mode) gives on its own once a route is
plotted, asked about any system.

```json
{"type":"object","properties":{"system":{"type":"string","description":"The system to sell in."}},"required":["system"],"additionalProperties":false}
```

It needs the market you are docked at, so it answers nothing from supercruise. The hold it plans
with is the cargo capacity minus the limpets aboard, the same default a trade route uses, and it
reads the same saved trade filters (#311) — the price age, the pad size, planetary ports, station
distance. Where nothing at the destination pays more than you bought for, it says so:

```text
Nothing here sells at a profit in Sothis.
```

The answer names the best two. The **Best cargo** page on the Astrometrics tab, after Market, draws
every commodity that sells at a profit, best total first, from the same search. Type a system into
**Sell in** and press **Find cargo** or Enter; **Route end** fills in the last system of the route
you have plotted. Each row gives the station that pays most, the profit a tonne, the tonnes and the
total, and under the tonnes what limited them: `HOLD`, `SUPPLY` (what the station you are docked at
sells) or `DEMAND` (what the buyer takes). A question asked by voice shows on the page too. The page
searches only when asked.

#### `plot_carrier_route`

"Plot my carrier to Colonia" plots your own fleet carrier's jumps through spansh's carrier plotter.
It reads four figures from the last carrier management reading — the tank, the tritium in the hold,
the capacity and the used capacity — and sends them with the start and the destination. It moves nothing: a
carrier jump is still yours to schedule in game.

```json
{"type":"object","properties":{"from":{"type":"string","description":"Where to plot from. Defaults to where the carrier is now."},"return_trip":{"type":"boolean","description":"Come back to the start, counting the tritium for both legs. Defaults to true."},"to":{"type":"string","description":"The system the carrier should go to."}},"required":["to"],"additionalProperties":false}
```

**The return trip is on by default.** A one-way plot lands the carrier with an empty tank and an
empty reserve, so the plot that counts is the one that brings it home. The answer gives the jumps,
the tritium for the whole journey, the restock stops (three named, the rest a count), how many
waypoints have a pristine icy ring to mine from, and how old the management reading is:

```text
Sol to Colonia and back: 90 jumps, 6,084 t of tritium for the whole journey.
Restock 1,000 t at Sol, 964 t at Pyraleau OA-Q c21-5, 964 t at Clooku GK-S c19-54 and 4 more stops.
40 waypoints have a pristine icy ring to mine tritium from.
Tank and hold read from carrier management 2 days ago.
```

The answer ends with where to buy tritium near the destination: "Tritium is sold at" a station
within one jump, with when its market was reported, or that nothing within one jump sells it. On a
one-way plot it adds "Plot it as a round trip and carry the whole total."

Used capacity is the carrier's total capacity less its free space, so crew, shipyard and outfitting
stock and reserved market space all count: fuel burn follows mass, and cargo is mass. The tritium in
the hold is counted inside that figure, never beside it. Where the hold's tritium has not been seen,
the plot assumes none and says so.

It refuses rather than guessing: a squadron carrier, a Commander with no carrier, or a carrier whose
management panel has never been opened gets a sentence saying which, and nothing is recorded.

#### `plot_outfitting_route`

"Plot a route to buy a 6A fuel scoop and a 5A frame shift drive" finds the fewest stations near a
system that sell the whole list between them, and keeps the result as an outfitting plan that
`plot_next_stop` follows like a trade run. The stored plan marks each item bought as you buy it.

```json
{"type":"object","properties":{"items":{"type":"string","description":"Comma-separated: modules by name with an optional size, rating and mount, the vehicles Nomad, Rhino, Scarab and Scorpion, and ships, such as \u00225A Frame Shift Drive (SCO), 2F Multi-Cannon gimballed, Python Mk II\u0022."},"max_distance":{"type":"number","description":"How far to look, in light years. Default 500."},"max_report_age_hours":{"type":"integer","description":"Leave out reports older than this many hours, 1 to 8,760. Default 72, three days; 0 means any age."},"min_pad":{"type":"string","description":"Large, or Medium for at least one medium pad.","enum":["Medium","Large"]},"near":{"type":"string","description":"Search out from this system. Defaults to theirs."},"storage_checked":{"type":"boolean","description":"False when the list was worked out without counting stored modules."}},"required":["items"],"additionalProperties":false}
```

The planner takes the station that sells most of what is still needed, the nearer one on a tie, up
to six stops, then visits them nearest-next from the reference system. An item that no station in
range sells, or that the six stops had no room for, is named as not found. A station in a permit system is left out unless your navy rank or a past visit shows you hold the permit, and a starter system is always left out; an item only sold in such systems is named as not found, with the permit system. A ship's To buy tile passes `storage_checked` as false when module storage has not been seen, and the stored plan then carries a "Storage not checked" notice. It passes `max_report_age_hours` from its Max report age field, 3 days unless changed. It does not look for the
cheapest total, because the station search carries no module prices. The answer gives the number of
stops, the first stop and what to buy there, and the items not found.

Only stock reported within `max_report_age_hours` counts, three days when the argument is left out. The
stored plan keeps the age, the pad size and each stop's report date, and Astrometrics › Plan shows the
age beside a Search button that plots the same list again with another age.

A stop that buys a ship is checked against EDSM's last shipyard report for that station, for up to
five stations in four seconds. Where the report is at least as new as the search's and does not list
the hull, the station no longer sells it, and the route is planned again without it, up to three
times. The answer names each station left out. A stop that was not checked stays, and so does every
stop when EDSM cannot be read. A list with no ship reads nothing from EDSM.

### Notes for anyone reading the code

The route endpoints have a property the search endpoints do not: **they echo back the parameters
they understood, and only those.** That is a local oracle for which keys are real, and it is how
these were established rather than guessed. A dropped key is not an error — the plot runs with that
parameter at its default, which is the quietest way to be given a wrong answer.

**The borrowed trade planner used to be behind this tool and is not.** `api/trade/route` is still
real and still answers; d47 stopped asking. It could not hold cargo between legs, it silently
dropped `loop` and `capital` alike — a trade plot with no capital finds nothing affordable and
reports an empty route, which looks exactly like a correct answer about a Commander with no money —
and, measured before 2026-09-08, it took forty-eight seconds over four hops. Those are not parameters of somebody else's planner
but a different problem. It was **replaced rather than kept as a fallback**: two tools that both
plan trade routes and disagree is worse than either alone.

What the station search will and will not do, measured on 2026-08-19, because both halves shaped
the design:

| | |
|---|---|
| Narrowable server-side | distance from a reference system, pad size, station type, which commodities a station deals in |
| Accepted and **silently ignored** | any bound on price or demand — 203 stations for `demand >= 1`, 203 for `demand >= 50000`, 203 for no bound at all |
| Rejected outright | every sort shape tried against a commodity's price, HTTP 400 |

So the shortlist arrives unranked and d47 ranks it. Two more habits worth not rediscovering: a
commodity filter must be a list of **objects** (`[{"name":"Gold"}]`) — a bare string list is
ignored and returns everything — and the commodity filter is coarse, matching what a station
*deals in* rather than what it currently pays for. 49 of 200 "Gold importers" near Sol had any Gold
demand at all.

"No route exists" arrives as a **completed** job whose status is `failed`, not as an outage. It is
reported as an answer, because retrying will fail identically every time. An outage, a rate limit
and a refusal are all separate sentences, and a refusal quotes the service's own reason — unlike
the searches, the plotters actually say what was wrong ("Could not find finishing system"). That
text is third-party and on its way into a prompt, so it is single-lined and length-capped before it
goes anywhere.

The poll interval is fixed rather than backing off. The wait is bounded and short, jobs that finish
quickly finish on the first or second poll anyway, and a backoff would leave the slowest case
waiting well past finishing before anybody noticed. The delay is injected, so the whole loop —
including the ninety-second budget — is tested without a second of real time passing.

**The galaxy plotter is not wired up.** `api/generic/route` is real and it does not take a jump
range: it needs the drive's physics — `optimal_mass`, `fuel_power`, `fuel_multiplier`,
`max_fuel_per_jump`, `range_boost` — and answers `ship details are invalid` without them. Some of
that is in the journal's `Loadout` engineering modifiers and some needs a module specification
table. It is a real feature and it belongs behind the one that provides that table, not bolted on
with numbers d47 would have to invent.
