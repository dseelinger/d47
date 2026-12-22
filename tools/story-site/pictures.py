"""A story's pictures: the file as uploaded under `art/`, and the JPEG made from it under `build/`.

    art/cover.*                 -> build/cover.jpg         2 wide to 3 high, at least 1024 by 1536, at most 2048 high
    art/cast/<cast id>.*        -> build/cast/<cast id>.jpg
    art/lines/<picture id>.*    -> build/media/<picture id>.jpg
                                   both 1024 by 1024, from a square of at least that size

A picture of the wrong shape is refused, never cropped. A picture added where there is one moves the earlier file to
`art/replaced/`.
"""

import hashlib
import io
import os
import time

from PIL import Image, ImageOps, UnidentifiedImageError

import stories

COVER = "cover"
CAST = "cast"
LINES = "lines"

EXTENSIONS = {"PNG": ".png", "JPEG": ".jpg", "WEBP": ".webp"}
PICTURES = stories.PICTURES
SQUARE = 1024
COVER_SIZE = (1024, 1536)
COVER_LONGEST = 2048
QUALITY = 90
REPLACED = "replaced"


class Refused(Exception):
    """The picture cannot be used. The message is for the author."""


def art_folder(story, kind):
    art = os.path.join(story, "art")
    return art if kind == COVER else os.path.join(art, kind)


def built(story, kind, name):
    """The path of the JPEG of the picture `name` of `kind`."""
    if kind == COVER:
        return os.path.join(story, "build", "cover.jpg")
    return os.path.join(story, "build", CAST if kind == CAST else "media", name + ".jpg")


def store(story, kind, name, data):
    """Checks the picture in `data`, writes it and its JPEG, and moves a picture it replaces to `art/replaced/`."""
    image, extension = decode(data)
    jpeg = make_jpeg(image, kind)
    folder = art_folder(story, kind)
    stem = COVER if kind == COVER else name
    target = os.path.join(folder, stem + extension)
    jpeg_path = built(story, kind, name)
    os.makedirs(folder, exist_ok=True)
    os.makedirs(os.path.dirname(jpeg_path), exist_ok=True)
    art_temp, jpeg_temp = target + ".part", jpeg_path + ".part"
    try:
        _write(art_temp, data)
        _write(jpeg_temp, jpeg)
        _move_aside(story, folder, kind, stem)
        os.replace(art_temp, target)
        os.replace(jpeg_temp, jpeg_path)
    finally:
        for path in (art_temp, jpeg_temp):
            if os.path.exists(path):
                os.remove(path)


def current(story, kind, name):
    """The path of the picture `name` of `kind` as kept under `art/`, or None when there is none."""
    return next(iter(_kept(art_folder(story, kind), COVER if kind == COVER else name)), None)


def reference(story, name):
    """The portrait of the cast member `name` for a model to look at: the SHA-256 of its file, and a PNG `SQUARE` on each side."""
    path = current(story, CAST, name)
    if path is None:
        raise Refused("A chosen cast member has no portrait.")
    return _reference(path, lambda image: shaped(image, CAST))


def shared_reference(path):
    """`reference` for the square portrait in the file `path`, which d47 ships smaller than `SQUARE`."""
    return _reference(path, lambda image: image.convert("RGB").resize((SQUARE, SQUARE), Image.Resampling.LANCZOS))


def _reference(path, shape):
    with open(path, "rb") as f:
        data = f.read()
    out = io.BytesIO()
    shape(decode(data)[0]).save(out, "PNG")
    return hashlib.sha256(data).hexdigest(), out.getvalue()


def restore(story):
    """Makes again each JPEG under `build/` that is missing or older than its picture under `art/`."""
    for kind in (COVER, CAST, LINES):
        folder = art_folder(story, kind)
        try:
            with os.scandir(folder) as entries:
                files = [entry for entry in entries if entry.is_file()]
        except (FileNotFoundError, NotADirectoryError):
            continue
        for entry in files:
            name, extension = os.path.splitext(entry.name)
            if extension.lower() not in PICTURES or (kind == COVER and name.lower() != COVER):
                continue
            path = built(story, kind, name)
            if os.path.isfile(path) and os.path.getmtime(path) >= entry.stat().st_mtime:
                continue
            try:
                with open(entry.path, "rb") as f:
                    jpeg = make_jpeg(decode(f.read())[0], kind)
                os.makedirs(os.path.dirname(path), exist_ok=True)
                _write(path + ".part", jpeg)
                os.replace(path + ".part", path)
            except (Refused, OSError):
                continue


def decode(data):
    """The image in `data` and the extension of its format. Raises `Refused` when it is not a PNG, JPEG or WebP."""
    try:
        with Image.open(io.BytesIO(data)) as opened:
            extension = EXTENSIONS.get(opened.format)
            if extension is None:
                raise Refused("Pictures are PNG, JPEG or WebP.")
            opened.load()
            return ImageOps.exif_transpose(opened), extension
    except Refused:
        raise
    except (UnidentifiedImageError, OSError, SyntaxError, ValueError, Image.DecompressionBombError):
        raise Refused("That file is not a PNG, JPEG or WebP picture that can be read.") from None


def make_jpeg(image, kind):
    """The JPEG for the picture. Raises `Refused`, with the picture's size, when its shape is wrong."""
    out = io.BytesIO()
    shaped(image, kind).save(out, "JPEG", quality=QUALITY, optimize=True)
    return out.getvalue()


def shaped(image, kind):
    """The picture with no transparency, in the size that `build/` has it in. Raises `Refused` as `make_jpeg` does."""
    width, height = image.size
    if kind == COVER:
        if abs(2 * height - 3 * width) > 1 or width < COVER_SIZE[0] or height < COVER_SIZE[1]:
            raise Refused(f"The picture is {width} by {height} pixels. A cover is 2 wide to 3 high "
                          f"and at least {COVER_SIZE[0]} by {COVER_SIZE[1]}.")
        size = (width, height) if height <= COVER_LONGEST else (round(width * COVER_LONGEST / height), COVER_LONGEST)
    else:
        if width != height or width < SQUARE:
            raise Refused(f"The picture is {width} by {height} pixels. "
                          f"A {'portrait' if kind == CAST else 'line picture'} is square and at least {SQUARE} by {SQUARE}.")
        size = (SQUARE, SQUARE)
    image = opaque(image)
    return image if image.size == size else image.resize(size, Image.Resampling.LANCZOS)


def opaque(image):
    """The picture in RGB, on white where it is transparent."""
    if image.mode in ("RGBA", "LA", "P") or "transparency" in image.info:
        flat = Image.new("RGB", image.size, "white")
        flat.paste(image.convert("RGBA"), mask=image.convert("RGBA").getchannel("A"))
        return flat
    return image if image.mode == "RGB" else image.convert("RGB")


def _write(path, data):
    with open(path, "wb") as f:
        f.write(data)


def _kept(folder, stem):
    """The path of each picture in `folder` called `stem`, whatever its extension."""
    try:
        with os.scandir(folder) as entries:
            return [entry.path for entry in entries if entry.is_file()
                    and os.path.splitext(entry.name)[0].lower() == stem.lower()
                    and os.path.splitext(entry.name)[1].lower() in PICTURES]
    except (FileNotFoundError, NotADirectoryError):
        return []


def _move_aside(story, folder, kind, stem):
    """Moves each picture in `folder` called `stem`, whatever its extension, to `art/replaced/`."""
    old = _kept(folder, stem)
    if not old:
        return
    aside = os.path.join(story, "art", REPLACED)
    os.makedirs(aside, exist_ok=True)
    stamp = time.strftime("%Y%m%dT%H%M%S")
    for path in old:
        extension = os.path.splitext(path)[1]
        label, count = f"{kind}-{stem}-{stamp}", 1
        while os.path.exists(os.path.join(aside, label + extension)):
            count += 1
            label = f"{kind}-{stem}-{stamp}-{count}"
        os.replace(path, os.path.join(aside, label + extension))
