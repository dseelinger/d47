import os
import subprocess

import stories
from tests.folders import LINE, OTHER_LINE, PICTURE, FolderCase, add_take, report, set_voice, write

REPOSITORY = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))


class TheStoriesFolder(FolderCase):
    def test_is_the_one_the_environment_names(self):
        self.assertEqual(stories.stories_folder({"D47_STORIES": self.root}), self.root)

    def test_is_refused_inside_this_repository(self):
        for inside in (REPOSITORY, os.path.join(REPOSITORY, "stories"), os.path.join(REPOSITORY, "tools", "..", "new", "er")):
            with self.assertRaises(stories.Refused):
                stories.stories_folder({"D47_STORIES": inside})

    def test_is_refused_inside_another_checkout(self):
        write(self.above, "d47.slnx")
        with self.assertRaises(stories.Refused):
            stories.stories_folder({"D47_STORIES": self.root})

    def test_is_served_by_one_server_at_a_time(self):
        with stories.serving(self.root):
            with self.assertRaisesRegex(stories.Refused, f"process {os.getpid()}"):
                with stories.serving(self.root):
                    self.fail("a second server started")
        with stories.serving(self.root):
            pass


class AStory(FolderCase):
    def test_is_a_folder_with_a_document(self):
        os.mkdir(os.path.join(self.root, "empty"))
        write(self.root, "_voices/story.md")
        write(self.root, "Not An Id/story.md")
        self.assertEqual(self.stories.ids(), ["sample"])

    def test_is_found_only_by_its_id(self):
        write(self.above, "outside/story.md")
        self.assertEqual(self.stories.folder("sample"), self.sample)
        for name in ("", ".", "..", "../outside", "..\\outside", "sample/.", "sample\n", "SAMPLE", "_voices",
                     os.path.join(self.above, "outside"), None):
            self.assertIsNone(self.stories.folder(name), name)

    def test_is_not_one_kept_outside_the_folder(self):
        write(self.above, "outside/story.md")
        link = os.path.join(self.root, "linked")
        subprocess.run(["cmd", "/c", "mklink", "/J", link, os.path.join(self.above, "outside")], check=True, capture_output=True)
        self.addCleanup(os.rmdir, link)
        self.assertTrue(os.path.isfile(os.path.join(link, "story.md")))
        self.assertIsNone(self.stories.folder("linked"))


class WhatAStoryNeeds(FolderCase):
    def needs(self, **assets):
        said = report()
        said["assets"].update(assets)
        lines = self.stories.lines(self.sample, stories.speakers(said), said["assets"])
        return self.stories.needs("sample", said, lines)

    def test_is_everything_at_first(self):
        needs = self.needs()
        self.assertFalse(needs["cover"])
        self.assertEqual([item["there"] for kind in ("portraits", "pictures", "voices") for item in needs[kind]], [False] * 5)
        self.assertEqual((needs["recorded"], needs["recordings"]), (0, 2))
        self.assertEqual(stories.missing(needs), 8)

    def test_is_nothing_once_each_file_is_there(self):
        for name in ("art/cover.PNG", "art/cast/pat.webp", f"art/lines/{PICTURE}.jpg"):
            write(self.sample, name)
        set_voice(os.path.join(self.root, "_voices", "narrator"), "narrator")
        add_take(self.sample, LINE, set_voice(os.path.join(self.sample, "voices", "pat"), "pat"))
        add_take(self.sample, OTHER_LINE, set_voice(os.path.join(self.root, "_voices", "kex"), "kex"), n=12)
        needs = self.needs()
        self.assertTrue(needs["cover"])
        self.assertTrue(all(item["there"] for kind in ("portraits", "pictures", "voices") for item in needs[kind]))
        self.assertEqual(needs["recorded"], 2)
        self.assertEqual(stories.missing(needs), 0)

    def test_still_counts_half_of_a_voice_or_a_take(self):
        write(self.sample, "voices/pat/voice.wav")
        set_voice(os.path.join(self.root, "_voices", "kex"), "kex")
        write(self.sample, f"takes/{OTHER_LINE}/1.flac")
        write(self.sample, "art/cover.txt")
        self.assertEqual(stories.missing(self.needs()), 7)

    def test_is_a_recording_in_the_speakers_own_voice(self):
        home = os.path.join(self.sample, "voices", "pat")
        add_take(self.sample, LINE, set_voice(home, "first"))
        self.assertEqual(self.needs()["recorded"], 1)
        set_voice(home, "second")
        self.assertEqual(self.needs()["recorded"], 0)
        add_take(self.sample, LINE, "hash of second", n=2, limit=True)
        self.assertEqual(self.needs()["recorded"], 0)
        set_voice(home, "first")
        self.assertEqual(self.needs()["recorded"], 1)

    def test_has_the_commanders_voice_in_the_story_and_no_portrait_of_theirs(self):
        needs = self.needs(voices=[{"speaker": "cmdr"}])
        self.assertEqual([voice["there"] for voice in needs["voices"]], [False])
        set_voice(os.path.join(self.sample, "voices", "cmdr"), "cmdr")
        needs = self.needs(voices=[{"speaker": "cmdr"}])
        self.assertEqual([voice["there"] for voice in needs["voices"]], [True])
        self.assertEqual([portrait["id"] for portrait in needs["portraits"]], ["pat"])
        self.assertEqual(stories.speaker_name(report(), "cmdr"), "Commander")

    def test_keeps_a_voice_missing_while_the_core_is_not_named(self):
        self.assertFalse(self.needs(voices=[{"speaker": "core"}])["voices"][0]["there"])


class TheGenres(FolderCase):
    def test_are_the_headings_of_the_templates_genre_section(self):
        template = os.path.join(REPOSITORY, "tools", "D47.StoryBuild", "story-template.md")
        found = stories.genres(template)
        self.assertEqual(len(found), 10)
        self.assertIn("Whydunit", found)
