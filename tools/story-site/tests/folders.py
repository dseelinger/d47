"""A stories folder to test on, and a stand-in for `D47.StoryBuild`."""

import os
import tempfile
import unittest

import checks
import stories

PICTURE = "a" * 32
LINE = "b" * 32
OTHER_LINE = "c" * 32


def report(**changes):
    """What `check --json` prints for a story with a core, one character, one picture and two lines."""
    said = {
        "faults": [],
        "warnings": [],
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
    """Says `report` about every story, and writes the new ones."""

    def __init__(self):
        self.report = report()
        self.started = []

    def new(self, folder, title, story, genre):
        if genre == "Western":
            raise checks.ToolError("\"Western\" is not a genre.")
        self.started.append((title, story, genre))
        os.mkdir(folder)
        write(folder, stories.DOCUMENT, title)

    def read(self, folder):
        return self.report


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
