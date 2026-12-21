import os
import tempfile
import unittest
import zipfile

import prose

WORD = "http://schemas.openxmlformats.org/wordprocessingml/2006/main"


def differences(written, *lines, names=()):
    found = prose.compare(written, lines, names)
    return {kind: [words for _, words in getattr(found, kind)] for kind in ("dropped", "added", "changed") if getattr(found, kind)}


class TheWordsOfAStory(unittest.TestCase):
    def test_are_the_same_when_only_marks_and_quotes_differ(self):
        self.assertEqual(differences(
            "The *old* station’s lights — all **12,500** of them — went out.\n\n“Who’s there?”\n\n***\n\n_Nobody_ answered\\.",
            "The old station's lights, all 12,500 of them, went out.", "Who's there?", "Nobody answered."), {})

    def test_are_listed_when_dropped_added_or_changed(self):
        self.assertEqual(
            differences("One two three four five six seven eight nine ten.", "One two four five", "six seventh eight and nine ten."),
            {"dropped": ["One two [-three-] four five six seven eight"],
             "changed": ["two three four five six [-seven-] [+seventh+] eight nine ten"],
             "added": ["four five six seven eight [+and+] nine ten"]})

    def test_are_listed_when_said_in_another_order(self):
        found = prose.compare("First part here.\n\nSecond bit there.", ["Second bit there.", "First part here."])
        self.assertEqual((len(found.dropped), len(found.added)), (1, 1))

    def test_are_listed_when_only_their_capitals_change(self):
        self.assertEqual(differences("Wait and see.", "Wait", "And see."), {"changed": ["Wait [-and-] [+And+] see"]})

    def test_are_listed_at_either_end(self):
        self.assertEqual(differences("Now go.", "Right, now go."), {"changed": ["[-Now-] [+Right, now+] go"]})
        self.assertEqual(differences("Go now.", "Go now. Please."), {"added": ["Go now. [+Please+]"]})
        self.assertEqual(differences("", "Go."), {"added": ["[+Go+]"]})
        self.assertEqual(differences("Go."), {"dropped": ["[-Go-]"]})

    def test_include_a_symbol_that_is_spoken(self):
        self.assertEqual(differences("Hull at 5%.", "Hull at 5."), {"dropped": ["Hull at 5[-%-]"]})

    def test_include_the_tag_that_says_who_spoke(self):
        self.assertEqual(differences('"Dock it," Ann said, "and wait."', "Dock it, and wait."),
                         {"dropped": ['Dock it," [-Ann said-], "and wait']})

    def test_are_given_with_their_line_of_the_prose(self):
        found = prose.compare("# Title\n\n[a note\nover two lines]\n\nOne two.\n\nThree four.", ["One two.", "Three."])
        self.assertEqual(found.dropped, [(8, "One two. Three [-four-]")])


class TheCommandersName(unittest.TestCase):
    def test_becomes_commander(self):
        written = "Vex Orrin waited. “Vex,” she said, “it is Vex’s ship.”"
        found = prose.compare(written, ["The Commander waited.", "Commander, it is the Commander's ship."], ["Vex Orrin", "Vex"])
        self.assertEqual([words for _, words in found.renamed], [
            "[-Vex Orrin-] [+The Commander+] waited. “Vex,” she said, “it",
            "Vex Orrin waited. “[-Vex-] [+Commander+],” she said, “it is Vex’s",
            "Vex,” she said, “it is [-Vex’s-] [+the Commander's+] ship"])
        self.assertEqual([words for _, words in found.dropped], ["Vex Orrin waited. “Vex,” [-she said-], “it is Vex’s ship"])
        self.assertEqual((found.added, found.changed), ([], []))

    def test_is_taken_with_the_rank_before_it(self):
        self.assertEqual(differences("Good luck, Commander Vex.", "Good luck, Commander.", names=["Vex"]), {})

    def test_left_in_a_line_is_not_counted_as_changed(self):
        found = prose.compare("Will you go? Will went.", ["Will you go?", "The Commander went."], ["Will"])
        self.assertEqual((found.dropped, found.added, found.changed), ([], [], []))
        self.assertEqual(len(found.renamed), 1)

    def test_written_as_a_placeholder_is_kept_and_listed(self):
        found = prose.compare("Vex docked. “Welcome back, {commander-last}.” It is {commander}’s ship.",
                              ["The Commander docked.", "Welcome back, {commander-last}.", "It is {commander}'s ship."], ["Vex"])
        self.assertEqual((found.dropped, found.added, found.changed), ([], [], []))
        self.assertEqual([words for _, words in found.renamed], [
            "[-Vex-] [+The Commander+] docked. “Welcome back, {commander-last}.” It",
            "Vex docked. “Welcome back, {commander-last}.” It is {commander}’s ship",
            "Welcome back, {commander-last}.” It is {commander}’s ship"])

    def test_written_as_a_placeholder_and_spoken_as_commander_is_a_change(self):
        self.assertEqual(differences("Hi, {commander-first}.", "Hi, Commander."),
                         {"changed": ["Hi, [-{commander-first}-] [+Commander+]"]})

    def test_written_out_does_not_become_a_placeholder(self):
        self.assertEqual(differences("Hi, Vex.", "Hi, {commander-first}.", names=["Vex"]),
                         {"changed": ["Hi, [-Vex-] [+{commander-first}+]"]})

    def test_changed_to_anything_else_is_a_change(self):
        self.assertEqual(differences("Then Vex went.", "Then he went.", names=["Vex"]), {"changed": ["Then [-Vex-] [+he+] went"]})


class WhatIsNotSpoken(unittest.TestCase):
    def test_is_listed_apart(self):
        found = prose.compare("# One\n\nHe left.\n\n[dock at Placeholder Port,\nPlaceholder]\n\n<!-- later -->\n\n## Two\n\nShe stayed.",
                              ["He left.", "She stayed."])
        self.assertEqual(found.headings, [(1, "One"), (10, "Two")])
        self.assertEqual(found.notes, [(5, "dock at Placeholder Port, Placeholder"), (8, "later")])
        self.assertEqual((found.dropped, found.added, found.changed), ([], [], []))

    def test_is_not_a_link_or_a_bracket_left_open(self):
        self.assertEqual(differences("See [the port](https://example.com) now.", "See the port now."), {})
        self.assertEqual(differences("He [left.\n\nShe] stayed.", "He left.", "She stayed."), {})


class AnUnfinishedStory(unittest.TestCase):
    def test_stops_at_the_end_of_the_chapter_with_the_note(self):
        kept = "# Story\n\n## One\n\nHe left.\n\n## Two\n\nShe stayed.\n\n[Unfinished: more to come]\n\nShe slept.\n\n"
        text, stopped = prose.published(f"{kept}## Three\n\nLater.\n\n# Part two\n\n## Four\n\nLast.")
        self.assertEqual(text, kept)
        self.assertEqual(stopped, 'The "Unfinished" note on line 11 is in "Two". Everything from line 15 on is left out:\n'
                                  "  line 15: Three\n  line 19: Part two\n  line 21: Four")

    def test_keeps_the_headings_below_the_chapter_and_stops_at_one_above_it(self):
        kept = "## One\n\n[UNFINISHED]\n\n### A scene\n\nHe left.\n\n"
        self.assertEqual(prose.published(f"{kept}# Part two\n\nLater.")[0], kept)

    def test_keeps_the_later_scenes_of_a_chapter_whose_heading_says_chapter(self):
        kept = "# Part one\n\n## Chapter 1\n\n### Morning\n\n[Unfinished]\n\n### Evening\n\nShe slept.\n\n"
        self.assertEqual(prose.published(f"{kept}## Chapter 2\n\nLater.")[0], kept)

    def test_does_not_take_a_chapter_that_ended_before_the_note(self):
        kept = "## Chapter 1\n\nHe left.\n\n# Epilogue\n\n[Unfinished]\n\n## A scene\n\nShe slept.\n\n"
        self.assertEqual(prose.published(f"{kept}# Part two\n\nLater.")[0], kept)

    def test_may_have_its_note_in_the_heading_or_above_every_heading(self):
        for kept in ("## One [unfinished]\n\nHe left.\n\n", "He left. [Unfinished.]\n\n"):
            self.assertEqual(prose.published(f"{kept}## Two\n\nLater.")[0], kept)

    def test_is_whole_when_no_chapter_follows(self):
        text, stopped = prose.published("## One\n\nHe left.\n\n[Unfinished]")
        self.assertEqual(text, "## One\n\nHe left.\n\n[Unfinished]")
        self.assertIn("nothing is left out", stopped)

    def test_is_marked_by_nothing_else(self):
        for words in ("[scan the unfinished station]", "[Unfinished station: scan it]", "Unfinished: more.",
                      "<!-- [Unfinished] -->", "[Unfinished](https://example.com)"):
            written = f"## One\n\n{words}\n\n## Two\n\nLater."
            self.assertEqual(prose.published(written), (written, None))


class TheReport(unittest.TestCase):
    def test_gives_the_lines_in_the_order_they_are_said(self):
        chapters = [{"lines": [{"text": "One."}, {"text": "Two."}]}, {"lines": [{"text": "Three."}]}]
        self.assertEqual(prose.spoken_lines({"chapters": chapters}), ["One.", "Two.", "Three."])

    def test_gives_a_line_with_its_placeholders(self):
        chapters = [{"lines": [{"text": "Hi, Commander.", "withName": "Hi, {commander-last}."}]}]
        self.assertEqual(prose.spoken_lines({"chapters": chapters}), ["Hi, {commander-last}."])

    def test_is_printed_with_every_difference(self):
        self.assertEqual(
            prose.describe(prose.compare("# A\n\nVex went home.", ["The Commander went."], ["Vex"])),
            "3 words in the prose, 3 words spoken.\n\n"
            "Dropped: 1\n  line 3: Vex went [-home-]\n\n"
            "Added: none\n\nChanged: none\n\n"
            "Names for the Commander: 1\n  line 3: [-Vex-] [+The Commander+] went home\n\n"
            "Headings, not spoken: 1\n  line 1: A\n\n"
            "Notes in brackets, not spoken: none\n")


class AFileOfProse(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.folder = folder.name

    def write(self, name, data):
        path = os.path.join(self.folder, name)
        with open(path, "wb") as file:
            file.write(data)
        return path

    def test_is_read_however_it_was_saved(self):
        for data in ("“Hi”\r\n".encode("utf-8"), "“Hi”\r\n".encode("utf-8-sig"), "“Hi”\r\n".encode("utf-16"), "“Hi”\r\n".encode("cp1252")):
            for name in ("a.md", "a.TXT"):
                self.assertEqual(prose.read(self.write(name, data)), "“Hi”\n")

    def test_is_refused_when_it_is_another_kind(self):
        with self.assertRaises(prose.Unreadable):
            prose.read(self.write("a.pdf", b""))

    def test_is_read_from_word_with_its_title_headings_and_notes(self):
        def paragraph(words, style=""):
            styled = f'<w:pPr><w:pStyle w:val="{style}"/></w:pPr>' if style else ""
            return f'<w:p>{styled}<w:r><w:t xml:space="preserve">{words}</w:t></w:r></w:p>'

        body = "".join([paragraph("A title", "Title"), paragraph("Part one", "Heading1"),
                        paragraph("“It’s 5% *here*, {commander-last},” he said."), paragraph("[dock at A_B Port, Place]")])
        styles = "".join(f'<w:style w:type="paragraph" w:styleId="{style}"><w:name w:val="{name}"/></w:style>'
                         for style, name in (("Title", "Title"), ("Heading1", "heading 1")))
        path = os.path.join(self.folder, "a.docx")
        with zipfile.ZipFile(path, "w") as file:
            file.writestr("[Content_Types].xml", (
                '<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">'
                '<Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>'
                '<Default Extension="xml" ContentType="application/xml"/>'
                '<Override PartName="/word/document.xml" ContentType='
                '"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml"/></Types>'))
            file.writestr("_rels/.rels", (
                '<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="r1" Type='
                '"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="word/document.xml"/>'
                '</Relationships>'))
            file.writestr("word/_rels/document.xml.rels", (
                '<Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="r1" Type='
                '"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/></Relationships>'))
            file.writestr("word/styles.xml", f'<w:styles xmlns:w="{WORD}">{styles}</w:styles>')
            file.writestr("word/document.xml", f'<w:document xmlns:w="{WORD}"><w:body>{body}</w:body></w:document>')
        self.assertEqual([line for line in prose.read(path).split("\n") if line],
                         ["# A title", "# Part one", "“It’s 5% *here*, {commander-last},” he said.", "[dock at A_B Port, Place]"])


if __name__ == "__main__":
    unittest.main()
