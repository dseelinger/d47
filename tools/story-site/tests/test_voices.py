import http.client
import io
import json
import os
import sys
import threading
import time
import wave
from types import SimpleNamespace

import nar
import server
import stories
import studio
import voice_worker
import voices
from tests import test_server
from tests.fake_nar import ELITE, Nar
from tests.folders import LINE, OTHER_LINE, FolderCase, add_take, report, write

PAT = "/api/stories/sample/voices/pat"
NARRATOR = "/api/stories/sample/voices/narrator"
CORE = "/api/stories/sample/voices/core"
BYTES = {"Content-Type": server.BYTES}


class VoiceCase(test_server.SiteCase):
    """A site whose studio uses a stand-in for book-nar."""

    def setUp(self):
        super().setUp()
        self.nar = Nar()
        self.studio = studio.Studio(self.nar, os.path.join(self.root, "_site"))
        self.addCleanup(self.studio.close)
        self.studio.took = self.site.api.mp3s.want
        self.site.api.studio = self.studio
        self.pat = os.path.join(self.sample, "voices", "pat")
        self.narrator = os.path.join(self.root, "_voices", "narrator")

    def speaker(self, name, story="sample"):
        page = self.get(f"/api/stories/{story}")
        return next(speaker for speaker in page["voices"]["speakers"] if speaker["speaker"] == name)

    def send(self, path, body=None):
        """The answer to a change that is taken."""
        status, data = self.post(path, {} if body is None else body)
        self.assertEqual(status, 200, data)
        return json.loads(data)

    def wait(self, met):
        until = time.monotonic() + 10
        while not met():
            self.assertLess(time.monotonic(), until, "it did not happen")
            time.sleep(0.005)

    def describe(self, path=PAT):
        self.send(f"{path}/samples", {"description": "a low voice", "text": "A line to read."})

    def make(self, path=PAT):
        """Three samples of the speaker."""
        self.describe(path)
        self.wait(lambda: self.speaker(path.rsplit("/", 1)[1])["making"] is None)

    def add_story(self, name):
        write(os.path.join(self.root, name), stories.DOCUMENT, "# " + name)

    def record_line(self, line, home):
        """Gives the line a recording in the voice kept in `home`."""
        add_take(self.sample, line, voices.voice(home)["narrator_hash"])


class TheVoiceSections(VoiceCase):
    def test_are_one_for_each_speaker_and_say_which_are_shared(self):
        speakers = self.get("/api/stories/sample")["voices"]["speakers"]
        self.assertEqual([(s["speaker"], s["shared"], s["voice"], s["samples"]) for s in speakers],
                         [("narrator", True, None, []), ("core", True, None, []), ("pat", False, None, [])])

    def test_take_nothing_for_a_core_that_is_not_named(self):
        changed = report()
        changed["assets"]["voices"] = [{"speaker": "core"}]
        self.tool.report = changed
        self.assertFalse(self.speaker("core")["named"])
        self.assertEqual(self.post(f"{CORE}/samples", {"description": "x", "text": "x"})[0], 404)

    def test_say_what_is_wrong_with_book_nar_while_the_rest_works(self):
        self.make()
        self.site.api.studio = studio.Studio(None, os.path.join(self.root, "_site"), "book-nar is not at X.")
        page = self.get("/api/stories/sample")
        self.assertEqual(page["voices"]["problem"], "book-nar is not at X.")
        self.assertEqual(page["title"], "Sample Title")
        self.assertEqual(len(self.speaker("pat")["samples"]), 3)
        self.assertEqual(self.ask("GET", f"{PAT}/samples/1")[0], 200)
        for action, body in (("samples", {"description": "x", "text": "x"}), ("record", {}), ("record/cancel", {}),
                             ("use", {"seed": 1})):
            status, data = self.post(f"{PAT}/{action}", body)
            self.assertEqual((status, json.loads(data)["error"]), (400, "book-nar is not at X."), action)
        self.assertEqual(self.ask("POST", f"{PAT}/sound?name=a.wav", b"", BYTES)[0], 400)


class ASound(VoiceCase):
    def test_is_answered_in_the_part_that_is_asked_for(self):
        self.make()
        whole = self.ask("GET", f"{PAT}/samples/1")[1]
        size = len(whole)
        for wanted, status, data, place in (
                (None, 200, whole, None),
                ("bytes=0-", 206, whole, f"bytes 0-{size - 1}/{size}"),
                ("bytes=100-199", 206, whole[100:200], f"bytes 100-199/{size}"),
                (f"bytes={size - 5}-{size + 100}", 206, whole[-5:], f"bytes {size - 5}-{size - 1}/{size}"),
                (f"bytes={size}-", 416, b"", f"bytes */{size}"),
                (f"bytes={size + 9}-", 416, b"", f"bytes */{size}"),
                ("bytes=9-3", 200, whole, None), ("bytes=-5", 200, whole, None), ("bytes=0-1,4-5", 200, whole, None)):
            connection = http.client.HTTPConnection("127.0.0.1", self.port, timeout=30)
            self.addCleanup(connection.close)
            connection.request("GET", f"{PAT}/samples/1", headers={"Range": wanted} if wanted else {})
            response = connection.getresponse()
            self.assertEqual((response.status, response.read(), response.getheader("Content-Range"),
                              response.getheader("Accept-Ranges")), (status, data, place, "bytes"), wanted)


class SamplesFromADescription(VoiceCase):
    def test_are_three_that_play_and_none_is_the_voice(self):
        self.make()
        speaker = self.speaker("pat")
        self.assertEqual([(s["seed"], s["description"], s["text"], s["used"]) for s in speaker["samples"]],
                         [(seed, "a low voice", "A line to read.", False) for seed in (3, 2, 1)])
        self.assertIsNone(speaker["voice"])
        status, data = self.ask("GET", f"{PAT}/samples/2")
        self.assertEqual(status, 200)
        with wave.open(io.BytesIO(data)) as opened:
            self.assertEqual((opened.getnchannels(), opened.getsampwidth(), opened.getframerate()), (1, 2, 24000))
        self.make()
        self.assertEqual([s["seed"] for s in self.speaker("pat")["samples"]], [6, 5, 4, 3, 2, 1])

    def test_of_a_shared_voice_show_on_every_story(self):
        self.add_story("other")
        self.make(NARRATOR)
        self.assertEqual(len(self.speaker("narrator", "other")["samples"]), 3)
        self.assertEqual(os.listdir(self.narrator), ["candidates"])

    def test_wait_while_elite_is_running(self):
        self.nar.running = [ELITE]
        self.describe()
        self.assertTrue(self.nar.looked.wait(10))
        self.assertEqual(self.speaker("pat")["making"], "Elite Dangerous is running. The samples wait until it closes.")
        self.assertFalse(self.speaker("pat")["counting"])
        self.assertEqual(self.nar.commands, [])
        self.nar.running = []
        self.wait(lambda: self.speaker("pat")["making"] is None)
        self.assertEqual(len(self.speaker("pat")["samples"]), 3)

    def test_carry_on_when_elite_closes_again(self):
        self.nar.step = threading.Semaphore(1)
        self.describe()
        self.wait(lambda: len(self.speaker("pat")["samples"]) == 1)
        self.assertEqual([self.speaker("pat")[name] for name in ("making", "made", "asked", "counting")],
                         ["1 of 3 samples made.", 1, 3, True])
        self.nar.running = [ELITE]
        self.nar.step.release()
        self.assertTrue(self.nar.looked.wait(10))
        self.nar.running = []
        self.nar.step = None
        self.wait(lambda: self.speaker("pat")["making"] is None)
        self.assertEqual([call[3] for call in self.nar.designer.calls], [1, 2, 3])

    def test_say_how_much_gpu_memory_is_free_and_needed(self):
        self.nar.free = 3000
        self.make()
        self.assertEqual(self.speaker("pat")["failed"], "3,000 MB free on the GPU; making samples needs 6,500 MB")
        self.assertEqual(self.nar.commands, [])
        self.nar.free = 12000
        self.make()
        self.assertIsNone(self.speaker("pat")["failed"])

    def test_say_why_the_worker_failed(self):
        self.nar.fail = "the worker exited with code 1"
        self.make()
        self.assertEqual(self.speaker("pat")["failed"], "the worker exited with code 1")

    def test_are_made_for_one_speaker_at_a_time_and_stop_when_canceled(self):
        self.nar.step = threading.Semaphore(0)
        self.describe()
        self.assertEqual(self.post(f"{PAT}/samples", {"description": "x", "text": "x"})[0], 409)
        self.describe(NARRATOR)
        self.assertEqual(self.speaker("narrator")["making"], "Waiting for another speaker's samples.")
        self.wait(lambda: self.nar.commands)
        self.send(f"{NARRATOR}/samples/cancel")
        self.assertIsNone(self.speaker("narrator")["making"])
        self.send(f"{PAT}/samples/cancel")
        self.wait(lambda: self.speaker("pat")["making"] is None)
        self.assertEqual((self.speaker("pat")["samples"], self.speaker("pat")["failed"]), ([], None))

    def test_run_with_caches_and_files_of_the_sites_own(self):
        self.make()
        work = os.path.join(self.root, "_site")
        self.assertEqual(self.nar.environments[0], {"HF_HOME": os.path.join(work, "hf-home"),
                                                    "NUMBA_CACHE_DIR": os.path.join(work, "numba")})
        guarded = json.loads(self.nar.commands[0][self.nar.commands[0].index("--guarded") + 1])
        self.assertEqual(guarded, [ELITE, "Other.exe"])

    def test_take_a_description_and_a_line(self):
        for body in ({}, {"description": " ", "text": "x"}, {"description": "x", "text": ""}, {"description": 3, "text": "x"},
                     {"description": "x" * 2001, "text": "x"}):
            self.assertEqual(self.post(f"{PAT}/samples", body)[0], 400, body)


class ASampleFromASoundFile(VoiceCase):
    def add(self, query, data=b"\x07sound"):
        status, said = self.ask("POST", f"{PAT}/sound?{query}", data, BYTES)
        return status, json.loads(said).get("error")

    def test_is_cut_from_the_start_time_and_has_no_words(self):
        self.assertEqual(self.add("name=My%20clip.MP3&start=12.5"), (200, None))
        path, data, start = self.nar.decoded[0]
        self.assertEqual((data, start), (b"\x07sound", 12.5))
        self.assertTrue(path.startswith(os.path.join(self.root, "_site", "uploads")))
        self.assertFalse(os.path.exists(path))
        (sample,) = self.speaker("pat")["samples"]
        self.assertEqual((sample["description"], sample["text"], sample["used"]), ("My clip.MP3 at 0:12", "", False))

    def test_says_why_there_is_none(self):
        for query, data, why in (("name=a.txt", b"x", "one of .wav, .mp3"), ("name=a.wav&start=-1", b"x", "start time"),
                                 ("name=a.wav&start=soon", b"x", "start time"), ("name=a.wav", b"bad", "could not read")):
            status, error = self.add(query, data)
            self.assertEqual(status, 400, query)
            self.assertIn(why, error)
        self.assertEqual(self.speaker("pat")["samples"], [])
        uploads = os.path.join(self.root, "_site", "uploads")
        self.assertEqual(os.listdir(uploads), [])

    def test_may_be_longer_than_a_picture_but_not_without_limit(self):
        self.assertEqual(self.add("name=a.wav", bytes([1]) * (server.MOST_PICTURE + 1))[0], 200)
        too_long = dict(BYTES, **{"Content-Length": str(self.nar.recording.MAX_BYTES + 1)})
        self.assertEqual(self.ask("POST", f"{PAT}/sound?name=a.wav", b"", too_long)[0], 413)
        picture = dict(BYTES, **{"Content-Length": str(server.MOST_PICTURE + 1)})
        self.assertEqual(self.ask("POST", f"{PAT}/samples", b"", picture)[0], 413)


class ARecordingFromWindows(VoiceCase):
    def test_shows_the_device_and_the_speech_heard_and_makes_a_sample(self):
        self.send(f"{PAT}/record")
        self.studio._recorder.said["speech_s"] = 4.21
        speaker = self.speaker("pat")
        self.assertEqual((speaker["recording"], speaker["recorded"]), (True, "Recording Sample Speakers: 4.2 s of speech heard."))
        self.assertTrue(self.speaker("narrator")["recordingElsewhere"])
        self.assertEqual(self.post(f"{NARRATOR}/record", {})[0], 409)
        self.studio._recorder.hear()
        speaker = self.speaker("pat")
        self.assertEqual((speaker["recording"], speaker["recorded"]), (False, "The recording made a sample."))
        (sample,) = speaker["samples"]
        self.assertRegex(sample["description"], r"^Recorded from Windows, [A-Z][a-z]+ \d+, \d{4}, \d{1,2}:\d\d [AP]M$")
        self.assertEqual((sample["text"], sample["used"]), ("", False))

    def test_is_canceled_by_its_own_speaker(self):
        self.send(f"{PAT}/record")
        self.send(f"{NARRATOR}/record/cancel")
        self.assertTrue(self.speaker("pat")["recording"])
        self.send(f"{PAT}/record/cancel")
        self.assertEqual(self.speaker("pat")["recorded"], "Recording canceled. No sample was made.")
        self.assertEqual(self.speaker("pat")["samples"], [])


class CopiedCase(VoiceCase):
    """Pat has one sample, cut from a sound file."""

    def setUp(self):
        super().setUp()
        self.assertEqual(self.ask("POST", f"{PAT}/sound?name=a.wav&start=3", b"\x07sound", BYTES)[0], 200)

    def refusal(self, path, body):
        status, said = self.post(path, body)
        return status, json.loads(said).get("error")


class TheWordsOfACopiedSample(CopiedCase):
    def test_make_another_sample_of_the_same_sound(self):
        self.send(f"{PAT}/use", {"seed": 1})
        before = voices.voice(self.pat)
        self.send(f"{PAT}/samples/1/words", {"text": " What was\n said. "})
        new, old = self.speaker("pat")["samples"]
        self.assertEqual([(s["seed"], s["text"], s["used"], s["copied"]) for s in (new, old)],
                         [(2, "What was said.", False, True), (1, "", True, True)])
        self.assertEqual(voices.voice(self.pat), before)
        one, two = voices.sample(self.pat, 1), voices.sample(self.pat, 2)
        for name in ("wav_sha256", "description", "file", "start_s", "seconds"):
            self.assertEqual(two[name], one[name], name)

    def test_are_in_the_voice_once_that_sample_is_used(self):
        self.send(f"{PAT}/use", {"seed": 1})
        self.record_line(LINE, self.pat)
        self.send(f"{PAT}/samples/1/words", {"text": "What was said."})
        question = self.send(f"{PAT}/use", {"seed": 2})["question"]
        self.assertEqual(question["stories"], [{"title": "Sample Title", "recorded": 1}])
        self.send(f"{PAT}/use", {"seed": 2, "confirm": question})
        self.assertEqual(voices.voice(self.pat)["ref_text"], "What was said.")

    def test_can_be_corrected_but_not_written_twice(self):
        self.send(f"{PAT}/samples/1/words", {"text": "What was sad."})
        self.send(f"{PAT}/samples/2/words", {"text": "What was said."})
        self.assertEqual([s["text"] for s in self.speaker("pat")["samples"]], ["What was said.", "What was sad.", ""])
        status, why = self.refusal(f"{PAT}/samples/1/words", {"text": "What  was said."})
        self.assertEqual((status, why), (400, "There is already a sample of this sound with these words."))

    def test_are_refused_when_there_are_none_or_no_place_for_them(self):
        self.make()
        for seed, body, status in ((1, {}, 400), (1, {"text": " ... "}, 400), (1, {"text": 3}, 400), (1, {"text": "x" * 2001}, 400),
                                   (2, {"text": "x"}, 400), (9, {"text": "x"}, 404)):
            self.assertEqual(self.post(f"{PAT}/samples/{seed}/words", body)[0], status, (seed, body))
        self.assertEqual(len(self.speaker("pat")["samples"]), 4)


class HearThisVoice(CopiedCase):
    def hear(self, seed=1, text="One. Two."):
        self.send(f"{PAT}/samples/{seed}/hear", {"text": text})
        self.wait(lambda: self.speaker("pat")["making"] is None)

    def heard(self):
        """What each sample has read, by its seed."""
        return {sample["seed"]: sample["heard"] for sample in self.speaker("pat")["samples"]}

    def test_reads_the_line_in_the_samples_voice_and_changes_nothing(self):
        self.send(f"{PAT}/samples/1/words", {"text": "What was said."})
        wanted = []
        self.studio.took = wanted.append
        self.hear(2)
        self.assertEqual(self.heard(), {1: None, 2: {"take": 1, "seconds": 0.5, "limit": False}})
        ((texts, _, spoken),) = self.nar.speech.calls
        self.assertEqual((texts, [words for _, words in spoken]), (["One.", "Two."], ["What was said."] * 2))
        status, data = self.ask("GET", f"{PAT}/samples/2/heard/1")
        self.assertEqual((status, data[:4]), (200, b"RIFF"))
        self.assertEqual(self.ask("GET", f"{PAT}/samples/1/heard/1")[0], 404)
        self.assertEqual(self.ask("GET", f"{PAT}/samples/2/heard/2")[0], 404)
        self.assertIsNone(voices.voice(self.pat))
        self.assertEqual((os.listdir(self.pat), wanted), (["candidates"], []))
        self.assertFalse(os.path.exists(os.path.join(self.sample, "takes")))

    def test_again_is_another_reading(self):
        self.hear()
        self.hear(text="An endless line.")
        self.assertEqual(self.heard(), {1: {"take": 2, "seconds": 1.0, "limit": True}})
        self.assertGreater(self.nar.speech.calls[1][1], self.nar.speech.calls[0][1])

    def test_waits_while_elite_is_running(self):
        self.nar.running = [ELITE]
        self.send(f"{PAT}/samples/1/hear", {"text": "One."})
        self.assertTrue(self.nar.looked.wait(10))
        self.assertEqual(self.speaker("pat")["making"], "Elite Dangerous is running. The line waits until it closes.")
        self.assertEqual(self.nar.commands, [])
        self.assertEqual(self.post(f"{PAT}/samples/1/hear", {"text": "One."})[0], 409)
        self.assertEqual(self.post(f"{PAT}/samples", {"description": "x", "text": "x"})[0], 409)
        self.send(f"{PAT}/samples/cancel")
        self.wait(lambda: self.speaker("pat")["making"] is None)
        self.assertEqual((self.heard(), self.speaker("pat")["failed"]), ({1: None}, None))

    def test_says_why_it_failed(self):
        self.nar.free = 3000
        self.hear()
        self.assertIn("3,000 MB free on the GPU", self.speaker("pat")["failed"])
        self.assertEqual(self.heard(), {1: None})

    def test_takes_a_whole_sample_and_a_line(self):
        for seed, body, status in ((1, {}, 400), (1, {"text": "..."}, 400), (9, {"text": "x"}, 404)):
            self.assertEqual(self.post(f"{PAT}/samples/{seed}/hear", body)[0], status, (seed, body))
        self.site.api.studio = studio.Studio(None, os.path.join(self.root, "_site"), "book-nar is not at X.")
        for action in ("hear", "words"):
            self.assertEqual(self.refusal(f"{PAT}/samples/1/{action}", {"text": "x"}), (400, "book-nar is not at X."))


class UseThisVoice(VoiceCase):
    def test_makes_the_first_voice_without_a_question(self):
        self.make()
        self.assertEqual(self.send(f"{PAT}/use", {"seed": 2}), {})
        speaker = self.speaker("pat")
        self.assertEqual(speaker["voice"], "a low voice")
        self.assertEqual([s["seed"] for s in speaker["samples"] if s["used"]], [2])
        self.assertTrue(self.get("/api/stories/sample")["needs"]["voices"][2]["there"])
        voice, sample = voices.voice(self.pat), voices.sample(self.pat, 2)
        self.assertEqual((voice["wav_sha256"], voice["ref_text"]), (sample["wav_sha256"], "A line to read."))
        self.assertIn("narrator_hash", voice)

    def test_asks_before_it_replaces_one_and_counts_the_recorded_lines(self):
        self.make()
        self.send(f"{PAT}/use", {"seed": 1})
        self.record_line(LINE, self.pat)
        self.record_line(OTHER_LINE, self.pat)
        question = self.send(f"{PAT}/use", {"seed": 2})["question"]
        self.assertEqual(question, {"shared": False, "stories": [{"title": "Sample Title", "recorded": 1}], "unread": []})
        self.assertEqual(voices.voice(self.pat)["seed"], 1)
        self.assertEqual(self.send(f"{PAT}/use", {"seed": 2, "confirm": question}), {})
        self.assertEqual(voices.voice(self.pat)["seed"], 2)
        self.assertTrue(os.path.exists(os.path.join(self.sample, "takes", LINE, "1.flac")))

    def test_asks_again_when_the_answer_was_to_another_question(self):
        self.make()
        self.send(f"{PAT}/use", {"seed": 1})
        question = self.send(f"{PAT}/use", {"seed": 2})["question"]
        self.record_line(LINE, self.pat)
        for confirm in (question, True):
            self.assertIn("question", self.send(f"{PAT}/use", {"seed": 2, "confirm": confirm}))
        self.assertEqual(voices.voice(self.pat)["seed"], 1)

    def test_names_every_story_a_shared_voice_is_in(self):
        kex, own = report(), report(title="Own Core")
        own["assets"]["voices"][1]["core"] = "vin"
        self.add_story("other")
        self.tool.read = lambda folder: own if folder.endswith("other") else kex
        self.make(CORE)
        self.send(f"{CORE}/use", {"seed": 1})
        self.record_line(OTHER_LINE, os.path.join(self.root, "_voices", "kex"))
        question = self.send(f"{CORE}/use", {"seed": 2})["question"]
        self.assertEqual((question["shared"], question["stories"]), (True, [{"title": "Sample Title", "recorded": 1}]))
        self.make(NARRATOR)
        self.send(f"{NARRATOR}/use", {"seed": 1})
        question = self.send(f"{NARRATOR}/use", {"seed": 2})["question"]
        self.assertEqual([story["title"] for story in question["stories"]], ["Own Core", "Sample Title"])

    def test_names_the_stories_it_could_not_check(self):
        self.make(NARRATOR)
        self.add_story("other")

        def read(folder):
            if folder.endswith("other"):
                raise ValueError("The file is in use.")
            return self.tool.report
        self.tool.read = read
        self.assertEqual(self.send(f"{NARRATOR}/use", {"seed": 1})["question"]["unread"], ["other"])

    def test_of_the_sample_in_use_changes_nothing(self):
        self.make()
        self.send(f"{PAT}/use", {"seed": 1})
        self.record_line(LINE, self.pat)
        self.assertEqual(self.send(f"{PAT}/use", {"seed": 1}), {})

    def test_refuses_a_sample_that_is_not_whole(self):
        self.make()
        write(self.pat, "candidates/1.wav", "cut short")
        for seed, status in ((1, 404), (9, 404), ("1", 400), (True, 400), (None, 400)):
            self.assertEqual(self.post(f"{PAT}/use", {"seed": seed})[0], status, seed)
        self.assertEqual(self.ask("GET", f"{PAT}/samples/1")[0], 404)
        self.assertIsNone(voices.voice(self.pat))


class EveryVoiceAddress(VoiceCase):
    ACTIONS = ("samples", "samples/cancel", "samples/1/words", "samples/1/hear", "sound?name=a.wav", "record", "record/cancel", "use")

    def test_refuses_another_site_and_another_type(self):
        for action in self.ACTIONS:
            path, kind = f"{PAT}/{action}", server.BYTES if action.startswith("sound") else server.JSON
            right = {"Content-Type": kind}
            self.assertEqual(self.ask("POST", path, b"{}", right, host="example.com")[0], 403, action)
            self.assertEqual(self.ask("POST", path, b"{}", dict(right, Origin="http://example.com"))[0], 403, action)
            for wrong in ("text/plain", None, server.JSON if kind == server.BYTES else server.BYTES):
                headers = {"Content-Type": wrong} if wrong else {}
                self.assertEqual(self.ask("POST", path, b"{}", headers)[0], 415, (action, wrong))
        self.assertEqual(self.ask("GET", f"{PAT}/samples/1", host="example.com")[0], 403)
        self.assertEqual((self.nar.commands, self.nar.decoded, self.studio._recorder.said), ([], [], {"state": "idle"}))

    def test_is_only_for_a_speaker_of_the_story(self):
        for speaker in ("kex", "nobody", "..", "..%2F..", "pat%2F.."):
            for action in self.ACTIONS:
                headers = BYTES if action.startswith("sound") else test_server.JSON
                path = f"/api/stories/sample/voices/{speaker}/{action}"
                self.assertEqual(self.ask("POST", path, b"{}", headers)[0], 404, path)
            self.assertEqual(self.ask("GET", f"/api/stories/sample/voices/{speaker}/samples/1")[0], 404, speaker)
        self.assertEqual(self.post("/api/stories/missing/voices/pat/record", {})[0], 404)


class TheWorker(FolderCase):
    def args(self, seeds="[1, 2]"):
        return voice_worker.parser().parse_args([
            "--home", self.sample, "--description=-low", "--text=A line.", "--seeds", seeds, "--guarded", f"[\"{ELITE}\"]",
            "--model", r"X:\models--Qwen--Design\snapshots\1", "--pause-file", "x"])

    def test_makes_only_the_samples_that_are_not_there(self):
        booknar = Nar()
        self.assertEqual(voice_worker.make(booknar, self.args("[1]"), booknar.load), 0)
        self.assertEqual(voice_worker.make(booknar, self.args(), booknar.load), 0)
        self.assertEqual([call[3] for call in booknar.designer.calls], [1, 2])
        self.assertEqual(voice_worker.make(booknar, self.args(), booknar.load), 0)
        self.assertEqual(booknar.loads, 2)
        record = voices.sample(self.sample, 2)
        self.assertEqual((record["model"], record["ref_text"], record["description"]), ("Design", "A line.", "-low"))

    def test_loads_nothing_while_elite_is_running(self):
        booknar = Nar()
        booknar.running = [ELITE]
        self.assertEqual(voice_worker.make(booknar, self.args(), booknar.load), voice_worker.GUARDED)
        self.assertEqual(booknar.loads, 0)


class BookNar(FolderCase):
    def modules(self):
        """A stand-in with every name in `nar.NAMES`."""
        made = {}
        for module, names in nar.NAMES.items():
            made[module] = SimpleNamespace()
            for name in names:
                thing = made[module]
                for part in name.split("."):
                    if not hasattr(thing, part):
                        setattr(thing, part, SimpleNamespace())
                    thing = getattr(thing, part)
        return made

    def test_is_used_when_it_has_every_name(self):
        made = self.modules()
        self.assertIs(nar.collect("X", made.__getitem__).engine, made["engine"])

    def test_is_refused_with_each_name_it_lacks(self):
        made = self.modules()
        del made["gpu"].memory, made["engine"].QwenDesigner.load, made["clips"]
        with self.assertRaises(nar.Missing) as refused:
            nar.collect("X", made.__getitem__)
        for name in ("booknar.gpu.memory", "booknar.engine.QwenDesigner.load", "booknar.clips (KeyError"):
            self.assertIn(name, str(refused.exception))
        self.assertNotIn("booknar.guard", str(refused.exception))

    def test_is_refused_where_there_is_none(self):
        with self.assertRaisesRegex(nar.Missing, "book-nar is not at"):
            nar.load({nar.FOLDER: self.above})

    def test_is_not_imported_by_the_site(self):
        self.assertFalse([name for name in sys.modules if name.split(".")[0] in ("booknar", "torch")])
