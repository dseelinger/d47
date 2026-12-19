import argparse
import array
import io
import json
import os
import shutil
import threading
import time
import unittest
import wave

import line_worker
import recordings
import server
import stories
import takes
import voices
from tests import test_server
from tests.fake_nar import ELITE, RATE, Nar
from tests.folders import LINE, OTHER_LINE, FolderCase, add_take, build, report, set_voice, write
from tests.test_voices import VoiceCase

STORY = "/api/stories/sample"


class RecordingCase(VoiceCase):
    """A story whose every speaker has a voice."""

    def setUp(self):
        super().setUp()
        self.kex = os.path.join(self.root, "_voices", "kex")
        for home in (self.narrator, self.kex, self.pat):
            set_voice(home, os.path.basename(home))

    def recordings(self):
        return self.get(STORY)["recordings"]

    def finished(self):
        self.wait(lambda: self.recordings()["status"] is None)
        self.assertIsNone(self.recordings()["failed"])

    def record(self):
        self.send(f"{STORY}/record")
        self.finished()

    def again(self, line):
        self.send(f"{STORY}/lines/{line}/record")
        self.finished()

    def used(self, line):
        """The number of the take that is the line's recording, or None."""
        return next((take["take"] for take in self.recordings()["lines"].get(line, []) if take["used"]), None)

    def spoken(self):
        """The texts given to the model, batch by batch."""
        return [call[0] for call in self.nar.speech.calls]

    def mp3(self, line):
        path = recordings.mp3_path(self.sample, line)
        if not os.path.exists(path):
            return None
        with open(path, "rb") as f:
            return f.read()

    def say(self, **texts):
        """Gives the story's lines other texts, by speaker."""
        changed = report()
        for line in changed["chapters"][0]["lines"]:
            line["text"] = texts.get(line["speaker"], line["text"])
        self.tool.report = changed
        self.send(f"{STORY}/check")


class Record(RecordingCase):
    def test_records_each_different_line_in_its_speakers_voice(self):
        self.record()
        page = self.get(STORY)
        self.assertEqual((page["needs"]["recorded"], page["needs"]["recordings"]), (2, 2))
        self.assertEqual((self.used(LINE), self.used(OTHER_LINE)), (1, 1))
        ((texts, seed, spoken),) = self.nar.speech.calls
        self.assertEqual(texts, ["Say first", "Say second"])
        self.assertEqual(spoken, [("hash of pat", ""), ("hash of kex", "")])
        command = self.nar.commands[0]
        self.assertEqual(command[command.index("--batch") + 1], "8")
        self.assertEqual(os.listdir(os.path.join(self.root, "_site", "plans")), [])

    def test_is_refused_while_a_speaker_has_no_voice_and_names_them(self):
        shutil.rmtree(self.pat)
        shutil.rmtree(self.narrator)
        status, data = self.post(f"{STORY}/record", {})
        self.assertEqual((status, json.loads(data)["error"]),
                         (400, "No voice yet: Narrator, Pat Sample. A speaker needs a voice before their lines are recorded."))
        self.assertEqual(self.nar.commands, [])

    def test_is_refused_for_a_story_with_faults_and_when_nothing_is_missing(self):
        self.record()
        self.assertIn("Every line is recorded.", self.post(f"{STORY}/record", {})[1].decode())
        self.tool.report = report(faults=[{"line": 1, "text": "A fault."}])
        self.send(f"{STORY}/check")
        status, data = self.post(f"{STORY}/record", {})
        self.assertEqual(status, 400)
        self.assertIn("story.md has faults", json.loads(data)["error"])

    def test_after_one_voice_changed_records_only_its_lines_and_an_earlier_voice_has_its_own_back(self):
        self.record()
        first = voices.voice(self.pat)
        set_voice(self.pat, "other")
        self.assertEqual((self.used(LINE), self.used(OTHER_LINE)), (None, 1))
        self.assertIsNone(self.mp3(LINE))
        self.record()
        self.assertEqual(self.spoken()[1:], [["Say first"]])
        self.assertEqual(self.used(LINE), 2)
        set_voice(self.pat, first["description"])
        self.assertEqual((self.used(LINE), self.get(STORY)["needs"]["recorded"]), (1, 2))
        self.assertEqual(self.mp3(LINE), b"mp3 of " + self.flac(LINE, 1))

    def flac(self, line, n):
        with open(os.path.join(self.sample, "takes", line, f"{n}.flac"), "rb") as f:
            return f.read()

    def test_joins_sentences_with_a_gap(self):
        self.say(pat="one. two. three.")
        self.record()
        self.assertEqual(self.spoken(), [["Say one.", "two.", "three.", "Say second"]])
        with wave.open(io.BytesIO(self.flac(LINE, 1))) as opened:
            self.assertEqual(opened.getnframes(), 3 * RATE // 10 + 2 * round(0.3 * RATE))
            pcm = opened.readframes(opened.getnframes())
        edge = 2 * RATE // 10
        self.assertEqual(pcm[edge:edge + 2 * round(0.3 * RATE)], bytes(2 * round(0.3 * RATE)))
        self.assertNotEqual(pcm[edge - 2:edge], bytes(2))
        self.assertEqual(os.listdir(os.path.join(self.sample, "takes", LINE)), ["1.flac", "1.json"])

    def test_waits_while_elite_is_running_and_loads_no_model(self):
        self.nar.running = [ELITE]
        self.send(f"{STORY}/record")
        self.assertTrue(self.nar.looked.wait(10))
        self.assertEqual(self.recordings()["status"], "Elite Dangerous is running. The recording waits until it closes.")
        self.assertEqual((self.nar.commands, self.nar.loads), ([], 0))
        self.nar.running = []
        self.finished()
        self.assertEqual(self.used(LINE), 1)

    def test_carries_on_when_elite_closes_again(self):
        self.nar.batch = 1

        def elite_starts(batches):
            self.nar.running = [ELITE] if batches == 1 else []
        self.nar.after_batch = elite_starts
        self.send(f"{STORY}/record")
        self.assertTrue(self.nar.looked.wait(10))
        self.assertEqual((self.used(LINE), self.used(OTHER_LINE)), (1, None))
        self.nar.running = []
        self.finished()
        self.assertEqual((self.spoken(), self.nar.loads), ([["Say first"], ["Say second"]], 2))

    def test_says_the_line_in_progress(self):
        self.nar.step = threading.Semaphore(0)
        self.nar.batch = 1
        self.send(f"{STORY}/record")
        self.wait(lambda: self.recordings()["working"] == [LINE])
        self.assertEqual((self.recordings()["running"], self.recordings()["status"]), (True, "Recording."))
        self.assertEqual(self.post(f"{STORY}/record", {})[0], 409)
        self.nar.step.release()
        self.wait(lambda: self.recordings()["working"] == [OTHER_LINE])
        self.assertEqual(self.get(STORY)["needs"]["recorded"], 1)
        self.nar.step.release()
        self.finished()

    def test_says_why_it_failed(self):
        self.nar.fail = "the worker exited with code 1"
        self.send(f"{STORY}/record")
        self.wait(lambda: self.recordings()["status"] is None)
        self.assertEqual(self.recordings()["failed"], "the worker exited with code 1")
        self.nar.fail = None
        self.record()

    def test_takes_turns_with_samples(self):
        self.nar.step = threading.Semaphore(0)
        self.send(f"{STORY}/record")
        self.wait(lambda: self.nar.commands)
        self.describe()
        self.assertEqual(self.speaker("pat")["making"],
                         "Waiting for the recording of “Sample Title” to finish or be paused.")
        self.nar.step.release()
        self.wait(lambda: self.recordings()["status"] is None)
        self.nar.step.release(3)
        self.wait(lambda: self.speaker("pat")["making"] is None)
        self.assertEqual(len(self.speaker("pat")["samples"]), 3)

    def test_keeps_the_voice_it_is_recording_in(self):
        shutil.rmtree(self.pat)
        self.make()
        self.send(f"{STORY}/voices/pat/use", {"seed": 1})
        self.nar.step = threading.Semaphore(0)
        self.send(f"{STORY}/record")
        status, data = self.post(f"{STORY}/voices/pat/use", {"seed": 2})
        self.assertEqual((status, json.loads(data)["error"]),
                         (409, "Lines are being recorded in this voice. Pause the recording before you change it."))
        self.nar.step.release(2)
        self.finished()
        self.assertEqual(self.send(f"{STORY}/voices/pat/use", {"seed": 2})["question"]["stories"][0]["recorded"], 1)


class Pause(RecordingCase):
    def test_finishes_the_batch_in_progress_and_record_carries_on(self):
        self.say(pat="one. two. three.")
        self.nar.batch = 2
        self.nar.step = threading.Semaphore(0)
        self.send(f"{STORY}/record")
        self.wait(lambda: self.recordings()["working"])
        self.send(f"{STORY}/record/pause")
        self.assertEqual((self.recordings()["pausing"], self.recordings()["status"]),
                         (True, "Pausing once the batch in progress is finished."))
        self.assertEqual(self.post(f"{STORY}/record", {})[0], 409)
        self.nar.step.release()
        self.finished()
        self.assertEqual((self.spoken(), self.used(LINE)), ([["Say one.", "two."]], None))
        self.nar.step = None
        self.record()
        self.assertEqual(self.spoken()[1:], [["three.", "Say second"]])
        self.assertEqual((self.used(LINE), self.used(OTHER_LINE)), (1, 1))

    def test_ends_a_run_that_waits(self):
        self.nar.running = [ELITE]
        self.send(f"{STORY}/record")
        self.assertTrue(self.nar.looked.wait(10))
        self.send(f"{STORY}/record/pause")
        self.finished()
        self.assertEqual((self.nar.commands, self.recordings()["lines"]), ([], {}))


class RecordAgain(RecordingCase):
    def test_uses_a_new_seed_and_the_earlier_take_can_be_chosen_again(self):
        self.record()
        self.again(LINE)
        self.assertEqual(self.spoken()[1:], [["Say first"]])
        self.assertGreater(self.nar.speech.calls[1][1], self.nar.speech.calls[0][1])
        self.assertEqual(self.used(LINE), 2)
        newest = self.mp3(LINE)
        self.send(f"{STORY}/lines/{LINE}/use", {"take": 1})
        self.assertEqual(self.used(LINE), 1)
        self.assertNotEqual(self.mp3(LINE), newest)
        self.again(LINE)
        self.assertEqual(self.used(LINE), 3)
        self.assertEqual([take["take"] for take in self.recordings()["lines"][LINE]], [1, 2, 3])

    def test_asked_for_several_lines_loads_the_model_once(self):
        self.record()
        self.nar.running = [ELITE]
        self.nar.looked.clear()
        self.send(f"{STORY}/lines/{LINE}/record")
        self.assertTrue(self.nar.looked.wait(10))
        self.send(f"{STORY}/lines/{OTHER_LINE}/record")
        self.assertEqual(self.recordings()["asked"], [LINE, OTHER_LINE])
        self.nar.running = []
        self.finished()
        self.assertEqual((self.nar.loads, self.used(LINE), self.used(OTHER_LINE)), (2, 2, 2))

    def test_is_for_a_line_of_the_story_whose_speaker_has_a_voice(self):
        self.assertEqual(self.post(f"{STORY}/lines/{'d' * 32}/record", {})[0], 404)
        shutil.rmtree(self.pat)
        self.assertIn("Pat Sample", self.post(f"{STORY}/lines/{LINE}/record", {})[1].decode())
        self.again(OTHER_LINE)
        self.assertEqual(self.used(OTHER_LINE), 1)


class ATakeThatReachedTheLimit(RecordingCase):
    def setUp(self):
        super().setUp()
        self.say(pat="one. endless.")
        self.record()

    def test_is_marked_and_not_used_until_it_is_picked(self):
        (take,) = self.recordings()["lines"][LINE]
        self.assertEqual((take["limit"], take["used"]), (True, False))
        self.assertEqual(self.get(STORY)["needs"]["recorded"], 1)
        self.assertIsNone(self.mp3(LINE))
        self.assertEqual(len(self.spoken()), 1)
        self.send(f"{STORY}/lines/{LINE}/use", {"take": 1})
        self.assertEqual((self.used(LINE), self.get(STORY)["needs"]["recorded"]), (1, 2))
        self.assertIsNotNone(self.mp3(LINE))

    def test_is_tried_once_more_by_the_next_run(self):
        self.record()
        self.assertEqual([take["take"] for take in self.recordings()["lines"][LINE]], [1, 2])
        self.assertGreater(self.nar.speech.calls[1][1], self.nar.speech.calls[0][1])

    def test_does_not_take_the_place_of_one_that_did_not(self):
        add_take(self.sample, LINE, "hash of pat", n=5)
        self.again(LINE)
        self.assertEqual([(take["take"], take["used"]) for take in self.recordings()["lines"][LINE]],
                         [(1, False), (5, True), (6, False)])


class TheMp3s(RecordingCase):
    def test_are_made_again_with_no_model_when_build_is_deleted(self):
        self.record()
        before = {line: self.mp3(line) for line in (LINE, OTHER_LINE)}
        self.assertTrue(all(before.values()))
        shutil.rmtree(os.path.join(self.sample, "build"))
        self.get(STORY)
        self.get(STORY)
        self.assertEqual({line: self.mp3(line) for line in before}, before)
        self.assertEqual(self.nar.loads, 1)

    def test_are_made_once_for_each_take(self):
        self.record()
        made = len(self.encoded)
        self.get(STORY)
        self.get(STORY)
        self.assertEqual((made, len(self.encoded)), (2, 2))

    def test_of_a_line_the_story_lost_are_deleted_and_the_pictures_are_not(self):
        self.record()
        write(self.sample, f"build/media/{'a' * 32}.jpg")
        write(self.sample, f"build/media/{'d' * 32}.mp3")
        changed = report()
        changed["chapters"][0]["lines"] = changed["chapters"][0]["lines"][1:2]
        self.tool.report = changed
        self.send(f"{STORY}/check")
        self.get(STORY)
        self.assertEqual(sorted(os.listdir(os.path.join(self.sample, "build", "media"))), ["a" * 32 + ".jpg", OTHER_LINE + ".mp3"])
        self.tool.report = report()
        self.send(f"{STORY}/check")
        self.get(STORY)
        self.assertIsNotNone(self.mp3(LINE))

    def test_stay_while_the_story_has_faults(self):
        self.record()
        self.tool.report = report(faults=[{"line": 1, "text": "A fault."}], chapters=[])
        self.send(f"{STORY}/check")
        self.get(STORY)
        self.assertIsNotNone(self.mp3(LINE))

    def test_say_why_they_were_not_made_and_are_tried_again_later(self):
        self.ffmpeg_fails = True
        self.record()
        self.assertEqual(self.recordings()["mp3s"], {"left": 0, "failed": "ffmpeg ended with code 1: no"})
        self.ffmpeg_fails = False
        self.assertIsNone(self.mp3(LINE))
        self.now += recordings.RETRY
        self.get(STORY)
        self.assertEqual(self.recordings()["mp3s"], {"left": 0, "failed": None})
        self.assertIsNotNone(self.mp3(LINE))


class EveryRecordingAddress(RecordingCase):
    CHANGES = ("record", "record/pause", f"lines/{LINE}/record", f"lines/{LINE}/use")

    def test_refuses_another_site_and_another_type(self):
        add_take(self.sample, LINE, "hash of pat")
        for action in self.CHANGES:
            path = f"{STORY}/{action}"
            self.assertEqual(self.ask("POST", path, b"{}", test_server.JSON, host="example.com")[0], 403, action)
            self.assertEqual(self.ask("POST", path, b"{}", dict(test_server.JSON, Origin="http://example.com"))[0], 403, action)
            self.assertEqual(self.ask("POST", path, b"{}", {"Content-Type": server.BYTES})[0], 415, action)
            self.assertEqual(self.ask("POST", path, b"{}")[0], 415, action)
            self.assertEqual(self.post(path, b"[]")[0], 400, action)
            self.assertEqual(self.post(path.replace("sample", "missing"), {})[0], 404, action)
        self.assertEqual(self.ask("GET", f"{STORY}/lines/{LINE}/takes/1", host="example.com")[0], 403)
        self.assertEqual(self.nar.commands, [])

    def test_answers_a_whole_take(self):
        add_take(self.sample, LINE, "hash of pat")
        write(self.sample, f"takes/{LINE}/2.flac", "cut short")
        self.assertEqual(self.ask("GET", f"{STORY}/lines/{LINE}/takes/1"), (200, b"hash of pat 1234"))
        for path in (f"{LINE}/takes/2", f"{LINE}/takes/3", f"{LINE[:-1]}/takes/1", "../takes/1"):
            self.assertEqual(self.ask("GET", f"{STORY}/lines/{path}")[0], 404, path)

    def test_uses_only_a_take_in_the_speakers_voice(self):
        add_take(self.sample, LINE, "hash of another")
        for take, status in ((1, 404), (9, 404), ("1", 400), (True, 400), (None, 400)):
            self.assertEqual(self.post(f"{STORY}/lines/{LINE}/use", {"take": take})[0], status, take)

    def test_says_what_is_wrong_with_book_nar(self):
        add_take(self.sample, LINE, "hash of pat")
        self.site.api.studio = server.studio.Studio(None, self.above, "book-nar is not at X.")
        self.assertEqual((self.recordings()["problem"], self.used(LINE)), ("book-nar is not at X.", 1))
        for action in ("record", f"lines/{LINE}/record"):
            status, data = self.post(f"{STORY}/{action}", {})
            self.assertEqual((status, json.loads(data)["error"]), (400, "book-nar is not at X."), action)
        self.assertEqual(self.post(f"{STORY}/lines/{LINE}/use", {"take": 1})[0], 200)


class TheLineWorker(FolderCase):
    def setUp(self):
        super().setUp()
        self.nar = Nar()
        self.home = os.path.join(self.sample, "voices", "pat")
        self.voice = set_voice(self.home, "pat")
        self.folder = takes.line_folder(self.sample, LINE)

    def make(self, words="one. two.", voice=None, pause=False, **more):
        line = dict({"folder": self.folder, "home": self.home, "voice": voice or self.voice, "words": words, "again": False,
                     "after": 0}, **more)
        pause_file = os.path.join(self.above, "pause")
        if pause:
            write(self.above, "pause")
        return line_worker.make(self.nar, argparse.Namespace(
            plan=write(self.above, "plan.json", json.dumps({"lines": [line]})), model=r"X:\local\Base", batch=1,
            guarded=[ELITE], pause_file=pause_file))

    def test_loads_nothing_while_elite_is_running_or_when_paused(self):
        self.nar.running = [ELITE]
        self.assertEqual(self.make(), 3)
        self.nar.running = []
        self.assertEqual(self.make(pause=True), 4)
        self.assertEqual(self.nar.loads, 0)

    def test_loads_nothing_for_a_line_that_is_recorded(self):
        self.assertEqual((self.make(), self.make()), (0, 0))
        self.assertEqual(self.nar.loads, 1)

    def test_is_refused_when_the_voice_is_another(self):
        with self.assertRaisesRegex(RuntimeError, "changed"):
            self.make(voice="hash of another")

    def test_does_not_join_the_sentences_of_a_take_already_made(self):
        self.make()
        kept = takes.Parts(self.folder, self.voice, ["one.", "two."])
        for i in range(2):
            kept.add(self.nar, i, array.array("h", [5]), RATE, 1234, False)
        self.make(again=True, after=1)
        self.assertEqual([call[:2] for call in self.nar.speech.calls[2:]], [(["one."], 1235), (["two."], 1235)])

    def test_gives_a_line_with_nothing_to_say_a_silence(self):
        self.assertEqual(self.make(words="..."), 0)
        self.assertEqual((self.nar.loads, takes.read(self.folder)[0].seconds), (0, 0.4))


class ATake(FolderCase):
    def test_is_whole_or_not_there(self):
        folder = takes.line_folder(self.sample, LINE)
        add_take(self.sample, LINE, "v")
        write(folder, "2.flac", "killed before its record")
        write(folder, "1.flac", "cut short")
        self.assertEqual((takes.read(folder), takes.last_number(folder)), ([], 2))


class FromTheBuiltStory(FolderCase):
    def test_the_mp3s_follow_the_files_a_check_writes(self):
        made = []
        mp3s = recordings.Mp3s(self.stories, lambda: "ffmpeg", encode=lambda *given: made.append(given),
                               start=lambda work: work(), clock=time.monotonic)
        mp3s.want(self.sample)
        self.assertEqual((made, mp3s.state(self.sample)["failed"]), ([], None))
        build(self.sample, report())
        mp3s.want(self.sample)
        self.assertEqual((made, stories.is_built(self.sample)), ([], True))


if __name__ == "__main__":
    unittest.main()
