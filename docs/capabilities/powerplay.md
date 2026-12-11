---
title: Powerplay ranks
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

</details>
