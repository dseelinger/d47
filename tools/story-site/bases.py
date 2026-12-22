"""A story's base images, in `art/bases/`: pictures of any shape that the model can be shown when it makes a picture.

A file is named by the SHA-256 of its bytes and kept as it was added, so the same picture is there once.
"""

import hashlib
import io
import os
import re

from PIL import Image

import pictures

FOLDER = "bases"
SMALLEST = 64

_NAME = re.compile(r"([0-9a-f]{64})(\.png|\.jpg|\.webp)")
_KINDS = {".png": "image/png", ".jpg": "image/jpeg", ".webp": "image/webp"}


def _files(story):
    """The path of each base image by its id, in the order they were added."""
    try:
        with os.scandir(os.path.join(story, "art", FOLDER)) as entries:
            found = [(entry.stat().st_mtime_ns, match[1], entry.path) for entry in entries
                     if (match := _NAME.fullmatch(entry.name)) and entry.is_file()]
    except (FileNotFoundError, NotADirectoryError):
        found = []
    return {name: path for _, name, path in sorted(found)}


def ids(story):
    """The id of each base image, in the order they were added."""
    return list(_files(story))


def add(story, data):
    """Keeps the picture in `data` and returns its id. Raises `pictures.Refused`."""
    image, extension = pictures.decode(data)
    if min(image.size) < SMALLEST:
        raise pictures.Refused(f"The picture is {image.width} by {image.height} pixels. "
                               f"A base image is at least {SMALLEST} by {SMALLEST}.")
    name = hashlib.sha256(data).hexdigest()
    if name not in _files(story):
        path = os.path.join(story, "art", FOLDER, name + extension)
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path + ".part", "wb") as f:
            f.write(data)
        os.replace(path + ".part", path)
    return name


def read(story, name):
    """The content type and the bytes of a base image, or None when there is none."""
    path = _files(story).get(name)
    if path is None:
        return None
    with open(path, "rb") as f:
        return _KINDS[os.path.splitext(path)[1]], f.read()


def remove(story, name):
    """Moves a base image to `art/replaced/`. Returns whether there was one."""
    path = _files(story).get(name)
    if path is None:
        return False
    aside = os.path.join(story, "art", pictures.REPLACED)
    os.makedirs(aside, exist_ok=True)
    os.replace(path, os.path.join(aside, f"base-{os.path.basename(path)}"))
    return True


def reference(story, name):
    """A PNG of a base image for a model to look at: its own shape, with about as many pixels as a portrait."""
    found = read(story, name)
    if found is None:
        raise pictures.Refused("A chosen base image is not in the story.")
    image = pictures.opaque(pictures.decode(found[1])[0])
    scale = pictures.SQUARE / (image.width * image.height) ** 0.5
    size = tuple(max(1, round(side * scale / 16)) * 16 for side in image.size)  # The model reads blocks of 16 pixels.
    out = io.BytesIO()
    image.resize(size, Image.Resampling.LANCZOS).save(out, "PNG")
    return out.getvalue()
