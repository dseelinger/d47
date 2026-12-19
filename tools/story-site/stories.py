"""The stories folder: where it is, which stories are in it, and which of a story's files are there.

    _voices/narrator/                    the Narrator's voice, shared by every story
    _voices/<core id>/                   each core's voice, shared by every story
    _site/                               the site's own: uploads and caches. Can be deleted
    <story id>/
      story.md                           the author's; the site writes it once, at New story
      art/cover.*                        pictures as uploaded
      art/cast/<cast id>.*
      art/lines/<picture id>.*
      voices/<cast id>/                  candidates/, voice.wav and voice.json, as in _voices (see voices.py)
      takes/<line id>/<n>.flac, .json    recordings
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

import voices

DEFAULT = r"C:\dev\d47\stories"
DOCUMENT = "story.md"
LOCK = "serving.lock"
PICTURES = (".png", ".jpg", ".jpeg", ".webp")

NARRATOR = "narrator"
CORE = "core"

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

    def needs(self, story, assets):
        """Every file the story needs and whether it is there. `assets` is what `assets.json` holds."""
        folder = os.path.join(self.root, story)
        cast = _pictures(os.path.join(folder, "art", "cast"))
        lines = _pictures(os.path.join(folder, "art", "lines"))
        cover = _pictures(os.path.join(folder, "art")).get("cover")
        recordings = assets["recordings"]
        return {
            "cover": cover is not None,
            "coverStamp": cover,
            "portraits": [dict(member, there=member["id"].lower() in cast, stamp=cast.get(member["id"].lower()))
                          for member in assets["portraits"]],
            "pictures": [dict(picture, there=picture["id"].lower() in lines, stamp=lines.get(picture["id"].lower()))
                         for picture in assets["pictures"]],
            "voices": [dict(voice, there=self._voice(folder, voice)) for voice in assets["voices"]],
            "recordings": len(recordings),
            "recorded": sum(_recorded(os.path.join(folder, "takes", line)) for line in recordings),
        }

    def voice_home(self, folder, voice):
        """The folder that the voice of a speaker is kept in, or None while the story does not name its core. `voice` is one
        of the `voices` that `assets.json` holds."""
        speaker = voice["speaker"]
        shared = {NARRATOR: NARRATOR, CORE: voice.get("core")}.get(speaker)
        if speaker in (NARRATOR, CORE):
            return os.path.join(self.root, "_voices", shared) if is_id(shared) else None
        return os.path.join(folder, "voices", speaker) if is_id(speaker) else None

    def _voice(self, folder, voice):
        home = self.voice_home(folder, voice)
        return home is not None and all(os.path.isfile(os.path.join(home, name)) for name in (voices.WAV, voices.RECORD))

    def recorded(self, folder, report, speaker):
        """How many different lines of the speaker's are recorded."""
        lines = {line["id"] for chapter in report["chapters"] for line in chapter["lines"] if line["speaker"] == speaker}
        return sum(_recorded(os.path.join(folder, "takes", line)) for line in lines)


def missing(needs):
    """How many files the story still needs."""
    named = [needs["cover"]] + [item["there"] for kind in ("portraits", "pictures", "voices") for item in needs[kind]]
    return named.count(False) + needs["recordings"] - needs["recorded"]


def _names(folder):
    try:
        with os.scandir(folder) as entries:
            return {entry.name.lower() for entry in entries if entry.is_file()}
    except (FileNotFoundError, NotADirectoryError):
        return set()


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


def _recorded(folder):
    """Whether the folder has a whole take: the sound and its record."""
    names = _names(folder)
    return any(extension == ".flac" and stem.isdecimal() and stem + ".json" in names
               for stem, extension in map(os.path.splitext, names))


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
