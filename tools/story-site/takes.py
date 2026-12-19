"""The recordings of one line, in the folder `takes/<line id>/` of its story. Imports nothing outside the standard library.

    <n>.flac, <n>.json    a take: one whole reading of the line. The JSON names the voice it is in and is written last, so
                          a take without it was never finished. Numbers are not used again and no take is deleted
    used.json             the takes the maintainer picked, one for each voice
    parts/<voice>/        the sentences of a take that is not finished, kept so that a stopped run carries on

A take belongs to a line id, which names the speaker and the words, and to a voice, by its `narrator_hash`.
"""

import array
import functools
import io
import json
import os
import re
import shutil
import sys
import time
import typing
import wave

FOLDER = "takes"
USED = "used.json"
PARTS = "parts"
FORMAT = "d47-line-take"
VERSION = 1
FIRST_SEED = 1234
SENTENCE_GAP_S = 0.3  # as booknar.encode has it
WORDLESS_S = 0.4  # as booknar.narration has it

_FILE = re.compile(r"(\d+)\.(?:flac|json)")
_LINE = re.compile(r"[0-9a-f]{32}")


class Take(typing.NamedTuple):
    n: int
    voice: str
    seed: int
    limit: bool  # a sentence of it reached the length limit, so its end may be missing
    seconds: float
    saved: int  # when its FLAC was saved, in ns


class Line(typing.NamedTuple):
    """A line's takes in one voice, oldest first. `used` is the one that is its recording, or None."""
    takes: list
    used: Take | None


NONE = Line([], None)


def is_line(text):
    return isinstance(text, str) and _LINE.fullmatch(text) is not None


def line_folder(story, line):
    return os.path.join(story, FOLDER, line)


def flac_path(folder, n):
    return os.path.join(folder, f"{n}.flac")


def read(folder):
    """Every whole take in the line's folder, oldest first."""
    files = _files(folder)
    found = []
    for name in files:
        match = _FILE.fullmatch(name)
        if match is None or not name.endswith(".json") or f"{match[1]}.flac" not in files:
            continue
        record = _json(os.path.join(folder, name), *files[name])
        saved, size = files[f"{match[1]}.flac"]
        if record is not None and record.get("format") == FORMAT and record.get("bytes") == size:
            found.append(Take(int(match[1]), record["voice"], record["seed"], record["limit"], record["seconds"], saved))
    return sorted(found)


def line(folder, voice):
    """The line's `Line` in `voice`, a `narrator_hash` or None."""
    if voice is None:
        return NONE
    found = [take for take in read(folder) if take.voice == voice]
    return Line(found, _used(found, _picks(folder).get(voice))) if found else NONE


def _used(found, pick):
    """The newest take that did not reach the limit, unless another was picked since that one was made."""
    newest = next((take for take in reversed(found) if not take.limit), None)
    picked = pick and next((take for take in found if take.n == pick["take"]), None)
    return picked if picked and (newest is None or newest.n <= pick["newest"]) else newest


def use(folder, voice, n):
    """Makes take `n` the line's recording in `voice`, until a newer one is made. False when there is no such take."""
    found = line(folder, voice).takes
    if not any(take.n == n for take in found):
        return False
    picks = dict(_picks(folder), **{voice: {"take": n, "newest": found[-1].n}})
    path = os.path.join(folder, USED)
    with open(path + ".part", "w", encoding="utf-8") as f:
        json.dump(picks, f, indent=2)
    os.replace(path + ".part", path)
    return True


def last_number(folder):
    """The highest number a file of the line's has, whole take or not, else 0."""
    return max((int(match[1]) for match in map(_FILE.fullmatch, _files(folder)) if match), default=0)


def next_seed(folder):
    """A seed above that of every take of the line."""
    return max((take.seed for take in read(folder)), default=FIRST_SEED - 1) + 1


def wanted(folder, voice, again, after):
    """Whether a run that started when `last_number` was `after` has still to record the line: it has no recording, or
    was asked for `again`. A take that reached the limit is not tried twice in one run."""
    found = line(folder, voice)
    return (again or found.used is None) and not any(take.n > after for take in found.takes)


def add(booknar, folder, pcm, sample_rate, **more):
    """Writes the line's next take from `pcm`, an `array("h")`, and returns its number."""
    flac = io.BytesIO()
    booknar.clips.FlacWriter().write(flac, array.array("f", (sample / 32767 for sample in pcm)), sample_rate)
    n = last_number(folder) + 1
    booknar.atomic.write_bytes(flac_path(folder, n), flac.getvalue())
    booknar.atomic.write_json(os.path.join(folder, f"{n}.json"), {
        "format": FORMAT, "version": VERSION, **more, "bytes": len(flac.getvalue()),
        "seconds": round(len(pcm) / sample_rate, 2), "made_at": time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime())})
    return n


class Parts:
    """The sentences `texts` of the line's next take in `voice`, and those of them already made."""

    def __init__(self, folder, voice, texts):
        self.folder = folder
        self.voice = voice
        self.texts = texts
        self._home = os.path.join(folder, PARTS, voice[:16])
        self._seed = next_seed(folder)

    def add(self, booknar, i, clip, sample_rate, seed, limit):
        """Writes sentence `i`."""
        wav = io.BytesIO()
        booknar.clips.WavWriter().write(wav, clip, sample_rate)
        booknar.atomic.write_bytes(os.path.join(self._home, f"{i}.wav"), wav.getvalue())
        booknar.atomic.write_json(os.path.join(self._home, f"{i}.json"), {
            "voice": self.voice, "text": self.texts[i], "seed": seed, "limit": limit, "bytes": len(wav.getvalue())})

    def record(self, i):
        """The record of sentence `i`, or None when it has still to be made. One left behind by a finished take has too low
        a seed."""
        files = _files(self._home)
        if f"{i}.json" not in files or f"{i}.wav" not in files:
            return None
        record = _json(os.path.join(self._home, f"{i}.json"), *files[f"{i}.json"])
        whole = (record is not None and record.get("voice") == self.voice and record.get("text") == self.texts[i]
                 and record.get("bytes") == files[f"{i}.wav"][1] and record.get("seed", 0) >= self._seed)
        return record if whole else None

    def missing(self):
        """The sentences to make, by index. One with no letter or digit is left out: the model never ends a clip for it."""
        return [i for i, text in enumerate(self.texts) if speakable(text) and self.record(i) is None]

    def finish(self, booknar, *, silent_rate, **more):
        """Joins the sentences, with `SENTENCE_GAP_S` between them, into the line's next take. `silent_rate` is the sample
        rate of a line with nothing to say. Returns whether a sentence reached the limit."""
        records = [self.record(i) if speakable(text) else None for i, text in enumerate(self.texts)]
        clips = [record and read_wav(os.path.join(self._home, f"{i}.wav")) for i, record in enumerate(records)]
        rates = {clip[1] for clip in clips if clip} or {silent_rate}
        if len(rates) != 1:
            raise RuntimeError(f"The sentences of one line have sample rates {sorted(rates)}.")
        rate = rates.pop()
        pcm = array.array("h")
        for i, clip in enumerate(clips):
            if i:
                pcm.extend(_silence(SENTENCE_GAP_S, rate))
            pcm.extend(clip[0] if clip else _silence(WORDLESS_S, rate))
        made = [record for record in records if record]
        limit = any(record["limit"] for record in made)
        add(booknar, self.folder, pcm, rate, voice=self.voice, words=" ".join(self.texts), sentences=len(self.texts),
            seed=max((record["seed"] for record in made), default=self._seed), limit=limit, **more)
        shutil.rmtree(os.path.join(self.folder, PARTS), ignore_errors=True)
        return limit


def speakable(text):
    return any(character.isalnum() for character in text)


def read_wav(path):
    """The samples of a mono 16-bit WAV, as an `array("h")`, and its sample rate."""
    with wave.open(path, "rb") as opened:
        pcm = array.array("h", opened.readframes(opened.getnframes()))
        if sys.byteorder == "big":
            pcm.byteswap()
        return pcm, opened.getframerate()


def _silence(seconds, sample_rate):
    return array.array("h", bytes(2 * round(seconds * sample_rate)))


def _files(folder):
    """Each file directly in `folder`, with when it was saved and its size."""
    try:
        with os.scandir(folder) as entries:
            stats = {entry.name: entry.stat() for entry in entries if entry.is_file()}
    except (FileNotFoundError, NotADirectoryError):
        return {}
    return {name: (stat.st_mtime_ns, stat.st_size) for name, stat in stats.items()}


def _picks(folder):
    path = os.path.join(folder, USED)
    try:
        stat = os.stat(path)
    except OSError:
        return {}
    return _json(path, stat.st_mtime_ns, stat.st_size) or {}


@functools.lru_cache(maxsize=65536)
def _json(path, saved, size):
    """The JSON object in the file, read once for each time it was saved, or None."""
    try:
        with open(path, encoding="utf-8") as f:
            found = json.load(f)
    except (OSError, ValueError):
        return None
    return found if isinstance(found, dict) else None
