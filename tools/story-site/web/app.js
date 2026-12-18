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
  const key = JSON.stringify([story, answer]);
  if (key === drawn) return;
  drawn = key;
  $("list").hidden = Boolean(story);
  $("story").hidden = !story;
  (story ? drawStory : drawList)(answer);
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
  if (story.needs) parts.push(...needs(story), ...lines(story));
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
