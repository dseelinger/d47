"""The MP3 of each line of a story, `build/media/<line id>.mp3`, made from the take in use: mono, 64 kbps.

They follow the story as it was last built, by `build/lines.json` and `build/assets.json`. An MP3 has the modified time of the
FLAC it was made from, which is how one made from another take is told. The MP3 of a line with no recording in its speaker's
voice, or no longer in the story, is deleted.
"""

import os
import re
import subprocess
import threading
import time

import stories
import takes

MEDIA = "media"
BITRATE = "64k"

# Seconds before MP3s that could not be made are tried again.
RETRY = 30

# Seconds ffmpeg may take over one line.
LONGEST = 300

_NAME = re.compile(r"([0-9a-f]{32})\.mp3(?:\.part)?")


class EncodeError(Exception):
    """ffmpeg did not make the file. The message is for the author."""


def mp3_path(folder, line):
    return os.path.join(folder, stories.BUILD, MEDIA, line + ".mp3")


def encode(ffmpeg, flac, path):
    """Writes the MP3 of the sound file `flac` to `path`."""
    command = [ffmpeg, "-hide_banner", "-nostdin", "-v", "error", "-y", "-i", flac, "-map", "0:a", "-map_metadata", "-1",
               "-ac", "1", "-c:a", "libmp3lame", "-b:a", BITRATE, "-f", "mp3", path]
    try:
        done = subprocess.run(command, capture_output=True, encoding="utf-8", errors="replace", timeout=LONGEST, check=False,
                              stdin=subprocess.DEVNULL, creationflags=subprocess.CREATE_NO_WINDOW)
    except (OSError, subprocess.TimeoutExpired) as e:
        raise EncodeError(f"ffmpeg could not be run: {e}") from None
    if done.returncode != 0:
        raise EncodeError(f"ffmpeg ended with code {done.returncode}: {(done.stderr.strip().splitlines() or [''])[-1]}")


class Running(Exception):
    """The MP3s of the story are being made already. The message is for the author."""


class _Entry:
    def __init__(self):
        self.running = False
        self.again = False
        self.left = 0
        self.failed = None
        self.retry_at = 0.0


class Mp3s:
    """Keeps the MP3s of the stories in `folder`, a `stories.Stories`. `ffmpeg()` gives the program, and `start(work)` runs
    work off the calling thread."""

    def __init__(self, folder, ffmpeg, encode=encode, start=None, clock=time.monotonic):
        self._stories = folder
        self._ffmpeg = ffmpeg
        self._encode = encode
        self._start = start or (lambda work: threading.Thread(target=work, daemon=True).start())
        self._clock = clock
        self._lock = threading.Lock()
        self._entries = {}

    def want(self, story):
        """Has the MP3s in the story folder `story` brought up to date."""
        with self._lock:
            entry = self._entries.setdefault(story, _Entry())
            entry.again = True
            begin = not entry.running and self._clock() >= entry.retry_at
            if begin:
                entry.running = True
        if begin:
            self._start(lambda: self._keep(story, entry))

    def state(self, story):
        """How many MP3s are still to be made, and why the last could not be."""
        with self._lock:
            entry = self._entries.get(story) or _Entry()
            return {"left": entry.left, "failed": entry.failed}

    def is_running(self, story):
        """Whether the MP3s of the story are being made."""
        with self._lock:
            return story in self._entries and self._entries[story].running

    def finish(self, story):
        """Brings the MP3s in the story folder `story` up to date before it returns, whether or not any are being made
        elsewhere. Raises `Running` when they are, and the error that stopped one being made."""
        with self._lock:
            entry = self._entries.setdefault(story, _Entry())
            if entry.running:
                raise Running("The MP3s of the story are being made. Try again when they are.")
            entry.running = True
            entry.again = False
        failed = None
        try:
            self._update(story, entry)
        except Exception as e:
            failed = str(e) or type(e).__name__
            raise
        finally:
            with self._lock:
                entry.left = 0
                entry.failed = failed
                entry.running = False
                again = entry.again
            if again:
                self.want(story)

    def _keep(self, story, entry):
        while True:
            with self._lock:
                if not entry.again:
                    entry.running = False
                    return
                entry.again = False
            failed = None
            try:
                self._update(story, entry)
            except Exception as e:
                failed = str(e) or type(e).__name__
            with self._lock:
                entry.left = 0
                entry.failed = failed
                if failed:
                    entry.retry_at = self._clock() + RETRY
                    entry.running = False
                    return

    def _update(self, story, entry):
        lines, assets = stories.built(story, stories.LINES), stories.built(story, stories.ASSETS)
        if lines is None or assets is None:
            return
        recorded = self._stories.lines(story, {line["id"]: line["speaker"] for line in lines}, assets)
        due = {line: found.used for line, found in recorded.items() if found.used is not None}
        media = os.path.join(story, stories.BUILD, MEDIA)
        os.makedirs(media, exist_ok=True)
        with os.scandir(media) as entries:
            there = [(found, _NAME.fullmatch(found.name)) for found in entries]
        for found, name in there:
            if name is None:
                continue
            if found.name.endswith(".mp3") and name[1] in due:
                if found.stat().st_mtime_ns == due[name[1]].saved:
                    del due[name[1]]
            else:
                os.remove(found.path)
        for left, (line, take) in zip(range(len(due), 0, -1), due.items()):
            with self._lock:
                entry.left = left
            path = mp3_path(story, line)
            self._encode(self._ffmpeg(), takes.flac_path(takes.line_folder(story, line), take.n), path + ".part")
            os.utime(path + ".part", ns=(take.saved, take.saved))
            os.replace(path + ".part", path)
