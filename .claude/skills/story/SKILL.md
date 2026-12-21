---
name: story
description: Convert a stock story that the maintainer wrote as plain prose, in a Markdown, text or Word file, into its story.md. Keeps his words, gives each line its speaker, turns bracketed notes into objectives, and puts every question and suggestion in one list before it writes. Run again on changed prose, it changes only what the prose changed. Use when the user invokes /story <file>, or says "convert this story", "turn this prose into story.md", "I changed the prose, update the story".
---

# Story

`/story <file>` takes a `.md`, `.txt` or `.docx` file of prose and writes
`C:\dev\d47\stories\<id>\story.md`. With no file, ask for one.

You convert the story. You do not write it or improve it. When a passage seems weak or wrong, convert it as it is.

## Where the text may go

- No text of the story goes into the repository, an issue, a commit or a memory file, and no name from it does.
- Work in the session's scratchpad folder. Never put a draft under the repository.
- `C:\dev\d47\stories` is not backed up. Write only `story.md`, `prose-converted.*` and `earlier\` there. Never
  delete or move anything else in it, and never edit the maintainer's own prose file.

Invoking the skill is the maintainer's go-ahead to write those files. A suggestion still needs his approval first.

## 1. Read

Read the format in `tools/D47.StoryBuild/story-template.md`. Its comments say what every heading and key takes,
and list the objectives and their fields.

Print the prose as plain text, in the Bash tool from the repository's root. It reads a Word file with pandoc:

```bash
python tools/story-site/prose.py text "<file>" > "<scratchpad>/prose.txt"
```

A note in brackets that begins with "Unfinished", such as `[Unfinished: more chapters to come]`, marks a story that is
published before it is complete. The script stops at the end of the chapter that has the note, and prints on standard
error which chapter that is and which headings it left out. If it took a scene's heading for the chapter's, stop and ask
him to put the note straight under the chapter's heading. Convert only what is in `prose.txt`. Do not read, convert or
ask about the chapters after it.

Read all of `prose.txt`. Then find whether the story was converted before: a folder in `C:\dev\d47\stories` whose
`story.md` has this story's title or id.

- No folder: this is a first conversion.
- A folder with `prose-converted.*`: go to **Again, on changed prose**.
- A folder with a `story.md` and no `prose-converted.*`: this skill did not write it. Ask whether to replace it,
  with the other questions. If he says yes, it goes in `earlier\` like any other.

## 2. Draft

Write the draft to `<scratchpad>/draft/story.md`. Leave out the template's comments and its Genre section. Put each
spoken line on one line of the file, with a blank line before it.

**Speakers.** Narration is `narrator:`. Dialogue goes to whoever says it: a cast id, `core` or `cmdr`. Make each
paragraph of narration and each speech its own line. Cast blocks go in for everyone who speaks, `### cmdr` with no
keys. When the text does not settle who speaks, ask. Narration in the first person, and thoughts that nobody says
aloud, are questions: the Narrator or that person.

**Words.** Keep every spoken word, in order, unchanged: no correction of spelling or grammar, and no joining,
trimming or smoothing. There are two exceptions:

- The name that the prose has for the Commander becomes "Commander" when somebody is speaking to them, and "the
  Commander" otherwise. This goes for the blurb, the tagline and `why:` too.
- A placeholder for the Commander's name, `{commander}`, `{commander-first}` or `{commander-last}`, stays as it is
  written, in a spoken line only. The voice reads "Commander" for it. Where narration then needs "the Commander" when it
  is read aloud, as in `narrator: {commander} docked.`, add `say: The Commander docked.` under it, and list it as a
  suggestion. A placeholder in a title, the blurb, the tagline or `why:` is a question.
- A tag that only says who spoke is dropped. `"Dock it," Mara said, "and wait."` is `mara: Dock it, and wait.`
  A tag that says anything more, such as what they did or how or where they said it, is a Narrator line of its own, in
  its place, with all its words: `"Dock it," Mara said, wiping her hands.` is `mara: Dock it.` and then
  `narrator: Mara said, wiping her hands.`

Quotation marks around a speech go, and emphasis marks go. A comma left at the end of a line becomes a full stop. All
other punctuation stays. A line over 900 characters is split between sentences into lines of the same
speaker. Leave one sentence over 900 as it is and list it. Do not add `say:`; that is his to add, except the one for a placeholder above.

**Objectives.** A note in brackets, such as `[dock at Jameson Memorial, Shinrarta Dezhra]`, is an objective, in the
place where it stands. A note that is plainly about something else, such as a picture or the core, is used for that.
Where the prose has the Commander do something the game can see and no note says so, infer the objective, and show it
as inferred. A chapter with no objective is a question. Never invent one.

Somebody has to tell the Commander what to do, in a line before the objective is done. If nobody in the prose does,
ask for the line. Do not write it.

**Order.** Lines are said in this order: what starts (story, beat, chapter, objective), then what ends (objective,
chapter, beat, story). Words before the place where an objective is done go under its `starts:`, or the chapter's.
Words after it go under its `ends:`, or the next objective's `starts:`.

**Unfinished.** Where the prose has the "Unfinished" note, put `unfinished:` beside the story's own `starts:`. All of
the chapter that has the note is converted, the text below the note too. That text belongs to the chapter, unless the
note says that it goes under `unfinished:`. Do not write the story's `ends:`, or the last beat's `ends:` while the beat
may get more chapters, and do not suggest an ending. Keep a story's `ends:` that the present `story.md` already has. A
`story.md` that has `unfinished:` when the prose no longer has the note loses it and its lines.

**Beats and chapters.** Use the prose's own parts and chapters. Where it has none, suggest them. A beat has one of
the template's fifteen names.

**Pictures.** Write `looks:` for each character, `cover:`, and one `image:` for each scene, under the scene's first
line. A scene ends where the place, the time or the people change. Take what they show from the prose, and add detail
where a picture needs it: the light, the setting, where people stand. Each describes a photorealistic picture, as a
photograph taken there, set in space or on Elite Dangerous's worlds, ships and stations. No drawn or painted style, no
lettering, and nothing the plot has not shown yet. Name a character by their id or full name, and the Commander as
"Commander". The Commander's face is never seen.

The picture model draws the present day unless it is told otherwise. Every `looks:`, `cover:` and `image:` says "science
fiction" and names at least one thing that shows it: in what people wear or carry, in the place around them, or both. A
`looks:` puts it in the clothing or equipment, since a portrait shows little else. Name the thing itself, such as a
pressure suit with a sealed collar, a holographic chart or a bulkhead door. "Futuristic" alone is not enough, and neither
is an ordinary item such as a white coat, scrubs, an office suit or a tablet.

**Everything else.** Titles, `tagline`, the blurb, `why:`, `role:` and `who:` use his words where the prose has them.
Where it does not, and for `id`, `genre`, `which:`, `boards:` and `leaves:` when the prose does not settle them, write
a suggestion. `who:` is read by the model that answers as the character, so it leaves out what they must not give
away.

## 3. Check the draft

Build the checker once a session, then run it on the draft and compare the words. Use the Bash tool, which writes the
report as UTF-8. Give `--commander` once for each name the prose has for the Commander, such as a full name and a first
name:

```bash
dotnet build tools/D47.StoryBuild -c Release -o "<scratchpad>/storybuild" --nologo -v quiet
"<scratchpad>/storybuild/d47-story-build.exe" check "<scratchpad>/draft" --json > "<scratchpad>/report.json"
python tools/story-site/prose.py compare "<file>" "<scratchpad>/report.json" --commander "<name>"
```

`check` looks up every system and station, so it needs the network. Fix each fault that has one right answer. A place
that does not exist is a question: ask for the name, never guess another place.

Go through every difference that `compare` prints:

- **Dropped** may hold only tags that say who spoke, and parts of the prose that are not spoken, such as a blurb.
- **Added** may hold only lines that he gave or approved.
- **Changed** may hold only a capital at the start of a line that begins partway through a sentence.
- **Names for the Commander** are right as "Commander" or "the Commander", and a placeholder is right kept as it is.
  Where the name stands unchanged under any heading, or is in a line of the draft, fix it.
- **Headings** and **Notes in brackets** are not spoken. Check that each note was used.

Put back any other word. Run both again until only these are left.

## 4. Ask, once

Put every question and suggestion in one numbered list, in one message, so that he can answer by number. Do not use a
question tool that splits them up. For each one, say where it is in the story. Mark each as a question, a suggestion or
an inferred objective, and write a suggestion out in full. Say that "yes to the rest" approves every suggestion he
does not name.

If the prose has the "Unfinished" note, say above the list which chapter the story stops after and which headings were
left out, as the script printed them. He can then see whether it stopped in the right place.

Below the list, show what `compare` printed under Dropped, Added and Changed, in full, how many times the
Commander's name became "Commander", and how many placeholders were kept.

Then stop and wait. Nothing is written to the stories folder before he answers.

## 5. Write

Put his answers in the draft. A line he gives goes in with his words. What he did not answer or approve stays as a
placeholder in angle brackets, such as `why: <the reason>`, which `check` lists as not filled in.

Run `check` and `compare` on the draft again. Then, in `C:\dev\d47\stories\<id>\`:

1. If there is a `story.md`, copy it and `prose-converted.*` to `earlier\<yyyy-MM-dd-HHmmss>\`, and confirm that the
   copies are there.
2. Write the draft to `story.md`, as UTF-8.
3. Copy the prose file to `prose-converted.<its extension>`. Delete one left with another extension once step 1 has
   copied it.

Run `check` on that folder, and fix and repeat until no fault is left that you can fix.

Report the path, the faults that are left with their line numbers, and what `compare` printed under Dropped, Added
and Changed if it is different from what he saw. Quote his text only in this chat.

## Again, on changed prose

A recording belongs to its speaker and its exact words, and a picture to its exact `image:` words. A line or `image:`
that stays the same to the letter keeps them, and one that changes at all loses them.

1. Print both versions and compare them:

   ```bash
   python tools/story-site/prose.py text "C:/dev/d47/stories/<id>/prose-converted.<ext>" > "<scratchpad>/before.txt"
   git diff --no-index --word-diff "<scratchpad>/before.txt" "<scratchpad>/prose.txt"
   ```

2. Copy the present `story.md` to `<scratchpad>/draft/story.md`, and edit only the lines, objectives and headings that
   the changed prose belongs to. He may have edited `story.md` by hand: keep his edits, his `say:`, and the lines and
   suggestions he approved before. Where the prose changed under an edit of his, ask which he means.
3. Leave `looks:`, `cover:` and every other `image:` alone unless the prose changed what they show. A new scene gets a
   new `image:`.
4. Go on from **Check the draft**. `compare` still lists the differences that he approved before; say which ones
   are new. Ask only about what changed.
5. Before writing, compare the present `story.md` with the draft with `git diff --no-index`. Put back any changed line
   that the prose did not ask for.

After writing, also report how many spoken lines and `image:` lines changed, since those need a new recording or
picture.
