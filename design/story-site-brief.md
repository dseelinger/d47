# Story site: brief for Claude Design

This brief goes to Claude Design. It is not a finished design. Finished designs are in `design/handoff/`.

## What to draw

Redesign the story site, the local website where the author of d47's stock stories gives a story its pictures, voices and recordings, and publishes it. Its features stay. Its layout and look are new.

Draw two or three layouts for the story page, then the remaining screens in the one that is chosen.

## The design system

Use the **Directive 47** design system: https://claude.ai/code/artifact/60936446-dcb6-48f4-81b0-b33dea16afa0

- Elite theme only, with no theme switch.
- Use its components before drawing new ones: TileButton, TextBox, CheckboxTile, Dropdown, Segmented, Modal, Notice, WaitMark, StoryCard, and the section heads and tables in its README.
- Keep its rules: 44px controls, zero radius, dialogs of 640px at most, mono numbers, uppercase Saira for labels and Sintony for prose.
- Colour by its roles. Red is for failures and destructive actions. A file that has not been added yet is not a failure, so choose its colour from the roles and say why.
- Never show a state by colour alone. It also has a word.

The site may need parts the system does not have: an audio player, a place to drop a picture, a row of candidate pictures. Draw those as new components in the same language.

## Who uses it, and where

- One person, the author, on the Windows PC the site runs on.
- A desktop browser window about 1280px wide. No phone, no headset, and none of d47's tabs or panels.
- The author writes the story in `story.md`, in their own editor. The site reads that file and never edits it.

## What is wrong now

The page is one long column: every picture, then every voice, then every line.

1. **Nothing shows what is left.** The top says "1 file still needed" but not which file. The author has to scroll the whole page to find it.
2. **Rows do not show what they are for.** A row's name is small and grey, and the prompt box under it has no heading. The author made a spoken line's picture in the row above, which was a character's portrait.
3. **The refusal does not help.** Pressing Publish with a picture missing says `The picture for "…" is missing.` and quotes the author's note for that picture. It does not say that the picture belongs to a spoken line, or which line, and it does not lead to the row.
4. **Finished work takes as much room as unfinished work.** A picture that is already chosen still shows its prompt, its cast boxes and every candidate.
5. **Every speaker repeats every voice control**, even when the voice is chosen.
6. **A line is split across the page.** Its picture is near the top, its voice in the middle and its recording at the bottom.
7. **Publish looks ready when it is not.**

## What the design has to do

- Show the story in its own order: beat, chapter, then the lines. Each line shows its speaker, its text, its picture if it has one, and its recording.
- Keep what belongs to the whole story apart from the lines: the cover, the portraits and the voices.
- Always show what is still needed, by name. Pressing an item goes to the place that fixes it.
- Head each place for a picture with what it is for, such as "Portrait of Pat Sample" or "Picture for Pat Sample's line", with the line's text beside the second.
- Reduce finished work to the result and one way to change it. Unfinished work shows its tools.
- Show whether the story can be published before Publish is pressed.
- Stay usable in a long story. Draw it with 6 cast members, 150 lines and 20 line pictures.

## The screens

### 1. All stories

- The folder the stories are in.
- Each story: its title, its id, and its progress, such as "2 faults · 14 files still needed" or "No faults · Nothing more needed". A story can also be being checked, or have failed to be checked.
- New story: a title, an id (lower-case letters and numbers joined by hyphens) and a genre from ten. All three are required. A **Start from** choice, **Whole template** (chosen at first) or **Minimal story** (one beat, one chapter, one objective).
- Whole template: opens the text of the template, read-only, scrolling and selectable, with a **Copy** button that says whether it copied.
- No stories yet.

### 2. The story

**Top of the page**

- The title, the way back to All stories, and the progress.
- Open story.md, and Check again. The site also checks the file by itself after each save.
- Publish. Once the story is published it is Publish again, beside Withdraw and "Published as number 7."
- Faults and warnings, each with its line number in `story.md`. A fault stops publishing and a warning does not.
- A message when the last action failed. It has to be seen wherever the page is scrolled to.

**Pictures**

There are three kinds:

| Kind | Shape | How many |
| --- | --- | --- |
| Cover | 2:3, at least 1024 × 1536 | One |
| Portrait | Square, at least 1024 | One for each cast member. The Narrator, the core and the Commander have none. |
| Line picture | Square, at least 1024 | One for each line that asks for one. The author's note says what it shows. Lines with the same note share one picture. |

A line without its own picture shows its speaker's portrait in d47.

Each picture can be:

- Added or replaced from a file, by choosing it or dropping it on the place. A picture of the wrong shape or size is refused with a sentence that gives its size. Pictures are never cropped, on the site or in the design.
- Made on the PC, from a prompt and up to two cast members whose portraits the model is shown. The first one chosen is "first reference image" and the second is "second reference image", because the prompt refers to them by those names. Only cast members who have a portrait can be chosen. The Commander is listed with them in every story, has a portrait that d47 ships, and counts as one of the two.
- The prompt starts from the author's words in `story.md`: `cover:` for the cover, the cast member's `looks:` for a portrait, and the note for a line picture. It starts empty without them. For the cover and a line picture, the first two people those words name who have a portrait start chosen, and the prompt says which reference image each is. Anyone else they name who has `looks:` has those words added. Both follow `story.md` and new portraits until the author types in the prompt or changes a choice. Once pictures have been made, both start as they were last used. What the box shows is exactly what the model is given.

Make three pictures adds three candidates, newest first. Earlier candidates stay. Each has Use or In use, and opens at full size.

**Voices**

Each speaker who has lines needs a voice: the Narrator, the story's core, the Commander, and cast members. A speaker with no lines needs none.

- The Narrator's voice and each core's voice are shared by every story. The Commander's voice and a cast member's voice belong to this story.
- A voice comes from a sample. There are three ways to make one:
  - From a sound file, with a start time.
  - Record from Windows, which records what the PC is playing until it has heard enough speech. It shows the device and the seconds of speech so far, and can be cancelled.
  - Invent three voices, from a written description.
- Every sample can be played. Hear this voice has the sample read a line aloud, as it would sound in the story. The author types the line or steps through that speaker's own lines.
- A sample copied from real sound can have its words written down, which improves the copy. Saving the words adds a new sample and keeps the old one.
- Use this voice makes a sample the voice. When that replaces recorded lines it asks first, and says how many. For a shared voice it lists each story with its count, and names any story it could not check.

**Lines**

- How many lines are recorded, such as "131 of 150 lines recorded."
- Record makes every line that has no recording. Pause stops after the batch in progress.
- Play for one line, Play all for a chapter, and Stop playing. The line that is playing is marked. Play all leaves out lines with no recording and says how many.
- Record again makes another take of one line. When a line has more than one take, each shows its number and length, with Play and Use this take, or In use.
- A take that reached the length limit is marked and is not used by itself.
- After recording, the site makes MP3 files and shows how many are left.

### 3. The publish dialogs

- **Publish:** the title, the number it is published as, and each file with its size. Nothing is sent until the second Publish is pressed.
- **Changed since the list was made:** the same dialog with the new list.
- **Not sent:** everything that stops it, each item leading to its place on the page.
- **Withdraw:** says that the story leaves the list d47 downloads from and that its files stay.
- Sending, and a failure while sending.

## States to draw

Work on the graphics card runs one job at a time, so most waits have a reason the author needs to see:

- Waiting because Elite Dangerous is running. The work starts when the game closes.
- Waiting for another job: another speaker's samples, a line being read, pictures, or another story's recording.
- Loading the model, which takes a while.
- In progress with a count, such as "1 of 3 pictures made."
- Pausing or stopping.
- Failed, with the reason, such as too little free memory on the graphics card.
- Not possible at all: the voice program or the picture program is not installed. Voices, recordings or pictures then have a message in place of their tools. Adding a picture from a file still works.
- The story names no core yet, so the core has no voice controls.
- Another speaker is being recorded, so Record from Windows is disabled.
- The story is being checked, or could not be checked.
- The site itself has stopped running.

The page updates itself every second. What the author is typing or playing must not move or reset, so reserve room for messages that come and go.

## Please draw

1. The story page in two or three layouts, with the same sample story part way through: cover chosen, one portrait missing, one line picture missing, one speaker with no voice, and some lines not recorded.
2. In the chosen layout:
   - a story just created, with everything missing
   - a finished story that is ready to publish, and the same story published
   - a story with faults
   - making pictures: waiting for Elite Dangerous, in progress, three candidates, and failed
   - choosing a voice: no samples, and several samples with one in use
   - a line with three takes
3. All stories, with New story.
4. The publish dialogs.

Use placeholder text. Name the cast "Pat Sample" and "Sam Example", and write lines as "[Line 12: one sentence.]". The stories are written by a person, so do not write story text, taglines or blurbs.

## Not part of this

- Editing the story's text on the site.
- New features. Where a layout needs something the site cannot do today, note it on the canvas.
- d47's own story pages, which the StoryCard card covers.
