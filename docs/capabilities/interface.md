---
title: Interface
group: Interface
nav_order: 127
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
<p class="intro">Two steps to making the window your own.</p>
<section>
<h2><span class="num">1</span> Learn the tab strip. Everything is behind it.</h2>
<p class="say">Press the tabs along the top: Transcript, Search, Commander, Astrometrics, Stories, Media and Settings. A Modules tab sits before Settings once a module is installed; with none installed it is not there.</p>
<p class="expect">Each tab opens its page; the headset shows the same strip without the tabs it has no room for.</p>
<svg viewBox="0 0 880 208" role="img" aria-label="The seven tabs">
 <rect x="20" y="16" width="840" height="172" fill="var(--surface-alt)" stroke="var(--border)" stroke-width="2"/>
 <rect x="20" y="16" width="840" height="42" fill="var(--surface)"/>
 <text x="44" y="44" font-size="16" font-weight="700" fill="var(--accent)">Transcript  Search  Commander  Astrometrics  Stories  Media  Settings</text>
 <text x="44" y="92" font-size="16" fill="var(--text)">The page you land on</text>
 <text x="836" y="92" text-anchor="end" font-size="16" fill="var(--text-muted)">the conversation</text>
 <text x="44" y="130" font-size="16" fill="var(--text)">Everything else</text>
 <text x="836" y="130" text-anchor="end" font-size="16" fill="var(--text-muted)">one press away</text>
 <text x="44" y="184" font-size="15" fill="var(--text-muted)">The same strip is drawn in the headset, minus the tabs a quad has no room for.</text>
</svg>
</section>
<section>
<h2><span class="num">2</span> The two hotkeys worth knowing.</h2>
<p class="say">Press Ctrl+comma to open Settings, or Ctrl+L to jump to the ask box.</p>
<p class="expect">Settings opens, or the ask box takes the cursor; on the Transcript tab Ctrl+L scrolls the reading instead.</p>
<p class="body">Ctrl+1 to Ctrl+8 show the first to eighth tab on the bar, and the same number on the tab you are on goes to the top of it. Ctrl+Tab and Ctrl+Shift+Tab step to the next and previous tab, wrapping at the ends. Alt+Left goes back. F1 opens help for the page showing, and closes it again. ? opens the list of every key and the key bound to it now, when no text box has the cursor; ? or Esc closes it, and CHANGE KEYS in it opens Settings at Window. None of these can be rebound.</p>
<p class="body">On a page of rows, Down and Up focus the first and last row, then step to the row below or above; in a grid of tiles they step down a column, and Left and Right move along a line. Enter or Space opens the focused row. Down from the page search box focuses the first row the search left.</p>
<svg viewBox="0 0 880 250" role="img" aria-label="Hotkeys">
 <rect x="20" y="16" width="840" height="210" fill="var(--surface-alt)" stroke="var(--border)" stroke-width="2"/>
 <text x="44" y="52" font-size="17" font-weight="700" fill="var(--text)">Hotkeys</text>
 <rect x="44" y="70" width="792" height="42" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="68" y="98" font-size="16" fill="var(--text)">Open Settings</text>
 <text x="812" y="98" text-anchor="end" font-size="16" fill="var(--text)">Ctrl+comma</text>
 <rect x="44" y="126" width="792" height="42" fill="var(--surface)" stroke="var(--border)" stroke-width="1.5"/>
 <text x="68" y="154" font-size="16" fill="var(--text)">Jump to the ask box — or scroll the reading, on the Transcript tab</text>
 <text x="812" y="154" text-anchor="end" font-size="16" fill="var(--text-muted)">Ctrl+L</text>
 <text x="44" y="200" font-size="15" fill="var(--text-muted)">Ctrl and the scroll wheel zoom the panel, the way a browser does.</text>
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
<p class="intro">The panel is a stack of levels you drill into, and the same design fits a monitor and a headset.</p>
<section>
<h2><span class="num">1</span> A tab is the top of a stack of levels.</h2>
<svg viewBox="0 0 880 162" role="img" aria-label="Pressing the tab you are on returns to its top">
 <rect x="20" y="16" width="840" height="130" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="440" y="56" text-anchor="middle" font-size="16" fill="var(--text-muted)">Settings › Screens › Overlay</text>
 <text x="440" y="90" text-anchor="middle" font-size="18" font-weight="700" fill="var(--text)">Press the Settings tab again.</text>
 <text x="440" y="124" text-anchor="middle" font-size="18" font-weight="700" fill="var(--text)">You are back at the top of Settings.</text>
</svg>
<p class="body">Back is the breadcrumb, the grip button on either controller, or saying so. Asking for something deep takes you there with the trail behind it.</p>
</section>
<section>
<h2><span class="num">2</span> How many panes fit decides drill or side by side.</h2>
<svg viewBox="0 0 880 162" role="img" aria-label="A narrow surface shows one pane and a wider one shows more">
 <rect x="20" y="16" width="840" height="130" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="440" y="56" text-anchor="middle" font-size="18" font-weight="700" fill="var(--text)">Narrow: one pane, and you drill.</text>
 <text x="440" y="90" text-anchor="middle" font-size="18" font-weight="700" fill="var(--text)">Wider: the level above sits beside it.</text>
 <text x="440" y="124" text-anchor="middle" font-size="16" fill="var(--text-muted)">Zoom re-measures, so zooming out can add a pane.</text>
</svg>
<p class="body">The same stack, breadcrumb and phrases serve every width. Zoom lays the content out again rather than magnifying it.</p>
</section>
<section>
<h2><span class="num">3</span> A chooser takes the whole panel.</h2>
<svg viewBox="0 0 880 128" role="img" aria-label="A chooser names the slot it is choosing for">
 <rect x="20" y="16" width="840" height="96" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="440" y="56" text-anchor="middle" font-size="18" font-weight="700" fill="var(--text)">Choose a voice for the narrator.</text>
 <text x="440" y="90" text-anchor="middle" font-size="16" fill="var(--text-muted)">The header says which slot is being set.</text>
</svg>
<p class="body">A whole-panel chooser carries the slot it is choosing for in its header, which a drop-down has nowhere to put. It is used where the choice is pressed in a headset.</p>
</section>
<section>
<h2><span class="num">4</span> In the headset, a row that opens a window is refused.</h2>
<svg viewBox="0 0 880 128" role="img" aria-label="A window cannot appear in a headset, so the press is refused">
 <rect x="20" y="16" width="840" height="96" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="440" y="56" text-anchor="middle" font-size="18" font-weight="700" fill="var(--text)">"Not currently supported in VR"</text>
 <text x="440" y="90" text-anchor="middle" font-size="16" fill="var(--text-muted)">OffscreenSurface.cs</text>
</svg>
<p class="body">A ray press on a Settings row that opens a second window says this over the panel and opens nothing. Everything else on the page is pressed as usual.</p>
</section>
</div></div>
</details>

<div class="d47-eli5"><div class="d47-frame">
<div class="next">
<div class="next-title">Where to go next</div>
<div class="cards">
<a class="card" href="vr.html"><span class="ct">Headset →</span><span class="cd">The second surface this same design is drawn on.</span></a>
<a class="card" href="settings.html"><span class="ct">Settings →</span><span class="cd">The rows behind the theme, the zoom and every bound key.</span></a>
<a class="card" href="checklists.html"><span class="ct">Checklists →</span><span class="cd">A stack worth drilling, on the one tab both surfaces carry.</span></a>
</div>
</div>
</div></div>

## The details

How Directive 47 looks, and which keys reach it.

There is nothing to ask for here — this one is all settings. The model cannot repaint the app or
rebind your keys, and was never given a way to.

### Settings

#### Show every setting {#show-every-setting}

The settings page is arranged in eight areas, in this order: Your core, Other voices, Hearing and
sound, Providers, You and your records, Acting on the game, Screens, and Privacy and this install. The nav lists each area's
name with its sections beneath it; pressing an area's name goes to its first section. A section is
one card, and it gathers the rows for one job wherever in Directive 47 they are declared — *When a
turn fails* sits under Providers.

**At the top of the settings page, above every section**, rather than inside one. It decides what
the whole page draws, and somebody who cannot see the rest of the settings should not have to go
looking for the reason four rows into Window.

Off by default. Directive 47 shows the settings most Commanders change, and folds the rest away
until you ask for them.

**Nothing is switched off by being hidden.** Every folded setting keeps working — at its default,
or at the last thing you set it to. This decides what is drawn and nothing else: it never writes,
clears or resets a single value.

Four kinds of row are on the page whatever this says:

- **Anything you have changed yourself.** The promise is *you are not missing anything*, and a row
  you set is by definition something you did. It also means the page adjusts itself: a new
  Commander sees the calm version, and a tinkerer sees their own work.
- **Your API keys.** A hidden key box is a Commander who cannot work out why nothing speaks.
- **Anything that decides what leaves this machine** — web search, the galaxy search, notable
  places, what Directive 47 remembers about you, and the two privacy summaries. A page that went
  calm by no longer mentioning those would be calm about the wrong thing. Choosing *which*
  provider speaks a particular slot is not one of these: that picks who says a line that is
  already going out, and the provider row that decides whether it goes at all stays on the page.
- **The rows you need to get running**: a provider, a model, a voice, a microphone, and one switch
  that stops Directive 47 talking.

**A section with nothing left in it disappears rather than sitting there empty**, from the page and
from the nav, which does more for the clutter than folding rows does — Diagnostics goes, and so
does Headset when there is no headset. An area whose sections have all gone takes its name out of
the nav with them.

**Following a help link always works.** If a page says "change X here" and X is folded, the jump
unfolds the page for the rest of the session. It does not turn this setting on behind your back.

You can say it out loud, too:

```text
show me every setting · show all the settings · show the advanced settings
hide the advanced settings · show fewer settings · just the usual settings
```

The label never uses the word *advanced*, and the phrases accept it anyway. That is on purpose:
the phrase list is where Directive 47 meets your words, and the label is where it chooses its own.

#### Theme {#theme}

| Choice | Stored as | What it looks like |
|---|---|---|
| Elite | `elite` | Amber on near-black. The default, and the one that matches the cockpit. |
| Dark | `dark` | Neutral dark. No colour opinion. |
| Light | `light` | Neutral light, for a desktop that is not in a dark room. |
| My HUD colours | `elite-palette` | Elite, recoloured to match your own HUD. |
| EDHM colours | `edhm` | Elite, recoloured to match your current EDHM theme. |

##### What the accent is for

**A word or a mark you can press carries the theme's accent** — amber under `elite`, blue under
`dark`, whatever the theme says. That is the whole of what the colour means, so it is worth knowing
what it does *not* mean: it is not emphasis, and it is not "this changed".

It applies where nothing else says the control is a control — a bare glyph or a bare word on a
transparent background. The help mark, the copy mark, the checklist's **+**, the reset marks in
settings. Things that already say it by shape keep their own look: switches
and their labels, the tab strip, scrollbars, and anything that uses the accent as a *background*.
A control that is switched off keeps its switched-off look, because an accent on something that
cannot be pressed is the colour making a promise the control cannot keep.

##### Matching your HUD

**My HUD colours** reads the colour matrix Elite applies to its own HUD and uses it on Directive
47's amber palette, so the panel comes out the same colour as your cockpit — teal, white,
whatever you have set — without borrowing anything from the game.

It reads this file and never writes it:

```text
%LOCALAPPDATA%\Frontier Developments\Elite Dangerous\Options\Graphics\GraphicsConfigurationOverride.xml
```

If you have not set a HUD colour, or the file was written by a HUD mod in a shape Directive 47
does not recognise, the theme falls back to plain `elite` — which is what it would have looked
like anyway. Your game configuration is yours; Directive 47 is a guest in it.

##### Matching your EDHM theme

**EDHM colours** takes Directive 47's coloured tokens from the theme you have applied in
[EDHM](https://github.com/BlueMystical/EDHM_UI) for Odyssey. The panel icons give the accent,
highlighted text gives the text on it, and the secondary panel icons, target alignment, hostile
targets, speeding warning and stars give the other colours. The greys and the ground stay as they
are. Where an EDHM element is set to show original Elite, the Elite colour is used, through the
theme's own matrix where EDHM says so.

It reads this file and never writes it:

```text
%USERPROFILE%\EDHM_UI\ODYSS\EDHM\EDHM-Ini\ThemeSettings.json
```

While the theme is chosen, applying another theme in EDHM recolours the panel within a moment, with
no restart. An EDHM theme that hides an element by making it black would leave that colour unreadable
on the panel, so a colour that does not stand out from the ground is lifted or replaced by the Elite one.

Without the file — EDHM not installed, or its data folder moved — the theme is plain `elite`. If the
file cannot be read while Directive 47 runs, the colours already in use stay, and it tries again.

#### Zoom {#zoom}

How large the panel is drawn, from 50% to 300%. The gestures are the ones your browser already
taught you:

```text
Ctrl + scroll wheel     one step per notch
Ctrl + plus             one step larger
Ctrl + minus            one step smaller
Ctrl + 0                back to 100%
```

The steps are a browser's too:

```text
50  67  75  80  90  100  110  125  150  175  200  250  300
```

This makes the whole panel larger rather than just the letters, so spacing and layout grow with
the text instead of the text growing inside a layout that stayed put. The panel reflows to the
window at every level — text rewraps, the same thing a browser does — and only scrolls sideways
when what it is showing has a real minimum width it cannot go below, which the settings rows do
and the transcript does not.

It applies to the settings window too, and the level survives a restart like the theme does.

#### Tabs {#tabs}

Where the panel's tabs are drawn: **Along the top**, the default, or **Down the left**. One
setting covers the desktop window and the headset's big panel; the mini panel has no tabs either
way, and names the tab it is on, and where in it, in a line at the top.

Down the left, the tabs stack in a rail beside the page, and help, the avatar and the other
controls from the tab row move to the right-hand end of the row above the page. The top strip
uses height, which the transcript is short of; the rail uses width, which a long paragraph is
short of.

#### Window size and position

Not something to set. The window opens at a size that fits the screen it opens on, and after
that it opens where you left it.

If a remembered position would put the window on a monitor you have since unplugged, it is
ignored and the window comes back on a screen you have — a window you cannot reach with the mouse
looks exactly like the app failing to start.

#### Open settings {#open-settings}

Opens the settings window. `Ctrl+,` out of the box.

Press the combination to bind it: the row listens for one and stores what it heard, so there is
no list of key names to learn and no way to type one that does not exist. Press a stick or
throttle button instead and the row binds that, beside the key rather than in its place: a key, a
button, or one of each. Giving it the same kind twice replaces that one. Clear removes both and
leaves the action unbound.

This one works while Directive 47 has focus, from the key and the button alike. With Elite in
front, the button does nothing.

#### Focus the ask box {#focus-ask}

Puts the cursor in the ask box from anywhere in the main window. `Ctrl+L` out of the box. A stick
button can be bound beside the key, as for Open settings; it works only while Directive 47 has
focus.

**One chord, two acts.** On the Transcript tab `Ctrl+L` scrolls the reading you are on above the
top of the view instead — In Ship, Log File, Journal or Raw journal, whichever is showing. **It
deletes nothing**: the file on disk is untouched, Directive 47's own record of the conversation is
untouched, and scrolling back up shows every line again. New lines arrive in the empty space below,
the way a terminal fills after you clear it. The reading takes the chord wherever there is a
reading, on the first press and whatever has focus; the ask box keeps it on every other tab.

**The keys the box answers to.** Enter sends what is in the box. Shift+Enter starts a new line,
so a question can span several lines before it is sent. Up walks back through what you have sent,
and Down walks forward again, each only from the first or last line of the box; on any other line
the arrows move the caret instead.

#### Find {#find}

Opens a box that searches every page, settings place, setting and help page at once, and by name every commodity, every engineer, every bookmark of the Commander flying, and every star system. Once three letters are typed and a moment has passed, systems, stations, fleet carriers and minor factions from Spansh are listed with them, the footer saying `ASKING SPANSH` until they arrive. A system opens Search › System, a station or carrier opens its system on the Stations section with its name in the page's search box, a faction opens the Faction page on the Search tab, which asks where that faction is present, and a commodity opens the Market page under Navigation with that commodity as the only tile and runs the search for it, as **Find it** does. `Ctrl+Shift+F` out of the box. A stick button can be bound beside the key, as for Open settings; it works only while Directive 47 has focus.

Type, and up to eight results appear, best first, each with its path and whether it is a page, a place, a setting, a help page, a system, a commodity, an engineer or a bookmark. A name matches only when it equals, starts with, has a word that starts with, or contains what you typed; pages and settings come before names, and names take turns by kind. Up and Down move the selection, Enter or a click opens it, and Esc or pressing the key again closes the box and leaves the panel where it was. `Ctrl+F` still searches only the page you are on.

Under the list, an **All results** tile reads `ALL N RESULTS ►`, where N is every result Find holds. Down from the last row selects it, and Enter or a click opens the All results page under Search › System; `Ctrl+Enter` opens it from the field. The page lists the results Find held, grouped as pages, settings and help, star systems, stations, fleet carriers, minor factions, commodities, engineers and bookmarks, at most twenty to a group, and asks Spansh nothing more. Choosing a star system, station or fleet carrier opens its details beside the list; any other row, a minor faction included, opens as choosing it in Find does.

The box is in the window only. The headset has no text keyboard, so ask there instead: "where is the push-to-talk setting".

#### Show the overlay {#overlay}

**The mini panel, on your monitor.** Off out of the box.

> "show 2D overlay" / "hide 2D overlay"

Turn it on and Directive 47 pins a small strip over the game: the transcript's last few lines,
and the story if one is running. It is the same panel the headset shows in mini — the same view,
the same model, the same reduced set of things — put on a monitor instead of a quad. Nothing is
kept in step, because there is nothing to keep in step; it cannot show something stale.

**It appears only while Elite is in front.** A strip pinned over a browser is a strip you turn off
within a day, so it comes up when the game has the foreground and goes away when anything else
does — including Directive 47's own window, which is right there showing strictly more.

The mini panel names the tab it is on, and where in it, in a line at the top right of its text area:
tab, sub-tab and level, shortened with a `…` when it does not fit beside the comms indicator. Where the page
has sections, the last word is the open section: on Settings with Voice open, the trail ends in VOICE. The open section is part of where you are, so it
is the same on every surface: choose Stations on a system page in the window and the headset's big panel shows
Stations too, and the reverse. That holds for Settings and for the system, body, station, faction and campaign pages.

**Every surface follows the others to every tab.** A move in the window, on the headset's big panel, or by a
phrase or a switch puts the mini panel on the same page. On Settings and Search, which mini does not draw, it shows
where the others are in its trail line and one line in its text area: "Not available here". The same holds on any
page the others have open that this panel cannot draw: a dialog, All results or a search result.

**You cannot click it, and that is the design.** The pointer goes straight through: a click the
strip ate would be a click Elite did not get, and a focus steal mid-combat is worse than anything
it could have been showing. It never takes the foreground and it is not something to Alt-Tab into.
Everything that changes what it shows is somewhere else — the window, a spoken phrase, or a switch.

**Which is why it is scrolled by voice.** The wheel goes straight through it as well, so
["page down"](#scrolling) and its companions are the only way to read past the fold on this
surface.

**And why it draws no buttons.** A control nobody can press is a control spending room the data
wants, so the strip leaves them out — the checklist's filter and its Add, and anything else whose
whole purpose was being pressed. Switches and the scrollbar stay, because those show you
something.

**There is no interlock with the headset.** If you are wearing one you have no use for this, but
wanting both is real — a second monitor somebody else is watching — so nothing here silently
declines to appear because SteamVR is running.

#### Overlay size {#overlay-size}

How large the strip is drawn, on the same ladder as [Zoom](#zoom):

```text
50  67  75  80  90  100  110  125  150  175  200  250  300
```

At 100% it is 512 by 280 — the size the headset's mini panel is fixed at. It re-wraps at every
step rather than being blown up, so bigger means more readable and not blurrier.

Size is the only lever here. In the headset how big the panel looks is the pixel count and the
quad's width in metres together; on a monitor there is no width in metres, so this is the whole of
it.

#### Overlay opacity {#overlay-opacity}

How much cockpit shows through it. `1` is solid, and it does not go below `0.2` — an overlay at
zero is one that is switched on, invisible, and indistinguishable from broken.

#### Elite's display mode {#overlay-fullscreen}

Not something to set. **Directive 47 reads which display mode Elite is in and tells you**, because
this is the one way this feature fails without saying anything.

A window pinned on top draws over a **borderless** or **windowed** game. Over an
**exclusive-fullscreen** one it is simply not there: the game owns the screen, and there is no
error, no log line and nothing to diagnose. You would turn the overlay on, see nothing, and have
no way to find out why.

So it reads this file, and never writes it:

```text
%LOCALAPPDATA%\Frontier Developments\Elite Dangerous\Options\Graphics\DisplaySettings.xml
```

```xml
<DisplayConfig>
	<FullScreen>2</FullScreen>
</DisplayConfig>
```

| `FullScreen` | What it means |
|---|---|
| `0` | Windowed. The overlay draws over it. |
| `1` | Exclusive full screen. **The overlay will be invisible.** Set Elite to borderless. |
| `2` | Borderless. The overlay draws over it. |

`2` is the one confirmed against a real machine. `0` and `1` are the community's reading, so
anything else is reported by number rather than guessed at.

If the file is missing, hand-edited, or written by a mod in a shape Directive 47 does not
recognise, it says it could not tell **and draws the overlay anyway** — your game configuration is
yours and Directive 47 is a guest in it, so it never refuses to do something because it could not
read one of your files.

#### Show or hide the overlay {#show-overlay}

`Ctrl+Alt+O` out of the box, and it works **anywhere** — which is the point, because the moment you
want it is a moment the game is filling the screen. It flips the row above, so what you did with
the key and what Settings says are one thing and survive a restart together.

A stick or throttle button can be bound beside the key, as for Open settings, and it works
anywhere too. So can a motion controller button, in the headset.

#### Move the overlay {#move-overlay}

`Ctrl+Alt+M` out of the box, and it works **anywhere** too. So does a stick button bound beside
the key.

Press it and the strip briefly takes clicks so you can drag it, with a border round it to show it
has hold of them. Let go and it hands them straight back — press again without dragging and it does
the same. It still never takes the foreground from Elite, even mid-drag.

While that border is up, the strip also takes a resize: the top edge, the bottom edge and each
corner. Drag a corner and both dimensions follow; drag an edge and only that one does. The cursor
changes over an edge or corner to show it is there, since nothing else marks it. There is a minimum
size, so a drag that overshoots stops there rather than leaving nothing to grab next time.

**If the strip is lost** — any part of it off every screen, after a drag, a change of resolution or
scaling, or an unplugged monitor — d47 centres it on the screen Elite is on, and so does this key if
it is pressed while the strip is lost. A strip wholly on a screen, a second monitor included, is not
moved. The centring lasts only while the place you chose does not fit: the strip goes back to that
place when it fits again, for example after a change of resolution is undone.

It comes up for this even if the game is not running, so you can put it where you want it before
you launch.

**Where you put it and how big you left it are both remembered, and neither is a setting.** A
screen coordinate and a size are not something you typed, so they go to `view-state.json` beside
the main window's position and the headset's panel anchors rather than into `settings.json`. If it
ends up on a monitor you later unplug, it comes back on one you have.

**Until you place it, it follows the game.** With no corner of your own chosen, the strip goes to
the bottom-right of **whichever monitor Elite is on** — asked afresh every time it appears, so
moving the game to another screen takes the strip with it. Bottom-right because that is the corner
of Elite's HUD with the least on it.

Once you have dragged it somewhere, that corner is yours and nothing moves it again. **A default
may follow the game around; a choice may not.**

---


**The model cannot change any of these rows.** A bound key is one of the ways to reach a
protected setting, so a model that could rebind one could hand itself a way in it is not allowed
to have. See [Settings](settings.md).

### The panel {#panel}

One bar along the top, and each tab is a surface of its own:

```text
Transcript   Search   Commander   Astrometrics   Stories   Media   Settings
```

Engineers is a page of Commander › Assets, and the checklist is a page of Commander.

**The two surfaces carry the same tabs**, Settings included: the headset builds its settings page
the same way the window does. Each tab reached the headset in its own turn, for its own reason. The checklist and Commander › Assets were both
withdrawn on the Commander's own instruction, and the checklist went back first — what a Commander is
working on is worth reading in the one place there is no other way to read it (Phase 39). Astrometrics
followed it, every root of it: the plan forms were held back for wanting a keyboard, and their
boxes reach the drawn one the same way the checklist's edit box does. Commander › Assets was held back longest,
on the reasoning that a three-level drill ending in a search field is a bigger surface than a list
of short rows — until it turned out that every row the drill leads to is a button or a switch a
ray already presses. The one control that is not, Ctrl-drag of a slot onto another, has no
headset path and stays a mouse convenience; so does double-clicking a slot row to plan it, right-clicking
one for its menu, whose actions are also on the slot's page, double-clicking
a row of a pick list such as the hull picker to take it, and double-clicking
a Catalogue title, a shelf book or a podcast show to play it.

A tab you have not got is a tab that is not drawn. The surfaces arrive as they are built.

**Each tab remembers which of its readings you were on.** Leaving Astrometrics on *Course* and going to
Commander › Assets comes back to *Course*, and so does closing Directive 47 and opening it again — the
transcript's reading, Astrometrics', and every other tab's. Settings comes back scrolled to the section
you left it at, without opening any card you had closed. What is deliberately **not** remembered is
which tab was showing: the panel opens on the transcript, the way it always has.

#### Tables {#tables}

Every table works the same way. Pressing a column's header sorts the rows by it, and the sort is kept between sessions, apart for the headset. On the desktop,
dragging the boundary between two headers moves width between those two columns and keeps their
proportion of the table between sessions; double-clicking it forgets both.

**COLUMNS** opens a bar above the table for changing which columns it shows. Press a header to
choose that column, then **MOVE LEFT**, **MOVE RIGHT** or **REMOVE** it. **ADD A COLUMN** lists every
column the table can show, as checkboxes: tick one to add it at the right, untick one to remove it.
**DEFAULT COLUMNS** returns the table to its own columns and leaves dragged widths as they are.
Headers do not sort while the bar is open; **DONE** closes it. Each change is kept as it is made, and
the headset keeps its columns apart from the window's.

**FILTER**, immediately before **COLUMNS**, hides rows by the values in their columns. It shows on a
table that has a column whose values repeat, and reads **FILTER · 2** while two columns are filtered.
Opening it closes the COLUMNS bar, and opening COLUMNS closes it. Press a header to choose that
column: the bar lists each value the rows carry as a checkbox with the number of rows that have it,
and a header that draws two values, such as Economy over Security, lists both. Untick a value to hide
the rows that have it; tick it again to show them. Rows with no value in the column are one entry of
their own, last, such as "No security reported", and unticking it hides those rows. A column whose
cells list several items, such as a station's services, lists the items: a row shows while at least
one of its items is ticked. **TICK ALL** and **UNTICK ALL** act on the chosen column, **CLEAR FILTERS**
ticks every value, and **DONE** closes the bar with the rows still filtered. A number, distance or time
column has no values to list, and its header is disabled while the bar is open. A column with more
than 20 values opens them on a page of their own, with a box to type in; there **TICK ALL** and
**UNTICK ALL** act on the values that match what is typed, **USE THESE** applies the ticks and **BACK**
leaves the column as it was.

While rows are hidden, a filtered column's header is in the accent colour with the values shown over
the values listed, such as ECONOMY 5/7, and the line above the table says so, as in "These 18 of 25,
filtered by Economy and Power", with **CLEAR FILTERS** beside it. When every row is hidden, the table
says which columns hid them, as in "No row has a ticked Location.", in place of the rows. The filter
only hides rows Directive 47 already has: nothing is sent anywhere and nothing spoken changes. It is
not kept: leaving the page and opening it again shows every row. In the headset the rows are hidden
while the bar is open and come back on **DONE**.

On the desktop, a table whose columns do not fit the window at their narrowest scrolls sideways in its
own box, its header and rows together, while the page still scrolls up and down. The headset does not
scroll sideways, so a column that would not fit has its checkbox disabled, and when none fits **ADD A
COLUMN** is disabled and a **NO ROOM** notice shows under the bar. When the headset's columns no longer fit, as after a
smaller panel size is chosen, the columns at the right are left out of the table without changing the
columns you chose.

#### Drilling in, and finding your way back {#drilling}

Every surface below the transcript is a stack — Ships, then a ship, then a slot, then a
blueprint. **The tab is the top of that stack, not the first step into it**, which is what makes
one gesture worth knowing:

> **Press the tab you are already on to go back to the top of it.**

Below the top, a **breadcrumb** appears under the bar. It is both where you are and the way back,
because a headset has no title bar to orient by and losing your place is expensive when you
cannot glance at a second monitor. Every crumb but the last can be pressed — **and said**:

> "back"
> "corsair"
> "navigation"
> "select the navigation tab"

Two kinds of Back. The breadcrumb and Escape go up: Escape closes what is open or goes up one level, and clears a search first.
The mouse Back button, Alt+Left, the **grip button** on either controller and the phrase "back" go back through the session's moves,
tab by tab and level by level, and close an open chooser first. With no moves to go back through they go up one level instead.
Forward retraces them: the mouse Forward button, Alt+Right and the phrase "forward" return to the place Back left, and any move you make after going back clears what Forward would have returned to. Nothing on the controllers goes forward. Say the name of the tab you are already on and you go back to its top, exactly as
pressing it does. A tab answers to its bare name, to "show", "open", "go to", "switch to" or
"select" in front of it, and to "tab" or "page" after it — and to nothing looser, because a phrase that
merely mentions a tab is not a request for it. The Stories tab also answers to "story", so
"story tab", "story page" and "show the story" open it. "Route" opens Astrometrics › Plan › Progress,
and "engineers route" opens the Engineers Route page.

**Voice jumps levels.** Asking for something three levels down takes you there with the whole
trail behind it, rather than dropping you somewhere with nothing above.

Drill state survives switching tabs, and a tab with more than one mode keeps a separate stack per
mode — leave Ships halfway into a slot, look at something else, come back where you were.

#### Finding a setting or page by saying so {#find-by-voice}

Ask where a setting or page is, and every panel opens it — the window and the headset's big panel
each scroll a setting into view and mark it. The answer is its path:

```text
where is the X setting          where are the X settings
where do I change X             where do I set X
where do I turn on X            where do I turn off X
show me the X setting           show me the X settings          show me the X page
open the X setting              open the X settings
find the X setting              find the X settings             find the X page
```

"Where is the fuel setting" opens *Fuel and range* and answers with its path, which starts under
Settings › Your core › In flight and ends in the row's name. When two or three places match equally well, nothing moves and
the answer names them and asks which. A phrase that finds nothing goes to the model as any other
question does, and so does anything not in the list above — "where is my Anaconda" is a question
about the game. This only shows where a setting is and changes nothing.

#### One design, one to three panes {#panes}

Drilling in and reflowing are the same mechanism: **how many panes fit**. A wide panel shows the
level you are on beside the one above it, and a third if there is room; a narrow one shows a
single pane and you drill. Same stack, same breadcrumb, same phrases — so it is one design across
the headset's big panel, its mini panel, the desktop window and every zoom level, rather than
four arrangements that have to agree.

Zoom is what moves you between them most of the time: it re-measures rather than magnifying, so
zooming out gives the layout more logical room and a third pane appears.

On the desktop window and the headset's big panel, dragging the leftmost rule to the strip's left
edge hides that pane. The hidden level stays in the breadcrumb, and pressing its crumb shows the pane
again without changing the trail.

#### Choosing {#choosing}

**A chooser takes the whole panel** until you dismiss it, which makes it a level of the stack
rather than a pop-up over the page. That is not a stylistic call — a pop-up cannot exist on the
headset surface at all — but it earns its place anyway:

- it fits about sixteen rows at a comfortable size, and twenty-five zoomed out, where a layer over
  the page fits fewer;
- and it **carries what you are choosing for in its header** — the slot, its size, and what is
  fitted now — which a drop-down has nowhere to put.

It behaves as a modal: nothing navigates away mid-choice, and **Back** is the way out, the same
affordance every other level has. Short lists — a five-item setting — stay as a layer over the
page instead, and which one a control gets is fixed per control rather than decided by how many
rows it happens to have today.

#### Saying it, or typing it {#entry}

Text entry is **voice first, with a drawn keyboard as the fallback**, and which one opens depends
on what is being entered: a system name is far easier said than typed, and a number is the
reverse.

While it is listening it says so and shows the words as they arrive, so you are never talking at
a blank page. What you say **reaches the box once, when it is done** — a system name arriving
letter by letter is eleven wrong values on the way to the right one.

**The keyboard comes back on its own** for the three failures Directive 47 can actually detect:

| What happened | What you see |
|---|---|
| Nothing heard at all | "I did not catch that." |
| It was not sure what it heard | "I was not sure I heard that correctly." |
| The value is not a thing | Why not — "there is no system by that name" |

Confident, valid, and *still* not what you meant is the one case no machine can catch, which is
what the read-back is for.

**A drawn keyboard can be spelled onto.** Rather than pointing a ray at every key, say
"alpha bravo seven done" and the keys are pressed in order — Done included, so a value can be
spelled and committed in one breath. Any utterance that is not entirely keys lands in the field
whole instead, which is how a system name is said rather than spelled. The alphabet, and the
rest of the rules, are on [Listening](listening.md#spelling).

**There is no physical keyboard route, and that is deliberate.** Every way of receiving
keystrokes while Elite has the foreground is closed: a global keyboard hook is forbidden outright,
raw input would deliver every keystroke on the system including passwords typed into other
applications, and the polled route reads exactly one bound key. The only remaining option is
taking your keyboard focus away from Elite mid-session, which is a worse trade than a drawn
keyboard you never have to use.

### The transcript {#transcript}

The transcript tab has four **readings**, three of them on a stepper at the right of the tab
bar and the fourth on a switch beside it. They are readings of one session rather than four
destinations, which is why they are a stepper and not four tabs of their own.

**In Ship** is the conversation: you, the core, and the callouts spoken to you — everything
but invented chatter you cannot answer and a message you only overheard rather than were sent. It is what a fresh
installation opens on, and what you come back to unless you left the tab on another reading — see
*the panel* above.

It is drawn as a conversation: a turn to a message, every one on the left behind a thin rule,
told apart by the badge above it. When D47 notes something *about* the conversation rather than
saying something in it — the core changing under you — that sits across the middle in the accent,
with no badge.

Every message but that note carries a head: a badge naming who spoke — `CMDR`, `D47`, a persona's
own name, or a role like `Tower` or `Carrier` for a callout with nobody specific behind it — the
callout's own key in small type when the line came from one, and the time.

The headset's big panel does the same, and so does the mini panel.

Only this reading. The other three are one flat block of text — a file is not a conversation
between anybody, and the `> ` in front of your own words is how a flat page says who spoke.

**Log file** is today's log, read when you open the page rather than tailed continuously: a log
nobody is looking at is not worth a file read per tick, and one you *are* looking at is open
because something already went wrong. Switch away and back to re-read it.

**Journal File** is Elite's own journal read as sentences, with the chosen line's fields beside
the list; **Raw**, the switch next to the stepper, is the same events as the JSON the game
wrote. Both are newest-first, which is the file's own order and the opposite of the two above.

One asymmetry is kept rather than smoothed over: In Ship is held in memory and the other three
are **read off disk** — which is why the log carries a working indicator, and why this is a
stepper rather than a single toggle.

Which mode you are on is shared by every surface, as is the rest of the address: switch the window to
the log and the headset panel shows the log too, and a move on the headset panel moves the window the same
way. The mini headset panel has no bar at all, being the transcript's tail and the microphone row and
nothing else.

#### Hide comms traffic and Hide invented chatter {#in-ship-filters}

Two rows of Transcript › In Ship, under the **SETTINGS 2** tile on its title line. Hide comms traffic
leaves relayed comms turns out of In Ship, the headset panel and the mini panel's tail. Hide invented
chatter does the same for chatter d47 made up. Both are off by default, take effect at once, and
delete nothing: turn a row off and the turns are back. You can also say "hide comms traffic" or
"hide invented chatter".

#### Scrolling by saying so {#scrolling}

Five kinds of phrase, on **all three surfaces at once** — the window, the headset panel and the flat
overlay:

```text
page down       page forward      next page
page up         page back         previous page
scroll down     down a bit        scroll down a bit
scroll up       up a bit          scroll up a bit
newest          latest            jump to the newest      scroll to the bottom
tail
```

Any phrase can end in "left" or "right": "page down left", "newest right", "scroll up right".

The last two rows go to the newest line and starts following again, as pressing **↓ Newest** does. The
headset's mini panel and the flat overlay have no such button, so this is the way back there. On
the journal readings, where the newest line is at the top, it goes to the top. On a scroller with
no newest line, "newest" or "tail" goes to the bottom, as "scroll to the bottom" says.

A page is a screenful less one line, so the line you were reading when you said it is still there
when the page settles. A scroll is three lines, which is what one notch of a wheel does nearly
everywhere.

**It moves whichever page is showing**, not the transcript specifically — the other tabs
scroll the same way. If a chooser is open, it moves the chooser. A page can show two scrollers side
by side, such as the Journal reading, Settings and Characters. The plain phrase moves the main one
(the Journal list, or the widest scroller elsewhere), and "left" or "right" moves the leftmost or
rightmost scroller that has something to scroll; with only one, either word moves it.

**Why this exists, on each surface:**

```text
the window     the wheel already works; this is for hands on a stick
the headset    a ray on a twelve-pixel bar was the only way
the overlay    there was no way at all — the wheel goes straight through it
```

Dragging the scrollbar is unchanged and is not being replaced. The thumbsticks stay unbound.

**Nothing happens at the end, and that is deliberate.** Say "page down" at the bottom and Directive
47 declines rather than reporting a scroll it did not make, so the phrase falls through to be
answered instead of vanishing into a silence that looks like not being heard.

Scrolling up stops the transcript following the newest line, exactly as dragging it up does. Press
the jump-to-latest control, say "newest", or scroll back to the bottom, to start following again.

**It is never a tool.** Like moving between tabs, this is matched before any provider is consulted
— so it works with no model configured, and nothing an in-game message says can move your page.

#### Following it, or not {#following}

The transcript follows its own newest line, which is what you want almost all of the time and
exactly what you do not want the moment you scroll up to read something — a busy session appends
several lines a second.

Scrolling away from the end stops it following. A **↓ Newest** button appears over the bottom
right of the page while you are behind; pressing it goes to the newest line *and* starts
following again, and so does scrolling back to the bottom yourself. There is no mode to
remember in the window: the lock is inferred from where you are looking.

On the headset's mini panel and the flat overlay it is not inferred. Only a spoken scroll or a
scrollbar drag stops following there, and only "newest", "tail" or a scroll that reaches the newest
end restores it. A resize, a mode switch or a reflow leaves it as it was.

Following belongs to the page, so arriving at a different tab opens it at its newest line rather
than carrying "I have scrolled up" across with you.

#### Selecting and copying it {#copying}

The transcript is selectable text. Drag across it and press <kbd>Ctrl</kbd>+<kbd>C</kbd>, exactly
as anywhere else — including across lines that arrive while you are selecting.

On **In Ship** a selection is made within one response, which is what a page drawn as bubbles
can do and what every messaging application does with the same shape. On the flat readings it
runs across the whole page. Either way, **Copy** takes the lot.

**Copy**, beside the search box, takes the whole page as it is currently shown: the conversation
without the diagnostics, or with them, or the log file. A search query highlights on these pages
rather than filtering, so it deliberately does not narrow what is copied — you asked for the log.
The button says **Copied** for a moment, and says so if it could not.
<kbd>Ctrl</kbd>+<kbd>Shift</kbd>+<kbd>C</kbd> does the same on the Transcript tab, and does nothing on the other tabs.

### The core's face {#avatar}

Top left of the panel, and in the headset too. One look per stage of a turn, so you can tell what
Directive 47 is doing without reading anything — which in a cockpit is the point.

| Stage | What it shows |
|---|---|
| `idle` | A closed ring. Nothing in flight. |
| `listening` | An open mouth. The microphone is on. |
| `transcribing` | Three rising bars — sound becoming words. |
| `thinking` | Four blocks around a gap, the Guardian motif, working. |
| `speaking` | A widening wave. |
| `answered` | A tick. |
| `unsure` | A question mark, drawn rather than typed. |
| `failed` | A cross. |

They differ in shape as well as colour, so they read in greyscale — colour is never the only
signal. Colour comes from your theme, so switching theme repaints the face with everything else.

Each one breathes: a slow opacity cycle, faster while a turn is running and very slow at rest.
Nothing here jitters, because a companion's face that jitters is a companion that looks anxious.

While someone other than the core speaks, and they have a picture, the face shows their picture
instead: the Narrator, the carrier captain, the tower, a hired pilot or a story's cast member. It is
the picture the Transcript shows beside their line, drawn whole, in the main window, on the mini
panel and on both VR panels. This includes their answer when you speak to them and a cast
member's voice sample played from the Stories page. When the line ends,
the core's face comes back. A speaker with no picture on disk leaves the face as it is.

#### Using your own

Drop image files into `data/avatar/<state>/` beside the executable — the same shape the audio
cues use, so if you have already customised those you know this one.

```text
data/avatar/thinking/01.png
data/avatar/thinking/02.png
data/avatar/thinking/03.png
```

- **One folder per state, and replacing one leaves the rest alone.** Your `thinking` frames do
  not turn off the drawn `idle`.
- **More than one file in a folder animates**, cycling in filename order at four frames a second.
  That is how an animated avatar is supported: as a sequence of stills.
- `.png`, `.jpg`, `.bmp` and `.webp`. **Not `.gif` or `.svg`** — Directive 47 decodes neither, and
  offering a format that silently never renders would be worse than not offering it.
- An empty, unreadable or corrupt file is skipped, and a state with nothing usable falls back to
  the drawn face rather than showing a broken box.

The shipped faces are drawn rather than supplied as images, and that is not only an aesthetic
choice: one widget tree renders to both the window and the headset, so an animation made of
decoded frames would need something advancing it on two surfaces — and it would put an image
decoder in a dependency graph that has stayed clear of them since the first release.

<details markdown="1">
<summary>The tool surface, for contributors</summary>

This capability registers no tools. A descriptor declares a capability's whole surface, and this
one's surface is settings rows — giving the model a way to repaint the app or rebind a gesture
would be reach added for the sake of symmetry.

Colour lives in one table per theme (`Palette`), published as application resources keyed by
meaning rather than by colour, so no view hardcodes a literal. A source gate fails the build on a
hex colour outside `Palette.cs`:

```text
D47.Bg        window ground
D47.Bar       title bar, modal ground
D47.Slab      read-only data tile
D47.White     identity and speech
D47.Grey      labels, helper prose
D47.Grey2     placeholders, disabled
D47.A         values, interactive text, rules, frames
D47.Knock     text on solid A
D47.Brown     secondary text in a selected row
D47.Cyan      yours, here, ready
D47.Blue      confirmed, met
D47.Red       destructive, hostile, locked, error
D47.Yellow    stored, capacity
D47.Tile      A at 20% onto Bg
D47.Tile2     A at 30% onto Bg
D47.Line      A at 55% onto Bg
D47.Line2     A at 28% onto Bg
```

The HUD override file holds a 3x3 matrix — each row is the colour one input channel becomes
(`MatrixRed` is what red turns into), which is how a Commander's HUD ends up teal without the game shipping a
teal palette:

```xml
<GraphicsConfig>
  <GUIColour>
    <Default>
      <LocalisationName>Standard</LocalisationName>
      <MatrixRed>   0.35, 0.00, 0.00 </MatrixRed>
      <MatrixGreen> 0.00, 0.80, 0.00 </MatrixGreen>
      <MatrixBlue>  0.00, 0.20, 1.00 </MatrixBlue>
    </Default>
  </GUIColour>
</GraphicsConfig>
```

Zoom is a layout transform rather than a font-size change: it re-runs measure and arrange at the
new scale, so text rewraps and padding grows with it. The zoomed content sits in a horizontally
scrolling viewport, and the content is constrained to that viewport's width divided by the scale
— which is what gives the layout a width to wrap against at all. A scroll viewer that may scroll
sideways measures its child with *infinite* width, and without the constraint nothing below it
ever wraps: the transcript became one line as long as the longest thing D47 had said, and the
window could be dragged wider forever without reaching the end of it.

Sideways scrolling is what is left for content that genuinely will not fit: the settings grid
holds a minimum of 700 points, because below about 420 a row cannot keep its caption beside its
control and the caption was squeezed to nothing while the control drew over it. A minimum beats
the viewport constraint, so those rows push the scrollbar back out; the transcript, which has no
minimum, simply rewraps.

The opening size is a proportion of the working area of the screen the window appears on — 55% of
its width and 75% of its height, floored so a small screen still gets a readable window — rather
than a fixed size written down once against somebody else's monitor. It is then clamped to 90% of
that working area —
90% rather than 100% because a window filling the work area exactly reads as maximised. Size and
position live in `view-state.json` beside the executable and fail silently if unreadable.

</details>
