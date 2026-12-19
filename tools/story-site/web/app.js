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
  if (!response.ok) throw new Error(answer.error);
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
  const voices = answer.voices;
  delete answer.voices;
  const key = JSON.stringify([story, answer]);
  if (key !== drawn) {
    drawn = key;
    $("list").hidden = Boolean(story);
    $("story").hidden = !story;
    (story ? drawStory : drawList)(answer);
  }
  if (story) drawVoices(answer, voices);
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
  $("summary").textContent = progress(story);
  const parts = [];
  if (story.error) parts.push(el("p", "missing", `story.md could not be checked: ${story.error}`));
  if (story.faults?.length) parts.push(...numbered("Faults", story.faults));
  if (story.warnings?.length) parts.push(...numbered("Warnings", story.warnings));
  if (story.needs) parts.push(...needs(story));
  $("report").replaceChildren(...parts);
  $("lines").replaceChildren(...(story.needs ? lines(story) : []));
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

/** A row with the picture, or "Missing", and a file to choose or drop on it to add one. */
function place(story, kind, what, route, there, stamp, ...more) {
  const url = `/api/stories/${encodeURIComponent(story.id)}/art/${route}`;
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
    el("span", "", picture, el("label", "choose", there ? "Replace: " : "Add: ", choose)));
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
    el("ul", "rows",
      place(story, "Cover", "", "cover", needed.cover, needed.coverStamp),
      ...needed.portraits.map(member => place(story, "Portrait", member.name || member.id,
        `cast/${encodeURIComponent(member.id)}`, member.there, member.stamp)),
      ...needed.pictures.map(picture => place(story, "Line picture", picture.image,
        `lines/${encodeURIComponent(picture.id)}`, picture.there, picture.stamp, ...usedBy(story, picture))),
      ...needed.voices.map(voice => row("Voice", speakerName(story, voice.speaker), voice.there)),
      row("Recordings", `${needed.recorded} of ${count(needed.recordings, "line")} recorded`,
        needed.recorded === needed.recordings)),
  ];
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
  const recorded = el("p", "said");
  const samples = el("ul", "rows samples");
  const rows = new Map();

  const description = el("textarea");
  description.rows = 2;
  description.required = true;
  const line = el("input");
  line.required = true;
  line.autocomplete = "off";
  const next = button("Pick another line", () => {
    line.value = filled = spoken[(spoken.indexOf(line.value) + 1) % spoken.length];
  });
  const make = el("button", "", "Make three samples");
  const stop = button("Cancel", () => act(() => ask(`${url}/samples/cancel`, {})));
  const described = el("form", "", field("Description of the voice", description, "wide"), field("Line to read", line, "wide"),
    next, make, stop);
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
  const controls = el("div", "", described, making, fromFile, el("p", "", record), recorded);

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
    const made = el("li", "", el("div", "", el("div", "", sample.description),
      el("div", "quiet", sample.text ? `“${sample.text}” · ${sample.seconds} s` : `${sample.seconds} s`)),
      audio, el("span", "", choose, used));
    return { element: made, choose, used };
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
    say(problem, voices.problem || speaker.failed);
    controls.hidden = Boolean(voices.problem) || !speaker.named;
    say(making, speaker.making);
    next.disabled = spoken.length < (spoken.includes(line.value) ? 2 : 1);
    make.disabled = Boolean(speaker.making);
    stop.hidden = !speaker.making;
    file.accept = voices.extensions.join(",");
    say(record, speaker.recording ? "Cancel recording" : "Record from Windows");
    record.disabled = speaker.recordingElsewhere;
    say(recorded, speaker.recordingElsewhere ? "Another speaker is being recorded." : speaker.recorded);

    for (const sample of speaker.samples) {
      if (!rows.has(sample.seed)) rows.set(sample.seed, row(sample));
      const { choose, used } = rows.get(sample.seed);
      choose.hidden = sample.used || Boolean(voices.problem);
      used.hidden = !sample.used;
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

function lines(story) {
  const spoken = story.chapters.filter(chapter => chapter.lines.length);
  if (!spoken.length) return [];
  return [
    el("h2", "", "Lines"),
    ...spoken.flatMap(chapter => [
      el("h3", "", [chapter.beat, chapter.title].filter(Boolean).join(" · ")),
      el("ul", "rows", ...chapter.lines.map(line => el("li", "", el("span", "quiet", speakerName(story, line.speaker)), line.text))),
    ]),
  ];
}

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
