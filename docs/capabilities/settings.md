---
title: Settings
group: Foundation
nav_order: 151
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
<p class="intro">Three steps to changing a setting without opening a menu.</p>
<section>
<h2><span class="num">1</span> Just ask.</h2>
<p class="say">Say "turn your personality off", then "turn your personality on".</p>
<p class="expect">D47 confirms each change in a sentence, such as "Personality is now off." and then "Personality is now on."</p>
<svg viewBox="0 0 880 176" role="img" aria-label="The ask row with a question typed into it">
 <rect x="20" y="24" width="840" height="52" fill="var(--surface)" stroke="var(--accent)" stroke-width="2"/>
 <text x="44" y="57" font-size="17" fill="var(--text)">turn your personality off</text>
 <text x="836" y="57" text-anchor="end" font-size="15" fill="var(--text-muted)">Ask</text>
 <text x="20" y="118" font-size="16" fill="var(--text-muted)">"turn your personality on" puts it back.</text>
 <text x="20" y="152" font-size="16" fill="var(--text-muted)">It confirms the new value in a sentence.</text>
</svg>
</section>
<section>
<h2><span class="num">2</span> Or find it on the Settings tab.</h2>
<p class="say">Open the Settings tab and type a word or a key into Search.</p>
<p class="expect">The rows whose label or key match are shown. Turn on Show every setting to include the advanced rows.</p>
<svg viewBox="0 0 880 252" role="img" aria-label="Settings">
 <rect x="20" y="16" width="840" height="212" fill="var(--surface-alt)" stroke="var(--border)" stroke-width="2"/>
 <text x="44" y="52" font-size="17" font-weight="700" fill="var(--text)">Settings</text>
 <rect x="44" y="70" width="792" height="42" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="68" y="98" font-size="16" fill="var(--text)">Search</text>
 <text x="812" y="98" text-anchor="end" font-size="16" fill="var(--text)">type a word, or a key like listening.</text>
 <rect x="44" y="126" width="792" height="42" fill="var(--surface)" stroke="var(--border)" stroke-width="1.5"/>
 <text x="68" y="154" font-size="16" fill="var(--text)">Show every setting</text>
 <text x="812" y="154" text-anchor="end" font-size="16" fill="var(--text-muted)">off — the fold hides the advanced ones</text>
 <text x="44" y="222" font-size="15" fill="var(--text-muted)">The search box matches labels and keys both.</text>
</svg>
</section>
<section>
<h2><span class="num">!</span> The one that stops people.</h2>
<p class="say">Change push-to-talk, Cancel and key injection yourself on the Settings tab.</p>
<p class="expect">The row changes; the AI refuses those rows and says so.</p>
<svg viewBox="0 0 880 152" role="img" aria-label="Some rows refuse the AI, and say so.">
 <rect x="20" y="20" width="840" height="112" fill="var(--surface)" stroke="var(--danger)" stroke-width="2.5"/>
 <text x="440" y="62" text-anchor="middle" font-size="19" font-weight="800" fill="var(--danger)">Some rows refuse the AI, and say so.</text>
 <text x="440" y="100" text-anchor="middle" font-size="16" fill="var(--text)">Anything safety-critical — push-to-talk, Cancel, key injection — is yours alone, by design.</text>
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
<p class="intro">You can change settings by asking, except the protected ones, which only you can change.</p>
<section>
<h2><span class="num">1</span> Protected settings refuse the AI.</h2>
<svg viewBox="0 0 880 208" role="img" aria-label="Some settings are protected: Directive 47's AI cannot change them, and you still can">
 <rect x="20" y="20" width="840" height="120" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="440" y="62" text-anchor="middle" font-size="19" font-weight="800" fill="var(--text)">Some settings are protected.</text>
 <text x="440" y="96" text-anchor="middle" font-size="17" font-weight="700" fill="var(--text)">D47's AI cannot change them — and asking it to will not either.</text>
 <text x="440" y="124" text-anchor="middle" font-size="15" fill="var(--text-muted)">They are protected so a hostile message cannot change them.</text>
 <text x="440" y="176" text-anchor="middle" font-size="15" fill="var(--text-muted)">You can still change any of them yourself: on this page, with a hotkey, or by saying so.</text>
</svg>

</section>
<section>
<h2><span class="num">2</span> Most settings belong to the install, a few to each Commander.</h2>
<svg viewBox="0 0 880 264" role="img" aria-label="Installation settings are shared; per-Commander settings are separate for each pilot">
 <rect x="20" y="24" width="410" height="150" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="225" y="64" text-anchor="middle" font-size="20" font-weight="800" fill="var(--text)">THE APP</text>
 <text x="225" y="98" text-anchor="middle" font-size="16" fill="var(--text-muted)">keys, devices, theme, zoom, hotkeys</text>
 <text x="225" y="130" text-anchor="middle" font-size="16" fill="var(--text-muted)">the same whoever is flying</text>
 <text x="225" y="158" text-anchor="middle" font-size="15" fill="var(--text-muted)">and the running cost, which is one bill</text>
 <rect x="450" y="24" width="410" height="150" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="655" y="64" text-anchor="middle" font-size="20" font-weight="800" fill="var(--text)">PER COMMANDER</text>
 <text x="655" y="98" text-anchor="middle" font-size="16" fill="var(--text-muted)">your character sheet, your backstory</text>
 <text x="655" y="130" text-anchor="middle" font-size="16" fill="var(--text-muted)">which ship each core is bound to</text>
 <text x="655" y="158" text-anchor="middle" font-size="15" fill="var(--text-muted)">Elite says who is flying, and D47 listens</text>
 <text x="440" y="216" text-anchor="middle" font-size="17" font-weight="700" fill="var(--text)">A second Commander on the same machine never sees the first's story.</text>
 <text x="440" y="246" text-anchor="middle" font-size="16" fill="var(--text-muted)">Yours reads the machine's until you set it. Emptying it afterwards is a choice, not a reset.</text>
</svg>
</section>
<section>
<h2><span class="num">3</span> A value it does not accept is answered with the valid ones.</h2>
<svg viewBox="0 0 880 226" role="img" aria-label="An unrecognised value is met with the list of valid ones">
 <rect x="20" y="24" width="340" height="70" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="190" y="66" text-anchor="middle" font-size="17" fill="var(--text)">“use the chatty theme”</text>
 <line x1="372" y1="59" x2="398" y2="59" stroke="var(--accent-muted)" stroke-width="3" stroke-linecap="butt"/>
 <polygon points="412,59 396,51 396,67" fill="var(--accent-muted)"/>
 <rect x="424" y="24" width="436" height="70" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="642" y="52" text-anchor="middle" font-size="16" fill="var(--text)">“'chatty' is not a valid Theme. Expected one of:</text>
 <text x="642" y="78" text-anchor="middle" font-size="16" fill="var(--text)">elite, dark, light, elite-palette, edhm.”</text>
 <text x="440" y="146" text-anchor="middle" font-size="17" font-weight="700" fill="var(--text)">Never silently ignored, and never guessed at.</text>
 <text x="440" y="178" text-anchor="middle" font-size="16" fill="var(--text-muted)">TRUE, on and True are one answer rather than three. Clearing a row puts back its default —</text>
 <text x="440" y="204" text-anchor="middle" font-size="16" fill="var(--text-muted)">which is the greyed-out value the box has been showing you all along.</text>
</svg>
<p class="body">Every change takes effect at once, with no save button and no restart.</p>
</section>
</div></div>
</details>

<div class="d47-eli5"><div class="d47-frame">
<div class="next">
<div class="next-title">Where to go next</div>
<div class="cards">
<a class="card" href="privacy.html"><span class="ct">Privacy →</span><span class="cd">What the protected rows are protecting, worked out from your own settings.</span></a>
<a class="card" href="interface.html"><span class="ct">Interface →</span><span class="cd">The panel these rows live on, and the themes they switch between.</span></a>
<a class="card" href="conversation.html"><span class="ct">Language model →</span><span class="cd">The most protected row of all, and what it decides.</span></a>
</div>
</div>
</div></div>

## The details

Changing Directive 47's settings by asking, and the things it will not change however nicely
you ask.

Everything is changeable from the settings panel with no file to hand-edit, and every change
takes effect at once — there is no save button and no restart. This page is about the other way
in: what you can change by talking to it.

### Where things are on the page

The Settings tab is one scrolling page in eight areas: **Your core**, **Other voices**,
**Hearing and sound**, **Providers**, **You and your records**, **Acting on the game**, **Screens**,
and **Privacy and this install**. Each area
holds a few sections, and each section is one card. **Privacy and this install** holds Privacy and egress, Updates and install and, when a module is installed, Modules: one group per module, where you turn it on, choose who it speaks as, set its level where it has one, mute it, limit how often it speaks and read what leaves this machine. Turning a module on is only done from that page; asking for it by voice does nothing. The nav down the side lists the areas with
their sections beneath them, and marks the section at the top of the page as you scroll.

A section is about one job rather than one part of Directive 47, so it can hold rows from several:
*Its name* has both the ship's name and the wake words. Each group inside a section has its own reset, shown as "Reset <group title>", which puts back that
group's rows and nothing outside it; a group with nothing it could put back shows no reset. A group's reset
leaves Home system, the character sheet, About me and the scenario as you typed them, and each of those still
has its own reset. A section's **?** opens the page for the part of Directive 47 it is mostly about.

A few rows are on the tab they concern instead, under **Page settings**: Rescan my
journals and Hull pictures on Commander › Assets › Ships, the captain and tower's names and voices, and the carrier's humor, on Commander › Assets ›
Carrier, Hide comms traffic and Hide invented chatter on Transcript › In Ship, Download the D47 music library,
the Audio player and Thumbs-down keys, Music publish token and Thumbs-down tracks on Media › Music, and Podcast
feeds on Media › Podcasts.

### Ask for it

> "what can you change"
> "what theme are you using"
> "switch to the dark theme"
> "turn journal logging up to debug"

Say a value it does not offer and it tells you the ones it does, rather than silently ignoring
you:

```text
'chatty' is not a valid Theme. Expected one of: elite, dark, light, elite-palette, edhm.
```

Clearing a setting is always allowed and puts it back to its default — which is the greyed-out
value the box has been showing you all along.

### What it will not change by voice

Some rows are marked **protected**. You can change them from the panel, with a bound key, or by
saying one of the specific phrases the app recognises on its own — but never through the
language model.

| Row | Why |
|---|---|
| Which language model answers, and where | It decides what leaves this machine |
| Any API key | It is your key |
| Check for updates at startup | It decides whether anything leaves at all |
| Every hotkey | Rebinding one hands out a way in |

Directive 47 reads text nobody here wrote: journal entries carrying another Commander's chosen ship name, in-game messages from
anyone in range, and later web results. **Anything the model can be asked to do, a hostile
message can try to make it do.** A guard the model can switch off is not a guard, so the rows
that decide what leaves your machine are not on its list at all.

Ask anyway and you get a straight answer rather than a pretence that the setting does not exist:

```text
'<row label>' is not something I can change. It lives in the settings panel.
```

### Some rows are the Commander's, not the installation's

Several Commanders can play on one machine, and Elite tells Directive 47 which one is flying.
Most settings are the installation's — keys, devices, theme, zoom, hotkeys — and stay the same
whoever logs in. A few are about the *person in the chair*, and those are marked **per
Commander** on the row: the [Character sheet](conversation.md#character-sheet),
[Backstory](conversation.md#backstory), the [Current scenario](conversation.md#current-scenario)
and [who knows about it](conversation.md#who-knows-about-it), your
[Home system](callouts.md#home-system), and which ship the
[core-binding rows](persona.md#core-for-this-ship) are pointed at. Each Commander sees their own
value there, and a second Commander on the same machine never sees the first one's story.

In the file:

- A per-Commander row starts at its default until that Commander sets it. Nothing reads through
  from the installation or from another Commander, so a new Commander starts blank.
- Once a Commander sets a row, their value lives in their own entry under `commanders` in
  `settings.json`, keyed by their Frontier id with their name written beside it.
- **Clearing a per-Commander row is a choice, not a reset.** A Commander who empties the backstory
  reads nothing — not an installation story, and not somebody else's. In the file that is an
  empty string; a value that was never set is `null`, and the two are deliberately different.
- A per-Commander row set before Elite has said who is flying goes to the next Commander Elite
  names, unless they have their own value for that row. It is held in memory, not written, so
  closing d47 before Elite names anyone drops it.

What is *not* per Commander, and on purpose: the running cost of the AI. That is the person's
bill across every character they play, so the spend ledger is one ledger for the installation.

### How values are read

Settings are forgiving about how you say them. `TRUE`, `on` and `True` are one answer, not
three.

| Kind of setting | What it accepts |
|---|---|
| A switch | `true`/`on`/`yes`/`enabled`/`1`, or `false`/`off`/`no`/`disabled`/`0` |
| A choice | One of the offered values, in any case |
| A number | A whole number |
| Text, or a key to press | Anything |
| A key or password | Only ever written, never read back |

Most choices are closed — a theme is one of four. A few are deliberately open: the model name is
one, because an endpoint Directive 47 has never seen still has models it knows nothing about.

<details markdown="1">
<summary>The tool surface, for contributors</summary>

Protection is a property of the caller rather than of the modality. The same row is reachable
from the settings panel, from a bound hotkey and from the model-free keyword router, and
unreachable from anything the model can invoke.

| Caller | May change a protected row |
|---|---|
| Settings panel | Yes |
| Bound hotkey | Yes |
| Keyword router (model-free) | Yes |
| Tool call from the model | **No** |

Enforced in one place — `SettingsService.Apply` — so a new capability cannot opt itself out by
forgetting. Secrets are refused for the model caller whether or not anyone remembered to also
mark the row protected. Hotkeys are protected because a gesture is one of the three trusted
callers: a model that could rebind one could hand itself a caller it is not allowed to be.

#### `list_settings`

Lists the settings a tool call may change, with their current values. Protected rows, secrets
and read-only disclosures are not listed: a row the model cannot change is a row it has no
reason to know the name of. With a `query`, it lists only the rows that match, ranked by how many
query words they match, at most eight. A row is searched by its key, label, help, group, choices
and voice phrases.

```json
{"type":"object","properties":{"query":{"type":"string","description":"The Commander\u0027s words for what to change; lists the best matches only."}},"required":[],"additionalProperties":false}
```

```text
logging.default — Default log level: Information
logging.subsystems.journal — Journal log level: (default)
    one of: Trace, Debug, Information, Warning, Error, Critical, None
llm.personality — Personality: true
ui.theme — Theme: elite
```

#### `get_setting`

Reports one setting's current value by key.

```json
{"type":"object","properties":{"key":{"type":"string","description":"The setting key, as reported by list_settings."}},"required":["key"],"additionalProperties":false}
```

#### `set_setting`

Changes one setting. Applies immediately — there is no save step and no restart. Omitting the
value clears the setting back to its default.

```json
{"type":"object","properties":{"key":{"type":"string","description":"The setting key, as reported by list_settings."},"value":{"type":"string","description":"The new value. Omit it to clear the setting back to its default."}},"required":["key"],"additionalProperties":false}
```

</details>
