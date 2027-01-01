#!/usr/bin/env python3
"""Regenerate d47's engineer directory.

Not part of the build. Its output is committed as
`src/D47.Core/Knowledge/Engineers.tsv` and shipped as an embedded resource; the app never
runs this and never reaches the network for it. Run it when Frontier adds an engineer or
moves one:

    python tools/gen-engineers.py

What it answers
---------------
Phase 14 asks where each engineer is and what they grade. Neither is in the journal: the
journal reports this Commander's *progress* with an engineer, and says nothing about where
they live or what they offer until you have already been there.

Three sources, and each is the authority on exactly one thing
------------------------------------------------------------
`EDCD/FDevIDs` `engineers.csv` is the identity: the engineer id the journal writes, their
name, the id64 of their system and the market id of their base. It carries no names for
either place.

`spansh.co.uk` turns those two ids into names. `api/system/<id64>` answers with the system
and its stations, and the station whose `market_id` matches is the base. This is the one
network call the generator makes per engineer, and it is made *here* rather than at runtime
precisely so a Commander asking "where is Farseer" gets an answer with no network at all.

`msarilar/EDEngineer` (MIT) `blueprints.json` is what they grade: every blueprint carries
the engineers who offer it and the grade it goes to, so grouping by engineer gives their
speciality list and the top grade they reach in each.

The referral chain, and the one place a source is overruled
-----------------------------------------------------------
The phase asks for "who in the chain of unlocks", and the reason this script once had no answer
was recorded as a verdict when it was only a fact about three files: FDevIDs has no unlock
column, coriolis carries blueprints and not requirements, and EDEngineer's ship rows name only
the engineer being unlocked. All true, and none of it about the world.

`EDDiscovery/EliteDangerousCore` `Items/Engineers.cs` has the graph — **C# source rather than
data**, so it is a regex over `new EngineeringInfo(...)` initialisers with a hard assertion of
38 rows. Without that assertion the failure mode is a table that half-populates and reads as
correct: d47 saying an engineer has no referrer when the parse simply missed the line.

`EngineeringInfo`'s own reputation field is read and discarded: it states the mechanic, not a fact
about the engineer, and the mechanic is the same for every one of them.

**Bill Turner is overruled.** EDDiscovery calls him "Common knowledge"; the Fandom engineer
table says Selene Jean, and a journal trace decides it in the wiki's favour — see
`docs/spikes/journal-corpus-engineering.md` §4. The two sources agree on the other 37, so the
one disagreement is stated in the code rather than silently patched.

Where each engineer is, as a number
-----------------------------------
Phase 28 ranks engineers by how far away they are, and a ranking that reaches the network is a
ranking that fails in flight and fails offline. So the coordinates ship in the table and the
distance becomes arithmetic — `IGalaxyService.DistanceAsync` computes the same figure correctly
and is an async service call, which is the wrong shape for something evaluated for every engineer
every time a plan moves.

**Two sources already in this script, and they have to agree.** spansh's system record carries
`x`, `y` and `z` beside the name already being read out of it, and EDDiscovery's `EngineeringInfo`
carries three coordinates this script used to parse and throw away. Elite's coordinates sit on a
1/32 ly grid and both sources state them exactly, so a difference wider than one grid step is not
rounding — it is two sources describing different places, and the run stops rather than shipping a
distance nobody can check. `--corpus` adds Frontier's own `StarPos` as a third opinion wherever the
Commander has been there, and Frontier wins.

**The on-foot chain states no grade, and is not given one.** Ship referrals read "From Hera Tani
(grade 3-4)"; Odyssey referrals read "From Domino Green" and nothing more, because those unlock
on a count of modifications rather than on a grade. Defaulting them to 3 would invent a
requirement the game does not have. One engineer, Yi Shen, names three referrers and any will do.
"""

import argparse
import csv
import io
import json
import re
import urllib.request
from collections import defaultdict
from pathlib import Path

FDEV_IDS = "https://raw.githubusercontent.com/EDCD/FDevIDs/master/engineers.csv"

BLUEPRINTS = ("https://raw.githubusercontent.com/msarilar/EDEngineer/master/"
              "EDEngineer/Resources/Data/blueprints.json")

SPANSH_SYSTEM = "https://spansh.co.uk/api/system/{id64}"

# Pinned, because this one is C# source rather than a data file with a schema: the referral
# graph is parsed out of `new EngineeringInfo(...)` initialisers, and a restructure upstream
# would change what the regex means rather than break it. Bump deliberately.
EDDISCOVERY_COMMIT = "459d01dc2bccf688019c2f8e45c3909277a4e316"

EDDISCOVERY = (
    f"https://raw.githubusercontent.com/EDDiscovery/EliteDangerousCore/{EDDISCOVERY_COMMIT}"
    "/EliteDangerous/FrontierData/Items/Engineers.cs"
)

# Every engineer in the game. A hard assertion rather than a sanity check: this is a regex over
# somebody's source code, and the failure mode without it is a table that half-populates and
# looks fine — d47 saying an engineer has no referrer when it simply failed to read the line.
EXPECTED_ENGINEERS = 38

OUTPUT = Path(__file__).resolve().parent.parent / "src" / "D47.Core" / "Knowledge" / "Engineers.tsv"
MATERIALS = Path(__file__).resolve().parent.parent / "src" / "D47.Core" / "Knowledge" / "Materials.tsv"
SPECIFICATIONS = Path(__file__).resolve().parent.parent / "src" / "D47.Core" / "Knowledge" / "EliteSpecifications.tsv"

COLUMNS = [
    "id", "name", "system", "station", "tribute", "specialities",
    "referred_by", "referral_grade", "body", "discovery", "meeting", "unlock",

    # Appended rather than inserted, so no column index moves under a reader that already
    # shipped.
    "x", "y", "z",

    # Appended after z for the same reason: the game's own prose in `meeting` and `unlock`
    # cannot be parsed at runtime, so these two carry the same fact as a fixed grammar
    # `UnlockTest.Parse` reads instead. Empty where the prose states nothing this generator
    # can turn into a test — see MEETING_TEST_REASONS and UNLOCK_TEST_REASONS below.
    "meeting_test", "unlock_test",
]

# Rank event keys `Rank` writes, in order, lower case for lookup. "Elite" tops three of the five
# and is never itself a meeting requirement in the corpus, but the table is complete rather than
# trimmed to what is used today.
RANK_NAMES = {
    "Combat": ["harmless", "mostly harmless", "novice", "competent", "expert", "master",
               "dangerous", "deadly", "elite"],
    "Trade": ["penniless", "mostly penniless", "peddler", "dealer", "merchant", "broker",
              "entrepreneur", "tycoon", "elite"],
    "Explore": ["aimless", "mostly aimless", "scout", "surveyor", "trailblazer", "pathfinder",
                "ranger", "pioneer", "elite"],
    "Empire": ["none", "outsider", "serf", "master", "squire", "knight", "lord", "baron",
               "viscount", "count", "earl", "marquis", "duke", "prince", "king"],
    "Federation": ["none", "recruit", "cadet", "midshipman", "petty officer",
                   "chief petty officer", "warrant officer", "ensign", "lieutenant",
                   "lt commander", "post commander", "post captain", "rear admiral",
                   "vice admiral", "admiral"],
}

# "Gain combat rank Competent or higher." — the career named in the sentence itself.
RANK_CAREER_PROSE = {"combat": "Combat", "trade": "Trade", "exploration": "Explore"}
RANK_CAREER_RE = re.compile(
    r"Gain (combat|trade|exploration) rank ([A-Za-z ]+?) or higher\.", re.IGNORECASE)

# "Gain rank Outsider or higher with the Empire." / "...with the Federal Navy." — the career
# named as a faction instead, because the journal's own `Rank` event does the same.
RANK_FACTION_PROSE = {"empire": "Empire", "federal navy": "Federation"}
RANK_FACTION_RE = re.compile(
    r"Gain rank ([A-Za-z ]+?) or higher with the (Empire|Federal Navy)\.", re.IGNORECASE)

# Every band `EngineerStanding`'s reputation can name, in ascending order.
BANDS = ["hostile", "unfriendly", "neutral", "cordial", "friendly", "allied"]

REPUTATION_AT_MOST_RE = re.compile(
    r"Reach (\w+) reputation or lower with (?:the )?([^.]+)\.", re.IGNORECASE)
REPUTATION_EITHER_RE = re.compile(
    r"Gain (\w+) or (\w+) status with (?:the )?([^.]+)\.", re.IGNORECASE)
REPUTATION_REACH_RE = re.compile(
    r"Reach (\w+) reputation with (?:the )?([^.]+)\.", re.IGNORECASE)
REPUTATION_STATUS_RE = re.compile(
    r"Gain (\w+) status with (?:the )?([^.]+)\.", re.IGNORECASE)
REPUTATION_BARE_RE = re.compile(
    r"^(\w+) with (?:the )?([^.]+)\.$", re.IGNORECASE)

# A small set of patterns, one per statistic the corpus's `Statistics` event is known to carry
# that also matches an engineer's prose exactly. Not a general parser of arbitrary figures —
# each entry is a phrase this generator recognises, not a grammar it infers.
STATISTIC_PATTERNS = [
    (re.compile(r"maximum distance from your career start location of at least ([\d,]+) light years",
                re.IGNORECASE),
     "Exploration.Greatest_Distance_From_Start", lambda n: n),
    (re.compile(r"travel at least ([\d,]+) light years in shuttles", re.IGNORECASE),
     "Exploration.Shuttle_Distance_Travelled", lambda n: n),
    (re.compile(r"earn more than ([\d,]+) combat bonds", re.IGNORECASE),
     "Combat.Combat_Bonds", lambda n: n + 1),
    (re.compile(r"traded in over ([\d,]+) markets", re.IGNORECASE),
     "Trading.Markets_Traded_With", lambda n: n + 1),
    (re.compile(r"deal with at least ([\d,]+) black markets", re.IGNORECASE),
     "Smuggling.Black_Markets_Traded_With", lambda n: n),
    (re.compile(r"mine at least ([\d,]+) tons of ore", re.IGNORECASE),
     "Mining.Quantity_Mined", lambda n: n),
    (re.compile(r"earn more than ([\d,]+) bounty vouchers", re.IGNORECASE),
     "Combat.Bounties_Claimed", lambda n: n + 1),
    (re.compile(r"complete ([\d,]+) surface conflict zones", re.IGNORECASE),
     "Combat.ConflictZone_Low_Wins", lambda n: n),
]

# "Provide 50 units of Bromellite." and "Mine 10 units of Osmium." — a delivery or a mined
# quantity, named the same way in every row that has one.
CONTRIBUTION_UNITS_RE = re.compile(
    r"(?:Provide|Mine) ([\d,]+) (?:(?:units?|doses?) of )?([A-Za-z][A-Za-z '\-]*?)\.", re.IGNORECASE)

# "Provide 100,000 credits worth of bounty vouchers." — one figure, no "or". Where the prose
# gives two figures joined by "or" (Juri Ishmaak's combat bonds), this does not match and the
# row is listed with a reason instead: which of the two the game actually wants is not stated.
CONTRIBUTION_CREDITS_RE = re.compile(
    r"^Provide ([\d,]+) credits worth of bounty vouchers\.$", re.IGNORECASE)

# The tribute name a Commander hears is not always the symbol `Materials.tsv` ships it under —
# Frontier's own text for Zacariah Nemo names "Xihe Companions", and the table (from
# EDEngineer's fuller "Xihe Biomorphic Companions") does not relax to the same string. The one
# disagreement is stated here rather than silently patched, the same way BILL_TURNER is above.
TRIBUTE_ALIASES = {"xihecompanions": "xihecompanions"}

# Colonel Bris Dekker's prose names two figures — "1,000,000 or 10,000,000 credits worth of
# federal combat bonds" — but the Commander's own journal settles it: his `EngineerContribution`
# is `Type` Bond, `TotalQuantity` 1000000. Stated here rather than parsed, the same as
# BILL_TURNER above.
BRIS_DEKKER_UNLOCK_OVERRIDE = ("Colonel Bris Dekker", "contribution Bond 1000000")

# Every row this generator's patterns do not turn into a test, with the reason — so a row with
# neither a test nor a reason fails the run rather than shipping silently empty.
# Meetings counted by an event rather than a figure the journal totals, as `tally <missions|sales|visits>
# <at-least> <names|-> [<star system>]`. Missions name journal mission-name stems; sales name
# `Materials.tsv` ship-locker items, resolved to symbols; visits name none. Keyed by relaxed engineer name.
MEETING_TALLIES = {
    "judenavarro": ("missions", 10, ["Mission_OnFoot_Reboot"], None),
    "terravelasquez": ("missions", 6, ["Mission_OnFoot_Heist_Covert"], None),
    "eleanorbresa": ("visits", 5, [], "Colonia"),
    "rosadayette": ("sales", 10, ["Culinary Recipes", "Cocktail Recipes"], "Colonia"),
    "kitfowler": ("sales", 5, ["Opinion Polls"], None),
    "yardenbond": ("sales", 5, ["Smear Campaign Plans"], None),
    "wellingtonbeck": ("sales", 15, ["Multimedia Entertainment", "Classic Entertainment", "Cat Media"], None),
    "odengeiger": ("sales", 20, ["Biological Sample", "Employee Genetic Data", "Genetic Research"], None),
}

MEETING_TEST_REASONS = {
    "marcoqwent": "an invitation, which EngineerProgress already decides",
    "melbrandon": "an invitation, which EngineerProgress already decides",
    "zacariahnemo": "an invitation, which EngineerProgress already decides",
    "yishen": "no matching counter",
}

UNLOCK_TEST_REASONS = {
    "juriishmaak": "two figures in the prose, no contribution in the corpus",
    "thedweller": "a credit payment, no event seen",
    "odengeiger": "no tribute stated",
    "umalaszlo": "no tribute stated",
    "yardenbond": "no tribute stated",
    "yishen": "no tribute stated",
}

# One step of Elite's coordinate grid. Both sources state coordinates exactly, so this is the
# widest two figures can differ and still be one place; past it they are two places. Not a
# tuning constant — it is the resolution of the thing being measured.
GRID = 1 / 32

# Not engineers. EDEngineer uses these to model the Odyssey vendors and synthesis, which sit
# in the same blueprint list and would otherwise appear in the directory as people.
#
# The plan for this step asked for the `@Merchant` rows to be emitted here rather than dropped,
# on the grounds that they are Phase 20's entire on-foot vocabulary. They are — and `Blueprints.tsv`
# already carries all 56 of them as `kind=merchant`, with full recipes, which did not exist when
# that was written. Emitting them a second time would put four pseudo-people into a directory of
# people to duplicate a table that already has them, so the filter stays.
NOT_PEOPLE = "@"

# The blueprint list models an engineer's invitation task as a blueprint of its own, whose
# "ingredients" are the tribute they want. It is not a modification and does not belong in a
# speciality list — but it is the one piece of "who unlocks what" that has a source.
UNLOCK = "Unlock"

# EDEngineer's two on-foot blueprint types.
ON_FOOT = {"Suit", "Weapon"}

# The Odyssey unlock quantities are stale, and they are **stated rather than patched**.
#
# Frontier's 4.0.18.08 notes cut four of them and EDEngineer still carries the pre-patch numbers.
# Correcting them per ingredient was tried and abandoned, because the two sources are not counting
# the same thing: EDEngineer's Odyssey `Unlock` rows are **cumulative along the referral chain** —
# the row that unlocks Kit Fowler carries Domino Green's Push ×5 as well as the Opinion Polls, and
# the row that unlocks Wellington Beck carries Hero Ferrari's Settlement Defence Plans. Frontier's
# notes are per engineer. So EDEngineer's 40 Opinion Polls is not a stale version of Frontier's 5;
# it is a different quantity with a different meaning, and silently replacing one with the other
# would produce a number belonging to neither.
#
# This is the column whose failure wastes a Commander's trip rather than merely their materials, so
# it says so out loud instead. Keyed the way `relax` leaves a name — lower case, no spaces.
TRIBUTE_NOTES = {
    "kitfowler":
        "Frontier's update 4.0.18.08 cut Opinion Polls to 5; this list is EDEngineer's and is "
        "cumulative along the chain, so check it before you fly",
    "yardenbond":
        "Frontier's update 4.0.18.08 cut Smear Campaign Plans to 5",
    "wellingtonbeck":
        "Frontier's update 4.0.18.08 cut Settlement Defence Plans to 5 and the three "
        "entertainment kinds to 15 in total rather than 15 of each",
    "odengeiger":
        "EDEngineer's quantities here predate Frontier's update 4.0.18.08 and no per-engineer "
        "figure was found for them",
}

# The four Colonia engineers are absent from EDEngineer entirely, and they are not data-less: they
# carry the widest modification lists of the thirteen, so a Colonia Commander reaches nearly
# everything through three of them where a Bubble Commander needs nine. Read from the Fandom
# Engineers page at source on 2026-08-15 and recorded in
# docs/spikes/on-foot-engineering-sources.md §6a, because that page answers 402 to an automated
# fetch and so cannot be a source this script reads.
#
# Kept small and kept here rather than being folded into a table pretending EDEngineer supplied it.
# The `colonia` provenance marker is emitted with the row so d47 can say where it came from.
COLONIA = {
    "baltanos": [
        "Combat Movement Speed", "Improved Jump Assist", "Increased Air Reserves",
        "Increased Sprint Duration", "Faster Handling", "Improved Hip Fire Accuracy",
        "Noise Suppressor",
    ],
    "eleanorbresa": [
        "Added Melee Damage", "Damage Resistance", "Extra Ammo Capacity", "Faster Shield Regen",
        "Magazine Size", "Reload Speed", "Stowed Reloading",
    ],
    "rosadayette": [
        "Enhanced Tracking", "Extra Backpack Capacity", "Improved Battery Capacity",
        "Reduced Tool Battery Consumption", "Greater Range", "Scope", "Stability",
    ],
    "yishen": ["Night Vision", "Quieter Footsteps", "Audio Masking", "Headshot Damage"],
}


def relax(name: str) -> str:
    """A name reduced to what two sources can be expected to agree on.

    The id list writes "Tod 'The Blaster' McQuinn" and the blueprint list writes "Tod
    McQuinn". Dropping the quoted nickname and the punctuation joins them; without this his
    entire speciality list is silently lost, which reads as an engineer who grades nothing.
    """
    stripped, quoted = [], False

    for character in name:
        if character in "'‘’\"":
            quoted = not quoted
        elif not quoted:
            stripped.append(character)

    return "".join(c.lower() for c in "".join(stripped) if c.isalnum())


def removed_module_names() -> set[str]:
    """Relaxed names of the modules whose every `[modules]` row is `removed`."""
    removed: dict[str, bool] = {}
    section, columns = None, None

    for line in SPECIFICATIONS.read_text(encoding="utf-8").splitlines():
        if line.startswith("#"):
            continue

        if line.startswith("["):
            section, columns = line.strip("[]"), None
            continue

        if columns is None:
            columns = line.split("	")
            continue

        if section != "modules":
            continue

        cells = dict(zip(columns, line.split("	")))
        key = relax(cells.get("name", ""))
        removed[key] = removed.get(key, True) and cells.get("entitlement") == "removed"

    return {key for key, gone in removed.items() if gone and key}


def load_material_symbols() -> dict[str, tuple[str, str]]:
    """Every tribute name a Commander could be asked for, relaxed, to its symbol and ledger.

    Read straight from the shipped `Materials.tsv` rather than a network source: the tsv is
    already this repository's one place that states a material's symbol, and asking twice would
    only be able to disagree with itself.
    """
    symbols: dict[str, tuple[str, str]] = {}

    with MATERIALS.open(encoding="utf-8") as handle:
        for line in handle:
            if line.startswith("#") or line.startswith("symbol\t"):
                continue

            cells = line.rstrip("\n").split("\t")

            if len(cells) < 3:
                continue

            symbol, name, ledger = cells[0], cells[1], cells[2]
            symbols[relax(name)] = (symbol, ledger)

    return symbols


LEDGER_TYPE = {"cargo": "Commodity", "rare-cargo": "Commodity", "material": "Materials"}


def number(text: str) -> int:
    return int(text.replace(",", ""))


def rank_test(prose: str) -> str | None:
    """"Gain combat rank Competent or higher." and its faction-worded twin, to `rank <Career> <n>`."""
    if (match := RANK_CAREER_RE.search(prose)) is not None:
        career = RANK_CAREER_PROSE[match.group(1).lower()]
        rank = match.group(2).strip().lower()
    elif (match := RANK_FACTION_RE.search(prose)) is not None:
        career = RANK_FACTION_PROSE[match.group(2).lower()]
        rank = match.group(1).strip().lower()
    else:
        return None

    names = RANK_NAMES[career]

    return f"rank {career} {names.index(rank)}" if rank in names else None


def reputation_test(prose: str) -> str | None:
    """The five reputation shapes the corpus's engineers use, to `reputation at-least|at-most <band> <faction>`."""
    if (match := REPUTATION_AT_MOST_RE.search(prose)) is not None:
        band, faction, at_most = match.group(1), match.group(2), True
    elif (match := REPUTATION_EITHER_RE.search(prose)) is not None:
        first, second, faction = match.group(1).lower(), match.group(2).lower(), match.group(3)
        band = first if BANDS.index(first) < BANDS.index(second) else second
        at_most = False
    elif (match := REPUTATION_REACH_RE.search(prose)) is not None:
        band, faction, at_most = match.group(1), match.group(2), False
    elif (match := REPUTATION_STATUS_RE.search(prose.split(". ")[0] + ".")) is not None:
        band, faction, at_most = match.group(1), match.group(2), False
    elif (match := REPUTATION_BARE_RE.search(prose)) is not None:
        band, faction, at_most = match.group(1), match.group(2), False
    else:
        return None

    band = band.lower()

    if band not in BANDS:
        return None

    kind = "at-most" if at_most else "at-least"
    return f"reputation {kind} {band} {faction.strip()}"


def statistic_test(prose: str) -> str | None:
    """The seven journal-`Statistics` phrasings this generator recognises, to `statistic <Path> <n>`."""
    for pattern, path, transform in STATISTIC_PATTERNS:
        if (match := pattern.search(prose)) is not None:
            return f"statistic {path} {transform(number(match.group(1)))}"

    return None


def tally_test(key: str, symbols: dict[str, tuple[str, str]]) -> str | None:
    """The meeting's counted event, to `tally <kind> <at-least> <names|-> [<star system>]`."""
    if key not in MEETING_TALLIES:
        return None

    kind, at_least, names, system = MEETING_TALLIES[key]

    if kind == "sales":
        resolved = []

        for name in names:
            symbol, ledger = symbols[relax(name)]

            if ledger != "ship-locker":
                raise SystemExit(f"{name} is not a ship-locker item")

            resolved.append(symbol)

        names = resolved

    cell = f"tally {kind} {at_least} {','.join(names) or '-'}"
    return f"{cell} {system}" if system else cell


def meeting_test(key: str, prose: str, symbols: dict[str, tuple[str, str]]) -> str | None:
    return (rank_test(prose) or reputation_test(prose) or statistic_test(prose)
            or tally_test(key, symbols))


def unlock_test(key: str, prose: str, symbols: dict[str, tuple[str, str]]) -> str | None:
    """The invitation cost, to `contribution <Type> [<symbol>] <n>` or `locker <symbol> <n>`."""
    if key == relax(BRIS_DEKKER_UNLOCK_OVERRIDE[0]):
        return BRIS_DEKKER_UNLOCK_OVERRIDE[1]

    if (match := CONTRIBUTION_CREDITS_RE.search(prose)) is not None:
        return f"contribution Bounty {number(match.group(1))}"

    if (match := CONTRIBUTION_UNITS_RE.search(prose)) is not None:
        quantity = number(match.group(1))
        item = relax(match.group(2))

        if item not in symbols and item.removesuffix("data") in symbols:
            item = item.removesuffix("data")

        if item in TRIBUTE_ALIASES:
            symbol, ledger = TRIBUTE_ALIASES[item], "rare-cargo"
        elif item in symbols:
            symbol, ledger = symbols[item]
        elif item.endswith("s") and item[:-1] in symbols:
            symbol, ledger = symbols[item[:-1]]
        else:
            return None

        if ledger == "ship-locker":
            return f"locker {symbol} {quantity}"

        kind = LEDGER_TYPE.get(ledger)
        return f"contribution {kind} {symbol} {quantity}" if kind else None

    return None


def fetch(url: str, timeout: int = 60) -> bytes:
    request = urllib.request.Request(url, headers={"User-Agent": "d47-gen-engineers"})
    with urllib.request.urlopen(request, timeout=timeout) as response:
        return response.read()


def blueprints() -> tuple[dict[str, list[tuple[str, int]]], dict[str, str], set[str]]:
    """What each engineer grades, and what they want to be persuaded.

    Returns both keyed by the relaxed name, plus the names as the blueprint list spells them
    so a mismatch against the id list can be reported rather than swallowed.
    """
    entries = json.loads(fetch(BLUEPRINTS))
    removed = removed_module_names()

    best: dict[str, dict[str, int]] = defaultdict(dict)
    tribute: dict[str, str] = {}
    spelled: set[str] = set()

    for blueprint in entries:
        kind = (blueprint.get("Type") or "").strip()
        grade = blueprint.get("Grade") or 0

        if not kind:
            continue

        if kind == UNLOCK:
            # The row's *name* is the engineer being unlocked, on all 24 rows. The `Engineers`
            # array is not, on six of them.
            unlocked = relax((blueprint.get("Name") or "").strip())

            tribute[unlocked] = ", ".join(
                f"{(item.get('Name') or '').strip()} ×{item.get('Size') or 0}"
                for item in blueprint.get("Ingredients") or []
                if item.get("Name")
            )

            if unlocked in TRIBUTE_NOTES:
                tribute[unlocked] += f" ({TRIBUTE_NOTES[unlocked]})"

            continue

        if relax(kind) in removed:
            continue

        for engineer in blueprint.get("Engineers") or []:
            if engineer.startswith(NOT_PEOPLE):
                continue

            spelled.add(engineer)
            key = relax(engineer)

            if kind == UNLOCK:
                # Deliberately NOT filed under `engineer`. See the loop below: an Unlock row is
                # named for the engineer being unlocked, and its `Engineers` array names the
                # engineer being unlocked on the 18 ship rows and the *referring* engineer on all
                # six Odyssey ones. Filing on the array put every on-foot tribute one link down
                # the chain — Kit Fowler asking for what Yarden Bond wants — and it read as
                # correct because both are real engineers with real tributes.
                continue

            # The top grade an engineer reaches on a module type is the number that decides
            # whether they are worth the trip. A list of every blueprint they offer is a
            # different document and not one anybody can hear read out.
            #
            # **On foot that reasoning inverts**, so the speciality is the modification's name.
            # There is no grade to reach — a modification is present or absent — so "Suit:0,
            # Weapon:0" was the whole of what the thirteen Odyssey engineers said about
            # themselves, which is nothing. The names are what a Commander asks for by, and they
            # are what the four Colonia engineers below carry too, so all thirteen read alike.
            speciality = blueprint["Name"] if kind in ON_FOOT else kind
            best[key][speciality] = max(best[key].get(speciality, 0), grade)

    for unlocked in TRIBUTE_NOTES:
        if unlocked not in tribute:
            # A note attached to nobody is a warning that will never be read, which is worse
            # than no warning at all.
            raise SystemExit(f"a tribute note names {unlocked!r}, who has no unlock row")

    print(f"Unlock tributes carrying a staleness note: {len(TRIBUTE_NOTES)}")
    for unlocked in sorted(TRIBUTE_NOTES):
        print(f"  {unlocked}")

    return (
        {key: sorted(kinds.items(), key=lambda pair: (-pair[1], pair[0])) for key, kinds in best.items()},
        tribute,
        spelled,
    )


# `new EngineeringInfo(name, system, base, x, y, z, planet, discovery, meeting, unlock, rep,
#                      permit, odyssey)`. Positional, so every field is read by position and the
# count of them is asserted rather than assumed.
_STRING = r'"((?:[^"\\]|\\.)*)"'
_NUMBER = r"(-?[\d.]+)"

ENGINEERING_INFO = re.compile(
    r"new\s+EngineeringInfo\(\s*"
    + _STRING + r"\s*,\s*" + _STRING + r"\s*,\s*" + _STRING + r"\s*,\s*"
    + _NUMBER + r"\s*,\s*" + _NUMBER + r"\s*,\s*" + _NUMBER + r"\s*,\s*"
    + _STRING + r"\s*,\s*"
    + _STRING + r"\s*,\s*" + _STRING + r"\s*,\s*" + _STRING + r"\s*,\s*" + _STRING
    + r"\s*,\s*(?:true|false)\s*,\s*(true|false)\s*\)",
    re.DOTALL,
)

# "From Hera Tani (grade 3-4)." for a ship engineer, and a bare "From Domino Green" for an
# Odyssey one. The grade is optional because the on-foot chain does not state one — those unlock
# on a count of modifications rather than on a grade, and defaulting them to 3 would invent a
# requirement the game does not have.
REFERRAL = re.compile(r"From\s+(?P<who>[^(.]+?)\s*(?:\(grade\s*(?P<grade>\d)[^)]*\))?\s*\.?\s*$",
                      re.IGNORECASE)

# One engineer names three referrers, and any of them will do.
SPLIT_REFERRERS = re.compile(r",\s*|\s+and\s+", re.IGNORECASE)

# EDDiscovery says Bill Turner is "Common knowledge". The Fandom engineer table says Selene Jean,
# and a journal trace in docs/spikes/journal-corpus-engineering.md §4 decides it in the wiki's
# favour. The one place in this file where a source is overruled, so it is stated rather than
# silently patched: the sources agree on the other 37 of 38.
BILL_TURNER = ("Bill Turner", ["Selene Jean"], 3)

# Frontier's update 4.0.18.08 cut three Odyssey bartender sale counts; EDDiscovery's `meeting`
# prose still states the pre-patch numbers. Stated here rather than parsed, the same as
# BILL_TURNER above — TRIBUTE_NOTES documents the same cut for the `tribute` column.
MEETING_OVERRIDES = {
    "kitfowler": "Sell 5 Opinion polls to bartenders.",
    "yardenbond": "Sell 5 Smear campaign plans to bartenders.",
    "wellingtonbeck":
        "Sell a total of 15 Multimedia Entertainment, Classic Entertainment and Cat media to "
        "bartenders.",
}

# The same update cut Hero Ferrari's hand-over from 15 Settlement Defence Plans to 5
# (https://www.elitedangerous.com/update-notes/4-0-18-08); EDDiscovery's `unlock` prose still
# says 15, and unlock_test is derived from that prose.
UNLOCK_OVERRIDES = {
    "heroferrari": "Provide 5 Settlement Defence Plans.",
}


def resolve(who: str, graph: dict[str, dict]) -> str:
    """A referrer's name as the directory spells it.

    EDDiscovery writes "Tod McQuinn" in a referral and "Tod 'The Blaster' McQuinn" as the entry,
    so a referral left as written would name somebody the directory cannot look up.
    """
    entry = graph.get(relax(who))
    return entry["name"] if entry else who


def chain() -> dict[str, dict]:
    """The referral graph and unlock prose, parsed out of EDDiscovery's C#.

    Keyed by the relaxed name so it joins the id list, which spells one engineer with a nickname.
    """
    text = fetch(EDDISCOVERY).decode("utf-8-sig")
    found = ENGINEERING_INFO.findall(text)

    if len(found) != EXPECTED_ENGINEERS:
        raise SystemExit(
            f"parsed {len(found)} EngineeringInfo initialisers out of Engineers.cs, expected "
            f"{EXPECTED_ENGINEERS} — the source has changed shape and the chain would be "
            "half-populated rather than absent"
        )

    graph = {}

    for name, _system, _base, x, y, z, body, discovery, meeting, unlock, _rep, _odyssey in found:
        referrers, grade = [], ""

        if (match := REFERRAL.search(discovery.strip())) is not None:
            referrers = [who.strip() for who in SPLIT_REFERRERS.split(match.group("who")) if who.strip()]
            grade = match.group("grade") or ""

        if relax(name) == relax(BILL_TURNER[0]):
            _who, referrers, level = BILL_TURNER
            grade = str(level)

        if relax(name) in MEETING_OVERRIDES:
            meeting = MEETING_OVERRIDES[relax(name)]

        if relax(name) in UNLOCK_OVERRIDES:
            unlock = UNLOCK_OVERRIDES[relax(name)]

        graph[relax(name)] = {
            "name": name,
            "referred_by": referrers,
            "referral_grade": grade,
            # Parsed all along and thrown away until Phase 28 needed a second opinion on it.
            "position": (float(x), float(y), float(z)),

            "body": body,
            "discovery": discovery,
            "meeting": meeting,
            "unlock": unlock,
        }

    return graph


Position = tuple[float, float, float]


def place(id64: str, market_id: str) -> tuple[str, str, Position | None]:
    """Where an engineer works, from the two ids the id list carries.

    The record that names the system carries its coordinates too, so the third return value
    costs no call this script was not already making — which is what makes Phase 28's ranking
    affordable at all.
    """
    if not id64:
        return "", "", None

    record = json.loads(fetch(SPANSH_SYSTEM.format(id64=id64)))["record"]

    system = record.get("name") or ""
    station = ""

    if market_id:
        for candidate in record.get("stations") or []:
            if str(candidate.get("market_id")) == str(market_id):
                station = candidate.get("name") or ""
                break

    axes = [record.get(axis) for axis in ("x", "y", "z")]

    position = (float(axes[0]), float(axes[1]), float(axes[2])) if all(
        isinstance(axis, (int, float)) for axis in axes) else None

    return system, station, position


def from_corpus(folder: Path) -> dict[str, Position]:
    """Every system Frontier themselves wrote a StarPos beside, from local journals.

    The same idea as `gen-lore.py`'s address check, and the stronger half of it: this is not a
    third party agreeing with a fourth, it is the game stating where a system is. Three events
    carry it — Location, FSDJump and CarrierJump — and across a 912-journal corpus all three
    carry it every time, 9,332 of 9,332.
    """
    seen: dict[str, Position] = {}

    for journal in sorted(folder.glob("Journal*.log")):
        with journal.open(encoding="utf-8", errors="replace") as lines:
            for line in lines:
                if '"StarPos"' not in line:
                    continue

                try:
                    event = json.loads(line)
                except ValueError:
                    continue

                name, position = event.get("StarSystem"), event.get("StarPos")

                if isinstance(name, str) and isinstance(position, list) and len(position) == 3:
                    seen[name.casefold()] = (
                        float(position[0]), float(position[1]), float(position[2]))

    return seen


def apart(first: Position | None, second: Position | None) -> float | None:
    """How far two coordinates are from being the same place. None where either is missing."""
    if first is None or second is None:
        return None

    return max(abs(a - b) for a, b in zip(first, second))


def main() -> None:
    parser = argparse.ArgumentParser(description="Regenerate d47's engineer directory.")
    parser.add_argument(
        "--corpus",
        type=Path,
        help="A journal folder whose StarPos figures check the resolved coordinates. Optional.")
    arguments = parser.parse_args()

    corpus = from_corpus(arguments.corpus) if arguments.corpus else {}

    rows = list(csv.DictReader(io.StringIO(fetch(FDEV_IDS).decode("utf-8-sig"))))
    offered, tribute, spelled = blueprints()
    spelling = {kind.casefold(): kind for kinds in offered.values() for kind, _ in kinds}
    graph = chain()
    symbols = load_material_symbols()

    built, placeless, silent, chainless = [], [], [], []
    disputed, confirmed, unplaced = [], 0, []
    joined = set()
    unreasoned_meeting, unreasoned_unlock = [], []
    meeting_tests = unlock_tests = 0

    for row in rows:
        name = (row.get("name") or "").strip()

        if not name:
            continue

        system, station, position = place((row.get("system_address") or "").strip(),
                                          (row.get("market_id") or "").strip())

        if not system:
            placeless.append(name)

        key = relax(name)
        joined.add(key)
        kinds = offered.get(key)
        links = graph.get(key)

        if links is None:
            # In the id list and not in EDDiscovery's. Kept, because where they are is still an
            # answer, but reported: it means one source has an engineer the other has not.
            chainless.append(name)
            links = {}

        if not kinds:
            # An engineer nobody has a blueprint for. Kept, because where they are is still
            # an answer, and dropping them would make d47 deny that a real person exists.
            silent.append(name)

        # Where they are, agreed between two sources and checked against Frontier's own figure
        # wherever the Commander has flown there. Unlike everything above it, a disagreement here
        # is not reported and shipped: a coordinate is the input to a ranking, and a wrong one
        # produces a confident wrong order rather than a visible gap.
        theirs = (links or {}).get("position")
        gap = apart(position, theirs)

        if gap is not None and gap > GRID:
            disputed.append(f"{name}: spansh says {position}, EDDiscovery says {theirs}")

        position = position or theirs

        if position is None:
            unplaced.append(name)
        elif (frontier := corpus.get(system.casefold())) is not None:
            confirmed += 1

            if apart(position, frontier) > GRID:
                # Frontier wins, and the run still stops: a resolver that disagrees with the game
                # about one system is a resolver that may be wrong about the other thirty-seven.
                disputed.append(
                    f"{name}: the journal says {frontier}, the resolvers say {position}")

        built.append([
            (row.get("id") or "").strip(),
            name,
            system,
            station,

            # The tribute their invitation task asks for. Empty for the ones whose unlock is
            # a rank, a mission or a permit rather than a delivery — which is most of the
            # chain, and exactly the part that has no source.
            tribute.get(key, ""),

            # "Frame Shift Drive:5" — the type and the top grade, comma separated. On foot the
            # grade is 0, because a modification is ungraded: present or absent, never rolled.
            # The four Colonia engineers have no EDEngineer rows at all, so theirs are the named
            # modifications instead, in the blueprint data's capitals where it has the same name.
            ",".join(f"{spelling.get(kind.casefold(), kind)}:0" for kind in COLONIA[key]) if key in COLONIA
            else ",".join(f"{kind}:{grade}" for kind, grade in (kinds or [])),

            # Who recommends them, and at what grade with that referrer. More than one name means
            # any of them will do. An empty grade beside a present referrer is the on-foot chain,
            # which unlocks on a count of modifications rather than on a grade — inventing a 3
            # there would state a requirement the game does not have.
            ",".join(resolve(who, graph) for who in links.get("referred_by", [])),
            links.get("referral_grade", ""),

            links.get("body", ""),
            links.get("discovery", ""),
            links.get("meeting", ""),
            links.get("unlock", ""),

            # Shortest round-trip decimal rather than a fixed width: these are exact positions on
            # a 1/32 grid, and a formatted one is a slightly different place.
            *(str(axis) for axis in (position or ("", "", ""))),
        ])

        meeting_prose, unlock_prose = links.get("meeting", ""), links.get("unlock", "")
        meeting = meeting_test(key, meeting_prose, symbols) if meeting_prose else None
        unlock = unlock_test(key, unlock_prose, symbols) if unlock_prose else None

        if meeting is not None:
            meeting_tests += 1
        elif key not in MEETING_TEST_REASONS:
            unreasoned_meeting.append(name)

        if unlock is not None:
            unlock_tests += 1
        elif key not in UNLOCK_TEST_REASONS:
            unreasoned_unlock.append(name)

        built[-1] += [meeting or "", unlock or ""]

    unknown = sorted(name for name in spelled if relax(name) not in joined)

    if unreasoned_meeting or unreasoned_unlock:
        raise SystemExit(
            "no meeting_test and no listed reason for: "
            f"{', '.join(unreasoned_meeting) or 'none'}; "
            "no unlock_test and no listed reason for: "
            f"{', '.join(unreasoned_unlock) or 'none'}"
        )

    if disputed:
        print("Coordinates not written — two sources disagree about where somebody works:")

        for problem in disputed:
            print(f"  {problem}")

        raise SystemExit(
            "resolve these by hand before shipping; a wrong coordinate ranks engineers "
            "confidently in the wrong order rather than failing visibly")

    lines = [
        "# Generated by tools/gen-engineers.py. Do not edit by hand — rerun the tool.",
        "# Identity from EDCD/FDevIDs engineers.csv; system and base names resolved from those",
        "# ids through spansh.co.uk at generation time; specialities from msarilar/EDEngineer",
        "# blueprints.json (MIT). The referral chain, body and unlock prose come",
        f"# from EDDiscovery/EliteDangerousCore Engineers.cs at {EDDISCOVERY_COMMIT[:12]} — C# source, not",
        "# data, so the run asserts all 38 rows parse rather than half-populating the table. Bill",
        "# Turner's referrer is an explicit override; see the script. An Unlock row is filed under",
        "# the engineer it NAMES, not the ones in its Engineers array — those are the referrer on",
        "# all six Odyssey rows, and filing on them put every on-foot tribute one link down the",
        "# chain. Odyssey tributes are EDEngineer's, are cumulative along the chain, and are stale",
        "# since Frontier update 4.0.18.08 — four carry a note saying so. The four Colonia",
        "# engineers have no EDEngineer rows at all and their modification lists were read from the",
        "# wiki; see tools/gen-engineers.py. Coordinates are spansh's, and every one of them agreed",
        "# with EDDiscovery's to within a step of Elite's 1/32 ly grid; the run refuses to write a",
        "# row where they do not. meeting_test and unlock_test are a fixed grammar derived from the",
        "# prose in meeting and unlock by this generator — see UnlockTest.Parse — and empty wherever",
        "# the prose states nothing that grammar can hold; the run fails unless every empty cell is",
        "# listed with a reason in the script. Game data is Frontier's, used",
        "# under their media usage rules — see NOTICE.",
        f"# Engineers: {len(built)}.",
        "\t".join(COLUMNS),
    ]

    lines += ["\t".join(row) for row in sorted(built, key=lambda row: row[1])]

    OUTPUT.write_text("\n".join(lines) + "\n", encoding="utf-8", newline="\n")

    print(f"Wrote {len(built)} engineers to {OUTPUT}")
    print(f"Meeting tests: {meeting_tests} of {len(built)}, "
          f"{len(MEETING_TEST_REASONS)} accounted for with a reason")
    print(f"Unlock tests: {unlock_tests} of {len(built)}, "
          f"{len(UNLOCK_TEST_REASONS)} accounted for with a reason")

    if placeless:
        print(f"No system resolved for: {', '.join(placeless)}")

    print(f"Coordinates: {sum(1 for row in built if row[13])} of {len(built)} placed, "
          f"{confirmed} confirmed against a local journal")

    if unplaced:
        # Shipped without a position rather than dropped. d47 answers "I do not know how far" for
        # these, which is the accurate reading and the one the ranking is built to survive.
        print(f"No coordinates for: {', '.join(unplaced)}")

    if silent:
        print(f"No blueprints found for: {', '.join(silent)}")

    referred = sum(1 for row in built if row[6])
    print(f"Referral chain: {referred} of {len(built)} engineers are reached through somebody else")

    if chainless:
        print(f"In engineers.csv but not in EDDiscovery's Engineers.cs: {', '.join(chainless)}")

    if unknown:
        # A name in the blueprint data that the id list has never heard of is a mismatch
        # worth seeing: either a new engineer, or a spelling drift between two sources.
        print(f"In blueprints but not in engineers.csv: {', '.join(unknown)}")


if __name__ == "__main__":
    main()
