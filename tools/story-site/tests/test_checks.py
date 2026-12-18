import os
import subprocess
from unittest import mock

import checks
import stories
from tests.folders import FolderCase, write


class AStorysCheck(FolderCase):
    def setUp(self):
        super().setUp()
        self.said = {"n": 0}
        self.problem = None
        self.waiting = []
        self.now = 0.0
        self.checks = checks.Checks(self.read, start=self.waiting.append, clock=lambda: self.now)

    def read(self, folder):
        self.said = {"n": self.said["n"] + 1}
        if self.problem:
            raise checks.ToolError(self.problem)
        return self.said

    def state(self):
        return self.checks.state(self.sample)

    def finish(self):
        while self.waiting:
            self.waiting.pop(0)()

    def save(self, text):
        write(self.sample, stories.DOCUMENT, text)

    def test_is_made_once_for_each_save(self):
        self.assertEqual(self.state(), {"report": None, "error": None, "checking": True})
        self.assertTrue(self.state()["checking"])
        self.assertEqual(len(self.waiting), 1)
        self.finish()
        self.assertEqual(self.state(), {"report": {"n": 1}, "error": None, "checking": False})
        self.save("# Sample, longer")
        self.assertEqual(self.state(), {"report": {"n": 1}, "error": None, "checking": True})
        self.finish()
        self.assertEqual(self.state(), {"report": {"n": 2}, "error": None, "checking": False})

    def test_is_made_again_for_a_save_during_it(self):
        self.state()
        read = self.checks._read
        self.checks._read = lambda folder: (self.save("# Saved during the check"), read(folder))[1]
        self.finish()
        self.assertTrue(self.state()["checking"])

    def test_is_made_again_when_asked_for(self):
        self.state()
        self.finish()
        self.checks.again(self.sample)
        self.assertTrue(self.state()["checking"])
        self.finish()
        self.assertFalse(self.state()["checking"])

    def test_that_cannot_be_made_keeps_the_last_and_is_tried_again_later(self):
        self.state()
        self.finish()
        self.problem = "It is in use."
        self.save("# Sample, longer")
        self.state()
        self.finish()
        self.assertEqual(self.state(), {"report": {"n": 1}, "error": "It is in use.", "checking": False})
        self.problem = None
        self.now = checks.RETRY
        self.assertTrue(self.state()["checking"])
        self.finish()
        self.assertEqual(self.state(), {"report": {"n": 3}, "error": None, "checking": False})


class TheStoryBuildProgram(FolderCase):
    def run_with(self, stdout="", stderr="", code=0):
        done = subprocess.CompletedProcess([], code, stdout, stderr)
        return mock.patch.object(checks.subprocess, "run", return_value=done)

    def test_reads_a_story_that_has_faults(self):
        with self.run_with('{"faults": [{"line": 1, "text": "Ünfilled"}]}', code=1) as run:
            said = checks.StoryBuild(["tool"]).read(self.sample)
        self.assertEqual(said["faults"][0]["text"], "Ünfilled")
        self.assertEqual(run.call_args.args[0], ["tool", "build", self.sample, "--json"])

    def test_says_what_it_printed_when_it_could_not_read(self):
        with self.run_with(stderr="The file is in use.\n", code=1):
            with self.assertRaisesRegex(checks.ToolError, "^The file is in use.$"):
                checks.StoryBuild(["tool"]).read(self.sample)

    def test_starts_a_story_with_its_title_whole(self):
        folder = os.path.join(self.root, "new")
        with self.run_with() as run:
            checks.StoryBuild(["tool"]).new(folder, "--id \"x\"", "new", "Whydunit")
        self.assertEqual(run.call_args.args[0],
                         ["tool", "new", folder, "--title", "--id \"x\"", "--id", "new", "--genre", "Whydunit"])
