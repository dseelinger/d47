import hashlib
import io
import json
import os
import threading

from PIL import Image

import flux
import server
import stories
import studio
from tests.fake_nar import ELITE
from tests.folders import LINE, PICTURE, report, write
from tests.test_voices import BYTES, PAT, VoiceCase

ART = "/api/stories/sample/art"
BASES = "/api/stories/sample/bases"
LINE_PICTURE = f"lines/{PICTURE}"


def png(width, height, color="red"):
    out = io.BytesIO()
    Image.new("RGB", (width, height), color).save(out, "PNG")
    return out.getvalue()


class PictureCase(VoiceCase):
    """A site on a PC with FLUX 3 klein installed, and a story with a cast of three."""

    def setUp(self):
        super().setUp()
        self.studio.flux = os.path.join(self.above, "flux")
        write(self.studio.flux, "installed.json", json.dumps(flux.pins()))
        cast = [{"id": "pat", "name": "Pat Sample"}, {"id": "kit", "name": "Kit Sample"}, {"id": "ash", "name": "Ash Sample"}]
        self.tool.report = report(cast=cast, assets=dict(report()["assets"], portraits=cast))

    def place(self, route):
        return self.get("/api/stories/sample")["drawings"]["places"][route]

    def ask_for(self, route, prompt="a sample prompt", cast=(), bases=()):
        self.send(f"{ART}/{route}/make", {"prompt": prompt, "cast": list(cast), "bases": list(bases)})

    def make(self, route, prompt="a sample prompt", cast=(), bases=()):
        """Three pictures for the place."""
        self.ask_for(route, prompt, cast, bases)
        self.wait(lambda: self.place(route)["making"] is None)

    def add_portrait(self, member, size=1024, color="red"):
        data = png(size, size, color)
        self.assertEqual(self.ask("POST", f"{ART}/cast/{member}", data, BYTES)[0], 200)
        return data

    def ship_commander(self):
        """Puts the portrait of the Commander where this checkout of d47 has it, in white."""
        self.site.api.commander = os.path.join(self.above, "commander.jpg")
        data = png(512, 512, "white")
        with open(self.site.api.commander, "wb") as f:
            f.write(data)
        return data

    def offered(self):
        """Who the page offers for a picture."""
        return self.get("/api/stories/sample")["drawings"]["cast"]

    def colors(self, shown):
        """The color of each portrait the model was shown, each of them the size of a portrait."""
        colors = []
        for data in shown:
            with Image.open(io.BytesIO(data)) as image:
                self.assertEqual(image.size, (1024, 1024))
                colors.append(image.getpixel((5, 5)))
        return colors

    def refusal(self, route, body, action="make"):
        status, data = self.post(f"{ART}/{route}/{action}", body)
        return status, json.loads(data)["error"]

    def art(self, *parts):
        return os.path.join(self.sample, "art", *parts)


class PicturesMadeHere(PictureCase):
    def test_are_three_in_the_size_of_their_place_and_none_is_the_storys(self):
        for route, size in (("cover", (1024, 1536)), ("cast/pat", (1024, 1024)), (LINE_PICTURE, (1024, 1024))):
            self.make(route)
            self.assertEqual([(made["n"], made["used"]) for made in self.place(route)["candidates"]],
                             [(3, False), (2, False), (1, False)])
            status, data = self.ask("GET", f"{ART}/{route}/candidates/2")
            self.assertEqual(status, 200)
            with Image.open(io.BytesIO(data)) as image:
                self.assertEqual((image.format, image.size), ("PNG", size))
        needs = self.get("/api/stories/sample")["needs"]
        self.assertFalse(needs["cover"] or needs["portraits"][0]["there"] or needs["pictures"][0]["there"])

    def test_are_kept_with_what_they_were_made_from(self):
        portrait = self.add_portrait("pat")
        self.make(LINE_PICTURE, "the woman from the first reference image", ["pat"])
        folder = self.art("candidates", "lines", PICTURE)
        self.assertEqual(sorted(os.listdir(folder)), ["1.json", "1.png", "2.json", "2.png", "3.json", "3.png"])
        with open(os.path.join(folder, "2.json"), encoding="utf-8") as f:
            record = json.load(f)
        self.assertEqual({name: record[name] for name in ("prompt", "portraits", "seed", "steps", "model", "size")}, {
            "prompt": "the woman from the first reference image",
            "portraits": [{"cast": "pat", "sha256": hashlib.sha256(portrait).hexdigest()}],
            "seed": 2, "steps": 16, "model": flux.revision(), "size": [1024, 1024]})
        self.assertIn(flux.REVISION, record["model"])

    def test_are_not_made_until_they_are_asked_for(self):
        self.add_portrait("pat")
        self.get("/api/stories/sample")
        self.assertEqual(self.nar.commands, [])
        self.assertFalse(os.path.exists(self.art("candidates")))

    def test_use_the_prompt_as_it_is_written(self):
        self.make("cover", "  a (strange:1.5) ship\n\nand a moon ")
        self.assertEqual(self.nar.painter.prompts, ["  a (strange:1.5) ship\n\nand a moon "])

    def test_show_the_model_the_chosen_portraits_in_the_order_of_the_page(self):
        for member, size, color in (("pat", 1024, "red"), ("kit", 2048, "lime"), ("ash", 1024, "blue")):
            self.add_portrait(member, size, color)
        self.make("cover", cast=["ash", "kit"])
        self.make("cover")
        shown, none = self.nar.painter.portraits
        self.assertEqual((self.colors(shown), none), ([(0, 255, 0), (0, 0, 255)], []))

    def test_take_at_most_two_cast_members_who_have_a_portrait(self):
        for member in ("pat", "kit", "ash"):
            self.assertEqual(self.refusal("cover", {"prompt": "x", "cast": [member]}),
                             (400, "A chosen cast member has no portrait."))
            self.add_portrait(member)
        self.assertEqual(self.refusal("cover", {"prompt": "x", "cast": ["pat", "kit", "ash"]}),
                         (400, "At most 2 cast members can be chosen for a picture."))
        for cast in ("pat", [3], ["stranger"], ["../pat"], None):
            self.assertEqual(self.refusal("cover", {"prompt": "x", "cast": cast})[0], 400, cast)
        self.assertEqual(self.nar.commands, [])

    def test_can_show_the_commander_in_the_portrait_d47_ships(self):
        portrait = self.ship_commander()
        self.add_portrait("pat", color="blue")
        self.add_portrait("kit")
        self.assertEqual([member["id"] for member in self.offered()], ["cmdr", "pat", "kit"])
        self.assertEqual(self.offered()[0]["name"], "Commander")
        self.make("cover", cast=["pat", "cmdr"])
        self.assertEqual(self.colors(self.nar.painter.portraits[0]), [(255, 255, 255), (0, 0, 255)])
        self.assertEqual(self.place("cover")["cast"], ["cmdr", "pat"])
        with open(self.art("candidates", "cover", "1.json"), encoding="utf-8") as f:
            self.assertEqual(json.load(f)["portraits"][0], {"cast": "cmdr", "sha256": hashlib.sha256(portrait).hexdigest()})
        self.assertEqual(self.refusal("cover", {"prompt": "x", "cast": ["cmdr", "pat", "kit"]}),
                         (400, "At most 2 cast members can be chosen for a picture."))

    def test_cannot_show_the_commander_without_that_portrait(self):
        self.site.api.commander = os.path.join(self.above, "commander.jpg")
        self.assertEqual(self.offered(), [])
        self.assertEqual(self.refusal("cover", {"prompt": "x", "cast": ["cmdr"]}),
                         (400, "The Commander has no portrait in this checkout of d47."))

    def test_take_a_prompt(self):
        for prompt in (None, "", " \n", 3, "x" * (studio.MOST_TEXT + 1)):
            self.assertEqual(self.refusal("cover", {"prompt": prompt})[0], 400)

    def test_show_as_each_is_finished(self):
        self.nar.step = threading.Semaphore(1)
        self.ask_for("cover")
        self.wait(lambda: self.place("cover")["candidates"])
        place = self.place("cover")
        self.assertEqual(([made["n"] for made in place["candidates"]], place["making"]), ([1], "1 of 3 pictures made."))
        self.assertEqual((place["made"], place["asked"], place["counting"]), (1, 3, True))
        self.nar.step.release(2)
        self.wait(lambda: self.place("cover")["making"] is None)
        place = self.place("cover")
        self.assertEqual((place["made"], place["asked"], place["counting"]), (None, None, False))
        self.assertEqual(len(self.place("cover")["candidates"]), 3)

    def test_leave_nothing_behind_in_the_sites_own_folder(self):
        self.add_portrait("pat")
        self.make("cover", cast=["pat"])
        self.assertEqual(os.listdir(os.path.join(self.root, "_site", "pictures")), [])

    def test_have_no_place_the_story_does_not_have(self):
        self.ship_commander()
        for route in ("cast/narrator", "cast/cmdr", "cast/stranger", "lines/" + "f" * 32, "cast/.."):
            for action in ("make", "make/cancel", "use"):
                self.assertEqual(self.post(f"{ART}/{route}/{action}", {"prompt": "x", "candidate": 1})[0], 404, route)
            self.assertEqual(self.ask("GET", f"{ART}/{route}/candidates/1")[0], 404, route)
        self.assertEqual(self.ask("GET", f"{ART}/cover/candidates/1")[0], 404)
        self.assertFalse(os.path.exists(self.art()))

    def test_are_not_made_for_another_site(self):
        status, _ = self.ask("POST", f"{ART}/cover/make", json.dumps({"prompt": "x"}).encode(),
                             {"Content-Type": server.JSON, "Origin": "http://example.com"})
        self.assertEqual(status, 403)
        self.assertEqual(self.ask("POST", f"{ART}/cover/make", b"{}", BYTES)[0], 415)


class BaseImages(PictureCase):
    def add(self, data):
        status, said = self.ask("POST", BASES, data, BYTES)
        self.assertEqual(status, 200, said)
        return json.loads(said)["id"]

    def bases(self):
        return self.get("/api/stories/sample")["drawings"]["bases"]

    def test_are_kept_as_they_were_added_for_every_picture_of_the_story(self):
        data = png(300, 100)
        added = self.add(data)
        self.assertEqual(added, hashlib.sha256(data).hexdigest())
        self.assertEqual(self.add(data), added)
        self.assertEqual(self.bases(), [added])
        self.assertEqual(self.ask("GET", f"{BASES}/{added}"), (200, data))
        self.assertEqual(os.listdir(self.art("bases")), [f"{added}.png"])

    def test_are_shown_to_the_model_after_the_portraits_in_their_own_shape(self):
        self.add_portrait("pat", color="blue")
        wide, tall = self.add(png(3000, 1000, "lime")), self.add(png(100, 200, "white"))
        self.make("cover", cast=["pat"], bases=[tall, wide])
        shown = []
        for data in self.nar.painter.portraits[0]:
            with Image.open(io.BytesIO(data)) as image:
                shown.append((image.getpixel((5, 5)), image.size))
        self.assertEqual(shown, [((0, 0, 255), (1024, 1024)), ((255, 255, 255), (720, 1456)), ((0, 255, 0), (1776, 592))])
        with open(self.art("candidates", "cover", "1.json"), encoding="utf-8") as f:
            self.assertEqual(json.load(f)["bases"], [tall, wide])

    def test_start_as_they_were_last_used_there(self):
        first, second = self.add(png(100, 100)), self.add(png(100, 100, "blue"))
        self.make("cover", bases=[second, first])
        self.assertEqual((self.place("cover")["bases"], self.place(LINE_PICTURE)["bases"]), ([second, first], []))
        self.send(f"{BASES}/{second}/remove", {})
        self.assertEqual((self.bases(), self.place("cover")["bases"]), ([first], [first]))

    def test_start_empty_after_pictures_whose_record_names_none(self):
        self.make("cover")
        path = self.art("candidates", "cover", "3.json")
        with open(path, encoding="utf-8") as f:
            record = json.load(f)
        del record["bases"]
        write(self.sample, "art/candidates/cover/3.json", json.dumps(record))
        self.assertEqual(self.place("cover")["bases"], [])

    def test_can_be_a_picture_made_here(self):
        self.make("cover")
        self.add(self.ask("GET", f"{ART}/cover/candidates/2")[1])
        self.assertEqual([(made["n"], made["base"]) for made in self.place("cover")["candidates"]],
                         [(3, False), (2, True), (1, False)])

    def test_are_at_most_three_with_the_portraits(self):
        self.add_portrait("pat")
        four = [self.add(png(100, 100, color)) for color in ("red", "lime", "blue", "white")]
        for cast, chosen in (([], four), (["pat"], four[:3])):
            self.assertEqual(self.refusal("cover", {"prompt": "x", "cast": cast, "bases": chosen}),
                             (400, "At most 3 cast members and base images can be chosen for a picture."))
        for chosen in ("x", [3], None, ["f" * 64], ["../cover"]):
            self.assertEqual(self.refusal("cover", {"prompt": "x", "bases": chosen})[0], 400, chosen)
        self.assertEqual(self.nar.commands, [])
        self.make("cover", bases=four[:3])
        self.assertEqual(len(self.nar.painter.portraits[0]), 3)

    def test_that_cannot_be_read_or_are_too_small_are_refused(self):
        for data in (b"not a picture", png(63, 500)):
            self.assertEqual(self.ask("POST", BASES, data, BYTES)[0], 400)
        self.assertFalse(os.path.exists(self.art("bases")))

    def test_are_put_aside_when_they_are_removed(self):
        added = self.add(png(100, 100))
        self.send(f"{BASES}/{added}/remove", {})
        self.assertEqual(os.listdir(self.art("replaced")), [f"base-{added}.png"])
        self.assertEqual(self.ask("GET", f"{BASES}/{added}")[0], 404)
        self.assertEqual(self.post(f"{BASES}/{added}/remove", {})[0], 404)


class ThePromptAndTheCast(PictureCase):
    def write(self, cover=None, image="a sample door", **looks):
        """Has `story.md` say these words of the cover, the line picture and how the cast look."""
        said = self.tool.report
        members = [dict(member, looks=looks[member["id"]]) if member["id"] in looks else member
                   for member in said["assets"]["portraits"]]
        self.tool.report = dict(said, cast=members, cover=cover, assets=dict(
            said["assets"], pictures=[{"id": PICTURE, "image": image, "lines": [LINE]}]))
        write(self.sample, stories.DOCUMENT, json.dumps([cover, image, looks]))
        self.get("/api/stories/sample")

    def start(self, route="cover"):
        place = self.place(route)
        return place["prompt"].split("\n"), place["cast"]

    def test_start_as_the_words_story_md_has_or_empty(self):
        self.add_portrait("pat")
        self.assertEqual({route: self.start(route) for route in ("cover", "cast/pat", LINE_PICTURE)},
                         {"cover": ([""], []), "cast/pat": ([""], []), LINE_PICTURE: (["Photorealistic. a sample door"], [])})
        self.write(cover="two ships", pat="a red coat, beside kit")
        self.assertEqual({route: self.start(route) for route in ("cover", "cast/pat", "cast/kit")},
                         {"cover": (["Photorealistic. two ships"], []), "cast/kit": ([""], []),
                          "cast/pat": (["Photorealistic head and shoulders portrait. a red coat, beside kit"], [])})

    def test_start_with_the_first_two_named_who_have_a_portrait_in_the_order_the_model_sees_them(self):
        for member in ("pat", "kit", "ash"):
            self.add_portrait(member)
        self.write(cover="ASH SAMPLE greets kit and Pat Sample", pat="a red coat", kit="a hat")
        self.assertEqual(self.start(), ([
            "Photorealistic. ASH SAMPLE greets kit and Pat Sample", "Kit Sample is the person in the first reference image.",
            "Ash Sample is the person in the second reference image.", "Pat Sample: a red coat"], ["kit", "ash"]))

    def test_say_how_those_named_look_until_they_have_a_portrait(self):
        self.write(image="Pat and Kit's ship", pat="a red coat")
        said = self.place(LINE_PICTURE)["prompt"]
        self.assertEqual(said, "Photorealistic. Pat and Kit's ship\nPat Sample: a red coat")
        self.add_portrait("pat")
        self.assertEqual(self.start(LINE_PICTURE), (
            ["Photorealistic. Pat and Kit's ship", "Pat Sample is the person in the first reference image."], ["pat"]))

    def test_name_a_person_by_whole_words(self):
        self.add_portrait("pat")
        for words in ("a path", "patpat", "kit-pat", "pat-two", "Sample", "patsy"):
            self.write(cover=words)
            self.assertEqual(self.start()[1], [], words)
        for words in ("pat", "(PAT)", "at pat's door", "pat - alone"):
            self.write(cover=words)
            self.assertEqual(self.start()[1], ["pat"], words)

    def test_name_the_commander(self):
        self.write(cover="the Commander")
        self.assertEqual(self.start(), (["Photorealistic. the Commander"], []))
        self.ship_commander()
        self.add_portrait("pat")
        for words in ("pat and the commander", "pat and cmdr"):
            self.write(cover=words)
            self.assertEqual(self.start(), ([
                f"Photorealistic. {words}", "The Commander is the person in the first reference image.",
                "Pat Sample is the person in the second reference image."], ["cmdr", "pat"]))

    def test_start_whole_when_the_words_are_too_long_to_send(self):
        words = "x" * studio.MOST_TEXT
        self.write(cover=words)
        prompt = self.place("cover")["prompt"]
        self.assertEqual(prompt, f"Photorealistic. {words}")
        self.assertEqual(self.refusal("cover", {"prompt": prompt}), (400, "The prompt is at most 2,000 characters."))

    def test_leave_the_chosen_picture_and_recordings_when_the_words_change(self):
        self.make("cast/pat")
        self.send(f"{ART}/cast/pat/use", {"candidate": 1})
        before = self.get("/api/stories/sample")["needs"]
        self.write(cover="two ships", pat="a red coat")
        self.assertEqual(self.get("/api/stories/sample")["needs"], before)

    def test_start_as_they_were_last_used_there(self):
        self.add_portrait("pat")
        self.add_portrait("kit")
        self.make(LINE_PICTURE, "first", ["pat"])
        self.make(LINE_PICTURE, "second", ["kit", "pat"])
        self.assertEqual([self.place(LINE_PICTURE)[name] for name in ("prompt", "cast")], ["second", ["pat", "kit"]])
        self.assertEqual(self.place("cover")["prompt"], "")
        os.remove(self.art("cast", "kit.png"))
        self.assertEqual(self.place(LINE_PICTURE)["cast"], ["pat"])


class UsingAPicture(PictureCase):
    def use(self, route, n):
        self.send(f"{ART}/{route}/use", {"candidate": n})

    def used(self, route):
        return [made["n"] for made in self.place(route)["candidates"] if made["used"]]

    def test_makes_it_the_storys_and_puts_the_earlier_one_aside(self):
        for route, built in (("cover", "cover.jpg"), ("cast/pat", "cast/pat.jpg"), (LINE_PICTURE, f"media/{PICTURE}.jpg")):
            self.make(route)
            self.use(route, 2)
            self.assertEqual(self.used(route), [2])
            self.assertTrue(os.path.isfile(os.path.join(self.sample, "build", *built.split("/"))))
            self.use(route, 1)
            self.assertEqual(self.used(route), [1])
            self.assertEqual(len(self.place(route)["candidates"]), 3)
        needs = self.get("/api/stories/sample")["needs"]
        self.assertTrue(needs["cover"] and needs["portraits"][0]["there"] and needs["pictures"][0]["there"])
        self.assertEqual(len(os.listdir(self.art("replaced"))), 3)

    def test_puts_an_uploaded_picture_aside(self):
        data = self.add_portrait("pat", color="blue")
        self.make("cast/pat")
        self.use("cast/pat", 3)
        (aside,) = os.listdir(self.art("replaced"))
        with open(self.art("replaced", aside), "rb") as f:
            self.assertEqual(f.read(), data)

    def test_twice_changes_nothing(self):
        self.make("cover")
        self.use("cover", 1)
        self.use("cover", 1)
        self.assertFalse(os.path.exists(self.art("replaced")))

    def test_takes_one_that_is_there(self):
        self.make("cover")
        for n, status in ((4, 404), (0, 404), ("1", 400), (True, 400), (None, 400)):
            self.assertEqual(self.refusal("cover", {"candidate": n}, "use")[0], status, n)
        write(self.sample, "art/candidates/cover/1.png", "changed since")
        self.assertEqual(self.refusal("cover", {"candidate": 1}, "use")[0], 404)
        self.assertFalse(os.path.exists(self.art("cover.png")))


class TheQueue(PictureCase):
    def test_waits_while_elite_is_running(self):
        self.nar.running = [ELITE]
        self.ask_for("cover")
        self.assertTrue(self.nar.looked.wait(10))
        self.assertEqual(self.place("cover")["making"], "Elite Dangerous is running. The pictures wait until it closes.")
        place = self.place("cover")
        self.assertEqual((place["made"], place["asked"], place["counting"]), (0, 3, False))
        self.assertEqual(self.nar.commands, [])
        self.nar.running = []
        self.wait(lambda: self.place("cover")["making"] is None)
        self.assertEqual(len(self.place("cover")["candidates"]), 3)

    def test_carries_on_when_elite_closes_again(self):
        self.nar.step = threading.Semaphore(1)
        self.ask_for("cover")
        self.wait(lambda: self.place("cover")["candidates"])
        self.nar.running = [ELITE]
        self.nar.step.release()
        self.assertTrue(self.nar.looked.wait(10))
        self.assertEqual(len(self.place("cover")["candidates"]), 1)
        self.nar.running, self.nar.step = [], None
        self.wait(lambda: self.place("cover")["making"] is None)
        self.assertEqual((self.nar.painter.seeds, len(self.nar.painter.prompts)), ([1, 2, 3], 1))

    def test_says_how_much_gpu_memory_is_free_and_needed(self):
        self.nar.free = flux.FREE_MB - 1
        self.make("cover")
        self.assertEqual(self.place("cover")["failed"],
                         f"{flux.FREE_MB - 1:,} MB free on the GPU; making pictures needs {flux.FREE_MB:,} MB")
        self.assertEqual(self.nar.commands, [])
        self.nar.free = flux.FREE_MB
        self.make("cover")
        self.assertIsNone(self.place("cover")["failed"])

    def test_runs_one_job_at_a_time_and_says_what_the_next_waits_for(self):
        self.nar.step = threading.Semaphore(0)
        self.ask_for("cover")
        self.assertEqual(self.refusal("cover", {"prompt": "x"}), (409, "Pictures for this place are already being made."))
        self.ask_for(LINE_PICTURE)
        self.describe()
        self.add_portrait("pat")
        waiting = "Waiting for pictures of “Sample Title” to be made."
        self.assertEqual(self.place(LINE_PICTURE)["making"], waiting)
        self.assertEqual(self.speaker("pat")["making"], waiting)
        self.wait(lambda: len(self.nar.commands) == 2)
        self.assertEqual([command[command.index("--stage") + 1] for command in self.nar.commands], ["encode", "draw"])
        self.send(f"{PAT}/samples/cancel")
        self.send(f"{ART}/{LINE_PICTURE}/make/cancel")
        self.assertIsNone(self.place(LINE_PICTURE)["making"])
        self.send(f"{ART}/cover/make/cancel")
        self.wait(lambda: self.place("cover")["making"] is None)
        place = self.place("cover")
        self.assertEqual((place["candidates"], place["failed"]), ([], None))
        self.assertEqual(len(self.nar.commands), 2)

    def test_makes_pictures_after_a_speakers_samples(self):
        self.nar.step = threading.Semaphore(0)
        self.describe()
        self.ask_for("cover")
        self.assertEqual(self.place("cover")["making"], "Waiting for a speaker's samples to be made.")
        self.nar.step.release(6)
        self.wait(lambda: self.place("cover")["making"] is None)
        self.assertEqual((len(self.speaker("pat")["samples"]), len(self.place("cover")["candidates"])), (3, 3))

    def test_keeps_the_pictures_made_before_a_cancel(self):
        self.nar.step = threading.Semaphore(1)
        self.ask_for("cover")
        self.wait(lambda: self.place("cover")["candidates"])
        self.send(f"{ART}/cover/make/cancel")
        self.wait(lambda: self.place("cover")["making"] is None)
        self.assertEqual([made["n"] for made in self.place("cover")["candidates"]], [1])

    def test_says_why_the_worker_failed(self):
        self.nar.fail = "the worker exited with code 1"
        self.make("cover")
        self.assertEqual(self.place("cover")["failed"], "the worker exited with code 1")


class WithoutTheModel(PictureCase):
    def test_the_page_says_how_to_install_it_and_the_rest_works(self):
        os.remove(os.path.join(self.studio.flux, "installed.json"))
        problem = self.get("/api/stories/sample")["drawings"]["problem"]
        self.assertIn("python tools/story-site/install_flux.py", problem)
        self.assertEqual(self.refusal("cover", {"prompt": "x"}), (400, problem))
        self.add_portrait("pat")
        self.describe()
        self.wait(lambda: self.speaker("pat")["making"] is None)
        self.assertEqual(len(self.speaker("pat")["samples"]), 3)

    def test_an_install_of_another_version_is_not_used(self):
        write(self.studio.flux, "installed.json", json.dumps(dict(flux.pins(), comfy="another")))
        self.assertIn("not the version", self.get("/api/stories/sample")["drawings"]["problem"])

    def test_the_page_says_when_there_is_no_book_nar(self):
        self.site.api.studio = studio.Studio(None, os.path.join(self.root, "_site"), "book-nar is not at X.", self.studio.flux)
        self.assertEqual(self.refusal("cover", {"prompt": "x"}), (400, "book-nar is not at X."))


class AChangedImage(PictureCase):
    def test_starts_from_its_new_words_and_its_own_pictures(self):
        self.make(LINE_PICTURE, "my words")
        other = "d" * 32
        self.tool.report["assets"]["pictures"] = [{"id": other, "image": "a different door", "lines": [LINE]}]
        write(self.sample, stories.DOCUMENT, "# changed")
        self.get("/api/stories/sample")
        place = self.place(f"lines/{other}")
        self.assertEqual((place["prompt"], place["candidates"]), ("Photorealistic. a different door", []))
