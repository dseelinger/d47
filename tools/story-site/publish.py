"""Sends a story to the GitHub release `stories-2`, and takes it off the list again. Only `Publisher.send` and
`Publisher.withdraw` write to GitHub.

    index.json             the list of cards, shared by every story
    <id>.sealed            `build/story.json`, packed as base64 over raw deflate
    <id>.media.zip         `<line id>.mp3` and `<picture id>.jpg`, the ones `build/assets.json` names
    <id>.cover.jpg         the cover
    <id>.<cast id>.jpg     a portrait

The card is `build/card.json` and the fields below, which the app reads: `sealedSha256`, `mediaSha256`, `cover`,
`castPictures`, `pictureSha256` and `number`. Every other card in `index.json` is written back as it was read.
"""

import base64
import hashlib
import json
import mimetypes
import os
import shutil
import subprocess
import threading
import typing
import zipfile
import zlib

import recordings
import stories

SLUG = "dseelinger/d47"
RELEASE = "stories-2"
INDEX = "index.json"
NEXT = "index.next.json"
FORMAT = 2
SEALED = ".sealed"
MEDIA = ".media.zip"

# Fixed, so that building a story twice gives the same bytes.
_ZIP_TIME = (2020, 1, 1, 0, 0, 0)

_RELEASE_NAME = "Stock stories"
_RELEASE_TEXT = "Stock story files downloaded by d47. Not an app version."


class Refused(Exception):
    """The story cannot be published as it is. `items` is each thing to put right, as `item` makes it."""

    def __init__(self, message, items):
        super().__init__(message)
        self.items = items


class Failed(Exception):
    """GitHub did not do what was asked, or the release is not in a state to be added to. The message is for the author."""


class Gh:
    """`gh api`, which sends nothing but what it is given."""

    def api(self, *arguments):
        """The finished `gh api` process; its output is bytes."""
        try:
            return subprocess.run(["gh", "api", *arguments], capture_output=True, check=False, stdin=subprocess.DEVNULL,
                                  creationflags=subprocess.CREATE_NO_WINDOW)
        except OSError as e:
            raise Failed(f"gh could not be run: {e.strerror or e}") from None


class File(typing.NamedTuple):
    name: str
    path: str
    size: int
    sha256: str


class Built(typing.NamedTuple):
    """The files of a story as they will be sent, made in a folder of their own, and its card without a number."""
    story: str
    title: str
    files: list
    card: dict
    chapters: tuple = ()

    @property
    def token(self):
        """Changes when anything the author is asked about changes."""
        said = [self.story, self.title, RELEASE, [[file.name, file.size, file.sha256] for file in self.files]]
        return hashlib.sha256(json.dumps(said).encode("utf-8")).hexdigest()


def _said(done):
    return done.stderr.decode("utf-8", "replace").strip() or f"gh ended with code {done.returncode} and said nothing."


def _hash(path):
    digest = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            digest.update(chunk)
    return digest.hexdigest()


def _file(name, path):
    return File(name, path, os.path.getsize(path), _hash(path))


def seal(story_json):
    """The text of a `.sealed` file holding the bytes `story_json`."""
    packer = zlib.compressobj(9, zlib.DEFLATED, -15)
    text = base64.b64encode(packer.compress(story_json) + packer.flush()).decode("ascii")
    return "\n".join(text[at:at + 100] for at in range(0, len(text), 100)) + "\n"


def unseal(text):
    """The bytes `seal` packed into `text`."""
    return zlib.decompress(base64.b64decode(text), -15)


def moved_chapters(published, titles):
    """Each published chapter that is not at its place among `titles`, as its number, its title and whether it is `gone` or
    `moved`. Chapters after the published ones are not looked at."""
    found = []
    for at, title in enumerate(published):
        if at < len(titles) and titles[at] == title:
            continue
        found.append({"number": at + 1, "title": title, "kind": "moved" if title in titles else "gone"})
    return found


def _short(text):
    text = " ".join(text.split())
    return text if len(text) <= 60 else text[:57] + "..."


def item(kind, name, text, place=None, **more):
    """One thing that stops a story being published: its kind, what it is about and a sentence. `place` is where the page puts
    it right: `faults`, `voice/<speaker>`, `cover`, `cast/<cast id>`, `lines/<picture id>` or `line/<line id>`. It is None for a
    thing that has no place there."""
    return {"kind": kind, "name": name, "text": text, "place": place, **more}


class _Script:
    """The different lines of a check, in the order they are said, and what the author calls each."""

    def __init__(self, report):
        self._report = report
        self._lines = {}
        said = [(chapter, line) for chapter, one in enumerate(report["chapters"], 1) for line in one["lines"]]
        for number, (chapter, line) in enumerate(said, 1):
            self._lines.setdefault(line["id"], (number, chapter, line))

    def __contains__(self, line):
        return line in self._lines

    def chapter(self, line):
        return self._lines[line][1]

    def speaker(self, line):
        return stories.speaker_name(self._report, self._lines[line][2]["speaker"])

    def name(self, line):
        return f"{self.speaker(line)}, line {self._lines[line][0]}"

    def words(self, line):
        return f"\"{_short(self._lines[line][2]['text'])}\""

    def spoken(self, line):
        return f"{self.speaker(line)}'s line {self.words(line)}"

    def users(self, picture):
        """The lines that use a picture."""
        return [line for line, (_, _, said) in self._lines.items() if said.get("picture") == picture]


def _picture_item(script, picture):
    """A missing picture, which is named by the first line that uses it and how many more do."""
    first, *others = script.users(picture["id"]) or [None]
    more = f" and {len(others)} more {'line' if len(others) == 1 else 'lines'}" if others else ""
    name = script.name(first) + more if first else "Line picture"
    whose = script.spoken(first) + more if first else f"\"{_short(picture['image'])}\""
    return item("picture", name, f"The picture for {whose} is missing.", f"lines/{picture['id']}")


def problems(story, report, needs, lines):
    """What stops the story being published, each as `item` makes it, in the order the page steps through them. A fault has its
    index in the page's list of faults as `fault`, and a recording the number of its line's chapter as `chapter`. `story` is the
    name of the story's folder, `report` its check, `needs` what `Stories.needs` gives and `lines` what `Stories.lines` gives."""
    wrong_id = stories.wrong_id(story, report)
    faults = [("id", wrong_id)] if wrong_id else []
    faults += [("fault", f"{stories.DOCUMENT} line {fault['line']}: {fault['text']}") for fault in report["faults"]]
    found = [item(kind, stories.DOCUMENT, text, "faults", fault=at) for at, (kind, text) in enumerate(faults)]
    for voice in needs["voices"]:
        if not voice["there"]:
            name = stories.speaker_name(report, voice["speaker"])
            found.append(item("voice", name, f"{name} has no voice. No line can be recorded until every speaker has one.",
                              f"voice/{voice['speaker']}"))
    if not needs["cover"]:
        found.append(item("cover", "Cover of the story", "The cover is missing.", "cover"))
    found += [item("portrait", member["name"] or member["id"], f"The portrait of {member['name']} ({member['id']}) is missing.",
                   f"cast/{member['id']}") for member in needs["portraits"] if not member["there"]]
    script = _Script(report)
    found += [_picture_item(script, picture) for picture in needs["pictures"] if not picture["there"]]
    found += [item("recording", script.name(line), f"No recording of {script.speaker(line)}: {script.words(line)}", f"line/{line}",
                   chapter=script.chapter(line)) for line, found_line in lines.items() if found_line.used is None]
    return found


def how_many(found):
    """Says how many things stop the story. The lines with no recording are recorded together, so they count as one."""
    kinds = [one["kind"] for one in found]
    things = len(kinds) - max(0, kinds.count("recording") - 1)
    return f"{things} {'thing stops' if things == 1 else 'things stop'} it being published."


def build(folder, work, report, lines):
    """Makes the files to send in `work`, which it empties first, from the built story in `folder`. `report` is the story's
    check and `lines` what `Stories.lines` gives. Raises `Refused` when a file it names is not there."""
    story = os.path.basename(folder)
    assets, card = stories.built(folder, stories.ASSETS), stories.built(folder, "card.json")
    text = _read(os.path.join(folder, stories.BUILD, "story.json"))
    if assets is None or not isinstance(card, dict) or text is None:
        raise Refused("The story has not been built.", [
            item("check", stories.DOCUMENT, "The story has not been built yet. Check it again.")])
    if card.get("id") != story or card.get("format") != FORMAT or _id_of(text) != story:
        raise Refused("The built story is not this story.", [
            item("check", stories.DOCUMENT, "The built story is not this story's. Check it again.")])

    shutil.rmtree(work, ignore_errors=True)
    os.makedirs(work)
    built = os.path.join(folder, stories.BUILD)
    script, missing = _Script(report), []
    media = [(f"{line}.mp3", recordings.mp3_path(folder, line)) for line in assets["recordings"]]
    media += [(f"{picture['id']}.jpg", os.path.join(built, recordings.MEDIA, f"{picture['id']}.jpg"))
              for picture in assets["pictures"]]
    cover = (f"{story}.cover", os.path.join(built, "cover.jpg"))
    cast = [(f"{story}.{member['id']}", os.path.join(built, "cast", f"{member['id']}.jpg")) for member in assets["portraits"]]
    places = [f"line/{line}" for line in assets["recordings"]] + [f"lines/{picture['id']}" for picture in assets["pictures"]]
    places += ["cover"] + [f"cast/{member['id']}" for member in assets["portraits"]]
    for place, (_, path) in zip(places, media + [cover] + cast, strict=True):
        if os.path.isfile(path) and os.path.getsize(path) > 0:
            continue
        kind, _, line = place.partition("/")
        if kind == "line" and line in script:
            missing.append(item("mp3", script.name(line), f"The MP3 of {script.spoken(line)} is not there.", place))
        else:
            missing.append(item("file", os.path.basename(path), f"The file {os.path.relpath(path, folder)} is not there.", place))
    for line, found in lines.items():
        if found.used is not None and os.path.isfile(recordings.mp3_path(folder, line)) \
                and os.stat(recordings.mp3_path(folder, line)).st_mtime_ns != found.used.saved:
            missing.append(item("mp3", script.name(line), f"The MP3 of {script.spoken(line)} is not made from the recording in use.",
                                f"line/{line}"))
    if missing:
        raise Refused("Files the story needs are not there.", missing)

    sealed = os.path.join(work, story + SEALED)
    with open(sealed, "w", encoding="ascii", newline="\n") as f:
        f.write(seal(text))
    archive = os.path.join(work, story + MEDIA)
    with zipfile.ZipFile(archive, "w", zipfile.ZIP_STORED) as zipped:
        for name, path in sorted(media):
            with open(path, "rb") as source, zipped.open(zipfile.ZipInfo(name, _ZIP_TIME), "w") as target:
                shutil.copyfileobj(source, target)
    files = [_file(story + SEALED, sealed), _file(story + MEDIA, archive)]
    pictured = {}
    for name, path in [cover] + cast:
        kept = os.path.join(work, name + ".jpg")
        shutil.copyfile(path, kept)
        files.append(_file(name + ".jpg", kept))
        pictured[name] = files[-1].sha256
    card = dict(card, sealedSha256=files[0].sha256, mediaSha256=files[1].sha256, cover=cover[0],
                castPictures=[name for name, _ in cast], pictureSha256=pictured)
    return Built(story, report["title"] or story, files, card, [chapter["title"] for chapter in report["chapters"]])


def _read(path):
    try:
        with open(path, "rb") as f:
            return f.read()
    except OSError:
        return None


def _id_of(text):
    try:
        data = json.loads(text)
    except ValueError:
        return None
    return data.get("id") if isinstance(data, dict) else None


def merge(index, card):
    """The list with `card` in the place of the card with its id, which gives it its number, or at the end with the highest
    number plus one. Every other card is the one it was."""
    own = [at for at, other in enumerate(index) if _is(other, card["id"])]
    number = index[own[0]].get("number") if own else None
    if not isinstance(number, int) or isinstance(number, bool):
        number = max((other["number"] for other in index if isinstance(other, dict) and isinstance(other.get("number"), int)
                      and not isinstance(other["number"], bool)), default=0) + 1
    added = dict(card, number=number)
    if not own:
        return [*index, added]
    return [added if at == own[0] else other for at, other in enumerate(index) if at not in own[1:]]


def _is(card, story):
    return isinstance(card, dict) and card.get("id") == story


def without(index, story):
    return [card for card in index if not _is(card, story)]


def _digest(token, index):
    """The token of files `token` sent into the list `index`: it changes when the list does, so a plan is good for one send."""
    return hashlib.sha256((token + index_text(index)).encode("utf-8")).hexdigest()


def index_text(index):
    return json.dumps(index, ensure_ascii=False, indent=2) + "\n"


class Publisher:
    """Reads and writes the release through `gh`, one story at a time. `work` is a folder that holds a story's files while
    they are sent."""

    def __init__(self, gh, work, look=True):
        self._gh = gh
        self.work = work
        self._look = look
        self._looked = set()
        self._lock = threading.Lock()
        self._numbers = None

    def number(self, story):
        """The number of the story on the list when this site last read or changed it, or None."""
        with self._lock:
            return self._known().get(story)

    def look(self, story):
        """Reads the list once for the story, off the calling thread, so that the page knows whether it is published when
        the record of this site is new, and returns that thread. Reads only; a list that cannot be read changes nothing."""
        with self._lock:
            if not self._look or story in self._looked:
                return None
            self._looked.add(story)
        reading = threading.Thread(target=self._read_quietly, args=(story,), daemon=True)
        reading.start()
        return reading

    def _read_quietly(self, story):
        try:
            self._remember(story, self.read(story)[1])
        except (Failed, OSError):
            pass

    def _known(self):
        if self._numbers is None:
            try:
                with open(os.path.join(self.work, "published.json"), encoding="utf-8") as f:
                    loaded = json.load(f)
            except (OSError, ValueError):
                loaded = {}
            self._numbers = loaded if isinstance(loaded, dict) else {}
        return self._numbers

    def _remember(self, story, index):
        card = next((card for card in index if _is(card, story)), None)
        with self._lock:
            known = self._known()
            if card is None:
                known.pop(story, None)
            else:
                known[story] = card.get("number")
            os.makedirs(self.work, exist_ok=True)
            path = os.path.join(self.work, "published.json")
            with open(path + ".part", "w", encoding="utf-8") as f:
                json.dump(known, f)
            os.replace(path + ".part", path)

    def find(self):
        """The release with its assets, or None when it does not exist."""
        done = self._gh.api(f"repos/{SLUG}/releases/tags/{RELEASE}")
        if done.returncode != 0:
            if b"HTTP 404" in done.stderr:
                return None
            raise Failed(f"The release {RELEASE} could not be read: {_said(done)}")
        try:
            release = json.loads(done.stdout)
        except ValueError:
            release = None
        if not isinstance(release, dict) or not isinstance(release.get("assets"), list) or "id" not in release:
            raise Failed(f"The release {RELEASE} could not be read: GitHub's answer was not a release.")
        return release

    def read(self, story):
        """The release, which is None when it does not exist, and the list of cards in it. The list is empty when the release
        is new or holds nothing but files of `story`; it is never made up for a release that holds the files of another."""
        release = self.find()
        if release is None:
            return None, []
        assets = release["assets"]
        asset = next((asset for name in (INDEX, NEXT) for asset in assets if asset.get("name") == name), None)
        if asset is None:
            if any(not str(other.get("name")).startswith(story + ".") for other in assets):
                raise Failed(f"{RELEASE} holds files but no {INDEX}. It is not started again, because that would drop"
                             " the stories in it. Put the list back on the release first.")
            return release, []
        done = self._gh.api("-H", "Accept: application/octet-stream", f"repos/{SLUG}/releases/assets/{asset['id']}")
        if done.returncode != 0:
            raise Failed(f"{INDEX} could not be downloaded: {_said(done)}")
        try:
            index = json.loads(done.stdout.decode("utf-8-sig"))
        except ValueError:
            index = None
        if not isinstance(index, list):
            raise Failed(f"{INDEX} in {RELEASE} is not a list of stories. It is left as it is.")
        return release, index

    def plan(self, built):
        """What `send` would upload, each file with its size, the index last, and the number the story has or would have.
        Reads GitHub and writes nothing there."""
        release, index = self.read(built.story)
        merged = merge(index, built.card)
        number = next(card for card in merged if _is(card, built.story))["number"]
        text = index_text(merged).encode("utf-8")
        had = any(_is(other, built.story) for other in index)
        self._remember(built.story, index)
        chapters = self._compare(release, built) if had else {"changed": [], "unread": False}
        return {"id": built.story, "title": built.title, "release": RELEASE, "token": _digest(built.token, index), "number": number,
                "published": had, "chapters": chapters, "files": [{"name": file.name, "size": file.size} for file in built.files]
                + [{"name": INDEX, "size": len(text)}]}

    def _compare(self, release, built):
        """The published chapters that are gone or elsewhere in `built`. `unread` is true when the published story is not readable."""
        asset = next((asset for asset in release["assets"] if asset.get("name") == built.story + SEALED), None)
        try:
            if asset is None:
                raise Failed("no sealed file")
            done = self._gh.api("-H", "Accept: application/octet-stream", f"repos/{SLUG}/releases/assets/{asset['id']}")
            if done.returncode != 0:
                raise Failed(_said(done))
            published = json.loads(unseal(done.stdout.decode("ascii")))
            titles = [chapter["title"] for chapter in published["chapters"]]
            if not all(isinstance(title, str) for title in titles):
                raise ValueError
        except (Failed, ValueError, KeyError, TypeError, zlib.error):
            return {"changed": [], "unread": True}
        return {"changed": moved_chapters(titles, built.chapters), "unread": False}

    def send(self, built):
        """Uploads the files of `built`, then the list with its card, and reads the list again to see that it holds the
        story and every other it held. Returns the story's number."""
        release, index = self.read(built.story)
        if release is None:
            release = self._create()
        for at, file in enumerate(built.files):
            self._upload(release, file.name, file.path, f"{at} of {len(built.files) + 1} files were sent. "
                         "Press Publish again to finish.")
        release, index = self.read(built.story)
        merged = merge(index, built.card)
        number = next(card for card in merged if _is(card, built.story))["number"]
        self._replace_index(release, built.story, index, merged, built.files)
        return number

    def withdraw(self, story):
        """Takes the card off the list and leaves the story's files in the release."""
        release, index = self.read(story)
        if not any(_is(card, story) for card in index):
            if release is not None and not any(asset.get("name") == INDEX for asset in release["assets"]):
                self._replace_index(release, story, index, index, [])
                return
            raise Refused("The story is not published.", [item("list", RELEASE, "The story is not in the list of the release.")])
        self._replace_index(release, story, index, without(index, story), [])

    def _replace_index(self, release, story, before, after, files):
        os.makedirs(self.work, exist_ok=True)
        path = os.path.join(self.work, INDEX)
        with open(path, "w", encoding="utf-8", newline="\n") as f:
            f.write(index_text(after))
        kept = os.path.join(self.work, "index.before.json")
        with open(kept, "w", encoding="utf-8", newline="\n") as f:
            f.write(index_text(before))
        self._swap_index(release, path, kept)
        release, now = self.read(story)
        others = [card for card in before if not _is(card, story)]
        lost = [card for card in others if card not in now]
        listed = [card for card in now if _is(card, story)]
        wanted = [card for card in after if _is(card, story)]
        if lost or listed != wanted:
            raise Failed(f"After the upload {INDEX} in {RELEASE} is not what was sent: "
                         + (f"{len(lost)} other stories are missing from it." if lost else f"{story} is not as it should be."))
        sizes = {asset.get("name"): asset.get("size") for asset in release["assets"]}
        short = [file.name for file in files if sizes.get(file.name) != file.size]
        if short:
            raise Failed(f"{RELEASE} does not hold {short[0]} as it was sent.")
        self._remember(story, now)

    def _swap_index(self, release, path, kept):
        """Puts the list at `path` in place of the one on the release so that a list that `read` takes is there at every step:
        the new list goes up as `index.next.json`, the old one is deleted, and the new one is renamed."""
        again = f"Press the button again to finish. {kept} is a copy of the list as it was."
        self._upload(release, NEXT, path, again)
        release = self.find()
        for asset in release["assets"]:
            if asset.get("name") == INDEX:
                done = self._gh.api("--method", "DELETE", f"repos/{SLUG}/releases/assets/{asset['id']}")
                if done.returncode != 0:
                    raise Failed(f"The old {INDEX} could not be deleted: {_said(done)} {again}")
        asset = next(asset for asset in release["assets"] if asset.get("name") == NEXT)
        done = self._gh.api("--method", "PATCH", f"repos/{SLUG}/releases/assets/{asset['id']}", "-f", f"name={INDEX}")
        if done.returncode != 0:
            raise Failed(f"{NEXT} could not be renamed {INDEX}: {_said(done)} {again}")

    def _create(self):
        done = self._gh.api("--method", "POST", f"repos/{SLUG}/releases", "-f", f"tag_name={RELEASE}",
                            "-f", f"name={_RELEASE_NAME}", "-f", f"body={_RELEASE_TEXT}", "-f", "make_latest=false")
        if done.returncode != 0:
            raise Failed(f"The release {RELEASE} could not be created: {_said(done)}")
        try:
            return json.loads(done.stdout)
        except ValueError:
            raise Failed(f"The release {RELEASE} was made, but GitHub's answer was not a release.") from None

    def _upload(self, release, name, path, rest):
        """Uploads one file, deleting a file of the same name first. `rest` says what to do after a failure."""
        for asset in release.get("assets", []):
            if asset.get("name") == name:
                done = self._gh.api("--method", "DELETE", f"repos/{SLUG}/releases/assets/{asset['id']}")
                if done.returncode != 0:
                    raise Failed(f"{name} could not be replaced: {_said(done)} {rest}")
        kind = mimetypes.guess_type(name)[0] or "application/octet-stream"
        done = self._gh.api("--method", "POST", "-H", f"Content-Type: {kind}", "--input", path,
                            f"https://uploads.github.com/repos/{SLUG}/releases/{release['id']}/assets?name={name}")
        if done.returncode != 0:
            raise Failed(f"{name} could not be uploaded: {_said(done)} {rest}")
