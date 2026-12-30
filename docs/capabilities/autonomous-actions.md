---
title: Acting on its own
group: Acting on the game
nav_order: 136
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
<p class="intro">One switch, one action, and nothing else happens without you.</p>
<section>
<h2><span class="num">1</span> Turn on the arrival honk, if you want it.</h2>
<p class="say">Say "turn on the arrival honk", and turn on Let D47 press keys in Elite.</p>
<p class="expect">The Honk on arriving in a system row shows on; it is off until you switch it. With Show every setting on, it is in Settings › Acting on the game › What D47 may do.</p>
<svg viewBox="0 0 880 192" role="img" aria-label="The setting that lets Directive 47 fire the discovery scanner on arrival, off out of the box">
 <rect x="20" y="24" width="840" height="66" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="46" y="63" font-size="17" fill="var(--text)">Honk on arriving in a system</text>
 <rect x="746" y="42" width="68" height="30" fill="var(--border)"/>
 <circle cx="761" cy="57" r="11" fill="var(--surface)"/>
 <text x="836" y="63" text-anchor="end" font-size="15" fill="var(--text-muted)">off</text>
 <text x="20" y="132" font-size="16" fill="var(--text-muted)">Off out of the box. This is the only thing D47 does to your ship unasked.</text>
 <text x="20" y="168" font-size="16" fill="var(--text-muted)">It needs Let D47 press keys in Elite on as well.</text>
</svg>
</section>
<section>
<h2><span class="num">2</span> Jump somewhere. It fires once, after the drop.</h2>
<p class="say">Jump to a system and wait for the drop.</p>
<p class="expect">D47 presses your discovery scanner binding once after arrival, never in supercruise.</p>
<svg viewBox="0 0 880 132" role="img" aria-label="After a jump completes, one press of the discovery scanner, and nothing further">
 <rect x="20" y="20" width="270" height="66" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="155" y="60" text-anchor="middle" font-size="16" font-weight="700" fill="var(--text)">JUMP COMPLETES</text>
 <line x1="302" y1="53" x2="326" y2="53" stroke="var(--accent-muted)" stroke-width="3" stroke-linecap="butt"/>
 <polygon points="340,53 324,45 324,61" fill="var(--accent-muted)"/>
 <rect x="354" y="20" width="506" height="66" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="607" y="60" text-anchor="middle" font-size="16" font-weight="700" fill="var(--text)">ONE PRESS OF THE DISCOVERY SCANNER</text>
 <text x="440" y="120" text-anchor="middle" font-size="15" fill="var(--text-muted)">Once per arrival. Never in supercruise, never twice.</text>
</svg>
</section>
<section>
<h2><span class="num">!</span> The one that stops people.</h2>
<p class="say">Bring Elite to the front and put the discovery scanner on a key.</p>
<p class="expect">The honk fires; with Elite behind another window nothing is pressed, and after a second try D47 says “Cannot honk since Elite is not the active window.”</p>
<svg viewBox="0 0 880 152" role="img" aria-label="Elite must be the window in front, and the discovery scanner must be bound to a key">
 <rect x="20" y="20" width="840" height="112" fill="var(--surface)" stroke="var(--danger)" stroke-width="2.5"/>
 <text x="440" y="62" text-anchor="middle" font-size="19" font-weight="800" fill="var(--danger)">Elite must be in front, with the scanner on a key.</text>
 <text x="440" y="100" text-anchor="middle" font-size="16" fill="var(--text)">D47 presses your own binding, and never presses anything into another window.</text>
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
<p class="intro">Things Directive 47 does to your ship without being asked. There is one so far, and it is off.</p>
<section>
<h2><span class="num">1</span> Nothing said it, so nothing permitted it.</h2>
<svg viewBox="0 0 880 236" role="img" aria-label="Every other action is permitted by the sentence you said, while an action firing on a journal event has none">
 <rect x="20" y="40" width="400" height="112" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="220" y="78" text-anchor="middle" font-size="16" font-weight="800" fill="var(--text-muted)">EVERYTHING ELSE</text>
 <text x="220" y="110" text-anchor="middle" font-size="15" fill="var(--text-muted)">happens because you said so</text>
 <text x="220" y="134" text-anchor="middle" font-size="15" fill="var(--text-muted)">the sentence is the permission</text>
 <rect x="460" y="40" width="400" height="112" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="660" y="78" text-anchor="middle" font-size="16" font-weight="800" fill="var(--text)">AN ACTION ON ITS OWN</text>
 <text x="660" y="110" text-anchor="middle" font-size="15" fill="var(--text)">has no sentence behind it</text>
 <text x="660" y="134" text-anchor="middle" font-size="15" fill="var(--text)">nobody asked, nobody is watching</text>
 <text x="440" y="198" text-anchor="middle" font-size="17" font-weight="700" fill="var(--text)">A different kind of thing to agree to, so it gets a different kind of agreement.</text>
 <text x="440" y="226" text-anchor="middle" font-size="15" fill="var(--text-muted)">Off by default, switched on one at a time, and never switchable by the AI.</text>
</svg>
</section>
<section>
<h2><span class="num">2</span> One switch per action, not one for the category.</h2>
<svg viewBox="0 0 880 220" role="img" aria-label="A single toggle for the whole category would enable future actions automatically, so each gets its own">
 <rect x="20" y="36" width="400" height="118" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="220" y="74" text-anchor="middle" font-size="15" font-weight="800" fill="var(--text-muted)">IF THERE WERE ONE SWITCH</text>
 <text x="220" y="106" text-anchor="middle" font-size="14" fill="var(--text-muted)">the next thing added here</text>
 <text x="220" y="130" text-anchor="middle" font-size="14" fill="var(--text-muted)">would arrive already enabled</text>
 <rect x="460" y="36" width="400" height="118" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="660" y="74" text-anchor="middle" font-size="15" font-weight="800" fill="var(--text)">SO THERE IS ONE EACH</text>
 <text x="660" y="106" text-anchor="middle" font-size="14" fill="var(--text-muted)">permission for one thing</text>
 <text x="660" y="130" text-anchor="middle" font-size="14" fill="var(--text-muted)">is not spent on another</text>
 <text x="440" y="196" text-anchor="middle" font-size="16" fill="var(--text)">There is one autonomous action so far, and it is off.</text>
</svg>
</section>
<section>
<h2><span class="num">3</span> The arrival honk, and the three things it needs.</h2>
<svg viewBox="0 0 880 244" role="img" aria-label="The discovery scanner needs analysis mode, which d47 switches to in supercruise, the scanner in your fire group, and a fire button it can press">
 <rect x="20" y="36" width="270" height="118" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="155" y="70" text-anchor="middle" font-size="16" font-weight="800" fill="var(--text)">ANALYSIS MODE</text>
 <text x="155" y="108" text-anchor="middle" font-size="14" fill="var(--text-muted)">in supercruise d47 switches</text>
 <text x="155" y="132" text-anchor="middle" font-size="14" fill="var(--text-muted)">for you, then switches back</text>
 <rect x="305" y="36" width="270" height="118" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="440" y="66" text-anchor="middle" font-size="16" font-weight="800" fill="var(--text)">SCANNER IN YOUR</text>
 <text x="440" y="88" text-anchor="middle" font-size="16" font-weight="800" fill="var(--text)">FIRE GROUP</text>
 <text x="440" y="124" text-anchor="middle" font-size="14" fill="var(--text-muted)">it cannot see your fire groups</text>
 <rect x="590" y="36" width="270" height="118" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="725" y="70" text-anchor="middle" font-size="16" font-weight="800" fill="var(--text)">A FIRE BUTTON</text>
 <text x="725" y="108" text-anchor="middle" font-size="14" fill="var(--text-muted)">a key or mouse works</text>
 <text x="725" y="132" text-anchor="middle" font-size="14" fill="var(--text-muted)">a stick does not</text>
 <rect x="20" y="178" width="840" height="52" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="440" y="210" text-anchor="middle" font-size="16" fill="var(--text)">Normal space: “I did not honk: the scanner only fires in analysis mode, and you are in combat mode.”</text>
</svg>
<p class="body">The discovery scanner is a fire-group weapon, so D47 holds your fire button for about five seconds. It arms on the jump and fires once the witchspace tunnel ends. If 30 seconds pass first, the arm expires.</p>
</section>
</div></div>
</details>

<div class="d47-eli5"><div class="d47-frame">
<div class="next">
<div class="next-title">Where to go next</div>
<div class="cards">
<a class="card" href="flight-controls.html"><span class="ct">Flight and navigation →</span><span class="cd">The keyboard switch underneath this one, and why weapons are excluded.</span></a>
<a class="card" href="callouts.html"><span class="ct">Callouts →</span><span class="cd">The other things that happen without you asking — all of them words, not keys.</span></a>
<a class="card" href="settings.html"><span class="ct">Settings →</span><span class="cd">Where the row lives, and what protected means for a row like it.</span></a>
</div>
</div>
</div></div>

## The details

Things Directive 47 does to your ship without being asked. There is one so far, and it is off.

### Why this is its own page

Everything else Directive 47 does happens because you said something. The sentence you said is
the permission — you asked for the gear, so the gear is what it presses.

An action that fires on a journal event has no sentence behind it. Nobody asked, nobody is
watching for it, and if it goes wrong at the wrong moment you find out from the game rather than
from Directive 47. That is a different kind of thing to agree to, so it gets a different kind of
agreement: **each one is off by default and switched on individually**, and none of them can be
switched on by the AI.

One switch per action, not one for the category. If there were a single "act on your own" toggle,
the next thing added here would arrive already enabled for everyone who had switched on the first one —
and that is permission for one thing being spent on another.

### The arrival honk

Fires the discovery scanner after each hyperspace jump.

Elite has no "honk" binding, because the discovery scanner is not a button — it is a fire-group
weapon. It goes off when you hold primary fire in analysis mode with the scanner in your current
fire group. So this holds **your** fire button, for the 5.3 seconds the scan takes.

Three things have to be true, and it tells you when they are not:

- **Analysis mode.** If you arrive in combat mode in supercruise, where your hardpoints are
  stowed, it switches the HUD to analysis mode, honks, and switches back to combat mode once the
  honk is over. It holds
  fire only once the game reports analysis mode; if that has not happened within two seconds, it
  says so and holds nothing. In normal space holding fire could fire a weapon, so there it does not
  switch and says this instead:

  ```text
  I did not honk: the discovery scanner only fires in analysis mode, and you are in combat mode.
  ```
- **The scanner in your current fire group.** Directive 47 cannot see your fire groups. If you
  hear "The honk missed. You can fire it yourself." after every jump, this is the likely reason.
- **A fire button it can press.** A key or a mouse button works. A stick button does not,
  and you get told which device it is on.

It arms on the jump and fires once the tunnel ends, because during the witchspace tunnel the
game has the controls and a held button goes nowhere. If thirty seconds pass without that
happening, the arm expires rather than waiting to surprise you later.

It checks that the honk worked: Elite records a discovery scan when one completes. If none arrives
within three seconds of the hold ending, and you are still flying in analysis mode, it holds fire
once more. If that also produces no scan, it says so:

```text
The honk missed. You can fire it yourself.
```

It presses nothing into another window. If Elite is not the window in front when it is about to
honk, it waits as long as a missed hold would, about eight seconds, and tries once more from the
start, switching to analysis mode if it needs to. If Elite is still not in front, it says this
once and does nothing more for that arrival:

```text
Cannot honk since Elite is not the active window.
```

That line is also said in place of "The honk missed. You can fire it yourself." when a hold produced no scan and
Elite is not in front by the end of the wait for it.

It says nothing about the honk when the system's layout is already known: when Elite reports
every body found, as it does when the automatic scan on arrival finds the only body, or when a
discovery scan found the whole system, in this session or in any earlier journal once the history
walk at startup has read it. To leave time for that report, any
line about the honk waits until nine seconds after the jump. The honk itself is still pressed.

A honk you make by hand while it is waiting counts, and nothing is repeated. Apart from that one
retry, it fires once per jump. It never fires for jumps that happened before Directive 47 started, which
would otherwise mean a honk for every system you visited that afternoon.

### Turning it on

> "turn on the arrival honk"
> "stop honking on arrival"

Or the **Honk on arriving in a system** row in Settings › Acting on the game › What D47 may do. "honk when we arrive" turns it on too. Like every switch that reaches your
keyboard, the AI cannot touch it — it can tell you whether it is on, and that is all.

<details markdown="1">
<summary>The tool surface, for contributors</summary>

#### `describe_autonomous_actions`

Reports which autonomous actions exist and which the Commander has switched on. Reports only; it
cannot change any of them. Takes no arguments.

```json
{"type":"object","properties":{},"required":[],"additionalProperties":false}
```

The capability registers this one reporting tool and nothing else. The actions themselves run
from journal events on the tick loop, and the rows that arm them are protected, so there is
deliberately no path from a tool call to an autonomous action being enabled or fired.

</details>
