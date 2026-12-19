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

/** What went wrong last, shown in red in the line under the title until something else is answered. */
let problemText = "";

/** The last answer about a story, so the page can be drawn when only the bench or a sound changes. */
let latest = null;

function notice(text) {
  problemText = text;
  drawStatus();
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
  if (!response.ok) throw Object.assign(new Error(answer.error), { items: answer.items || [], field: answer.field, status: response.status });
  return answer;
}

/** Runs a button's request, and says what went wrong in the line under the title until the next one. */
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

/** The last list of stories drawn, so it is drawn again only when something changed. */
let drawn = "";

/** Each speaker's place on the bench, by its address. A place is kept, so that what is typed in it is still there when the page is
 * drawn again or the author comes back to it. */
const sections = new Map();

/** Each picture's place on the bench by the picture's address, and the part of it that makes pictures. */
const pictures = new Map();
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
  problemText = problem || failure;
  if (problem) {
    if ($("list").hidden && $("story").hidden) (story ? $("story") : $("list")).hidden = false;
    if (story && !$("title").textContent) $("title").textContent = story;
    drawStatus();
    return;
  }
  $("list").hidden = Boolean(story);
  $("story").hidden = !story;
  if (!story) {
    const key = JSON.stringify(answer);
    if (key !== drawn) {
      drawn = key;
      const typing = document.activeElement;
      drawList(answer);
      if (typing?.isConnected) typing.focus({ preventScroll: true });
    }
    document.title = "Stories";
    drawStatus();
    return player.stop();
  }
  const { voices, recordings, drawings, ...rest } = answer;
  if (latest?.story.id !== story) player.stop();
  latest = { story: rest, voices, recordings, drawings };
  draw();
}

/** What a story still needs, by kind and count. */
function stillNeeded(story) {
  const needed = story.needs;
  if (!needed) return [];
  const kinds = [
    ["cover", needed.cover ? 0 : 1],
    ["portrait", needed.portraits.filter(item => !item.there).length],
    ["picture", needed.pictures.filter(item => !item.there).length],
    ["voice", needed.voices.filter(item => !item.there).length],
    ["recording", needed.recordings - needed.recorded],
  ];
  return kinds.filter(([, n]) => n).map(([one, n]) => count(n, one));
}

/** The words for a story in a row of All stories. */
function progress(story) {
  const parts = [];
  if (story.faults) parts.push(count(story.faults, "fault"));
  if (story.missing) parts.push(`${story.missing} still needed`);
  return parts.join(" · ");
}

const wait = () => el("span", "d47-wait", ...[1, 2, 3, 4, 5].map(() => el("span", "d47-wait__cell")));

/** The state and the sentence at the left of the line under the title. */
function storyState(story) {
  if (story.error) return { kind: "bad", state: "Could not be checked", text: story.error };
  if (story.checking || story.faults === null) return { kind: "now", state: "Checking…", text: "" };
  const faults = faultsOf(story).length;
  const left = stillNeeded(story);
  if (faults) return { kind: "bad", state: count(faults, "fault"), text: left.length ? `${left.join(", ")} still needed` : "" };
  const text = `No faults · ${left.length ? `${left.join(", ")} still needed` : "Nothing more needed"}`;
  if (left.length) return { kind: "need", state: "Not ready to publish", text };
  return { kind: "met", state: story.published ? `✓ Published as number ${story.published}` : "✓ Ready to publish", text };
}

/** Brings the line under the title up to date. It runs on every answer, because the recordings change without the page being drawn. */
function drawStatus() {
  const story = current();
  if (!story) {
    $("list-status").hidden = !problemText;
    $("list-status-text").textContent = problemText;
    return;
  }
  const shown = latest?.story?.id === story ? latest : null;
  const here = shown && storyState(shown.story);
  const playing = player.label();
  const noMp3s = shown?.recordings?.mp3s.failed;
  const bad = Boolean(problemText || noMp3s) || here?.kind === "bad" && Boolean(shown.story.error);
  const status = $("status");
  status.classList.toggle("bad", bad);
  status.setAttribute("role", bad ? "alert" : "status");
  const state = $("status-state");
  if (problemText) {
    state.textContent = "Stopped";
    state.className = "d47-site-state bad";
    $("status-text").textContent = problemText;
  } else if (noMp3s && !shown.story.error) {
    state.textContent = "No MP3 files";
    state.className = "d47-site-state bad";
    $("status-text").textContent = `The MP3 files could not be made: ${noMp3s}`;
  } else {
    state.textContent = here?.state || "";
    state.className = `d47-site-state ${here?.kind || ""}`;
    $("status-text").textContent = here?.text || "";
  }
  const left = shown?.recordings?.mp3s.left;
  const working = bad || !shown ? "" : shown.story.publishing ? "Publishing…"
    : shown.recordings?.status || (left ? `Making the MP3 files: ${left} to go.` : "");
  $("status-wait").hidden = !working || Boolean(playing);
  $("stop").hidden = !playing;
  $("status-end").classList.toggle("d47-hint", !working && !playing);
  $("status-end").textContent = bad ? "" : playing || working || "Nothing is being made.";
}

function drawList(answer) {
  $("folder").textContent = answer.folder;
  $("stories").replaceChildren(...answer.stories.map(story => {
    const row = el("a", "d47-list-row", el("span", "d47-list-row__main",
      el("span", "d47-list-row__name", story.title || story.id), el("span", "d47-list-row__sub", story.id)));
    row.href = `#${story.id}`;
    const aside = el("span", "d47-list-row__aside");
    if (story.error) {
      aside.append(el("span", "d47-site-state bad", "Could not be checked"));
      row.title = story.error;
    } else if (story.checking || story.faults === null) {
      aside.append(el("span", "d47-site-state now", "Checking"), wait());
    } else {
      const words = progress(story);
      aside.append(el("span", `d47-site-state ${story.faults ? "bad" : story.missing ? "need" : "met"}`, words || "✓ Nothing more needed"));
    }
    row.append(aside);
    return row;
  }));
  $("no-stories").hidden = Boolean(answer.stories.length);
  const genre = $("new-genre");
  if (!genre.options.length) genre.append(new Option("Choose one", ""), ...answer.genres.map(name => new Option(name)));
}

/** What is wrong in story.md. An id that differs from the folder's name is first, and has no line number. */
function faultsOf(story) {
  return [...(story.wrongId ? [{ text: story.wrongId }] : []), ...(story.faults || [])];
}

/** What the page calls a speaker. */
function speakerName(story, speaker) {
  if (speaker === "narrator") return "Narrator";
  if (speaker === "core") {
    const core = story.needs.voices.find(voice => voice.speaker === "core")?.core;
    return core ? `Core (${core})` : "Core";
  }
  if (speaker === "cmdr") return "Commander";
  return story.cast.find(member => member.id === speaker)?.name || speaker;
}

const linesOf = story => story.chapters.flatMap(chapter => chapter.lines);

/** The lines that use a picture, each once. */
function usedBy(story, picture) {
  const seen = new Set();
  return linesOf(story)
    .filter(line => line.picture === picture && !seen.has(line.id) && seen.add(line.id));
}

const artUrl = (story, route) => `${storyUrl(story.id)}/art/${route}`;

const CHOSEN = { kind: "met", word: "✓ Chosen" };
const NEEDED = { kind: "need", word: "Needed" };

/** A place on the bench, with a heading that says what it is for and how that stands. */
function workplace() {
  const title = el("h3", "d47-site-work__title");
  const state = el("span");
  const about = el("span", "d47-hint");
  const element = el("section", "", el("div", "d47-site-work__head", title, state, about));
  return {
    element,
    /** `edge` is the bar at the left: "met", "bad", "plain" for something under way, or "" for something needed. */
    head(text, { kind, word, edge = kind === "need" ? "" : kind }, scope = "") {
      say(title, text);
      say(state, word);
      mark(state, `d47-site-state ${kind}`);
      say(about, scope);
      mark(element, `d47-site-work ${edge}`);
    },
  };
}

/** The size a picture is drawn at, from the end of its address. */
const pictureSize = url => url.includes("/art/cover") ? "cover" : url.includes("/art/cast/") ? "portrait" : "line";

const SHAPES = {
  cover: "2 wide to 3 high, at least 1024 × 1536.",
  portrait: "Square, at least 1024 × 1024.",
  line: "Square, at least 1024 × 1024.",
};

/** A picture drawn whole, which opens at full size when it is pressed. `kind` is its size's class. */
function pictureButton(kind) {
  const image = el("img");
  image.draggable = false;
  const made = el("button", `d47-site-pic ${kind}`.trim(), image);
  made.type = "button";
  made.addEventListener("click", () => window.open(image.src, "_blank", "noopener"));
  return {
    element: made,
    image,
    show(src, alt, label) {
      if (image.getAttribute("src") !== src) image.src = src;
      if (image.alt !== alt) image.alt = alt;
      made.setAttribute("aria-label", label);
    },
  };
}

/** A cast member's tile. `change` is called when the author flips it. */
function checkboxTile(change) {
  const words = el("span");
  const element = el("div", "d47-checkbox", el("span", "d47-checkbox__box"), words);
  element.setAttribute("role", "checkbox");
  let on = false, off = false;

  function draw() {
    mark(element, `d47-checkbox${on ? " checked" : ""}${off ? " disabled" : ""}`);
    element.setAttribute("aria-checked", String(on));
    element.setAttribute("aria-disabled", String(off));
    element.tabIndex = off ? -1 : 0;
  }

  function flip() {
    if (off) return;
    on = !on;
    draw();
    change();
  }

  element.addEventListener("click", flip);
  element.addEventListener("keydown", event => {
    if (event.key !== " " && event.key !== "Enter") return;
    event.preventDefault();
    flip();
  });
  return {
    element,
    get checked() {
      return on;
    },
    show(checked, disabled, text) {
      [on, off] = [checked, disabled];
      say(words, text);
      draw();
    },
  };
}

/** A picture's place: the lines it is for, the picture, a file to choose or drop to add one, and what makes one. A finished picture
 * shows itself and one tile that opens the tools. `show` does not touch what is typed or chosen. */
function picturePlace(url) {
  const size = pictureSize(url);
  let about = "", seen = null, tools = false, was = null, sending = false, refusal = "", crowded = false, making = false;
  const work = workplace();
  const lines = el("div", "d47-site-rows");
  const note = el("p", "d47-hint");
  const whole = pictureButton(size);
  const change = tile("Change the picture", () => {
    tools = true;
    draw();
  });
  const beside = el("div", "d47-site-beside", whole.element,
    el("div", "", el("span", "d47-site-state met", "✓ Picture chosen"), change));
  const close = tile("Close the tools", () => {
    [tools, refusal] = [false, ""];
    draw();
  });

  const choose = el("input");
  choose.type = "file";
  choose.accept = "image/png,image/jpeg,image/webp";
  choose.hidden = true;
  choose.addEventListener("change", () => {
    send(choose.files[0]);
    choose.value = ""; // So that the same file can be chosen again.
  });
  const pick = tile("Choose a file", () => choose.click());
  const dropWords = el("div", "", el("span", "d47-site-name", "Drop a picture here"), el("br"),
    el("span", "d47-hint", SHAPES[size]));
  const refusedState = el("span", "d47-site-state bad", "Not added");
  const refusedWhy = el("span", "d47-site-say");
  const drop = el("div", "d47-site-drop", dropWords, refusedState, refusedWhy, pick, choose);
  const maker = pictureMaker(url, {
    element: drop,
    sending: () => sending,
    update(candidates, working) {
      [crowded, making] = [candidates, working];
      if (seen) draw();
    },
  });
  makers.set(url, maker);
  const tiles = el("div", "d47-site-tiles", close);
  work.element.append(lines, note, beside, maker.element, tiles);

  /** Adds the picture in `file`. A file the site refuses is said in the drop, and anything else goes to the line under the title. */
  async function send(file) {
    if (!file || sending) return;
    [sending, refusal] = [true, ""];
    maker.redraw();
    await act(async () => {
      try {
        await ask(url, file);
      } catch (error) {
        if (!error.status) throw error;
        [refusal, tools] = [error.message, true];
      } finally {
        sending = false;
      }
    });
  }

  work.element.addEventListener("dragover", event => {
    if (!event.dataTransfer.types.includes("Files")) return;
    event.preventDefault();
    work.element.classList.add("over");
  });
  work.element.addEventListener("dragleave", () => work.element.classList.remove("over"));
  work.element.addEventListener("drop", event => {
    if (!event.dataTransfer.types.includes("Files")) return;
    event.preventDefault();
    work.element.classList.remove("over");
    send(event.dataTransfer.files[0]);
  });

  function draw() {
    const [story, title, there, stamp, users, words] = seen;
    if (was === false && there) [tools, refusal] = [false, ""]; // A picture that has just been chosen puts the tools away.
    was = there;
    const state = there ? CHOSEN : NEEDED;
    work.head(title, making ? { ...state, edge: "plain" } : state);
    const key = JSON.stringify(users.map(line => [speakerName(story, line.speaker), line.text]));
    if (key !== about) {
      about = key;
      const who = line => users.length > 1 ? [el("span", "d47-site-state", speakerName(story, line.speaker)), el("br")] : [];
      lines.replaceChildren(...users.map(line => el("p", "d47-site-say", ...who(line), line.text)));
    }
    lines.hidden = !users.length;
    say(note, words && `${users.length > 1 ? "These lines have the same note" : "Your note"} in story.md: ${words}`);
    if (there) whole.show(`${url}?${stamp}`, title, "Open the picture at full size");
    beside.hidden = !there;
    change.hidden = tools;
    maker.element.hidden = Boolean(there) && !tools;
    tiles.hidden = !there || !tools;
    const slim = Boolean(there) || crowded;
    mark(drop, `d47-site-drop${slim && !refusal ? " slim" : ""}${refusal ? " bad" : ""}`);
    drop.setAttribute("role", refusal ? "alert" : "group");
    dropWords.hidden = Boolean(refusal);
    say(refusedWhy, refusal);
    refusedState.hidden = !refusal;
    pick.textContent = refusal ? "Choose another file" : "Choose a file";
  }

  /** `users` is the lines the picture is for, and `words` the note for it in story.md. */
  function show(story, title, there, stamp, users = [], words = "") {
    seen = [story, title, there, stamp, users, words];
    draw();
  }

  return { element: work.element, show };
}

function drawMakers(story, drawings) {
  for (const [route, drawing] of Object.entries(drawings?.places || {})) {
    makers.get(artUrl(story, route))?.show(drawings, drawing);
  }
}

const ORDER = ["first", "second"];
const NUMBERS = { 1: "one", 2: "two", 3: "three" };

/** The prompt, the cast members to choose and the pictures made, with `adding`, the place to drop a file. `show` does not touch
 * what is typed or chosen. */
function pictureMaker(url, adding) {
  let most = 0, started = false, listed = "", boxes = [], busy = false, last = null, said = "";
  const prompt = el("textarea", "d47-site-area");
  prompt.rows = 3;
  prompt.required = true;
  prompt.placeholder = "What the picture shows.";
  const cast = el("fieldset");
  const make = el("button", "d47-tile-button", "Make three pictures");
  const form = el("form", "d47-site-form", el("label", "", el("span", "d47-site-label", "Or make one here, from a prompt"), prompt),
    cast, el("div", "d47-site-tiles", make));
  form.addEventListener("submit", event => {
    event.preventDefault();
    act(() => ask(`${url}/make`, { prompt: prompt.value, cast: chosen().map(box => box.id) }));
  });

  const problemText = el("span", "d47-notice__text");
  const problem = el("div", "d47-notice", el("div", "d47-notice__main",
    el("span", "d47-notice__label", "No pictures can be made here"), problemText));
  problem.setAttribute("role", "alert");
  const lonely = el("p", "d47-hint");

  const stop = tile("Cancel", () => act(() => ask(`${url}/make/cancel`, {})));
  const waitMark = wait();
  waitMark.setAttribute("role", "img");
  const waitText = el("span");
  const waiting = el("div", "d47-wait-line", waitMark, waitText);
  const countText = el("span");
  const fill = el("div", "d47-gauge__fill");
  const counted = el("div", "d47-site-count", countText, el("div", "d47-gauge", fill));
  const failedText = el("span", "d47-notice__text");
  const failed = el("div", "d47-notice inline", el("div", "d47-notice__main",
    el("span", "d47-notice__label", "No pictures made"), failedText));
  failed.setAttribute("role", "alert");
  const line = el("div", "d47-site-slot__line", waiting, counted, failed, stop);
  const slot = el("div", "d47-site-slot", line);

  const made = el("div", "d47-site-cands");
  const label = el("span", "d47-site-label", "Made here, newest first");
  const rows = new Map();
  const ahead = [];

  const chosen = () => boxes.filter(box => box.tile.checked);

  /** Says which reference image each chosen portrait is, and lets no more than `most` be chosen. */
  function number() {
    const picked = chosen();
    for (const box of boxes) {
      const at = picked.indexOf(box);
      box.tile.show(at >= 0, busy || (at < 0 && picked.length >= most),
        at < 0 ? box.name : `${box.name} · ${ORDER[at]} reference image`);
    }
  }

  function list(members, picked) {
    boxes = members.map(member => {
      const tile = checkboxTile(number);
      tile.show(picked.includes(member.id), false, member.name);
      return { id: member.id, name: member.name, tile };
    });
    cast.replaceChildren(el("legend", "d47-site-label", `Cast members in the picture · ${NUMBERS[most] || most} at most`),
      el("div", "d47-checkbox-grid", ...boxes.map(box => box.tile.element)));
    cast.hidden = !boxes.length;
  }

  function row({ n, prompt: words }) {
    const picture = pictureButton("");
    picture.image.loading = "lazy";
    picture.show(`${url}/candidates/${n}`, `Picture ${n}`, `Open picture ${n} at full size`);
    picture.element.title = words;
    const use = tile("Use", () => act(() => ask(`${url}/use`, { candidate: n })));
    const used = el("div", "d47-site-cand__used", el("span", "d47-site-state met", "✓ In use"));
    return {
      element: el("figure", "d47-site-cand", picture.element, use, used),
      show(candidate) {
        use.hidden = candidate.used;
        used.hidden = !candidate.used;
      },
    };
  }

  /** The line under the prompt: how the pictures are going, what is sent, or why none were made. */
  function drawSlot(drawing) {
    const sending = adding.sending();
    waiting.hidden = counted.hidden = failed.hidden = true;
    if (drawing.making && drawing.counting) {
      say(countText, drawing.making);
      fill.style.width = `${Math.round(100 * drawing.made / drawing.asked)}%`;
      counted.hidden = false;
    } else if (drawing.making || sending) {
      const text = drawing.making || "Sending the picture.";
      say(waitText, text);
      waitMark.setAttribute("aria-label", text);
      waiting.hidden = false;
    } else if (drawing.failed) {
      say(failedText, drawing.failed);
      failed.hidden = false;
    }
    stop.hidden = !drawing.making;
    line.hidden = waiting.hidden && counted.hidden && failed.hidden;
  }

  function drawProblem(why) {
    if (why === said) return;
    said = why;
    const [, before, command] = /^(.*\bwith: )(.+)$/s.exec(why || "") || [];
    problemText.replaceChildren(...(command ? [before, el("span", "d47-site-mono", command)] : [why || ""]));
  }

  function show(drawings, drawing) {
    last = [drawings, drawing];
    most = drawings.most;
    busy = Boolean(drawing.making);
    const members = drawings.cast;
    const key = JSON.stringify(members.map(member => [member.id, member.name]));
    if (!started || key !== listed) list(members, started ? chosen().map(box => box.id) : drawing.cast);
    if (!started) prompt.value = drawing.prompt;
    [started, listed] = [true, key];
    number();
    drawProblem(drawings.problem);
    wrap.className = drawings.problem ? "d47-site-stack" : "d47-site-maker";
    form.hidden = Boolean(drawings.problem);
    problem.hidden = !drawings.problem;
    prompt.disabled = busy;
    make.disabled = Boolean(drawings.problem || busy);
    drawSlot(drawing);
    const candidates = [...drawing.candidates].sort((a, b) => b.n - a.n);
    for (const candidate of candidates) {
      if (!rows.has(candidate.n)) rows.set(candidate.n, row(candidate));
      rows.get(candidate.n).show(candidate);
    }
    for (const n of rows.keys()) if (!candidates.some(candidate => candidate.n === n)) rows.delete(n);
    const to = busy ? Math.max(0, (drawing.asked || 0) - (drawing.made || 0)) : 0;
    while (ahead.length < to) ahead.push(el("figure", "d47-site-cand", el("div", "d47-site-pic to-come", "To come"),
      el("div", "d47-site-cand__used")));
    arrange(made, [...ahead.slice(0, to), ...candidates.map(candidate => rows.get(candidate.n).element)]);
    const pictured = candidates.length > 0 || to > 0;
    label.hidden = made.hidden = !pictured;
    say(lonely, pictured || busy ? "" : drawings.problem ? "A picture can still be added from a file." : "No pictures made here yet.");
    adding.update(candidates.length > 0, busy);
  }

  const wrap = el("div", "d47-site-maker", adding.element, form, problem);
  return { element: el("div", "d47-site-tools", wrap, slot, label, made, lonely), show, redraw: () => last && show(...last) };
}

function button(text, press) {
  const made = el("button", "", text);
  made.type = "button";
  made.addEventListener("click", press);
  return made;
}

/** A button drawn as a tile. */
function tile(text, press) {
  const made = button(text, press);
  made.className = "d47-tile-button";
  return made;
}

/** Sets an element's classes, when they are not those it has. */
function mark(element, kinds) {
  if (element.className !== kinds.trim()) element.className = kinds.trim();
}

/** Makes `elements` the children of `parent`. One that is in its place is not moved, because a sound that is moved stops. */
function arrange(parent, elements) {
  const wanted = new Set(elements);
  for (const child of [...parent.children]) if (!wanted.has(child)) child.remove();
  elements.forEach((element, i) => {
    if (parent.children[i] !== element) parent.insertBefore(element, parent.children[i] || null);
  });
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

/** A speaker's place on the bench. `show` brings it up to date without touching what is typed or playing. */
function speakerSection(url) {
  let story, voices, speaker, spoken = [], filled = "";
  const work = workplace();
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
        if (waiting && reading.isConnected) reading.play().catch(() => {}); // The browser may not let a page play by itself.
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
    const there = story.needs.voices.some(voice => voice.speaker === speaker.speaker && voice.there);
    work.head(`Voice of ${speakerName(story, speaker.speaker)}`, there ? CHOSEN : NEEDED,
      speaker.shared ? "Shared: every story with this speaker uses this voice." : "This story only: no other story uses this voice.");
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
    arrange(samples, speaker.samples.map(sample => rows.get(sample.seed).element));
  }

  work.element.append(el("div", "d47-site-old speaker", voice, problem, controls, samples));
  return { element: work.element, show };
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

/** Plays takes one after another. Each is `{url, line, label}`, where `line` is the id of the line it is a take of. */
const player = (() => {
  const audio = new Audio();
  let waiting = [];
  let now = null;

  function next() {
    now = waiting.shift() || null;
    draw();
    if (!now) return;
    audio.src = now.url;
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
    if (now) play([]);
  }

  audio.addEventListener("ended", next);
  return { play, stop, label: () => now?.label || "", line: () => now?.line };
})();

const storyUrl = story => `/api/stories/${encodeURIComponent(story)}`;

/** What a run waits for, or the first line in progress and how many more are made with it. */
function whatIsRecorded(story, recordings) {
  const [first, ...others] = recordings.working;
  const line = first && story.chapters.flatMap(chapter => chapter.lines).find(line => line.id === first);
  if (!line) return recordings.status;
  const more = others.length ? ` and ${count(others.length, "more line")}` : "";
  return `${recordings.status}\n${speakerName(story, line.speaker)}: “${line.text}”${more}`;
}

const used = (recordings, line) => recordings.lines[line.id]?.find(take => take.used);

const clock = length => `${Math.floor(length / 60)}:${String(Math.floor(length % 60)).padStart(2, "0")}`;

const openStory = () => act(() => ask(`${storyUrl(current())}/open`, {}));
const checkStory = () => act(() => ask(`${storyUrl(current())}/check`, {}));

/** What to play for a take of a line. Its label gives the line's number in the script. */
const sound = (story, line, take) => ({
  url: `${storyUrl(story.id)}/lines/${line.id}/takes/${take.take}`,
  line: line.id,
  label: `Playing line ${linesOf(story).findIndex(other => other.id === line.id) + 1} · ${speakerName(story, line.speaker)}`,
});

/** Whether a line has a picture in story.md that has not been added. */
const lacksPicture = (story, line) => Boolean(line.picture)
  && !story.needs.pictures.find(picture => picture.id === line.picture)?.there;

/** What is being done about a line's recording, or what it still needs. */
function lineState(story, recordings, line) {
  const taken = used(recordings, line);
  if (recordings.working.includes(line.id)) return { kind: "now", word: "Recording now", edge: "plain" };
  if (recordings.asked.includes(line.id)) return { kind: "", word: "Waiting to be recorded again", edge: "plain" };
  if (lacksPicture(story, line)) return { kind: "need", word: taken ? "Picture needed" : "Picture and recording needed" };
  if (!taken) return { kind: "need", word: recordings.lines[line.id]?.length ? "Take not used: length limit" : "Recording needed" };
  return { kind: "met", word: `✓ ${clock(taken.seconds)}` };
}

/** Each line's place on the bench, by its address. */
const linePlaces = new Map();

/** A line's place: its words, its takes, and what plays and records it. */
function linePlace(url) {
  let play = null, drawnTakes = "";
  const work = workplace();
  const words = el("p", "d47-site-say");
  const limit = el("p", "d47-hint");
  const listen = tile("Play", () => play());
  const again = tile("Record again", () => act(() => ask(`${url}/record`, {})));
  const takes = el("ul", "takes");
  work.element.append(words, limit, el("div", "d47-site-tiles", listen, again), el("div", "d47-site-old", takes));

  function takeRow(story, line, take) {
    const row = el("li", "", el("span", "quiet", `Take ${take.take} · ${take.seconds} s`));
    if (take.limit) row.append(el("span", "missing", "Reached the length limit"));
    row.append(button("Play", () => player.play([sound(story, line, take)])));
    row.append(take.used ? el("span", "there", "In use")
      : button("Use this take", () => act(() => ask(`${url}/use`, { take: take.take }))));
    return row;
  }

  function show(story, recordings, line) {
    const found = recordings.lines[line.id] || [];
    const taken = used(recordings, line);
    const state = lineState(story, recordings, line);
    work.head(`${speakerName(story, line.speaker)}’s line`, state.kind === "met" ? { kind: "met", word: "✓ Nothing needed" } : state);
    say(words, line.text);
    say(limit, !taken && found.length ? "Its take reached the length limit, so it is not used." : "");
    play = () => player.play([sound(story, line, taken)]);
    listen.disabled = !taken;
    again.hidden = Boolean(recordings.problem) || !found.length;
    again.disabled = state.edge === "plain" || recordings.pausing;
    // A single take in use has nothing to choose between.
    const shown = found.length > 1 || (found.length && !taken) ? found : [];
    const key = JSON.stringify(shown);
    if (key !== drawnTakes) {
      drawnTakes = key;
      takes.replaceChildren(...shown.map(take => takeRow(story, line, take)).reverse());
    }
  }

  return { element: work.element, show };
}

/** The place for the recordings of the whole story. */
const recordingsPlace = (() => {
  const work = workplace();
  const recording = el("p", "said");
  recording.setAttribute("aria-live", "polite");
  const failed = el("p", "missing said");
  const mp3s = el("p", "quiet");
  const mp3sFailed = el("p", "missing said");
  const record = tile("Record", () => act(() => ask(`${storyUrl(current())}/record`, {})));
  const pause = tile("Pause", () => act(() => ask(`${storyUrl(current())}/record/pause`, {})));
  work.element.append(el("div", "d47-site-old", recording, failed, mp3s, mp3sFailed), el("div", "d47-site-tiles", record, pause));

  function show(story, recordings) {
    const { recorded, recordings: all } = story.needs;
    const left = all - recorded;
    work.head(`${recorded} of ${count(all, "line")} recorded`, !left ? { kind: "met", word: "✓ Finished" }
      : recordings.running ? { kind: "now", word: `${left} to go`, edge: "plain" } : { kind: "need", word: `${left} needed` });
    say(recording, whatIsRecorded(story, recordings));
    say(failed, recordings.failed);
    say(mp3s, recordings.mp3s.left ? `Making the MP3 files: ${recordings.mp3s.left} to go.` : "");
    say(mp3sFailed, recordings.mp3s.failed && `The MP3 files could not be made: ${recordings.mp3s.failed}`);
    record.hidden = Boolean(recordings.problem);
    record.disabled = recordings.running || !left;
    pause.hidden = !recordings.status;
    pause.disabled = recordings.pausing;
  }

  return { element: work.element, show };
})();

/** The place for the faults in story.md, with the one that was pressed. */
const faultsPlace = (() => {
  const work = workplace();
  const where = el("p", "d47-site-mono");
  const fault = el("p", "d47-site-say");
  const advice = el("p", "d47-site-para");
  work.element.append(where, fault, advice,
    el("div", "d47-site-tiles", tile("Open story.md", openStory), tile("Check again", checkStory)));

  function show(story, at) {
    const faults = faultsOf(story);
    const own = story.faults?.length;
    work.head(faults.length ? `${count(faults.length, "fault")} in story.md` : "No faults in story.md",
      faults.length ? { kind: "bad", word: own ? "Stops publishing and recording" : "Stops publishing" } : { kind: "met", word: "✓ Put right" });
    const shown = faults[at.fault];
    say(where, shown?.line ? `Line ${shown.line}` : "");
    say(fault, shown?.text);
    say(advice, faults.length && `Correct ${faults.length === 1 ? "it" : "them"} in story.md and save it. The site checks the file again by `
      + `itself after each save.${own ? " No line can be recorded until then." : ""}`);
  }

  return { element: work.element, show };
})();

/** How the author left each story's page, by the story's id: what is on the bench and which rows are open.
 *
 * `at` is `{key, line, pressed, fault}`. `key` names an item as `itemsOf` does, `line` is the line in the script that led to it,
 * `pressed` says that the author pressed that line, and `fault` is the place in the list of the fault shown. */
const views = new Map();

function viewOf(story) {
  if (!views.has(story.id)) views.set(story.id, { at: null, open: new Set(), finished: false, faults: false });
  return views.get(story.id);
}

/** Everything that can be on the bench, in the order it is stepped through, and whether it is still needed. A picture's key is the
 * end of its address. A line comes after its picture, so that stepping on from it goes to the next picture in the script. */
function itemsOf(story, recordings) {
  const { cover, portraits, pictures: drawn, voices, recordings: all } = story.needs;
  const lines = linesOf(story);
  const items = new Map();
  const add = (key, needed, line = null) => items.has(key) || items.set(key, { key, needed, line });
  add("faults", faultsOf(story).length > 0);
  for (const voice of voices) add(`voice/${voice.speaker}`, !voice.there);
  add("cover", !cover);
  for (const member of portraits) add(`cast/${member.id}`, !member.there);
  const there = new Map(drawn.map(picture => [picture.id, picture.there]));
  for (const line of lines) {
    if (there.has(line.picture)) add(`lines/${line.picture}`, !there.get(line.picture), line.id);
    add(`line/${line.id}`, false, line.id);
  }
  for (const picture of drawn) add(`lines/${picture.id}`, !picture.there);
  const left = lines.find(line => !used(recordings, line));
  if (all) add("recordings", Boolean(left), left?.id);
  return [...items.values()];
}

const wide = matchMedia("(min-width: 984px)");

/** Puts an item on the bench. The bench is under the script in a narrow window, so it is scrolled to there. */
function press(key, line = null, fault = 0) {
  viewOf(latest.story).at = { key, line, pressed: Boolean(line), fault };
  draw();
  $("bench").scrollTop = 0;
  if (!wide.matches) scrollBy(0, $("bench").getBoundingClientRect().top - $("story").firstElementChild.offsetHeight - 16);
}

/** Puts an item on the bench and opens the chapter of the line it is for. */
function arrive(view, story, item) {
  view.at = { key: item.key, line: item.line, pressed: false, fault: 0 };
  const chapter = story.chapters.findIndex(chapter => chapter.lines.some(line => line.id === item.line));
  if (chapter >= 0) view.open.add(chapter);
}

/** Goes to the next thing that is still needed, or with -1 to the one before. */
function step(by) {
  const { story, recordings } = latest;
  const view = viewOf(story);
  const items = itemsOf(story, recordings);
  const from = items.findIndex(item => item.key === view.at.key);
  for (let i = 1; i <= items.length; i++) {
    const item = items[(from + by * i + items.length) % items.length];
    if (!item.needed) continue;
    arrive(view, story, item);
    draw();
    $("bench").scrollTop = 0;
    if (wide.matches) $("split").querySelector(".d47-site-side .selected")?.scrollIntoView({ block: "nearest" });
    return;
  }
}

/** Shows items in `parent`. `make` makes a row as `{element, show}`, and each row is used again for what is at its place later. */
function rowsIn(parent, make) {
  const rows = [];
  return items => {
    while (rows.length < items.length) rows.push(make());
    items.forEach((item, i) => rows[i].show(item));
    arrange(parent, rows.slice(0, items.length).map(row => row.element));
  };
}

/** A row that puts something on the bench: whose it is, its words, its picture and its state. */
function scriptRow() {
  let go = null;
  const who = el("span", "d47-site-state d47-site-who");
  const words = el("span", "d47-site-line");
  const picture = el("img");
  picture.alt = "The picture for this line";
  picture.loading = "lazy";
  picture.draggable = false;
  const thumb = el("span", "d47-site-pic thumb", picture);
  const state = el("span");
  const element = button("", () => go());
  element.append(who, words, thumb, state);
  return {
    element,
    show({ speaker, text, src, kind, word, selected, playing, press }) {
      go = press;
      say(who, speaker);
      say(words, text);
      if (src && picture.getAttribute("src") !== src) picture.src = src;
      thumb.hidden = !src;
      say(state, word);
      mark(state, `d47-site-state ${kind}`);
      showAs(element, `d47-list-row compact${playing ? " is-playing" : ""}`, selected);
    },
  };
}

/** Sets a row's classes, and says whether it is what the bench shows. */
function showAs(element, kinds, selected) {
  mark(element, `${kinds}${selected ? " selected" : ""}`);
  if (selected) element.setAttribute("aria-current", "true");
  else element.removeAttribute("aria-current");
}

/** A row of a fault, which goes to the bench when it is pressed, or of a warning, which does not. */
function foundRow(tag, kind, word) {
  let go = null;
  const where = el("span", "d47-site-mono d47-site-where");
  const text = el("span", "d47-site-line");
  const element = el(tag, "", where, text, el("span", `d47-site-state ${kind}`, word));
  if (tag === "button") {
    element.type = "button";
    element.addEventListener("click", () => go());
  }
  return {
    element,
    show(found) {
      go = found.press;
      const line = found.line ? `Line ${found.line}` : "";
      if (where.textContent !== line) where.textContent = line;
      say(text, found.text);
      showAs(element, "d47-list-row compact d47-site-still", Boolean(found.selected));
    },
  };
}

const caret = () => {
  const made = el("span", "d47-site-caret", "▼");
  made.setAttribute("aria-hidden", "true");
  return made;
};

/** Turns the caret of a row that opens, and says whether it is open. */
function fold(row, open) {
  row.firstElementChild.classList.toggle("is-shut", !open);
  row.setAttribute("aria-expanded", String(open));
}

/** A chapter: the row that opens it, and while it is open, Play all and its lines. */
function chapterRows() {
  let flip = null, playAll = null;
  const name = el("span", "d47-site-name");
  const size = el("span", "d47-site-state");
  const state = el("span");
  const head = button("", () => flip());
  head.className = "d47-list-row compact";
  head.append(caret(), name, size, state);
  const all = tile("Play all", () => playAll());
  const left = el("span", "d47-hint");
  const tools = el("div", "d47-site-tiles", all, left);
  const lines = el("div", "d47-site-rows");
  const element = el("div", "", head, tools, lines);
  const showLines = rowsIn(lines, scriptRow);
  return {
    element,
    show({ title, count: many, pictures: noPicture, recordings: noTake, open, rows, flip: turn, playAll: start, sounds }) {
      [flip, playAll] = [turn, start];
      const words = [noPicture && count(noPicture, "picture"), noTake && count(noTake, "recording")].filter(Boolean).join(" · ");
      mark(element, `d47-site-chapter${open ? " is-open" : ""}`);
      fold(head, open);
      say(name, title);
      say(size, words ? "" : count(many, "line"));
      say(state, words ? `${words} needed` : "✓ Finished");
      mark(state, `d47-site-state ${words ? "need" : "met"}`);
      tools.hidden = lines.hidden = !open;
      all.disabled = !sounds;
      say(left, noTake && sounds ? `${count(noTake, "line")} not recorded, left out.` : "");
      showLines(open ? rows() : []);
    },
  };
}

const MOST_FAULTS = 10;

const showFaults = rowsIn($("fault-rows"), () => foundRow("button", "bad", "Fault"));
const showWarnings = rowsIn($("warnings"), () => foundRow("div", "need", "Warning"));
const showWhole = rowsIn($("whole-rows"), scriptRow);
const showFinished = rowsIn($("finished-rows"), scriptRow);
const showChapters = rowsIn($("chapters"), chapterRows);

/** Draws a story's page from the last answer. What is typed, chosen or playing stays as it is. */
function draw() {
  drawStatus();
  if (!latest || latest.story.id !== current()) return;
  const { story, voices, recordings, drawings } = latest;
  document.title = story.title || story.id;
  say($("title"), story.title || story.id);
  drawPublish(story);
  const checked = Boolean(story.needs && recordings);
  $("split").hidden = !checked;
  if (!checked) return;
  divider.show(); // Its ends depend on the width, which the page has only while it is shown.

  const typing = document.activeElement;
  const view = viewOf(story);
  const items = itemsOf(story, recordings);
  const todo = items.filter(item => item.needed);
  if (!items.some(item => item.key === view.at?.key)) arrive(view, story, todo[0] || items.find(item => item.key === "cover"));
  const faults = faultsOf(story);
  view.at.fault = Math.max(0, Math.min(view.at.fault, faults.length - 1));
  drawSide(story, recordings, view, faults);
  drawBench(story, voices, recordings, drawings, view);

  const place = todo.findIndex(item => item.key === view.at.key);
  const many = $("bench-many");
  say(many, !todo.length ? "✓ Nothing more needed" : `${todo.length} ${faults.length ? "to put right" : "still needed"}`);
  mark(many, `d47-site-state ${todo.length ? "need" : "met"}`);
  say($("bench-place"), place < 0 ? "" : `${place + 1} of ${todo.length}`);
  for (const id of ["previous", "next"]) {
    $(id).hidden = !todo.length;
    $(id).disabled = todo.length === 1 && place === 0;
  }
  if (typing !== document.activeElement && typing?.isConnected) typing.focus({ preventScroll: true });
}

function drawSide(story, recordings, view, faults) {
  const { at } = view;
  const { cover, portraits, voices } = story.needs;
  const warnings = story.warnings || [];
  for (const id of ["faults-head", "faults"]) $(id).hidden = !faults.length;
  say($("faults-aside"), `${faults.length} ${faults.length === 1 ? "stops" : "stop"} it being published`);
  showFaults((view.faults ? faults : faults.slice(0, MOST_FAULTS)).map((fault, i) => ({
    ...fault, selected: at.key === "faults" && at.fault === i, press: () => press("faults", null, i),
  })));
  const more = faults.length - MOST_FAULTS;
  $("more-faults").hidden = more <= 0;
  fold($("more-faults"), view.faults);
  say($("more-faults-count"), `${more} more`);
  say($("more-faults-state"), view.faults ? `Hide ${more}` : `Show all ${faults.length}`);
  for (const id of ["warnings-head", "warnings"]) $(id).hidden = !warnings.length;
  say($("warnings-name"), `${warnings.length === 1 ? "Warning" : "Warnings"} in story.md`);
  say($("warnings-aside"), `${warnings.length === 1 ? "Does" : "Do"} not stop it being published`);
  showWarnings(warnings);
  $("warnings-head").classList.toggle("first", !faults.length);
  $("whole-head").classList.toggle("first", !faults.length && !warnings.length);

  const part = (key, speaker, text, there) => ({
    speaker, text, there, ...(there ? CHOSEN : NEEDED), selected: at.key === key, press: () => press(key),
  });
  const parts = [
    ...voices.map(voice => part(`voice/${voice.speaker}`, "Voice", speakerName(story, voice.speaker), voice.there)),
    part("cover", "Cover", "Cover of the story", cover),
    ...portraits.map(member => part(`cast/${member.id}`, "Portrait", member.name || member.id, member.there)),
  ];
  const left = parts.filter(one => !one.there);
  const finished = parts.filter(one => one.there);
  say($("whole-aside"), left.length ? `${left.length} needed` : "✓ Finished");
  showWhole(left);
  $("whole-rows").hidden = !left.length;
  $("finished").hidden = !finished.length;
  fold($("finished-fold"), view.finished);
  say($("finished-state"), `${view.finished ? "Hide" : "Show"} ${finished.length} finished`);
  showFinished(view.finished ? finished : []);
  $("no-cast").hidden = Boolean(voices.length || portraits.length);

  const chapters = story.chapters.map((chapter, n) => ({ ...chapter, n })).filter(chapter => chapter.lines.length);
  const lines = chapters.reduce((sum, chapter) => sum + chapter.lines.length, 0);
  say($("script-aside"), lines ? `${count(chapters.length, "chapter")} · ${count(lines, "line")}` : "No lines yet");
  $("no-lines").hidden = Boolean(lines);
  showChapters(chapters.map(chapter => drawnChapter(story, recordings, view, chapter)));
}

function drawnChapter(story, recordings, view, { n, beat, title, lines }) {
  const { at, open } = view;
  const recorded = lines.filter(line => used(recordings, line));
  return {
    title: [`Chapter ${n + 1}`, beat, title].filter(Boolean).join(" · "),
    count: lines.length,
    pictures: new Set(lines.filter(line => lacksPicture(story, line)).map(line => line.picture)).size,
    recordings: new Set(lines.filter(line => !used(recordings, line)).map(line => line.id)).size,
    sounds: recorded.length,
    open: open.has(n),
    flip() {
      if (!open.delete(n)) open.add(n);
      draw();
    },
    playAll: () => player.play(recorded.map(line => sound(story, line, used(recordings, line)))),
    rows: () => lines.map(line => {
      const picture = story.needs.pictures.find(picture => picture.id === line.picture);
      const playing = player.line() === line.id;
      return {
        speaker: speakerName(story, line.speaker),
        text: line.text,
        src: picture?.there ? `${artUrl(story, artRoute(picture))}?${picture.stamp}` : "",
        ...(playing ? { kind: "now", word: "Playing" } : lineState(story, recordings, line)),
        playing,
        selected: at.line === line.id,
        press: () => press(lacksPicture(story, line) ? `lines/${line.picture}` : `line/${line.id}`, line.id),
      };
    }),
  };
}

const artRoute = picture => `lines/${encodeURIComponent(picture.id)}`;

/** Puts what the author is at on the bench, and brings every place made so far up to date. */
function drawBench(story, voices, recordings, drawings, view) {
  const shown = placesAt(story, recordings, view);
  for (const speaker of voices?.speakers || []) sections.get(voiceUrl(story, speaker.speaker))?.show(story, voices, speaker);
  const { cover, coverStamp, portraits, pictures: drawn } = story.needs;
  pictures.get(artUrl(story, "cover"))?.show(story, "Cover of the story", cover, coverStamp);
  for (const member of portraits) {
    pictures.get(artUrl(story, `cast/${encodeURIComponent(member.id)}`))
      ?.show(story, `Portrait of ${member.name || member.id}`, member.there, member.stamp);
  }
  for (const picture of drawn) {
    const place = pictures.get(artUrl(story, artRoute(picture)));
    if (!place) continue;
    const users = usedBy(story, picture.id);
    const whose = users.length === 1 ? `${speakerName(story, users[0].speaker)}’s line` : count(users.length, "line");
    place.show(story, `Picture for ${whose}`, picture.there, picture.stamp, users, picture.image);
  }
  drawMakers(story, drawings);
  arrange($("places"), shown.map(place => place.element));
}

const voiceUrl = (story, speaker) => `${storyUrl(story.id)}/voices/${encodeURIComponent(speaker)}`;

/** The place kept in `places` at `url`, made the first time it is asked for. */
function kept(places, url, make) {
  if (!places.has(url)) places.set(url, make(url));
  return places.get(url);
}

/** The places the bench shows for what the author is at, from the top. */
function placesAt(story, recordings, { at }) {
  const [kind, id] = at.key.split("/");
  const picture = end => kept(pictures, artUrl(story, end), picturePlace);

  /** A line's place, and the recordings from the time that the line needs one or a run is under way. */
  function spoken(id) {
    const line = linesOf(story).find(line => line.id === id);
    const place = kept(linePlaces, `${storyUrl(story.id)}/lines/${id}`, linePlace);
    place.show(story, recordings, line);
    at.recordings ||= !used(recordings, line) || Boolean(recordings.status);
    if (!at.recordings) return [place];
    recordingsPlace.show(story, recordings);
    return [place, recordingsPlace];
  }

  switch (kind) {
    case "faults":
      faultsPlace.show(story, at);
      return [faultsPlace];
    case "voice":
      return [kept(sections, voiceUrl(story, id), speakerSection)];
    case "recordings":
      recordingsPlace.show(story, recordings);
      return [recordingsPlace];
    case "lines":
      return [picture(`lines/${encodeURIComponent(id)}`), ...(at.pressed && recordings.lines[at.line] ? spoken(at.line) : [])];
    case "line": {
      const line = linesOf(story).find(line => line.id === id);
      const drawn = story.needs.pictures.some(picture => picture.id === line.picture);
      return [...spoken(id), ...(drawn ? [picture(`lines/${encodeURIComponent(line.picture)}`)] : [])];
    }
    default:
      return [picture(id === undefined ? kind : `${kind}/${encodeURIComponent(id)}`)];
  }
}

/** The divider shares the width between the script and the bench. The place it was left in is kept for every story. */
const divider = (() => {
  const KEPT = "story-site.divider";
  const START = 52;
  const [SCRIPT, GAP, BENCH, SIDES] = [420, 28, 480, 56]; // As the split's columns and padding in d47.css.
  const element = $("divider");
  const split = $("split");
  let at = START, grabbed = null;

  /** The ends of the divider in this window, in hundredths, between which neither side is too narrow. */
  function ends() {
    const room = split.clientWidth - SIDES - GAP;
    if (room <= SCRIPT + BENCH) return [100 * SCRIPT / (SCRIPT + BENCH), 100 * SCRIPT / (SCRIPT + BENCH)];
    return [Math.max(30, 100 * SCRIPT / room), Math.min(70, 100 - 100 * BENCH / room)];
  }

  const within = place => Math.min(ends()[1], Math.max(ends()[0], place));

  function show() {
    const [least, most] = ends();
    split.style.gridTemplateColumns = `minmax(${SCRIPT}px, ${at}fr) ${GAP}px minmax(${BENCH}px, ${100 - at}fr)`;
    element.setAttribute("aria-valuemin", Math.round(least));
    element.setAttribute("aria-valuemax", Math.round(most));
    element.setAttribute("aria-valuenow", Math.round(within(at)));
  }

  function move(place) {
    at = place;
    show();
  }

  function keep() {
    try {
      localStorage.setItem(KEPT, at);
    } catch { /* The browser keeps nothing for the page. The divider still moves. */ }
  }

  function drop() {
    if (grabbed === null) return;
    grabbed = null;
    split.classList.remove("is-dragging");
    element.classList.remove("is-on");
    keep();
  }

  element.addEventListener("pointerdown", event => {
    if (event.button !== 0) return;
    event.preventDefault();
    element.setPointerCapture(event.pointerId);
    element.focus({ preventScroll: true });
    grabbed = event.clientX - element.getBoundingClientRect().left;
    split.classList.add("is-dragging");
    element.classList.add("is-on");
  });
  element.addEventListener("pointermove", event => {
    if (grabbed === null) return;
    const room = split.clientWidth - SIDES - GAP;
    move(within(100 * (event.clientX - grabbed - split.getBoundingClientRect().left - SIDES / 2) / room));
  });
  element.addEventListener("lostpointercapture", drop);
  element.addEventListener("dblclick", () => {
    move(START);
    keep();
  });
  element.addEventListener("keydown", event => {
    const [least, most] = ends();
    const place = { ArrowLeft: within(at) - 2, ArrowRight: within(at) + 2, Home: least, End: most }[event.key];
    if (place === undefined) return;
    event.preventDefault();
    move(within(place));
    keep();
  });
  addEventListener("resize", show);

  try {
    const left = parseFloat(localStorage.getItem(KEPT));
    if (left >= 30 && left <= 70) at = left;
  } catch { /* As above. */ }
  show();
  return { show };
})();

const bytes = size => size >= 1048576 ? `${(size / 1048576).toFixed(1)} MB` : size >= 1024 ? `${(size / 1024).toFixed(1)} KB` : `${size} bytes`;

function drawPublish(story) {
  $("publish").textContent = story.published ? "Publish again" : "Publish";
  $("publish").disabled = story.publishing;
  $("withdraw").hidden = !story.published;
  $("withdraw").disabled = story.publishing;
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

let start = "template";

for (const segment of $("new-start").children) {
  segment.addEventListener("click", () => {
    start = segment.dataset.start;
    for (const other of $("new-start").children) {
      other.classList.toggle("selected", other === segment);
      other.setAttribute("aria-checked", String(other === segment));
    }
  });
}

const ID = /^[a-z0-9]+(-[a-z0-9]+)*$/;

/** Says why the id was refused under its field, or clears it. */
function idProblem(text) {
  $("new-id-problem").textContent = text;
  $("new-id-problem").hidden = !text;
  $("new-id-field").classList.toggle("invalid", Boolean(text));
}

$("new-id").addEventListener("input", () => idProblem(""));

$("new").addEventListener("submit", event => {
  event.preventDefault();
  const form = event.target;
  const id = form.elements.id.value.trim();
  if (id && !ID.test(id)) return idProblem("The id is lower-case letters and numbers joined by hyphens.");
  const data = { title: form.elements.title.value, id, genre: form.elements.genre.value, start };
  act(async () => {
    try {
      const made = await ask("/api/stories", data);
      form.reset();
      idProblem("");
      location.hash = made.id;
    } catch (error) {
      if (error.field !== "id") throw error;
      idProblem(error.message);
    }
  });
});

$("open").addEventListener("click", openStory);
$("check").addEventListener("click", checkStory);
$("stop").addEventListener("click", () => player.stop());
$("previous").addEventListener("click", () => step(-1));
$("next").addEventListener("click", () => step(1));

for (const [id, part] of [["finished-fold", "finished"], ["more-faults", "faults"]]) {
  $(id).addEventListener("click", () => {
    const view = viewOf(latest.story);
    view[part] = !view[part];
    draw();
  });
}

// A browser opens a file that is dropped beside its place, and the page and what is typed on it are gone.
for (const kind of ["dragover", "drop"]) {
  addEventListener(kind, event => {
    if (event.dataTransfer?.types.includes("Files") && !event.target.closest?.("input[type=file]")) event.preventDefault();
  });
}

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
