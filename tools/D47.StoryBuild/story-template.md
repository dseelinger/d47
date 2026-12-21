# <Story title>

<!--
HOW THIS FILE WORKS

Text inside these comment marks is never read, spoken or published. Delete the comments or keep them.
Replace everything in <angle brackets>. Leave out any line marked optional that you don't need.

Headings and the words before a colon are fixed. Everything after the colon is yours.

No picture or sound file is named here. The story app reads this file and asks you for what it needs:
  - a cover picture
  - a portrait for each of your characters
  - a picture for each line that has "image:" under it
  - a voice for each speaker, and a recording of every spoken line

SPOKEN LINES

A spoken line is one paragraph that starts with who says it:

    narrator: The Narrator speaks.
    core: The story's core speaks.
    cmdr: The Commander speaks.
    mara: One of your characters speaks. "mara" is the id you give them under Cast.

Where this file says <speaker>, put any of these.

Two optional lines can go straight under a spoken line:

    say:    the same line, spelled the way it should sound. The panel still shows your line as you wrote it.
    image:  a few words on what this line's picture shows. The app asks you for the picture.
            Without it, the speaker's portrait is shown. The picture's prompt starts from these words. Name a
            character by their id or full name, and the app shows the picture model their portrait.

Every spoken line is recorded before the story is published, so:
  - The Commander's name is written as one of these. The panel shows the player's name there, and the voice reads
    "Commander" for any of them. "Commander {commander-last}" is read as one "Commander".
        {commander}         the full name
        {commander-first}   the first word of the name
        {commander-last}    the last word of the name
    Where the line needs other words when it is read aloud, put them in "say:", for example
        narrator: {commander} docked.
        say: The Commander docked.
  - No line can name a station you asked d47 to find (see Places, below).
  - { and } are not allowed in a spoken line, except in those three, and not in "say:" at all.

WHEN LINES ARE SAID

The story and every beat, chapter and objective can have lines when it starts and lines when it ends:

    starts:

    core: <said when it starts>

    ends:

    core: <said when it ends>

They go straight under the heading they belong to, above anything inside it. Each takes as many lines as you
like, from any speaker. All of them are optional: leave out "starts:" or "ends:" and nothing is said there.

When several end together, the order is objective, chapter, beat, story.
When several start together, the order is story, beat, chapter, objective.
Finishing the last objective of a beat can play six sets in a row, so one or two of them is usually enough.

PUBLISHING A STORY BEFORE IT IS COMPLETE

To publish a story whose last chapters are not written yet, put "unfinished:" beside the story's own "starts:" and
"ends:". It goes nowhere else:

    unfinished:

    narrator: <said when the last published chapter is done>

It takes as many lines as you like, or none. They are said after the last chapter's and its beat's. The story's own
"ends:" lines are left out until you delete "unfinished:" and its lines. A player who has done every published chapter
waits there, and the next chapter starts when you publish it.

  - Add new chapters after the published ones.
  - Leave out the last beat's "ends:" while the beat may get more chapters. Otherwise it is said twice.
  - Publish the ending with at least one new chapter. Without one, a player who is waiting never hears the "ends:" lines.

NOTES

A paragraph that starts with "note:" is for you alone. It can go under the genre, or any beat, chapter or objective.
It is never published and never given to a model.
-->

id: <lower-case-words-joined-by-hyphens>
tagline: <one short sentence that sells the story>
genre: <genre>
cover: <what the cover picture shows; optional>

<!--
genre    Monster in the House, Golden Fleece, Dude with a Problem, Whydunit, Buddy Love,
         Rites of Passage, Fool Triumphant, Institutionalized, Out of the Bottle, Superhero

cover    optional. What the cover picture shows, in a sentence or two. The story app starts the prompt for the
         cover from it. Name a character by their id or full name, and the app shows the picture model their
         portrait. It is never published.
-->

<!-- Said when the whole story starts, before the first beat, and when it ends, after the last. -->

starts:

<speaker>: <line; optional>

ends:

<speaker>: <line; optional>

## Genre

<!--
Prompts for the genre you named above. Keep that one and delete the other nine.
Everything in this section is private, like any other note: never published, never given to a model.
-->

### Monster in the House

<!-- Something dangerous, and no way to leave it behind. -->

note: The monster. <What is hunting people, and what does it want? It can be a person, a machine or an idea.>

note: The house. <What place or situation traps everyone with it? Why can't they just jump out?>

note: The sin. <Who let it in, and what did they do? How is the Commander tied to that?>

### Golden Fleece

<!-- A journey for a prize, where the journey turns out to matter more. -->

note: The road. <What is the route, and what marks progress along it?>

note: The team. <Who comes along, and what does each bring that the others lack?>

note: The prize. <What are they after, and what do they come away with instead?>

### Dude with a Problem

<!-- An ordinary person in sudden, serious trouble. -->

note: The innocent hero. <Why did the Commander do nothing to deserve this?>

note: The sudden event. <What happens, without warning, that pulls them in?>

note: Life or death. <What is lost if they fail, and what keeps the pressure on?>

### Whydunit

<!-- A mystery where the reason matters more than the culprit. -->

note: The detective. <Why is the Commander the one asking, and what makes them unready for the answer?>

note: The secret. <What is the truth, and why was it buried? In what order do the clues uncover it?>

note: The dark turn. <Which rule does someone break to get at the truth, and what does it cost?>

### Buddy Love

<!-- Two who are better together, and something that keeps them apart. It need not be romance. -->

note: The incomplete hero. <What is missing from the Commander's life, or from the one they meet?>

note: The counterpart. <Who supplies it, and why are they such an unlikely match?>

note: The complication. <What pulls them apart, and is it the same thing that brought them together?>

### Rites of Passage

<!-- Someone facing a hard part of life that everyone faces. -->

note: The life problem. <What is it: grief, ageing, separation, addiction, growing up? Who has it?>

note: The wrong way. <How do they avoid it, and who is hurt by that?>

note: The acceptance. <What hard truth do they finally accept, and how do we see that they have?>

### Fool Triumphant

<!-- Someone underestimated takes on people who think they matter more. -->

note: The fool. <Who is overlooked, and what strength does nobody notice?>

note: The establishment. <Which group looks down on them, and who in it sees the threat first?>

note: The transmutation. <What new name, role or disguise do they take on, and what happens when it slips?>

### Institutionalized

<!-- One person and the group they belong to. -->

note: The group. <Which family, squadron, company or Power is it, and what does it ask of its members?>

note: The choice. <What forces someone to decide between the group and themselves?>

note: The sacrifice. <What is given up: the group, the person, or the belief that held them together?>

### Out of the Bottle

<!-- A wish or a curse changes everything for a while. -->

note: The deserving hero. <Who needs this, or has it coming?>

note: The spell. <What changes, what are its rules, and what would explain it in this galaxy?>

note: The lesson. <What do they learn that lets them do without it?>

### Superhero

<!-- Someone extraordinary among people who are not. -->

note: The special power. <What can they do that nobody else can, even if it is only a mission or a belief?>

note: The nemesis. <Who opposes them with equal force, and what do they lack that the hero has?>

note: The curse. <What does the power cost them, and what can they never have because of it?>

## Blurb

<Why a player would pick this story, like the back cover of a novel. Give nothing away.>

## Cast

<!--
Everyone who speaks. Delete the block of anyone who has no line in this story.

The narrator and the core have the same voice and portrait in every story, so they need less than your own
characters do. The core block names which core it is:
warden, cora, analyst-prime, llamo, sentinel, kex, mender, cartographer, quartermaster, archivist

cmdr is the Commander. Nothing goes under that heading. They look the same in every story: a pilot in a dark segmented
flight suit with small blue lights, and a helmet with black glass, with no face visible. d47 has that portrait. You
give them one voice for this story, and every player hears it, whether the player is a man or a woman. They cannot be
in boards or leaves.

d47 does not introduce your characters. Have someone say who they are in a line.

Each of your own characters has a block with these:

role     who they are to the Commander
who      who they are, in a sentence or two. Say whether they are a man or a woman. A model reads this when
         the Commander talks to them, along with the chapters they have been in so far, and to suggest a
         voice for that. Leave out anything they must not give away.
looks    optional. What they look like, in a sentence or two. The story app starts the prompt for their portrait
         from it, and adds it to a picture that names them when their portrait is not used there. It is
         never published, and the model that answers as them never reads it.
link     optional. How strong their comms signal is, from 0 (barely there) to 1 (clear).
         Leave it out for someone heard in person.
-->

### narrator

### core

which: <core id>

### cmdr

### <cast-id>

name: <name as shown>
role: <who they are to the Commander>
who: <who they are>
looks: <what they look like; optional>
link: <0 to 1; optional>

### <cast-id>

name: <name as shown>
role: <who they are to the Commander>
who: <who they are>
looks: <what they look like; optional>

<!--
BEATS, CHAPTERS AND OBJECTIVES

A beat has one or more chapters. A chapter has one or more objectives. Everything plays in the order it
is written here, and each chapter starts as soon as the one before it is done.

All fifteen Save the Cat beats are below, in order, each with prompts and one blank chapter. Copy the chapter
block for a beat that needs more. Delete a beat you don't use.

d47 does not read objectives aloud. Have someone say what to do under the objective's "starts:". The objective
also shows on the panel.

boards   optional. Cast ids who come aboard the ship here. Goes under a chapter or an objective.
leaves   optional. Cast ids who leave the ship here. Goes under a chapter or an objective.

A CHAPTER WITH EVERYTHING IN IT, to copy from:

    ### Chapter: <title>

    note: <for you alone>
    boards: <cast-id>

    starts:

    core: <line>

    <cast-id>: <line>
    image: <what the picture for this line shows>

    <cast-id>: <a line with a hard name in it>
    say: <the same line, spelled the way it should sound>

    ends:

    core: <line>

    #### Objective: <title>

    do: dock
    system: <system name>
    station: <station name>
    why: <the reason, as the panel shows it>

    starts:

    core: <line that says what to do>

    ends:

    <cast-id>: <line>

AN OBJECTIVE WITH SEVERAL STEPS. It ends when the last step is done. Its lines go above the steps.

    #### Objective: <title>

    starts:

    core: <line that says what to do>

    ends:

    core: <line>

    ##### Step

    do: arrive
    system: <system name>
    why: <the reason>

    ##### Step

    do: scan
    system: <system name>
    body: <body name>
    why: <the reason>

"do:" takes one of the objectives listed at the end of this file.
-->

## Beat: Opening Image

<!--
Usually one chapter.
  - What does the Commander's life look like before any of this starts?
  - What will have changed by the Final Image?
-->

note: <your answers; optional>

starts:

<speaker>: <line; optional>

ends:

<speaker>: <line; optional>

### Chapter: <title>

starts:

<speaker>: <line; optional>

ends:

<speaker>: <line; optional>

#### Objective: <title>

do: <objective>
why: <the reason, as the panel shows it>

starts:

<speaker>: <line that says what to do; optional>

ends:

<speaker>: <line; optional>

## Beat: Theme Stated

<!--
Usually one chapter.
  - Who says what the story is really about, without the Commander seeing that it matters?
-->

note: <your answers; optional>

starts:

<speaker>: <line; optional>

ends:

<speaker>: <line; optional>

### Chapter: <title>

starts:

<speaker>: <line; optional>

ends:

<speaker>: <line; optional>

#### Objective: <title>

do: <objective>
why: <the reason, as the panel shows it>

starts:

<speaker>: <line that says what to do; optional>

ends:

<speaker>: <line; optional>

## Beat: Set-Up

<!--
Usually one or more chapters.
  - Who are the people the Commander needs to know, and what do they each want?
  - What is wrong already, and why can't it stay that way?
-->

note: <your answers; optional>

starts:

<speaker>: <line; optional>

ends:

<speaker>: <line; optional>

### Chapter: <title>

starts:

<speaker>: <line; optional>

ends:

<speaker>: <line; optional>

#### Objective: <title>

do: <objective>
why: <the reason, as the panel shows it>

starts:

<speaker>: <line that says what to do; optional>

ends:

<speaker>: <line; optional>

## Beat: Catalyst

<!--
Usually one chapter.
  - What happens that can't be undone?
  - Why is it the Commander's problem?
-->

note: <your answers; optional>

starts:

<speaker>: <line; optional>

ends:

<speaker>: <line; optional>

### Chapter: <title>

starts:

<speaker>: <line; optional>

ends:

<speaker>: <line; optional>

#### Objective: <title>

do: <objective>
why: <the reason, as the panel shows it>

starts:

<speaker>: <line that says what to do; optional>

ends:

<speaker>: <line; optional>

## Beat: Debate

<!--
Usually one or more chapters.
  - What question has to be answered before they commit: should I go, can I, how?
  - Who argues against it, and what are they right about?
-->

note: <your answers; optional>

starts:

<speaker>: <line; optional>

ends:

<speaker>: <line; optional>

### Chapter: <title>

starts:

<speaker>: <line; optional>

ends:

<speaker>: <line; optional>

#### Objective: <title>

do: <objective>
why: <the reason, as the panel shows it>

starts:

<speaker>: <line that says what to do; optional>

ends:

<speaker>: <line; optional>

## Beat: Break into Two

<!--
Usually one chapter.
  - What does the Commander do that commits them?
  - How is where they are going different from where they were?
-->

note: <your answers; optional>

starts:

<speaker>: <line; optional>

ends:

<speaker>: <line; optional>

### Chapter: <title>

starts:

<speaker>: <line; optional>

ends:

<speaker>: <line; optional>

#### Objective: <title>

do: <objective>
why: <the reason, as the panel shows it>

starts:

<speaker>: <line that says what to do; optional>

ends:

<speaker>: <line; optional>

## Beat: B Story

<!--
Usually one chapter.
  - Who arrives, or starts to matter, and carries the theme?
  - What do they see that the Commander doesn't?
-->

note: <your answers; optional>

starts:

<speaker>: <line; optional>

ends:

<speaker>: <line; optional>

### Chapter: <title>

starts:

<speaker>: <line; optional>

ends:

<speaker>: <line; optional>

#### Objective: <title>

do: <objective>
why: <the reason, as the panel shows it>

starts:

<speaker>: <line that says what to do; optional>

ends:

<speaker>: <line; optional>

## Beat: Fun and Games

<!--
Usually several chapters.
  - What did the tagline promise? Deliver it here.
  - Is the Commander doing well or badly, and what keeps that moving up and down?
-->

note: <your answers; optional>

starts:

<speaker>: <line; optional>

ends:

<speaker>: <line; optional>

### Chapter: <title>

starts:

<speaker>: <line; optional>

ends:

<speaker>: <line; optional>

#### Objective: <title>

do: <objective>
why: <the reason, as the panel shows it>

starts:

<speaker>: <line that says what to do; optional>

ends:

<speaker>: <line; optional>

## Beat: Midpoint

<!--
Usually one chapter.
  - Is this a false victory or a false defeat?
  - What raises the stakes, or starts a clock?
  - Which secret comes out?
-->

note: <your answers; optional>

starts:

<speaker>: <line; optional>

ends:

<speaker>: <line; optional>

### Chapter: <title>

starts:

<speaker>: <line; optional>

ends:

<speaker>: <line; optional>

#### Objective: <title>

do: <objective>
why: <the reason, as the panel shows it>

starts:

<speaker>: <line that says what to do; optional>

ends:

<speaker>: <line; optional>

## Beat: Bad Guys Close In

<!--
Usually several chapters.
  - After a false victory, what gets worse? After a false defeat, what seems to get better?
  - Which flaw or disagreement does damage from the inside?
-->

note: <your answers; optional>

starts:

<speaker>: <line; optional>

ends:

<speaker>: <line; optional>

### Chapter: <title>

starts:

<speaker>: <line; optional>

ends:

<speaker>: <line; optional>

#### Objective: <title>

do: <objective>
why: <the reason, as the panel shows it>

starts:

<speaker>: <line that says what to do; optional>

ends:

<speaker>: <line; optional>

## Beat: All Is Lost

<!--
Usually one chapter.
  - What is the worst thing that could happen now, and does it?
  - What or who is lost for good?
-->

note: <your answers; optional>

starts:

<speaker>: <line; optional>

ends:

<speaker>: <line; optional>

### Chapter: <title>

starts:

<speaker>: <line; optional>

ends:

<speaker>: <line; optional>

#### Objective: <title>

do: <objective>
why: <the reason, as the panel shows it>

starts:

<speaker>: <line that says what to do; optional>

ends:

<speaker>: <line; optional>

## Beat: Dark Night of the Soul

<!--
Usually one or more chapters.
  - How do they live with the loss before they know what to do?
  - What do they finally understand?
-->

note: <your answers; optional>

starts:

<speaker>: <line; optional>

ends:

<speaker>: <line; optional>

### Chapter: <title>

starts:

<speaker>: <line; optional>

ends:

<speaker>: <line; optional>

#### Objective: <title>

do: <objective>
why: <the reason, as the panel shows it>

starts:

<speaker>: <line that says what to do; optional>

ends:

<speaker>: <line; optional>

## Beat: Break into Three

<!--
Usually one chapter.
  - What is the answer, and how did the B Story lead to it?
  - What has to be done that nobody was willing to do before?
-->

note: <your answers; optional>

starts:

<speaker>: <line; optional>

ends:

<speaker>: <line; optional>

### Chapter: <title>

starts:

<speaker>: <line; optional>

ends:

<speaker>: <line; optional>

#### Objective: <title>

do: <objective>
why: <the reason, as the panel shows it>

starts:

<speaker>: <line that says what to do; optional>

ends:

<speaker>: <line; optional>

## Beat: Finale

<!--
Usually several chapters.
  - Who gathers, and what is the plan?
  - How does the plan fail, and what do they find in themselves when it does?
  - How does the theme settle it?
-->

note: <your answers; optional>

starts:

<speaker>: <line; optional>

ends:

<speaker>: <line; optional>

### Chapter: <title>

starts:

<speaker>: <line; optional>

ends:

<speaker>: <line; optional>

#### Objective: <title>

do: <objective>
why: <the reason, as the panel shows it>

starts:

<speaker>: <line that says what to do; optional>

ends:

<speaker>: <line; optional>

## Beat: Final Image

<!--
Usually one chapter.
  - Set it against the Opening Image. What is different?
  - What does the Commander hear last?
-->

note: <your answers; optional>

starts:

<speaker>: <line; optional>

ends:

<speaker>: <line; optional>

### Chapter: <title>

starts:

<speaker>: <line; optional>

ends:

<speaker>: <line; optional>

#### Objective: <title>

do: <objective>
why: <the reason, as the panel shows it>

starts:

<speaker>: <line that says what to do; optional>

ends:

<speaker>: <line; optional>

<!--
The story ends when its last objective is done. The lines under its own "ends:" are the last thing said, unless it has
"unfinished:" (see Publishing a story before it is complete, above).

PLACES

Write the real in-game name. It is checked when the app reads the story, and a name that does not exist is reported.
For a station that doesn't matter to the plot, "find: station" has d47 pick the nearest open one that fits the ship.

A Commander who can't do an objective can mark it done and carry on.

WHAT AN OBJECTIVE CAN BE   ("count" is how many; fields in [brackets] are optional)

Going somewhere
  arrive         system
  course         system            (plot a route that ends there, or arrive there)
  dock           system, station   or   find: station
  land           system, body
  scan           system, body
  site           system, filter: guardian, tourist or generation, [body], [siteName]
  beacon         system            (collect the Ancient Key at a Guardian beacon)
  onfoot         count, [system, body]
  srv            count

Fighting
  bounty         count
  bond           count, [faction]
  onfootbond     count, [faction]
  conflict       count, [faction], [filter: war, civilwar or election]

Work
  mission        count, [faction], [missionFamily]
  sell           count in tons, [commodity], [station]
  mine           count in tons, [commodity]
  salvage        count, [filter: cargo type]
  collect        count, [filter: item]
  rescue         count, [filter: what is rescued]
  uss            count, [filter: signal source type]
  faction        count of influence marks, faction, [system]
  contribute     count in tons, [commodity]
  claim          (claim a system for colonisation)

Exploring
  discover       count, [filter: Earthlike body, Water world, Ammonia world, Gas giant with water based life,
                 Gas giant with ammonia based life, or N for a neutron star]
  footfall       count
  map            count, [system, body]
  signal         count, [filter: signal type]
  organic        count, [filter: genus]
  codex          count, [filter: Biology, StellarBodies, Civilisations or Guardian], [new: true]
  wreck          count, [filter: wreck type]
  datasale       count in credits, [organic: true or false]
  boost          count, [filter: neutron or whitedwarf]

Progress
  rank           career, rank as a number, or +1 for one rank up from where the Commander is
  engineer       engineer, stage: Invited or Unlocked
  board          shipType
  unlock         filter: tech broker item
  pledge         [filter: Power]
  powerrank      rank

D47
  setting        key, [value], task      (a setting of d47's has a value)

A "setting" objective is done when the setting has that value, whoever changed it, and at once if it has it already. With
no value, any value but the default will do. The story never changes the setting: the Commander does. "key" is the
setting's name inside d47, such as callouts.homeSystem, and "task" is what the panel shows, such as "set Tionisla as your
home system". A switch takes on or off. Have somebody say where the setting is: some are hidden until "Show every
setting" is on, and some while another setting is off. Home system is both: it is in Settings, Your core, Exploring, and
shows only with "Show every setting" and Arrivals on.

  activity       activity, [count], [system], [name], [task]   (the Commander does something in d47)

An "activity" objective is done when the Commander does that thing in d47 after the objective appears, whoever starts it:
a page, a hotkey, a phrase or the core. "count" is how many times, 1 when it is left out. Without "task" the panel shows
the activity's name. Another page of search results is another search. The activities are:
  search for a system, search for a station, search for a body, search for a signal, search outfitting,
  check the market, plan a trade run, find the best cargo, plan a neutron route, plan a road to riches,
  plan an exobiology route, plan a carrier route, plan an outfitting route, add a checklist line,
  add a bookmark, remove a bookmark, create an expedition, add an expedition stop, set a watch,
  add a map layer, remove a map layer, create a character, finish a checklist line,
  listen to a podcast, listen to a book, watch a video, listen to music,
  pause a podcast, pause a book, pause a video, pause the music,
  add a podcast, remove a podcast, add a book, remove a book, add a video
"add a bookmark", "remove a bookmark" and "add an expedition stop" may give a "system": then only a bookmark or stop in
that system counts, under any name. "add a map layer" and "remove a map layer" may give a "name", the layer's title in
the Galaxy map's Layers picker, such as Guardian beacons. Without them any bookmark, stop or layer counts. Renaming a
bookmark or editing a character counts as nothing, and so does ticking a layer that stays on the map. "finish a
checklist line" is a line ticked by hand, or one the journal ticks while d47 runs.
For "listen to a podcast", "listen to a book", "watch a video" and "listen to music" the count is in minutes played, 1
to 60, and the panel shows the progress in minutes. The minutes add up across pauses while the objective is current;
paused, stalled and loading time does not count. A pause counts when the Commander makes it, from the page, a phrase or
a media key, and not when d47 pauses for push-to-talk, an alert, a story or another medium starting. "listen to a
podcast", "add a podcast" and "remove a podcast" may give a "name", the show; "listen to a book", "add a book" and
"remove a book" the book's title; "watch a video" and "add a video" the video's title. A Project Gutenberg book whose
download failed counts as neither added nor removed.
An add or remove activity that names its subject is done by what is there: "add a bookmark", "add an expedition stop",
"add a map layer", "add a podcast", "add a book" and "add a video" when the subject is there already, and "remove a
bookmark", "remove a map layer", "remove a podcast" and "remove a book" when it is gone already, once the objective's
opening lines are said. An expedition stop is looked for on the active expedition. Such an objective counts to 1, and the
story check refuses a higher count. Without a subject a new act is still needed, and searches, plans, listening,
watching and pausing always need one.

missionFamily is the start of the game's own name, such as Mission_Courier, Mission_Delivery, Mission_Collect,
Mission_Mining, Mission_Salvage, Mission_Rescue, Mission_Assassinate, Mission_Massacre, Mission_PassengerVIP,
Mission_PassengerBulk or Mission_Sightseeing.

The rest are rarer: crew, suitmod, livery, carrierbuy, carrierjump, wing, multicrew, squadron, squadronfound,
codexpicture, newcodexpicture.
-->
