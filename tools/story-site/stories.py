"""The stories folder: where it is, which stories are in it, and which of a story's files are there.

    _voices/narrator/                    the Narrator's voice, shared by every story
    _voices/<core id>/                   each core's voice, shared by every story
    _site/                               the site's own: uploads and caches. Can be deleted
    <story id>/
      story.md                           the author's; the site writes it once, at New story
      art/cover.*                        the pictures in use, as uploaded or made here
      art/cast/<cast id>.*
      art/lines/<picture id>.*
      art/bases/<sha256>.*               base images to show the model (see bases.py)
      art/candidates/                    pictures made on this PC, to pick from (see candidates.py)
        cover/<n>.png, <n>.json
        cast/<cast id>/<n>.png, <n>.json
        lines/<picture id>/<n>.png, <n>.json
      art/replaced/                      each picture that another took the place of, and each base image removed
      voices/<cast id>/                  candidates/, voice.wav and voice.json, as in _voices (see voices.py)
      voices/cmdr/                       the Commander's voice in this story, the same way
      takes/<line id>/                   the line's recordings (see takes.py)
      build/                             can be deleted and made again
        card.json story.json lines.json assets.json places.json
        cover.jpg
        cast/<cast id>.jpg
        media/<line id>.mp3
        media/<picture id>.jpg
"""

import contextlib
import json
import msvcrt
import os
import re

import takes
import voices

DEFAULT = r"C:\dev\d47\stories"
DOCUMENT = "story.md"
LOCK = "serving.lock"
BUILD = "build"
LINES = "lines.json"
ASSETS = "assets.json"
PICTURES = (".png", ".jpg", ".jpeg", ".webp")

NARRATOR = "narrator"
CORE = "core"
COMMANDER = "cmdr"

# The byte of the lock file that is locked, past the text that says who holds it.
_LOCK_AT = 1024

_ID = re.compile(r"[a-z0-9]+(?:-[a-z0-9]+)*")


class Refused(Exception):
    """The site cannot start on this folder. The message is for the author."""


def is_id(text):
    return isinstance(text, str) and _ID.fullmatch(text) is not None


def stories_folder(environment):
    """The real path of the stories folder. Raises `Refused` when it is inside a checkout of d47."""
    folder = os.path.realpath(environment.get("D47_STORIES") or DEFAULT)
    above = folder
    while True:
        if os.path.exists(os.path.join(above, "d47.slnx")):
            raise Refused(f"{folder} is inside the d47 repository at {above}. Stories are kept outside it.")
        parent = os.path.dirname(above)
        if parent == above:
            return folder
        above = parent


@contextlib.contextmanager
def serving(root):
    """Holds the stories folder for the `with` block. Raises `Refused` while another server holds it."""
    fd = os.open(os.path.join(root, LOCK), os.O_RDWR | os.O_CREAT | os.O_BINARY)
    try:
        try:
            _lock(fd, msvcrt.LK_NBLCK)
        except OSError:
            os.lseek(fd, 0, os.SEEK_SET)
            who = os.read(fd, 100).decode("ascii", "replace").strip() or "another process"
            raise Refused(f"{root} is already being served by {who}.") from None
        try:
            os.ftruncate(fd, 0)
            os.lseek(fd, 0, os.SEEK_SET)
            os.write(fd, f"process {os.getpid()}".encode("ascii"))
            yield
        finally:
            _lock(fd, msvcrt.LK_UNLCK)
    finally:
        os.close(fd)


def _lock(fd, mode):
    os.lseek(fd, _LOCK_AT, os.SEEK_SET)
    msvcrt.locking(fd, mode, 1)


class Stories:
    """The stories in the folder `root`."""

    def __init__(self, root):
        self.root = os.path.realpath(root)

    def ids(self):
        with os.scandir(self.root) as entries:
            return sorted(entry.name for entry in entries if self.folder(entry.name) is not None)

    def folder(self, story):
        """The folder of the story `story`, or None when that is not the id of a story in `root`."""
        if not is_id(story):
            return None
        folder = os.path.join(self.root, story)
        if os.path.realpath(folder) != folder or not os.path.isfile(os.path.join(folder, DOCUMENT)):
            return None
        return folder

    def new_folder(self, story):
        """The folder a new story `story` goes in, which may exist, or None when `story` is not an id."""
        return os.path.join(self.root, story) if is_id(story) else None

    def needs(self, story, report, lines):
        """Every file the story needs and whether it is there. `report` is its check, and `lines` what `lines` gives."""
        assets = report["assets"]
        folder = os.path.join(self.root, story)
        cast = _pictures(os.path.join(folder, "art", "cast"))
        pictured = _pictures(os.path.join(folder, "art", "lines"))
        cover = _pictures(os.path.join(folder, "art")).get("cover")
        return {
            "cover": cover is not None,
            "coverStamp": cover,
            "portraits": [dict(member, there=member["id"].lower() in cast, stamp=cast.get(member["id"].lower()))
                          for member in assets["portraits"]],
            "pictures": [dict(picture, there=picture["id"].lower() in pictured, stamp=pictured.get(picture["id"].lower()))
                         for picture in assets["pictures"]],
            "voices": [dict(voice, there=self.voice(folder, voice) is not None) for voice in assets["voices"]],
            "recordings": len(lines),
            "recorded": sum(line.used is not None for line in lines.values()),
        }

    def voice_home(self, folder, voice):
        """The folder that the voice of a speaker is kept in, or None while the story does not name its core. `voice` is one
        of the `voices` that `assets.json` holds."""
        speaker = voice["speaker"]
        shared = {NARRATOR: NARRATOR, CORE: voice.get("core")}.get(speaker)
        if speaker in (NARRATOR, CORE):
            return os.path.join(self.root, "_voices", shared) if is_id(shared) else None
        return os.path.join(folder, "voices", speaker) if is_id(speaker) else None

    def voice(self, folder, voice):
        """The hash of the speaker's voice, or None when it has none."""
        home = self.voice_home(folder, voice)
        record = home and voices.voice(home)
        return record["narrator_hash"] if record else None

    def lines(self, folder, speakers, assets):
        """Each line's `takes.Line` in its speaker's current voice. `speakers` gives each line's speaker by its id."""
        hashes = {voice["speaker"]: self.voice(folder, voice) for voice in assets["voices"]}
        return {line: takes.line(takes.line_folder(folder, line), hashes.get(speaker)) for line, speaker in speakers.items()}


def missing(needs):
    """How many files the story still needs."""
    named = [needs["cover"]] + [item["there"] for kind in ("portraits", "pictures", "voices") for item in needs[kind]]
    return named.count(False) + needs["recordings"] - needs["recorded"]


def speakers(report):
    """The speaker of each different line of a check, by the line's id, in the order the lines are said."""
    return {line["id"]: line["speaker"] for chapter in report["chapters"] for line in chapter["lines"]}


def _pictures(folder):
    """The names, without extension, of the pictures directly in `folder`, each with when it was saved."""
    found = {}
    try:
        with os.scandir(folder) as entries:
            for entry in entries:
                stem, extension = os.path.splitext(entry.name.lower())
                if extension in PICTURES and entry.is_file():
                    found[stem] = entry.stat().st_mtime_ns
    except (FileNotFoundError, NotADirectoryError):
        pass
    return found


def speaker_name(report, speaker):
    """What the site calls a speaker."""
    if speaker == NARRATOR:
        return "Narrator"
    if speaker == CORE:
        core = next((voice.get("core") for voice in report["assets"]["voices"] if voice["speaker"] == CORE), None)
        return f"Core ({core})" if core else "Core"
    if speaker == COMMANDER:
        return "Commander"
    return next((member["name"] for member in report["cast"] if member["id"] == speaker), None) or speaker


def wrong_id(story, report):
    """What to put right when the `id:` in story.md is not `story`, the name of its folder, or None. An id that is no id at all
    is one of the check's own faults."""
    said = report.get("id")
    if not is_id(said) or said == story:
        return None
    return f"The id in story.md is \"{said}\", but the story's folder is called \"{story}\". Make them the same."


def is_built(folder):
    """Whether the files the recordings follow are in the story's `build` folder. A check with no faults writes them."""
    return all(os.path.isfile(os.path.join(folder, BUILD, name)) for name in (LINES, ASSETS))


def built(folder, name):
    """What the JSON file `name` in the story's `build` folder holds, or None."""
    try:
        with open(os.path.join(folder, BUILD, name), encoding="utf-8") as f:
            return json.load(f)
    except (OSError, ValueError):
        return None


def genres(template):
    """The genres the template has prompts for, in its order."""
    with open(template, encoding="utf-8") as f:
        section = f.read().split("\n## Genre\n", 1)[1].split("\n## ", 1)[0]
    return re.findall(r"^### (.+)$", section, re.MULTILINE)


def document_stamp(folder):
    """Changes whenever `story.md` is saved; None when it cannot be read."""
    try:
        stat = os.stat(os.path.join(folder, DOCUMENT))
    except OSError:
        return None
    return stat.st_mtime_ns, stat.st_size
