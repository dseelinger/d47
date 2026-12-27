---
title: Privacy
group: Foundation
nav_order: 150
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
<p class="intro">Three steps to knowing exactly what leaves your machine.</p>
<section>
<h2><span class="num">1</span> Read the destinations, one row per place.</h2>
<p class="say">Open Settings › Privacy and this install › Privacy and egress, group What leaves this machine, and read each row.</p>
<p class="expect">Each row names what is sent, to whom, and whether it is on right now. Each module that is turned on is listed after the fixed rows, saying it runs as its own program on this PC. D47 does not see what it sends or where. D47 tells it when D47 is speaking or listening, never what was said.</p>
<svg viewBox="0 0 880 308" role="img" aria-label="Privacy">
 <rect x="20" y="16" width="840" height="268" fill="var(--surface-alt)" stroke="var(--border)" stroke-width="2"/>
 <text x="44" y="52" font-size="17" font-weight="700" fill="var(--text)">Privacy</text>
 <rect x="44" y="70" width="792" height="42" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="68" y="98" font-size="16" fill="var(--text)">Language model</text>
 <text x="812" y="98" text-anchor="end" font-size="16" fill="var(--text)">only with a provider chosen</text>
 <rect x="44" y="126" width="792" height="42" fill="var(--surface)" stroke="var(--border)" stroke-width="1.5"/>
 <text x="68" y="154" font-size="16" fill="var(--text)">Web search</text>
 <text x="812" y="154" text-anchor="end" font-size="16" fill="var(--text-muted)">off out of the box</text>
 <rect x="44" y="182" width="792" height="42" fill="var(--surface)" stroke="var(--border)" stroke-width="1.5"/>
 <text x="68" y="210" font-size="16" fill="var(--text)">Update check</text>
 <text x="812" y="210" text-anchor="end" font-size="16" fill="var(--text-muted)">GitHub, at startup</text>
 <text x="44" y="278" font-size="15" fill="var(--text-muted)">Every row says what is sent, to whom, and whether it is on right now.</text>
</svg>
</section>
<section>
<h2><span class="num">2</span> Turn off anything you do not want.</h2>
<p class="say">Say "turn off update checks".</p>
<p class="expect">D47 says Check for updates at startup is now off, and the update check row reads "Nothing at startup."</p>
<svg viewBox="0 0 880 252" role="img" aria-label="Privacy">
 <rect x="20" y="16" width="840" height="212" fill="var(--surface-alt)" stroke="var(--border)" stroke-width="2"/>
 <text x="44" y="52" font-size="17" font-weight="700" fill="var(--text)">Privacy</text>
 <rect x="44" y="70" width="792" height="42" fill="var(--surface)" stroke="var(--border)" stroke-width="1.5"/>
 <text x="68" y="98" font-size="16" fill="var(--text)">Check for updates at startup</text>
 <text x="812" y="98" text-anchor="end" font-size="16" fill="var(--text-muted)">off</text>
 <rect x="44" y="126" width="792" height="42" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="68" y="154" font-size="16" fill="var(--text)">Provider</text>
 <text x="812" y="154" text-anchor="end" font-size="16" fill="var(--text)">none sends nothing to a model</text>
 <text x="44" y="222" font-size="15" fill="var(--text-muted)">The model and web search rows are in the Providers area of Settings.</text>
</svg>
</section>
<section>
<h2><span class="num">3</span> Ask what is being sent.</h2>
<p class="say">Say "what are you sending".</p>
<p class="expect">The reply lists every destination, whether it is active with your settings now, and what is sent there.</p>
<svg viewBox="0 0 880 176" role="img" aria-label="The ask row with a question typed into it">
 <rect x="20" y="24" width="840" height="52" fill="var(--surface)" stroke="var(--accent)" stroke-width="2"/>
 <text x="44" y="57" font-size="17" fill="var(--text)">what are you sending</text>
 <text x="836" y="57" text-anchor="end" font-size="15" fill="var(--text-muted)">Ask</text>
 <text x="20" y="118" font-size="16" fill="var(--text-muted)">"what leaves this machine" asks the same thing.</text>
 <text x="20" y="152" font-size="16" fill="var(--text-muted)">The answer is computed from your settings as they are now.</text>
</svg>
</section>
<section>
<h2><span class="num">!</span> The one that stops people.</h2>
<p class="say">Speak as normal; there is nothing to set for the microphone.</p>
<p class="expect">The speech model transcribes your speech on this machine, and the audio never leaves it.</p>
<svg viewBox="0 0 880 152" role="img" aria-label="Your microphone is not a destination.">
 <rect x="20" y="20" width="840" height="112" fill="var(--surface)" stroke="var(--danger)" stroke-width="2.5"/>
 <text x="440" y="62" text-anchor="middle" font-size="19" font-weight="800" fill="var(--danger)">Your microphone is not a destination.</text>
 <text x="440" y="100" text-anchor="middle" font-size="16" fill="var(--text)">The speech model transcribes your speech on this machine. The audio never leaves it, whatever the model setting is.</text>
</svg>
</section>
</div></div>
</details>

<details class="d47-band">
<summary>How it works</summary>
<div class="d47-eli5"><div class="d47-frame">
<p class="intro">D47 works out what it sends from your settings each time you ask, so the answer is never stale.</p>
<section>
<h2><span class="num">1</span> The answer is computed from your settings when you ask.</h2>
<svg viewBox="0 0 880 150" role="img" aria-label="Your settings go into the egress report, which lists each destination">
 <rect x="20" y="30" width="250" height="70" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="145" y="72" text-anchor="middle" font-size="17" fill="var(--text)">YOUR SETTINGS</text>
 <line x1="282" y1="65" x2="338" y2="65" stroke="var(--accent-muted)" stroke-width="3" stroke-linecap="butt"/>
 <polygon points="352,65 336,57 336,73" fill="var(--accent-muted)"/>
 <rect x="364" y="30" width="250" height="70" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="489" y="72" text-anchor="middle" font-size="17" font-weight="800" fill="var(--text)">THE EGRESS REPORT</text>
 <line x1="626" y1="65" x2="682" y2="65" stroke="var(--accent-muted)" stroke-width="3" stroke-linecap="butt"/>
 <polygon points="696,65 680,57 680,73" fill="var(--accent-muted)"/>
 <rect x="708" y="30" width="152" height="70" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="784" y="72" text-anchor="middle" font-size="17" fill="var(--text)">ONE ROW EACH</text>
</svg>
</section>
<section>
<h2><span class="num">2</span> Each row says where, what is sent and whether it is on.</h2>
<svg viewBox="0 0 880 150" role="img" aria-label="A destination row names the place and what is sent, or says nothing is sent">
 <rect x="20" y="24" width="840" height="100" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="44" y="62" font-size="17" font-weight="700" fill="var(--text)">Language model → Anthropic</text>
 <text x="44" y="92" font-size="15" fill="var(--text-muted)">Your question, the reply so far and the game state go with each turn.</text>
 <text x="44" y="114" font-size="15" fill="var(--text-muted)">Provider none, or a key missing: the row says nothing is sent.</text>
</svg>
</section>
<section>
<h2><span class="num">3</span> A switch you turn off changes the next answer.</h2>
<svg viewBox="0 0 880 170" role="img" aria-label="Turning off update checks changes the update check row to say nothing at startup">
 <rect x="20" y="24" width="300" height="52" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="170" y="57" text-anchor="middle" font-size="17" fill="var(--text)">“turn off update checks”</text>
 <line x1="332" y1="50" x2="388" y2="50" stroke="var(--accent-muted)" stroke-width="3" stroke-linecap="butt"/>
 <polygon points="402,50 386,42 386,58" fill="var(--accent-muted)"/>
 <rect x="414" y="24" width="446" height="52" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="637" y="57" text-anchor="middle" font-size="16" fill="var(--text)">“Nothing at startup.”</text>
 <text x="440" y="124" text-anchor="middle" font-size="16" fill="var(--text-muted)">Pressing Check for updates in Settings > About still makes the request on demand.</text>
 <text x="440" y="150" text-anchor="middle" font-size="16" fill="var(--text-muted)">Only the automatic request stops.</text>
</svg>
</section>
</div></div>
</details>

Exactly what Directive 47 sends off this machine, to whom, and whether it is sending it right
now.

## Ask for it

> "what are you sending"
> "what leaves this machine"

## What you get

```text
2 of 4 destinations are active right now.

Language model → Anthropic
  Anthropic is selected. Your question, D47's reply so far, the guardrails, the persona and your backstory text, and the game state D47 assembled from your journal — system, body, station and docking state — are sent on every turn the model answers. Journal files themselves are never uploaded.

Update check → api.github.com, and github.com if you accept an update
  One request for the latest release tag at startup. Nothing about you goes with it — no key, no journal content, and no identifier beyond the request itself. Accepting an offered update downloads that release from github.com and replaces D47 with it; nothing is downloaded unless you ask for it.

Diagnostics and logs → nothing sent
  Logs are written beside the executable and are not uploaded.

Journal files → nothing sent
  Your journal is read from disk and never uploaded. Facts drawn from it — system, body, station — can reach the model as game state when one is configured; see the language model row.
```

The answer is computed from your settings as they stand at that moment. It is not a description
of what Directive 47 could do in general, and it cannot go stale the way a page like this one
can — which is why the answer is worth more than the page.

## The destinations

**Language model** — the only one that receives anything from your gameplay. What goes: your
question, the conversation so far, the guardrails, the persona, your backstory text, and the game
state assembled from your journal. The lines D47 says in character without being asked — ambient
remarks, the greeting, a core's first words — carry your character sheet too, and about one ambient
remark in four carries your backstory; the carrier's captain and tower get neither. With
personality on, the NPC lines Elite itself wrote go too, to be said in other words — a pirate's
threat, a station's docking notice; a message another player typed never does. What does
not: journal files, your key, or anything about your machine. Inactive when the provider is `none`, and also when a provider that *needs* a key is
chosen and has none stored — selected-but-inert sends nothing.

**And inactive when the endpoint is on this machine.** If you have pointed the OpenAI-compatible
provider at a loopback address, this row says that nothing leaves the machine at all and names the
address so you can check it. That answer is a property of that address in these settings right now,
not a promise about Directive 47. The judgement is deliberately literal: the address is read, never resolved, so
a hostname that happens to point at your machine today is treated as remote and disclosed in full.
Being wrong in that direction is the only safe way to be wrong here.

**Web search** — the same host as the language model, doing something different. When the
[web search row](conversation.md#let-the-model-search-the-web) is on and a question needs current
information, the language-model endpoint runs the search and reads the pages — your provider, or
xAI when the endpoint is `https://api.x.ai/v1`, in which case the row names `api.x.ai`; Directive 47 only ever sees the
reply. It is listed separately even though it adds no new address, because "your provider gets
your question" and "your provider will go and fetch pages about it" are not the same disclosure,
and a list by host alone would hide the second behind the first. Off by default, and inactive whenever no model is usable — **and inactive on an
endpoint that offers no search**, which a custom endpoint generally is. A disclosure describes this
machine and these settings right now, so it does not claim a transfer that cannot occur.

**Screen pictures** — the language-model endpoint again. When the
[look at the screen row](conversation.md#let-the-model-look-at-the-screen) is on and you ask about
something on screen, one JPEG of Elite's window, or of the headset's left eye while Elite is running
in VR, goes to your provider with that question. Anything on screen goes with it, including comms,
other Commanders' names and Directive 47's own panel. It is never saved, and a later turn does not
send it again. Off by default. Inactive when no model is usable or the model in use does not read
pictures, and the picture does not leave this machine when the endpoint is a loopback address.

**Shipyard stock** — `www.edsm.net`. Asking where to buy a ship, or searching outfitting with a ship, sends the system names and market ids of up to fifteen of the stations found, the ones nearest where you searched from, to read which hulls each shipyard last reported in stock. Planning an outfitting route with a ship sends the same for up to five of its stops. A station whose newer report does not list the hull is left out of the answer. No key and no identifier goes with it. There is no setting for it ([Galaxy search](galaxy.md#where-to-buy-it)).

**BGS tick** — `tick.infomancer.uk`, every ten minutes while Elite runs or a background watch is on, for the time of the last
background simulation tick. Nothing about you goes with it: no key, no Commander name, no position
and nothing from your journal. It is reached over plain HTTP, because the host answers on nothing
else, so anyone on the network path can see that d47 asked and could change the
time that comes back; d47 keeps only that time, and only when it falls in a plausible window.
There is no setting for it ([Galaxy search](galaxy.md#bgs-tick-time)).

**GalNet news** — `cms.zaonce.net`, Frontier's GalNet server, for the newest articles at startup and every
hour while d47 runs, and for up to two years of older articles the first time. Nothing about you goes with
it: no key, no Commander name and nothing from your journal. The articles are kept in `data\galnet.json`
on this PC. There is no setting for it ([Galaxy search](galaxy.md#galnet-news)).

**Server status** — `ed-server-status.orerve.net`, Frontier's server status page, once when d47 starts and then
every ten minutes while the servers are up and every minute while they are not, whether or not Elite is
running. Nothing about you goes with it: no key, no Commander name and nothing from your journal. There is
no setting for it ([Galaxy search](galaxy.md#server-status)).

**Signal index** — `github.com`, which redirects to GitHub's asset storage, from the `signals-1`
release. When you search for a signal and the copy in `data\signals` is missing or more than 20
hours old, D47 downloads the daily index of signals Commanders have uploaded to EDDN: one file,
several megabytes. A download that fails is tried again on a later search, no sooner than an hour
after. Nothing about you goes with it: no position, no key, no Commander name, no identifier and
nothing from your journal, and the search itself happens on this machine. There is no setting for it
([Galaxy search](galaxy.md#signal-index)).

**Rare index** — `github.com`, which redirects to GitHub's asset storage, from the `rares-1`
release. When a rare is asked about and the copy in `data\rares` is missing or more than 3 hours old,
D47 downloads the published index of rare goods: one file, a few kilobytes. A download that fails is
tried again on a later question, no sooner than an hour after. Nothing about you goes with it: no
position, no key, no Commander name, no identifier and nothing from your journal. There is no setting
for it ([Galaxy search](galaxy.md#rare-index)).

**Podcasts** — the hosts of the podcast feeds you add, and the hosts those feeds name for their episodes.
Each feed is fetched when you add it, when you save the feed list, when you open the podcast page or when you
ask for a refresh, never on a timer and never at startup; a feed larger than 10 MB is refused, and the last copy read is kept in `data\podcasts\feeds` on
this PC. An episode's audio is streamed from the host its feed names, only while you listen. Many feeds send
episode requests through the publisher's download-counting services, which see your IP address and can
redirect to other hosts. Nothing about you goes with it: no key, no Commander name and nothing from your
journal. Silent while no feed is added.

**Podcast search** — `itunes.apple.com`. The words you search for go to Apple's podcast directory each time you
search for a show, whoever typed or said them. Nothing else about you goes with them: no key, no Commander name,
nothing from your journal. Apple sees your IP address. Adding a show from the results adds its feed to
**Podcasts** above.

**Internet Archive videos** — `archive.org` and `*.us.archive.org`. The words you search the video catalogue
for, and the kind and order you chose, go to the Internet Archive each time you search, whoever typed or said them,
and D47 then asks archive.org for each result's list of files. Every search asks only for videos the Internet
Archive marks public domain or Creative Commons. The video you watch, and its subtitle file where it has one, are
streamed from archive.org, which hands each request to one of its `*.us.archive.org` mirrors, only while you watch.
Nothing else about you goes with it: no key, no Commander name, nothing from your journal. The Internet Archive sees
your IP address. Silent while Internet Archive is not ticked in the catalogue's sources.

**NASA videos** — `images-api.nasa.gov` and `images-assets.nasa.gov`. The words you search the video catalogue for
go to NASA's Image and Video Library each time you search, whoever typed or said them, and D47 then asks
images-assets.nasa.gov for each result's list of files. The video you watch, and its subtitle file where it has
one, are streamed from images-assets.nasa.gov, only while you watch; D47 plays no file NASA's answer names on any
other host. Nothing else about you goes with it: no key, no Commander name, nothing from your journal. NASA sees
your IP address. Silent while NASA is not ticked in the catalogue's sources.

**Blender films** — `download.blender.org`. The Blender open movies are a list built into D47, so a search of them
happens on this PC and the words you search for are not sent anywhere. The film you watch, and its subtitle file
where it has one, are streamed from download.blender.org, only while you watch. Nothing about you goes with it: no
key, no Commander name, nothing from your journal. The Blender Foundation sees your IP address. Silent while Blender
is not ticked in the catalogue's sources.

**EDDN** — `eddn.edcd.io`. When you open a station's commodity market, D47 sends its prices,
with the station, its system, the game's version and a random number made on this PC for your Commander.
Opening its outfitting sends the names of the modules it sells.
The signals and body counts your scanner finds go too, as do codex discoveries, settlements you
approach, nav beacon scans and routes you plot; a route is where you intend to go.
Your Commander name, Frontier ID, credits, cargo and ship do not go, and nothing from journals read
before D47 started is sent. **Share with EDDN** under Sharing in Settings ([Galaxy search](galaxy.md#eddn))
turns it on; it is off by default, and the model cannot turn it on.

**Update check** — `api.github.com` once at startup, for the latest release tag. Pressing
**Update now** adds one more transfer: the build itself, from GitHub's release downloads, which
redirect to their asset storage — so the bytes arrive from `objects.githubusercontent.com`. That
is a download rather than an upload, nothing about you goes with it, and it only happens when you
press the button. Directive 47 refuses any URL that is not an asset on a release of this
repository.

The download is checked against the `d47.zip.sha256` published beside it, and deleted rather than
unpacked if it does not match. That catches a truncated transfer or a mirror serving something else.
It is **not** a signature: the hash and the bytes come from the same server, so it cannot detect a
compromised GitHub. The same caveat applies to the speech models.

**Model updates** — `raw.githubusercontent.com`, once at startup and every 24
hours, for the published list of models, their defaults and their prices. Nothing about you goes with
it: no key, no journal content and no identifier beyond the request itself. **Fetch model updates**
in the [Language model](conversation.md#fetch-model-updates) settings turns it off.

**Stock stories** — `github.com`, which redirects to GitHub's asset storage, from the `stories-3`
release. D47 asks for the list of stock stories and the cast pictures it shows the first time the
Stories page opens in a session, and for a story's hidden layer and every cast picture when you pick
it, and keeps them in `data\stories`.
Nothing about you goes with it: no key, no Commander name, no position and nothing from your journal.
**Download stock stories** in the Stories settings turns it off, and the Stories page then lists
only stories already on disk.

**Chatterbox voices** — `github.com`, which redirects to GitHub's asset storage, from the
`chatterbox-voices-1` release. Twelve Chatterbox voices come with D47. Any other is asked for the
first time you pick it, press Play on it, or a line is due in it: one request for that one clip,
naming the voice's id and nothing else. The clip is kept in `data\voices\chatterbox` and used only
while its size and SHA-256 match the list that came with D47. Active while Chatterbox speaks for any
slot or story character.

**Story ratings** — `d47-ratings.dseelinger.workers.dev`. D47 asks for every stock story's average
rating the first time the Stories page opens in a session, and sends a vote when you rate a story you
have picked or take your rating back. A vote carries the story, your stars and a random number made on
this PC for your Commander, which is not your donation identifier. Nothing else goes with it: no
Frontier ID, no Commander name, no key, no position and nothing from your journal. **Story ratings** in
the Stories settings turns it off, and nothing is then fetched or sent.

**Usage counts** {#usage-counts} — `d47-usage.dseelinger.workers.dev`. One report a day, sent the first
time D47 runs after the day ends in UTC. When the last send was not accepted, the start of D47 also
sends today's counts so far, and the rest of the day goes after the day ends: for each tool used that day, its name, whether you or the
language model asked for it, and how many times. Nothing else goes with it: no identifier of any kind,
nothing you said, no Frontier ID, no Commander name, no key, no position and nothing from your journal.
The counts not yet sent are in `data\usage-counts.json`. **Usage counts** in the Privacy and egress
settings turns it off, and the counts not yet sent are then deleted.

**Web app** {#web-app} — `d47-web.dseelinger.workers.dev`. Off by default. With **Web app** on in the
Privacy and egress settings, **Sign in** on the **Web app sign-in** row {#web-app-sign-in} opens the web
app in your browser, where you sign in with Frontier. The browser then hands D47 a one-time code on
`127.0.0.1`, and D47 sends that code to the web app in exchange for an upload token, stored encrypted for
this Windows account as the flying Commander's. The token is stored only when the Frontier account that
signed in is that Commander's; otherwise nothing is stored and the row says so. After that, the web app
receives a snapshot of that Commander: Frontier ID and Commander name, credits, location, ranks and
reputation, ships and their modules, your fleet carrier, engineers, ship materials, missions, checklists
and goals, watches, route plans and the panel theme. A snapshot is sent only when it has changed, at most
once a minute, and no sooner than five minutes after an upload failed.
The web app's address is `https://d47-web.dseelinger.workers.dev`. Open it in any browser, sign in with
Frontier, and its read-only pages draw the last snapshot; nothing on them changes D47 or the game.
The snapshot is stored as it was sent, so D47's server can read it. Turning **Web app** off deletes every
Commander's snapshot and upload token from the web app, which then keeps only the time it was turned off. A
delete that fails keeps its token, the row says the snapshot is not deleted yet, and the next start of D47
tries again. The model cannot turn the row on or
off, and cannot sign in.

**Speech recognition** — silent while the [hearing provider](listening.md#provider) is **This
computer**. With Groq, OpenAI, Deepgram or ElevenLabs selected, `api.groq.com`, `api.openai.com`,
`api.deepgram.com` or `api.elevenlabs.io` receives the audio of
every utterance Directive 47 transcribes, your API key, and the names from your journal used to
recognise proper nouns. Hands free, that is every stretch judged to be speech, addressed to Directive
47 or not. No journal files, game state or other keys go with it.

**Diagnostics and logs** — never active. Logs are written to `data/logs/` beside the executable
and are not uploaded.

**Journal files** — never active. Journals are read from disk and never uploaded. Facts drawn
from them can reach the model as game state, which is disclosed under the language model above
rather than twice.

### A voice that is not a destination either

Since Phase 59 there is a speech provider that sends nothing: **Kokoro** runs on this computer. Its
model is downloaded once from `huggingface.co` — which is a destination, and is listed as one for
as long as a download is happening — and after that the voice needs no network at all.

That is the whole reason it exists. Every other provider, free ones included, receives the text
Directive 47 speaks, and that includes re-voiced in-game messages written by other players. With
Kokoro selected for those slots, nobody's words leave your machine to be spoken.

**Shared excerpts and journal histories** — the newest destination, and the one that reverses a
sentence Directive 47 used to say about itself. Donation shipped with nowhere to send: an excerpt
was copied and pasted by a human, and a comment in the code said *there is no backend and there is
not going to be one*. There is one now, argued in
[#175](https://github.com/dseelinger/d47/issues/175), because the requirement changed underneath
that sentence — a donated journal history is 32.5 MB compressed followed by about 85 KB a day, and
no manual route carries that or can be reached by a stranger.

**It is not like usage counts either.** Directive 47 sends one thing without being asked: once a
day (or, after a send that was not accepted, a part day at startup), how many times each tool was used, with no identifier and nothing from your journal
([Usage counts](#usage-counts)). It is on by default and **Usage counts** in Privacy settings turns
it off. A donation is different in kind: it sends nothing at all until you have read a full
description of it and pressed a button, every time — no standing consent, nothing remembered, no
automatic upload — and the row above says so.

**The press is the switch.** The address ships in the build — Directive 47's own store, named in
full by the disclosure row — and the send buttons are simply there. What was never true and still
is not: nothing uploads on its own. Every send is one deliberate press over a payload or a report
you just read, no standing consent, nothing remembered. It read differently until 2026-08-31,
when the paste-an-address row was retired: the address was the switch only because the row asked
every installation for a URL only the project knew.

**What is stored, and for how long.** An incident excerpt is deleted 30 days after it arrives,
by a rule on the store rather than by anybody remembering to. It may well go sooner — there is
no reason to keep one past the defect it was cut for — but that is somebody deleting it and not
a rule, so the thirty days is what is promised. A donated journal history is kept **indefinitely**, on purpose: it is a
regression case, and one that expires stops being one. Either goes on request, and either is a
single delete.

**Directive 47 keeps its own copy of what it sent.** In `data\donations`, beside the executable:
the exact bytes, and their hash. While a human was the transport, *what is shown is what leaves*
was something you could see; an upload turns it into a claim about code, and the receipt turns it
back into something you can test with `certutil -hashfile`. It is also what a deletion request
quotes.

### Your donations are grouped, and that is a reversal too {#donor-token}

Directive 47 used to say that two donations from the same Commander could not be joined. That was
true, and it is not any more.

A journal history you add to has to be recognisable as the same history, or it is not an
accumulation — it is a pile of unrelated blobs. So a send carries a **random number identifying
this installation**: made on this machine the first time you donate and never before, not derived
from your Commander name, your Frontier ID or anything about your computer, and used for donations
and nothing else. The stand-in names inside a donation are unchanged — still per-donation, still
by field list.

The claim is now weaker and still worth stating: **donations from one installation accumulate
under a random token that identifies an install, not a person.** You read it here, and in the
*Help improve D47* page, before the first send rather than after
([#176](https://github.com/dseelinger/d47/issues/176)).

**Withdrawing is one press, and it is no harder than consenting was.** **Forget it, and delete
what was sent** asks the store to delete every donation ever made under this installation's
identifier, then forgets the identifier here and writes a record of what went into
`data\donations`. You do not have to post anywhere or ask anybody, which is the point: a
withdrawal that is harder than the consent was is a defect in the consent
([#167](https://github.com/dseelinger/d47/issues/167)).

If the store cannot be reached, **the identifier is kept** and the row says so — it is the only
handle anyone has on what was sent, so losing it would strand the data rather than delete it.
Press again when the connection is back.

**What is not deleted is what was decided because of it.** A defect a donation found stays
fixed, the release that carried the fix stays released, and the changelog line naming it stays
written. Those are the product of having read the data once; they are not the data, and a
published release never moves. Neither is anything you copied or saved yourself and took
somewhere else — anything posted publicly can be archived beyond anyone's reach.

**Two things are accepted rather than solved, and both are said here rather than discovered.**
A thirteen-month history is easier to re-identify than a ten-minute excerpt — more surface, more
distinctive routes, more chance one rare system pins the set to a person — and pseudonymised was
never anonymous. And a second PC, a fresh install with no restore, or a cleared `data\` folder
starts a second pile under a new number, with nothing saying the two halves are one history. The
only fix for that would be a token derived from your machine, which is the identifier this whole
design refuses.

## Your microphone is not a destination, unless you make it one

It is worth saying plainly, because Phase 13 added hands-free listening and "the microphone is
open all the time" is a sentence that deserves an answer rather than a shrug.

**Out of the box, audio does not leave this machine.** Speech becomes words through a model
running on your own computer. The one row that changes that is the
[hearing provider](listening.md#provider): choose Groq, OpenAI, Deepgram or ElevenLabs and the audio of every utterance
goes to it, disclosed under **Speech recognition** above. Audio is not written to disk either way —
it lives in a half-second ring buffer and is overwritten.

What the hands-free settings change is what gets *kept* for long enough to transcribe.
In push-to-talk that is only what you held the key for; in the two hands-free settings it is every
stretch of speech in the room, and in wake-word mode the ones that were not addressed to Directive
47 are discarded without reaching the transcript, the panel or the log. Both are off out of the
box, the row that turns them on is [unreachable by the model](listening.md#mode), and the panel
shows the microphone's state the whole time it is open — on the desktop and in the headset. While you are [away](#away-minutes) and a hearing, model or voice provider in use bills, the two hands-free settings stop opening the microphone and the panel reads idle; a key still opens it.

With the local model, the one thing that crosses the network for listening is the speech model
file itself, fetched once from `huggingface.co`. It is listed on the settings surface for as long as
a model is selected and the hearing provider is this computer.

## Settings

### Check for updates at startup {#update-check}

One request to `api.github.com` at startup. Off means Directive 47 makes no network call of its
own, and offers no update to install.

> "stop checking for updates" / "turn off update checks"
> "start checking for updates" / "turn on update checks"

The whole sentence has to be the phrase rather than merely contain it. This is the one spoken
route that changes a setting, so a sentence that only mentions it gets an answer, not a change.

**The model cannot reach this row.** It decides whether anything leaves at all, and a model that
could switch that back on is a model that could be told to by text it read in an in-game message.

### Where donations are sent {#donation-endpoint}

The address ships in the build: Directive 47's own store, behind a Cloudflare Worker that is the
only thing able to write to the bucket — there is no storage credential anywhere in Directive 47,
and the disclosure row above names the address in full. There used to be a settings row here to
paste an address into, and it is gone on the project's own ruling (2026-08-31): it asked every
installation for the one URL only the project knew, and the switch it doubled as was never the
real guard. The real guard is unchanged — **nothing is sent until you press, every time**, and
the address travels over `https` only.

Because the address is compiled in rather than stored, there is nothing here for the model — or
anything else — to redirect: changing where a donation goes now means changing the code.

### What Directive 47 remembers about you {#memory}

A read-only summary of the [memory](memory.md) store — how many facts are kept, and how many of them
you told it yourself — with one button that empties the file.

**It empties every Commander in the file, not just the one currently aboard.** "Forget me" is not
"forget the character I happen to be logged in as", and a privacy control that left three other
characters' facts on disk would be one that reads as a control and is not.

The button is here rather than in the memory section because this is where you would look for it.
There is **no spoken phrase for it and no tool that can call it** — "forget everything about me" is a
sentence a transcriber can produce out of a misheard one, and this is the one action in that feature
that cannot be undone.

### Away after (minutes) {#away-minutes}

How long with nothing from you before Directive 47 counts you as away. Whole minutes, 5 out of the
box, from 0 to 240. 0 means you are never away.

These count as you being there:

- keyboard or mouse input anywhere in Windows, except keys Directive 47 presses itself;
- a button press, a hat move or an axis move on a stick, throttle, pedals or pad;
- a press on the panel in the headset;
- a journal event only you cause, such as a jump, entering or leaving supercruise, docking,
  undocking, a trade, a mission accepted or handed in, a scan, or a screenshot, and a touchdown
  or liftoff you fly yourself.

An axis counts once it has moved more than a thirty-second of its travel, so a stick or throttle
left where it is does not. These do not count: the events Elite writes with nobody acting (a
bounty, a message received, damage), a change in the ship's status, anything you say hands-free,
and anything Directive 47 says. The log says when you become away and when you are back.

While you are away, Directive 47 sends no model call you did not start to a model that is not on
this computer: no reworded callout (it is spoken as written), no NPC chatter, no Narrator line, no
ambient remark, no lore lookup, and no new story chapter. A chapter that comes due waits and is
written once you are back, and a name's accent, a Chronicler's passage or a Nemesis secret not
asked for while you were away is asked for at the next chance. These still go out while you are
away:

- calls to a model on this computer;
- a chapter that was already being written when you left;
- your own turns, the Commander's log, and anything you start from a button.

Unprompted speech on a voice that charges stops the same way: while you are away, a callout, chatter
line, Narrator line, story line or timer announcement is written to the log and the comms page but not
synthesised, and is not said when you return. A voice that is free to run speaks as before, and so does
the answer to anything you ask.

**The model cannot reach this row.** You change it here.

## The disclosure rows {#egress-llm}

The settings panel carries one row per destination, saying the same things this page does
{#egress-recap} {#egress-websearch} {#egress-screen} {#egress-updates} {#egress-modelcatalog} {#egress-diagnostics} {#egress-journal}
{#egress-tts} {#egress-stt} {#egress-galaxy} {#egress-colonisationplanner} {#egress-colonisationprogress} {#egress-bgstick} {#egress-galnet} {#egress-serverstatus} {#egress-signalindex} {#egress-eddn} {#egress-rareindex} {#egress-books} {#egress-podcasts} {#egress-podcastsearch} {#egress-archivevideos} {#egress-nasavideos} {#egress-blenderfilms} {#egress-models} {#egress-chatterboxvoices} {#egress-notableplaces} {#egress-communitybiology} {#egress-regionfirstreport} {#egress-shipyardstock}
{#egress-hullart} {#egress-codexpictures} {#egress-codexpublish} {#egress-avatarclips} {#egress-stockstories} {#egress-storyratings} {#egress-usagecounts} {#egress-webapp} {#egress-pictures} {#egress-codexcaptures} {#egress-ownvoice} {#egress-customvoices} {#egress-captainslog} {#egress-screenshots}
{#egress-donation} — but computed live from your settings
rather than written down once. They are read-only: not something you set, something Directive 47
says, sitting next to the settings that change it.

<details markdown="1">
<summary>The tool surface, for contributors</summary>

### `get_data_egress`

Lists every destination, whether it is active under the current settings, and what is sent there.
Takes no arguments.

```json
{"type":"object","properties":{},"required":[],"additionalProperties":false}
```

The panel's disclosure rows and this tool read one list, so neither can drift from the other.

</details>
