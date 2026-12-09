---
name: triage
description: Read the open GitHub issues that are ready to be implemented and report a build order — what to do next, which issues ship together as one release, the model and effort each is worth, and the few that are worth a code review. With "lanes", also splits every eligible issue into lanes that run in parallel — each issue its own session, on its own branch in its lane's worktree. With "overnight", leaves out every issue that needs the maintainer at the keyboard, so the grid is the unattended queue tools/deck/run-queue.ps1 works through; "lanes overnight" does both, for tools/deck/run-lanes.ps1. Reports only; files, labels and starts nothing. Use when the user invokes /triage, /triage lanes, /triage overnight or /triage lanes overnight, or says "what should I work on", "triage the issues", "what's next", "plan the next release", "split the issues into lanes", "triage for the overnight queue".
---

# Triage

Run this in the desktop app. The report is tables, and a terminal does not render them.

## Turn the voice on first

Before the first `gh` call, run `/voice Triage session`. There is no issue number to name here —
the report covers all of them. Keep the second word: the voice reads "Triage" on its own as
"tree-uh". Several of these sessions run at once and are told apart by ear.

When this session has already turned the voice on or off — `/coordinator` turns it on as
"Coordinator" before it runs triage — leave the voice and its phrase as they are.

It is a default, not a fixture: `/voice off` stops it and the report carries on unchanged.

## The eligible set

One call, filtered locally:

```bash
gh issue list --state open --limit 300 --json number,title,labels,author,createdAt
```

Keep an issue only if **all** of these hold:

- It does not carry `needs-architect` or `needs-design`. Both label descriptions say so outright —
  `needs-architect` needs a pass through `/architect`, and `needs-design` needs Claude Design before it can
  be built. Neither is implementable as written.
- Either `dseelinger` opened it, or it carries `Vetted`. Anything else is unvetted.

Say in one line how many survived and how many each rule removed. The line gives counts only and
does not name the removed issues. Then stop justifying: the point of the report is the order, not
the filter.

## Design and architect work comes first

From the same list, take the open issues that carry `needs-design` or `needs-architect` and not `tabled`.
If there are any, complain before going further: one line saying that open issues still need
Claude Design or `/architect`, with the count for each label and every number as a link. Then ask
with `AskUserQuestion` whether to continue the triage, the first option continuing. On no, stop
there: no table and no grid written. On yes, carry on with the report and leave the complaint out
of it.

This holds in every mode, and when `/coordinator` runs triage.

## What each issue needs first

Many bodies name their prerequisites: a `Needs first: #537, #538.` line, or a sentence
`Needs #582 first` or `Needs #582.`. Title and labels do not show them, so read them in one more
call:

```bash
gh issue list --state open --limit 300 --json number,body --jq '.[] | {n: .number, needs: ([.body | scan("(?:^|[^`])Needs(?: first:| #[0-9])[^.\n]*")] | map([scan("#[0-9]+") | ltrimstr("#")]) | add // [] | unique)} | select(.needs != []) | "\(.n): \(.needs | join(" "))"'
```

A needed issue is done when it is not in the open list, or when `git log main --format=%B` has the
line `Fixes #N`. An eligible issue with a needed issue that is not done is **waiting**.

## The size each issue names

/architect and /new-issue end each body with a line `Size: /implement, Sonnet, medium effort.`
Issues filed before the skill was renamed say `/issue-worker` in that line. Older issues state the
size in other forms, all on a line that names `/issue-worker`:

- ``Worked with `/issue-worker`. Sonnet 5.5, medium effort.``
- ``- `/issue-worker`, Sonnet, low effort.``
- `- **Skill:** /issue-worker. Opus 5.5, high: …`
- `Model: Sonnet 5.5, effort high. Skill: /issue-worker.`

Read every issue's size in one more call. It takes the first `Size:`, `/implement` or `/issue-worker` line that
names a model, and prints the model, the first effort after it, and `opus` where the line names an
Opus advisor:

```bash
gh issue list --state open --limit 300 --json number,body --jq '.[] | .number as $n | [.body | scan("(?mi)^.*(?:^[-* ]*Size:|/(?:issue-worker|implement)(?:[^-]|$)).*$")] | map(select(test("(?i)opus|sonnet|haiku"))) | first // empty | . as $l | capture("(?i)(?<m>opus|sonnet|haiku).*?[^a-z](?<e>xhigh|low|medium|high|max)([^a-z]|$)") | "\($n): \(.m | ascii_downcase) \(.e | ascii_downcase)\(if ($l | test("(?i)opus advisor|advisor[^.]*opus")) then " opus" else "" end)"'
```

An issue that prints nothing is sized from **Model and effort** below. An issue that prints a size
uses it, unless it breaks one of that section's rules, which win over the issue:

- `sonnet high` becomes `opus high`.
- `low` becomes `medium` on any issue whose fix changes `src/`. Where the title and labels leave
  that unclear, assume it does.
- `haiku` with an advisor loses the advisor.

List each correction under the table (see **Output**), so the maintainer can fix the issue body.

## Read only what you need

The titles in this repository state the defect and usually its cause — "the row is decided from a
DrillView that has not drawn its panes yet" is a diagnosis, not a summary. Title and labels are
enough to rank most issues.

Fetch bodies only for the issues going into the first release group, except in lanes and
overnight modes, which say otherwise below. Reading 36 issue bodies to
produce a ranking that only acts on five is waste the maintainer pays for. In lanes mode every
eligible issue goes into a lane, so fetch every eligible body: the lane split depends on the files
each one names. Fetch them in one call, save them to the scratchpad, and extract the file paths,
type names and needs lines with a script rather than reading each body in full. Read a body in full
only where the extract leaves its files or its needs unclear.

## Order

By default development is sequential — one checkout, one session at a time — so the order is a
queue. `/triage lanes` splits that queue into lanes afterwards (see **Lanes**); the ranking itself
is the same in both modes. Rank by, in this order:

1. **Blocking.** A waiting issue ranks after every issue it needs, never before and never first.
   Where one of those is not in the queue — ineligible, or left out — the waiting issue is left out
   too and named in **Not now** with what it waits on.
2. **Bugs.** An issue labelled `bug` ranks ahead of every issue without it, and so does every
   issue it needs, followed through the needs list until it ends: if a `bug` issue needs #A and #A
   needs #B, both #A and #B move up with it, whatever their own labels.
3. **Stories.** Of the rest, an issue labelled `stories` ranks ahead of every issue without it,
   and so does every issue it needs, followed the same way.

   Rules 2 and 3 make three sets, in this order: bugs, stories, the rest. Rules 4 to 6 order issues
   within each set, never across them. A `bug` or `stories` issue left out under rule 1 goes in
   **Not now** with the number that is not eligible, so the maintainer can see which issue to vet
   or specify.
4. **Truth.** A `data-accuracy` issue or a crash outranks a nicety. d47 stating something untrue
   about Elite is the worst thing it does.
5. **Adjacency.** Issues touching the same file or subsystem go consecutive, so one session's
   context pays for several fixes. This is usually the strongest signal available.
6. **Certainty.** A cheap, well-diagnosed fix before an expensive, vague one. Each fix is
   independently releasable, so certain work first is not a compromise.

`needs-repro` sinks to the end of its set. The label means a lead, not a diagnosis, and the
session's first hour goes to reproducing rather than fixing.

## Release groups

The current version is the newest tag: `git tag --list 'v*' --sort=-v:refname | head -1`. The
numbers above it in `CHANGELOG.md` are the per-commit guesses, reconciled when the release is
cut — the batch guessing 0.110.23 to 0.110.26 went out as `v0.111.0`. Read them for what is
unreleased, never for what the next number is.

Number a group from what it does. A corrected behaviour is a patch. A user-visible capability
added or removed is a minor, and the major is 1.0.0. A run of
patches in the changelog records what has been worked on, not a rule about numbering.

A group is what ships under one version:

- **2 to 5 issues.** Fewer wastes a release; more delays every fix in it behind the slowest.
- **They share a subject**, so they fold into one CHANGELOG entry. An issue moved up only because
  a `bug` or `stories` issue needs it shares that issue's subject, and can go in its group.
- **They take the same increment.** A group holding both a fix and a new capability is numbered
  by the capability, which makes the patches in it read as features. Split it instead. A single
  issue that adds or removes a capability is worth its own minor even though it is one issue.
- Each fix commit still carries its own entry with a guessed version number. The numbers are
  reconciled when the release is actually cut.

Name each group with the version it would take and a working title in the CHANGELOG's form
(`0.110.26 — <title>`, `0.111.0 — <title>`). Both are provisional, and the maintainer knows it: do
not mark them as guesses.
The title carries the subject the group shares; if it cannot, the group is wrong and the issues
belong elsewhere.

## Model and effort

An issue's own size wins within the rules below (see **The size each issue names**); this table
sizes the issues that state none. Emit the exact tokens, so the line can be pasted: `opus` / `sonnet` / `haiku`,
`low` / `medium` / `high` / `xhigh` / `max`, and `opus` or nothing for the advisor.

| Model | Effort | Advisor | When |
| --- | --- | --- | --- |
| `haiku` | `medium` | | A generated table or a string. Almost never — the generators are the edit point, not the table. |
| `sonnet` | `medium` | | The default. The issue names the cause and the fix follows from it. |
| `sonnet` | `medium` | `opus` | The cause is named but the fix is a judgement: placement, layout, which of several sites changes. |
| `opus` | `high` | | The fix crosses a project boundary, moves a Core seam, touches `TickLoop` or its subscribers, or the issue names a symptom without a cause. |

The advisor is a stronger model the session consults at decision points — before choosing the fix
and before committing — while the main model does the edits, builds and tests. It does not raise
the main model's effort, and it only helps a session that knows when to ask, so it goes on the one
row where a single judgement sits among routine work. Do not give `haiku` an advisor, and do not
pair `sonnet` with `high`: work that needs more than `sonnet medium` with an `opus` advisor goes to
`opus high`.

`low` only for a change whose diff you could write from the title. `xhigh` or `max` where the issue
is an architecture question filed as a bug — flag those as candidates for the `needs-architect` label
instead of picking an effort for them.

Never go below `medium` on anything in `src/`. `TreatWarningsAsErrors` is on and there is no
`#pragma warning disable` in the tree, so a careless fix does not merely read badly, it fails to
build.

## Review, and its budget

**The default is no review.** Leave the cell blank rather than writing "none" — a column of "none"
is thirty-six pieces of noise to carry one signal.

Recommend `/code-review` only when the fix is likely to touch one of these:

- The layering rule — a spoke referencing a spoke, or anything reaching Core. `CoreDependencyTests`
  catches the assembly reference, not a bad seam.
- `TickLoop` or a tick subscriber. A subscriber that blocks stalls push-to-talk and every callout
  behind it, and nothing fails to compile when it does.
- `Capabilities.ToolCaller` or a protected tool. Trust is a property of the caller; getting it
  wrong hands the model a Commander tool.
- `UpdateChecker`'s `d47.zip` / `d47.zip.sha256` asset names. Renaming either breaks every install
  in the field silently.

Recommend `/security-review` only for a **new egress destination**, a change to `SecretStore`'s read
path or DPAPI use, a change to `EgressDisclosure`, or the installer's `PrivilegesRequired`. Not for
anything else. Most releases should have none.

**The budget: at most one review recommendation per release group.** If more than a third of the
list is flagged, the bar was set too low — raise it and report again. A triage that flags everything
is a triage the maintainer learns to skip, and then the one that mattered goes unread too.

## Lanes

Only when invoked as `/triage lanes`, or `/triage lanes <N>` to set the number of lanes, either
followed by `overnight` (see **Overnight**). A plain `/triage` or `/triage overnight` produces no
lanes and writes none.

A lane is a list of issues worked in order, one session per issue on that issue's own model and
effort, on its own branch in the lane's worktree, and merged into `main` when it lands
(`/implement` defines how). The next issue in a lane starts once the one before it has merged.
Lanes run at the same time as each other.

**Every eligible issue goes into a lane**, except under `overnight`, where only the issues the
unattended queue keeps go into lanes. The only other issues left out are those the lanes cannot
hold: one waiting on an issue that is not eligible, and a tracking issue with nothing to build.
The split is about keeping merge conflicts unlikely, not about keeping the queue short.

### What must share a lane

Two issues go in the same cluster when:

- one needs the other, directly or through the needs chain. A waiting issue goes later in the
  lane of the issue it needs, never in a lane of its own;
- both edit the same code — the same method, panel page, capability, docs page section or test
  file;
- both add to the same append point, where every new feature adds a line beside the last one and
  two lanes would edit the same lines. In this repository: callout registration in `AppHost.cs`,
  `HandledEvents`' sets, `CalloutSettings` and the callout toggles in `CalloutCapability`,
  `TurnLoop`, `KeywordRouter`'s dynamic commands, `HistoryBackfill`'s per-Commander maps, and
  `PersonaCatalog`;
- both change the same generated table or its `tools/gen-*.py` generator.

A file several features touch in different places does not by itself put two issues in one lane:
`AppHost.cs`, `PanelView.axaml.cs`, `MainWindow`, `D47Settings` and `EgressDisclosure` take edits
in separate methods, tabs, sections or entries, and git merges those. Two lanes may also touch the
same code when one issue sits early in its lane and the other late in its own, so the first has
merged before the second starts. Say in the report which shared files are edited from more than one
lane.

`CHANGELOG.md` does not count. Every fix commit adds an entry at the top, and the issue worker
resolves that conflict by keeping both entries.

To find the files, take the files and types each body names. Where it names a type and not a file,
one `Grep` for the type's declaration, or for where it is constructed when the issue changes what
is passed in. Read no further than that. An issue whose files you still cannot name goes in the
cluster of the subsystem its title points at.

### From clusters to lanes

The default is 3 lanes; `/triage lanes <N>` sets another number. Each lane has one session
building the solution at a time, so more lanes than that contend for the machine.

- Never split a cluster across lanes.
- **The lanes should finish at the same time.** Weigh each issue as one and an `opus` / `high`
  issue as two, and size the lanes to within one of each other across the whole eligible set. A
  lane that empties early leaves its machine share idle while the others still run.
- Assign whole clusters to lanes until every cluster is placed, keeping the lanes close in weight.
  Nothing is cut to make the lanes match: move clusters between lanes instead. Where one cluster
  alone outweighs a lane's share, report the lanes as they are and say which cluster sets the
  length.
- Within a lane, issues keep their order from the queue, and a release group's issues stay
  consecutive where the needs allow.
- Letter the lanes `A`, `B`, `C`… by the queue position of each lane's first issue.

Release groups are unchanged and independent of lanes. A group can span lanes; it is ready to cut
once every issue in it has merged, whichever lane ran it.

### When a lane pauses

When an issue's rebase onto `main` conflicts in a file other than `CHANGELOG.md`, the issue worker
aborts the rebase and stops, leaving the worktree and branch in place. That lane is paused: its
next issue does not start, because the issue before it has no `Fixes #N` commit. The other lanes
keep running. The maintainer resumes the paused issue with `/implement <N>`, usually once the
other lanes have finished, so the conflict is resolved once against everything they merged. The
Issue key given that lane's letter also starts the paused issue, since it is the lane's first issue
with no `Fixes #N` commit.

A later triage run keeps a paused issue first in its lane. Find paused issues with
`git worktree list`: a worktree under `.claude/worktrees/` on branch `issue/<N>` whose issue is
still open. A lane's folder, `.claude/worktrees/lane-<X>`, stays between issues; detached, it is
idle.

### Overnight

Only when invoked as `/triage overnight`, or as `/triage lanes overnight`. With `lanes`, apply the
rules below first, then split what is left into lanes as **Lanes** says; the lanes are the queues
`tools/deck/run-lanes.ps1` runs at the same time, one unattended `run-queue.ps1` per lane.

The grid is the queue `tools/deck/run-queue.ps1` works through unattended, one headless session per
issue, while the maintainer is asleep. The order is the same as a plain `/triage`. The difference is
what goes in: an issue a session cannot finish without the maintainer is left out of the queue and
listed in **Not now** with what it needs from him.

Leave an eligible issue out when any of these holds:

- It carries `needs-repro`, `needs-gameplay`, `Spike` or `tabled`. A spike ends in a finding for the
  maintainer to read, not a `Fixes` commit, and a tabled issue is not worked until he says so.
- The body leaves a choice open for the maintainer: options with no pick, "Doug to decide", an open
  question addressed to him.
- Building or diagnosing it needs something only he can do or supply: playing the game, a device or
  the headset, a journal from his own play, a screenshot or recording, a key or file he holds, or a
  request he makes to someone else.
- It needs a step that leaves this checkout: a push, a GitHub write, a release, the installed app's
  `data\` folder, or files outside the repository.
- It needs an issue left out under these rules, directly or through the needs chain. Name that issue
  as the reason.

Manual testing afterwards is not a reason to leave an issue out. A fix that needs the maintainer to
check the panel, the overlay, speech or the game once it has landed still goes in the queue; the
session commits it and he tests it in the morning. A `vr` issue goes in unless the body says the fix
itself needs the headset.

Every eligible issue is judged, so fetch every eligible body, as lanes mode does. Save them to the
scratchpad in one call and scan them with a script for the signals above: the open-choice phrases,
the devices and the game, "screenshot", "journal", "Discord", "release", "push". Read a body in full
only where the scan flags it, and keep the issue in the queue when a flag turns out to be about
testing afterwards.

## The main checkout

Every lane merges into the main checkout's working tree, so it must have no uncommitted changes to
tracked files:

```bash
git -C "$(git worktree list | head -1 | cut -d' ' -f1)" status --porcelain --untracked-files=no
```

If that lists anything, say in one line above the table that the lanes cannot merge until those
files are committed, and how many there are.

## Output

Markdown, and short. Three parts:

1. One line: how many eligible, and what the filter removed.
2. **Next up** — the queue and its release groups, as one table:

   | Release | # | Issue | Labels | Model | Effort | Advisor | Review |
   | --- | --- | --- | --- | --- | --- | --- | --- |
   | 0.110.10 — Tables answer for themselves | [105](https://github.com/dseelinger/d47/issues/105) | Join the experimental effect on its symbol | bug, data-accuracy | `sonnet` | `medium` | `opus` | |
   | | [104](https://github.com/dseelinger/d47/issues/104) | No way to ask which engineer works in a system | enhancement | `sonnet` | `medium` | | |

   The Labels cell lists every label on the issue, comma-separated, as the list call returned them.

   A group's issues are consecutive rows. The version and title go in the first of them; the
   Release cell is blank on the rest, and blank throughout for an issue in no group. There is no
   separate release section and no sentence explaining a group — the title says what they share.

   **Every issue number is a link** — `[105](https://github.com/dseelinger/d47/issues/105)` in the
   table's `#` column, and `[#105](https://github.com/dseelinger/d47/issues/105)` wherever a number
   appears in the prose, including **Not now**. The report is read in the desktop app, where a bare
   number is a number to go and look up.

   Shorten titles to the claim. The full title is one click away.

   Where **The size each issue names** corrected an issue's own size, one line under the table
   lists each correction: `Resized: [#1687](https://github.com/dseelinger/d47/issues/1687) sonnet low → sonnet medium (changes src/).`
   Omit the line when nothing was corrected.

   In lanes mode the table gains a **Lane** column first, and rows are ordered by lane, then by
   their order within it:

   | Lane | Release | # | Issue | Labels | Model | Effort | Advisor | Review |
   | --- | --- | --- | --- | --- | --- | --- | --- | --- |
   | A | 1.25.0 — Missions rank the same everywhere | [794](https://github.com/dseelinger/d47/issues/794) | Rank the mission board in one place | enhancement | `sonnet` | `medium` | | |
   | | 1.25.0 — Missions rank the same everywhere | [841](https://github.com/dseelinger/d47/issues/841) | Rank the Situation missions like the board | bug | `sonnet` | `medium` | `opus` | |
   | B | 1.26.0 — Carrier warnings | [834](https://github.com/dseelinger/d47/issues/834) | Warn when the carrier cannot jump twice | enhancement | `sonnet` | `medium` | | |

   The lane's letter goes in its first row. A group can span lanes, so the Release cell is filled
   on every row of an issue in a group.
3. **Not now** — one line naming anything eligible you deliberately left out of every group, and
   why, including each waiting issue left out and the numbers it waits on. In lanes mode this is
   only what the lanes cannot hold: an issue waiting on an ineligible one, and a tracking issue.
   Omit the section when there is nothing.

   In overnight mode it also holds every issue left out under **Overnight**, as a list with one
   issue per line: the linked number, the shortened title, and what it needs from the maintainer.

   - [#1232](https://github.com/dseelinger/d47/issues/1232) Proton on the Steam Deck — a spike, and needs the Deck

No launch lines. The Stream Deck's Issue key starts a session from the grid below, with
`/implement` as its opening command, so the finish line that skill defines is in its first
message. A pasted line would bypass the skill. Given a lane letter instead of an issue number, the
same key starts that lane's next issue — the first one with no `Fixes #N` commit on `main` — on
that issue's model, effort and advisor.

No preamble, no summary of what triage is, no restating the rules above. The maintainer ran this to
find out what to do next.

## Save the grid

After the report, write the same rows to `.claude/triage-state.json` in the main checkout with the
Write tool. The Stream Deck's Issue key reads it: it asks for a number and launches the session on
the model, effort and advisor chosen here, so a row missing from this file is a session that starts
on the defaults.

The main checkout is the first entry of `git worktree list`, whichever worktree this session runs
in. The deck tools and `/implement` read the file there, so a copy written inside a worktree is
never read. Get the path, then pass it to the Write tool as an absolute path:

```bash
echo "$(git worktree list | head -1 | cut -d' ' -f1)/.claude/triage-state.json"
```

```json
{
  "generated": "2026-09-12T15:04:00Z",
  "eligible": 36,
  "issues": {
    "105": {"title": "Join the experimental effect on its symbol",
            "model": "sonnet", "effort": "medium", "advisor": "opus",
            "release": "0.110.10 - Tables answer for themselves",
            "review": "/code-review"}
  }
}
```

- `generated` is UTC, and the launcher shows its age. Get it from `date`, never from memory.
- Every issue in the **Next up** table gets a row, whether or not it landed in a release group.
- `model` and `effort` carry the exact tokens from the table. The launcher accepts
  `opus`/`sonnet`/`haiku` and `low`/`medium`/`high`/`xhigh`/`max`, and falls back to
  `sonnet`/`medium` with no advisor for anything else.
- `advisor` is `opus` or left out. The launcher passes `--advisor opus` for `opus` and nothing for
  any other value.
- `advisor`, `release` and `review` are optional; leave them out where the table's cell is blank.
- In lanes mode, each laned issue also carries `"lane": "A"`, and the file gains a top-level
  `lanes` object: each lane's issue numbers in work order. A plain `/triage` writes neither.
- In overnight mode, the file gains `"mode": "overnight"` at the top level, and the issues left out
  under **Overnight** get no row. The queue works through the rows in the order they are written,
  so write them in the table's order. `lanes overnight` writes both `mode` and `lanes`.

  ```json
  "lanes": {
    "A": ["794", "841"],
    "B": ["834", "835", "837"]
  }
  ```
- Write the whole file each run. It is this triage's grid, not a record that accumulates.

Say it was written in one line at the end of the report, with the issue count. Nothing else.

## What this does not do

It files nothing, labels nothing, closes nothing and starts no work. Applying a `Vetted` label or
moving an issue to `needs-architect` is the maintainer's, and a triage that edits the queue it just read
cannot be run twice.
