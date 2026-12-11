---
title: Powerplay
group: Knowledge
nav_order: 149
---

<details class="d47-band" open>
<summary>How to use it</summary>
<div class="d47-howto"><div class="d47-frame">
<p class="intro">Ask what a Powerplay rank gives, for your own Power or any other.</p>
<section>
<h2><span class="num">1</span> Ask about your next rank.</h2>
<p class="say">Say "what does my next Powerplay rank give me".</p>
<p class="expect">D47 answers from your pledge in the journal and the table of ranks.</p>
<svg viewBox="0 0 880 176" role="img" aria-label="The ask row with a question about the next Powerplay rank typed into it">
 <rect x="20" y="24" width="840" height="52" fill="var(--surface)" stroke="var(--accent)" stroke-width="2"/>
 <text x="44" y="57" font-size="17" fill="var(--text)">what does my next Powerplay rank give me</text>
 <text x="836" y="57" text-anchor="end" font-size="15" fill="var(--text-muted)">Ask</text>
 <text x="20" y="118" font-size="16" fill="var(--text-muted)">D47 answers from the pledge in your journal and the table of ranks.</text>
 <text x="20" y="152" font-size="16" fill="var(--text-muted)">It needs a Powerplay event in the journal; load the game once if it has none.</text>
</svg>
</section>
<section>
<h2><span class="num">2</span> Ask about another Power.</h2>
<p class="say">Say "what would Edmund Mahon give me".</p>
<p class="expect">You hear the perks and rebuy changes that Power gives at rank 100, up to three modules by name with the rest counted, and that every rank past 100 gives a full care package.</p>
<svg viewBox="0 0 880 176" role="img" aria-label="A question naming another Power">
 <rect x="20" y="24" width="840" height="52" fill="var(--surface)" stroke="var(--accent)" stroke-width="2"/>
 <text x="44" y="57" font-size="17" fill="var(--text)">what would Edmund Mahon give me</text>
 <text x="836" y="57" text-anchor="end" font-size="15" fill="var(--text-muted)">Ask</text>
 <text x="20" y="118" font-size="16" fill="var(--text-muted)">Without a rank, you hear what that Power gives at rank 100.</text>
 <text x="20" y="152" font-size="16" fill="var(--text-muted)">Modules: three named, the rest counted.</text>
</svg>
</section>
<section>
<h2><span class="num">3</span> Read your weekly assignments.</h2>
<p class="say">Open the Transactions tab on Elite's left panel, then say "read my Powerplay assignments".</p>
<p class="expect">D47 takes a picture of the screen and records each assignment. Later, "what are my powerplay assignments" says them with their progress.</p>
<svg viewBox="0 0 880 176" role="img" aria-label="A request to read the Powerplay assignments from the screen">
 <rect x="20" y="24" width="840" height="52" fill="var(--surface)" stroke="var(--accent)" stroke-width="2"/>
 <text x="44" y="57" font-size="17" fill="var(--text)">read my Powerplay assignments</text>
 <text x="836" y="57" text-anchor="end" font-size="15" fill="var(--text-muted)">Ask</text>
 <text x="20" y="118" font-size="16" fill="var(--text-muted)">It needs Let the model look at the screen on, and a model that reads pictures.</text>
 <text x="20" y="152" font-size="16" fill="var(--text-muted)">Ask again later in the week to update the progress.</text>
</svg>
</section>
<section>
<h2><span class="num">4</span> Ask what your Power needs.</h2>
<p class="say">Say "what are my powerplay orders".</p>
<p class="expect">You hear up to three orders, each as Defend, Contest, Acquire or Undermine with its system and the reason, and a count of the rest.</p>
<svg viewBox="0 0 880 176" role="img" aria-label="A question asking for the pledged Power's orders">
 <rect x="20" y="24" width="840" height="52" fill="var(--surface)" stroke="var(--accent)" stroke-width="2"/>
 <text x="44" y="57" font-size="17" fill="var(--text)">what are my powerplay orders</text>
 <text x="836" y="57" text-anchor="end" font-size="15" fill="var(--text-muted)">Ask</text>
 <text x="20" y="118" font-size="16" fill="var(--text-muted)">D47 fetches your Power's systems in the background once it knows where you are.</text>
 <text x="20" y="152" font-size="16" fill="var(--text-muted)">The answer comes from the last fetch and says when it was made.</text>
</svg>
</section>
<section>
<h2><span class="num">5</span> Take one order.</h2>
<p class="say">Say "take the order", or name a system from the list, as in "take the order in Lave".</p>
<p class="expect">D47 says the order's kind, system and reason. "what are my powerplay orders" then names it first as the one you have taken. "next order" takes the one ranked after it, and "drop the order" lets it go.</p>
<svg viewBox="0 0 880 176" role="img" aria-label="A request to take the top Powerplay order">
 <rect x="20" y="24" width="840" height="52" fill="var(--surface)" stroke="var(--accent)" stroke-width="2"/>
 <text x="44" y="57" font-size="17" fill="var(--text)">take the order</text>
 <text x="836" y="57" text-anchor="end" font-size="15" fill="var(--text-muted)">Ask</text>
 <text x="20" y="118" font-size="16" fill="var(--text-muted)">Without a system it takes the top-ranked order.</text>
 <text x="20" y="152" font-size="16" fill="var(--text-muted)">The order you take lasts until the next Powerplay cycle.</text>
</svg>
</section>
</div></div>
#### `get_powerplay_activities`

Reads what a Powerplay activity involves, or which activities count for a target, from the table of activities
and the Commander's location. It changes nothing and sends nothing off the machine.

```json
{"type":"object","properties":{"activity":{"type":"string","description":"One activity to ask about. Optional.","enum":["bounty-hunting","holoscreen-hacking","power-kills","retrieve-goods","scan-datalinks","sell-high-profit","sell-mined","sell-rares","transfer-classified-data","transfer-political-data","transfer-research-data","transport-commodities","upload-malware","aid-missions","flood-markets","scan-ships-wakes","exobiology-data","cartography-data","salvage","reboot-missions","commit-crimes","destroy-carrier-objects","kill-power-ships","shut-down-carrier-defences","disable-carrier-defences","disable-carrier-generators","hack-carrier-datalinks","hack-carrier-cargo-bays"]},"power":{"type":"string","description":"The Power to ask about. Defaults to the Power the Commander is pledged to.","enum":["Zemina Torval","Felicia Winters","Li Yong-Rui","Archon Delaine","Nakato Kaine","Jerome Archer","Denton Patreus","Pranav Antal","Yuri Grom","A. Lavigny-Duval","Edmund Mahon","Aisling Duval"]},"target":{"type":"string","description":"What the activities count towards. Defaults to where the Commander is.","enum":["Acquisition","AcquisitionConflict","Reinforcement","Undermining","StrongholdCarrier"]}},"required":[],"additionalProperties":false}
```

</details>

<details class="d47-band">
<summary>How it works</summary>
<div class="d47-eli5"><div class="d47-frame">
<p class="intro">One table of ranks, read three ways: what you hold, what is next, what is far off.</p>
<section>
<h2><span class="num">1</span> Merits are given only for your own Power.</h2>
<svg viewBox="0 0 880 176" role="img" aria-label="Merits to a rank are given for the pledged Power only">
 <rect x="20" y="20" width="840" height="112" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="440" y="62" text-anchor="middle" font-size="17" font-weight="800" fill="var(--text)">Your Power: "Rank 9, 1,708 merits away."</text>
 <text x="440" y="100" text-anchor="middle" font-size="16" fill="var(--text)">Another Power: the rank alone, because your merits count towards your own.</text>
</svg>
</section>
<section>
<h2><span class="num">2</span> Three modules are named and the rest counted.</h2>
<svg viewBox="0 0 880 176" role="img" aria-label="Three modules read out and the others counted">
 <rect x="20" y="20" width="840" height="112" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="440" y="62" text-anchor="middle" font-size="17" font-weight="800" fill="var(--text)">Modules unlocked: A, B, C and 4 more.</text>
 <text x="440" y="100" text-anchor="middle" font-size="16" fill="var(--text)">The rest is a count, not a list.</text>
</svg>
<p class="body">A rank with more than three modules names the first three and counts the rest, as in <code>Modules unlocked: A, B, C and 4 more.</code></p>
</section>
</div></div>
#### `get_powerplay_activities`

Reads what a Powerplay activity involves, or which activities count for a target, from the table of activities
and the Commander's location. It changes nothing and sends nothing off the machine.

```json
{"type":"object","properties":{"activity":{"type":"string","description":"One activity to ask about. Optional.","enum":["bounty-hunting","holoscreen-hacking","power-kills","retrieve-goods","scan-datalinks","sell-high-profit","sell-mined","sell-rares","transfer-classified-data","transfer-political-data","transfer-research-data","transport-commodities","upload-malware","aid-missions","flood-markets","scan-ships-wakes","exobiology-data","cartography-data","salvage","reboot-missions","commit-crimes","destroy-carrier-objects","kill-power-ships","shut-down-carrier-defences","disable-carrier-defences","disable-carrier-generators","hack-carrier-datalinks","hack-carrier-cargo-bays"]},"target":{"type":"string","description":"What the activities count towards. Defaults to where the Commander is.","enum":["Acquisition","AcquisitionConflict","Reinforcement","Undermining","StrongholdCarrier"]},"power":{"type":"string","description":"The Power to ask about. Defaults to the Power the Commander is pledged to.","enum":["Zemina Torval","Felicia Winters","Li Yong-Rui","Archon Delaine","Nakato Kaine","Jerome Archer","Denton Patreus","Pranav Antal","Yuri Grom","A. Lavigny-Duval","Edmund Mahon","Aisling Duval"]}},"required":[],"additionalProperties":false}
```

</details>

<div class="d47-eli5"><div class="d47-frame">
<div class="next">
<div class="next-title">Where to go next</div>
<div class="cards">
<a class="card" href="galaxy.html"><span class="ct">Galaxy search →</span><span class="cd">Ask how to get a Powerplay module.</span></a>
<a class="card" href="goals.html"><span class="ct">Goals →</span><span class="cd">Track a Powerplay rank as a goal.</span></a>
</div>
</div>
</div></div>

## The details

What a Powerplay rank gives, read from the table of ranks. Part of every run once a game is loaded.

### Ask for it

> "what does my next Powerplay rank give me"
> "what would Mahon give me"

```text
Rank 8 with Li Yong-Rui. In Li Yong-Rui's territory your rebuy is 40% lower. Rank 9, 1,708 merits away, gives a mini care package. The next perk is at rank 11, 17,708 merits away: 33% off rebuy when a rival Power's ship kills you outside Li Yong-Rui's territory. The first module is the Pack-Hound Missile Rack at rank 34, 201,708 merits away.
```

Perks and rebuy reductions are said at their value at that rank. Say a rank from 1 to 100 to hear that rank
instead of the current one; anything else is refused. Merits to a rank are given only for your own Power and
only once D47 has read your merits. With no pledge and no Power named, the answer asks for a
Power. At rank 100 it says every further rank gives a full care package.

### Ask what counts

> "what counts here for my power"
> "what can I do for my power here"

With no target, the target is where you are: reinforcement in your Power's system, undermining in a rival's,
acquisition in an unoccupied one. Name an activity to hear what it involves in each target and whether your
Power favours it. In a rival's system the answer adds the activities that rival is weak to, which are open
against that Power only. In an unoccupied system it says acquisition counts only in range of one of your
Power's Fortified or Stronghold systems, and that D47 has not checked the range. In a rival's Stronghold
system it states which activities count against the carrier. A row the table marks unconfirmed is said as
reported, not confirmed. Acquisition in conflict is listed only when you ask for it, and needs a system in
conflict, which D47 does not detect. Three activities are named aloud and the rest counted.

### Read your weekly assignments

> "read my Powerplay assignments"
> "what are my powerplay assignments"

The journal records nothing about the week's assignments, so D47 reads them from the screen. Open the
Transactions tab on Elite's left panel, where Elite lists Powerplay Assignments, and ask D47 to read them.
It takes the same picture as [Look at the screen](screen.md), under the same setting, Let the model look at
the screen, and the model records each row as fixed fields: the activity from the table, the kind of system or
a system name, and progress of target. A system name is kept only when the galaxy search matches it exactly,
and is kept in the galaxy's spelling; nothing else read from the picture is kept. Reading again replaces each row, so a
second reading updates the progress. You must be pledged to a Power. "what are my powerplay assignments" is
answered without the model: three assignments are named with their place and progress, the rest counted,
and it says when they were read. Assignments from an earlier cycle are not said. D47 knows progress only as
last read, so it does not say when an assignment is complete.

When a system is named, D47 also looks up the system's controlling Power and Powerplay state when it records
the row, and keeps them with the time they were read. Your Power's handler then explains the assignments aloud
once, 15 seconds after the last row is recorded ([Powerplay handler](callouts.md#powerplay-handler)): what
each involves, where it counts and why. After a reading the model answers with the number of rows recorded and
nothing else, because the handler gives the account. Turn it off with the Powerplay handler row.

### Ask for your Power's orders

> "what are my powerplay orders"
> "what does my power need"

Once D47 knows your pledged Power and the system you are in, it fetches three lists from spansh.co.uk in the
background: your Power's 100 most undermined systems reported this cycle, the unoccupied systems your Power is acquiring
within 100 ly of where you are reported this cycle, and up to 100 systems other Powers control within 100 ly of
where you are reported this cycle, nearest first. A failure of any of the three is a failed fetch. It fetches them again at the start of each Powerplay cycle, an hour after the
last fetch once you have changed system, and half an hour after a fetch that failed. It ranks the orders from
those lists and from your own reading of the system you are in, which replaces an older listed record: Defend
where undermining leads reinforcement, Contest where another Power also has progress, Acquire where your Power
has progress alone, Undermine where another Power controls the system and its control progress is above zero. An
Undermine order names the controlling Power and says, "At these figures", about how many control points of undermining
drop the system a tier at the cycle end, or take it from that Power when it is Exploited; Undermine orders rank last,
fewest points first. A Defend order with a control progress also says where the system ends the cycle: "At these figures" it
falls a tier, or stays, with the control points of reinforcement or undermining that change it, rounded up to two figures.
That holds only at the figures read, and later merits change it. Systems that fall rank first among Defend orders.
A Contest or Acquire order states conflict progress as a whole percentage, rounded down, and a figure past 100% is said
as it is. Conflict progress is read only in Unoccupied systems, one figure for each Power, and it carries across the cycle
end unchanged. "At these figures" a Power at 100% or more takes the system as Exploited at the cycle end, and with no Power
at 100% the system stays Unoccupied and the progress carries on. With two Powers at 100% or more, or a tie at the top, d47
states the figures and says nothing about the cycle end. That holds only at the figures read, and later merits change it.
An Acquire order whose Power is alone at 100% or more ranks last among Acquire orders.
Records from before this cycle give no order. Three orders are named aloud with their
reason and the rest counted; the model reads them all, with the distance from the system the search was
centred on where it is known. After a failed fetch the answer gives the reason, then the orders from the
older lists and when they were fetched. Asking never starts a fetch.

### Take one order

> "take the order"
> "take the order in Lave"
> "next order"
> "drop the order"

You choose the order you work; D47 never chooses it for you. "take the order" takes the top-ranked order and
"take the order in Lave" takes the order in that system, for each system the orders name. Asking for a system
with no order says so and changes nothing. "next order" takes the order ranked after the one taken, the first
after the last, and the top order when none is taken. "drop the order" lets it go. Taking says the order's kind,
system and reason. These are the Commander's own decisions: the model is refused them. Your choice is kept in
`data\powerplay-order.json` and is still taken after a restart. It ends with the Powerplay cycle, and it is
not taken if your pledge is to another Power; the record stays in the file until the next take or drop. An
order taken that has dropped out of the ranking stays taken, and "what are my powerplay orders" says it is
not among the current orders. That answer names the order taken first.

When you take an order, your Power's handler briefs it over comms, in a manner set by your Power
([Powerplay handler](callouts.md#powerplay-handler)). Turn it off with the Powerplay handler row.

### See it on the panel

The Powerplay sub-tab under Commander, after BGS, shows the same state and offers the same three actions. Its
ORDERS section shows the orders in rank order with Kind, System, Distance, Reason and Data age, the order taken
above them, and a TAKE tile on each row; TAKE THE TOP ORDER, NEXT ORDER and DROP THE ORDER do what the phrases do,
as you. Its ASSIGNMENTS section shows the rows D47 last read with their progress. Nothing on the page fetches
the lists or reads the screen: it shows what D47 holds and says when it was fetched or read. The big panel has
the same page, with the table paged after 25 rows and Data age left out until you add it with COLUMNS.

<details markdown="1">
<summary>The tool surface, for contributors</summary>

#### `get_powerplay_rewards`

Reads what a Power's rank gives: the perks held, the modules unlocked, the next rank, the next perk and the
next module. It changes nothing and sends nothing off the machine.

```json
{"type":"object","properties":{"power":{"type":"string","description":"The Power to ask about. Defaults to the Power the Commander is pledged to.","enum":["Zemina Torval","Felicia Winters","Li Yong-Rui","Archon Delaine","Nakato Kaine","Jerome Archer","Denton Patreus","Pranav Antal","Yuri Grom","A. Lavigny-Duval","Edmund Mahon","Aisling Duval"]},"rank":{"type":"integer","description":"A rank from 1 to 100. Defaults to the Commander\u0027s rank for their own Power, and to 100 for any other."}},"required":[],"additionalProperties":false}
```

#### `get_powerplay_activities`

Reads what a Powerplay activity involves, or which activities count for a target, from the table of activities
and the Commander's location. It changes nothing and sends nothing off the machine.

```json
{"type":"object","properties":{"activity":{"type":"string","description":"One activity to ask about. Optional.","enum":["bounty-hunting","holoscreen-hacking","power-kills","retrieve-goods","scan-datalinks","sell-high-profit","sell-mined","sell-rares","transfer-classified-data","transfer-political-data","transfer-research-data","transport-commodities","upload-malware","aid-missions","flood-markets","scan-ships-wakes","exobiology-data","cartography-data","salvage","reboot-missions","commit-crimes","destroy-carrier-objects","kill-power-ships","shut-down-carrier-defences","disable-carrier-defences","disable-carrier-generators","hack-carrier-datalinks","hack-carrier-cargo-bays"]},"target":{"type":"string","description":"What the activities count towards. Defaults to where the Commander is.","enum":["Acquisition","AcquisitionConflict","Reinforcement","Undermining","StrongholdCarrier"]},"power":{"type":"string","description":"The Power to ask about. Defaults to the Power the Commander is pledged to.","enum":["Zemina Torval","Felicia Winters","Li Yong-Rui","Archon Delaine","Nakato Kaine","Jerome Archer","Denton Patreus","Pranav Antal","Yuri Grom","A. Lavigny-Duval","Edmund Mahon","Aisling Duval"]}},"required":[],"additionalProperties":false}
```

#### `get_powerplay_activities`

Reads what a Powerplay activity involves, or which activities count for a target, from the table of activities
and the Commander's location. It changes nothing and sends nothing off the machine.

```json
{"type":"object","properties":{"activity":{"type":"string","description":"One activity to ask about. Optional.","enum":["bounty-hunting","holoscreen-hacking","power-kills","retrieve-goods","scan-datalinks","sell-high-profit","sell-mined","sell-rares","transfer-classified-data","transfer-political-data","transfer-research-data","transport-commodities","upload-malware","aid-missions","flood-markets","scan-ships-wakes","exobiology-data","cartography-data","salvage","reboot-missions","commit-crimes","destroy-carrier-objects","kill-power-ships","shut-down-carrier-defences","disable-carrier-defences","disable-carrier-generators","hack-carrier-datalinks","hack-carrier-cargo-bays"]},"target":{"type":"string","description":"What the activities count towards. Defaults to where the Commander is.","enum":["Acquisition","AcquisitionConflict","Reinforcement","Undermining","StrongholdCarrier"]},"power":{"type":"string","description":"The Power to ask about. Defaults to the Power the Commander is pledged to.","enum":["Zemina Torval","Felicia Winters","Li Yong-Rui","Archon Delaine","Nakato Kaine","Jerome Archer","Denton Patreus","Pranav Antal","Yuri Grom","A. Lavigny-Duval","Edmund Mahon","Aisling Duval"]}},"required":[],"additionalProperties":false}
```

#### `read_powerplay_assignments`

Takes the picture `look_at_screen` takes, under Let the model look at the screen, and returns it to the model
with instructions to find the Powerplay Assignments list and record each row with `record_powerplay_assignment`,
or to record nothing and say so where the list is not in the picture. The picture goes where `look_at_screen`
sends it. Not offered to a model that does not read pictures.

```json
{"type":"object","properties":{},"required":[],"additionalProperties":false}
```

#### `record_powerplay_assignment`

Stores one row for the pledged Commander and this cycle in `data\powerplay-assignments.json`, replacing that
row. A system is kept only when the galaxy search matches it exactly, and in the galaxy's spelling. Nothing
else read from the picture is stored.

```json
{"type":"object","properties":{"activity":{"type":"string","description":"The activity, or other where none fits. bounty-hunting is Bounty hunting; holoscreen-hacking is Holoscreen hacking; power-kills is Power kills; retrieve-goods is Retrieve goods; scan-datalinks is Scan datalinks; sell-high-profit is Sell high-profit goods; sell-mined is Sell mined commodities; sell-rares is Sell rare goods; transfer-classified-data is Transfer classified data; transfer-political-data is Transfer political data; transfer-research-data is Transfer research data; transport-commodities is Transport power commodities; upload-malware is Upload malware; aid-missions is Aid missions; flood-markets is Flood markets; scan-ships-wakes is Scan ships and wakes; exobiology-data is Sell exobiology data; cartography-data is Sell cartography data; salvage is Salvage; reboot-missions is Reboot missions; commit-crimes is Commit crimes; destroy-carrier-objects is Destroy carrier objects; kill-power-ships is Kill Power ships around the carrier; shut-down-carrier-defences is Shut down carrier defences; disable-carrier-defences is Disable carrier defences; disable-carrier-generators is Disable carrier generators; hack-carrier-datalinks is Hack carrier datalinks; hack-carrier-cargo-bays is Hack carrier cargo bays. Elite\u0027s \u0022Distribute Power malware\u0022 is upload-malware and \u0022Salvage cargo\u0022 is salvage.","enum":["bounty-hunting","holoscreen-hacking","power-kills","retrieve-goods","scan-datalinks","sell-high-profit","sell-mined","sell-rares","transfer-classified-data","transfer-political-data","transfer-research-data","transport-commodities","upload-malware","aid-missions","flood-markets","scan-ships-wakes","exobiology-data","cartography-data","salvage","reboot-missions","commit-crimes","destroy-carrier-objects","kill-power-ships","shut-down-carrier-defences","disable-carrier-defences","disable-carrier-generators","hack-carrier-datalinks","hack-carrier-cargo-bays","other"]},"progress":{"type":"integer","description":"The number done so far: the figure before the slash."},"row":{"type":"integer","description":"The row\u0027s position in the list, from 1 at the top to 5."},"system":{"type":"string","description":"The system the row names. Optional."},"system_type":{"type":"string","description":"The kind of system the row names, as in \u0022in reinforcement systems\u0022. Optional.","enum":["Reinforcement","Acquisition","Undermining"]},"target":{"type":"integer","description":"The number to reach: the figure after the slash."}},"required":["activity","progress","row","target"],"additionalProperties":false}
```

#### `get_powerplay_assignments`

Reads the rows recorded for this cycle. It changes nothing and sends nothing off the machine.

```json
{"type":"object","properties":{},"required":[],"additionalProperties":false}
```

#### `get_powerplay_orders`

Reads the orders ranked from the last background fetch of the pledged Power's systems. It changes nothing
and starts no fetch. Its content ends with the limits of the lists: the Power's 100 most undermined systems reported this cycle, and
the unoccupied systems it is acquiring and the systems other Powers control within 100 ly of where the search
was centred, reported this cycle.

```json
{"type":"object","properties":{},"required":[],"additionalProperties":false}
```

#### `take_powerplay_order`

Stores the order taken for the pledged Commander and this cycle in `data\powerplay-order.json`, replacing the
one taken before. It is refused to the model. Sends nothing off the machine.

```json
{"type":"object","properties":{"system":{"type":"string","description":"The star system of the order; leave out to take the top-ranked order."}},"required":[],"additionalProperties":false}
```

#### `next_powerplay_order`

Takes the order ranked after the one taken, and the top order when none is taken. It is refused to the model.
Sends nothing off the machine.

```json
{"type":"object","properties":{},"required":[],"additionalProperties":false}
```

#### `drop_powerplay_order`

Removes the order taken from `data\powerplay-order.json`. It is refused to the model.

```json
{"type":"object","properties":{},"required":[],"additionalProperties":false}
```

</details>
