"""What a picture's prompt and its chosen portraits start as, from the words that `story.md` has for the picture."""

import re

import pictures
import stories
import studio

PORTRAIT = "Photorealistic head and shoulders portrait."
PICTURE = "Photorealistic."
ORDER = ("first", "second")


def start(kind, words, cast, members):
    """The prompt and the ids of the portraits that a picture of `kind` starts with. `cast` is the story's cast in the check's
    report. `members` is who can be chosen, in the order the model is shown their portraits."""
    if not words:
        return "", []
    if kind == pictures.CAST:
        return f"{PORTRAIT} {words}", []
    people = [{"id": stories.COMMANDER, "name": "Commander"}, *cast]
    named = [(at, person) for person in people if (at := _first(words, person)) is not None]
    named = [person for _, person in sorted(named, key=lambda found: found[0])]
    there = [member["id"] for member in members]
    first = [person["id"] for person in named if person["id"] in there][:studio.MOST_PORTRAITS]
    chosen = [member for member in members if member["id"] in first]
    lines = [f"{PICTURE} {words}"]
    lines += [f"{'The ' if member['id'] == stories.COMMANDER else ''}{member['name']} is the person in the {ORDER[at]} reference image."
              for at, member in enumerate(chosen)]
    lines += [f"{person['name'] or person['id']}: {person['looks']}" for person in named
              if person["id"] not in first and person.get("looks")]
    return "\n".join(lines), [member["id"] for member in chosen]


def _first(words, person):
    """Where `words` first has the person's id or full name as whole words, or None. A hyphen joins a word, as it does in an id."""
    names = "|".join(re.escape(name) for name in (person["id"], person["name"]) if name)
    found = re.search(rf"(?<!\w)(?<!\w-)(?:{names})(?!-?\w)", words, re.IGNORECASE)
    return found and found.start()
