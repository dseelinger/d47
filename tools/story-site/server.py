"""The pages and their JSON API, on the standard library's HTTP server.

`GET /api/stories` lists the stories. `POST /api/stories` with `{"title", "id", "genre"}` starts one, from the whole template, or from the minimal story when `"start"` is
`"minimal"`. `GET /api/template` answers the text of the whole template as `{"text"}`.
`GET /api/stories/<id>` is a story's faults, the files it needs and its lines.
`POST /api/stories/<id>/open` opens its `story.md` in the program Windows uses for it.
`POST /api/stories/<id>/check` checks it again without a save.
`POST /api/stories/<id>/art/cover`, `.../art/cast/<cast id>` and `.../art/lines/<picture id>` take a picture as the body.
`GET` of the same address answers the JPEG made from it. Pictures made on this PC have addresses under the same one:
`POST .../make` with `{"prompt", "cast", "bases"}`, the ids of the cast members whose portraits the model is shown and of the
base images it is shown after them, makes candidates, and
`.../make/cancel` stops making them. `GET .../candidates/<n>` answers a candidate's PNG, and `POST .../use` with `{"candidate"}`
makes one the story's picture.
`POST /api/stories/<id>/bases` takes a picture as the body, keeps it as a base image for any picture of the story and answers its
`id`. `GET .../bases/<base id>` answers it, and `POST .../bases/<base id>/remove` moves it to `art/replaced/`.

A voice's addresses start with `/api/stories/<id>/voices/<speaker>`, the speaker being `narrator`, `core`, `cmdr` or a cast id:
`POST .../samples` with `{"description", "text"}` makes samples, and `.../samples/cancel` stops making them.
`POST .../sound?name=<file name>&start=<seconds>` makes a sample from the sound file in the body.
`POST .../record` records what Windows plays, and `.../record/cancel` ends that with no sample.
`GET .../samples/<seed>` answers a sample's WAV.
`POST .../samples/<seed>/words` with `{"text"}`, the words spoken in a copied sample, makes a sample of the same sound that
has them. `POST .../samples/<seed>/hear` with `{"text"}` reads a line in the sample's voice, and
`GET .../samples/<seed>/heard/<n>` answers a line so read as FLAC.
`POST .../use` with `{"seed"}` makes a sample the voice. When that changes a voice it answers a `question` saying what is
replaced, and changes it when the same question comes back as `confirm`.

`POST /api/stories/<id>/record` records every line that has no recording in its speaker's voice, and `.../record/pause` stops
that once the batch in progress is finished. `POST /api/stories/<id>/lines/<line id>/record` records one line again, and
`.../use` with `{"take"}` makes a take its recording. `GET .../lines/<line id>/takes/<n>` answers a take's FLAC.

`POST /api/stories/<id>/publish` with `{}` makes the story's files and answers a `plan`: the title, the release and each file with its
size, and `chapters`: the published chapters that are gone or in another place. It sends nothing. The same request with the plan's `token` as `confirm` sends the story to the release `stories-2`, and
answers a new plan, with `changed`, when the files are not the ones the token is for. `POST .../withdraw` with `{"confirm": true}`
takes the story's card off the release's list. These two requests are the only ones that write to GitHub, and one runs at a time.
A refusal of either has its `error`, and the `items` to put right, as `publish.item` makes them, when it names any.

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

import bases
import candidates
import checks
import pictures
import prompts
import publish
import recordings
import stories
import studio
import takes
import voices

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
    "/d47.css": ("d47.css", "text/css; charset=utf-8"),
}
FONTS = os.path.join(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))), "assets", "fonts")
_FONT_URL = re.compile(rb"url\(['\"]?\.\./fonts/([^'\")]+)['\"]?\)")


def stylesheet_fonts():
    """The font files `d47.css` names."""
    with open(os.path.join(WEB, "d47.css"), "rb") as f:
        return {name.decode("ascii") for name in _FONT_URL.findall(f.read())}

_STORY = re.compile(r"/api/stories/([^/]+)(?:/(open|check|publish|withdraw))?")
_VOICE = re.compile(r"/api/stories/([^/]+)/voices/([a-z0-9-]+)/"
                    r"(samples|samples/cancel|samples/[0-9]{1,9}/(?:words|hear)|sound|record|record/cancel|use)")
_SAMPLE = re.compile(r"/api/stories/([^/]+)/voices/([a-z0-9-]+)/samples/([0-9]{1,9})(?:/heard/([0-9]{1,9}))?")
_RECORD = re.compile(r"/api/stories/([^/]+)/record(/pause)?")
_LINE = re.compile(r"/api/stories/([^/]+)/lines/([0-9a-f]{32})/(record|use)")
_TAKE = re.compile(r"/api/stories/([^/]+)/lines/([0-9a-f]{32})/takes/([0-9]{1,9})")
_ART = re.compile(r"/api/stories/([^/]+)/art/(cover|(?:cast|lines)/[^/\\:.]+)")
_MAKE = re.compile(_ART.pattern + r"/(make|make/cancel|use)")
_CANDIDATE = re.compile(_ART.pattern + r"/candidates/([0-9]{1,9})")
_BASES = re.compile(r"/api/stories/([^/]+)/bases(?:/([0-9a-f]{64})/remove)?")
_BASE = re.compile(r"/api/stories/([^/]+)/bases/([0-9a-f]{64})")
_RANGE = re.compile(r"bytes=([0-9]{1,15})-([0-9]{0,15})")


def host_name(host):
    """The name in a `Host` header, without its port."""
    return re.sub(r":\d+$", "", (host or "").strip().lower())


def refused(status, message, field=None):
    said = {"error": message} if field is None else {"error": message, "field": field}
    return status, JSON, json.dumps(said).encode("utf-8")


def answer(obj, status=200):
    return status, JSON, json.dumps(obj, ensure_ascii=False).encode("utf-8")


def json_object(body):
    """The JSON object in `body`, or None."""
    try:
        data = json.loads(body)
    except ValueError:
        return None
    return data if isinstance(data, dict) else None


def places(report):
    """The words `story.md` has for each picture, by the end of the picture's address, in the order the page shows them."""
    assets = report["assets"]
    looks = {member["id"]: member.get("looks") for member in report["cast"]}
    return {**({pictures.COVER: report.get("cover") or ""} if assets["cover"] else {}),
            **{f"{pictures.CAST}/{member['id']}": looks.get(member["id"]) or "" for member in assets["portraits"]},
            **{f"{pictures.LINES}/{picture['id']}": picture["image"] for picture in assets["pictures"]}}


def place(route):
    """The kind and the name of the picture whose address ends with `route`."""
    kind, _, name = route.partition("/")
    return kind, name or pictures.COVER


class Api:
    """Answers each request as a status, a content type and the bytes to send. `commander` is the file of the Commander's
    portrait, which d47 ships and every story shares."""

    def __init__(self, folder, tool, genres, voice_studio, checker=None, open_file=None, mp3s=None, publisher=None,
                 template=None, commander=None):
        self.stories = folder
        self.template = template
        self.studio = voice_studio
        self.tool = tool
        self.genres = genres
        self.commander = commander
        self.checks = checker or checks.Checks(tool.read)
        self.open_file = open_file or os.startfile
        self.mp3s = mp3s or recordings.Mp3s(folder, lambda: self.studio.ffmpeg())
        voice_studio.took = self.mp3s.want
        self.publisher = publisher or publish.Publisher(publish.Gh(), os.path.join(folder.root, "_site", "publish"))
        self.publishing = threading.Lock()
        self.uploading = threading.Lock()
        self.choosing = threading.Lock()

    def longest(self, target, kind):
        """The most bytes a body of type `kind` sent to `target` may have."""
        if kind != BYTES:
            return MOST_JSON
        voice = _VOICE.fullmatch(target.split("?", 1)[0])
        return self.studio.most_bytes() if voice and voice[3] == "sound" else MOST_PICTURE

    def handle(self, method, target, headers, body=b""):
        host = headers.get("Host")
        if host_name(host) not in LOOPBACK_NAMES:
            return refused(403, "This site answers only to localhost and 127.0.0.1.")
        origin = headers.get("Origin")
        if origin is not None and urllib.parse.urlsplit(origin).netloc.lower() != host.strip().lower():
            return refused(403, "A request from another site is refused.")
        path, _, query = target.partition("?")
        if method == "GET":
            return self.get(path)
        kind = (headers.get("Content-Type") or "").split(";")[0].strip().lower()
        if kind not in (JSON, BYTES):
            return refused(415, f"Send {JSON} or {BYTES}.")
        voice = _VOICE.fullmatch(path)
        if voice:
            return self.change_voice(voice, query, kind, body)
        if _RECORD.fullmatch(path) or _LINE.fullmatch(path):
            return self.change_recordings(path, kind, body)
        based = _BASES.fullmatch(path)
        if based:
            return self.change_bases(based, kind, body)
        return self.change(path, kind, body)

    def get(self, path):
        if path in PAGES:
            name, kind = PAGES[path]
            with open(os.path.join(WEB, name), "rb") as f:
                return 200, kind, f.read()
        if path.startswith("/fonts/"):
            return self.font(path[len("/fonts/"):])
        if path == "/api/template":
            return self.whole_template()
        if path == "/api/stories":
            return answer({
                "folder": self.stories.root,
                "genres": self.genres,
                "stories": [self.summary(story) for story in self.stories.ids()],
            })
        art = _ART.fullmatch(path)
        if art:
            return self.picture(art)
        sample = _SAMPLE.fullmatch(path)
        if sample:
            return self.sample(sample)
        take = _TAKE.fullmatch(path)
        if take:
            return self.take(take)
        made = _CANDIDATE.fullmatch(path)
        if made:
            return self.candidate(made)
        base = _BASE.fullmatch(path)
        if base:
            return self.base(base)
        folder, action = self.story(path)
        if folder is None or action is not None:
            return refused(404, "There is nothing at this address.")
        with self.uploading:
            pictures.restore(folder)
        self.mp3s.want(folder)
        return answer(self.page(folder, whole=True))

    def font(self, name):
        if name not in stylesheet_fonts():
            return refused(404, "There is nothing at this address.")
        try:
            with open(os.path.join(FONTS, name), "rb") as f:
                return 200, "font/ttf", f.read()
        except OSError:
            return refused(404, "There is nothing at this address.")

    def change(self, path, kind, body):
        art = _ART.fullmatch(path)
        if art:
            return self.upload(art, kind, body)
        make = _MAKE.fullmatch(path)
        if make:
            return self.change_candidates(make, kind, body)
        folder, action = self.story(path)
        if path != "/api/stories" and (folder is None or action is None):
            return refused(404, "There is nothing at this address.")
        if kind != JSON:
            return refused(415, f"Send {JSON}.")
        data = json_object(body)
        if data is None:
            return refused(400, "The body is not a JSON object.")
        if path == "/api/stories":
            return self.new(data)
        if action == "check":
            self.checks.again(folder)
            return answer(self.page(folder))
        if action in ("publish", "withdraw"):
            return self.send(folder, action, data)
        try:
            self.open_file(os.path.join(folder, stories.DOCUMENT))
        except OSError as e:
            return refused(409, f"Windows did not open {stories.DOCUMENT}: {e.strerror or e}")
        return answer({})

    def send(self, folder, action, data):
        """Publishes the story, or answers what that would send, or withdraws it. One of these runs at a time."""
        if action == "withdraw" and data.get("confirm") is not True:
            return refused(400, "Withdraw asks first. Send \"confirm\": true.")
        if not self.publishing.acquire(blocking=False):
            return refused(409, "A publish or a withdraw is running. Wait for it to end.")
        story = os.path.basename(folder)
        try:
            if action == "withdraw":
                self.publisher.withdraw(story)
                return answer({"withdrawn": story})
            built = self.prepare(folder)
            plan = self.publisher.plan(built)
            if data.get("confirm") != plan["token"]:
                return answer({"plan": plan, "changed": "confirm" in data})
            return answer({"published": {"id": story, "number": self.publisher.send(built)}})
        except publish.Refused as e:
            return 409, JSON, json.dumps({"error": str(e), "items": e.items}, ensure_ascii=False).encode("utf-8")
        except (studio.Busy, recordings.Running) as e:
            return refused(409, str(e))
        except recordings.EncodeError as e:
            return refused(409, f"The MP3s could not be made: {e}")
        except publish.Failed as e:
            return refused(502, str(e))
        except OSError as e:
            return refused(409, f"The story's files could not be read: {e.strerror or e}")
        finally:
            self.publishing.release()

    def prepare(self, folder):
        """The story's files to send, in a folder of their own, once the story has no fault and lacks nothing."""
        state = self.checks.state(folder)
        report = state["report"]
        if state["checking"] or (report is None and state["error"] is None):
            raise studio.Busy("The story is being checked. Try again in a moment.")
        if state["error"] is not None:
            raise publish.Refused("The story could not be checked.", [
                publish.item("check", stories.DOCUMENT, f"{stories.DOCUMENT} could not be checked: {state['error']}")])
        if self.studio.recording(folder)["status"] is not None:
            raise studio.Busy("Lines are being recorded. Pause the recording and let it end first.")
        if self.mp3s.is_running(folder):
            raise recordings.Running("The MP3s of the story are being made. Try again when they are.")
        with self.uploading:
            pictures.restore(folder)
        lines = self.stories.lines(folder, stories.speakers(report), report["assets"])
        story = os.path.basename(folder)
        found = publish.problems(story, report, self.stories.needs(story, report, lines), lines)
        if found:
            raise publish.Refused(publish.how_many(found), found)
        self.mp3s.finish(folder)
        return publish.build(folder, os.path.join(self.publisher.work, story), report, lines)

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
        report = self.checks.state(folder)["report"]
        if not report:
            return refused(409, "The story has not been checked yet. Try again in a moment.")
        if art[2] not in places(report):
            return refused(404, "The story has no place for that picture.")
        try:
            with self.uploading:
                pictures.store(folder, *place(art[2]), body)
        except pictures.Refused as e:
            return refused(400, str(e))
        except OSError as e:
            return refused(409, f"The picture could not be saved: {e.strerror or e}")
        return answer(self.page(folder))

    def base(self, match):
        folder = self.stories.folder(match[1])
        found = folder and bases.read(folder, match[2])
        return (200, *found) if found else refused(404, "There is no such base image.")

    def change_bases(self, match, kind, body):
        """Adds a base image to a story, or takes one away."""
        folder = self.stories.folder(match[1])
        if folder is None:
            return refused(404, "There is nothing at this address.")
        wanted = JSON if match[2] else BYTES
        if kind != wanted:
            return refused(415, f"Send {wanted}.")
        try:
            with self.uploading:
                if match[2] is None:
                    return answer({"id": bases.add(folder, body)})
                if not bases.remove(folder, match[2]):
                    return refused(404, "There is no such base image.")
        except pictures.Refused as e:
            return refused(400, str(e))
        except OSError as e:
            return refused(409, f"The base image could not be changed: {e.strerror or e}")
        return answer({})

    def candidate(self, match):
        folder = self.stories.folder(match[1])
        home = folder and candidates.home(folder, *place(match[2]))
        if home is None or candidates.candidate(home, int(match[3])) is None:
            return refused(404, "There is no such picture.")
        with open(candidates.png_path(home, int(match[3])), "rb") as f:
            return 200, "image/png", f.read()

    def change_candidates(self, match, kind, body):
        """Has pictures made for a place in the story, stops that, or makes one of them the story's picture."""
        folder = self.stories.folder(match[1])
        report = folder and self.checks.state(folder)["report"]
        if not report or match[2] not in places(report):
            return refused(404, "The story has no place for that picture, or has not been checked yet.")
        if kind != JSON:
            return refused(415, f"Send {JSON}.")
        data = json_object(body)
        if data is None:
            return refused(400, "The body is not a JSON object.")
        home = candidates.home(folder, *place(match[2]))
        try:
            if match[3] == "use":
                return self.use_candidate(folder, match[2], home, data)
            if match[3] == "make":
                shown = self.portraits(folder, report, data.get("cast", []))
                self.studio.make_pictures(home, report["title"] or os.path.basename(folder), data.get("prompt"),
                                          pictures.COVER_SIZE if match[2] == pictures.COVER else (pictures.SQUARE, pictures.SQUARE),
                                          shown, self.base_images(folder, data.get("bases", []), len(shown)))
            else:
                self.studio.cancel_pictures(home)
        except studio.Busy as e:
            return refused(409, str(e))
        except (voices.Refused, pictures.Refused) as e:
            return refused(400, str(e))
        except OSError as e:
            return refused(409, f"The pictures could not be changed: {e.strerror or e}")
        return answer({})

    def shown_to_model(self, folder, report):
        """Who can be chosen for a picture, in the order the page lists them: the Commander and each cast member with a
        portrait."""
        commander = [{"id": stories.COMMANDER, "name": stories.speaker_name(report, stories.COMMANDER)}]
        return (commander if self.commander and os.path.isfile(self.commander) else []) + [
            {"id": member["id"], "name": member["name"] or member["id"]} for member in report["assets"]["portraits"]
            if pictures.current(folder, pictures.CAST, member["id"])]

    def portraits(self, folder, report, cast):
        """The portraits of those chosen, in the order the page lists them."""
        if not isinstance(cast, list) or not all(isinstance(member, str) for member in cast):
            raise pictures.Refused("The cast is a list of cast ids.")
        members = [stories.COMMANDER] + [member["id"] for member in report["assets"]["portraits"]]
        if len(set(cast)) > studio.MOST_PORTRAITS:
            raise pictures.Refused(f"At most {studio.MOST_PORTRAITS} cast members can be chosen for a picture.")
        if not set(cast) <= set(members):
            raise pictures.Refused("A chosen cast member is not in the story.")
        if stories.COMMANDER in cast and not (self.commander and os.path.isfile(self.commander)):
            raise pictures.Refused("The Commander has no portrait in this checkout of d47.")
        found = []
        for member in members:
            if member in cast:
                sha256, png = (pictures.shared_reference(self.commander) if member == stories.COMMANDER
                               else pictures.reference(folder, member))
                found.append({"cast": member, "sha256": sha256, "png": png})
        return found

    @staticmethod
    def base_images(folder, chosen, portraits):
        """The base images chosen, in the order they are sent, for a picture that is shown so many portraits too."""
        if not isinstance(chosen, list) or not all(isinstance(name, str) for name in chosen):
            raise pictures.Refused("The base images are a list of ids.")
        chosen = list(dict.fromkeys(chosen))
        if portraits + len(chosen) > studio.MOST_REFERENCES:
            raise pictures.Refused(f"At most {studio.MOST_REFERENCES} cast members and base images can be chosen for a picture.")
        return [{"id": name, "png": bases.reference(folder, name)} for name in chosen]

    def use_candidate(self, folder, route, home, data):
        n = data.get("candidate")
        if isinstance(n, bool) or not isinstance(n, int):
            return refused(400, "The candidate is a whole number.")
        record = candidates.candidate(home, n)
        if record is None:
            return refused(404, "There is no such picture.")
        with open(candidates.png_path(home, n), "rb") as f:
            png = f.read()
        with self.uploading:
            if not self.is_used(folder, route, record):
                pictures.store(folder, *place(route), png)
        return answer({})

    @staticmethod
    def is_used(folder, route, record):
        """Whether the candidate is the story's picture."""
        path = pictures.current(folder, *place(route))
        try:
            return path is not None and voices.file_sha256(path) == record["sha256"]
        except OSError:
            return False

    def drawings(self, folder, report):
        """Who can be chosen for a picture, and for each place a picture goes, by its address: its candidates, what is being made,
        and the prompt, cast members and base images to start with, which are those last used there, or else made from
        `story.md`. The base images are the whole story's."""
        members = self.shown_to_model(folder, report)
        based = bases.ids(folder)
        there = [member["id"] for member in members]
        said = {}
        for route, words in places(report).items():
            home = candidates.home(folder, *place(route))
            made = candidates.candidates(home)
            if made:
                prompt = made[0]["prompt"]
                cast = [portrait["cast"] for portrait in made[0]["portraits"] if portrait["cast"] in there]
                chosen = [name for name in made[0].get("bases", []) if name in based]
            else:
                chosen = []
                prompt, cast = prompts.start(place(route)[0], words, report["cast"], members)
            said[route] = dict(
                self.studio.picture_state(home), prompt=prompt, cast=cast, bases=chosen,
                candidates=[{"n": record["seed"], "prompt": record["prompt"], "used": self.is_used(folder, route, record),
                             "base": record["sha256"] in based}
                            for record in made])
        return {"problem": self.studio.picture_problem(), "most": studio.MOST_PORTRAITS, "mostReferences": studio.MOST_REFERENCES,
                "cast": members, "bases": based, "places": said}

    def voices(self, folder):
        """Each speaker's voice, its samples and what is being made, or None before the first check."""
        report = self.checks.state(folder)["report"]
        if report is None:
            return None
        return {
            "problem": self.studio.problem,
            "extensions": self.studio.extensions(),
            "mostBytes": self.studio.most_bytes(),
            "speakers": [self.speaker(folder, voice) for voice in report["assets"]["voices"]],
        }

    def speaker(self, folder, voice):
        home = self.stories.voice_home(folder, voice)
        said = {"speaker": voice["speaker"], "shared": voice["speaker"] in (stories.NARRATOR, stories.CORE),
                "named": home is not None, "voice": None, "samples": []}
        if home is None:
            return said
        picked = voices.voice(home)
        if picked:
            said["voice"] = picked["description"]
        said["samples"] = [{"seed": record["seed"], "description": record["description"], "text": record["ref_text"],
                            "seconds": record["seconds"], "used": voices.is_voice(record, picked),
                            "copied": voices.copied(record), "heard": self.heard(home, record)}
                           for record in voices.samples(home)]
        return dict(said, **self.studio.state(home))

    def heard(self, home, record):
        take = self.studio.heard(home, record)
        return take and {"take": take.n, "seconds": take.seconds, "limit": take.limit}

    def home(self, match):
        """The folder of the story an address names, its speaker and the speaker's home. The home is None when the story has
        no such speaker."""
        folder = self.stories.folder(match[1])
        report = folder and self.checks.state(folder)["report"]
        for voice in report["assets"]["voices"] if report else []:
            if voice["speaker"] == match[2]:
                return folder, voice, self.stories.voice_home(folder, voice)
        return folder, None, None

    def sample(self, match):
        _, _, home = self.home(match)
        if home is None or voices.sample(home, int(match[3])) is None:
            return refused(404, "There is no such sample.")
        if match[4]:
            folder = self.studio.heard_folder(home, int(match[3]))
            if not any(take.n == int(match[4]) for take in takes.read(folder)):
                return refused(404, "The sample has read no such line.")
            with open(takes.flac_path(folder, int(match[4])), "rb") as f:
                return 200, "audio/flac", f.read()
        with open(voices.wav_path(home, int(match[3])), "rb") as f:
            return 200, "audio/wav", f.read()

    def change_voice(self, match, query, kind, body):
        folder, voice, home = self.home(match)
        if home is None:
            return refused(404, "The story has no such speaker, or has not been checked yet.")
        action = match[3]
        wanted = BYTES if action == "sound" else JSON
        if kind != wanted:
            return refused(415, f"Send {wanted}.")
        try:
            if action == "sound":
                given = urllib.parse.parse_qs(query)
                self.studio.add_sound(home, given.get("name", [""])[0], _seconds(given.get("start", ["0"])[0]), body)
                return answer({})
            data = json_object(body)
            if data is None:
                return refused(400, "The body is not a JSON object.")
            if action == "use":
                return self.use(folder, voice, home, data)
            if action == "samples":
                self.studio.make(home, data.get("description"), data.get("text"))
            elif action == "samples/cancel":
                self.studio.cancel(home)
            elif action.startswith("samples/"):
                _, seed, wanted = action.split("/")
                if voices.sample(home, int(seed)) is None:
                    return refused(404, "There is no such sample.")
                ask = self.studio.add_words if wanted == "words" else self.studio.hear
                ask(home, int(seed), data.get("text"))
            elif action == "record":
                self.studio.record(home)
            else:
                self.studio.cancel_recording(home)
        except studio.Busy as e:
            return refused(409, str(e))
        except voices.Refused as e:
            return refused(400, str(e))
        except OSError as e:
            return refused(409, f"The voice could not be changed: {e.strerror or e}")
        return answer({})

    def recordings(self, folder, lines):
        """How the recording is going, and the takes of each line that has any in its speaker's voice. `lines` is what
        `Stories.lines` gives."""
        return dict(self.studio.recording(folder), problem=self.studio.problem, mp3s=self.mp3s.state(folder), lines={
            line: [{"take": take.n, "seconds": take.seconds, "limit": take.limit, "used": take == found.used}
                   for take in found.takes]
            for line, found in lines.items() if found.takes})

    def take(self, match):
        folder = self.stories.folder(match[1])
        home = folder and takes.line_folder(folder, match[2])
        if home is None or not any(take.n == int(match[3]) for take in takes.read(home)):
            return refused(404, "There is no such take.")
        with open(takes.flac_path(home, int(match[3])), "rb") as f:
            return 200, "audio/flac", f.read()

    def change_recordings(self, path, kind, body):
        whole, one = _RECORD.fullmatch(path), _LINE.fullmatch(path)
        folder = self.stories.folder((whole or one)[1])
        if folder is None:
            return refused(404, "There is nothing at this address.")
        if kind != JSON:
            return refused(415, f"Send {JSON}.")
        data = json_object(body)
        if data is None:
            return refused(400, "The body is not a JSON object.")
        if whole and whole[2]:
            self.studio.pause(folder)
            return answer({})
        report = self.checks.state(folder)["report"]
        speakers = stories.speakers(report) if report else {}
        if one and one[2] not in speakers:
            return refused(404, "The story has no such line, or has not been checked yet.")
        try:
            # A voice does not change between the look for takes in it and the choice or the run that rests on them.
            with self.choosing:
                if one and one[3] == "use":
                    return self.use_take(folder, report, one[2], data)
                self.record(folder, speakers, one and one[2])
        except studio.Busy as e:
            return refused(409, str(e))
        except voices.Refused as e:
            return refused(400, str(e))
        except OSError as e:
            return refused(409, f"The recordings could not be changed: {e.strerror or e}")
        return answer({})

    def record(self, folder, speakers, again):
        """Has every line with no recording recorded, or the line `again` whether or not it has one."""
        state = self.checks.state(folder)
        report, words = state["report"], stories.built(folder, stories.LINES)
        if state["error"] is not None:
            raise voices.Refused(f"story.md could not be checked: {state['error']}")
        if report is not None and report["faults"] and not state["checking"]:
            raise voices.Refused("story.md has faults. Its lines are recorded once it has none.")
        words = {line["id"]: line["words"] for line in words or []}
        wanted = [again] if again else list(speakers)
        if report is None or state["checking"] or any(line not in words for line in wanted):
            raise studio.Busy("The story is still being checked. Try again in a moment.")
        homes = {voice["speaker"]: self.stories.voice_home(folder, voice) for voice in report["assets"]["voices"]}
        hashes = {voice["speaker"]: self.stories.voice(folder, voice) for voice in report["assets"]["voices"]}
        mute = [speaker for speaker in homes if hashes[speaker] is None and (not again or speaker == speakers[again])]
        if mute:
            names = ", ".join(stories.speaker_name(report, speaker) for speaker in mute)
            raise voices.Refused(f"No voice yet: {names}. A speaker needs a voice before their lines are recorded.")
        if not again:
            found = self.stories.lines(folder, speakers, report["assets"])
            wanted = [line for line in wanted if found[line].used is None]
            if not wanted:
                raise voices.Refused("Every line is recorded.")
        self.studio.record_lines(folder, report["title"] or os.path.basename(folder), [
            {"folder": takes.line_folder(folder, line), "home": homes[speakers[line]], "voice": hashes[speakers[line]],
             "words": words[line]} for line in wanted], again=bool(again))

    def use_take(self, folder, report, line, data):
        take = data.get("take")
        if isinstance(take, bool) or not isinstance(take, int):
            return refused(400, "The take is a whole number.")
        speaker = stories.speakers(report)[line]
        voice = next(voice for voice in report["assets"]["voices"] if voice["speaker"] == speaker)
        if not takes.use(takes.line_folder(folder, line), self.stories.voice(folder, voice), take):
            return refused(404, "The line has no such take in its speaker's voice.")
        self.mp3s.want(folder)
        return answer({})

    def use(self, folder, voice, home, data):
        seed = data.get("seed")
        if isinstance(seed, bool) or not isinstance(seed, int):
            return refused(400, "The seed is a whole number.")
        with self.choosing:
            record = voices.sample(home, seed)
            if record is None:
                return refused(404, "There is no such sample.")
            if voices.is_voice(record, voices.voice(home)):
                return answer({})
            if self.studio.is_recording_in(home):
                return refused(409, "Lines are being recorded in this voice. Pause the recording before you change it.")
            question = self.replaced(folder, voice, home)
            if question is None:
                return refused(409, "The stories are still being checked. Try again in a moment.")
            changes = (os.path.exists(os.path.join(home, voices.RECORD)) or question["unread"]
                       or any(story["recorded"] for story in question["stories"]))
            if changes and data.get("confirm") != question:
                return answer({"question": question})
            self.studio.use(home, seed)
        return answer({})

    def replaced(self, folder, voice, home):
        """Every story that uses the voice kept in `home`, with how many of its recorded lines are in that voice, and the
        stories that cannot be checked. None while one of them has not been checked yet."""
        shared = voice["speaker"] in (stories.NARRATOR, stories.CORE)
        using, unread = [], []
        for story in self.stories.ids() if shared else [os.path.basename(folder)]:
            place = os.path.join(self.stories.root, story)
            state = self.checks.state(place)
            report = state["report"]
            if report is None:
                if state["error"] is None:
                    return None
                unread.append(story)
                continue
            speakers = [other["speaker"] for other in report["assets"]["voices"]
                        if self.stories.voice_home(place, other) == home]
            if speakers:
                said = {line: speaker for line, speaker in stories.speakers(report).items() if speaker in speakers}
                lines = self.stories.lines(place, said, report["assets"])
                using.append({"title": report["title"] or story,
                              "recorded": sum(line.used is not None for line in lines.values())})
        return {"shared": shared, "stories": using, "unread": unread}

    def story(self, path):
        """The folder of the story the path names, or None, and what is asked of it."""
        match = _STORY.fullmatch(path)
        return (self.stories.folder(match[1]), match[2]) if match else (None, None)

    def whole_template(self):
        """The text of `story-template.md`, read from the file each time."""
        try:
            with open(self.template, encoding="utf-8", newline="") as f:
                return answer({"text": f.read()})
        except (OSError, TypeError) as e:
            return refused(404, f"The template could not be read: {getattr(e, 'strerror', None) or e}")

    def new(self, data):
        title, story, genre = (data.get(name) for name in ("title", "id", "genre"))
        if not all(isinstance(value, str) and value.strip() for value in (title, story, genre)):
            return refused(400, "A new story takes a title, an id and a genre.")
        start = data.get("start", checks.TEMPLATE)
        if start not in (checks.TEMPLATE, checks.MINIMAL):
            return refused(400, f"A new story starts from \"{checks.TEMPLATE}\" or \"{checks.MINIMAL}\".")
        folder = self.stories.new_folder(story)
        if folder is None:
            return refused(400, "The id is lower-case letters and numbers joined by hyphens.", "id")
        if os.path.lexists(folder):
            return refused(409, f"There is already a folder called \"{story}\".", "id")
        try:
            self.tool.new(folder, title, story, genre, start)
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
            "faults": None if page["faults"] is None else len(page["faults"]) + (page["wrongId"] is not None),
            "missing": None if needs is None else stories.missing(needs),
        }

    def page(self, folder, whole=False):
        """What the last check said. Everything it has not said yet is None. With `whole`, also the voices, the recordings and
        the pictures made on this PC."""
        story = os.path.basename(folder)
        state = self.checks.state(folder)
        report = state["report"] or {}
        if report and not report["faults"] and not state["checking"] and not stories.is_built(folder):
            self.checks.again(folder)
        lines = self.stories.lines(folder, stories.speakers(report), report["assets"]) if report else None
        needs = self.stories.needs(story, report, lines) if report else None
        more = {}
        if whole:
            if not self.publishing.locked():
                self.publisher.look(story)
            more = {"voices": self.voices(folder), "recordings": self.recordings(folder, lines) if report else None,
                    "drawings": self.drawings(folder, report) if report else None}
        return {
            "id": story,
            "title": report.get("title"),
            "checking": state["checking"],
            "error": state["error"],
            "faults": report.get("faults"),
            "wrongId": stories.wrong_id(story, report),
            "warnings": report.get("warnings"),
            "cast": report.get("cast"),
            "needs": needs,
            "missing": stories.missing(needs) if needs else None,
            "chapters": report.get("chapters"),
            "published": self.publisher.number(story),
            "publishing": self.publishing.locked(),
            **more,
        }


def part(data, wanted):
    """The bytes of `data` that the `Range` header `wanted` asks for, as a status, the bytes and the `Content-Range`, which is
    None for the whole. A header that is not one range with a first byte gets the whole."""
    match = _RANGE.fullmatch(wanted or "")
    first, last = (int(match[1]), int(match[2] or len(data))) if match else (0, 0)
    if match is None or match[2] and last < first:
        return 200, data, None
    if first >= len(data):
        return 416, b"", f"bytes */{len(data)}"
    asked = data[first:last + 1]
    return 206, asked, f"bytes {first}-{first + len(asked) - 1}/{len(data)}"


def _seconds(text):
    try:
        return float(text)
    except ValueError:
        return None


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
        elif int(length) > self.server.api.longest(self.path, sent):
            status, kind, data = refused(413, "The body is too long.")
        else:
            body = self.rfile.read(int(length))
            try:
                status, kind, data = self.server.api.handle(method, self.path, self.headers, body)
            except Exception as e:
                print(f"{self.path}: {type(e).__name__}: {e}", file=sys.stderr)
                status, kind, data = refused(500, "The site could not answer. Its window says why.")
        # A browser moves along a sound only when it can ask for a part of it.
        sound, place = method == "GET" and status == 200 and kind.startswith("audio/"), None
        if sound:
            status, data, place = part(data, self.headers.get("Range"))
        self.send_response(status)
        if sound:
            self.send_header("Accept-Ranges", "bytes")
        if place:
            self.send_header("Content-Range", place)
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
