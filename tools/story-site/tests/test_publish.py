import base64
import hashlib
import io
import json
import os
import subprocess
import threading
import unittest
import zipfile
import zlib

from PIL import Image

import checks
import publish
import server
import stories
from tests import test_server
from tests.folders import LINE, OTHER_LINE, PICTURE, add_take, report, set_voice

STORY = "/api/stories/sample"
PUBLISH = f"{STORY}/publish"
WITHDRAW = f"{STORY}/withdraw"
BYTES = {"Content-Type": server.BYTES}

OTHER_CARD = {"format": 2, "id": "other", "number": 3, "title": "Other", "future": {"kept": [1, "two", None]}}


def png(width, height, color="red"):
    out = io.BytesIO()
    Image.new("RGB", (width, height), color).save(out, "PNG")
    return out.getvalue()


def unseal(data):
    packed = base64.b64decode(data.decode("ascii"))
    return json.loads(zlib.decompress(packed, -15).decode("utf-8"))


def arguments_of(request):
    return [request.endpoint, *request.headers, *request.fields.values()]


class PublishCase(test_server.SiteCase):
    """A story with every picture, voice and recording it needs, and a release that does not exist yet."""

    def setUp(self):
        super().setUp()
        self.add_pictures()
        homes = {"narrator": os.path.join(self.root, "_voices", "narrator"), "kex": os.path.join(self.root, "_voices", "kex"),
                 "pat": os.path.join(self.sample, "voices", "pat")}
        hashes = {name: set_voice(home, name) for name, home in homes.items()}
        add_take(self.sample, LINE, hashes["pat"])
        add_take(self.sample, OTHER_LINE, hashes["kex"])
        self.get(STORY)
        self.encoded.clear()

    def add_pictures(self, cover="red"):
        for what, size in (("cover", (1024, 1536)), ("cast/pat", (1024, 1024)), (f"lines/{PICTURE}", (1024, 1024))):
            status, data = self.ask("POST", f"{STORY}/art/{what}", png(*size, cover if what == "cover" else "green"), BYTES)
            self.assertEqual(status, 200, data)

    def plan(self):
        status, data = self.post(PUBLISH, {})
        self.assertEqual(status, 200, data)
        return json.loads(data)["plan"]

    def publish(self, expect=200):
        status, data = self.post(PUBLISH, {"confirm": self.plan()["token"]})
        self.assertEqual(status, expect, data)
        return json.loads(data)

    def index(self):
        return json.loads(self.gh.files()["index.json"])

    def put_other(self):
        """Another story already in the release, as another publish left it."""
        self.gh.make_release()
        self.gh.put("other.sealed", b"sealed")
        self.gh.put("index.json", json.dumps([OTHER_CARD]).encode("utf-8"))

    def refused(self, path=PUBLISH, body=None, status=409):
        got, data = self.post(path, {} if body is None else body)
        self.assertEqual(got, status, data)
        return json.loads(data)

    def media(self, name):
        return os.path.join(self.sample, "build", "media", name)


class WhatIsSent(PublishCase):
    def test_the_list_names_each_file_with_its_size_and_sends_nothing(self):
        plan = self.plan()
        self.assertEqual((plan["title"], plan["release"], plan["published"], plan["number"]),
                         ("Sample Title", "stories-2", False, 1))
        self.assertEqual([file["name"] for file in plan["files"]],
                         ["sample.sealed", "sample.media.zip", "sample.cover.jpg", "sample.pat.jpg", "index.json"])
        self.assertTrue(all(file["size"] > 0 for file in plan["files"]))
        self.assertEqual(self.gh.writes, [])
        self.assertEqual(self.plan()["token"], plan["token"])

    def test_the_files_and_card_are_the_ones_the_app_reads(self):
        self.assertEqual(self.publish()["published"], {"id": "sample", "number": 1})
        files = self.gh.files()
        self.assertEqual(set(files), {"index.json", "sample.sealed", "sample.media.zip", "sample.cover.jpg", "sample.pat.jpg"})
        self.assertEqual(unseal(files["sample.sealed"])["id"], "sample")
        (card,) = self.index()
        self.assertEqual(card, {
            "format": 2, "id": "sample", "title": "Sample Title", "tagline": "A tagline.", "genre": "Whydunit",
            "blurb": "A blurb.", "core": "kex", "cast": [{"id": "pat", "name": "Pat Sample", "role": "A pilot"}],
            "sealedSha256": hashlib.sha256(files["sample.sealed"]).hexdigest(),
            "mediaSha256": hashlib.sha256(files["sample.media.zip"]).hexdigest(),
            "cover": "sample.cover", "castPictures": ["sample.pat"],
            "pictureSha256": {"sample.cover": hashlib.sha256(files["sample.cover.jpg"]).hexdigest(),
                              "sample.pat": hashlib.sha256(files["sample.pat.jpg"]).hexdigest()},
            "number": 1})

    def test_the_zip_holds_what_assets_json_names_and_no_more(self):
        for name, data in (("d" * 32 + ".mp3", b"a recording the story no longer uses"),
                           ("e" * 32 + ".jpg", b"a picture the story no longer uses")):
            with open(self.media(name), "wb") as f:
                f.write(data)
        self.publish()
        with zipfile.ZipFile(io.BytesIO(self.gh.files()["sample.media.zip"])) as zipped:
            self.assertEqual(sorted(zipped.namelist()), sorted([f"{LINE}.mp3", f"{OTHER_LINE}.mp3", f"{PICTURE}.jpg"]))
            self.assertTrue(zipped.read(f"{LINE}.mp3").startswith(b"mp3 of "))

    def test_the_same_story_makes_the_same_files(self):
        first = self.plan()
        os.remove(self.media(f"{LINE}.mp3"))
        self.assertEqual(self.plan(), first)

    def test_the_release_is_made_the_first_time_and_is_not_the_latest(self):
        self.publish()
        made = [request for request in self.gh.writes if request.endpoint == "repos/dseelinger/d47/releases"]
        self.assertEqual(len(made), 1)
        self.assertEqual(made[0].fields["make_latest"], "false")
        self.assertEqual(made[0].fields["tag_name"], "stories-2")
        self.publish()
        self.assertEqual(len([r for r in self.gh.writes if r.endpoint == "repos/dseelinger/d47/releases"]), 1)

    def test_the_list_is_uploaded_last_and_only_stories_2_is_touched(self):
        self.publish()
        uploads = [r.endpoint.rsplit("name=", 1)[1] for r in self.gh.writes if "uploads.github.com" in r.endpoint]
        self.assertEqual(uploads[-1], "index.next.json")
        self.assertEqual(sorted(uploads[:-1]), ["sample.cover.jpg", "sample.media.zip", "sample.pat.jpg", "sample.sealed"])
        self.assertFalse(any("stories-1" in " ".join(arguments_of(request)) for request in self.gh.requests))

    def test_the_other_buttons_write_nothing_to_github(self):
        self.get(STORY)
        self.post(f"{STORY}/check", {})
        self.post(f"{STORY}/open", {})
        self.plan()
        self.assertEqual(self.gh.writes, [])

    def test_a_list_made_for_other_files_is_not_confirmed(self):
        plan = self.plan()
        self.add_pictures(cover="blue")
        status, data = self.post(PUBLISH, {"confirm": plan["token"]})
        answer = json.loads(data)
        self.assertEqual((status, answer["changed"], answer["plan"]["token"] != plan["token"]), (200, True, True))
        self.assertEqual(self.gh.writes, [])
        self.assertEqual(self.publish()["published"]["number"], 1)

    def test_the_mp3s_are_brought_up_to_date_first(self):
        os.remove(self.media(f"{LINE}.mp3"))
        os.utime(self.media(f"{OTHER_LINE}.mp3"), ns=(1, 1))
        self.assertEqual(self.site.api.mp3s.state(self.sample), {"left": 0, "failed": None})
        self.plan()
        self.assertEqual(sorted(os.path.basename(os.path.dirname(flac)) for flac in self.encoded), sorted([LINE, OTHER_LINE]))
        self.assertEqual(self.gh.writes, [])

    def test_an_mp3_that_cannot_be_made_is_refused_and_says_why(self):
        os.remove(self.media(f"{LINE}.mp3"))
        self.ffmpeg_fails = True
        self.assertIn("ffmpeg ended with code 1", self.refused()["error"])
        self.assertEqual(self.gh.requests, [])


class WhatChangesForAPlayer(PublishCase):
    def shape(self, *titles):
        """Checks the story as having these chapters, each with the sample's lines."""
        lines = report()["chapters"][0]["lines"]
        self.tool.report = report(chapters=[{"beat": f"B{at}", "title": title, "lines": lines} for at, title in enumerate(titles, 1)])
        self.post(f"{STORY}/check", {})

    def published_as(self, *titles):
        """Publishes the story, then puts a `.sealed` on the release that holds these chapters."""
        self.publish()
        story = json.dumps({"format": 2, "id": "sample", "title": "Sample Title", "chapters": [{"title": title} for title in titles]})
        (key,) = [key for key, (name, _) in self.gh.assets.items() if name == "sample.sealed"]
        self.gh.assets[key] = ("sample.sealed", publish.seal(story.encode("utf-8")).encode("ascii"))

    def changed(self):
        return self.plan()["chapters"]

    def test_a_first_publish_says_nothing(self):
        self.shape("One", "Two")
        self.assertEqual(self.changed(), {"changed": [], "unread": False})
        self.assertEqual(self.gh.writes, [])

    def test_the_same_chapters_and_added_chapters_say_nothing(self):
        self.shape("One", "Two")
        self.published_as("One", "Two")
        self.assertEqual(self.changed(), {"changed": [], "unread": False})
        self.shape("One", "Two", "Three")
        self.assertEqual(self.changed(), {"changed": [], "unread": False})

    def test_an_inserted_chapter_names_each_published_chapter_that_moved(self):
        self.published_as("One", "Two")
        self.shape("One", "Between", "Two")
        self.assertEqual(self.changed()["changed"], [{"number": 2, "title": "Two", "kind": "moved"}])

    def test_a_removed_or_renamed_chapter_is_gone(self):
        self.published_as("One", "Two", "Three")
        self.shape("One", "Deux", "Three")
        self.assertEqual(self.changed()["changed"], [{"number": 2, "title": "Two", "kind": "gone"}])
        self.shape("One")
        self.assertEqual([(c["number"], c["kind"]) for c in self.changed()["changed"]], [(2, "gone"), (3, "gone")])

    def test_chapters_with_one_title_are_told_apart_by_place(self):
        self.published_as("Same", "Same")
        self.shape("Same", "Other", "Same")
        self.assertEqual(self.changed()["changed"], [{"number": 2, "title": "Same", "kind": "moved"}])

    def test_a_published_story_that_cannot_be_read_says_so_and_still_publishes(self):
        self.shape("One")
        self.publish()
        (key,) = [key for key, (name, _) in self.gh.assets.items() if name == "sample.sealed"]
        self.gh.assets[key] = ("sample.sealed", b"not a story")
        self.assertEqual(self.changed(), {"changed": [], "unread": True})
        self.assertEqual(self.publish()["published"]["id"], "sample")


class WhatStopsIt(PublishCase):
    def check(self, **changes):
        self.tool.report = report(**changes)
        self.post(f"{STORY}/check", {})

    def items(self):
        """Each item of the refusal as its kind, its place and its sentence."""
        return [(item["kind"], item["place"], item["text"]) for item in self.refused()["items"]]

    def test_a_fault_a_missing_picture_and_a_missing_recording_are_each_named(self):
        self.check(faults=[{"line": 4, "text": "No such genre."}])
        os.remove(os.path.join(self.sample, "art", "cover.png"))
        os.remove(os.path.join(self.sample, "art", "cast", "pat.png"))
        os.remove(os.path.join(self.sample, "art", "lines", PICTURE + ".png"))
        os.remove(os.path.join(self.sample, "takes", LINE, "1.json"))
        said = self.refused()
        self.assertEqual(said["items"], [
            {"kind": "fault", "name": "story.md", "text": "story.md line 4: No such genre.", "place": "faults", "fault": 0},
            {"kind": "cover", "name": "Cover of the story", "text": "The cover is missing.", "place": "cover"},
            {"kind": "portrait", "name": "Pat Sample", "text": "The portrait of Pat Sample (pat) is missing.", "place": "cast/pat"},
            {"kind": "picture", "name": "Pat Sample, line 1", "text": "The picture for Pat Sample's line \"first\" is missing.",
             "place": f"lines/{PICTURE}"},
            {"kind": "recording", "name": "Pat Sample, line 1", "text": "No recording of Pat Sample: \"first\"", "place": f"line/{LINE}",
             "chapter": 1},
        ])
        self.assertEqual(said["error"], "5 things stop it being published.")
        self.assertEqual(self.gh.requests, [])

    def test_a_speaker_without_a_voice_comes_before_the_lines_that_need_it(self):
        os.remove(os.path.join(self.sample, "voices", "pat", "voice.json"))
        self.assertEqual(self.items(), [
            ("voice", "voice/pat", "Pat Sample has no voice. No line can be recorded until every speaker has one."),
            ("recording", f"line/{LINE}", "No recording of Pat Sample: \"first\""),
        ])

    def test_whatever_the_page_counts_as_missing_stops_it(self):
        self.assertEqual(self.get(STORY)["missing"], 0)
        os.remove(os.path.join(self.root, "_voices", "narrator", "voice.json"))
        self.assertEqual(self.get(STORY)["missing"], 1)
        self.assertEqual([place for _, place, _ in self.items()], ["voice/narrator"])

    def test_the_lines_that_are_not_recorded_are_an_item_each_and_one_thing_to_do(self):
        for line in (LINE, OTHER_LINE):
            os.remove(os.path.join(self.sample, "takes", line, "1.json"))
        said = self.refused()
        self.assertEqual([(item["kind"], item["place"], item["name"]) for item in said["items"]],
                         [("recording", f"line/{LINE}", "Pat Sample, line 1"), ("recording", f"line/{OTHER_LINE}", "Core (kex), line 2")])
        self.assertEqual(said["error"], "1 thing stops it being published.")

    def test_a_missing_picture_that_lines_share_names_the_first_and_how_many_more(self):
        os.remove(os.path.join(self.sample, "art", "lines", PICTURE + ".png"))
        for shared, more in ((1, " and 1 more line"), (2, " and 2 more lines")):
            lines = [{"id": LINE, "speaker": "pat", "text": "first", "picture": PICTURE}]
            lines += [{"id": str(n) * 32, "speaker": "core", "text": f"shared {n}", "picture": PICTURE} for n in range(shared)]
            self.check(chapters=[{"beat": "B1", "title": "C1", "lines": [*lines, lines[0]]}])
            found = next(item for item in self.refused()["items"] if item["kind"] == "picture")
            self.assertEqual((found["name"], found["text"], found["place"]), (
                f"Pat Sample, line 1{more}", f"The picture for Pat Sample's line \"first\"{more} is missing.", f"lines/{PICTURE}"))

    def test_an_mp3_that_is_missing_or_not_of_the_recording_in_use_names_the_speaker_and_the_line(self):
        self.site.api.mp3s.finish = lambda folder: None
        os.utime(self.media(f"{LINE}.mp3"), ns=(1, 1))
        os.remove(self.media(f"{OTHER_LINE}.mp3"))
        self.assertEqual(self.items(), [
            ("mp3", f"line/{OTHER_LINE}", "The MP3 of Core (kex)'s line \"second\" is not there."),
            ("mp3", f"line/{LINE}", "The MP3 of Pat Sample's line \"first\" is not made from the recording in use."),
        ])

    def test_a_built_file_that_is_missing_leads_to_what_it_is_made_from(self):
        build = os.path.join(self.sample, "build")
        for name in ("cover.jpg", os.path.join("cast", "pat.jpg"), os.path.join("media", f"{PICTURE}.jpg")):
            os.remove(os.path.join(build, name))
        library, lines = self.stories, stories.speakers(self.tool.report)
        with self.assertRaises(publish.Refused) as refusal:
            publish.build(self.sample, os.path.join(self.above, "work"), self.tool.report,
                          library.lines(self.sample, lines, self.tool.report["assets"]))
        self.assertEqual([(item["kind"], item["place"]) for item in refusal.exception.items],
                         [("file", f"lines/{PICTURE}"), ("file", "cover"), ("file", "cast/pat")])

    def test_a_check_that_failed_has_no_place(self):
        def fail(folder):
            raise checks.ToolError("The file is in use.")
        self.tool.read = fail
        self.post(f"{STORY}/check", {})
        self.assertEqual(self.items(), [("check", None, "story.md could not be checked: The file is in use.")])

    def test_an_id_that_is_not_the_folders_name_is_refused_in_the_words_of_the_storys_page(self):
        self.check(id="another")
        self.assertEqual(self.items(), [("id", "faults", self.get(STORY)["wrongId"])])
        self.assertIn("Make them the same.", self.get(STORY)["wrongId"])
        self.assertEqual(self.gh.requests, [])

    def test_the_faults_are_in_the_order_of_the_storys_page_where_a_wrong_id_is_first(self):
        self.check(id="another", faults=[{"line": 4, "text": "One."}, {"line": 9, "text": "Two."}])
        self.assertEqual([(item["kind"], item["fault"]) for item in self.refused()["items"]], [("id", 0), ("fault", 1), ("fault", 2)])

    def test_a_story_being_checked_recorded_or_given_its_mp3s_is_refused_and_says_so(self):
        api = self.site.api
        api.studio.recording = lambda folder: {"status": "Recording."}
        self.assertIn("recorded", self.refused()["error"])
        api.studio.recording = lambda folder: {"status": None}
        api.mp3s.is_running = lambda story: True
        self.assertIn("MP3s", self.refused()["error"])
        api.mp3s.is_running = lambda story: False
        api.checks = checks.Checks(self.tool.read, start=lambda work: None)
        self.assertIn("being checked", self.refused()["error"])
        self.assertEqual(self.gh.requests, [])

    def test_a_story_that_has_not_been_built_is_refused(self):
        os.remove(os.path.join(self.sample, "build", "story.json"))
        self.assertEqual(self.items(), [("check", None, "The story has not been built yet. Check it again.")])


class TheList(PublishCase):
    def test_every_other_card_is_kept_as_it_was_and_the_story_is_numbered_after_them(self):
        self.put_other()
        self.publish()
        self.assertEqual([card["id"] for card in self.index()], ["other", "sample"])
        self.assertEqual(self.index()[0], OTHER_CARD)
        self.assertEqual(self.index()[1]["number"], 4)

    def test_publishing_again_replaces_the_files_and_keeps_the_number(self):
        self.put_other()
        self.publish()
        self.add_pictures(cover="blue")
        again = self.plan()
        self.assertEqual((again["published"], again["number"]), (True, 4))
        self.assertEqual(self.publish()["published"]["number"], 4)
        self.assertEqual([card["id"] for card in self.index()], ["other", "sample"])
        self.assertEqual(self.index()[0], OTHER_CARD)
        self.assertEqual([name for name, _ in self.gh.assets.values()].count("sample.cover.jpg"), 1)
        self.assertEqual(self.get(STORY)["published"], 4)

    def test_a_release_that_exists_with_no_readable_list_is_not_made_a_new_one(self):
        def other_files_only():
            self.gh.put("other.sealed", b"x")

        def list_is_not_json():
            other_files_only()
            self.gh.put("index.json", b"not json")

        def list_is_not_a_list():
            other_files_only()
            self.gh.put("index.json", b'{"id": "other"}')

        def list_cannot_be_downloaded():
            other_files_only()
            self.gh.put("index.json", b"[]")
            self.gh.refuse_download = True

        for break_it in (other_files_only, list_is_not_json, list_is_not_a_list, list_cannot_be_downloaded):
            self.gh.assets.clear()
            self.gh.make_release()
            self.gh.refuse_download = False
            self.gh.requests.clear()
            break_it()
            self.refused(status=502)
            self.assertEqual(self.gh.writes, [], break_it.__name__)

    def test_a_release_that_cannot_be_read_is_refused(self):
        self.gh.api = lambda *arguments: subprocess.CompletedProcess(arguments, 1, b"", b"gh: Bad credentials (HTTP 401)")
        self.assertIn("Bad credentials", self.refused(status=502)["error"])

    def test_a_release_with_only_this_storys_files_and_no_list_is_finished(self):
        self.gh.make_release()
        self.gh.put("sample.sealed", b"left by a press that failed")
        self.publish()
        self.assertEqual([card["id"] for card in self.index()], ["sample"])
        self.assertNotEqual(self.gh.files()["sample.sealed"], b"left by a press that failed")

    def test_a_failed_upload_names_its_file_and_pressing_again_finishes(self):
        self.gh.refuse_upload["sample.media.zip"] = "Server Error"
        said = self.publish(expect=502)["error"]
        self.assertIn("sample.media.zip", said)
        self.assertIn("Press Publish again", said)
        self.assertNotIn("index.json", self.gh.files())
        self.gh.refuse_upload.clear()
        self.assertEqual(self.publish()["published"]["number"], 1)
        self.assertEqual(sorted(name for name, _ in self.gh.assets.values()),
                         ["index.json", "sample.cover.jpg", "sample.media.zip", "sample.pat.jpg", "sample.sealed"])

    def test_a_list_that_lost_a_story_after_the_upload_is_not_called_published(self):
        self.put_other()

        def lose(name):
            if name == "index.next.json":
                for id_, (found, data) in list(self.gh.assets.items()):
                    if found == "index.next.json":
                        self.gh.assets[id_] = (found, json.dumps([json.loads(data)[-1]]).encode("utf-8"))

        self.gh.after_upload = lose
        self.assertIn("missing", self.publish(expect=502)["error"])


class AFailedSwapOfTheList(PublishCase):
    """Each of the three calls that put the new list in place of the old can fail, and pressing again finishes."""

    def finishes(self):
        self.assertEqual(self.publish()["published"]["number"], 4)
        self.assertEqual(self.index()[0], OTHER_CARD)
        self.assertEqual(sorted(name for name, _ in self.gh.assets.values()).count("index.json"), 1)
        self.assertNotIn("index.next.json", self.gh.files())

    def test_the_upload_of_the_new_list_fails(self):
        self.put_other()
        self.gh.refuse_upload["index.next.json"] = "Server Error"
        self.assertIn("Press the button again", self.publish(expect=502)["error"])
        self.assertEqual(json.loads(self.gh.files()["index.json"]), [OTHER_CARD])
        self.gh.refuse_upload.clear()
        self.finishes()

    def test_the_delete_of_the_old_list_fails(self):
        self.put_other()
        self.gh.refuse_delete = {"index.json"}
        self.assertIn("could not be deleted", self.publish(expect=502)["error"])
        self.gh.refuse_delete = set()
        self.finishes()

    def test_the_rename_of_the_new_list_fails_and_the_new_list_is_read_meanwhile(self):
        self.put_other()
        self.gh.refuse_rename = True
        self.assertIn("could not be renamed", self.publish(expect=502)["error"])
        self.assertEqual([card["id"] for card in json.loads(self.gh.files()["index.next.json"])], ["other", "sample"])
        self.assertNotIn("index.json", self.gh.files())
        self.gh.refuse_rename = False
        self.finishes()

    def test_a_withdraw_that_fails_part_way_is_finished_by_pressing_again(self):
        self.put_other()
        self.publish()
        self.gh.refuse_rename = True
        self.assertEqual(self.post(WITHDRAW, {"confirm": True})[0], 502)
        self.gh.refuse_rename = False
        self.assertEqual(self.post(WITHDRAW, {"confirm": True})[0], 200)
        self.assertEqual(self.index(), [OTHER_CARD])


class OneAtATime(PublishCase):
    def test_a_confirmation_is_good_for_one_send(self):
        token = self.plan()["token"]
        self.assertEqual(self.post(PUBLISH, {"confirm": token})[0], 200)
        sent = len(self.gh.writes)
        status, data = self.post(PUBLISH, {"confirm": token})
        self.assertEqual((status, json.loads(data)["changed"]), (200, True))
        self.assertEqual(len(self.gh.writes), sent)

    def test_a_second_press_while_one_runs_does_nothing(self):
        token = self.plan()["token"]
        inside, go = threading.Event(), threading.Event()

        def hold(name):
            if name == "sample.sealed":
                inside.set()
                self.assertTrue(go.wait(30))

        self.gh.after_upload = hold
        first = []
        pressed = threading.Thread(target=lambda: first.append(self.post(PUBLISH, {"confirm": token})))
        pressed.start()
        self.assertTrue(inside.wait(30))
        self.assertTrue(self.get(STORY)["publishing"])
        for path, body in ((PUBLISH, {"confirm": token}), (PUBLISH, {}), (WITHDRAW, {"confirm": True})):
            self.assertIn("running", self.refused(path, body)["error"])
        go.set()
        pressed.join(30)
        self.assertEqual(first[0][0], 200)
        sent = [r for r in self.gh.writes if r.endpoint.endswith("name=sample.sealed")]
        self.assertEqual((len(sent), self.get(STORY)["publishing"]), (1, False))


class Withdrawing(PublishCase):
    def test_asks_then_takes_the_card_off_and_leaves_the_files(self):
        self.put_other()
        self.publish()
        before = dict(self.gh.files())
        self.assertEqual(self.post(WITHDRAW, {})[0], 400)
        self.assertEqual(self.post(WITHDRAW, {"confirm": "yes"})[0], 400)
        self.assertEqual([card["id"] for card in self.index()], ["other", "sample"])
        self.assertEqual(self.refused(WITHDRAW, {"confirm": True}, status=200), {"withdrawn": "sample"})
        self.assertEqual(self.index(), [OTHER_CARD])
        self.assertEqual({name: data for name, data in self.gh.files().items() if name != "index.json"},
                         {name: data for name, data in before.items() if name != "index.json"})
        self.assertIsNone(self.get(STORY)["published"])
        self.assertEqual(self.publish()["published"]["number"], 4)

    def test_a_story_that_is_not_published_is_refused(self):
        self.put_other()
        self.assertEqual(self.refused(WITHDRAW, {"confirm": True})["items"], [
            {"kind": "list", "name": "stories-2", "text": "The story is not in the list of the release.", "place": None}])
        self.assertEqual(self.gh.writes, [])


class TheAddressesAreChecked(PublishCase):
    def test_the_requests_of_another_site_or_in_another_form_are_refused(self):
        for path in (PUBLISH, WITHDRAW):
            self.assertEqual(self.post(path, {"confirm": True}, host="example.com")[0], 403)
            self.assertEqual(self.ask("POST", path, {"confirm": True},
                                      {"Content-Type": "application/json", "Origin": "http://example.com"})[0], 403)
            self.assertEqual(self.ask("POST", path, b"{}", {"Content-Type": "text/plain"})[0], 415)
            self.assertEqual(self.ask("POST", path, b"{}", BYTES)[0], 415)
            self.assertEqual(self.ask("GET", path)[0], 404)
        self.assertEqual(self.ask("POST", "/api/stories/nothing/publish", b"{}", {"Content-Type": "application/json"})[0], 404)
        self.assertEqual(self.gh.requests, [])


class ANewSiteLearnsWhatIsPublished(PublishCase):
    def test_reads_the_list_once_without_writing(self):
        self.put_other()
        self.gh.put("index.json", json.dumps([OTHER_CARD, {"id": "sample", "number": 9}]).encode("utf-8"))
        self.gh.assets = {id_: kept for id_, kept in self.gh.assets.items() if kept[1] != json.dumps([OTHER_CARD]).encode("utf-8")}
        publisher = publish.Publisher(self.gh, os.path.join(self.root, "_site", "elsewhere"))
        publisher.look("sample").join(10)
        self.assertIsNone(publisher.look("sample"))
        self.assertEqual(publisher.number("sample"), 9)
        self.assertEqual((self.gh.writes, len(self.gh.requests)), ([], 2))


class Merging(unittest.TestCase):
    def test_a_card_is_added_or_replaced_in_place(self):
        a, b = {"id": "a", "number": 1, "x": [1]}, {"id": "b", "number": 5}
        self.assertEqual(publish.merge([a, b], {"id": "c"}), [a, b, {"id": "c", "number": 6}])
        self.assertEqual(publish.merge([a, b], {"id": "a", "title": "new"}), [{"id": "a", "title": "new", "number": 1}, b])
        self.assertEqual(publish.merge([], {"id": "a"}), [{"id": "a", "number": 1}])
        self.assertEqual(publish.merge(["odd", {"id": "a"}], {"id": "a"}), ["odd", {"id": "a", "number": 1}])

    def test_a_story_is_left_out(self):
        self.assertEqual(publish.without([{"id": "a"}, "odd", {"id": "b"}], "a"), ["odd", {"id": "b"}])

    def test_the_sealed_text_unseals(self):
        self.assertEqual(unseal(publish.seal(b'{"id": "a"}').encode("ascii")), {"id": "a"})


if __name__ == "__main__":
    unittest.main()
