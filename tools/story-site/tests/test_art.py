import io
import json
import os
import shutil

from PIL import Image

import checks
import server
import stories
from tests import test_server
from tests.folders import PICTURE, report, write


class Pictures(test_server.SiteCase):
    BYTES = {"Content-Type": server.BYTES}

    def picture(self, width, height):
        out = io.BytesIO()
        Image.new("RGB", (width, height), "red").save(out, "PNG")
        return out.getvalue()

    def add(self, what, width, height, story="sample"):
        return self.ask("POST", f"/api/stories/{story}/art/{what}", self.picture(width, height), self.BYTES)

    def art(self):
        return os.path.join(self.sample, "art")

    def test_each_place_takes_a_picture_and_shows_it(self):
        self.assertEqual(self.add("cover", 1024, 1536)[0], 200)
        self.assertEqual(self.add("cast/pat", 1024, 1024)[0], 200)
        status, data = self.add(f"lines/{PICTURE}", 1100, 1100)
        self.assertEqual(status, 200)
        page = json.loads(data)
        needs = page["needs"]
        self.assertTrue(needs["cover"] and needs["portraits"][0]["there"] and needs["pictures"][0]["there"])
        self.assertEqual(page["missing"], 5)
        for what, size in (("cover", (1024, 1536)), ("cast/pat", (1024, 1024)), (f"lines/{PICTURE}", (1024, 1024))):
            status, jpeg = self.ask("GET", f"/api/stories/sample/art/{what}")
            self.assertEqual(status, 200)
            with Image.open(io.BytesIO(jpeg)) as image:
                self.assertEqual((image.format, image.size), ("JPEG", size))

    def test_a_picture_of_the_wrong_shape_is_refused_with_its_size(self):
        status, data = self.add("cast/pat", 1000, 1200)
        self.assertEqual(status, 400)
        self.assertIn("1000 by 1200 pixels", json.loads(data)["error"])
        self.assertFalse(os.path.exists(self.art()))

    def test_the_narrator_the_core_and_strangers_have_no_place(self):
        for what in ("cast/narrator", "cast/core", "cast/kex", "lines/" + "f" * 32, "cast/..", "cast/a%2Fb"):
            self.assertEqual(self.add(what, 1024, 1024)[0], 404, what)
        self.assertEqual(self.add("cast/pat", 1024, 1024, story="missing")[0], 404)
        self.assertFalse(os.path.exists(self.art()))

    def test_only_a_body_of_bytes_is_taken(self):
        for kind in ("application/json", "image/png", "text/plain"):
            status, _ = self.ask("POST", "/api/stories/sample/art/cast/pat", self.picture(1024, 1024), {"Content-Type": kind})
            self.assertEqual(status, 415, kind)
        self.assertFalse(os.path.exists(self.art()))

    def test_a_picture_may_be_longer_than_a_json_body_but_not_without_limit(self):
        out = io.BytesIO()
        Image.frombytes("RGB", (1024, 1024), os.urandom(3 * 1024 * 1024)).save(out, "PNG")
        self.assertGreater(len(out.getvalue()), server.MOST_JSON)
        self.assertEqual(self.ask("POST", "/api/stories/sample/art/cast/pat", out.getvalue(), self.BYTES)[0], 200)
        too_long = {"Content-Type": server.BYTES, "Content-Length": str(server.MOST_PICTURE + 1)}
        self.assertEqual(self.ask("POST", "/api/stories/sample/art/cast/pat", b"", too_long)[0], 413)
        self.assertEqual(self.ask("POST", "/api/stories/sample/open", b"", {"Content-Type": server.BYTES})[0], 415)

    def test_a_site_from_another_origin_cannot_add_one(self):
        status, _ = self.ask("POST", "/api/stories/sample/art/cast/pat", self.picture(1024, 1024),
                             dict(self.BYTES, Origin="http://example.com"))
        self.assertEqual(status, 403)
        self.assertFalse(os.path.exists(self.art()))

    def test_a_story_not_checked_yet_takes_none(self):
        def fail(folder):
            raise checks.ToolError("The file is in use.")
        self.tool.read = fail
        self.assertEqual(self.add("cast/pat", 1024, 1024)[0], 409)

    def test_the_page_makes_the_jpegs_again_when_build_is_gone(self):
        self.add("cast/pat", 1024, 1024)
        shutil.rmtree(os.path.join(self.sample, "build"))
        self.get("/api/stories/sample")
        self.assertTrue(os.path.isfile(os.path.join(self.sample, "build", "cast", "pat.jpg")))

    def test_editing_a_line_keeps_its_picture(self):
        self.add(f"lines/{PICTURE}", 1024, 1024)
        self.tool.report = report(title="Edited")
        write(self.sample, stories.DOCUMENT, "# edited")
        self.get("/api/stories/sample")
        self.assertTrue(self.get("/api/stories/sample")["needs"]["pictures"][0]["there"])

    def test_a_changed_picture_id_asks_for_a_new_one(self):
        self.add(f"lines/{PICTURE}", 1024, 1024)
        other = "d" * 32
        changed = report()
        changed["assets"]["pictures"] = [{"id": other, "image": "a different door", "lines": []}]
        self.tool.report = changed
        write(self.sample, stories.DOCUMENT, "# changed")
        self.get("/api/stories/sample")
        self.assertFalse(self.get("/api/stories/sample")["needs"]["pictures"][0]["there"])
