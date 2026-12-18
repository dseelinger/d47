"""The pages and their JSON API, on the standard library's HTTP server.

`GET /api/stories` lists the stories. `POST /api/stories` with `{"title", "id", "genre"}` starts one.
`GET /api/stories/<id>` is a story's faults, the files it needs and its lines.
`POST /api/stories/<id>/open` opens its `story.md` in the program Windows uses for it.
`POST /api/stories/<id>/check` checks it again without a save.
`POST /api/stories/<id>/art/cover`, `.../art/cast/<cast id>` and `.../art/lines/<picture id>` take a picture as the body.
`GET` of the same address answers the JPEG made from it.

Every request must name a loopback `Host`, which blocks DNS rebinding, and an `Origin`, when sent, must match it. The body
of a change must be JSON or `application/octet-stream`, neither of which another site's page can send without a preflight,
and a preflight gets no answer.
"""

import http.server
import json
import os
import re
import socket
import sys
import threading
import urllib.parse

import checks
import pictures
import stories

ADDRESS = "127.0.0.1"
LOOPBACK_NAMES = {"localhost", "127.0.0.1", "[::1]"}
JSON = "application/json"
BYTES = "application/octet-stream"
MOST_JSON = 64 * 1024
MOST_PICTURE = 32 * 1024 * 1024

WEB = os.path.join(os.path.dirname(os.path.abspath(__file__)), "web")
PAGES = {
    "/": ("index.html", "text/html; charset=utf-8"),
    "/app.js": ("app.js", "text/javascript; charset=utf-8"),
    "/style.css": ("style.css", "text/css; charset=utf-8"),
}

_STORY = re.compile(r"/api/stories/([^/]+)(?:/(open|check))?")
_ART = re.compile(r"/api/stories/([^/]+)/art/(cover|(?:cast|lines)/[^/\\:.]+)")


def host_name(host):
    """The name in a `Host` header, without its port."""
    return re.sub(r":\d+$", "", (host or "").strip().lower())


def refused(status, message):
    return status, JSON, json.dumps({"error": message}).encode("utf-8")


def answer(obj, status=200):
    return status, JSON, json.dumps(obj, ensure_ascii=False).encode("utf-8")


class Api:
    """Answers each request as a status, a content type and the bytes to send."""

    def __init__(self, folder, tool, genres, checker=None, open_file=None):
        self.stories = folder
        self.tool = tool
        self.genres = genres
        self.checks = checker or checks.Checks(tool.read)
        self.open_file = open_file or os.startfile
        self.uploading = threading.Lock()

    def handle(self, method, target, headers, body=b""):
        host = headers.get("Host")
        if host_name(host) not in LOOPBACK_NAMES:
            return refused(403, "This site answers only to localhost and 127.0.0.1.")
        origin = headers.get("Origin")
        if origin is not None and urllib.parse.urlsplit(origin).netloc.lower() != host.strip().lower():
            return refused(403, "A request from another site is refused.")
        path = target.split("?", 1)[0]
        if method == "GET":
            return self.get(path)
        kind = (headers.get("Content-Type") or "").split(";")[0].strip().lower()
        if kind not in (JSON, BYTES):
            return refused(415, f"Send {JSON} or {BYTES}.")
        return self.change(path, kind, body)

    def get(self, path):
        if path in PAGES:
            name, kind = PAGES[path]
            with open(os.path.join(WEB, name), "rb") as f:
                return 200, kind, f.read()
        if path == "/api/stories":
            return answer({
                "folder": self.stories.root,
                "genres": self.genres,
                "stories": [self.summary(story) for story in self.stories.ids()],
            })
        art = _ART.fullmatch(path)
        if art:
            return self.picture(art)
        folder, action = self.story(path)
        if folder is None or action is not None:
            return refused(404, "There is nothing at this address.")
        with self.uploading:
            pictures.restore(folder)
        return answer(self.page(folder))

    def change(self, path, kind, body):
        art = _ART.fullmatch(path)
        if art:
            return self.upload(art, kind, body)
        folder, action = self.story(path)
        if path != "/api/stories" and (folder is None or action is None):
            return refused(404, "There is nothing at this address.")
        if kind != JSON:
            return refused(415, f"Send {JSON}.")
        try:
            data = json.loads(body)
        except ValueError:
            data = None
        if not isinstance(data, dict):
            return refused(400, "The body is not a JSON object.")
        if path == "/api/stories":
            return self.new(data)
        if action == "check":
            self.checks.again(folder)
            return answer(self.page(folder))
        try:
            self.open_file(os.path.join(folder, stories.DOCUMENT))
        except OSError as e:
            return refused(409, f"Windows did not open {stories.DOCUMENT}: {e.strerror or e}")
        return answer({})

    def picture(self, art):
        """The JPEG made from a story's picture."""
        folder = self.stories.folder(art[1])
        if folder is None:
            return refused(404, "There is nothing at this address.")
        kind, _, name = art[2].partition("/")
        with self.uploading:
            pictures.restore(folder)
        try:
            with open(pictures.built(folder, kind, name), "rb") as f:
                return 200, "image/jpeg", f.read()
        except OSError:
            return refused(404, "The story has no such picture.")

    def upload(self, art, kind, body):
        folder = self.stories.folder(art[1])
        if folder is None:
            return refused(404, "There is nothing at this address.")
        if kind != BYTES:
            return refused(415, f"Send {BYTES}.")
        kind, _, name = art[2].partition("/")
        report = self.checks.state(folder)["report"]
        if not report:
            return refused(409, "The story has not been checked yet. Try again in a moment.")
        assets = report["assets"]
        places = {pictures.COVER: [pictures.COVER] if assets["cover"] else [],
                  pictures.CAST: [member["id"] for member in assets["portraits"]],
                  pictures.LINES: [picture["id"] for picture in assets["pictures"]]}
        if (name or pictures.COVER) not in places[kind]:
            return refused(404, "The story has no place for that picture.")
        try:
            with self.uploading:
                pictures.store(folder, kind, name or pictures.COVER, body)
        except pictures.Refused as e:
            return refused(400, str(e))
        except OSError as e:
            return refused(409, f"The picture could not be saved: {e.strerror or e}")
        return answer(self.page(folder))

    def story(self, path):
        """The folder of the story the path names, or None, and what is asked of it."""
        match = _STORY.fullmatch(path)
        return (self.stories.folder(match[1]), match[2]) if match else (None, None)

    def new(self, data):
        title, story, genre = (data.get(name) for name in ("title", "id", "genre"))
        if not all(isinstance(value, str) and value.strip() for value in (title, story, genre)):
            return refused(400, "A new story takes a title, an id and a genre.")
        folder = self.stories.new_folder(story)
        if folder is None:
            return refused(400, "The id is lower-case letters and numbers joined by hyphens.")
        if os.path.lexists(folder):
            return refused(409, f"There is already a folder called \"{story}\".")
        try:
            self.tool.new(folder, title, story, genre)
        except checks.ToolError as e:
            return refused(400, str(e))
        return answer({"id": story}, 201)

    def summary(self, story):
        page = self.page(os.path.join(self.stories.root, story))
        needs = page["needs"]
        return {
            "id": story,
            "title": page["title"],
            "checking": page["checking"],
            "error": page["error"],
            "faults": None if page["faults"] is None else len(page["faults"]),
            "missing": None if needs is None else stories.missing(needs),
        }

    def page(self, folder):
        """What the last check said. Everything it has not said yet is None."""
        story = os.path.basename(folder)
        state = self.checks.state(folder)
        report = state["report"] or {}
        needs = self.stories.needs(story, report["assets"]) if report else None
        return {
            "id": story,
            "title": report.get("title"),
            "checking": state["checking"],
            "error": state["error"],
            "faults": report.get("faults"),
            "warnings": report.get("warnings"),
            "cast": report.get("cast"),
            "needs": needs,
            "missing": stories.missing(needs) if needs else None,
            "chapters": report.get("chapters"),
        }


class Handler(http.server.BaseHTTPRequestHandler):
    """Hands each request to `api`, which `Server` sets."""

    server_version = "story-site"
    sys_version = ""

    def do_GET(self):
        self.reply("GET")

    def do_POST(self):
        self.reply("POST")

    def reply(self, method):
        length = self.headers.get("Content-Length") or "0"
        sent = (self.headers.get("Content-Type") or "").split(";")[0].strip().lower()
        if not (length.isascii() and length.isdecimal()):
            status, kind, data = refused(400, "The length of the body is not a number.")
        elif int(length) > (MOST_PICTURE if sent == BYTES else MOST_JSON):
            status, kind, data = refused(413, "The body is too long.")
        else:
            body = self.rfile.read(int(length))
            try:
                status, kind, data = self.server.api.handle(method, self.path, self.headers, body)
            except Exception as e:
                print(f"{self.path}: {type(e).__name__}: {e}", file=sys.stderr)
                status, kind, data = refused(500, "The site could not answer. Its window says why.")
        self.send_response(status)
        self.send_header("Content-Type", kind)
        self.send_header("Content-Length", str(len(data)))
        self.send_header("Cache-Control", "no-store")
        self.send_header("X-Content-Type-Options", "nosniff")
        self.send_header("Content-Security-Policy", "default-src 'self'; frame-ancestors 'none'")
        self.end_headers()
        self.wfile.write(data)

    def log_message(self, format, *args):
        pass


class Server(http.server.ThreadingHTTPServer):
    """Listens on this PC alone, on a port no other socket holds."""

    allow_reuse_address = False
    allow_reuse_port = False
    daemon_threads = True

    def __init__(self, port, api=None):
        self.api = api
        super().__init__((ADDRESS, port), Handler)

    def server_bind(self):
        # Without this option, Windows lets a socket that sets SO_REUSEADDR bind a port already held.
        self.socket.setsockopt(socket.SOL_SOCKET, socket.SO_EXCLUSIVEADDRUSE, 1)
        super().server_bind()
