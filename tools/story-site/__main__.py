"""`python tools/story-site` serves the stock stories being written, at http://127.0.0.1:8471/, and opens the page.

The stories folder is `D47_STORIES`, else `C:\\dev\\d47\\stories`. `stories.py` says what is in it.
"""

import argparse
import os
import sys
import webbrowser

import checks
import server
import stories

PORT = 8471

HERE = os.path.dirname(os.path.abspath(__file__))
REPOSITORY = os.path.dirname(os.path.dirname(HERE))


def main():
    parser = argparse.ArgumentParser(prog="python tools/story-site", description="Serves the stock stories being written.")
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
        genres = stories.genres(os.path.join(REPOSITORY, "tools", "D47.StoryBuild", "story-template.md"))
        site.api = server.Api(stories.Stories(root), tool, genres)
        print(f"Serving {root} at {address}. Press Ctrl+C to stop.", flush=True)
        if not no_browser:
            webbrowser.open(address)
        site.serve_forever()


if __name__ == "__main__":
    sys.exit(main())
