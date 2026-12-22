"""`main()` serves the stock stories being written, at http://127.0.0.1:8471/, and opens the page.

The site is started only from its launcher, which loads this file as a module and calls `main()`. Run directly, it refuses.

The stories folder is `D47_STORIES`, else `C:\\dev\\d47\\stories`. `stories.py` says what is in it.
Voices are made with the book-nar checkout at `D47_BOOKNAR`, else `C:\\dev\\book-nar`.
Pictures are made with FLUX 3 klein, which `python tools/story-site/install_flux.py` installs (see `flux.py`).
"""

import argparse
import os
import sys
import webbrowser

import checks
import flux
import nar
import server
import stories
import studio

PORT = 8471

HERE = os.path.dirname(os.path.abspath(__file__))
REPOSITORY = os.path.dirname(os.path.dirname(HERE))


def main():
    parser = argparse.ArgumentParser(prog="story-site", description="Serves the stock stories being written.")
    parser.add_argument("--no-browser", action="store_true", help="do not open the page")
    options = parser.parse_args()

    try:
        root = stories.stories_folder(os.environ)
        os.makedirs(root, exist_ok=True)
        with stories.serving(root):
            serve(root, options.no_browser)
    except (stories.Refused, checks.ToolError, OSError) as e:
        print(e, file=sys.stderr)
        return 1
    except KeyboardInterrupt:
        pass
    return 0


def serve(root, no_browser):
    address = f"http://{server.ADDRESS}:{PORT}/"
    try:
        site = server.Server(PORT)
    except OSError as e:
        raise stories.Refused(f"{address} cannot be used: {e.strerror or e}") from None
    with site:
        print("Building D47.StoryBuild.", flush=True)
        tool = checks.StoryBuild.built(REPOSITORY, os.path.join(HERE, "bin"))
        template = os.path.join(REPOSITORY, "tools", "D47.StoryBuild", "story-template.md")
        genres = stories.genres(template)
        voices = voice_studio(root)
        site.api = server.Api(stories.Stories(root), tool, genres, voices, template=template,
                              commander=os.path.join(REPOSITORY, "assets", "portraits", "commander.jpg"))
        print(f"Serving {root} at {address}. Press Ctrl+C to stop.", flush=True)
        if not no_browser:
            webbrowser.open(address)
        try:
            site.serve_forever()
        finally:
            voices.close()


def voice_studio(root):
    """The studio, which makes no voice and no picture when book-nar is missing."""
    work, flux_folder = os.path.join(root, "_site"), flux.folder(os.environ)
    try:
        return studio.Studio(nar.load(os.environ), work, flux_folder=flux_folder)
    except nar.Missing as e:
        print(e, file=sys.stderr)
        return studio.Studio(None, work, str(e), flux_folder)


if __name__ == "__main__":
    print("The story site is started from its launcher, not from here.", file=sys.stderr)
    sys.exit(1)
