---
title: Binding profiles
group: Acting on the game
nav_order: 156
---

<!--
  The how-to band. Authoring rules are in the comments on utilities.md and engineers.md.
-->
<details class="d47-band" open>
<summary>How to use it</summary>
<div class="d47-howto"><div class="d47-frame">
<p class="intro">Save Elite's bindings under a name, and put them back when the hardware on the desk changes.</p>
<section>
<h2><span class="num">1</span> Save the bindings you have.</h2>
<p class="say">Say "save these bindings as sim pit".</p>
<p class="expect">D47 says 'Saved your bindings as "sim pit".' and the name appears on the Saved binding profiles row in Settings › Acting on the game › Macros and switches.</p>
</section>
<section>
<h2><span class="num">2</span> Load them back.</h2>
<p class="say">Say "load the sim pit bindings".</p>
<p class="expect">With Elite closed, D47 says 'Loaded the "sim pit" bindings. Elite will use them when it next starts.'</p>
</section>
<section>
<h2><span class="num">3</span> With Elite running, tell it to look.</h2>
<p class="say">After the load, open Options, Controls in Elite and press Cancel.</p>
<p class="expect">D47 says 'Loaded the "sim pit" bindings. Open Options, Controls in Elite and press Cancel to use them.' Elite then flies with the loaded bindings.</p>
</section>
</div></div>
</details>

<details class="d47-band">
<summary>How it works</summary>
<div class="d47-eli5"><div class="d47-frame">
<p class="intro">A named copy of Elite's binding files.</p>
<section>
<h2><span class="num">1</span> A profile is a folder of copies.</h2>
<p class="body">Saving copies every StartPreset file in Elite's Bindings folder and every .binds file those files name into a folder of its own under data\binding-profiles. Loading copies them back.</p>
</section>
<section>
<h2><span class="num">2</span> Nothing is lost by loading.</h2>
<p class="body">Before a load writes anything, the set it replaces is saved as "before last load", so loading the wrong profile is undone by loading that one.</p>
</section>
<section>
<h2><span class="num">3</span> A running Elite reads them when Controls opens.</h2>
<p class="body">Elite does not watch the files. It reads them at start and when Options, Controls is opened, so a load while it runs takes effect once the Commander opens Controls and presses Cancel.</p>
</section>
</div></div>
</details>

## The details

Elite keeps its control bindings in
`%LOCALAPPDATA%\Frontier Developments\Elite Dangerous\Options\Bindings`. A `StartPreset.4.start`
file names the preset in use, one line each for general, ship, SRV and on-foot controls, and each
custom preset is a `.binds` file:

```text
Custom
Custom
Custom
Custom
```

The four lines can name different presets. D47 reads each action from the preset for its kind of
control: the landing gear from the ship preset, the SRV's lights from the SRV preset, the suit's
flashlight from the on-foot preset.

Elite reads these files when it starts and when Options, Controls is opened, and resets them when a
device it expects is missing.
A binding profile is a named copy of the set.

### Ask for it

> "save these bindings as sim pit"
> "load the sim pit bindings"
> "list my binding profiles"

Only "list my binding profiles" is answered without a language model. Saving and loading take a
name, so they go through the model.

### Save

Saving copies every `StartPreset*.start` file, and every `.binds` file in the Bindings folder that
one of them names, into `data\binding-profiles\<name>\`. Saving under a name that already exists
replaces that profile. A name is letters, digits, spaces, hyphens and underscores, up to forty
characters.

### Load

Loading copies the profile's files back into the Bindings folder, then removes any `StartPreset`
file the profile does not carry, so a higher-numbered one cannot outrank the profile's own. A
profile with no `StartPreset` file is refused.

Before it writes, the set being replaced is saved as **before last load**. Loading that profile
puts the previous bindings back.

### While Elite is running

Save and load work while Elite runs. Elite does not watch the files; it reads them at start and when
Options, Controls is opened. A load while it runs replies:

```text
Loaded the "sim pit" bindings. Open Options, Controls in Elite and press Cancel to use them.
```

Until the Commander does that, Elite keeps the bindings it loaded earlier.

### Saving, loading and deleting

**Settings › Acting on the game › Macros and switches**, row **Saved binding profiles**, saves, loads
and deletes profiles as well as voice. Type a name in the box and press **Save**; each saved profile
has a **Load** button and a **Delete** button. **Save** and **Load** show the reply on the row.
Deleting removes the copy under `data\`; Elite's own
files are not touched. There is no voice command for deleting.

D47 also copies the bindings by itself, when it starts and each time Elite changes them, and says
nothing when it does. It keeps the last five different copies. When the bindings match a copy it
already has, no new copy is made and that copy counts as the newest; otherwise a sixth copy removes
the oldest. Profiles you saved and **before last load** are never counted or removed.

Each copy is named by date and time, such as `automatic 2026-12-04 1830`. A second copy in the same
minute ends in ` 2`. A profile cannot be saved under a name of that form. The copies are listed after
your own profiles, newest first, on the row and in the answer to "list my binding profiles", and load
the same way:

> "load the automatic 2026-12-04 1830 bindings"

<details markdown="1">
<summary>The tool surface, for contributors</summary>

#### `list_binding_profiles`

Report the names of the Commander's saved binding profiles and the automatic copies.

```json
{"type":"object","properties":{},"required":[],"additionalProperties":false}
```

#### `save_binding_profile`

Save Elite's current control bindings under a name, replacing a profile of that name.

```json
{"type":"object","properties":{"name":{"type":"string","description":"What to call the profile: letters, digits, spaces, hyphens and underscores."}},"required":["name"],"additionalProperties":false}
```

#### `load_binding_profile`

Copy a saved binding profile back into Elite's bindings folder, keeping the set it replaces as
"before last load". Elite reads them when it
next starts, or when the Commander opens Options, Controls and presses Cancel.

```json
{"type":"object","properties":{"name":{"type":"string","description":"Which saved profile."}},"required":["name"],"additionalProperties":false}
```

</details>
