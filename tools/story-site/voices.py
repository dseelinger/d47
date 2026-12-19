"""A speaker's voice and the samples it is picked from, in the speaker's home folder (see `stories.py`).

    candidates/<seed>.wav, .json    each sample: what it was made from, and the SHA-256 of its WAV
    voice.wav, voice.json           the sample in use. `voice.json` is what `booknar.narrator.record` gives

`voice` reads the voice a line is recorded in: `narrator_hash` names it, and `ref_text` is the words spoken in
`voice.wav`, or "" when they are not known. No sample is deleted, so an earlier voice can be picked again.
"""

import functools
import hashlib
import io
import json
import os
import re
import sys
import time
import wave

SAMPLES = "candidates"
WAV = "voice.wav"
RECORD = "voice.json"
FORMAT = "d47-voice-sample"
VERSION = 1

_FILE = re.compile(r"(\d+)\.(?:wav|json)")


class Refused(Exception):
    """The request cannot be done. The message is for the author."""


def wav_path(home, seed):
    return os.path.join(home, SAMPLES, f"{seed}.wav")


def used_seeds(home):
    """Every seed with a file in the samples folder, whole or not."""
    try:
        names = os.listdir(os.path.join(home, SAMPLES))
    except (FileNotFoundError, NotADirectoryError):
        return set()
    return {int(match[1]) for match in map(_FILE.fullmatch, names) if match}


def sample(home, seed):
    """The sample's record, or None when there is none or its WAV is not the one recorded."""
    return _matched(os.path.join(home, SAMPLES, f"{seed}.json"), wav_path(home, seed))


def samples(home):
    """Every sample's record, the newest first."""
    return [record for record in (sample(home, seed) for seed in sorted(used_seeds(home), reverse=True)) if record]


def voice(home):
    """The voice's record, or None when none is picked or its WAV is not the one recorded."""
    return _matched(os.path.join(home, RECORD), os.path.join(home, WAV))


def is_voice(record, picked):
    """Whether the sample `record` is the voice `picked`, which may be None."""
    return picked is not None and all(record[name] == picked[name] for name in ("wav_sha256", "ref_text"))


def add(atomic, home, seed, wav, *, description, ref_text="", model="", **more):
    """Writes the sample `seed` from the bytes of its WAV and returns its record."""
    with wave.open(io.BytesIO(wav)) as opened:
        seconds = opened.getnframes() / opened.getframerate()
    record = {"format": FORMAT, "version": VERSION, "seed": seed, "description": description, "ref_text": ref_text,
              "model": model, **more, "wav_sha256": hashlib.sha256(wav).hexdigest(), "seconds": round(seconds, 2),
              "made_at": time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime())}
    atomic.write_bytes(wav_path(home, seed), wav)
    atomic.write_json(os.path.join(home, SAMPLES, f"{seed}.json"), record)
    return record


def copied(record):
    """Whether the sample was cut from a sound, so that its words are not known until the author writes them down."""
    return not record["model"]


def use(atomic, narrator, home, seed, into=None):
    """Makes the sample `seed` the voice, in the folder `into` when it is given, else in `home`."""
    into = into or home
    picked = sample(home, seed)
    if picked is None:
        raise Refused("There is no such sample.")
    with open(wav_path(home, seed), "rb") as f:
        atomic.write_bytes(os.path.join(into, WAV), f.read())
    atomic.write_json(os.path.join(into, RECORD), narrator.record(
        WAV, picked["wav_sha256"], ref_text=picked["ref_text"], description=picked["description"], seed=seed,
        model=picked["model"]))


def wav_bytes(pcm, sample_rate):
    """A mono WAV of `pcm`, an `array("h")`."""
    if sys.byteorder == "big":
        pcm = pcm[:]
        pcm.byteswap()
    out = io.BytesIO()
    with wave.open(out, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(sample_rate)
        w.writeframes(pcm.tobytes())
    return out.getvalue()


def _matched(path, wav):
    """The record in the JSON file `path` when the file `wav` has the SHA-256 it names, or None."""
    try:
        with open(path, encoding="utf-8") as f:
            record = json.load(f)
        if isinstance(record, dict) and record.get("wav_sha256") == file_sha256(wav):
            return record
    except (OSError, ValueError):
        pass
    return None


def file_sha256(path):
    """The file's SHA-256, worked out once for each time it was saved."""
    stat = os.stat(path)
    return _sha256(path, stat.st_mtime_ns, stat.st_size)


@functools.lru_cache(maxsize=4096)
def _sha256(path, saved, size):
    with open(path, "rb") as f:
        return hashlib.file_digest(f, "sha256").hexdigest()
