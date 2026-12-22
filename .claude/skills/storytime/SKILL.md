---
name: storytime
description: Develop one d47 stock story with the maintainer — a pitch of premise, secret and twist to accept or reject, then both layers, or straight to a drafted story with its cast pictures when the argument supplies the length, level, genre, core and premise — on a draft page of its own, revise it until he approves, then publish it to the stories release; or, for surprise stories he does not read, encoded premises reviewed by other AIs and then written and published unseen. Use when the user invokes /storytime, /storytime <premise or title>, or says "storytime", "new story", "write a stock story", "let's work on the next story", "continue the story".
---

# New story

You develop one stock story with the maintainer, from premise to a story published to the stories release.
He reads both layers, the card and the hidden layer, before anything ships. Nothing is hidden from
him; the sealing keeps the hidden layer out of the tree's plain text, not out of his sight. A
surprise story (Surprise stories, below) is the exception: he asked not to read it.

`/storytime <anything>` has named the work, so start on it in that same turn: a pitch (below),
built from whatever the argument fixes. An argument that fixes everything the pitch table needs goes
straight to the draft instead, with no pitch to accept (Straight to the draft, below). `/storytime` with a surprise id such as `N-3D-A`, or with
"surprise" or "premises", is surprise work (below). A bare `/storytime` looks for draft pages first (below): if
there are any, ask whether to continue one or start another; if there are none, pitch one.

A change to an already published story is a story issue for `/implement`, not work for this skill.

## Turn the voice on first

The first step of the working turn is `/voice New story`. `/voice off` stops it and the
work carries on unchanged.

## The rules

Every story keeps all twelve. Check the draft against each before showing it.

1. The card names its level, `new`, `midrange` or `endgame` (#739), and the backstory starts there:
   broke in a stock Sidewinder for `new`, a working ship and some savings for `midrange`, a fleet
   and a fleet carrier for `endgame`. Every level starts with the `covas` core and no Guardian
   cores. The ship and the money are fixed by level. Who the Commander is, why they fly and who they
   have are chosen like the genre: the pitch avoids circumstances that a published card of the same
   level already uses.
2. Act one ends with a data-link scan of a Guardian beacon. The scan brings the story's Guardian
   core aboard (#716), and the `breakIntoTwo` beat says so without naming the core. Every story
   names its own core on the card, chosen to match the story. From 9 chapters up, a story opens one of
   two ways: its first chapter ends with a `beacon` beat for the scan, or, when the Commander scanned
   a beacon in an earlier story, the scan is behind them and the first chapter has no `beacon` beat.
   Act one is written to read either way: `setUp`, `catalyst` and `debate` may lead toward a beacon
   but do not depend on the trip still being ahead, and `breakIntoTwo` says the core comes aboard
   without saying it happens at this beacon. The hidden entry of a long story has no `scan` line.
   A story whose plot happens at the scan, where the scan is the request, the rescue or the evidence,
   sets `beaconTrip` on its card. It always flies to a beacon, so its act one may depend on the trip.
   In a story of 3, 5 or 7 chapters the scan happens before the story opens and is narrated
   (#758): the hidden entry has a `scan` line, and the first chapter has no `beacon` beat.
3. No core is removed or made worse, Guardian or `covas`, in the app or the fiction. NPCs that exist
   only in the fiction may be lost.
4. The Commander never loses anything the game holds, and the story never says they did.
5. Every beat is one of the adventure beat kinds: the six in `TriggerKind` today and the ones
   specified in #709 (combat and trade), #710 (exploration and on foot), #732 (conflict and
   faction work), #734 (carrier, squadron and team) and #736 (suit mods and livery). Odyssey is
   assumed (#730), so on-foot beats are fine. Thargoids are investigated, never fought: `signal`
   with `Thargoid`, `wreck`, and `salvage` with `metaalloys`. A live Thargoid ship is flavour only
   and never a beat, because none can be found on demand. There are no Thargoid missions, and no
   PvP beats.

   Set aside until their spikes are flown: skimmer massacres (`Mission_Massacre_Skimmer`, #721),
   Disable (`Mission_Disable*`, #722) and damaged-station missions (`Mission_RS_*`, `Mission_DS_*`, #725). No
   beat or clue uses them.
6. No clue or ending depends on an earlier choice.
7. Hidden text never tells a core that another Guardian mind is alive. Other cores are spoken of
   only as Guardians of the past.
8. Plain prose, and never "wants" where "needs" is meant.
9. The story fills its length, and the beat sheet follows that length's stages in `StoryPacing`.
10. A place the Commander has to go to is a real one, named as the game names it: every system,
    station, settlement, body, beacon site or wreck a beat or a clue sends them to. Check each name
    on spansh.co.uk, the source d47's `AdventureResolver` looks it up in; a name it does not know
    cannot fire. Where any place of a kind will do, name the kind instead of a place. A place
    mentioned only as flavour, which no beat or clue sends them to, may be invented. No beat or clue
    sends them to a system that needs a permit (`src/D47.Core/Knowledge/PermitSystems.tsv`): the
    chapter writer refuses one, even the system the Commander is in.
11. The story has a secret and a twist, and the twist is not predictable. The secret is what is
    really going on. The twist is the reveal that shows it is not what the clues so far suggested.
    The twist is fair: the earlier clues support it on a second reading. To test it, before showing
    the draft, write down the three explanations a player would most likely guess from the card and
    the first few clues; the twist must be none of them. Stock reveals fail this test unless the
    story takes them a step further: the patron was the villain, the Commander is a clone or caused
    it all, the core or the ship is behind it, it was all a test, the dead one is alive.

    The twist is one of two kinds. A hidden deception: someone or something is not what it seemed.
    A reversal of the goal: what the Commander set out to do turns out to be the wrong thing, or to
    be theirs to give rather than to get. The pitch names which kind, and favours the reversal when
    the closest published stories (see The pitch) are deceptions.
12. Every clue ends on a new question, a new threat or a reversal, never only an answer. Finale
    lines and `end` are exempt.

Within those rules: the setting is soft science fiction in Elite's galaxy of the 34th century, and
Elite's lore and d47's own may be bent or overturned. Jobs, institutions, objects and slang belong
to that setting: a registry clerk works at a starport, a reporter files to a newsfeed, and nothing
is posted, phoned or driven. In a Buddy Love story the partner exists only in the fiction.

Write the story in this session. Do not hand a layer to a subagent to write.

## Titles already used

New titles must not repeat these, or any title in either release's `index.json`: `stories-3`, which d47
reads, and `stories-1`, which holds the stories not yet converted:

```bash
gh release download stories-3 --pattern index.json --output -
gh release download stories-1 --pattern index.json --output -
```

- The Marker, All Expenses Paid, The Counting Rhyme, Stock Class, Postdated, Late Start, Dead Drop,
  Long Distance, Form 47-B, The Countdown, Field Notes, Deputy, The Last Movement, Time Served,
  Page Nineteen, Unpublished, The Pilgrim, Accidental, Correspondence Game, The Strike Fund.
- Factory Settings, The Lifeboat, Episode 47, The Quiet Watchers, The Trial, The Wreck With My
  Name, The Salome Tape, The Claim, The Toast, The Glyph, The Dreamer, The Misjump, The Blackout,
  The Job, The Claimant, The Catalogue, The Grey Ghost, Terminal, The Long Sleep, The Passenger.
- Understudy, The Stranger's Kindness, Silent Wing.
- Ride Along, The Borrowed Callsign (published, then withdrawn from the release).

## The pitch

The first thing he sees is one pitch, in chat, before any layer or draft page is written, unless the
argument supplied everything (Straight to the draft, below).

The maintainer may fix any of the length, level, genre, tone, core or premise, in the argument or in
reply. Keep what he fixed and choose the rest. Where you choose, favour what the catalog lacks:
count the cards in the published `index.json` by genre, by level and length together, by core, and by
the opening word of the tone, and favour the one used least. Also count the cards with a romantic lead
(a `castPictures` name ending `.for-man` or `.for-woman`), and favour a story led by its romance where
that count is low. Pick a gap unless the story fits something else better. Say in one line which gaps
the choice fills.

The genre is one of the ten Save the Cat genres in `StoryCard.Genres`.

The pitch gives:

- a table of the length, level, genre, tone and core, with the core's tagline;
- the premise: the situation at the pick, and why it fills its length;
- the stakes: who or what is lost if the Commander fails, in one sentence;
- the hook: the question a player needs answered enough to come back for the next clue;
- the secret and the twist in one sentence, then a short paragraph on each, and the twist's kind
  (rule 11);
- the three explanations a player would most likely guess (rule 11), and why the twist is none of
  them, with the clues that support it on a second reading;
- the three closest published stories, named from the `index.json` blurbs and tones, with one line
  each on what this story does differently. A pitch that differs from one of them only in setting or
  cast is pitched again. Never name a surprise story here (Surprise stories, below): decode the
  final packet from the packet page to learn which published titles are surprise ones, and leave
  them out;
- a title not already used.

Check the pitch against all twelve rules before showing it. The pitch fixes the premise, secret and
twist; once he accepts it, write the rest without asking again, and bring back only a choice the
pitch did not settle.

### Straight to the draft

When the argument fixes the length, level, genre and core and gives a premise (the situation and the
cast it turns on), the data is supplied and there is no pitch in chat and no stop for an accept.
Choose the tone, title, secret and twist as the pitch would, and do all of its work: the catalog
counts and the gaps line, the surprise-title check, the three guesses, and the three closest stories.
Then write both layers, generate the cast pictures, and publish the draft page with the pictures on
it, all in that turn. The page carries what the pitch would have said: the gaps line, the three
guesses and why the twist is none of them, the three closest stories, and any lore the story bends.
The argument is his permission to generate the pictures. He reads the draft as he would after
step 4, and his notes and approval follow as in steps 5 and 6.

## The length

The length is one of the seven in `StoryPacing.All` (`src/D47.Core/Stories/StoryPacing.cs`),
3, 5, 7, 9, 11, 13 or 19 chapters, for a story played straight through. The maintainer may name it;
otherwise the pitch chooses it. Nothing shorter than 3 chapters is developed; that is an adventure.

`StoryPacing` gives each length's key, chapters, clues, finale chapters, stages and `BeatKeys`. Read the
counts and beat keys from there; this skill keeps no copy. The keys are `3-days`, `1-week`, `2-weeks`, `1-month`,
`3-months`, `6-months` and `1-year`, in the order of the chapter counts above. They name no real time: each finished
chapter after act one gives one clue, on whatever day it is finished. Say the length in chapters in the pitch, on the
draft page and in the text. No clue, beat or line says how long it has been since an earlier chapter.

The premise has to fill its length. Say what keeps the story going that long: one reveal can fill
3 chapters, and 19 need a long-running situation with several reversals.

## The format

Read the format from `StoryCard` and `StorySecret` in `src/D47.Core/Stories/StoryCatalog.cs` and
from `tools/seal-stories.py`. They win over this list, which also names fields that open issues
add.

- **The card**, `card.json`: `id`, `format` (always `3`; d47 lists no other card), `number`, `title`, `genre` (one of the ten Save the
  Cat genres), `tone`, `level` (#739), `blurb`, `inYourWords` (the Commander's
  backstory in the first person, starting at the level), `length` (the key of a `StoryPacing`), `beacon` (why they go, or went, to scan it; for a story shorter
  than 9 chapters, the scan the story opens after) and `core` (#716: the Guardian core the story is written for,
  never `covas` or `heretic`), and optionally `goals` (`true` for a Goals story, whose chapters after the
  beacon scan each work the Commander's Goals arc furthest behind; leave it out otherwise), optionally `goalArcs` (beside `goals: true`, a list of the arc keys the story works, from `rank.combat`, `rank.trade`, `rank.explore`, `rank.soldier`, `rank.exobiologist`, `rank.empire`, `rank.federation`, `powerplay`, `engineers` and `ships`; leave it out for every arc), and optionally `beaconTrip` (`true` for a story of 9 chapters or more whose plot happens at the beacon scan, so it flies to a beacon even when a scan is on record; leave it out otherwise). Until #739 and #716 land, show `level` and `core` on the page and
  leave them out of the card.
- **The tone** is a feel word or two, then the kind of story, for example "dark, haunted mystery" or
  "desperate survival thriller". A word for how the story is told may follow, but never opens it. It
  does not chain "then turns" clauses.
- **The blurb** is four parts, in order: the situation that hooks, how it escalates, what is lost if
  the Commander fails, and the question left open. The loss is in the fiction (an NPC, a love, a
  colony, a war, the truth), within rules 3 and 4. It uses no praise words such as brilliant,
  masterful, stunning, unforgettable or original. A primary cast member with one name is
  still named in the `blurb` or `inYourWords`, which `tools/seal-stories.py` checks.
- **The hidden entry**, `hidden.json`: `id`, `secret`, `beats` (one line for each key in the length's
  `StoryPacing.BeatKeys`), `clues` and `finale` lines in the counts the length's `StoryPacing`
  gives (`Clues` clues, `FinaleChapters` finale lines), a `scan` line for a story of 3, 5
  or 7 chapters (#758) and none for a longer one, `end`, 1 to 4 `options`, each
  with `id`, `label`, `after` and `add` (persona ids, possibly none), and `cast`.
- **Lines** (clues, finale and `scan`) each have `text` and `speaker`: `ship`, `narrator` or a cast `id`.
- **The cast**: each member has `id`, `name`, `who`, `role`, `provider` (`kokoro`, `edge`, or `chatterbox` only
  when the story needs it, #41) and `voice`; write them as before, and add `pinned: true` only when the story
  asks for a particular voice (a member on `own` is pinned already). Voice `own` is the Commander's recording (#713).
  A pin may use `edge`, `kokoro` or `chatterbox` only; `elevenlabs`, `openai` and `cartesia` are billed and are refused.
  An `edge` pin is free and needs no key, but sends the member's lines to Microsoft and needs the network, and an
  older install (before #1072) does not load a story with an `edge` pin. Use one only when the story asks for it, and say so in the pitch.
  `language: "ja"` makes a member speak only Japanese (#1751): it must be `pinned` on `edge`, its `voice` (and each 
  version's) an Edge `ja-` voice such as `ja-JP-NanamiNeural`, and each `opening` or `scan` line it says carries 
  `translation`, the English, with no `{their}` or `{they}` in its `text`.
  `recorded: true` marks a member heard only in recordings or messages: they never answer a hail or react live,
  and never carry `aboard`.
  `primary: true` (#717) marks a recurring character named in the card's `blurb` or
  `inYourWords`, never one with voice `own` (#737). Every story has at least one primary member,
  and every cast member gets a picture, `<story-id>.<cast-id>.png`, a square
  PNG. The page gives an image prompt for each named NPC, matching the style of the pictures
  already shipped. Prompts set the person in the 34th century: flight suits, station corridors,
  cockpits and ship interiors, never present-day offices, clothes or devices. A member with voice
  `own`, or a speaker with no face such as a broadcast or a recorder, gets no prompt. Generate the pictures from these prompts (Cast pictures, below). The
  Commander can change any member's voice and picture later (#737), so the pinned voice is a
  default, not a constraint on the text.
- **A romantic lead** has two versions, keyed `forMan` and `forWoman` by the Commander who sees them (#746):
  one gender-neutral name for both ("Alex") or a name for each ("Ellis" and "Ellie"), and a
  default voice and a picture prompt for each. The card never names the lead and calls it by
  role ("the engineer"); hidden text names it with `{name:<cast-id>}` and gives it no pronoun. In the
  sealed entry the member carries `versions` (`forMan`, `forWoman`, each `name`, `voice` and an
  optional `provider`) and no `name` or `voice` of its own; its pictures are
  `<story-id>.<cast-id>.for-man.png` and `.for-woman.png`.
  A child who calls the Commander Mum or Dad uses `{parent}`, the word the story's children use for the
  Commander: the entry carries `"parent": {"man": "Dad", "woman": "Mum"}`, both words. A parent
  written in two versions uses `{parent:<cast-id>}`: each version carries `"parent"` beside its `name`
  and `voice`. Either token needs the Commander's gender before the story can be picked, and
  `tools/seal-stories.py` refuses one without its words.
- **A cast member's `role`** is shown to the Commander under the member's name, so it is public: a
  lower-case noun phrase with no closing full stop, at most 160 characters, saying who the member is
  to the Commander in the story and writing about the Commander in the third person ("the
  search-and-rescue coordinator at Ebbrells Watch, who sends the Commander the names nobody else will
  look for"). It holds no `{name:...}` token and neither version's name. One role covers both versions
  of a member. It states nothing from the hidden layer: no secret, twist or turn of the plot. It is the
  role the card already uses for the member. `tools/seal-stories.py` refuses a member without one.
- **A cast member who rides in the Commander's ship** carries `aboard`: `{"boards": <beat>, "leaves": <beat>}`,
  each a beat key of the length's sheet or null for the story's start or end, `boards` before `leaves`. A member
  who rides in more than one stretch carries a list of two or more such spans in story order instead: each span
  boards after the beat the one before it leaves at, only the first may board at null and only the last may leave
  at null. One span is written as the object, never a list of one. A story with a list needs the d47 version that
  reads one; an older install drops the story. While
  aboard, the member is heard in the cockpit (`link` is not applied; `effects` still are) and the chapter writer
  writes their lines as spoken there. The member boards and leaves at an objective: the chapter whose stage hands
  the writer that beat places the boarding or leaving on the objective where the beat happens, and a chapter past
  the beat with nothing placed opens with it done. Any beat of the sheet works; it need not start a stage. Leave
  `aboard` out for a member who is never in the ship; a chapter may still bring one aboard for that chapter alone.
  A span may carry `"place": "carrier"` for a member who lives on the Commander's own fleet carrier rather than in
  their ship; `"ship"` is the default and is left out. A member's spans share one place. A carrier member needs
  no seat, is heard in person while the Commander is docked at the carrier and over comms that fade with distance
  otherwise, and keeps their `link` for a Commander with no carrier.
- **A story that spends time in the black** carries `black` in the hidden entry: a list of spans
  `{"from": <beat>, "to": <beat>}`, each a beat key of the length's sheet or null for the story's start or end,
  `from` included and `to` not, as with `aboard`. `[{"from": null, "to": null}]` is the whole story. Spans do not
  overlap. A chapter whose stage hands the writer a beat inside a span is held to neither the Sol band nor the home
  leg, so it may stay far from the bubble. Leave `black` out of a story that never goes far out. A chapter
  travels far only in a span, at the span reach. Rule 10 still applies in a span: no beat or clue sends the Commander to a permit system.
  A span may also carry `"toward"`: `Sol`, `Colonia`, `Sagittarius A*` or `Beagle Point`, any system as an
  object `{"system": "...", "address": 123, "position": [x, y, z]}` (`address` optional, position required for a
  system that is not one of the four), or an ordered list of names and objects; the span travels to each in turn,
  the next becoming the destination once the Commander is within 1,000 light years of the current one. Once the beacon has been
  scanned, each chapter in the span travels toward that place, ending at least 1,125 light years nearer it (3,750 with a
  carrier) or within 1,000 light years of it, so Colonia is about 20 chapters from the bubble without a carrier. After
  the Commander arrives, the rest of the span plays as a span with no destination. A span with `"toward"` may not
  reach the finale or, in a story that flies to a real beacon, start before `breakIntoTwo`; a way back is a later span
  with `"toward": "Sol"`. A span with `"toward"` that covers the last stage before the finale holds the finale until
  the Commander arrives, so a story whose finale needs the Commander home runs its way home with `"toward": "Sol"` up
  to `breakIntoThree`.
- **An effect on a cast voice** (a weak comms link, static) cannot be expressed until #726 is
  decided. Describe it in `who` and record it on the page as a gap against #726.

## The draft page

A story under development lives in its own HTML file, `<scratchpad>/<story-id>.html`, published as
its own artifact. The file is never in the repository. Its `<title>` is the story's title, and its
publish `description` starts `d47 stock story draft`, which is how a later session finds it: list
the artifacts with the Artifact tool's `list` action and read the one to continue with `read`,
writing what comes back to the scratchpad file before editing. Republish the file after every
change, so the page is never behind the draft. Load the `artifact-design` skill before the first
publish of a session.

The draft page shows the card with its length, the whole hidden layer, any gap found (below), and its
state: draft, approved or published.

Directly above the `secret` paragraph, the page gives one sentence stating the secret and the
twist, so the maintainer can judge both without reading the paragraph. The sentence is a page aid
only and does not go in the sealed entry. Rewrite it whenever the secret changes.

## Cast pictures

`tools/story-image.py` sends a prompt to the OpenAI Images API with the OpenAI key d47 already
holds (`openai.apiKey`, decrypted in memory from the installed app's `secrets.json`, then
`dev-install`'s). Never print, copy or write out the key. Each call is billed to that key.

```bash
python tools/story-image.py --file <scratchpad>/<story-id>.<cast-id>.txt --name <story-id>.<cast-id> --out <scratchpad>/images
```

- One picture per member, never more: the script's default of one, written as
  `<story-id>.<cast-id>-1.png`, square, at the default `high` quality and the default model
  `gpt-image-2.5-flare`. `--quality low` is for trying a prompt; `--model` and `--list-models`
  pick another model. A romantic lead gets one for each version, named `.for-man` and
  `.for-woman`.
- Generate once the cast is settled, not every round; a story that went straight to the draft
  generates them with the first draft. Regenerate only the members whose prompt
  changed or whose picture the maintainer turned down, one picture each time.
- Show each picture on the draft page under its member's prompt, embedded as a data URI, and look
  at it before showing it: a picture with text, a logo, a present-day setting or the wrong person
  is regenerated, not shown.
- At step 6 each member's picture is copied into the story folder as `<story-id>.<cast-id>.png`.

## The steps

1. **Pitch the story** as the pitch section says, and stop for his accept or reject. Write nothing
   else until he accepts it; on a reject, pitch again with his notes. When the argument supplied
   everything (Straight to the draft), skip this step, and step 4 generates the pictures with the
   first draft.
2. **Write both layers** to `card.json` and `hidden.json` in the story folder,
   `<scratchpad>/<story-id>/`, outside the repository. Never write hidden text into the tree:
   `NoSealedTextAppearsInTheTreeTests` fails on any hidden sentence of 24 characters or more in a
   repository file.
3. **Check for gaps.** Where the story needs something the format or rule 5's beat kinds cannot
   express, record it on the draft page as a gap and name the issue it would change. Do not
   invent a kind. A finale that needs far flying outside a span is a gap against #728 until that is
   decided.
4. **Publish** both layers on the story's draft page. Once the cast is settled,
   generate the cast pictures and add them to it.
5. **Revise** on his notes, republishing the draft page after each round, until he approves the
   story. Nothing is published to the release before then.
6. **Publish on his word.** Copy each member's picture into the story folder, then run

   ```bash
   python tools/publish-story.py <scratchpad>/<story-id> --dry-run
   python tools/publish-story.py <scratchpad>/<story-id>
   ```

   The dry run checks the card, the hidden entry and the pictures and lists the files; a fault is
   printed by id and field and nothing is uploaded. The second command is a GitHub write: run it
   only after he says to publish. In a cloud session, whose GitHub access refuses release uploads
   (HTTP 415), add `--via-actions --branch <the session's designated branch>`. A local session
   uploads directly while holding `.git/d47-merge.lock`, taken and released as `/implement`'s
   **Merging into main** does: the direct upload is not serialised and can drop another story's
   `index.json` entry. With `--via-actions` the files and the card
   are pushed to `story-upload/<story-id>/` on that branch, and `.github/workflows/publish-story.yml`
   runs one publish at a time from a queue: it uploads the files, adds the card to `index.json` by
   id with its number, and removes the files from the branch. The script waits for its own run and
   fails unless that run succeeds. Then republish the draft page marked published and delete the
   scratch files: the story folder, the draft page's HTML file and the generated images.

Publishing changes nothing in the checkout. A story that seems to need a code change is a gap:
record it on the draft page and name the issue (step 3).

## Surprise stories

The maintainer can ask for stories he does not read: premises written without being shown to him,
reviewed by ChatGPT and a Sonnet subagent, then written and published unseen. The rest of this skill
applies except where this section says otherwise.

### Keep them from him

- No premise, title, name, secret, twist, cast picture or image prompt appears in chat, in a
  `/voice` sentence, in a report, on an artifact or in the repository. A story is named
  only by its id: level letter (`N`, `M`, `E`), length (`3D`, `1W`, `2W`, `1M`, `3M`, `6M`, `1Y`)
  and slot (`A`, `B`), as in `N-3D-A`.
- Plain text exists only in the scratchpad and in the inputs and outputs of tool calls. Tell him
  once per session, in one line, that those calls hold it.
- A report gives ids, counts, verdicts, scores, rule numbers and issue numbers, nothing more.

### The premise rounds

1. Write the premises in this session, as JSON lists in `<scratchpad>/premises/`, against the
   twelve rules and the catalog counts the pitch uses. Spread genres and cores across the batch, mix
   the two twist kinds, and keep the two premises in a slot apart in genre and core. Each premise
   has `id`, `level`, `length`, `genre`, `core`, `romance`, `title`, `tone`, `beacon`, `situation`,
   `fills`, `stakes`, `hook`, `secret`, `twist`, `twistKind`, `guesses` (the three of rule 11) and
   `places`. ASCII only.
2. Encode the round:

   ```bash
   python .claude/skills/storytime/premise-packet.py encode <scratchpad>/premises --round N --out <scratchpad>/d47-premises-roundN.txt
   ```

   From round 2, pass `--changes` (a JSON object of id to what changed and why) and `--settled`
   (a JSON list of ids).
3. Publish the packet page: an artifact whose publish `description` starts `d47 surprise premises`,
   holding the steps for the maintainer, `reviewer-prompt.md` with a copy button, and the packet
   with copy and save buttons. It holds base64 and the prompt only. Republish it each round; it is
   where a later session reads the packet from. Send the packet file with `SendUserFile` too, so he
   can attach it.
4. He gives the prompt and the packet to each reviewer and brings back the replies. Save each to
   the scratchpad and tally them:

   ```bash
   python .claude/skills/storytime/premise-packet.py tally <reply>... --round N --out <scratchpad>/reviews-roundN.json
   ```

   A reply that does not decode is reported by reviewer name, and he asks that reviewer again.
   The second reviewer is a Sonnet subagent run in this session. It works from plain files in the scratchpad, in two phases, briefed by
   `sonnet-reviewer.md` beside this file. In the first it sees only what a card would show (title,
   genre, tone, level, length, beacon, situation, hook and stakes) and records three guesses per
   id. In the second, sent as a message once the guesses are on disk, it gets the full premises
   and reviews them against its guesses, reporting a specific match (it named the secret) apart
   from a shape match (only the kind of reveal). Start a fresh one each round. Convert its JSON to
   reply lines and tally it with ChatGPT's.
5. Before encoding a round, the `stakes` and `hook` of every premise are written as card text a
   player could read at the pick: they share no distinctive noun with the premise's own secret or
   twist. Each premise's `guesses` are the three the last Sonnet blind pass recorded for it, and
   its twist is none of them, nor a specific match to any of them. No premise has the same genre,
   core and length as a published card. Twist kinds stay near half and half at each level.
6. Freeze what is settled. A premise kept by at least one reviewer, with no replace, rule
   violation or specific twist match against it, is left untouched and listed in `--settled`.
   Change only the rest.
7. Read the decoded reviews, revise or replace the premises, and encode the next round.

A premise is settled when at least one reviewer says `keep`, neither says `replace`, and no entry
cites a rule other than 11 or reports a specific match; the tally applies all four. A settled
premise is reopened only for a rule violation or a specific match, and every reopened id goes
in `changes`, since a reviewer skips what is in `settled`. The rounds
end when every premise is settled, or after round 4. The last packet is then final, and the packet
page says so. Premises still unsettled after round 4 are revised once more on the reviewers' notes
and go into the final packet.

### Writing one

`/storytime <id>` writes that premise's story:

- Read the packet page with the Artifact tool's `read` action and decode the final packet. No
  pitch and no stop for an accept: the reviewers' agreement stands in for it. An id is already
  published when its premise's title is in the `index.json` of `stories-3` or `stories-1`.
- No draft page. The layers live only in `<scratchpad>/<story-id>/`.
- Before step 6, check the draft against all twelve rules and every place name, and fix what
  fails. Nobody else reads it.
- `/storytime <id>` is his permission to generate the cast pictures and to publish to
  `stories-3`. Ask nothing: generate the pictures, look at each one and show none of them, then
  run the dry run and publish (`--via-actions` in a cloud session; a local publish holds
  `.git/d47-merge.lock`).
- Never open, republish or `SendUserFile` the packet page or any other artifact or file for a
  surprise story. After publishing, delete the scratch files.
- The report gives the id, published or not, any fault by id and field, and any gap by issue number.

## Finishing

A turn that hands the story back for review, or publishes it, ends with the `/voice` sentence
as its last tool call, then the written report: the draft page link, what changed this round, and
any gap found. A surprise story's report is the one in Writing one, with no link.
