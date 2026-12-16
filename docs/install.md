---
title: Installing
group: General help
nav_order: 1
---

<!--
  The ELI5 band. Editing rules, both about kramdown rather than taste: no blank lines inside
  this block, and never indent a line by four spaces or more — either can end the raw HTML
  span early and leave half a diagram rendered as text. The site needs Ruby to build, which
  is not available here, so a mistake shows up published rather than locally.

  Colours are the nine Palette roles and nothing else — see .d47-eli5 in assets/main.scss.
-->
<div class="d47-eli5"><div class="d47-frame">
<p class="intro">Download it, check it, run it. No administrator. Nothing to install first.</p>
<section>
<h2><span class="num">1</span> Two ways to get it. Same result.</h2>
<svg viewBox="0 0 880 240" role="img" aria-label="The installer and the portable zip both produce one folder">
 <rect x="20" y="26" width="255" height="84" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="147" y="62" text-anchor="middle" font-size="17" font-weight="700" fill="var(--text)">d47-setup-….exe</text>
 <text x="147" y="86" text-anchor="middle" font-size="14" fill="var(--text-muted)">it puts itself away</text>
 <rect x="20" y="130" width="255" height="84" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="147" y="166" text-anchor="middle" font-size="17" font-weight="700" fill="var(--text)">d47.zip</text>
 <text x="147" y="190" text-anchor="middle" font-size="14" fill="var(--text-muted)">you unpack it yourself</text>
 <path d="M288 68 L404 102" fill="none" stroke="var(--accent-muted)" stroke-width="3" stroke-linecap="butt"/>
 <polygon points="418,106 400,96 396,110" fill="var(--accent-muted)"/>
 <path d="M288 172 L404 138" fill="none" stroke="var(--accent-muted)" stroke-width="3" stroke-linecap="butt"/>
 <polygon points="418,134 396,130 400,144" fill="var(--accent-muted)"/>
 <rect x="440" y="52" width="300" height="136" fill="var(--surface)" stroke="var(--accent)" stroke-width="2"/>
 <text x="590" y="104" text-anchor="middle" font-size="20" font-weight="700" fill="var(--text)">ONE FOLDER</text>
 <text x="590" y="134" text-anchor="middle" font-size="14" fill="var(--text-muted)">that you can pick up and move</text>
 <text x="590" y="160" text-anchor="middle" font-size="14" fill="var(--text-muted)">wherever you like</text>
 <text x="440" y="230" text-anchor="middle" font-size="14" fill="var(--text-muted)">Not into Program Files — somewhere you own, so it never needs to ask for permission.</text>
</svg>
<p class="body">The installer puts itself in your user folder. The zip you unpack into a folder you own. Neither needs administrator rights.</p>
</section>
<section>
<h2><span class="num">2</span> Check it is really ours.</h2>
<svg viewBox="0 0 880 262" role="img" aria-label="Compare the downloaded file's fingerprint against the published one">
 <rect x="20" y="34" width="230" height="106" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <rect x="112" y="52" width="46" height="54" fill="var(--surface-alt)" stroke="var(--accent)" stroke-width="2"/>
 <text x="135" y="128" text-anchor="middle" font-size="15" font-weight="700" fill="var(--text)">WHAT YOU GOT</text>
 <text x="300" y="76" text-anchor="middle" font-size="14" fill="var(--text-muted)">Get-FileHash</text>
 <line x1="266" y1="92" x2="320" y2="92" stroke="var(--accent-muted)" stroke-width="3" stroke-linecap="butt"/>
 <polygon points="334,92 318,84 318,100" fill="var(--accent-muted)"/>
 <rect x="348" y="34" width="200" height="106" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <line x1="378" y1="66" x2="518" y2="66" stroke="var(--accent)" stroke-width="4" stroke-linecap="butt"/>
 <line x1="378" y1="82" x2="486" y2="82" stroke="var(--accent)" stroke-width="4" stroke-linecap="butt"/>
 <text x="448" y="128" text-anchor="middle" font-size="15" font-weight="700" fill="var(--text)">A FINGERPRINT</text>
 <text x="598" y="76" text-anchor="middle" font-size="14" fill="var(--text-muted)">compare</text>
 <line x1="564" y1="92" x2="618" y2="92" stroke="var(--accent-muted)" stroke-width="3" stroke-linecap="butt"/>
 <polygon points="632,92 616,84 616,100" fill="var(--accent-muted)"/>
 <rect x="646" y="34" width="214" height="106" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <line x1="678" y1="66" x2="828" y2="66" stroke="var(--accent-muted)" stroke-width="4" stroke-linecap="butt"/>
 <line x1="678" y1="82" x2="796" y2="82" stroke="var(--accent-muted)" stroke-width="4" stroke-linecap="butt"/>
 <text x="753" y="128" text-anchor="middle" font-size="15" font-weight="700" fill="var(--text)">THE PUBLISHED ONE</text>
 <rect x="150" y="172" width="260" height="52" fill="var(--surface)" stroke="var(--accent)" stroke-width="2"/>
 <text x="280" y="204" text-anchor="middle" font-size="16" font-weight="700" fill="var(--accent)">SAME — run it</text>
 <rect x="470" y="172" width="260" height="52" fill="var(--surface)" stroke="var(--danger)" stroke-width="2"/>
 <text x="600" y="204" text-anchor="middle" font-size="16" font-weight="700" fill="var(--danger)">DIFFERENT — do not</text>
 <text x="440" y="252" text-anchor="middle" font-size="14" fill="var(--text-muted)">Builds are unsigned, so Windows will warn you. This is how you check instead of trusting.</text>
</svg>
<p class="body">Each download has a published checksum. Compare it with <code>Get-FileHash</code> before you run the file.</p>
</section>
<section>
<h2><span class="num">3</span> What ends up in the folder.</h2>
<svg viewBox="0 0 880 316" role="img" aria-label="The folder holds the executable, its runtimes folder, and a data folder">
 <rect x="40" y="16" width="800" height="268" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="96" y="66" font-size="19" font-weight="700" fill="var(--accent)">d47.exe</text>
 <text x="96" y="106" font-size="19" font-weight="700" fill="var(--accent)">runtimes\</text>
 <text x="96" y="154" font-size="19" font-weight="700" fill="var(--accent)">data\</text>
 <text x="130" y="188" font-size="15" fill="var(--text-muted)">settings.json</text>
 <text x="130" y="216" font-size="15" fill="var(--text-muted)">secrets.json</text>
 <text x="130" y="244" font-size="15" fill="var(--text-muted)">models\</text>
 <text x="130" y="270" font-size="15" fill="var(--text-muted)">logs\</text>
 <path d="M420 48 h16 v66 h-16" fill="none" stroke="var(--danger)" stroke-width="2.5"/>
 <text x="452" y="76" font-size="16" font-weight="700" fill="var(--danger)">keep these two together</text>
 <text x="452" y="100" font-size="14" fill="var(--text-muted)">apart, it starts — but cannot hear you</text>
 <path d="M420 136 h16 v140 h-16" fill="none" stroke="var(--accent)" stroke-width="2.5"/>
 <text x="452" y="198" font-size="16" font-weight="700" fill="var(--accent)">everything it writes</text>
 <text x="452" y="222" font-size="14" fill="var(--text-muted)">your settings, your keys, your logs</text>
 <text x="452" y="246" font-size="14" fill="var(--text-muted)">move the folder and all of it moves</text>
 <text x="440" y="308" text-anchor="middle" font-size="14" fill="var(--text-muted)">Never your Windows profile. Everything is here, beside the program.</text>
</svg>
<p class="body">The program, its speech libraries and the <code>data</code> folder sit together. Move the folder and everything moves.</p>
</section>
<section>
<h2><span class="num">4</span> Updating itself.</h2>
<svg viewBox="0 0 880 232" role="img" aria-label="D47 tells you, you press the button, it verifies and swaps">
 <rect x="20" y="34" width="195" height="112" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="117" y="82" text-anchor="middle" font-size="16" font-weight="700" fill="var(--text)">IT TELLS YOU</text>
 <text x="117" y="108" text-anchor="middle" font-size="14" fill="var(--text-muted)">a banner appears</text>
 <polygon points="226,80 240,90 226,100" fill="var(--accent-muted)"/>
 <rect x="252" y="34" width="195" height="112" fill="var(--surface)" stroke="var(--accent)" stroke-width="2"/>
 <text x="349" y="82" text-anchor="middle" font-size="16" font-weight="700" fill="var(--text)">YOU PRESS IT</text>
 <text x="349" y="108" text-anchor="middle" font-size="14" fill="var(--text-muted)">nothing moves before this</text>
 <polygon points="458,80 472,90 458,100" fill="var(--accent-muted)"/>
 <rect x="484" y="34" width="175" height="112" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="571" y="82" text-anchor="middle" font-size="16" font-weight="700" fill="var(--text)">IT CHECKS</text>
 <text x="571" y="108" text-anchor="middle" font-size="14" fill="var(--text-muted)">the fingerprint again</text>
 <polygon points="670,80 684,90 670,100" fill="var(--accent-muted)"/>
 <rect x="696" y="34" width="164" height="112" fill="var(--surface)" stroke="var(--border)" stroke-width="2"/>
 <text x="778" y="82" text-anchor="middle" font-size="16" font-weight="700" fill="var(--text)">IT SWAPS</text>
 <text x="778" y="108" text-anchor="middle" font-size="14" fill="var(--text-muted)">and restarts</text>
 <text x="440" y="186" text-anchor="middle" font-size="15" font-weight="700" fill="var(--accent)">If any step fails, it puts everything back.</text>
 <text x="440" y="212" text-anchor="middle" font-size="14" fill="var(--text-muted)">You never end up with half an update.</text>
</svg>
<p class="body">The banner offers the update, you press it, and the download is checked against the published fingerprint: <code>ArchiveAsset = "d47.zip"</code> in <code>UpdateChecker</code>.</p>
</section>
</div></div>

## The details

Download the installer — **`d47-setup-X.Y.Z.exe`**, with the current version in place of X.Y.Z — from the
[latest release](https://github.com/dseelinger/d47/releases/latest) and run it. The version is in
the filename on purpose, so a folder with several of them in it still tells you which is which. There is no
runtime prerequisite, and it never asks for administrator rights.

It installs for your account only, into `%LOCALAPPDATA%\Programs\d47`, and appears in
Add/Remove Programs like anything else. Running a newer installer upgrades the existing
install in place rather than leaving two copies behind.

### The portable zip

`d47.zip` is published beside the installer for anyone who would rather not install: unpack
it into a folder you own — **not** `Program Files`, which D47 could not write to without
elevation it never asks for — and run `d47.exe`.

Either way the layout is the same: one executable, a `runtimes` folder of speech-recognition
native libraries beside it, and the `ships`, `portraits`, `codex-placeholders` and `voices` folders
of pictures and voice clips the build ships. The executable is a self-contained publish, with
the .NET runtime and every managed dependency inside it; the natives sit beside it as plain
files because that is where their loader looks. **Keep them together** — `d47.exe` without
its `runtimes` folder starts fine but cannot transcribe a word.

What you can rely on, installed or portable:

- No .NET runtime needs to be installed first.
- No elevation, ever.
- Everything D47 writes lives in a `data` folder beside the executable, except one optional Start
  Menu shortcut. Move the whole folder, and the program, your settings and your secrets all move
  together.

### Uninstalling

Uninstall from Add/Remove Programs. It removes the program and asks — once — whether to
delete your `data` folder as well. Answering no keeps your settings, your saved keys and any
speech models you downloaded, so a later install picks up where you left off. The default is
to keep them.

### Verifying the download

**Code signing is pending.** Directive 47 has applied to the
[SignPath Foundation](https://signpath.org/), which grants free code signing certificates to
open-source projects, with the signing itself run by [SignPath.io](https://about.signpath.io/).
Once that is granted and wired into the release pipeline, releases will be signed and Windows
will show a publisher name instead of an unknown one. **It is not granted yet**, so everything
below describes how things stand today.

Builds are unsigned, so Windows SmartScreen will likely warn — on the installer as readily as
on the executable. Rather than ask you to trust that, every release publishes a SHA-256
beside each download, and each release is scanned with Microsoft Defender before it is published. Compare whichever you took:

```powershell
Get-FileHash .\d47-setup-X.Y.Z.exe -Algorithm SHA256
```

Match the result against the `.sha256` file published beside it in the same release — or `d47.zip.sha256`
if you took the zip. If it differs, do not run or unpack the file.

Releases also carry a build provenance attestation for the zip and the installer, made by the
release workflow. `gh attestation verify <file> --repo dseelinger/d47` checks a download against it.

A release can also be rebuilt from its tag and compared with what was published. This needs git and
the .NET SDK version in `global.json`. From a clone, run `tools\verify-release.ps1 -Version X.Y.Z`.
The build maps the drive letter `B:` while it runs. Releases built before this report that they
cannot be compared.

### Where things are written

Everything is under `data`, beside the executable:

```text
d47.exe
runtimes\
  win-x64\             speech-recognition natives — shipped with the build, not downloaded
  vulkan\win-x64\      the Vulkan build of the speech-recognition library
  crispasr\win-x64\    the CPU build of CrispASR, a speech-recognition library
data\
  settings.json        plain JSON, hand-editable
  secrets.json         API keys, DPAPI-encrypted for your Windows account only
  models\              speech models, and the Kokoro and Chatterbox voices — only if you chose one
  logs\
    d47-20260812.log     human-readable
```

### Finding it again

The installer adds a Start Menu entry, and an optional desktop shortcut that is unchecked by default, so this section is mostly for the portable zip.

Either way D47 is just the folder it lives in — the exe, its `runtimes` libraries, and
everything it writes in `data/` beside them. Copy that folder
and the whole thing, program and state, comes with it; move only `d47.exe` and it leaves its
ears behind.

The cost of that is a program you can only reach by remembering where you left it, so the
first run offers to add a Start Menu entry — unless the installer already made one, in which
case it stays quiet. It is one shortcut, for your account only, needs
no elevation, and you can delete it like any other. Decline it and you will not be asked
again; **Add to Start Menu** under Settings › Privacy and this install › Updates and install is there if you change your mind.

The shortcut points at the file rather than at a copy of it, so an in-place update leaves it
pointing at the new build — the same reason a pinned taskbar icon keeps working.

Only one D47 runs at a time. Starting a second one raises the copy you already have instead,
whichever version that is: two copies would mean two journal readers, two microphones and two
writers over one `data/` folder.

### Update checks

On startup, D47 asks GitHub's public releases API for the latest tag and compares it against
its own version. If a newer build exists, a banner offers **Update now**.

**Update now** downloads that release's `d47.zip`, checks it against the `d47.zip.sha256`
published beside it, and puts each file it contains where the running one is, renaming what it replaces to `.old` rather than
overwriting it, then starts the new build. The `.old` files are deleted the next time D47
starts, and a failure part-way puts everything back; you never end up with half an update. If
any step fails — no build attached, the download did not finish, the checksum did not match,
the archive was not a d47 build, or the folder D47 lives in needs elevation to write — it says
which, and opens the release page so you can do it by hand.

Nothing is downloaded unless you press the button, and D47 will only fetch a URL that is an
asset on a release of this repository.

Offline or GitHub unreachable is treated as "no update" — startup never waits on the check and
never fails because of it.

### Downloads and stored keys

Out of the box D47 makes three kinds of outbound request of its own, besides the speech model
download below:

- **The update check** described above. Turn off **Check for updates at startup** in Settings › Privacy and this install › Updates and
  install, and D47 makes that request only when you press Check for updates there. Pressing **Update now** on the banner adds one more: downloading that release
  from GitHub, which happens only when you press it.
- **The model list refresh.** **Fetch model updates** is on by default and refreshes the list of
  language models at startup and every 24 hours.
- **The spoken voice.** The default voice, Edge Neural, sends each spoken line to Microsoft. Choose
  another voice, or *None*, in Settings › Providers › Speech synthesis, to change that.

**A speech model download** happens once. D47 ships with the Cohere Nano model selected and
fetches it from `huggingface.co` on first run, about 481 MB. On a processor without AVX2 and FMA it
is the Base English model, about 142 MB. Choosing a different one fetches that instead. Once it is on disk, transcription runs on this machine. Set the speech model to
`none` if you would rather it fetched nothing.

`secrets.json` is encrypted with Windows DPAPI scoped to your user account. Copying it to
another machine or another account leaves it undecryptable, and D47 treats an unreadable
secret as that capability being switched off rather than as an error.

<div class="d47-eli5"><div class="d47-frame">
<div class="next">
<div class="next-title">Where to go next</div>
<div class="cards">
<a class="card" href="conversation.html"><span class="ct">Talking to Directive 47 →</span><span class="cd">What happens between your question and its answer.</span></a>
<a class="card" href="capabilities/privacy.html"><span class="ct">Privacy →</span><span class="cd">The full report, worked out from your settings rather than promised here.</span></a>
<a class="card" href="capabilities/settings.html"><span class="ct">Settings →</span><span class="cd">Every switch, and what each one turns on.</span></a>
</div>
</div>
</div></div>
