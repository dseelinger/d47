"use strict";

const POLL_MS = 1000;

const $ = id => document.getElementById(id);

/** An element with a class and children; a string child is text. */
function el(tag, kind, ...children) {
  const made = document.createElement(tag);
  if (kind) made.className = kind;
  made.append(...children);
  return made;
}

const count = (n, one, many = one + "s") => `${n} ${n === 1 ? one : many}`;

function notice(text) {
  $("notice").textContent = text;
  $("notice").hidden = !text;
}

/** The answer to a request. Throws an `Error` whose message is for the author. */
async function ask(path, data) {
  const file = data instanceof Blob;
  const options = data && {
    method: "POST",
    headers: { "Content-Type": file ? "application/octet-stream" : "application/json" },
    body: file ? data : JSON.stringify(data),
  };
  let response;
  try {
    response = await fetch(path, options);
  } catch {
    throw new Error("The site is not running. Start it again with: python tools/story-site");
  }
  const answer = await response.json();
  if (!response.ok) throw Object.assign(new Error(answer.error), { items: answer.items || [] });
  return answer;
}

/** Runs a button's request, and says what went wrong in the notice until the next one. */
async function act(work) {
  try {
    await work();
    failure = "";
  } catch (error) {
    failure = error.message;
  }
  await refresh();
}

const current = () => decodeURIComponent(location.hash.slice(1));

/** What the last button press could not do. */
let failure = "";

/** The last answer drawn, so the page is drawn again only when something changed. */
let drawn = "";

/** Each speaker's section by its address, kept so that what is typed or playing in it stays when the page is drawn. */
const sections = new Map();

/** The part of each picture's row that makes pictures, by the picture's address, kept for the same reason. */
const makers = new Map();

let asked = 0;

async function refresh() {
  const story = current();
  const turn = ++asked;
  let answer;
  let problem = "";
  try {
    answer = await ask(story ? `/api/stories/${encodeURIComponent(story)}` : "/api/stories");
  } catch (error) {
    problem = error.message;
  }
  if (turn !== asked) return;
  notice(problem || failure);
  if (problem) {
    if (story && $("list").hidden && $("story").hidden) {
      $("title").textContent = story;
      $("story").hidden = false;
    }
    return;
  }
  const { voices, recordings, drawings } = answer;
  delete answer.voices;
  delete answer.recordings;
  delete answer.drawings;
  // How many lines are recorded changes all through a run, and drawing the pictures again each time would move the page.
  const key = JSON.stringify([story, answer], (name, value) => story && ["recorded", "missing"].includes(name) ? undefined : value);
  if (key !== drawn) {
    drawn = key;
    $("list").hidden = Boolean(story);
    $("story").hidden = !story;
    const typing = document.activeElement;
    (story ? drawStory : drawList)(answer);
    if (typing?.isConnected) typing.focus({ preventScroll: true });
  }
  if (!story) return player.stop();
  $("summary").textContent = progress(answer);
  drawPublish(answer);
  drawMakers(answer, drawings);
  drawVoices(answer, voices);
  drawRecordings(answer, recordings);
}

function progress(story) {
  const parts = [];
  if (story.faults !== null) {
    const faults = Array.isArray(story.faults) ? story.faults.length : story.faults;
    parts.push(faults ? count(faults, "fault") : "No faults");
    parts.push(story.missing ? `${count(story.missing, "file")} still needed` : "Nothing more needed");
  }
  if (story.checking) parts.push("Checking…");
  return parts.join(" · ");
}

function drawList(answer) {
  document.title = "Stories";
  $("folder").textContent = answer.folder;
  $("stories").replaceChildren(...answer.stories.map(story => {
    const link = el("a", "", story.title || story.id);
    link.href = `#${story.id}`;
    return el("li", "", el("span", "", link, " ", el("span", "quiet", story.id)), el("span", "", story.error || progress(story)));
  }));
  if (!answer.stories.length) $("stories").append(el("li", "quiet", "There are no stories in this folder yet."));
  const genre = $("new").elements.genre;
  if (!genre.options.length) genre.append(new Option("Choose one", ""), ...answer.genres.map(name => new Option(name)));
}

function drawStory(story) {
  document.title = story.title || story.id;
  $("title").textContent = story.title || story.id;
  const parts = [];
  if (story.error) parts.push(el("p", "missing", `story.md could not be checked: ${story.error}`));
  if (story.wrongId) parts.push(el("p", "missing", story.wrongId));
  if (story.faults?.length) parts.push(...numbered("Faults", story.faults));
  if (story.warnings?.length) parts.push(...numbered("Warnings", story.warnings));
  if (story.needs) parts.push(...needs(story));
  $("report").replaceChildren(...parts);
}

function numbered(heading, found) {
  return [
    el("h2", "", heading),
    el("ul", "rows", ...found.map(fault => el("li", "", el("span", "quiet", `Line ${fault.line}`), fault.text))),
  ];
}

/** What the page calls a speaker. */
function speakerName(story, speaker) {
  if (speaker === "narrator") return "Narrator";
  if (speaker === "core") {
    const core = story.needs.voices.find(voice => voice.speaker === "core")?.core;
    return core ? `Core (${core})` : "Core";
  }
  return story.cast.find(member => member.id === speaker)?.name || speaker;
}

/** The lines that say a picture, each once, with who says it. */
function usedBy(story, picture) {
  const seen = new Set();
  return story.chapters.flatMap(chapter => chapter.lines)
    .filter(line => line.picture === picture.id && !seen.has(line.id) && seen.add(line.id))
    .map(line => el("div", "quiet", `${speakerName(story, line.speaker)}: ${line.text}`));
}

const artUrl = (story, route) => `${storyUrl(story.id)}/art/${route}`;

/** A row with the picture, or "Missing", a file to choose or drop on it to add one, and what makes one. */
function place(story, kind, what, route, there, stamp, ...more) {
  const url = artUrl(story, route);
  if (!makers.has(url)) makers.set(url, pictureMaker(url));
  const send = file => file && act(() => ask(url, file));
  const choose = el("input");
  choose.type = "file";
  choose.accept = "image/png,image/jpeg,image/webp";
  choose.addEventListener("change", () => send(choose.files[0]));
  const picture = el("div", "picture");
  if (there) {
    const shown = el("img");
    shown.src = `${url}?${stamp}`;
    shown.alt = `${kind} ${what}`.trim();
    picture.append(shown);
  } else {
    picture.append(el("span", "missing", "Missing"));
  }
  const row = el("li", "place", el("span", "quiet", kind), el("span", "", what, ...more),
    el("span", "", picture, el("label", "choose", there ? "Replace: " : "Add: ", choose)), makers.get(url).element);
  row.addEventListener("dragover", event => {
    event.preventDefault();
    row.classList.add("over");
  });
  row.addEventListener("dragleave", () => row.classList.remove("over"));
  row.addEventListener("drop", event => {
    event.preventDefault();
    row.classList.remove("over");
    send(event.dataTransfer.files[0]);
  });
  return row;
}

function needs(story) {
  const needed = story.needs;
  const row = (kind, what, there, state = there ? "There" : "Missing") =>
    el("li", "", el("span", "quiet", kind), el("span", "", what), el("span", there ? "there" : "missing", state));
  return [
    el("h2", "", "What the story needs"),
    el("p", "quiet", "A picture is added from a file, or made here from its prompt alone: nothing is added to what you write. "
      + "The portraits of the cast members you choose are shown to the model. Say in the prompt which is which, such as "
      + "“the woman from the first reference image”."),
    el("ul", "rows",
      place(story, "Cover", "", "cover", needed.cover, needed.coverStamp),
      ...needed.portraits.map(member => place(story, "Portrait", member.name || member.id,
        `cast/${encodeURIComponent(member.id)}`, member.there, member.stamp)),
      ...needed.pictures.map(picture => place(story, "Line picture", picture.image,
        `lines/${encodeURIComponent(picture.id)}`, picture.there, picture.stamp, ...usedBy(story, picture))),
      ...needed.voices.map(voice => row("Voice", speakerName(story, voice.speaker), voice.there))),
  ];
}

function drawMakers(story, drawings) {
  for (const [route, drawing] of Object.entries(drawings?.places || {})) {
    makers.get(artUrl(story, route))?.show(story, drawings, drawing);
  }
}

const ORDER = ["first", "second"];

/** The prompt, the cast members to choose and the pictures made. `show` does not touch what is typed or chosen. */
function pictureMaker(url) {
  let most = 0, started = false, listed = "", boxes = [];
  const prompt = el("textarea");
  prompt.rows = 3;
  prompt.required = true;
  const cast = el("fieldset");
  const make = el("button", "", "Make three pictures");
  const stop = button("Cancel", () => act(() => ask(`${url}/make/cancel`, {})));
  const problem = el("p", "missing said");
  const making = el("p", "said");
  const failed = el("p", "missing said");
  const made = el("ul", "candidates");
  const rows = new Map();
  const form = el("form", "", field("Prompt", prompt, "wide"), cast, make, stop);
  form.addEventListener("submit", event => {
    event.preventDefault();
    act(() => ask(`${url}/make`, { prompt: prompt.value, cast: chosen().map(box => box.id) }));
  });

  const chosen = () => boxes.filter(box => box.input.checked);

  /** Says which reference image each chosen portrait is, and lets no more than `most` be chosen. */
  function number() {
    const picked = chosen();
    for (const box of boxes) {
      const at = picked.indexOf(box);
      box.input.disabled = at < 0 && picked.length >= most;
      say(box.which, at < 0 ? "" : `${ORDER[at]} reference image`);
    }
  }

  function list(members, picked) {
    boxes = members.map(member => {
      const input = el("input");
      input.type = "checkbox";
      input.checked = picked.includes(member.id);
      input.addEventListener("change", number);
      return { id: member.id, name: member.name || member.id, input, which: el("span", "quiet") };
    });
    cast.replaceChildren(el("legend", "", "Cast members in the picture"),
      ...boxes.map(box => el("label", "", box.input, box.name, box.which)));
    cast.hidden = !boxes.length;
  }

  function row({ n, prompt: words }) {
    const picture = el("img");
    picture.src = `${url}/candidates/${n}`;
    picture.alt = `Picture ${n}`;
    picture.title = words;
    picture.loading = "lazy";
    picture.draggable = false;
    const whole = el("a", "", picture);
    whole.href = picture.src;
    whole.target = "_blank";
    const use = button("Use", () => act(() => ask(`${url}/use`, { candidate: n })));
    const used = el("span", "there", "In use");
    return {
      element: el("li", "", whole, use, used),
      show(candidate) {
        use.hidden = candidate.used;
        used.hidden = !candidate.used;
      },
    };
  }

  function show(story, drawings, drawing) {
    most = drawings.most;
    const members = story.needs.portraits.filter(member => member.there);
    const key = JSON.stringify(members.map(member => [member.id, member.name]));
    if (!started || key !== listed) list(members, started ? chosen().map(box => box.id) : drawing.cast);
    if (!started) prompt.value = drawing.prompt;
    [started, listed] = [true, key];
    number();
    say(problem, drawings.problem);
    say(making, drawing.making);
    say(failed, drawing.failed);
    make.disabled = Boolean(drawings.problem || drawing.making);
    stop.hidden = !drawing.making;
    for (const candidate of [...drawing.candidates].reverse()) {
      if (!rows.has(candidate.n)) {
        rows.set(candidate.n, row(candidate));
        made.prepend(rows.get(candidate.n).element);
      }
      rows.get(candidate.n).show(candidate);
    }
  }

  return { element: el("div", "maker", form, problem, making, failed, made), show };
}

function drawVoices(story, voices) {
  $("voices").hidden = !voices?.speakers.length;
  const shown = (voices?.speakers || []).map(speaker => {
    const url = `/api/stories/${encodeURIComponent(story.id)}/voices/${encodeURIComponent(speaker.speaker)}`;
    if (!sections.has(url)) sections.set(url, speakerSection(url));
    const section = sections.get(url);
    section.show(story, voices, speaker);
    return section.element;
  });
  const there = [...$("speakers").children];
  if (there.length !== shown.length || there.some((element, i) => element !== shown[i])) $("speakers").replaceChildren(...shown);
}

function button(text, press) {
  const made = el("button", "", text);
  made.type = "button";
  made.addEventListener("click", press);
  return made;
}

function field(text, input, kind = "") {
  return el("label", kind, text, " ", input);
}

/** Shows `text` in `element`, which is hidden while there is none. */
function say(element, text) {
  if (element.textContent !== (text || "")) element.textContent = text || "";
  element.hidden = !text;
}

/** What a speaker says in the story, each different line once, in order. */
function spokenBy(story, speaker) {
  const said = (story.chapters || []).flatMap(chapter => chapter.lines).filter(line => line.speaker === speaker);
  return [...new Set(said.map(line => line.text))];
}

/** The line to start with: the first of 10 to 20 words, else the first. */
function firstLine(spoken) {
  const good = text => {
    const words = text.split(/\s+/).length;
    return words >= 10 && words <= 20;
  };
  return spoken.find(good) || spoken[0] || "";
}

/** Seconds from "1:23", "1:02:03" or "83"; NaN for anything else. */
function seconds(clock) {
  if (!/^(\d+:)?(\d+:)?\d+(\.\d+)?$/.test(clock)) return NaN;
  const parts = clock.split(":").map(Number);
  return parts.slice(1).some(part => part >= 60) ? NaN : parts.reduce((total, part) => total * 60 + part, 0);
}

/** A speaker's section of the page. `show` brings it up to date without touching what is typed or playing. */
function speakerSection(url) {
  let story, voices, speaker, spoken = [], filled = "";
  const heading = el("h3");
  const scope = el("p", "quiet");
  const voice = el("p");
  const problem = el("p", "missing said");
  const making = el("p", "said");
  const failed = el("p", "missing said");
  const recorded = el("p", "said");
  const samples = el("ul", "rows samples");
  const rows = new Map();

  const description = el("textarea");
  description.rows = 2;
  description.required = true;
  const line = el("input");
  line.autocomplete = "off";
  const next = button("Pick another line", () => {
    line.value = filled = spoken[(spoken.indexOf(line.value) + 1) % spoken.length];
  });
  const make = el("button", "", "Invent three voices");
  const stop = button("Cancel", () => act(() => ask(`${url}/samples/cancel`, {})));
  const described = el("form", "", field("Description of the voice", description, "wide"), make);
  described.addEventListener("submit", event => {
    event.preventDefault();
    act(() => ask(`${url}/samples`, { description: description.value, text: line.value }));
  });

  const file = el("input");
  file.type = "file";
  file.required = true;
  const start = el("input");
  start.value = "0:00";
  start.size = 8;
  const cut = el("button", "", "Make a sample");
  const fromFile = el("form", "", field("From a sound file", file), field("Start at", start), cut);
  fromFile.addEventListener("submit", event => {
    event.preventDefault();
    cut.disabled = true;
    act(() => addSound(file.files[0], seconds(start.value.trim()))).finally(() => cut.disabled = false);
  });

  const record = button("", () => act(() => ask(`${url}/${speaker.recording ? "record/cancel" : "record"}`, {})));
  const controls = el("div", "",
    el("h4", "", "Copy a real voice"),
    el("p", "quiet", "The sample is cut from a sound file or from what Windows plays. Then write down its words in the list "
      + "below, so that the pace and delivery are copied too."),
    fromFile, el("p", "", record), recorded,
    el("h4", "", "Invent a voice"),
    el("p", "quiet", "Three voices are made up from the description alone. A sound file or a recording is not used."),
    described,
    el("h4", "", "Hear the voices"),
    el("div", "try", field("Line to read", line, "wide"), next, stop),
    el("p", "quiet", "Invented voices read this line when they are made. “Hear this voice” has any sample read it, as it "
      + "would sound in the story."),
    making, failed);

  async function addSound(sound, from) {
    if (Number.isNaN(from)) throw new Error("Give the start time as minutes and seconds, such as 1:23.");
    if (sound.size > voices.mostBytes) throw new Error(`A sound file is at most ${Math.floor(voices.mostBytes / 1048576)} MB.`);
    await ask(`${url}/sound?${new URLSearchParams({ name: sound.name, start: from })}`, sound);
  }

  /** Makes a sample the voice, after asking when that replaces one. */
  async function use(seed) {
    let answer = await ask(`${url}/use`, { seed });
    while (answer.question && confirm(whatChanges(speakerName(story, speaker.speaker), answer.question))) {
      answer = await ask(`${url}/use`, { seed, confirm: answer.question });
    }
  }

  function row(sample) {
    const audio = el("audio");
    audio.controls = true;
    audio.preload = "none";
    audio.src = `${url}/samples/${sample.seed}`;
    const choose = button("Use this voice", () => act(() => use(sample.seed)));
    const used = el("span", "there", "In use");
    const reading = el("audio");
    reading.controls = true;
    reading.preload = "none";
    const heard = el("div", "heard", "The cloned voice ", reading);
    const cut = el("div", "missing", "The reading reached the length limit, so its end may be missing.");
    let waiting = false;
    const hear = button("Hear this voice", () => act(async () => {
      await ask(`${url}/samples/${sample.seed}/hear`, { text: line.value });
      waiting = true;
    }));
    const about = el("div", "", el("div", "", sample.description),
      el("div", "quiet", sample.text ? `“${sample.text}” · ${sample.seconds} s` : `${sample.seconds} s`));
    const words = sample.copied ? wordsOf(sample) : "";
    const made = el("li", "", about, audio, el("span", "buttons", hear, choose, used), el("div", "more", words, heard, cut));

    function showRow({ used: inUse, heard: take }) {
      choose.hidden = inUse || Boolean(voices.problem);
      used.hidden = !inUse;
      hear.hidden = Boolean(voices.problem);
      hear.disabled = Boolean(speaker.making);
      if (words) words.hidden = Boolean(voices.problem);
      heard.hidden = !take;
      cut.hidden = !take?.limit;
      const address = take ? `${url}/samples/${sample.seed}/heard/${take.take}` : "";
      if (take && reading.getAttribute("src") !== address) {
        reading.src = address;
        if (waiting) reading.play().catch(() => {}); // The browser may not let a page play by itself.
        waiting = false;
      }
      if (!speaker.making) waiting = false;
    }
    return { element: made, show: showRow };
  }

  /** The form that makes a sample of the same sound with the words written in it. */
  function wordsOf(sample) {
    const text = el("textarea");
    text.rows = 3;
    text.required = true;
    text.value = sample.text;
    const save = el("button", "", "Save the words");
    const form = el("form", "",
      field("Play the sample and write exactly what is said, from its first word to its last.", text, "wide"), save);
    const whole = el("details", "", el("summary", "", sample.text ? "Correct its words" : "Write down its words"), form,
      el("p", "quiet", "This adds a sample with the words and keeps this one. Words that do not match the sound "
        + "can garble the reading or cut it short."));
    form.addEventListener("submit", event => {
      event.preventDefault();
      act(async () => {
        await ask(`${url}/samples/${sample.seed}/words`, { text: text.value });
        whole.open = false;
      });
    });
    return whole;
  }

  function show(newStory, newVoices, newSpeaker) {
    [story, voices, speaker] = [newStory, newVoices, newSpeaker];
    spoken = spokenBy(story, speaker.speaker);
    if (line.value === filled && !spoken.includes(filled)) line.value = filled = firstLine(spoken);
    say(heading, speakerName(story, speaker.speaker));
    say(scope, speaker.shared ? "Shared: every story with this speaker uses this voice."
      : "This story only: no other story uses this voice.");
    say(voice, !speaker.named ? "Name the story's core in story.md first."
      : speaker.voice ? `Voice: ${speaker.voice}` : "No voice yet.");
    say(problem, voices.problem);
    controls.hidden = Boolean(voices.problem) || !speaker.named;
    say(making, speaker.making);
    say(failed, speaker.failed);
    next.disabled = spoken.length < (spoken.includes(line.value) ? 2 : 1);
    make.disabled = Boolean(speaker.making);
    stop.hidden = !speaker.making;
    file.accept = voices.extensions.join(",");
    say(record, speaker.recording ? "Cancel recording" : "Record from Windows");
    record.disabled = speaker.recordingElsewhere;
    say(recorded, speaker.recordingElsewhere ? "Another speaker is being recorded." : speaker.recorded);

    for (const sample of speaker.samples) {
      if (!rows.has(sample.seed)) rows.set(sample.seed, row(sample));
      rows.get(sample.seed).show(sample);
    }
    const wanted = speaker.samples.map(sample => rows.get(sample.seed).element);
    for (const element of [...samples.children]) if (!wanted.includes(element)) element.remove();
    // Only a new sample is put in, since moving one that is playing stops it.
    wanted.forEach((element, i) => {
      if (samples.children[i] !== element) samples.insertBefore(element, samples.children[i] || null);
    });
  }

  return { element: el("section", "speaker", heading, scope, voice, problem, controls, samples), show };
}

/** What using another voice replaces, as a question. */
function whatChanges(name, question) {
  const total = question.stories.reduce((sum, story) => sum + story.recorded, 0);
  const parts = [question.shared ? `Change the voice of ${name} in every story that uses it?` : `Change the voice of ${name} in this story?`];
  parts.push(`This replaces ${count(total, "recorded line")}${question.shared && question.stories.length ? ":" : "."}`);
  if (question.shared) parts.push(...question.stories.map(story => `  ${story.title}: ${count(story.recorded, "recorded line")}`));
  if (question.unread.length) {
    parts.push("", `These could not be checked, so their recorded lines are not counted: ${question.unread.join(", ")}.`);
  }
  parts.push("", "A published story keeps its published recordings until it is published again.");
  return parts.join("\n");
}

/** Plays takes one after another. Each is `{url, row}`, and `row` is marked while it plays. */
const player = (() => {
  const audio = new Audio();
  let waiting = [];
  let row = null;

  function next() {
    row?.classList.remove("playing");
    const take = waiting.shift();
    row = take?.row || null;
    $("stop").hidden = !take;
    if (!take) return;
    row.classList.add("playing");
    audio.src = take.url;
    audio.play().catch(error => {
      if (error.name === "AbortError") return; // Another take was started.
      stop();
      notice(failure = `The take could not be played: ${error.message}`);
    });
  }

  function play(takes) {
    waiting = [...takes];
    next();
  }

  function stop() {
    audio.pause();
    play([]);
  }

  audio.addEventListener("ended", next);
  return { play, stop };
})();

const storyUrl = story => `/api/stories/${encodeURIComponent(story)}`;

/** The rows of the story's lines, in order, and the chapters they were made from. */
let script = { key: "", rows: [], chapters: [] };

function drawRecordings(story, recordings) {
  const there = Boolean(recordings && story.needs?.recordings);
  $("recordings").hidden = !there;
  if (!there) return player.stop();
  const key = JSON.stringify([story.id, story.chapters, story.cast, story.needs.voices.map(voice => voice.core)]);
  if (key !== script.key) {
    player.stop();
    script = { key, ...lineRows(story) };
  }
  const { recorded, recordings: all } = story.needs;
  say($("recorded"), `${recorded} of ${count(all, "line")} recorded.`);
  say($("recording"), whatIsRecorded(story, recordings));
  say($("recording-failed"), recordings.failed);
  say($("mp3s"), recordings.mp3s.left ? `Making the MP3 files: ${recordings.mp3s.left} to go.` : "");
  say($("mp3s-failed"), recordings.mp3s.failed && `The MP3 files could not be made: ${recordings.mp3s.failed}`);
  $("record").hidden = Boolean(recordings.problem);
  $("record").disabled = recordings.running || recorded === all;
  $("pause").hidden = !recordings.status;
  $("pause").disabled = recordings.pausing;
  for (const row of script.rows) row.show(recordings);
  for (const chapter of script.chapters) chapter.show(recordings);
}

/** What a run waits for, or the first line in progress and how many more are made with it. */
function whatIsRecorded(story, recordings) {
  const [first, ...others] = recordings.working;
  const line = first && story.chapters.flatMap(chapter => chapter.lines).find(line => line.id === first);
  if (!line) return recordings.status;
  const more = others.length ? ` and ${count(others.length, "more line")}` : "";
  return `${recordings.status}\n${speakerName(story, line.speaker)}: “${line.text}”${more}`;
}

const used = (recordings, line) => recordings.lines[line.id]?.find(take => take.used);

function lineRows(story) {
  const rows = [];
  const chapters = story.chapters.filter(chapter => chapter.lines.length).map(chapter => {
    const own = chapter.lines.map(line => lineRow(story, line));
    rows.push(...own);
    let now;
    const all = button("Play all", () => player.play(own.filter(row => used(now, row.line)).map(row => row.recording())));
    const left = el("span", "quiet");
    const title = [chapter.beat, chapter.title].filter(Boolean).join(" · ");
    return {
      elements: [el("div", "chapter", el("h3", "", title), all, left), el("ul", "rows", ...own.map(row => row.element))],
      show(recordings) {
        now = recordings;
        const missing = own.filter(row => !used(recordings, row.line)).length;
        all.disabled = missing === own.length;
        say(left, missing && !all.disabled ? `${count(missing, "line")} not recorded, left out` : "");
      },
    };
  });
  $("lines").replaceChildren(...chapters.flatMap(chapter => chapter.elements));
  return { rows, chapters };
}

/** A line's row. `show` brings it up to date, and `recording` is what to play for the line. */
function lineRow(story, line) {
  const url = `${storyUrl(story.id)}/lines/${line.id}`;
  let now, drawnTakes = "";
  const state = el("div");
  const takes = el("ul", "takes");
  const play = button("Play", () => player.play([recording()]));
  const again = button("Record again", () => act(() => ask(`${url}/record`, {})));
  const element = el("li", "line", el("span", "quiet", speakerName(story, line.speaker)),
    el("div", "", line.text, state, takes), el("span", "", play, " ", again));

  const sound = take => ({ url: `${url}/takes/${take.take}`, row: element });
  const recording = () => sound(used(now, line));

  function takeRow(take) {
    const row = el("li", "", el("span", "quiet", `Take ${take.take} · ${take.seconds} s`));
    if (take.limit) row.append(el("span", "missing", "Reached the length limit"));
    row.append(button("Play", () => player.play([sound(take)])));
    row.append(take.used ? el("span", "there", "In use")
      : button("Use this take", () => act(() => ask(`${url}/use`, { take: take.take }))));
    return row;
  }

  function show(recordings) {
    now = recordings;
    const found = recordings.lines[line.id] || [];
    const taken = used(recordings, line);
    const making = recordings.working.includes(line.id) ? "Recording now."
      : recordings.asked.includes(line.id) ? "Waiting to be recorded again." : "";
    say(state, making || (taken ? "" : found.length ? "Its take reached the length limit, so it is not used." : "Not recorded."));
    state.className = making || taken ? "there" : "missing";
    play.disabled = !taken;
    again.hidden = Boolean(recordings.problem) || !found.length;
    again.disabled = Boolean(making) || recordings.pausing;
    // A single take in use has nothing to choose between.
    const shown = found.length > 1 || (found.length && !taken) ? found : [];
    const key = JSON.stringify(shown);
    if (key !== drawnTakes) {
      drawnTakes = key;
      takes.replaceChildren(...shown.map(takeRow).reverse());
    }
  }

  return { element, line, recording, show };
}

const bytes = size => size >= 1048576 ? `${(size / 1048576).toFixed(1)} MB` : size >= 1024 ? `${(size / 1024).toFixed(1)} KB` : `${size} bytes`;

function drawPublish(story) {
  $("publish").textContent = story.published ? "Publish again" : "Publish";
  $("publish").disabled = story.publishing;
  $("withdraw").hidden = !story.published;
  $("withdraw").disabled = story.publishing;
  $("published").textContent = story.publishing ? "Publishing…" : story.published ? `Published as number ${story.published}.` : "";
}

/** What pressing the box's main button does; it throws an `Error` to say why it could not. */
let boxGo = null;

/** Shows the box. Without `go` it only says something. Nothing is sent until its main button is pressed. */
function openBox({ heading, text, items = [], go = null, label = "" }) {
  boxGo = go;
  $("box-heading").textContent = heading;
  $("box-text").textContent = text;
  $("box-list").replaceChildren(...items);
  $("box-problem").hidden = true;
  $("box-go").hidden = !go;
  $("box-go").disabled = false;
  $("box-go").textContent = label;
  if (!$("box").open) $("box").showModal();
}

function refusal(error) {
  openBox({ heading: "Not sent", text: error.message, items: (error.items || []).map(item => el("li", "", item)) });
}

function offer(plan, url, changed) {
  const text = [
    changed ? "What would be sent has changed since the list was made. This is the list now." : "",
    `${plan.title} goes to the release ${plan.release}. ${plan.published ? `It is already published as number ${plan.number}, and its files are replaced.` : `It is published as number ${plan.number}.`}`,
    "index.json is sent last.",
  ].filter(Boolean).join("\n");
  openBox({
    heading: plan.published ? "Publish again" : "Publish",
    text,
    items: plan.files.map(file => el("li", "", el("span", "", file.name), el("span", "quiet", bytes(file.size)))),
    label: plan.published ? "Publish again" : "Publish",
    async go() {
      const answer = await ask(url, { confirm: plan.token });
      if (answer.plan) return offer(answer.plan, url, true);
      $("box").close();
    },
  });
}

async function publishStory() {
  const url = `${storyUrl(current())}/publish`;
  try {
    offer((await ask(url, {})).plan, url, false);
  } catch (error) {
    refusal(error);
  }
}

function withdrawStory() {
  const url = `${storyUrl(current())}/withdraw`;
  openBox({
    heading: "Withdraw",
    text: "The story's card is taken off the list d47 downloads from. Its files stay in the release.",
    label: "Withdraw",
    async go() {
      await ask(url, { confirm: true });
      $("box").close();
    },
  });
}

$("publish").addEventListener("click", publishStory);
$("withdraw").addEventListener("click", withdrawStory);
$("box-close").addEventListener("click", () => $("box").close());
$("box").addEventListener("close", () => {
  boxGo = null;
  refresh();
});
$("box-go").addEventListener("click", async () => {
  const go = boxGo;
  $("box-go").disabled = true;
  try {
    await go();
  } catch (error) {
    $("box-problem").textContent = [error.message, ...error.items || []].join("\n");
    $("box-problem").hidden = false;
    $("box-go").disabled = false;
  }
});

async function showTemplate() {
  $("template-problem").hidden = true;
  $("template-copied").hidden = true;
  try {
    $("template-text").value = (await ask("/api/template")).text;
  } catch (error) {
    $("template-text").value = "";
    $("template-problem").textContent = error.message;
    $("template-problem").hidden = false;
  }
  if (!$("template").open) $("template").showModal();
}

async function copyTemplate() {
  const said = $("template-copied");
  try {
    await navigator.clipboard.writeText($("template-text").value);
    said.textContent = "Copied the whole template.";
    said.classList.remove("missing");
  } catch {
    said.textContent = "The template could not be copied.";
    said.classList.add("missing");
  }
  said.hidden = false;
}

$("whole").addEventListener("click", showTemplate);
$("template-copy").addEventListener("click", copyTemplate);
$("template-close").addEventListener("click", () => $("template").close());

$("new").addEventListener("submit", event => {
  event.preventDefault();
  const form = event.target;
  act(async () => {
    const made = await ask("/api/stories", Object.fromEntries(new FormData(form)));
    form.reset();
    location.hash = made.id;
  });
});

$("open").addEventListener("click", () => act(() => ask(`/api/stories/${encodeURIComponent(current())}/open`, {})));
$("record").addEventListener("click", () => act(() => ask(`${storyUrl(current())}/record`, {})));
$("pause").addEventListener("click", () => act(() => ask(`${storyUrl(current())}/record/pause`, {})));
$("stop").addEventListener("click", () => player.stop());
$("check").addEventListener("click", () => act(() => ask(`/api/stories/${encodeURIComponent(current())}/check`, {})));

addEventListener("hashchange", () => {
  failure = "";
  scrollTo(0, 0);
  refresh();
});

async function poll() {
  await refresh();
  setTimeout(poll, POLL_MS);
}

poll();
