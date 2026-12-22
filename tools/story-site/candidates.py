"""The pictures made for a story on this PC, in `art/candidates/` (see `stories.py`). The author picks from them.

    <n>.png     the picture
    <n>.json    its prompt, the portraits and base images used, seed, steps and model, and the SHA-256 of the PNG

`n` is also the seed. No candidate is deleted, so one that was not used can be picked later.
"""

import hashlib
import json
import os
import re
import time

import pictures
import voices

FOLDER = "candidates"
FORMAT = "d47-story-picture"
VERSION = 1

_FILE = re.compile(r"(\d+)\.(?:png|json)")


def home(story, kind, name):
    """The folder of the candidates for the picture `name` of `kind`."""
    place = os.path.join(story, "art", FOLDER, kind)
    return place if kind == pictures.COVER else os.path.join(place, name)


def png_path(folder, n):
    return os.path.join(folder, f"{n}.png")


def next_number(folder):
    """The number after every one that a file in the folder has."""
    try:
        names = os.listdir(folder)
    except (FileNotFoundError, NotADirectoryError):
        names = []
    return max([0, *(int(match[1]) for match in map(_FILE.fullmatch, names) if match)]) + 1


def candidate(folder, n):
    """The candidate's record, or None when there is none or its PNG is not the one recorded."""
    try:
        with open(os.path.join(folder, f"{n}.json"), encoding="utf-8") as f:
            record = json.load(f)
        if isinstance(record, dict) and record.get("sha256") == voices.file_sha256(png_path(folder, n)):
            return record
    except (OSError, ValueError):
        pass
    return None


def candidates(folder):
    """Every candidate's record, the newest first."""
    return [record for record in (candidate(folder, n) for n in range(next_number(folder) - 1, 0, -1)) if record]


def add(atomic, folder, n, png, *, prompt, portraits, bases, size, steps, model):
    """Writes the candidate `n` from the bytes of its PNG. `portraits` is the cast id and SHA-256 of each one used, in order,
    and `bases` the ids of the base images used after them."""
    record = {"format": FORMAT, "version": VERSION, "seed": n, "prompt": prompt, "portraits": portraits, "bases": bases,
              "size": size, "steps": steps, "model": model, "sha256": hashlib.sha256(png).hexdigest(),
              "made_at": time.strftime("%Y-%m-%dT%H:%M:%SZ", time.gmtime())}
    atomic.write_bytes(png_path(folder, n), png)
    atomic.write_json(os.path.join(folder, f"{n}.json"), record)
    return record
