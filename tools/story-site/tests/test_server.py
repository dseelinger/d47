import http.client
import json
import os
import threading

import checks
import publish
import recordings
import server
import stories
import studio
from tests.fake_gh import FakeGh
from tests.folders import FakeTool, FolderCase, report, write

JSON = {"Content-Type": "application/json"}


class SiteCase(FolderCase):
    """Each test has a server on a free port. Every check is finished before the request that starts it is answered."""

    def setUp(self):
        super().setUp()
        self.tool = FakeTool()
        self.opened = []
        self.encoded = []
        self.ffmpeg_fails = False
        self.now = 0.0
        self.gh = FakeGh()
        self.site = server.Server(0)
        self.port = self.site.server_address[1]
        self.site.api = server.Api(self.stories, self.tool, ["Whydunit"],
                                   studio.Studio(None, self.above, "There is no book-nar."), open_file=self.opened.append,
                                   publisher=publish.Publisher(self.gh, os.path.join(self.root, "_site", "publish"), look=False),
                                   checker=checks.Checks(lambda folder: self.tool.read(folder), start=lambda work: work()),
                                   mp3s=recordings.Mp3s(self.stories, lambda: "ffmpeg", encode=self.encode,
                                                        start=lambda work: work(), clock=lambda: self.now))
        serving = threading.Thread(target=self.site.serve_forever, kwargs={"poll_interval": 0.01})
        serving.start()
        self.addCleanup(self.site.server_close)
        self.addCleanup(serving.join)
        self.addCleanup(self.site.shutdown)

    def encode(self, ffmpeg, flac, path):
        """Stands in for ffmpeg."""
        if self.ffmpeg_fails:
            raise recordings.EncodeError("ffmpeg ended with code 1: no")
        self.encoded.append(flac)
        with open(flac, "rb") as source, open(path, "wb") as target:
            target.write(b"mp3 of " + source.read())

    def ask(self, method, path, body=None, headers=None, host=None):
        connection = http.client.HTTPConnection("127.0.0.1", self.port, timeout=30)
        self.addCleanup(connection.close)
        connection.putrequest(method, path, skip_host=True, skip_accept_encoding=True)
        connection.putheader("Host", host or f"127.0.0.1:{self.port}")
        data = body if isinstance(body, bytes) else b"" if body is None else json.dumps(body).encode("utf-8")
        for name, value in (headers or {}).items():
            connection.putheader(name, value)
        connection.putheader("Content-Length", str(len(data)))
        connection.endheaders(data)
        response = connection.getresponse()
        return response.status, response.read()

    def get(self, path):
        status, data = self.ask("GET", path)
        self.assertEqual(status, 200, data)
        return json.loads(data)

    def post(self, path, body, **more):
        return self.ask("POST", path, body, dict(JSON), **more)


class WhatTheSiteAnswers(SiteCase):
    def test_comes_from_this_pc_alone(self):
        self.assertEqual(self.site.server_address[0], "127.0.0.1")

    def test_a_host_that_is_not_loopback_is_refused(self):
        for host in ("example.com", f"example.com:{self.port}", "127.0.0.1.example.com", "localhost@example.com"):
            self.assertEqual(self.ask("GET", "/", host=host)[0], 403, host)
            self.assertEqual(self.post("/api/stories/sample/open", {}, host=host)[0], 403, host)
        self.assertEqual(self.opened, [])
        for host in ("localhost", f"LOCALHOST:{self.port}", "127.0.0.1", f"[::1]:{self.port}"):
            self.assertEqual(self.ask("GET", "/", host=host)[0], 200, host)

    def test_an_origin_that_is_not_the_host_is_refused(self):
        path = "/api/stories/sample/open"
        own = f"http://127.0.0.1:{self.port}"
        for origin in ("http://example.com", "null", "http://127.0.0.1", f"http://localhost:{self.port}"):
            self.assertEqual(self.ask("POST", path, {}, dict(JSON, Origin=origin))[0], 403, origin)
            self.assertEqual(self.ask("GET", "/api/stories", headers={"Origin": origin})[0], 403, origin)
        self.assertEqual(self.opened, [])
        self.assertEqual(self.ask("POST", path, {}, dict(JSON, Origin=own))[0], 200)

    def test_a_change_of_any_other_type_is_refused(self):
        for path in ("/api/stories", "/api/stories/sample/open"):
            for kind in ("text/plain", "application/x-www-form-urlencoded", "multipart/form-data", None, server.BYTES):
                headers = {"Content-Type": kind} if kind else {}
                self.assertEqual(self.ask("POST", path, {}, headers)[0], 415, kind)
        self.assertEqual(self.opened, [])

    def test_a_body_that_is_not_an_object_or_is_too_long_is_refused(self):
        for body in (b"", b"{", b"[]", b"\xff"):
            self.assertEqual(self.post("/api/stories/sample/open", body)[0], 400, body)
        self.assertEqual(self.ask("GET", "/", headers={"Content-Length": "99999999"})[0], 413)

    def test_a_path_outside_the_stories_folder_is_not_found(self):
        write(self.above, "outside/story.md", "PRIVATE")
        for name in ("..", "../outside", "..%2Foutside", "..%5Coutside", "..\\outside", "C:%5C", "_voices", "missing"):
            for path in (f"/api/stories/{name}", f"/{name}", f"/{name}/story.md"):
                self.assertEqual(self.ask("GET", path)[0], 404, path)
            self.assertEqual(self.post(f"/api/stories/{name}/open", {})[0], 404, name)
        for path in ("/server.py", "/web/app.js", "/../server.py", "/api/stories/sample/story.md"):
            self.assertEqual(self.ask("GET", path)[0], 404, path)
        self.assertEqual(self.opened, [])


class TheStylesheetAndFonts(SiteCase):
    def web(self, name):
        with open(os.path.join(server.WEB, name), "rb") as f:
            return f.read()

    def test_the_stylesheet_is_served_as_it_is_kept(self):
        status, data = self.ask("GET", "/d47.css")
        self.assertEqual(status, 200)
        self.assertEqual(data, self.web("d47.css"))

    def test_each_font_the_stylesheet_names_is_served(self):
        named = server.stylesheet_fonts()
        self.assertEqual(len(named), 7)
        for name in sorted(named):
            status, data = self.ask("GET", f"/fonts/{name}")
            self.assertEqual(status, 200, name)
            with open(os.path.join(server.FONTS, name), "rb") as f:
                self.assertEqual(data, f.read(), name)

    def test_any_other_name_is_not_found(self):
        for name in ("..", "../server.py", "..%2Fserver.py", "..%5Cserver.py", "%2e%2e/server.py", "OFL-Saira.txt",
                     "Saira-Bold.ttf/", "missing.ttf", "", "C:%5Cwindows%5Cwin.ini"):
            self.assertEqual(self.ask("GET", f"/fonts/{name}")[0], 404, name)
        self.assertEqual(self.ask("GET", "/fonts")[0], 404)

    def test_the_page_loads_nothing_from_another_host_and_the_policy_is_as_it_was(self):
        for name in ("index.html", "style.css", "d47.css"):
            self.assertNotRegex(self.web(name).decode("utf-8"), r"https?://|@import|\bstyle=", name)
        connection = http.client.HTTPConnection("127.0.0.1", self.port, timeout=30)
        self.addCleanup(connection.close)
        connection.request("GET", "/d47.css")
        response = connection.getresponse()
        response.read()
        self.assertEqual(response.getheader("Content-Security-Policy"), "default-src 'self'; frame-ancestors 'none'")


class TheList(SiteCase):
    def test_has_each_story_and_how_far_it_is(self):
        listed = self.get("/api/stories")
        self.assertEqual((listed["folder"], listed["genres"]), (self.root, ["Whydunit"]))
        self.assertEqual(listed["stories"], [
            {"id": "sample", "title": "Sample Title", "checking": False, "error": None, "faults": 0, "missing": 8}])

    def test_counts_the_faults_that_the_storys_page_shows(self):
        fault = {"line": 7, "text": "A fault."}
        for changes, many in (({}, 0), ({"id": "another"}, 1), ({"faults": [fault]}, 1), ({"id": "another", "faults": [fault]}, 2)):
            self.tool.report = report(**changes)
            self.post("/api/stories/sample/check", {})
            page = self.get("/api/stories/sample")
            self.assertEqual(len(page["faults"]) + bool(page["wrongId"]), many)
            self.assertEqual(self.get("/api/stories")["stories"][0]["faults"], many, changes)


class TheWholeTemplate(SiteCase):
    def test_is_the_text_of_the_file_each_time_it_is_asked_for(self):
        path = os.path.join(self.above, "story-template.md")
        self.site.api.template = path
        for text in ("# <Story title>\r\n\r\n<!-- one -->\r\n", "# <Story title>\r\n\r\n<!-- two -->\r\n"):
            with open(path, "w", encoding="utf-8", newline="") as f:
                f.write(text)
            self.assertEqual(self.get("/api/template"), {"text": text})

    def test_says_when_the_file_cannot_be_read(self):
        self.site.api.template = os.path.join(self.above, "missing.md")
        status, _ = self.ask("GET", "/api/template")
        self.assertEqual(status, 404)


class NewStory(SiteCase):
    def new(self, **changes):
        return self.post("/api/stories", dict({"title": "A Title", "id": "new-one", "genre": "Whydunit"}, **changes))

    def test_is_started_by_the_program(self):
        self.assertEqual(self.new()[0], 201)
        self.assertEqual(self.tool.started, [("A Title", "new-one", "Whydunit")])
        self.assertEqual(self.get("/api/stories/new-one")["id"], "new-one")

    def test_is_refused_where_there_is_a_folder(self):
        os.mkdir(os.path.join(self.root, "empty"))
        for story in ("sample", "empty"):
            status, data = self.new(id=story)
            self.assertEqual(status, 409)
            self.assertIn(f"already a folder called \"{story}\"", json.loads(data)["error"])
        self.assertEqual(self.tool.started, [])

    def test_names_the_id_as_the_field_when_it_refuses_one(self):
        status, data = self.new(id="New")
        self.assertEqual((status, json.loads(data)["field"]), (400, "id"))
        status, data = self.new(id="sample")
        self.assertEqual((status, json.loads(data)["field"]), (409, "id"))
        self.assertNotIn("field", json.loads(self.new(title=" ")[1]))

    def test_is_refused_without_a_title_an_id_and_a_genre(self):
        for changes in ({"title": " "}, {"id": None}, {"genre": 3}, {"id": "../new"}, {"id": "New"}, {"id": "_voices"}):
            self.assertEqual(self.new(**changes)[0], 400, changes)
        self.assertEqual(self.tool.started, [])
        self.assertEqual(os.listdir(self.above), ["stories"])

    def test_starts_from_the_whole_template_unless_it_is_told_otherwise(self):
        self.assertEqual(self.new()[0], 201)
        self.assertEqual(self.new(id="two", start="template")[0], 201)
        self.assertEqual(self.tool.starts, ["template", "template"])

    def test_starts_from_the_minimal_story_when_asked(self):
        self.assertEqual(self.new(start="minimal")[0], 201)
        self.assertEqual((self.tool.started, self.tool.starts), ([("A Title", "new-one", "Whydunit")], ["minimal"]))

    def test_is_refused_from_any_other_starting_point(self):
        for start in ("whole", "", None, 3, ["minimal"]):
            self.assertEqual(self.new(start=start)[0], 400, start)
        self.assertEqual(self.tool.started, [])
        self.assertEqual(os.listdir(self.above), ["stories"])

    def test_says_why_the_program_refused(self):
        status, data = self.new(genre="Western")
        self.assertEqual((status, json.loads(data)["error"]), (400, "\"Western\" is not a genre."))


class AStorysPage(SiteCase):
    def test_has_its_faults_its_files_and_its_lines_in_order(self):
        self.tool.report = report(faults=[{"line": 7, "text": "A fault."}])
        write(self.sample, "art/cover.png")
        page = self.get("/api/stories/sample")
        self.assertEqual(page["faults"], [{"line": 7, "text": "A fault."}])
        self.assertTrue(page["needs"]["cover"])
        self.assertEqual(page["missing"], 7)
        self.assertEqual(page["needs"]["pictures"][0]["image"], "a sample door")
        self.assertEqual([(line["speaker"], line["text"]) for line in page["chapters"][0]["lines"]],
                         [("pat", "first"), ("core", "second"), ("pat", "first")])

    def test_says_when_the_id_is_not_the_folders_name(self):
        self.assertIsNone(self.get("/api/stories/sample")["wrongId"])
        self.tool.report = report(id="another")
        self.post("/api/stories/sample/check", {})
        self.assertEqual(self.get("/api/stories/sample")["wrongId"],
                         "The id in story.md is \"another\", but the story's folder is called \"sample\". Make them the same.")

    def test_leaves_an_id_that_is_no_id_to_the_check(self):
        self.tool.report = report(id="", faults=[{"line": 1, "text": "The story has no id."}])
        self.assertIsNone(self.get("/api/stories/sample")["wrongId"])

    def test_follows_a_save(self):
        self.get("/api/stories/sample")
        self.tool.report = report(title="New Title")
        self.assertEqual(self.get("/api/stories/sample")["title"], "Sample Title")
        write(self.sample, stories.DOCUMENT, "# New Title, saved")
        self.get("/api/stories/sample")
        self.assertEqual(self.get("/api/stories/sample")["title"], "New Title")

    def test_is_checked_again_without_a_save(self):
        self.get("/api/stories/sample")
        self.tool.report = report(title="Found Since")
        self.assertEqual(self.post("/api/stories/sample/check", {})[0], 200)
        self.assertEqual(self.get("/api/stories/sample")["title"], "Found Since")

    def test_says_why_it_could_not_be_checked(self):
        def fail(folder):
            raise checks.ToolError("The file is in use.")
        self.tool.read = fail
        page = self.get("/api/stories/sample")
        self.assertEqual((page["error"], page["faults"], page["needs"]), ("The file is in use.", None, None))

    def test_opens_its_document(self):
        self.assertEqual(self.post("/api/stories/sample/open", {})[0], 200)
        self.assertEqual(self.opened, [os.path.join(self.sample, "story.md")])

    def test_says_when_windows_has_no_program_for_it(self):
        def none(path):
            raise OSError(1155, "No application is associated")
        self.site.api.open_file = none
        status, data = self.post("/api/stories/sample/open", {})
        self.assertEqual(status, 409)
        self.assertIn("No application", json.loads(data)["error"])


class TheSite(SiteCase):
    def test_writes_nothing_to_a_document(self):
        path = os.path.join(self.sample, stories.DOCUMENT)
        before = os.stat(path).st_mtime_ns
        self.get("/api/stories")
        self.get("/api/stories/sample")
        self.post("/api/stories/sample/check", {})
        self.post("/api/stories/sample/open", {})
        self.assertEqual(os.stat(path).st_mtime_ns, before)
        with open(path, encoding="utf-8") as f:
            self.assertEqual(f.read(), "# Sample")

    def test_a_second_one_cannot_take_the_port(self):
        with self.assertRaises(OSError):
            server.Server(self.port)
