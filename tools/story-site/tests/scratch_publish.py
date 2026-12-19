"""Publishes the story in a scratch stories folder through the site, to a fake `gh`, and writes the release's files to a folder.

    python scratch_publish.py <stories folder> <story id> <output folder>

The story's `story.md` and `build/` files, and `build/report.json` as `check --json` prints it, are already there. This makes
what the author makes by hand: voices, one take of each line, and the pictures. Run by a C# test, which then reads the folder
as the app does. It imports nothing outside the standard library and the site.
"""

import json
import os
import sys

from PIL import Image

SITE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, SITE)

import checks  # noqa: E402
import pictures  # noqa: E402
import publish  # noqa: E402
import recordings  # noqa: E402
import server  # noqa: E402
import stories  # noqa: E402
import studio  # noqa: E402
from tests.fake_gh import FakeGh  # noqa: E402
from tests.folders import add_take, set_voice  # noqa: E402


class Tool:
    def read(self, folder):
        return stories.built(folder, "report.json")


def encode(ffmpeg, flac, path):
    with open(flac, "rb") as source, open(path, "wb") as target:
        target.write(b"ID3 mp3 of " + source.read())


def make_pictures(folder, assets):
    def save(path, size, color):
        os.makedirs(os.path.dirname(path), exist_ok=True)
        Image.new("RGB", size, color).save(path, "PNG")

    save(os.path.join(folder, "art", "cover.png"), (1024, 1536), "navy")
    for member in assets["portraits"]:
        save(os.path.join(folder, "art", "cast", member["id"] + ".png"), (1024, 1024), "teal")
    for picture in assets["pictures"]:
        save(os.path.join(folder, "art", "lines", picture["id"] + ".png"), (1024, 1024), "maroon")
    pictures.restore(folder)


def main(root, story, output):
    library = stories.Stories(root)
    folder = library.folder(story)
    assets = stories.built(folder, stories.ASSETS)
    lines = {line["id"]: line["speaker"] for line in stories.built(folder, stories.LINES)}
    make_pictures(folder, assets)
    hashes = {}
    for voice in assets["voices"]:
        hashes[voice["speaker"]] = set_voice(library.voice_home(folder, voice), voice["speaker"])
    for line, speaker in lines.items():
        add_take(folder, line, hashes[speaker])

    gh = FakeGh()
    work = os.path.join(root, "_site")
    api = server.Api(library, Tool(), ["Whydunit"], studio.Studio(None, work, "There is no book-nar."),
                     checker=checks.Checks(Tool().read, start=lambda job: job()),
                     mp3s=recordings.Mp3s(library, lambda: "ffmpeg", encode=encode, start=lambda job: job()),
                     publisher=publish.Publisher(gh, os.path.join(work, "publish"), look=False))
    headers = {"Host": "127.0.0.1:8471", "Content-Type": "application/json"}
    path = f"/api/stories/{story}/publish"
    status, _, data = api.handle("POST", path, headers, b"{}")
    answered = json.loads(data)
    if status != 200:
        sys.exit(f"The plan was refused: {answered}")
    status, _, data = api.handle("POST", path, headers, json.dumps({"confirm": answered["plan"]["token"]}).encode("utf-8"))
    if status != 200:
        sys.exit(f"Publishing was refused: {json.loads(data)}")
    os.makedirs(output)
    for name, content in gh.files().items():
        with open(os.path.join(output, name), "wb") as f:
            f.write(content)
    made = [request for request in gh.writes if request.endpoint.endswith("/releases")]
    print(json.dumps({"release": made[0].fields, "number": json.loads(data)["published"]["number"]}))


if __name__ == "__main__":
    main(*sys.argv[1:])
