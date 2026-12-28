---
title: Headset
group: Interface
nav_order: 128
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
<p class="intro">Three steps to D47 in the headset.</p>
<section>
<h2><span class="num">1</span> Start SteamVR first, then D47.</h2>
<p class="say">Start SteamVR first, then D47, and check that Show D47 in the headset is on. With Elite on OpenXR and no SteamVR, turn on Show D47 without SteamVR.</p>
<p class="expect">The panel appears in the headset as an overlay beside the game, and the Headset row reads "Showing in the headset."</p>
<svg viewBox="0 0 880 252" role="img" aria-label="Headset">
 <rect x="20" y="16" width="840" height="212" fill="var(--surface-alt)" stroke="var(--border)" stroke-width="2"/>
 <text x="44" y="52" font-size="17" font-weight="700" fill="var(--text)">Headset</text>
 <rect x="44" y="70" width="792" height="42" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="68" y="98" font-size="16" fill="var(--text)">Show D47 in the headset</text>
 <text x="812" y="98" text-anchor="end" font-size="16" fill="var(--text)">on</text>
 <rect x="44" y="126" width="792" height="42" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="68" y="154" font-size="16" fill="var(--text)">SteamVR</text>
 <text x="812" y="154" text-anchor="end" font-size="16" fill="var(--text)">running</text>
 <text x="44" y="222" font-size="15" fill="var(--text-muted)">D47 draws over Elite as an overlay. It is beside the game, never inside it.</text>
</svg>
</section>
<section>
<h2><span class="num">2</span> Put the panel where you want it.</h2>
<p class="say">Say "move the panel left", "move the panel closer" or, looking at a spot, "place the panel here".</p>
<p class="expect">The panel moves 5 cm a step, or "Put it where you are looking." for the placement; with no headset the reply says so.</p>
<svg viewBox="0 0 880 176" role="img" aria-label="The ask row with a question typed into it">
 <rect x="20" y="24" width="840" height="52" fill="var(--surface)" stroke="var(--accent)" stroke-width="2"/>
 <text x="44" y="57" font-size="17" fill="var(--text)">put the panel down</text>
 <text x="836" y="57" text-anchor="end" font-size="15" fill="var(--text-muted)">Ask</text>
 <text x="20" y="118" font-size="16" fill="var(--text-muted)">"lock it to my head" — "move it left" — "bring it nearer" — "tilt it up"</text>
 <text x="20" y="152" font-size="16" fill="var(--text-muted)">World-locked stays where you put it. Head-locked follows you.</text>
</svg>
</section>
<section>
<h2><span class="num">3</span> Set the size and the distance.</h2>
<p class="say">Say "zoom the panel in", or set Distance, Size and Panel opacity in the Headset settings.</p>
<p class="expect">"The panel is drawn at" the new percentage; the settings change the panel to match.</p>
<svg viewBox="0 0 880 308" role="img" aria-label="Headset">
 <rect x="20" y="16" width="840" height="268" fill="var(--surface-alt)" stroke="var(--border)" stroke-width="2"/>
 <text x="44" y="52" font-size="17" font-weight="700" fill="var(--text)">Headset</text>
 <rect x="44" y="70" width="792" height="42" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="68" y="98" font-size="16" fill="var(--text)">Distance</text>
 <text x="812" y="98" text-anchor="end" font-size="16" fill="var(--text)">1.1 m</text>
 <rect x="44" y="126" width="792" height="42" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="68" y="154" font-size="16" fill="var(--text)">Size</text>
 <text x="812" y="154" text-anchor="end" font-size="16" fill="var(--text)">0.9 m wide</text>
 <rect x="44" y="182" width="792" height="42" fill="var(--surface)" stroke="var(--border)" stroke-width="1.5"/>
 <text x="68" y="210" font-size="16" fill="var(--text)">Opacity</text>
 <text x="812" y="210" text-anchor="end" font-size="16" fill="var(--text-muted)">85%</text>
 <text x="44" y="278" font-size="15" fill="var(--text-muted)">The tilt is worked out from these, so a panel below eye level faces you without being told.</text>
</svg>
</section>
<section>
<h2><span class="num">!</span> The one that stops people.</h2>
<p class="say">Minimise the desktop window if you want it out of the way.</p>
<p class="expect">The overlay stays in the headset; only closing D47 removes it.</p>
<svg viewBox="0 0 880 152" role="img" aria-label="The desktop window can be minimised and the overlay stays.">
 <rect x="20" y="20" width="840" height="112" fill="var(--surface)" stroke="var(--danger)" stroke-width="2.5"/>
 <text x="440" y="62" text-anchor="middle" font-size="19" font-weight="800" fill="var(--danger)">The desktop window can be minimised and the overlay stays.</text>
 <text x="440" y="100" text-anchor="middle" font-size="16" fill="var(--text)">They are independent on purpose. Closing D47 is what takes the quad away, not minimising it.</text>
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
<p class="intro">D47 attaches to SteamVR, or loads as an OpenXR layer in Elite, and draws its panel over the game.</p>
<section>
<h2><span class="num">1</span> D47 attaches to SteamVR and never starts it.</h2>
<svg viewBox="0 0 880 128" role="img" aria-label="D47 waits for SteamVR and a switched-on headset">
 <rect x="20" y="16" width="840" height="96" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="440" y="56" text-anchor="middle" font-size="18" font-weight="700" fill="var(--text)">"SteamVR is not running. D47 will attach when you start it."</text>
 <text x="440" y="90" text-anchor="middle" font-size="18" font-weight="700" fill="var(--text)">"No headset is switched on. D47 will attach when one appears."</text>
</svg>
<p class="body">D47 looks for a running SteamVR and a switched-on headset every few seconds. When either is missing it says which, and attaches when it appears.</p>
</section>
<section>
<h2><span class="num">2</span> The headset panel is the same app drawn a second time.</h2>
<svg viewBox="0 0 880 162" role="img" aria-label="The panel in the headset is a second drawing of the same view">
 <rect x="20" y="16" width="840" height="130" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="440" y="56" text-anchor="middle" font-size="16" fill="var(--text-muted)">Look at a spot.</text>
 <text x="440" y="90" text-anchor="middle" font-size="18" font-weight="700" fill="var(--text)">Say "place the panel here".</text>
 <text x="440" y="124" text-anchor="middle" font-size="18" font-weight="700" fill="var(--text)">"Put it where you are looking."</text>
</svg>
<p class="body">The panel moves to the middle of your view, as far away as it already was, turned to face you. It stays there until you move it again.</p>
</section>
<section>
<h2><span class="num">3</span> Size, Scale and Resolution are three separate levers.</h2>
<svg viewBox="0 0 880 162" role="img" aria-label="Size is metres across, Scale is content size, Resolution is pixels">
 <rect x="20" y="16" width="840" height="130" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="440" y="56" text-anchor="middle" font-size="18" font-weight="700" fill="var(--text)">Size: metres across</text>
 <text x="440" y="90" text-anchor="middle" font-size="18" font-weight="700" fill="var(--text)">Scale: how large the content is drawn</text>
 <text x="440" y="124" text-anchor="middle" font-size="18" font-weight="700" fill="var(--text)">Resolution: how many pixels it holds</text>
</svg>
<p class="body">Size moves the panel edges. Scale draws the same content larger inside the same edges. Resolution decides how many pixels the panel can hold.</p>
</section>
<section>
<h2><span class="num">4</span> Each voice command answers with one fixed line.</h2>
<svg viewBox="0 0 880 128" role="img" aria-label="The placement command answers with a fixed line">
 <rect x="20" y="16" width="840" height="96" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="440" y="56" text-anchor="middle" font-size="18" font-weight="700" fill="var(--text)">"Put it where you are looking."</text>
 <text x="440" y="90" text-anchor="middle" font-size="16" fill="var(--text-muted)">VrCapability.cs</text>
</svg>
<p class="body"><code>VrCapability.cs</code> answers a successful placement with this line. With no headset session the reply says so, because a headset has no transcript to read.</p>
</section>
</div></div>
</details>

<div class="d47-eli5"><div class="d47-frame">
<div class="next">
<div class="next-title">Where to go next</div>
<div class="cards">
<a class="card" href="interface.html"><span class="ct">The window →</span><span class="cd">The same panel on the surface you can point a mouse at.</span></a>
<a class="card" href="settings.html"><span class="ct">Settings →</span><span class="cd">Where every row on this page lives, and why Settings is desktop-only.</span></a>
</div>
</div>
</div></div>

## The details

Directive 47 in your headset, drawn over Elite in your own cockpit.

It sits alongside the game rather than replacing it. It never hooks Elite, never touches its
process, and never takes over the frame — it is an overlay, the same way SteamVR's own dashboard
is.

### Ask for it

> "is the headset working"
> "headset overlay off"
> "mini panel"
> "full panel"
> "hide VR panel"
> "show VR panel"

### The order does not matter

SteamVR first, Directive 47 first, SteamVR restarted halfway through the evening — none of that
is something you should have to think about. Directive 47 looks for a headset every few seconds
and builds everything the moment one appears.

It **attaches** to SteamVR rather than starting it. If SteamVR is not running, or your headset is
switched off, Directive 47 waits and tells you which of the two it is waiting for:

```text
SteamVR is not running. D47 will attach when you start it.
```

```text
No headset is switched on. D47 will attach when one appears.
```

Nothing here starts SteamVR on your behalf. Launching it uninvited on a machine whose headset is
off takes over your desktop for no reason.

### Without SteamVR

Elite can run on OpenXR through a mod, on a runtime that is not SteamVR's. Turn on **Show D47 without
SteamVR** and D47 serves the headset through an OpenXR layer in Elite's own process. The route was
tested on Virtual Desktop's runtime; Meta's runtime is untested.

On this route, saying "take a picture" also keeps a picture of the headset view with D47's panel in
it, beside Elite's own screenshot (see [Screen](screen.md#in-the-headset-without-steamvr)).

### What you get

Two things float in front of you.

**The panel** — the same panel as on the desktop, not a picture of it. It is the same app drawn a
second time, so the windowed version can never do something the headset version cannot.

**A Settings row that opens a window is refused, and the panel says so.** Some Settings rows open a
second window over the desktop panel: what Directive 47 remembers, the directions it has drafted,
your notes, the logbook, the audio recorder, the Features list, your own ship cores, macros,
switches, and the arrow that clears a stored key. A window cannot appear in a headset at all, so a
ray press on one of those says “Not currently supported in VR” over the panel and opens
nothing. Everything else on the page is pressed as usual.

**Captions** — everything Directive 47 says, written underneath. They place themselves and clear
themselves, and there is nothing to drag them somewhere you would not see them. You choose which
of two places they sit — in your view, or low in the cockpit — and Directive 47 works out the rest.

### Moving it about

**Say where you want it.** The panel moves a step at a time, in whichever direction you name:

> "move the panel left" / "move the panel right" / "move the panel up" / "move the panel down"
> "move the panel closer" / "move the panel further away"
> "turn the panel left" / "turn the panel right"
> "tilt the panel up" / "tilt the panel down"

One step is 5 cm, or 5 degrees for a turn or a tilt. Say it again for another step. **Turning**
swings the panel's face towards that side; **tilting up** leans it back towards your eyes, which is
what a panel sitting below them wants.

It acts on whichever panel is on screen — big or mini — and each keeps its own place. If the panel
was still riding your head when you asked, Directive 47 puts it down in front of you first and then
moves it.

**Or look where you want it and say so.** The panel on screen moves to the middle of your view, as
far from you as it already was, turned to face you:

> "place the panel here" / "put the panel here" / "panel here"

Looking down puts it lower and looking up puts it higher. Directive 47 reads which way the headset
is pointing, not your eyes, so it is the direction your head faces that counts. The panel becomes
world-locked and stays there; a panel that was riding your head goes at its **Distance** setting.

No model is needed for any of this. The phrases above are matched by name, so they work with no
provider configured.

**Or put it back where it started.** Forgets where the on-screen panel was placed, sets it
world-locked at its default distance, and lets it come to rest in front of you again:

> "reset the panel" / "reset the vr panel" / "reset panel position"

Size, curvature, scale and resolution are left alone, and so is the other panel. With no headset
session, the anchor and the two settings are reset all the same — the panel comes to rest the next
time the headset attaches. Each placement heading on the Settings page carries the same reset as a
glyph, for the panel that heading names rather than only the one on screen.

**Motion controllers are on by default** — see [below](#controllers) for what turning them off
costs.

Point a controller at the panel, pull the **trigger**, and it comes with you —
position and angle together, so it feels attached rather than dragged. Let go and it stays.

While a controller's ray is on the panel, push that controller's **stick** up or down and the page
under the ray scrolls a few lines, again every 150 ms while the stick stays pushed. Left and right
do nothing, and a stick on a controller that is not pointing at the panel scrolls nothing. It does
not scroll while the panel is being carried or resized.

While a ray is on the panel, Directive 47 asks SteamVR for the trigger and grip of that controller
at overlay priority, and gives them back the moment the ray leaves. On a default SteamVR install
that changes nothing you would notice: taking inputs away from other applications needs SteamVR's
**Enable global input from overlays** developer setting, which is off unless you turned it on, and
without it the game, Virtual Desktop and the dashboard keep the trigger while Directive 47 reads it
too. With it on, d47 hands the trigger and grip back when the ray leaves, and its log says when the
controllers are claimed and given back.

At other times, with **Motion controllers** on, d47 still reads A, B, X, Y, the menu button, the
stick (a Vive controller's trackpad) and its click, and the trigger and grip, from each hand at
priority zero, which takes nothing from the game. Its log says when each is pressed or released and
when a stick moves.

Nothing turns it to face you while you hold it. A panel forced upright and square cannot be
tilted to read from below or angled to sit beside you, which is most of what moving one is for.

Picking it up makes it world-locked, because picking something up and putting it down is what
world-locked means. Directive 47 does not then argue with you about the setting.

If Elite's own recenter moves your cockpit out from under a panel you had placed, put it back by
switching that panel's lock to **head**, which brings it to your face, and then nudging it — the
first nudge sets a head-locked panel down in front of you, at knee height, before it moves. 

### Bind a controller button {#controller-buttons}

Every row that takes a stick button also takes a motion controller input: the trigger, the grip, A,
B, X or Y, the menu button, the stick click, or the stick pushed up, down, left or right, on either
hand. Click the stick slot, point the controller away from the panel, and press the input. The row
names it by hand and input, for example "right controller B". Nothing is bound out of the box.

While a controller's ray is on the panel, or it is carrying or resizing the panel, the panel takes
that controller's trigger, grip and stick, and an action bound to them does not act. Anywhere else
they reach their action. Which of the two an input goes to is decided when it goes down and stays
that way until it comes up, so a trigger pulled with the ray off the panel and then swept onto it
stays with its action and does not press the panel. A, B, X, Y, the menu button and the stick click
always reach their action.

A controller counts only while there is a headset session and **Motion controllers** is on. Without
either, a bound input does nothing, and D47 does not report the controller as missing. On SteamVR,
binding an input does not take it from the game away from the panel: if Elite binds the same input,
both act.

### Resizing it

**Say "resize the panel"** and the panel on screen goes into resize mode: a coloured handle runs
along each of its edges. Point a controller at an edge or a corner — the handle under the ray
thickens — hold the trigger and pull. An edge changes one dimension and a corner changes both,
and the opposite edges stay where they were.

> "resize the panel" / "panel resize mode"
> "stop resizing" / "done resizing"

**Resizing changes the panel's shape, and the content reflows into it.** Pull the panel wider and
it gets more pixels as well as more metres, at the same density, so more room means more rows
rather than bigger ones. To make what is drawn larger without moving the edges, zoom instead.

Resize mode is a mode because the panel is something you press all session, and an edge that
resized whenever a ray brushed it would spoil presses near the edge. Out of the mode, a press on an
edge is a press. In the mode, a press anywhere away from the handles still presses, and the
**grip** leaves the mode rather than going back a page.

A drag stops at a smallest and a largest size, so a panel cannot be shrunk past the point where
its handles can be found again. Letting go writes the new size and resolution to the settings of
the panel you resized; the big panel and the mini panel each keep their own. A panel that was
riding your head is put down in the room when you take hold of a handle, the same as picking it
up.

Resizing needs the motion controllers. With them off, the **Size** and **Resolution** settings
below change the same two things.

**A ray can enter and leave without speaking, too.** A square glyph beside the help mark opens
resize mode on the full panel, when the motion controllers are on. Once the handles are showing, a
bar along the bottom offers zoom out, reset, zoom in and done — the same four things the hotkeys
and voice already reach, drawn where a ray can put a controller and inset far enough from every
edge that pressing one is never mistaken for taking hold of a handle. The mini panel carries the
bar too, but no entry glyph: voice and the hotkey are what open resize mode there.

#### Toggle the headset panel's resize mode {#hotkey-resize}

`Ctrl+Alt+S` out of the box, and it works **anywhere**, including while Elite has the foreground —
so resize mode is reachable with a controller withdrawn and no model configured. Entering and
leaving are silent: the handles appearing, or leaving, is the answer. Asking to enter it with the
motion controllers off, or with no headset session, is spoken instead — from inside a headset there
is no transcript to read it from.

Each of these four headset keys takes a stick or throttle button as well: click the stick slot on the row
and press the button, and it is bound beside the key rather than in its place. Giving it the same
kind twice replaces that one, and **Esc** while a slot listens unbinds that slot. The button works anywhere, as the key does.
A motion controller button can be bound in the stick slot as well; see
[Bind a controller button](#controller-buttons).

### Zooming it

> "zoom the panel in" / "make the panel text bigger"
> "zoom the panel out" / "make the panel text smaller"
> "reset the panel zoom"

Each step moves the panel's **Scale** one rung along the ladder the desktop window zooms with, and
reset puts it back to 100%. It acts on whichever panel is on screen. The panel's edges do not
move; the content is laid out again at the new size.

#### Zoom the headset panel in {#hotkey-zoom-in}

`Ctrl+Alt+=` out of the box, and it works **anywhere**, including while Elite has the foreground —
the same as the overlay's own keys. Steps **Scale** up one rung on whichever panel is on screen.
A stick button bound beside the key does the same.

#### Zoom the headset panel out {#hotkey-zoom-out}

`Ctrl+Alt+-` out of the box, and it works **anywhere**. Steps **Scale** down one rung. A stick
button bound beside the key does the same.

#### Reset the headset panel's zoom {#hotkey-zoom-reset}

`Ctrl+Alt+0` out of the box, and it works **anywhere**. Puts **Scale** back to 100%. A stick
button bound beside the key does the same.

### Settings

#### Show Directive 47 in the headset {#enabled}

On by default, which costs nothing if you have no headset — it looks, finds nothing, and says so.
Turn it off if you use SteamVR for other things and would rather Directive 47 stayed out of it.

> "headset overlay on" / "headset overlay off"

"Headset overlay off" switches everything off: the panel, the avatar, the video, the captions and the
SteamVR session. To hide the panel alone, say "hide VR panel". The avatar and the video go with it; the captions keep
showing and the session stays up. "Show VR panel" brings it back where it was, and also turns this
setting on if it was off. A hidden panel is not remembered across a restart.

> "hide VR panel" / "show VR panel"

#### Show D47 without SteamVR {#openxr-layer}

Off by default, and shown while Show D47 in the headset is on. For Elite running on OpenXR through a
mod, with no SteamVR.

While both switches are on, D47 writes one value under the current user's OpenXR
implicit-layer key, `HKCU\SOFTWARE\Khronos\OpenXR\1\ApiLayers\Implicit`, naming
`runtimes\openxr\XR_APILAYER_D47_panel.json` beside the running `d47.exe`. The value needs no
elevation. D47 removes it when either switch goes off, and at its next start if a switch is off; the
uninstaller removes it too.

Every OpenXR application on the PC loads the layer while the value exists, because the loader has no
per-application filter. Outside Elite the layer passes every call through and does nothing. Elite and D47
can start in either order. Elite loads the layer when it starts, so turning the switch on takes effect the
next time Elite starts.

Nothing here leaves the machine.

#### Panel content {#mode}

**Full** or **mini**. Mini is the same panel showing less — the gear, the banners and the ask box
go, the transcript stays. It is also drawn smaller, so it can sit at the edge of vision.

**Mini out of the box.** The full panel is 1.1 m across — close to fifty degrees of view — which
is a lot to meet before you know it can be moved or shrunk. Switch to full whenever you want it.

Ask for either by name, in whichever words come out:

> "big panel" / "large panel" / "full panel"
> "small panel" / "little panel" / "minimal panel" / "mini panel"

A video that is playing moves to the panel you ask for, keeping its place, and a video you start while the
headset is showing plays on the panel it is showing.

The two keep their own placements, so parking mini out to one side while the full panel stays in
front of you works the way you would expect.

**Mini means a minimal interface, not a fixed size.** It starts at 512 by 280 pixels and 0.526 m
across, and both are yours to change — with its own [resolution](#placing-a-surface) setting, or by
[resizing it](#resizing-it) in the headset to whatever shape you want.

**Mini carries no controls, only what they were showing you.** Its starting size was chosen so the
text is readable rather than so there is room — every button on it would be space taken from the
thing you opened it for. So a page's own bar goes: the checklist's filter, its ordering, its
import, its Goals switch. What stays is the list itself, **including the switch beside each
line**, so you can still mark work done from the headset. The big panel keeps the whole bar, and
that is the one headset surface where a controller can genuinely press it.

#### Motion controllers {#controllers}

**On by default for new installs.** An install that already had a settings file keeps whatever
that file held — the default only reaches a fresh one.

**What you lose with them off.** Nothing on the panel can be pressed in the headset: no buttons,
no toggles, no checklist ticks, no steppers or segments, no on-panel keyboard, no scrollbar dragging, no
grip-to-go-back, and no Settings tab. You cannot grab the panel and carry it.

**What still works.** Everything by voice: moving between tabs, going back, scrolling, answering a
question the panel is already asking, and placing the panel — see
[Moving it about](#moving-it-about) above, which is the replacement for the carry.

> "motion controllers on" / "motion controllers off"

#### Placing a surface

Six settings each, and the mini panel has its own copies of all six.

**Ask for a change and it lands on the panel you are looking at.** The two surfaces keep their own
numbers — that is the point of mini, which exists to sit smaller and further out of the way — so
*"move it closer"* means the one currently on screen, and the other one does not move. Both are on
this page in full, so setting mini up while the big panel is in front of you is a thing you can do
here whenever you like.

**"Size" and "Scale" are different questions and it is worth knowing which you want.** Size is how
big the panel itself is, in metres across — the edges move. Scale is how big the writing and the
controls on it are drawn, without the edges moving. Wanting bigger text on a panel that is already
the right size is Scale.

| Setting | What it does |
|---|---|
| Locking {#panel-lock} | Head-locked follows you; world-locked stays where you put it |
| Distance {#panel-distance} | How far in front of you, in metres. Head-locked only — a surface you put down is where you put it |
| Size {#panel-size} | How wide, in metres. Height follows the panel's proportions, so there is nothing else to set |
| Curvature {#panel-curve} | 0 is flat, 1 is wrapped around you. It applies through SteamVR and without SteamVR; on an OpenXR runtime that cannot draw a curved layer the panel is flat |
| Scale {#panel-scale} | How large the content is drawn, on the same steps the desktop window zooms with |
| Resolution {#panel-resolution} | How many pixels the panel is rendered at, which also sets its shape. The big panel starts at 1024x640, the mini panel at 512x280 |

##### Opacity is one knob for both {#opacity}

How solid the panel is, from 0.1 to 1 — and **one setting, not one per panel**. Everything in the
table above is genuinely per-surface: mini exists to be smaller and further out of the way, so its
distance, size and drop have to be able to differ. How see-through the glass is does not. It is one
preference about how much cockpit shows through Directive 47, and asking for it at half never means
*half, in one of the two modes*.

##### Three levers, and they do different things

Size, Scale and Resolution all sound like "how big", and keeping them apart is worth a minute.

- **Resolution decides how much the image can hold.** More pixels, more room for rows.
- **Size decides how big it looks in the room.** Metres across, at whatever distance you put it.
- **Scale decides how much layout those pixels carry.** It re-measures and rewraps rather than
  simply magnifying, so it is a *density* control: at 75% the default panel presents 1365x853
  worth of layout and a whole ship's slots fit; at 200% it presents 512x320 and you can read it
  from across the cockpit.

Every size on the offered list is the same shape as the big panel's default, so picking one of
them changes how much detail is in the panel and not its proportions. A size a
[resize](#resizing-it) produced keeps the shape you pulled it to, and is listed beside them.
**More pixels cost more to render, every frame**,
and past the point where the panel covers what your headset can actually resolve they buy you
nothing. Pick by looking at it, not by picking the biggest number.

Head-locked is what you want for something you glance at; world-locked for something that lives
in a particular corner of the cockpit.

**World-locked out of the box**, and put down for you the first time Directive 47 runs in your
headset: about a metre ahead of wherever you are facing, low enough that the top of the panel sits
around knee height, and tilted back so it faces you rather than the ceiling. A panel that follows
your gaze is in the way of whatever you turned to look at, which is the one thing a companion
beside a flight sim should never be.

That first position is worked out from where your head actually is — the floor comes from your
room setup, and the height of the panel from its width and proportions — so it is not a number
picked for somebody else's height or somebody else's panel size. Move it once and it is yours;
Directive 47 never places it again.

**Scale and mini are different things**, and the difference is the point: scale changes how big
everything on the panel is, mini changes how much of it there is. Zooming a panel you cannot read
makes it readable; switching to mini gives you less to read.

The mini rows work the same way: [locking](#mini-lock), [distance](#mini-distance),
[size](#mini-size), [curvature](#mini-curve), [scale](#mini-scale) and resolution — but not opacity, which
[both panels share](#opacity).
The mini panel defaults to 0.526 m across — it is meant to sit at the edge of vision — against
1.1 m for the full one.

#### Captions {#captions}

They follow the broadcast closed-caption standard rather than anyone's preference:

```text
42 characters   the most on one line
 3 lines        the most for one thing said
 3 lines        the most on screen at once
20 per second   reading speed, which decides how long one stays up
5/6 s .. 7 s    the shortest and longest a caption lingers
```

A caption stays up timed from when the **speech ends**, not when it starts. Nobody reads along
with a voice they can hear; they catch the last line after it has gone.

**A long sentence arrives as several captions, not as its last three lines.** Anything that wraps
past three lines is shown three at a time, each staying up for the longer of your reading speed and
the time the voice takes to say it, until the sentence has been shown in full. The speaking time
comes from how fast the voice has recently spoken. If Directive 47 starts saying something new while an earlier sentence is still being
shown, the new one takes over: a caption still working through something the voice finished with
is no longer captioning.

**Sounds that mean something are captioned too.** The warning tone that plays a moment before an
urgent callout is written in brackets — `[interdiction alert]`, `[attack alarm]`, `[heat alarm]` —
so a Commander reading captions gets the same head start a Commander hearing them does. The loop
tones are not captioned, because the panel already shows the loop state; ambience, music and the
thinking bed are not, because they are continuous and say nothing.

**And a caption says who is talking when it is not Directive 47.** Your carrier's tower and its
captain are different people in different voices, and a crew member you address by name answers in
theirs — so those lines open with `[Tower]`, `[Carrier]` or the crew member's own name. Directive
47's own lines carry no name: it is the voice the caption band belongs to, and putting a label on
every line would be noise. In-game messages from other Commanders are not captioned at all — they
are already written out in full, with their sender, in the Transcript's Journal File reading.

**A video's subtitles use the same band.** Subtitles from a video's SRT or WebVTT file are shown
in the caption band, wrapped to the same 42-character lines and three-line window, and your caption
settings apply to them as they do to Directive 47's lines. Each subtitle is shown for the times the
file gives it, from the video's position, so a seek or a pause shows the subtitle for the new
position at once. When Directive 47 speaks during a subtitle, the video pauses and Directive 47's line takes the band;
the subtitle comes back when Directive 47 has finished and the video plays on.

**A module's audio can be captioned in the same band.** A module that plays its own audio, such as a
book reader, can send the sentence it is speaking, and it is wrapped, paced and shown as a sentence
of Directive 47's own books is, by the same caption settings. The module has to be written to do
this. Directive 47's own lines come first: while it is speaking, the module's sentence is not shown.
Muting the module takes its caption down. Telling Directive 47 to stop does not: the module is
still playing.

Captions follow what is actually audible rather than what was generated, so if you say "stop" the
captions stop with the voice. A caption still sitting there after a silence command is Directive
47 visibly not having stopped.

**They stay level with the horizon, not with your head.** Head-locked captions follow where you
are looking — turn or look down and they come with you — but they ignore how far your head is
*tilted*, so the text runs along the same line the cockpit does instead of along your eyeline.
Tilt your head twenty degrees and the captions stay put and level while your view rolls around
them. There is no tilt dial and deliberately so: a caption is either level or it is wrong, and an
angle you have to trim by hand is a way of shipping it wrong.

If your captions look level but the *cockpit* does not, that is Elite's own recenter having been
taken with your head tilted — recenter again with your head straight, and both agree.

#### Caption position {#position}

`head` or `world`. Two positions, both worked out for you, and nothing else about where captions
go is settable — there is no distance, no curvature and nothing to reach out and drag.

**`head` is the default.** The band hangs a little below the middle of your view, 1.6 m out, and
goes where you go. It is always readable, which is the one thing a caption has to be.

**`world` puts it in the cockpit instead**, in a fixed strip between the console and your feet:
0.8 m ahead of where you sit and 0.67 m below your eyeline, so it covers the band from about 37°
to 43° down. It stays there while you look around, the way the cockpit does.

Why you might want that: a head-locked caption is the only thing in the headset that does *not*
move when you turn your head. Your eyes report a band holding perfectly still while your inner ear
reports a turn, and that disagreement is what motion sickness is made of — so a band that sits in
the room instead of on your face is the more comfortable of the two for anyone it bothers. World-
locked is also that little bit steadier when you move your head fast: head-locked captions are put
level again every time the overlay is served, and the headset carries them rigidly in between, so a
quick roll tilts them until the next frame. A strip sitting in the cockpit is not being carried, so
there is nothing to catch up.

What it costs, plainly: you have to glance down for it. Head-locked is always in front of you and
world-locked is somewhere you look. That trade is yours, which is why this is a row and not a
ruling.

The strip is measured from your **seated position**, not dropped where you happened to be looking,
so it cannot drift and there is nothing to put back. If it ever sits wrong, it is your seated
position that has moved: use SteamVR's own *Reset Seated Position* with your head straight and the
band comes with it.

Text is the same size either way. The strip is nearer than the head-locked band, so it is
correspondingly narrower — both cover the same 30° of view, and [caption size](#size) means the
same thing in both.

#### Caption size {#size}

`small`, `medium` or `large`. Three sizes rather than a number, because a caption is either
legible at a glance or it is not, and there is nothing useful between two adjacent values.

#### Caption background {#background}

How solid the box behind the text is.

A caption sits over a starfield, a station's floodlights and your own instruments. Text with
nothing behind it is unreadable against half of those — which is why broadcast captions have
always sat on a box, and why the box is not fully solid, since one you cannot see through is a
hole cut in your cockpit. The text stays fully opaque whatever you set; only the box fades.

#### Reading speed {#speed}

Characters a second. `20` is the standard's adult rate, `17` its children's rate, and `12` is
there because reading speed is the one thing about a caption that is a property of the reader
rather than of the caption.

#### Recentre Elite's view

Say "recentre the headset", "recenter the headset", "reset the headset", "recentre the view" or
"reset vr" to press the game's `HMDReset` key. It is the `recentre_headset` action of
`control_interface`, and works in the ship, the SRV and on foot. It recentres Elite's view only;
Directive 47's own panel keeps its place.

#### Headset {#state}

Not a setting but a state, shown next to the switch — because *switched off* and *SteamVR is not
running* look identical from the outside unless something says which. With Show D47 without SteamVR
on, a SteamVR reason that applies is followed by "No OpenXR runtime has the D47 layer in an Elite
session either."; "Showing in the headset." is the same for both routes.

<details markdown="1">
<summary>The tool surface, for contributors</summary>

#### `get_headset_status`

Reports whether D47 is showing in the headset, and if not, why not. Reports only. Takes no
arguments.

```json
{"type":"object","properties":{},"required":[],"additionalProperties":false}
```

#### `show_in_headset`

Shows D47 in the headset, or stops showing it — the same row as the switch above, reached by
voice. It answers with the *status* rather than an acknowledgement, because switching it on is
not the same as it appearing: with no runtime installed the setting takes and nothing shows.

```json
{"type":"object","properties":{"on":{"type":"boolean","description":"True to show D47 in the headset, false to leave SteamVR alone."}},"required":["on"],"additionalProperties":false}
```

#### `show_headset_panel`

Hides the headset panel, its avatar and its video, or shows them again. Captions and the SteamVR session are
untouched, and the hidden state is not saved. Showing the panel while `vr.enabled` is off turns
that row on.

```json
{"type":"object","properties":{"on":{"type":"boolean","description":"True to show the headset panel, false to hide it."}},"required":["on"],"additionalProperties":false}
```

#### `move_headset_panel`

Moves the panel that is on screen one step at a time. A world-locked panel's position is not in
`settings.json` at all — it is an anchor pose in view state, written until now only by a completed
carry — so this is a delta applied to that anchor rather than a settings row. The two placement
fields that look like the obvious answer, `Drop` and `Pitch`, are read only by the head-locked
path, and the default lock is world: rows for them would move nothing you could see.

```json
{"type":"object","properties":{"direction":{"type":"string","description":"Which way. turn-left and turn-right swing the face of the panel towards that side; tilt-up leans it back to face the Commander.","enum":["left","right","up","down","nearer","further","turn-left","turn-right","tilt-up","tilt-down"]},"steps":{"type":"integer","description":"How many steps, 1 to 20. One step is 5 cm or 5 degrees. Defaults to one."}},"required":["direction"],"additionalProperties":false}
```

Up and down are the room's vertical, not the panel's own, and nearer and further run along the
floor rather than along the tilted face — otherwise bringing a panel closer would raise it at the
same time, which is one gesture doing two things.

#### `place_headset_panel_here`

Writes a new anchor for the panel on screen: centred on the headset's forward line, pitch included,
with its face turned back at the head and no roll. The distance is from the head to the existing
anchor's centre for a world-locked panel, and the surface's `Distance` otherwise. The head pose is
read when the command runs, after transcription.

```json
{"type":"object","properties":{},"required":[],"additionalProperties":false}
```

#### `restore_headset_panel_position`

Puts the panel on screen back where a fresh install puts it: removes its anchor from view state
and resets its `lock` and `distance` rows to their defaults, world and the surface's own. It acts
even with no headset session — a world-locked panel with no anchor rests itself on the next active
tick, the same as one that has never been placed.

```json
{"type":"object","properties":{},"required":[],"additionalProperties":false}
```

#### `zoom_headset_panel`

Steps `vr.current.scale` one rung along `ZoomLadder`, or back to its default, so it lands on
whichever panel is on screen.

```json
{"type":"object","properties":{"direction":{"type":"string","description":"in draws it one step larger, out one step smaller, reset at 100%.","enum":["in","out","reset"]}},"required":["direction"],"additionalProperties":false}
```

#### `resize_headset_panel`

Turns resize mode on or off. The mode lives in the headset host rather than in settings, so it
ends with the session. Turning it on is refused with the motion controllers off, since nothing
could then take hold of a handle.

```json
{"type":"object","properties":{"on":{"type":"boolean","description":"True to enter resize mode, false to leave it."}},"required":["on"],"additionalProperties":false}
```

An *overlay* application, never a scene one — that is what keeps D47 clear of anything resembling
game injection. Elite renders through OpenVR, which is why this is OpenVR and not OpenXR.

Three states, and the difference between the first two matters. `Unavailable` is no runtime
installed; `Connecting` is a runtime present but no session; `Active` is up. `VR_Init` returns
`Init_HmdNotFound` while `vrserver.exe` is already running: *SteamVR is running* and *a headset
is present* are different facts. `VR_Init` also **starts SteamVR** when it is not running, so it
is called only once a session already exists and a headset is present — checked with the process
list and `VR_IsHmdPresent`, neither of which starts anything. Recovery rebuilds rather than
repairs: a session that has gone away leaves every overlay handle stale, and a stale handle fails
forever with a plausible error.

Two quads: `com.dseelinger.d47.panel` and `com.dseelinger.d47.captions`. Apparent text size is
the texture's pixel count and the quad's width in metres *together*, so mini is a genuinely
smaller image as well as less content — drawing the full panel and hanging it nearer gives text a
third of the size.

Out of the box, before anything is resized:

```text
full       1024 x 640 px   at 1.10 m wide
mini         512 x 280 px   at 0.526 m wide
captions    1600 x 340 px   at 0.90 m head-locked, 0.57 m world-locked
```

The caption quad is the same texture in both positions. The world-locked strip is nearer, so it is
narrower by exactly the ratio of the two distances — which is what makes the size steps mean one
thing rather than two.

The panel is a second instantiation of the same view definition bound to the same view model,
rasterised offscreen into a plain pixel buffer and submitted with `SetOverlayRaw`. It is redrawn only when something
changed.

**What each input does.** On the panel, the trigger presses and carries, the grip goes back, and
the stick scrolls; only the trigger presses, because a grip that also pressed would click whatever
the ray was over as it went back. Off the panel, the trigger, the grip and the stick go to the actions
bound to them, and A, B, X, Y, the menu button and the stick click go to theirs everywhere. Without
D47's own input actions, the pointer is the only controller input an overlay gets: SteamVR takes the
controllers for its own laser and hands back mouse events.
`IVRSystem.GetControllerState` returns false for controllers that are connected and tracking,
silently, and an `IVRInput` action manifest was built twice in two separate projects, accepted by
SteamVR, and never went live.

**The pixels go over as raw bytes rather than as a texture.** A shared Direct3D texture was the
original route, and it left the overlays invisible in the headset while SteamVR reported them
visible — with every call returning success, the copy proven correct by test, and the rasterise
proven correct by writing a live session's first frame to `data/vr-PanelFull.png` and looking at
it. `SetOverlayRaw` hands OpenVR a buffer and lets it do the upload, which removes the graphics
device, the adapter match and the share flag along with the fault. Two things it has to get
right, both of which come out as a wrong picture rather than an error: the buffer is RGBA where
Avalonia rasterises BGRA, and its rows carry no padding, because `SetOverlayRaw` derives the
stride from the width.

Caption line breaks go after punctuation, or before a conjunction or preposition, bottom-heavy
where nothing else decides it; when those compete the syntactic break wins. Captions are never
curved: two short lines in the middle of the view have no far edges to bring closer.

</details>
