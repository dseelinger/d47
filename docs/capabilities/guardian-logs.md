---
title: Guardian logs
group: Knowledge
nav_order: 171
---

<details class="d47-band" open>
<summary>How to use it</summary>
<div class="d47-howto"><div class="d47-frame">
<p class="intro">Two steps to keep count of the Guardian logs Ram Tah asks for.</p>
<section>
<h2><span class="num">1</span> Tell D47 about each log it cannot tell for itself.</h2>
<p class="say">Name its category and number, such as Culture 12. A ruins scan that fits one log is marked for you.</p>
<p class="expect">D47 names the log and says how many of its category remain.</p>
<svg viewBox="0 0 880 176" role="img" aria-label="The ask row with a decoded log typed into it">
 <rect x="20" y="24" width="840" height="52" fill="var(--surface)" stroke="var(--accent)" stroke-width="2"/>
 <text x="44" y="57" font-size="17" fill="var(--text)">mark Guardian log Culture 12 as decoded</text>
 <text x="836" y="57" text-anchor="end" font-size="15" fill="var(--text-muted)">Ask</text>
 <text x="20" y="118" font-size="16" fill="var(--text-muted)">This one needs the language model.</text>
</svg>
</section>
<section>
<h2><span class="num">2</span> Ask how far you are.</h2>
<p class="say">Say "Ram Tah progress".</p>
<p class="expect">D47 says which of Ram Tah's missions is live, then how many logs of each category are decoded and left.</p>
<svg viewBox="0 0 880 176" role="img" aria-label="The ask row with a question typed into it">
 <rect x="20" y="24" width="840" height="52" fill="var(--surface)" stroke="var(--accent)" stroke-width="2"/>
 <text x="44" y="57" font-size="17" fill="var(--text)">Ram Tah progress</text>
 <text x="836" y="57" text-anchor="end" font-size="15" fill="var(--text-muted)">Ask</text>
 <text x="20" y="118" font-size="16" fill="var(--text-muted)">Or "how many Ram Tah logs are left". Neither needs AI.</text>
</svg>
</section>
</div></div>
</details>

<details class="d47-band">
<summary>How it works</summary>
<div class="d47-eli5"><div class="d47-frame">
<p class="intro">D47 reads the mission from the journal and keeps the list of logs you have decoded.</p>
<section>
<h2><span class="num">1</span> The journal says which mission is live.</h2>
<svg viewBox="0 0 880 150" role="img" aria-label="Ram Tah has two missions, one for ruins and one for structures">
 <rect x="20" y="24" width="400" height="90" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="220" y="62" text-anchor="middle" font-size="17" font-weight="800" fill="var(--text)">RUINS MISSION</text>
 <text x="220" y="92" text-anchor="middle" font-size="15" fill="var(--text-muted)">Mission_TheDead</text>
 <rect x="460" y="24" width="400" height="90" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="660" y="62" text-anchor="middle" font-size="17" font-weight="800" fill="var(--text)">LOGS MISSION</text>
 <text x="660" y="92" text-anchor="middle" font-size="15" fill="var(--text-muted)">Mission_TheDead_002</text>
</svg>
<p class="body">The ruins mission asks for the logs found at Guardian ruins. The logs mission asks for the ones found at Guardian structures.</p>
</section>
<section>
<h2><span class="num">2</span> A scan or your word marks a log.</h2>
<svg viewBox="0 0 880 128" role="img" aria-label="The journal does not name the log, so D47 works it out from the SRV or the Commander says it">
 <rect x="20" y="16" width="840" height="96" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="440" y="56" text-anchor="middle" font-size="16" fill="var(--text-muted)">The journal does not name the log an obelisk gives.</text>
 <text x="440" y="90" text-anchor="middle" font-size="18" font-weight="700" fill="var(--text)">At ruins, the items in your SRV can settle which it was.</text>
</svg>
<p class="body">Where more than one log fits, D47 names them and you say which. Marks are kept for each Commander on this PC. They stay when the mission ends and when D47 restarts.</p>
</section>
<section>
<h2><span class="num">3</span> Two categories are at both kinds of site.</h2>
<svg viewBox="0 0 880 150" role="img" aria-label="Language and Technology logs are at both ruins and structures">
 <rect x="20" y="24" width="840" height="90" fill="var(--surface)" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="440" y="62" text-anchor="middle" font-size="17" font-weight="800" fill="var(--text)">LANGUAGE AND TECHNOLOGY</text>
 <text x="440" y="92" text-anchor="middle" font-size="15" fill="var(--text-muted)">the live mission decides which is meant</text>
</svg>
<p class="body">With both missions live, or neither, D47 asks whether you mean the ruins log or the structure log, and marks nothing until you say.</p>
</section>
</div></div>
</details>

## The details

Ram Tah has two missions to decode Guardian logs. The ruins mission asks for the logs at Guardian
ruins, and the logs mission asks for the logs at Guardian structures. D47 reads which is live from
the mission board in the journal. The journal does not name the log an obelisk gives you, so D47
marks a ruins log where your SRV's items settle it, and counts the logs you mark.

| Where | Categories |
| --- | --- |
| Ruins | Biology, Culture, History, Language, Technology |
| Structures | Technology, Thargoid, Civil War, Body Protectorate, Language |

### Marked from an obelisk scan

When you scan an obelisk at Guardian ruins from the SRV, D47 looks at the logs the site gives and the
items in your SRV. If the scan gives you a pattern material, its category narrows the logs too. One log
left is marked decoded, and D47 says so:

```text
The ruins log History 8 is marked decoded. 20 History logs remain.
```

Where two or more fit, nothing is marked and D47 names up to three:

```text
That scan fits more than one ruins log: History 8 and Technology 7. Say which you decoded and I will mark it.
```

This does not need Ram Tah's mission to be live. It is the
[Decoded Guardian logs callout](callouts.md#guardian-log), so nothing is marked while that callout or
Speak without being asked is off. Guardian structure logs are not marked this way.

### Marking a log

> "mark Guardian log Culture 12 as decoded"

> "unmark Guardian log Culture 12"

These need the language model, since the category and the number are in the sentence.

```text
The ruins log Culture 12 is marked decoded. 19 Culture logs remain.
```

A category that only ruins or only structures have needs no more than that. For Language and
Technology, the live mission decides, or you say which: "structure log Technology 12". With both
missions live, or neither, and no word from you, D47 asks and marks nothing. A log that does not
exist is refused.

### Asking how far you are

> "Ram Tah progress"

> "how many Ram Tah logs are left"

The answer covers the live mission's logs. With both missions live, or neither, it covers ruins and
structures. Ask for ruins or structures by name to hear only those.

```text
Ram Tah's logs mission is live. Structures: 1 of 28 decoded, 27 left. Body Protectorate, 0 of 4 decoded, 4 left; Civil War, 1 of 5 decoded, 4 left; Language, 0 of 1 decoded, 1 left; Technology, 0 of 12 decoded, 12 left; Thargoid, 0 of 6 decoded, 6 left. Still to decode: Body Protectorate 25, Body Protectorate 26 and Body Protectorate 27, and 24 more.
```

Once you have marked a log, an answer about one kind of site names the first three still to decode
and counts the rest.

### Asking where the logs are

> "where are the logs I still need"

> "nearest site for History logs"

The answer names the three nearest sites that give at least one log you have not marked decoded,
with the distance from your system and how many such logs each gives. A site whose logs are all
decoded is left out. A structure also gets its latitude and longitude, since a body can hold a
second structure whose logs D47 does not have. Neither phrase needs AI.

```text
Nearest ruins with History logs you have not decoded. Synuefe XR-H d11-102, body 1 b, 368.4 light years: 5 logs. IC 2391 Sector YE-A d103, body B 1, 500 light years: 1 log. IC 2391 Sector ZE-A d101, body C 3, 534.9 light years: 4 logs.
```

With a mission live, only its kind of site is named. With both missions live, or neither, ruins and
structures are searched together. Naming Language or Technology then makes D47 ask whether you mean
the ruins logs or the structure logs.

### Asking what is at a site

> "what is at this site"

> "which logs are here"

The answer is for the Guardian site you last approached: the same sentences as the
[Guardian sites callout](callouts.md#guardian-site), with the mission and your marks as they are when you
ask. Neither phrase needs AI.

```text
Guardian structure, Turtle. Module blueprints, needs a Guardian Relic.
```

### The Guardian logs page {#page}

The Guardian logs ledger (Commander › Ledgers › Guardian logs) shows every log as a tile with the items it needs.
A ticked log is decoded. Tick or untick one here and it is the same mark you make by voice. The page is in the
window and on the headset's big panel.

**Ruins** and **Structures** are two sections, and the page opens on the one whose mission is live. Each has, from
the top:

- whether Ram Tah's mission is live, and how many logs are decoded and how many remain;
- **Last site approached**, with every log its obelisks give, so you can tick each one as you get it;
- **Nearest sites for what remains**, the five nearest sites that give a log you still need, with every such log;
- the logs of each category.

**Only what remains**, on the title line, hides the decoded logs of each category until you leave the page.

Last site approached comes from the journals D47 has read since it started, so it can be empty after a restart until you reach a
site again.

### Where the marks are kept

Marks are kept per Commander in `data\guardian-logs.json` on this PC. They stay when the mission is
handed in or abandoned, so they are there if you take it again.

<details markdown="1">
<summary>The tool surface, for contributors</summary>

#### `mark_guardian_log`

```json
{"type":"object","properties":{"category":{"type":"string","description":"The category of the log.","enum":["Biology","Culture","History","Language","Technology","Body Protectorate","Civil War","Thargoid"]},"decoded":{"type":"boolean","description":"False takes the mark off. Leave out to mark the log decoded."},"kind":{"type":"string","description":"Whether the log is from Guardian ruins or Guardian structures.","enum":["ruins","structures"]},"number":{"type":"integer","description":"The number of the log in its category."}},"required":["category","number"],"additionalProperties":false}
```

#### `guardian_log_progress`

```json
{"type":"object","properties":{"kind":{"type":"string","description":"Only the logs from Guardian ruins or Guardian structures.","enum":["ruins","structures"]}},"required":[],"additionalProperties":false}
```

#### `guardian_site`

```json
{"type":"object","properties":{},"required":[],"additionalProperties":false}
```

#### `guardian_logs_nearby`

```json
{"type":"object","properties":{"category":{"type":"string","description":"Only logs of this category.","enum":["Biology","Culture","History","Language","Technology","Body Protectorate","Civil War","Thargoid"]},"kind":{"type":"string","description":"Only the logs from Guardian ruins or Guardian structures.","enum":["ruins","structures"]}},"required":[],"additionalProperties":false}
```

</details>
