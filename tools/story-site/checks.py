"""Runs `D47.StoryBuild`, which reads `story.md`, and keeps what it last said about each story."""

import json
import os
import subprocess
import threading
import time

import stories

# Seconds before a check that could not be made is made again.
RETRY = 5

# Seconds one run of the program may take. A story with many new places is looked up one place at a time.
LONGEST = 900

# What a new story starts from.
TEMPLATE = "template"
MINIMAL = "minimal"


class ToolError(Exception):
    """`D47.StoryBuild` refused or could not run. The message is what it printed."""


class StoryBuild:
    """The built program at `program`, a list that starts its command line."""

    def __init__(self, program):
        self.program = program

    @classmethod
    def built(cls, repository, output):
        """Builds the program into `output`, which nothing else builds into, and returns it."""
        project = os.path.join(repository, "tools", "D47.StoryBuild")
        done = subprocess.run(["dotnet", "build", project, "-c", "Release", "-o", output, "--nologo", "-v", "quiet"],
                              cwd=repository, check=False)
        if done.returncode != 0:
            raise ToolError("D47.StoryBuild did not build.")
        return cls([os.path.join(output, "d47-story-build.exe")])

    def new(self, folder, title, story, genre, start=TEMPLATE):
        done = self._run("new", folder, "--title", title, "--id", story, "--genre", genre, *(["--minimal"] if start == MINIMAL else []))
        if done.returncode != 0:
            raise ToolError(_said(done))

    def read(self, folder):
        """What `check --json` prints for the story. When the story has no faults, its `build` folder is written too."""
        done = self._run("build", folder, "--json")
        try:
            return json.loads(done.stdout)
        except ValueError:
            raise ToolError(_said(done)) from None

    def _run(self, *arguments):
        try:
            return subprocess.run([*self.program, *arguments], capture_output=True, encoding="utf-8", errors="replace",
                                  timeout=LONGEST, check=False, stdin=subprocess.DEVNULL,
                                  creationflags=subprocess.CREATE_NO_WINDOW)
        except (OSError, ValueError, subprocess.TimeoutExpired) as e:
            raise ToolError(str(e)) from None


def _said(done):
    return done.stderr.strip() or f"D47.StoryBuild ended with code {done.returncode} and said nothing."


class _Entry:
    def __init__(self):
        self.stamp = None
        self.report = None
        self.error = None
        self.running = False
        self.wanted = True
        self.retry_at = 0.0


class Checks:
    """The last check of each story. `read(folder)` makes one, and `start(work)` runs it off the calling thread."""

    def __init__(self, read, start=None, clock=time.monotonic):
        self._read = read
        self._start = start or (lambda work: threading.Thread(target=work, daemon=True).start())
        self._clock = clock
        self._lock = threading.Lock()
        self._entries = {}

        # Two at a time, so that a long check of one story does not hold up another's.
        self._turns = threading.Semaphore(2)

    def state(self, folder):
        """The last check's report and error, and whether a newer one is being made. Starts one when `story.md` was saved
        since the last, or when the last could not be made."""
        stamp = stories.document_stamp(folder)
        with self._lock:
            entry = self._entries.setdefault(folder, _Entry())
            due = entry.wanted or entry.stamp != stamp or (entry.error is not None and self._clock() >= entry.retry_at)
            begin = due and not entry.running
            if begin:
                entry.running = True
        if begin:
            self._start(lambda: self._check(folder, entry))
        with self._lock:
            return {"report": entry.report, "error": entry.error, "checking": entry.running}

    def again(self, folder):
        """Has the next `state` check the story whether or not it was saved."""
        with self._lock:
            self._entries.setdefault(folder, _Entry()).wanted = True

    def _check(self, folder, entry):
        report, error = None, None
        with self._turns:
            with self._lock:
                entry.wanted = False
            stamp = stories.document_stamp(folder)
            try:
                report = self._read(folder)
            except Exception as e:
                error = str(e) or type(e).__name__
        with self._lock:
            entry.stamp = stamp
            entry.report = report or entry.report
            entry.error = error
            entry.retry_at = self._clock() + RETRY
            entry.running = False
