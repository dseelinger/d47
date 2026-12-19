"""A stories folder to test on, and a stand-in for `D47.StoryBuild`."""

import hashlib
import json
import os
import tempfile
import unittest

import checks
import stories
import takes
import voices

PICTURE = "a" * 32
LINE = "b" * 32
OTHER_LINE = "c" * 32


def report(**changes):
    """What `check --json` prints for a story with a core, one character, one picture and two lines."""
    said = {
        "faults": [],
        "warnings": [],
        "id": "sample",
        "title": "Sample Title",
        "cast": [{"id": "pat", "name": "Pat Sample"}],
        "assets": {
            "cover": True,
            "portraits": [{"id": "pat", "name": "Pat Sample"}],
            "pictures": [{"id": PICTURE, "image": "a sample door", "lines": [LINE]}],
            "voices": [{"speaker": "narrator"}, {"speaker": "core", "core": "kex"}, {"speaker": "pat"}],
            "recordings": [LINE, OTHER_LINE],
        },
        "chapters": [{"beat": "B1", "title": "C1", "lines": [
            {"id": LINE, "speaker": "pat", "text": "first", "picture": PICTURE, "image": "a sample door"},
            {"id": OTHER_LINE, "speaker": "core", "text": "second"},
            {"id": LINE, "speaker": "pat", "text": "first", "picture": PICTURE, "image": "a sample door"},
        ]}],
    }
    said.update(changes)
    return said


class FakeTool:
    """Says `report` about every story, writing the files its recordings follow when it has no faults, and writes new ones."""

    def __init__(self):
        self.report = report()
        self.started = []
        self.starts = []

    def new(self, folder, title, story, genre, start=checks.TEMPLATE):
        if genre == "Western":
            raise checks.ToolError("\"Western\" is not a genre.")
        self.started.append((title, story, genre))
        self.starts.append(start)
        os.mkdir(folder)
        write(folder, stories.DOCUMENT, title)

    def read(self, folder):
        build(folder, self.report)
        return self.report


def build(folder, said):
    """Writes what `D47.StoryBuild` writes for a story with no faults. Each line's words are its text, spelled aloud."""
    if not said["faults"]:
        lines = {line["id"]: line for chapter in said["chapters"] for line in chapter["lines"]}
        write(folder, "build/lines.json", json.dumps([
            {"id": line["id"], "speaker": line["speaker"], "words": "Say " + line["text"]} for line in lines.values()]))
        write(folder, "build/assets.json", json.dumps(said["assets"]))
        story = said["id"]
        write(folder, "build/card.json", json.dumps({
            "format": 2, "id": story, "title": said["title"], "tagline": "A tagline.", "genre": "Whydunit",
            "blurb": "A blurb.", "core": "kex", "cast": [{"id": "pat", "name": "Pat Sample", "role": "A pilot"}]}))
        write(folder, "build/story.json", json.dumps({"format": 2, "id": story, "title": said["title"], "chapters": []}))


def set_voice(home, name):
    """Gives a speaker the voice `name` and returns its hash."""
    path = write(home, voices.WAV, name)
    with open(path, "rb") as f:
        sha = hashlib.sha256(f.read()).hexdigest()
    write(home, voices.RECORD, json.dumps({"wav_sha256": sha, "ref_text": "", "description": name, "narrator_hash": "hash of " + name}))
    return "hash of " + name


def add_take(folder, line, voice, n=1, seed=1234, limit=False):
    """Writes a whole take of the line in the story's folder."""
    write(folder, f"takes/{line}/{n}.flac", f"{voice} {seed}")
    write(folder, f"takes/{line}/{n}.json", json.dumps({
        "format": takes.FORMAT, "voice": voice, "seed": seed, "limit": limit, "seconds": 1.0,
        "bytes": len(f"{voice} {seed}")}))


def write(folder, name, text="x"):
    path = os.path.join(folder, *name.split("/"))
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8") as f:
        f.write(text)
    return path


class FolderCase(unittest.TestCase):
    """Each test has its own stories folder, `root`, with one story, `sample`, in it."""

    def setUp(self):
        holder = tempfile.TemporaryDirectory()
        self.addCleanup(holder.cleanup)
        self.above = os.path.realpath(holder.name)
        self.root = os.path.join(self.above, "stories")
        self.sample = os.path.join(self.root, "sample")
        write(self.sample, stories.DOCUMENT, "# Sample")
        self.stories = stories.Stories(self.root)
