"""Reads the prose a story is converted from, and compares its words with the words spoken in the story.

    python prose.py text PROSE
    python prose.py compare PROSE REPORT [--commander NAME]...

`text` prints the prose as plain text. `compare` prints every word that the story drops, adds or changes. PROSE is a .md, .txt
or .docx file. REPORT is what `d47-story-build check <story folder> --json` printed. Each `--commander` is a name that the
prose has for the Commander. A placeholder for the Commander's name, such as {commander-last}, is compared as it is written.

A note in brackets that begins with "Unfinished", such as [Unfinished: more chapters to come], ends the prose at the end of the
chapter it is in. Both commands leave out what follows, and say so on standard error.
"""

import argparse
import dataclasses
import difflib
import json
import os
import re
import subprocess
import sys
import unicodedata

FILTER = os.path.join(os.path.dirname(os.path.abspath(__file__)), "docx.lua")

COMMANDER = "Commander"

# How many words are shown either side of a difference.
AROUND = 5

_INVISIBLE = re.compile("[\u00ad\u200b-\u200d\u2060\ufeff]")
_COMMENT = re.compile(r"<!--(.*?)-->", re.DOTALL)
_LINK = re.compile(r"!?\[([^\[\]\n]*)\]\([^()\s]+\)")
# A note ends in the paragraph it starts in.
_NOTE = re.compile(r"(?<!\\)\[((?:[^\[\]\n]|\n(?!\s*\n))*)\]")
_HEADING = re.compile(r"^ {0,3}#{1,6}[ \t]+(.*?)[ \t#]*$", re.MULTILINE)
_UNFINISHED = re.compile(r"\s*unfinished\s*(?:[^\w\s]|$)", re.IGNORECASE)
_CHAPTER = re.compile(r"chapter\b", re.IGNORECASE)
_ESCAPE = re.compile(r"\\([!-/:-@\[-`{-~])")
_EMPHASIS = re.compile(r"\*|(?<![^\W_])_+|_+(?![^\W_])")
_WORD = re.compile(r"\{commander(?:-first|-last)?\}(?:['’ʼ][sS])?|[^\W_]+(?:(?:['’ʼ‐‑-]|(?<=\d)[.,:](?=\d))[^\W_]+)*|[%&@#/+$£€¥°§]")
_POSSESSIVE = re.compile(r"(.+?)('s|'S)?")


class Unreadable(Exception):
    """The prose cannot be read. The message is for the author."""


@dataclasses.dataclass(frozen=True)
class Word:
    """A word from `start` to `end` of its text. `key` is what it is compared by, `name` is whether it is a name that the
    prose has for the Commander, and `placeholder` whether it is a placeholder for the Commander's name."""

    key: str
    start: int
    end: int
    name: bool = False
    placeholder: bool = False


@dataclasses.dataclass
class Comparison:
    """Each difference is a line number of the prose and the words around it, with what changed in marks. A heading or a note
    is a line number and its words."""

    written: int
    spoken: int
    dropped: list = dataclasses.field(default_factory=list)
    added: list = dataclasses.field(default_factory=list)
    changed: list = dataclasses.field(default_factory=list)
    renamed: list = dataclasses.field(default_factory=list)
    headings: list = dataclasses.field(default_factory=list)
    notes: list = dataclasses.field(default_factory=list)


def read(path):
    """The prose as plain text. A paragraph of a Word document is one line."""
    kind = os.path.splitext(path)[1].lower()
    if kind not in (".md", ".txt", ".docx"):
        raise Unreadable(f"{os.path.basename(path)} is not a .md, .txt or .docx file.")
    if kind != ".docx":
        with open(path, "rb") as file:
            return decode(file.read())
    try:
        done = subprocess.run(["pandoc", "--from=docx", "--to=plain", "--wrap=none", f"--lua-filter={FILTER}", path],
                              capture_output=True, encoding="utf-8", check=False, stdin=subprocess.DEVNULL)
    except OSError as e:
        raise Unreadable(f"pandoc, which reads Word documents, did not run: {e}") from None
    if done.returncode != 0:
        raise Unreadable(done.stderr.strip() or f"pandoc ended with code {done.returncode}.")
    return done.stdout


def decode(data):
    """The text of a file saved as UTF-8, UTF-16 or the Windows code page."""
    if data.startswith((b"\xff\xfe", b"\xfe\xff")):
        text = data.decode("utf-16")
    else:
        try:
            text = data.decode("utf-8-sig")
        except UnicodeDecodeError:
            text = data.decode("cp1252", "replace")
    return text.replace("\r\n", "\n").replace("\r", "\n")


def published(prose):
    """The prose up to the end of the chapter that has the first "Unfinished" note, and a sentence that says where that is. All of
    the prose and None without such a note. The chapter's heading is the one the note is under that begins with "Chapter", or the
    last one before the note when none does. The chapter ends at the next heading that is not below its own."""
    text = _LINK.sub(_blank, _COMMENT.sub(_blank, prose))
    note = next((note for note in _NOTE.finditer(text) if _UNFINISHED.match(note.group(1))), None)
    if note is None:
        return prose, None
    headings = [heading for heading in _HEADING.finditer(text) if heading.group(1)]
    above = [heading for heading in headings if heading.start() <= note.start()]
    below = [heading for heading in headings if heading.start() > note.start()]
    around = []
    for heading in reversed(above):
        if not around or _level(heading) < _level(around[-1]):
            around.append(heading)
    own = next((heading for heading in around if _CHAPTER.match(heading.group(1))), around[0] if around else None)
    level = _level(own) if own else 6
    chapter = f'"{own.group(1)}"' if own else "the text before the first heading"
    at = f'The "Unfinished" note on line {_line(text, note.start())} is in {chapter}.'
    end = next((heading.start() for heading in below if _level(heading) <= level), None)
    if end is None:
        return prose, f"{at} No later chapter follows it, so nothing is left out."
    left = "".join(f"\n  line {_line(text, heading.start())}: {heading.group(1)}" for heading in below if heading.start() >= end)
    return prose[:end], f"{at} Everything from line {_line(text, end)} on is left out:{left}"


def _blank(match):
    """Spaces in place of a match, with its line breaks kept."""
    return re.sub(r"[^\n]", " ", match.group())


def _level(heading):
    return len(heading.group().split()[0])


def _line(text, at):
    return text.count("\n", 0, at) + 1


def spoken_lines(report):
    """The words of every spoken line in a check's report, in the order they are said, with their placeholders."""
    return [line.get("withName") or line["text"] for chapter in report["chapters"] for line in chapter["lines"]]


def compare(prose, lines, names=()):
    """How the spoken `lines` differ from `prose`. `names` are the prose's names for the Commander, which are spoken as
    "Commander" or "the Commander". A placeholder kept as it is written is listed with them. Headings and bracketed notes are
    not spoken, and are listed apart."""
    text, headings, notes = _speakable(prose)
    said = "\n".join(_plain(line) for line in lines)
    old, new = _named(_words(text), names), _words(said)
    found = Comparison(len(old), len(new), headings=headings, notes=notes)
    with_the = set()

    matcher = difflib.SequenceMatcher(None, [word.key for word in old], [word.key for word in new], autojunk=False)
    for kind, i1, i2, j1, j2 in matcher.get_opcodes():
        if kind == "equal":
            found.renamed += [_kept(text, old, at) if old[at].placeholder
                              else _shown(text, old, at, at + 1, _slice(said, new, j1 + at - i1, j1 + at - i1 + 1))
                              for at in range(i1, i2) if (old[at].name or old[at].placeholder) and at not in with_the]
            continue
        if _gains_the(old, i1, i2, new, j1, j2):
            j2 -= 1
            with_the.add(i2)
            found.renamed.append(_shown(text, old, i2, i2 + 1, _slice(said, new, j2, j2 + 2)))
        # A name that is also a word, such as Will, is the same in both where the prose means the word.
        while i1 < i2 and j1 < j2 and _raw(text, old[i1]) == new[j1].key:
            i1, j1 = i1 + 1, j1 + 1
        while i1 < i2 and j1 < j2 and _raw(text, old[i2 - 1]) == new[j2 - 1].key:
            i2, j2 = i2 - 1, j2 - 1
        if i1 < i2 or j1 < j2:
            group = found.added if i1 == i2 else found.dropped if j1 == j2 else found.changed
            group.append(_shown(text, old, i1, i2, _slice(said, new, j1, j2)))
    return found


def describe(found):
    """What `compare` prints."""
    parts = [f"{found.written:,} words in the prose, {found.spoken:,} words spoken."]
    for title, group in (("Dropped", found.dropped), ("Added", found.added), ("Changed", found.changed),
                         ("Names for the Commander", found.renamed), ("Headings, not spoken", found.headings),
                         ("Notes in brackets, not spoken", found.notes)):
        parts.append("\n".join([f"{title}: {len(group) or 'none'}", *(f"  line {line}: {words}" for line, words in group)]))
    return "\n\n".join(parts) + "\n"


def _speakable(prose):
    """The prose without its headings, notes and marks, every word still on its line, then the headings and the notes."""
    text = _INVISIBLE.sub("", unicodedata.normalize("NFC", prose))
    headings, notes = [], []

    def taken(pattern, group):
        def take(match):
            group.append((text.count("\n", 0, match.start()) + 1, " ".join(match.group(1).split())))
            return " " + "\n" * match.group().count("\n")
        return pattern.sub(take, text)

    text = taken(_COMMENT, notes)
    text = _LINK.sub(r"\1", text)
    text = taken(_HEADING, headings)
    text = taken(_NOTE, notes)
    return _EMPHASIS.sub("", _ESCAPE.sub(r"\1", text)), headings, sorted(notes)


def _plain(line):
    return _EMPHASIS.sub("", _INVISIBLE.sub("", unicodedata.normalize("NFC", line)))


def _words(text):
    return [Word(_key(match.group()), match.start(), match.end(), placeholder=match.group().startswith("{"))
            for match in _WORD.finditer(text)]


def _key(word):
    return re.sub("[‐‑]", "-", re.sub("[’ʼ]", "'", word))


def _raw(text, word):
    return _key(text[word.start:word.end])


def _slice(text, words, first, last):
    """The text from `words[first]` up to `words[last]`, which is not in it."""
    return " ".join(text[words[first].start:words[last - 1].end].split()) if first < last else ""


def _named(words, names):
    """`words` with each of the Commander's `names` made one word that is compared as "Commander"."""
    wanted = {tuple(word.key for word in _words(name)) for name in names} - {()}
    wanted |= {(COMMANDER, *name) for name in wanted}
    wanted |= {tuple(word.upper() for word in name) for name in wanted}
    named, at = [], 0
    while at < len(words):
        for name in sorted(wanted, key=len, reverse=True):
            there = [word.key for word in words[at:at + len(name)]]
            last, possessive = _POSSESSIVE.fullmatch(there[-1]).groups()
            if (*there[:-1], last) == name:
                named.append(Word(COMMANDER + (possessive or "").lower(), words[at].start, words[at + len(name) - 1].end, name=True))
                at += len(name)
                break
        else:
            named.append(words[at])
            at += 1
    return named


def _gains_the(old, i1, i2, new, j1, j2):
    """Whether a difference ends with a "the" that was put before the Commander's name."""
    return (j1 < j2 and i2 < len(old) and old[i2].name and new[j2 - 1].key.lower() == "the"
            and not (i1 < i2 and old[i2 - 1].key.lower() == "the"))


def _shown(text, words, first, last, said):
    """The line that `words[first:last]` is on, and the words around it, with those marked as gone and `said` as new."""
    start = words[first].start if first < len(words) else len(text)
    end = words[last - 1].end if first < last else start
    before = text[words[max(0, first - AROUND)].start:start] if first > 0 else ""
    after = text[end:words[min(len(words), last + AROUND) - 1].end] if last < len(words) else ""
    marked = ([f"[-{text[start:end]}-]"] if first < last else []) + ([f"[+{said}+]"] if said else [])
    space = " " if first == last else ""
    return text.count("\n", 0, start) + 1, " ".join(f"{before}{space}{' '.join(marked)}{space}{after}".split())


def _kept(text, words, at):
    """The line that the placeholder `words[at]` is on, and the words around it, unmarked."""
    first, last = max(0, at - AROUND), min(len(words), at + AROUND + 1) - 1
    return text.count("\n", 0, words[at].start) + 1, " ".join(text[words[first].start:words[last].end].split())


def main(arguments):
    parser = argparse.ArgumentParser(prog="prose.py", description="Compares the prose of a story with its spoken lines.")
    commands = parser.add_subparsers(dest="command", required=True)
    commands.add_parser("text").add_argument("prose")
    comparing = commands.add_parser("compare")
    comparing.add_argument("prose")
    comparing.add_argument("report")
    comparing.add_argument("--commander", action="append", default=[], metavar="NAME")
    options = parser.parse_args(arguments)

    sys.stdout.reconfigure(encoding="utf-8")
    sys.stderr.reconfigure(encoding="utf-8")
    try:
        prose, stopped = published(read(options.prose))
        if stopped:
            print(stopped, file=sys.stderr)
        if options.command == "text":
            sys.stdout.write(prose)
            return 0
        with open(options.report, "rb") as file:
            lines = spoken_lines(json.loads(decode(file.read())))
    except (OSError, ValueError, Unreadable) as e:
        print(e, file=sys.stderr)
        return 1
    sys.stdout.write(describe(compare(prose, lines, options.commander)))
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
