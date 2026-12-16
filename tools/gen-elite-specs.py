#!/usr/bin/env python3
"""Regenerate d47's ship and module specification table.

This is *not* part of the build. Its output is committed as
`src/D47.Core/Knowledge/EliteSpecifications.tsv` and shipped as an embedded resource; the
app never runs this and never reaches the network for it. Run it when Frontier ships a
new hull or rebalances one:

    python tools/gen-elite-specs.py

Why this table exists at all
----------------------------
Phase 14 asks d47 to answer "how fast is a Python", "does a Type-9 need a large pad" and
"what is a 5A drive's optimal mass". None of that is in the journal: the journal reports
what *this* Commander is flying, not what a hull is capable of before they buy one.

So the choice was a table or no feature, and a hand-written one would be exactly the
confidently-invented game data the guardrails exist to prevent — a wrong top speed is
indistinguishable from the feature working. A *derived* table is checkable, refreshable
and traceable to something that is not this file's author's memory. Same argument as
`gen-material-grades.py`, at a larger scale.

Two sources, joined on Frontier's own ids
-----------------------------------------
`EDCD/FDevIDs` is the naming authority: `shipyard.csv` maps a hull id to the symbol the
journal writes, and `outfitting.csv` maps a module id to its name, mount, class and
rating. It carries no performance figures.

`EDCD/coriolis-data` carries the module figures — mass, power draw, and the drive numbers a
jump range is computed from. A hull's speed, boost, armour, shields, hardness, mass and slot
sizes come from EDSY first; see `build_ships`. Its ship and module
entries each carry an `edID`, which is the same id, so the two join cleanly and the join
is the check: a ship in one and not the other is a gap this script refuses to hide.

Note on the data itself: coriolis-data's LICENSE.md is explicit that the JSON is game
data belonging to Frontier and that its MIT grant covers only the site's own code. That is
the same standing as FDevIDs' CSVs, which d47 already derives a table from, and the reason
this output is a *derived index of facts about a game* rather than a copy of a work.

Bulkheads are modules, and they are not under modules/
------------------------------------------------------
Armour is per-hull. A Mandalay's Lightweight Alloy and an Adder's are different objects
with different mass and different cost, so coriolis-data does not file them under
`modules/` with the generic outfitting at all — each one lives inside its own ship's JSON
under `bulkheads`, and FDevIDs marks them by being the only `outfitting.csv` rows with the
`ship` column filled in. Reading only `modules/` therefore dropped every one of them,
which is not a small corner: 1,725 of 20,526 engineered modules across 912 real journals
are bulkheads, and each one d47 could not name was read out as its raw symbol.

So they are built here from the same two sources and the same id join, iterating the
naming authority rather than the figures: every `outfitting.csv` row that names a hull is
a row in the output, and a missing counterpart in coriolis-data costs it its figures and
not its existence — the symbol is still what the journal writes, so a named bulkhead with
no numbers still answers "that is your Reactive Surface Composite" instead of
"panthermkii_armour_reactive".

Their names carry the hull. Frontier calls the armour of every hull "Lightweight
Alloy" because the outfitting screen already knows which ship you are standing in and this
table does not, so the hull is prefixed — from `outfitting.csv`'s own `ship` column,
spelled as the ships section above spells it. That makes each name unique, and it makes
`get_module_specification` behave: a bare "Lightweight Alloy" is ambiguous across
every hull, and Catalogue answers an ambiguous fragment by offering the candidates
back rather than picking one.

Class and rating are deliberately dropped. `outfitting.csv` files every bulkhead as class
1, and rates the pre-2024 hulls I while rating the newer ones A, B or C for the same five
grades of the same armour — a placeholder that distinguishes nothing and would be spoken
as "1I Lightweight Alloy", which is a claim about the game that is not true. What does
distinguish them is `hull_boost` and the four resistances, so those are carried.

Why a TSV resource and not a generated .g.cs
--------------------------------------------
`MaterialGrades.g.cs` is 137 short rows and belongs in code. This is around 1,200 module
rows with a dozen columns each, and a static dictionary that size is a large static
constructor that runs whether or not anybody asks a specification question. The phase asks
for a dataset "lazy-queried at runtime", and a resource parsed on first use is literally
that: a Commander who never asks never pays for it.
"""

import csv
import datetime
import io
import json
import re
import urllib.request
from pathlib import Path

from curated_ships import ARX_EARLY_ACCESS, MANUFACTURERS

FDEV_IDS = "https://raw.githubusercontent.com/EDCD/FDevIDs/master/"

# The base URL of an unmerged FDevIDs branch, or None. Its rows are read for ids `FDEV_IDS`
# lacks; the run says when `FDEV_IDS` has them all.
FDEV_IDS_PENDING = None

CORIOLIS_RAW = "https://raw.githubusercontent.com/EDCD/coriolis-data/master/"

CORIOLIS_TREE = "https://api.github.com/repos/EDCD/coriolis-data/git/trees/master?recursive=1"

EDSY_DB = "https://raw.githubusercontent.com/taleden/EDSY/master/eddb.js"

OUTPUT = Path(__file__).resolve().parent.parent / "src" / "D47.Core" / "Knowledge" / "EliteSpecifications.tsv"

SHIP_COLUMNS = [
    "symbol", "name", "manufacturer", "pad", "speed", "boost", "armour", "shields",
    "hardness", "hull_mass", "fuel", "crew", "masslock", "cost", "hardpoints", "internals",
    "requirement", "stock",
]

MODULE_COLUMNS = [
    "symbol", "name", "class", "rating", "mount", "mass", "power", "integrity", "cost",
    "optimal_mass", "max_fuel", "fuel_power", "fuel_multiplier",
    "hull_boost", "kinetic_res", "thermal_res", "explosive_res", "caustic_res",

    # What kind of thing it is, and where it is allowed. See `build_slots`.
    "mtype", "hulls", "exact_size",

    # What the module does, and what makes one better than another. See `figures` and
    # `describe`. Remediation 15 items 2b and 9.
    "figures", "about",

    # The limited group this module belongs to — EDSY's own `limit`. How many of the group a
    # ship may carry is in the `[module-limits]` section rather than here, because it is a
    # property of the group and repeating it per module is a table that can disagree with
    # itself. Empty means no limit at all, which is most of them. Appended rather than filed
    # beside `mtype` so no existing column index moves; the reader indexes by position.
    "limit",

    # The three Phase 38 asks the generator to stop dropping, appended for the same
    # reason `limit` was — the reader indexes by position, so a new column goes on the end.
    #
    # `entitlement` is `outfitting.csv`'s own column and is the purchase gate: 19 modules carry
    # `ELITE_SPECIFIC_V_POWER_<id>`, and the id says *which* Power. Not a hand-maintained list.
    #
    # `power_capacity` is coriolis's `pgen`, and it is the denominator a power budget has had no
    # numerator for: a plant's `power` column is empty because for a plant the meaningful figure
    # is output and this script maps draw. **The plan of record called this column
    # `powercapacity`; coriolis spells it `pgen`.**
    #
    # `jump_boost` is the five Guardian FSD Boosters' bonus in light years, added after the jump
    # arithmetic reproduced Frontier's own `MaxJumpRange` to 0.000% with it and missed by the
    # bonus without it.
    "entitlement", "power_capacity", "jump_boost",
]

# The per-kind figures, keyed by coriolis's own field name and said the way a Commander reads
# them. **Not one set for everything**: the ten numbers that separate two weapons say nothing
# about a power distributor, which is why the table already carries drive and armour columns of
# its own. A bag rather than twenty more columns, because the set is per kind and most rows would
# carry blanks in most of them.
FIGURES = {
    # Weapons. `damage` and `fireint` are also what DPS is computed from — see `dps`.
    "damage": "damage",
    "fireint": "fire interval",
    "range": "range",
    "falloff": "damage falls off from",
    "thermload": "thermal load",
    "distdraw": "distributor draw",
    "pierce": "armour piercing",
    "piercing": "armour piercing",
    "clip": "clip",
    "ammo": "ammo",
    "reload": "reload",
    "roundspershot": "rounds per shot",
    "burst": "shots per burst",
    "burstrof": "burst rate",

    # Power distributors: the three capacitors and how fast each refills.
    "wepcap": "weapons capacity",
    "weprate": "weapons recharge",
    "syscap": "systems capacity",
    "sysrate": "systems recharge",
    "engcap": "engines capacity",
    "engrate": "engines recharge",

    # Shields, shield boosters and cell banks.
    "shieldmul": "shield multiplier",
    "minmass": "minimum mass",
    "maxmass": "maximum mass",
    "minmul": "multiplier at minimum",
    "optmul": "multiplier at optimal",
    "maxmul": "multiplier at maximum",
    "shieldboost": "shield boost",
    "hullreinforcement": "hull added",
    "shieldaddition": "shield added",
    "spinup": "spin-up",
    "duration": "duration",

    # Everything else that answers "what is this for".
    "rangeLS": "range",
    "scanrate": "scan rate",
    "scantime": "scan time",
    "maxangle": "scan angle",
    "rate": "rate",
    "capacity": "capacity",

    # What a cargo rack holds and what a fuel tank holds, both of which coriolis spells its own
    # way and neither of which was mapped — so a 5E Cargo Rack and a 6E were told apart by price
    # alone, which is the exact complaint this bag was built to answer. They are also what the
    # laden and full-tank jump needles are computed from on a build d47 has to model rather than
    # read, so this is one mapping serving a figure a Commander reads and a figure d47 does.
    "cargo": "capacity",
    "fuel": "capacity",
    "refuel": "refuel rate",
    "repair": "repair rate",
    "brokenregen": "regeneration when broken",
    "regen": "regeneration",
    "bays": "fighter bays",
    "passengers": "passengers",
}

# The coriolis groups whose resistances are written to the resistance columns: shield generators,
# shield boosters and the hull and shield reinforcement packages.
RESISTANCE_GROUPS = {"sg", "bsg", "psg", "sb", "hr", "mahr", "ghrp", "gsrp"}

# Figures whose coriolis key means something else on other kinds: `time` is a limpet controller's
# lifetime outside life support. Keyed by coriolis's `grp`.
GROUP_FIGURES = {
    "ls": {"time": "oxygen"},
}

# The damage a weapon does, by type. `X` is anti-xeno and is a marker beside a real type rather
# than a share of it: those distributions sum to 2 where every other sums to 1.
DAMAGE_TYPES = {
    "T": "thermal", "K": "kinetic", "E": "explosive", "A": "absolute", "X": "anti-xeno",
}

SLOT_COLUMNS = ["hull", "slot", "kind", "size", "restrict"]

SLOT_KIND_COLUMNS = ["kind", "mtypes"]

# How many of one limit group a ship may carry. **A count and not a flag**: EDSY's own table
# says 4 for `hex`, the AX and Guardian weapons, and 1 for the other sixteen — so "only one
# fuel scoop" and "at most four Gauss Cannons" are the same rule with a different number, and
# modelling it as a boolean would hide three quarters of an anti-xeno loadout.
LIMIT_COLUMNS = ["group", "most"]

# A module EDSY knows and no naming source covers. See the `[known-but-unnamed]` block
# in `main`.
UNNAMED_COLUMNS = ["symbol", "mtype"]

PADS = {1: "small", 2: "medium", 3: "large"}

# The three mounts, spelled as `outfitting.csv` spells them, keyed by the infix Frontier puts
# in the symbol. The symbol is the authority: it is what the journal writes and what a
# Commander's Loadout is keyed on, and `outfitting.csv` disagrees with it on four rows.
MOUNTS = {"fixed": "Fixed", "turret": "Turreted", "gimbal": "Gimballed"}


def fetch(url: str) -> bytes:
    request = urllib.request.Request(url, headers={"User-Agent": "d47-gen-elite-specs"})
    with urllib.request.urlopen(request, timeout=60) as response:
        return response.read()


def rows(name: str) -> list[dict]:
    """`name` from `FDEV_IDS`, plus any row of `FDEV_IDS_PENDING` whose id it lacks."""
    def read(base: str) -> list[dict]:
        return list(csv.DictReader(io.StringIO(fetch(base + name).decode("utf-8-sig"))))

    found = read(FDEV_IDS)

    if FDEV_IDS_PENDING:
        known = {row["id"] for row in found}
        pending = [row for row in read(FDEV_IDS_PENDING) if row["id"] not in known]
        found += pending
        print(f"{name}: {len(pending)} rows from FDEV_IDS_PENDING"
              + ("" if pending else "; FDEV_IDS has them all, so set FDEV_IDS_PENDING to None"))

    return found


def number(value) -> str:
    """A figure, or empty for one the source does not carry.

    Empty is a real answer and zero is not: a cargo rack with no mass entry and a cargo
    rack that weighs nothing are different claims, and only one of them is true.
    """
    if value is None or value == "":
        return ""
    if isinstance(value, float) and value == int(value):
        return str(int(value))
    return str(value)


def coriolis_files() -> tuple[str, list[str], list[str]]:
    tree = json.loads(fetch(CORIOLIS_TREE))
    paths = [entry["path"] for entry in tree["tree"] if entry["path"].endswith(".json")]

    ships = sorted(p for p in paths if p.startswith("ships/"))
    modules = sorted(p for p in paths if p.startswith("modules/"))

    if not ships or not modules:
        raise SystemExit("coriolis-data has no ships/ or modules/ JSON — the layout moved")

    return tree["sha"], ships, modules


def ship_documents(paths: list[str]) -> list[dict]:
    """Every coriolis ship entry, fetched once.

    Two passes read these — the hull figures, and the bulkheads sitting inside them — and
    fetching every ship file twice to do it would make the second pass look free when it
    is not.
    """
    return [
        ship
        for path in paths
        for ship in json.loads(fetch(CORIOLIS_RAW + path)).values()
    ]


def requirement(ship: dict) -> str:
    """The rank or unlock coriolis-data gates this hull behind, or empty for none.

    `horizons` marks every post-Horizons hull and is not a gate worth naming. A `requirements`
    key this function does not know fails the run rather than silently dropping a gate.
    """
    requirements = ship.get("requirements") or {}
    known = {"federationRank", "empireRank", "horizonsEarlyAdoption", "horizons"}
    unknown = sorted(set(requirements) - known)

    if unknown:
        raise SystemExit(f"unknown ship requirement key(s): {', '.join(unknown)}")

    if requirements.get("horizonsEarlyAdoption"):
        return "early-adoption"

    if rank := requirements.get("federationRank"):
        return f"federation:{rank}"

    if rank := requirements.get("empireRank"):
        return f"empire:{rank}"

    return ""


def build_ships(
    documents: list[dict], shipyard: list[dict], edsy_hulls: dict[str, dict]
) -> tuple[list[list[str]], list[str]]:
    """Every hull `shipyard.csv` names, the naming authority driving the loop rather than
    being joined against it.

    EDSY's `eddb.js`, matched by symbol, supplies `speed`, `boost`, `armour`, `shields`,
    `hardness`, `hull_mass`, `hardpoints` and `internals`. coriolis-data, matched on the id
    `shipyard.csv` gives the hull, supplies the other columns, and any of those eight EDSY
    leaves blank. EDSY fills `pad`, `crew`, `fuel` and `masslock` where coriolis-data does not.
    A hull coriolis-data does not match takes its manufacturer from `MANUFACTURERS` in
    `curated_ships.py`. `cost` is coriolis-data's
    `hullCost`, else EDSY's `cost`; for an `arx-early-access` hull it is what a further one costs in
    credits once one is owned. `stock` is EDSY's alone.
    """
    by_edid = {ship.get("edID"): ship for ship in documents}

    built, missing = [], []

    unknown_arx = sorted(ARX_EARLY_ACCESS - {row["symbol"].lower() for row in shipyard})
    if unknown_arx:
        raise SystemExit(
            f"ARX_EARLY_ACCESS in tools/curated_ships.py names a symbol not in shipyard.csv: {', '.join(unknown_arx)}")

    unknown_makers = sorted(set(MANUFACTURERS) - {row["symbol"].lower() for row in shipyard})
    if unknown_makers:
        raise SystemExit(
            f"MANUFACTURERS in tools/curated_ships.py names a symbol not in shipyard.csv: {', '.join(unknown_makers)}")

    for identity in shipyard:
        symbol = identity["symbol"].lower()

        ship = by_edid.get(int(identity["id"])) if identity["id"] else None
        properties = (ship.get("properties") or {}) if ship else {}
        slots = (ship.get("slots") or {}) if ship else {}
        edsy = edsy_hulls.get(symbol) or {}
        figures = edsy.get("figures") or {}
        sizes = edsy.get("sizes") or {}

        def pick(coriolis_key: str, edsy_key: str) -> str:
            if figures.get(edsy_key):
                return figures[edsy_key]
            value = properties.get(coriolis_key)
            return number(value) if value is not None else ""

        def sizes_of(edsy_group: str, coriolis_group: str, unrestricted: bool = False) -> str:
            # Sizes rather than counts. "3 large, 2 medium" is the answer to "what can
            # it carry"; "5 hardpoints" is not. With `unrestricted`, a slot that takes only
            # some module types is left out, in both sources.
            found = sizes.get(edsy_group) or []
            if found and unrestricted:
                cells = edsy.get("restrict", {}).get(edsy_group) or []
                found = [size for index, size in enumerate(found)
                         if index >= len(cells) or not cells[index]]
            elif not found:
                found = slots.get(coriolis_group) or []
            return ",".join(str(size) for size in found if isinstance(size, int) and size)

        if ship is None and not any(figures.values()):
            missing.append(identity["name"])
            continue

        built.append([
            symbol,
            elite_hull_name(identity["name"]),
            properties.get("manufacturer") or MANUFACTURERS.get(symbol, ""),
            PADS.get(properties.get("class")) or PADS.get(int(figures.get("class") or 0), ""),
            pick("speed", "topspd"),
            pick("boost", "bstspd"),
            pick("baseArmour", "armour"),
            pick("baseShieldStrength", "shields"),
            pick("hardness", "hardness"),
            pick("hullMass", "mass"),
            number(properties.get("reserveFuelCapacity")) or figures.get("fuelreserve", ""),
            number(properties.get("crew")) or figures.get("crew", ""),
            number(properties.get("masslock")) or figures.get("masslock", ""),
            number(properties.get("hullCost")) or figures.get("cost", ""),
            sizes_of("hardpoint", "hardpoints"),
            sizes_of("internal", "internal", unrestricted=True),
            "arx-early-access" if symbol in ARX_EARLY_ACCESS else requirement(ship) if ship else "",
            ",".join(edsy.get("stock") or []),
        ])

    # A hull no source measures cannot be keyed to anything the journal writes, so its
    # figures are unreachable — but its *existence* is worth recording, so d47 can say "that
    # is a ship I know of and have no figures for" rather than "I have never heard of it".
    return sorted(built), sorted(missing)


def dps(module: dict) -> str:
    """Damage per second, by coriolis's own formula rather than by arithmetic invented here.

    `DPS = damage x roundspershot x RoF`, with
    `RoF = burst / (((burst - 1) / burstRoF) + 1/intRoF + charge)` — lifted from
    `EDCD/coriolis`, `src/app/shipyard/Module.js`, whose LICENSE.md says outright that the code is
    MIT and the JSON data is Frontier's. Taking the formula takes the half that is offered, which
    is the same distinction the game-data invariant already draws, used in the direction it allows.

    Checked against an independent reference: for a 1G turreted Pulse Laser this gives 3.967 and a
    rate of fire of 3.333, against EDOMH's 3.97HP/s and 3.33/s.

    **Three weapon models and one formula.** A beam laser carries no `fireint` because it does not
    fire shots — its `damage` already is damage per second — and coriolis's own `|| 1` fallback
    lands on exactly that. Burst weapons carry `burst` and `burstrof`; everything else is the
    simple case. Which applies is stated by the fields present rather than guessed at.
    """
    damage = module.get("damage")

    if damage is None:
        return ""

    burst = module.get("burst") or 1
    burst_rate = module.get("burstrof") or 1
    charge = module.get("charge") or 0
    interval = module.get("fireint")

    if interval:
        divisor = ((burst - 1) / burst_rate) + interval + charge
        rate = burst / divisor if divisor else 1
    else:
        # No interval: a continuous weapon, whose damage figure is already per second.
        rate = 1

    return str(round(damage * (module.get("roundspershot") or 1) * rate, 2))


def damage_types(module: dict) -> str:
    """The damage split, as words, or empty for a module that does none.

    Two shapes under one field. **156 of 178 distributions sum to 1** and are real proportions — a
    Rail Gun is 67% thermal and 33% kinetic. **22 sum to 2, and they are exactly the 22 carrying
    `X`**, where anti-xeno is a marker beside a real type rather than a share of it. Rendering
    those as percentages would print "100% anti-xeno, 100% kinetic", which reads as broken.
    """
    spread = module.get("damagedist") or {}

    if not spread:
        return ""

    marked = "X" in spread
    real = {key: value for key, value in spread.items() if key != "X"}

    if len(real) == 1:
        said = DAMAGE_TYPES.get(next(iter(real)), next(iter(real)))
    else:
        said = ", ".join(
            f"{round(value * 100)}% {DAMAGE_TYPES.get(key, key)}"
            for key, value in sorted(real.items(), key=lambda pair: -pair[1]))

    return f"{said}, effective against Thargoids" if marked else said


def figures(module: dict) -> str:
    """What separates this module from the next one of its kind, as `name=value` pairs.

    Per kind rather than one set for everything: the ten numbers that tell two weapons apart say
    nothing about a power distributor. Remediation 15 item 2b, and the correction item 9 made to
    it — the first list of figures was hardpoint-specific and applied to no distributor at all.
    """
    found = []

    if dps(module) is not None and (said := dps(module)):
        found.append(f"damage per second={said}")

    if (types := damage_types(module)):
        found.append(f"damage type={types}")

    for key, name in {**FIGURES, **GROUP_FIGURES.get(module.get("grp"), {})}.items():
        value = module.get(key)

        if value is not None and value != "" and not isinstance(value, dict):
            found.append(f"{name}={number(value)}")

    return ";".join(found)


def mount_of(symbol: str) -> str:
    """The mount Frontier's own symbol states, or empty for a module that is not mounted."""
    found = [word for infix, word in MOUNTS.items() if infix in symbol.lower().split("_")]

    return found[0] if len(found) == 1 else ""


def build_modules(
    paths: list[str], outfitting: dict[int, dict], by_symbol: dict[str, dict]
) -> tuple[
    list[list[str]], list[tuple[str, str]], list[tuple[str, str, str]], list[str]
]:
    """Every generic module, named from `outfitting.csv` and measured from coriolis-data.

    The join is `edID`, and **the join is checked** rather than trusted. Both sources carry
    Frontier's symbol, so the id that claims to link two rows can be asked whether it landed
    on the row it says it did — and on 2026-08-19 it did not, five times. coriolis-data files
    three mining hardpoints under `128049381`, which is a small fixed pulse laser, and
    transposes the two sub-surface missiles' fixed and turreted ids with each other. The
    result shipped: `hpt_mining_subsurfdispmisle_turret_small` reached a Commander as a 1B
    *Pulse Laser*, fixed, and because `AskModule` groups the modules it offers by name, a
    mining missile was filed under a weapon it has nothing to do with.

    So a resolved row whose symbol is not the symbol asked for is **discarded, not used** —
    an id that lands on the wrong row carries a wrong name, a wrong mount and a wrong class,
    and there is nothing in it worth keeping.

    Then the fallback, which is exact rather than a guess: **look the symbol up directly**.
    `outfitting.csv` is keyed by id and also carries the symbol, so a module coriolis-data
    gives no usable id for can still be named by the naming authority — 33 of the 35 rows
    carrying `edID: null` are in `outfitting.csv` under their own symbol, including both Mk II
    modules, whose real names are "Mk II Supercharge Optimised Frame Shift Drive (SCO)" and
    "Mk II Agile Boost Thrusters". Those two previously fell through to the file-stem name and
    reached the table as `Frame Shift Drive (mkii overchargebooster)` and
    `Thrusters (mkiiagileboost)`, and both sit in core sockets, so every Commander with that
    ship met them.

    Only when both misses does the file stem name it, which is a description and not a claim
    about what Frontier calls it — and every one of those is reported by name at the end of
    the run rather than counted, because a count cannot be checked and a list can.

    The mount comes from the symbol and not from the row. See `mount_of`: Frontier's infix is
    unambiguous and `outfitting.csv` contradicts it on four rows — three tiny launchers left
    blank where the symbol says Turreted, and one cell holding the literal string `mount`.
    """
    seen, duplicated, mismatched, unnamed = {}, {}, [], []

    for path in paths:
        for group in json.loads(fetch(CORIOLIS_RAW + path)).values():
            if not isinstance(group, list):
                continue

            for module in group:
                symbol = module.get("symbol")

                if not symbol:
                    continue

                symbol = symbol.lower()

                identity = outfitting.get(module.get("edID"))

                # The check that the id landed where it claims. Both sources carry the
                # symbol, so this costs one comparison and is exact.
                if identity is not None and identity["symbol"].lower() != symbol:
                    mismatched.append((symbol, identity["symbol"].lower()))
                    identity = None

                # Whether coriolis-data keyed this entry to Frontier's id *and* landed on the
                # right row. An id that resolves elsewhere vouches for nothing.
                keyed = identity is not None

                identity = identity or by_symbol.get(symbol)

                if identity is None:
                    # Named from its file, which describes the family and does not claim to
                    # be Frontier's name for this module. Reported by name below.
                    name = Path(path).stem.replace("_", " ").title()
                    unnamed.append((symbol, name, Path(path).name))
                else:
                    name = identity["name"]

                mount = mount_of(symbol)

                candidate = [
                    symbol,
                    name,
                    number(module.get("class")),
                    module.get("rating") or "",
                    mount,
                    number(module.get("mass")),
                    number(module.get("power")),
                    number(module.get("integrity")),
                    number(module.get("cost")),

                    # Only the drive carries these, and they are the four numbers a jump
                    # range is computed from.
                    number(module.get("optmass")),
                    number(module.get("maxfuel")),
                    number(module.get("fuelpower")),
                    number(module.get("fuelmul")),

                    # A bulkhead's five are written by build_bulkheads. Here only the shield
                    # and reinforcement groups carry them, and no hull boost.
                    "",
                    *(number(module.get(key)) if module.get("grp") in RESISTANCE_GROUPS else ""
                      for key in ("kinres", "thermres", "explres", "causres")),

                    # Filled from EDSY in main(), where the join happens.
                    "", "", "",

                    # What it does, and what Frontier says about it. `ukDiscript` is their own
                    # description of the module and answers "what's special about a Guardian
                    # Distributor?" in one sentence, in their words — which is the shape the
                    # game-data invariant prefers and NOTICE already practises. 732 of 970 modules
                    # carry one. Remediation 15 items 2b and 9.
                    figures(module),
                    " ".join((module.get("ukDiscript") or "").split()),

                    # Also filled from EDSY in main(). Last, so no index above it moves.
                    "",

                    # The purchase gate, from the naming authority rather than from coriolis —
                    # which is why it is filled below from `identity` rather than from `module`.
                    (identity or {}).get("entitlement", ""),

                    # What a power plant makes, and what a Guardian booster adds to a jump. Both
                    # are coriolis's, both are empty on every other module, and both are the
                    # denominator or the addend of an arithmetic that had neither.
                    number(module.get("pgen")),
                    number(module.get("jumpboost")),
                ]

                # coriolis-data lists 35 symbols twice, and one of the two is a husk: a
                # duplicate carrying `edID: null`, no cost and sometimes a stale damage
                # figure, sitting in the same file beside the real entry. Both are keyed by
                # the same symbol, so one of them has to win, and until now the winner was
                # whichever `sorted()` happened to put last — a coin toss on every figure the
                # row carries. It landed tails often enough to matter: a Rail Gun and a Seeker
                # Missile Rack costing 0 credits, in a chooser where the item this fix is
                # about says price is the only thing telling two modules apart.
                #
                # The rule is that the entry coriolis-data keyed to Frontier's id is the one
                # it vouches for, so it wins. Where both carry the id — the fuel tanks, which
                # are declared in two files, and two cargo racks — the more complete row wins,
                # counting the figures it actually carries. Neither branch averages, guesses
                # or invents: both pick one of the two rows whole.
                measured = sum(1 for cell in candidate[5:18] if cell)
                rank = (keyed, measured)

                if symbol not in seen or rank > seen[symbol][0]:
                    seen[symbol] = (rank, candidate)

                duplicated.setdefault(symbol, 0)
                duplicated[symbol] += 1

    # **A module Frontier names and coriolis-data has no figures for still exists.** The same
    # rule the bulkheads above already follow, applied to the rest: this loop iterates
    # coriolis-data, so anything absent from it was silently dropped however plainly
    # `outfitting.csv` named it. 28 of them on 2026-08-20 — the Mk II passenger cabins, the
    # size 8 drives, the three discovery scanners and the `_free` starter variants — and every
    # one is something a Commander can have fitted, reaching them as a de-underscored symbol.
    #
    # Figures are what is lost, not existence. A named row with no mass and no power still
    # answers "that is your MkII Economy Class Passenger Cabin".
    for identity in by_symbol.values():
        symbol = identity["symbol"].lower()

        # Bulkheads are per-hull and are built separately, from this same source.
        if symbol in seen or is_bulkhead(identity):
            continue

        seen[symbol] = ((False, 0), [
            symbol,
            identity["name"],
            identity.get("class", ""),
            identity.get("rating", ""),
            mount_of(symbol),

            # Nothing measured it.
            "", "", "", "",
            "", "", "", "",
            "", "", "", "", "",

            # Filled from EDSY in main(), where the join happens.
            "", "", "",
            "", "",
            "",

            # Named but unmeasured: the gate is still known, because it is the naming
            # authority's own column and does not depend on coriolis having figures.
            identity.get("entitlement", ""),
            "", "",
        ])

    built = [row for _, row in seen.values()]

    return built, mismatched, unnamed, sorted(s for s, n in duplicated.items() if n > 1)


def family_of(symbol: str) -> str:
    """A symbol with its size and class struck out, so the members of one family share a key."""
    return "_".join(
        token for token in symbol.split("_")
        if not token.startswith("size") and not token.startswith("class")
    )


def inherit_family_names(
    built: list[list[str]], unnamed: list[tuple[str, str, str]]
) -> list[tuple[str, str, str]]:
    """Name a module its own family already names, and report only what is left over.

    `outfitting.csv` indexes `int_corrosionproofcargorack` at sizes 1 and 4 and not at 5 or 6,
    so two of the four fell through to the file stem and reached the table as
    "Cargo Rack (corrosionproof)" — the parenthetical added by `disambiguate` because the stem
    had collided them with the plain rack. That is the failure this whole item is about rather
    than a cosmetic one: `AskModule` groups what it offers by name, so a corrosion-resistant
    rack filed under "Cargo Rack" is a module hiding inside a different module's list.

    Derived, not written. The name is taken from the module's own siblings — the same symbol
    with a different size or class — and only when they agree unanimously, so this can copy a
    name Frontier gave the family and cannot invent one. A family whose members disagree, or
    one with no named member at all, keeps the file stem and stays in the report.
    """
    authoritative: dict[str, set[str]] = {}
    fell_through = {symbol for symbol, _, _ in unnamed}

    for row in built:
        if row[0] not in fell_through:
            authoritative.setdefault(family_of(row[0]), set()).add(row[1])

    left = []

    for symbol, name, source in unnamed:
        offered = authoritative.get(family_of(symbol), set())

        if len(offered) == 1:
            inherited = next(iter(offered))

            for row in built:
                if row[0] == symbol:
                    row[1] = inherited
        else:
            left.append((symbol, name, source))

    return left


def elite_hull_name(name: str) -> str:
    """FDevIDs run the Mk numeral into the word; Elite's journals put a space before it."""
    return re.sub(r"\bMk(?=[IVX]+\b)", "Mk ", name)


def hull_and_name(hull: str, name: str) -> str:
    """`hull` then `name`, saying once the words where one ends as the other begins."""
    hull_words, name_words = hull.split(), name.split()

    for overlap in range(min(len(hull_words), len(name_words)), 0, -1):
        if hull_words[-overlap:] == name_words[:overlap]:
            return " ".join(hull_words + name_words[overlap:])

    return f"{hull} {name}"


def is_bulkhead(identity: dict) -> bool:
    """Whether an `outfitting.csv` row is a hull's armour.

    The `ship` column alone does not say so: it is also filled on a module only one hull can
    fit, such as the Copperhead's Manifest Scan Neutraliser.
    """
    return bool(identity.get("ship")) and "_armour_" in identity["symbol"].lower()


def build_bulkheads(
    documents: list[dict], outfitting: dict[int, dict], edsy_armour: dict[str, dict]
) -> tuple[list[list[str]], list[str], list[str]]:
    """Per-hull armour, from the ship files rather than from modules/.

    Iterated from `outfitting.csv` rather than from coriolis, because that is the side that
    decides what exists: a bulkhead is an outfitting row `is_bulkhead` accepts. Both
    directions of the join come back, so neither can fail silently — a named
    bulkhead with no figures and a figure with no name are different problems, and only one
    of them is survivable. EDSY's figures fill a bulkhead coriolis-data does not measure.
    """
    figures = {
        bulkhead.get("edID"): bulkhead
        for ship in documents
        for bulkhead in ship.get("bulkheads") or []
    }

    built, unmeasured = [], []

    for identifier, identity in sorted(outfitting.items()):
        if not is_bulkhead(identity):
            continue

        bulkhead = figures.pop(identifier, None) or edsy_armour.get(identity["symbol"].lower())

        if bulkhead is None:
            unmeasured.append(identity["symbol"].lower())
            bulkhead = {}

        built.append([
            identity["symbol"].lower(),

            # The hull, then Frontier's name for the armour. Every ship has a
            # "Lightweight Alloy", and the outfitting screen can leave the hull unsaid
            # because the Commander is standing in it. A table cannot.
            hull_and_name(elite_hull_name(identity["ship"]), identity["name"]),

            # Class and rating are placeholders in the id list — every bulkhead is class 1,
            # rated I on the old hulls and A, B or C on the new ones for the same five
            # grades — so they are dropped rather than spoken. Nor is armour mounted.
            "", "", "",

            number(bulkhead.get("mass")),

            # A bulkhead draws no power, and neither source gives it an integrity.
            "", "",

            number(bulkhead.get("cost")),

            # Not a drive.
            "", "", "", "",

            # The fraction added to the hull's own armour, so the ships section's `armour`
            # column times one plus this is the fitted figure. Then the four resistances,
            # signed as coriolis signs them: negative is a hole, not a saving. They are
            # what separates Mirrored from Reactive, which are otherwise the same mass, the
            # same boost and a different price.
            number(bulkhead.get("hullboost")),
            number(bulkhead.get("kinres")),
            number(bulkhead.get("thermres")),
            number(bulkhead.get("explres")),
            number(bulkhead.get("causres")),

            # Filled from EDSY in main(), where the join happens.
            "", "", "",

            # Armour's own figures are the five resistance columns above.
            "",
            " ".join((bulkhead.get("ukDiscript") or "").split()),

            # Also filled from EDSY in main(). Last, so no index above it moves.
            "",

            # A bulkhead is bought with the hull and gates nothing, generates nothing and
            # boosts no jump — but the gate is read from the id list all the same, because a
            # blank here should mean "no gate" and not "nobody looked".
            identity.get("entitlement", ""),
            "", "",
        ])

    # Whatever is left in `figures` had figures and no name. Nothing can be keyed to it, so
    # it is reported and not written: a row under a symbol coriolis invented would be a
    # symbol the journal never writes.
    return built, unmeasured, sorted(
        bulkhead.get("name") or "an unnamed bulkhead" for bulkhead in figures.values()
    )


# Frontier's own placeholder rows. Not modules anybody can fit, and a "0Z Frame Shift Drive"
# in a list of the sizes a drive comes in is a lie about the game.
#
# Matched on the `_missing_` infix rather than on `int_missing_`, which reached only the seven
# internals and left `hpt_missing_hardpoint` and `hpt_missing_utility` in the table — both
# named "Missing Hardpoint", both offered by a hardpoint chooser that groups by name.
PLACEHOLDERS = ("_missing_",)

# Tokens every module symbol carries, so they never distinguish one from another.
NOISE = {"int", "hpt", "size", "class"}


def relax(text: str) -> str:
    """Letters and digits, lower case. `Catalogue.Relax` in Core, for the same reason."""
    return "".join(character.lower() for character in text if character.isalnum())


def disambiguate(built: list[list[str]]) -> list[list[str]]:
    """Give colliding modules names that tell them apart.

    `outfitting.csv` calls both `int_hyperdrive_size8_class5` and
    `int_hyperdrive_overcharge_size8_class5` a "Frame Shift Drive", so without this the table
    holds three different 8A drives under one name — three lines that look identical and
    carry different numbers, which is precisely the confidently-wrong answer this whole
    table is built the way it is to avoid.

    The qualifier is *derived from the symbol*, never invented: whatever token one member of
    a colliding group has and the others do not. That yields "Frame Shift Drive
    (overcharge)" rather than a guess at what Frontier calls it in the outfitting screen.

    What the name already says is then struck out of the qualifier, because that is the same
    word twice rather than a distinction. `outfitting.csv` calls
    `int_corrosionproofcargorack_size5_class1` a "Cargo Rack", the same as the plain rack, so
    the tokens separating them are `cargorack` and `corrosionproofcargorack` — and "Cargo
    Rack (cargorack)" is harder to say than "Cargo Rack" while telling a listener strictly
    less. Striking `cargorack` leaves nothing on one and "corrosionproof" on the other, which
    is the distinction that was actually there.

    Striking can only ever remove information, so it is kept only while the group still comes
    apart. A group left ambiguous by it keeps its raw tokens and reads badly rather than
    reading wrong.
    """
    kept = [row for row in built if not any(mark in row[0] for mark in PLACEHOLDERS)]

    groups: dict[tuple, list[list[str]]] = {}
    for row in kept:
        groups.setdefault((row[1], row[2], row[3], row[4]), []).append(row)

    for group in groups.values():
        if len(group) < 2:
            continue

        tokens = [
            {t for t in row[0].split("_") if t and t not in NOISE and not t.isdigit()}
            for row in group
        ]
        shared = set.intersection(*tokens)

        raw = [sorted(own - shared) for own in tokens]
        said = relax(group[0][1])
        struck = [[t for t in (token.replace(said, "") for token in own) if t] for own in raw]

        qualifiers = struck if len({tuple(own) for own in struck}) == len(group) else raw

        for row, qualifier in zip(group, qualifiers):
            if qualifier:
                row[1] = f"{row[1]} ({' '.join(qualifier)})"

    return kept


# ------------------------------------------------------------------ the slot layout

# The eight core internals, in the order every ship's `component` list gives them. The
# journal's own names, which is what makes this table joinable to a Loadout event.
CORE_SLOTS = [
    "Armour", "PowerPlant", "MainEngines", "FrameShiftDrive", "LifeSupport",
    "PowerDistributor", "Radar", "FuelTank",
]

HARDPOINT_SIZES = ["Tiny", "Small", "Medium", "Large", "Huge"]


def edsy_database() -> str:
    """EDSY's `eddb.js`, whole.

    A third source, and it is here for one fact neither of the other two carries: what the
    journal calls a slot that is empty. A `Loadout` event lists fitted modules only, so a
    page that wants to show an empty hardpoint has to know the hull's slots before anything
    is in them — and the name is the identity a plan is keyed on, so a derived one that is
    merely plausible would key plans to slots that do not exist.

    coriolis-data cannot supply it. It carries the sizes, which is why the `hardpoints` and
    `internals` columns above come from it, but its lists are positional and the journal's
    numbering is not: an Anaconda's twelve optional internals are `Slot01` to `Slot10` and
    then `Slot13` and `Slot14`, a Type-9's start at `Slot00`, and a Type-8 has no
    `SmallHardpoint3`. Those gaps are Frontier's own and are not computable from a list of
    sizes — measured against 915 real journals, every rule that tries gets four hulls wrong.

    EDSY carries the exception list. Its ships are declared with the same size lists plus a
    `slotnames` override wherever Frontier's numbering is irregular — thirteen hulls — and
    its `group` table says which kinds of module each kind of slot accepts, which is the
    other half of "offer the valid choices for this slot".

    Same standing as the other two sources on the data itself, and it says so in its own
    header: EDSY's code is CC BY-NC and the game data in the file remains the property of
    Frontier Developments, used under the same media usage rules d47 uses it under. See
    NOTICE.

    The check is the corpus rather than the source. Every slot name this produces is
    asserted against what Frontier actually wrote across 915 real journals, so a source that
    goes stale fails a test rather than silently inventing a slot.
    """
    return fetch(EDSY_DB).decode("utf-8-sig")


def section(text: str, name: str) -> str:
    """One top-level block of `eddb.js`, by the comment it closes with."""
    opened = text.index("\n\t" + name)
    closed = text.index("}, // eddb." + name, opened)

    return text[opened:closed]


def numbers(text: str, key: str) -> list[int]:
    found = re.search(r"\b%s\s*:\s*\[([^\]]*)\]" % key, text)

    if not found or not found.group(1).strip():
        return []

    return [int(cell) for cell in found.group(1).replace("\n", "").split(",") if cell.strip()]


def strings(text: str, key: str) -> list[str]:
    found = re.search(r"\b%s\s*:\s*\[([^\]]*)\]" % key, text)

    if not found:
        return []

    return [cell.strip().strip("'") for cell in found.group(1).replace("\n", "").split(",")
            if cell.strip()]


def restrictions(text: str, key: str) -> list[str]:
    """One `{mtype:1, ...}` or `null` per slot of a group, for the ships that restrict any."""
    found = re.search(r"\b%s\s*:\s*\[(.*?)\]" % key, text, re.S)

    if not found:
        return []

    return [
        "" if cell == "null" else " ".join(sorted(re.findall(r"(\w+)\s*:", cell)))
        for cell in re.findall(r"null|\{[^}]*\}", found.group(1))
    ]


def entries(text: str) -> list[tuple[int, str]]:
    """`123 : { ... }` pairs, counting braces rather than forbidding them.

    A pattern that stops at the first `}` reads eight hundred of EDSY's modules and silently
    drops the rest: a power distributor carries `noblueprints:{misc_agzr:1}` and a hardpoint
    carries `mats:{...}`, so the nested brace ends the match early and the entry is never
    seen. It failed silently — every power plant and every power distributor came out
    untyped, which reads exactly like a source that does not carry the field.
    """
    found = []

    for start in re.finditer(r"(\d+)\s*:\s*\{", text):
        depth, at = 1, start.end()

        while depth > 0 and at < len(text):
            depth += 1 if text[at] == "{" else -1 if text[at] == "}" else 0
            at += 1

        found.append((int(start.group(1)), text[start.end(): at - 1]))

    return found


def edsy_number(text: str, key: str) -> str:
    found = re.search(r"\b%s\s*:\s*(-?[\d.]+)" % key, text)
    return number(float(found.group(1))) if found else ""


def edsy_ships(database: str) -> dict[str, dict]:
    """Every hull EDSY declares, keyed by the symbol the journal writes.

    `figures` carries the hull figures `build_ships` reads; see there for which columns.
    `stock` is the stock fitting's module symbols, lower case, empty slots left out.
    """
    ships = {}
    block = section(database, "ship")
    generic = dict(entries(section(database, "module")))

    for found in re.finditer(r"\n\t\t *\d+\s*:\s*\{", block):
        start = found.end()
        end = block.find("\n\t\t},", start)
        whole = block[start: end if end > 0 else len(block)]
        stock = whole.find("stock:")
        head = whole[: stock if stock >= 0 else len(whole)]

        symbol = re.search(r"fdname\s*:\s*'([^']+)'", head)
        identifier = re.search(r"\bid\s*:\s*(\d+)", head)
        slots = re.search(r"slots:\{(.*?)\n\t\t\t\},", head, re.S)

        if not symbol or not slots:
            continue

        named = re.search(r"\n\t\t\tslotnames:\{(.*?)\n\t\t\t\},", head, re.S)
        reserved = re.search(r"\n\t\t\treserved:\{(.*?)\n\t\t\t\},", head, re.S)
        groups = ("hardpoint", "utility", "component", "military", "internal")

        hull = symbol.group(1).lower()
        fitted = []

        if stock >= 0:
            stocked = re.search(r"stock:\{(.*?)\n\t\t\t\},", whole, re.S)
            armoury = re.search(r"module:\{(.*?)\n\t\t\t\},", whole, re.S)
            own = dict(entries(armoury.group(1))) if armoury else {}

            for group in groups:
                for module in numbers(stocked.group(1) if stocked else "", group):
                    if module == 0:
                        continue

                    cell = own.get(abs(module)) or generic.get(abs(module), "")
                    name = re.search(r"\bfdname\s*:\s*'([^']+)'", cell)

                    if not name:
                        raise SystemExit(f"EDSY's stock fitting for {hull} names id {module}, "
                                         f"which resolves to no module symbol")

                    fitted.append(name.group(1).lower())

        ships[hull] = {
            "id": int(identifier.group(1)) if identifier else None,
            "sizes": {group: numbers(slots.group(1), group) for group in groups},
            "names": {group: strings(named.group(1), group) for group in groups} if named else {},
            "restrict": {group: restrictions(reserved.group(1), group) for group in groups}
                        if reserved else {},
            "figures": {
                "topspd": edsy_number(head, "topspd"),
                "bstspd": edsy_number(head, "bstspd"),
                "armour": edsy_number(head, "armour"),
                "shields": edsy_number(head, "shields"),
                "mass": edsy_number(head, "mass"),
                "hardness": edsy_number(head, "hardness"),
                "class": edsy_number(head, "class"),
                "crew": edsy_number(head, "crew"),
                "cost": edsy_number(head, "cost"),
                "fuelreserve": edsy_number(head, "fuelreserve"),
                "masslock": edsy_number(head, "masslock"),
            },
            "stock": fitted,
        }

    return ships


def edsy_bulkheads(database: str) -> dict[str, dict]:
    """Every hull's armour EDSY declares, keyed by symbol, in coriolis-data's field names.

    Mass and cost are on the hull's own armour entry; boost and resistances are on the generic
    armour module it is keyed by, in percent. EDSY gives no caustic resistance.
    """
    generic = dict(entries(section(database, "module")))
    armour = {}

    for found in re.finditer(r"(\d+)\s*:\s*\{([^{}]*fdname\s*:\s*'(\w+_Armour_\w+)'[^{}]*)\}",
                             section(database, "ship")):
        local, shared = found.group(2), generic.get(int(found.group(1)), "")

        def value(cell: str, key: str, scale: float = 1) -> float | None:
            text = edsy_number(cell, key)
            return round(float(text) / scale, 4) if text else None

        armour[found.group(3).lower()] = {
            "mass": value(local, "mass"),
            "cost": value(local, "cost"),
            "hullboost": value(shared, "hullbst", 100),
            "kinres": value(shared, "kinres", 100),
            "thermres": value(shared, "thmres", 100),
            "explres": value(shared, "expres", 100),
        }

    return armour


def edsy_groups(database: str) -> list[list[str]]:
    """Which module types each kind of slot accepts.

    `component` is a list rather than a map — one entry per core slot, in the order
    `CORE_SLOTS` gives — because a power plant and a fuel tank are both core internals and
    neither goes in the other's socket.
    """
    # Commented out rather than deleted is how EDSY takes a type back out of a group — an
    # AX explosive is not a hardpoint any more and a shield booster was never an internal —
    # so reading past the comments would offer two kinds of module in slots that refuse them.
    block = re.sub(r"/\*.*?\*/", "", section(database, "group"), flags=re.S)

    def mtypes(text: str) -> str:
        return " ".join(sorted(re.findall(r"(\w+)\s*:\s*1", text)))

    built = []

    for group in ("hardpoint", "utility"):
        found = re.search(r"\b%s\s*:\s*\{\s*mtypes:\{([^}]*)\}" % group, block)
        built.append([group, mtypes(found.group(1)) if found else ""])

    component = re.search(r"component\s*:\s*\[(.*?)\n\t\t\]", block, re.S)
    cells = re.findall(r"mtypes:\{([^}]*)\}", component.group(1)) if component else []

    for name, cell in zip(CORE_SLOTS, cells):
        built.append([name, mtypes(cell)])

    for group, kind in (("military", "military"), ("internal", "optional")):
        found = re.search(r"\b%s\s*:\s*\{\s*mtypes:\{([^}]*)\}" % group, block, re.S)
        built.append([kind, mtypes(found.group(1)) if found else ""])

    return built


def edsy_limits(database: str) -> list[list[str]]:
    """`eddb.limit{}` — how many modules of one limit group a ship may carry.

    The group itself is on each module, from `edsy_modules`; this is the maximum. Both halves
    are needed and neither is derivable from the other. Measured over 2,863 `Loadout` events,
    every group the corpus contains maxes out at one — but it contains no AX or Guardian
    weapon at all, so measuring alone would have shipped `hex` as one-per-ship and hidden
    three quarters of an anti-xeno loadout. The source says 4, and the source is right.
    """
    found = re.search(r"\n\tlimit\s*:\s*\{(.*?)\n\t\},", database, re.S)

    if not found:
        return []

    return sorted(
        [group, most]
        for group, most in re.findall(r"'([a-z_]+)'\s*:\s*(\d+)", found.group(1))
    )


def edsy_modules(database: str, hulls: dict[int, str]) -> dict[str, tuple[str, str, str, str]]:
    """Symbol to (module type, the hulls it is restricted to, whether it must fill its slot).

    Two passes, because a bulkhead is declared twice. The generic modules carry their own
    `mtype`; a hull's armour is listed inside that hull with the id of the generic entry and
    no type of its own, so the type is joined back through the id — the same shape as the
    bulkhead join two functions up, for the same reason.

    A bulkhead found inside a hull is restricted to that hull, which is not a rule anybody
    had to write down: it is what being declared there means. Everything else takes its
    restriction from EDSY's own `reserved`, mapped out of EDSY's ship numbering here so
    nothing downstream has to know EDSY exists. Empty means every hull, which is almost all
    of them — the ones that carry a list are fighter hangars, luxury cabins and the Mk II
    range.
    """
    def field(cell: str, key: str) -> str:
        found = re.search(r"\b%s\s*:\s*'([^']+)'" % key, cell)
        return found.group(1) if found else ""

    generic = {}

    for identifier, cell in entries(section(database, "module")):
        generic[identifier] = cell

    built = {}

    def record(symbol: str, cell: str, mtype: str, hull: str = "") -> None:
        reserved = re.search(r"reserved\s*:\s*\{([^}]*)\}", cell)
        ships = sorted(
            hulls[int(identifier)]
            for identifier in re.findall(r"(\d+)\s*:", reserved.group(1) if reserved else "")
            if int(identifier) in hulls
        )

        built[symbol.lower()] = (
            mtype,
            hull or " ".join(ships),
            "1" if "noundersize" in cell else "",
            field(cell, "limit"),
        )

    for identifier, cell in generic.items():
        if field(cell, "fdname"):
            record(field(cell, "fdname"), cell, field(cell, "mtype"))

    ships = section(database, "ship")

    for found in re.finditer(r"\n\t\t *\d+\s*:\s*\{", ships):
        head = ships[found.end(): ships.find("\n\t\t},", found.end())]
        hull = field(head, "fdname").lower()

        armoury = re.search(r"module:\{(.*?)\n\t\t\t\},", head, re.S)

        if not hull or not armoury:
            continue

        for identifier, cell in entries(armoury.group(1)):
            symbol = field(cell, "fdname")

            if not symbol:
                continue

            record(
                symbol,
                cell,
                field(cell, "mtype") or field(generic.get(identifier, ""), "mtype"),
                hull)

    return built


MASSLESS_TYPES = ("ifs", "iafmu", "ir", "ifa")


def eddb_only_modules(
    database: str, types: dict[str, tuple[str, str, str, str]], unique: dict[str, list[str]]
) -> dict[str, list[str]]:
    """Mass and power for a `cch`, `ifh`, `icr`, `ipvh`, `ipc` or `isbs` module neither `outfitting.csv` nor
    coriolis-data measures, and a cargo rack's capacity, off EDSY's own module cell — the same one `edsy_modules` already reads for the
    type. The cargo hatch, whose `fdid` is null, has no row at all yet and gets a full one,
    named from EDSY since nothing else names it. The Mk II vessel hangars and the `_free`
    fighter hangars already have a row and a real name — Frontier shipped them ahead of
    coriolis-data, and `outfitting.csv` has since caught up — so those keep the name they
    already carry and take only the figures they are missing.

    A row already measured (`Mass` or `Power` already set) is left alone: measured beats
    modelled, and this only fills a gap coriolis-data left, never overwrites what it reported.
    """
    def field(cell: str, key: str) -> str:
        found = re.search(r"\b%s\s*:\s*'([^']*)'" % key, cell) or re.search(
            r"\b%s\s*:\s*(-?[\d.]+)" % key, cell)
        return found.group(1) if found else ""

    def figure(cell: str, key: str) -> str:
        value = field(cell, key)
        return number(float(value)) if value else ""

    facts = {}

    for _, cell in entries(section(database, "module")):
        symbol = field(cell, "fdname")

        if symbol:
            facts[symbol.lower()] = cell

    extra = {}

    for symbol, (mtype, _, _, _) in types.items():
        cell = facts.get(symbol)
        existing = unique.get(symbol)

        if mtype in MASSLESS_TYPES:
            # Neither coriolis-data nor EDSY gives these a mass; they weigh nothing.
            if existing is not None and not existing[5]:
                extra[symbol] = [*existing[:5], "0", *existing[6:]]
            continue

        if mtype not in ("cch", "ifh", "icr", "ipvh", "ipc", "isbs"):
            continue

        if cell is None or (existing is not None and (existing[5] or existing[6])):
            continue

        # These types only take figures; they never gain a row from EDSY alone.
        if mtype in ("ipvh", "ipc", "isbs") and existing is None:
            continue

        # A cargo rack only takes figures; it never gains a row from EDSY alone.
        if mtype == "icr" and existing is None:
            continue

        row = list(existing) if existing is not None else [
            symbol, field(cell, "name"), "", "", mount_of(symbol), "", "", "", "",
            *([""] * 18)]

        if not row[1]:
            continue

        row[2] = row[2] or figure(cell, "class")
        row[3] = row[3] or field(cell, "rating")
        row[5] = figure(cell, "mass")
        row[6] = figure(cell, "pwrdraw")
        row[7] = row[7] or figure(cell, "integ")
        row[8] = row[8] or figure(cell, "cost")

        if capacity := figure(cell, "cargocap"):
            row[21] = row[21] or f"capacity={capacity}"

        # EDSY gives no cargo rack or cargo hatch a mass; both weigh nothing.
        if mtype in ("icr", "cch"):
            row[5] = row[5] or "0"

        extra[symbol] = row

    return extra


def build_slots(ships: dict[str, dict]) -> list[list[str]]:
    """Every outfitting slot of every hull, as the journal names it.

    Cosmetics are not here at all. A paint job, a bobble and a ship kit are slots in the
    `Loadout` event and are not things anybody outfits, so a table of what can be fitted
    would be lying to include them — which also makes this table the answer to "is this slot
    part of outfitting", asked the one way that cannot go stale: by the slot not being in it.
    """
    built = []

    for hull, ship in sorted(ships.items()):
        def named(group: str, index: int, ship=ship) -> str:
            override = ship["names"].get(group) or []
            return override[index] if index < len(override) else ""

        def restrict(group: str, index: int, ship=ship) -> str:
            cells = ship["restrict"].get(group) or []
            return cells[index] if index < len(cells) else ""

        hardpoints = ship["sizes"]["hardpoint"]

        for index, size in enumerate(hardpoints):
            word = HARDPOINT_SIZES[size] if size < len(HARDPOINT_SIZES) else "Unknown"
            ordinal = sum(1 for other in hardpoints[:index + 1] if other == size)

            built.append([
                hull,
                named("hardpoint", index) or "%sHardpoint%d" % (word, ordinal),
                "hardpoint",
                str(size),
                restrict("hardpoint", index),
            ])

        for index, _ in enumerate(ship["sizes"]["utility"]):
            built.append([
                hull,
                named("utility", index) or "TinyHardpoint%d" % (index + 1),
                "utility",
                "0",
                restrict("utility", index),
            ])

        for index, size in enumerate(ship["sizes"]["component"]):
            if index >= len(CORE_SLOTS):
                continue

            built.append([
                hull,
                named("component", index) or CORE_SLOTS[index],
                "core",
                str(size),
                restrict("component", index),
            ])

        # Military compartments are optional internals that only take reinforcement, so they
        # are that kind carrying a restriction rather than a kind of their own — which is
        # what the outfitting screen shows and what a Commander means by "my internals".
        for index, size in enumerate(ship["sizes"]["military"]):
            built.append([
                hull,
                named("military", index) or "Military%02d" % (index + 1),
                "optional",
                str(size),
                restrict("military", index) or "military",
            ])

        for index, size in enumerate(ship["sizes"]["internal"]):
            built.append([
                hull,
                named("internal", index) or "Slot%02d_Size%d" % (index + 1, size),
                "optional",
                str(size),
                restrict("internal", index),
            ])

    return built


# Symbol prefixes Frontier has removed from the game before FDevIDs' `outfitting.csv` says so.
# Matching rows get `removed` in `entitlement` where FDevIDs' own value is empty. The other
# generators read the mark from the table.
REMOVED_AHEAD_OF_FDEVIDS = ()


def edsy_identities(
    database: str, shipyard: list[dict], outfitting: list[dict]
) -> tuple[list[dict], list[dict]]:
    """`shipyard.csv` and `outfitting.csv` rows, in FDevIDs' shape, for hulls and modules EDSY
    names and FDevIDs does not yet.

    A hull EDSY gives no `fdid` gets an empty id. A module with no `fdid` is reported and left
    out, because `outfitting` is keyed by id.
    """
    hulls = {row["symbol"].lower() for row in shipyard}
    modules = {row["symbol"].lower() for row in outfitting}
    generic = dict(entries(section(database, "module")))
    ships, parts, idless = [], [], []

    def field(cell: str, key: str) -> str:
        found = re.search(r"\b%s\s*:\s*'([^']*)'" % key, cell) or re.search(
            r"\b%s\s*:\s*(\d+)" % key, cell)
        return found.group(1) if found else ""

    def part(cell: str, name: str, ship: str) -> None:
        symbol, fdid = field(cell, "fdname"), field(cell, "fdid")

        if not symbol or symbol.lower() in modules:
            return

        if not fdid:
            idless.append(symbol)
            return

        modules.add(symbol.lower())
        parts.append({
            "id": fdid, "symbol": symbol, "category": "", "name": name, "mount": "",
            "guidance": "", "ship": ship, "class": field(cell, "class") or "1",
            "rating": field(cell, "rating") or "I", "entitlement": "",
        })

    block = section(database, "ship")

    for found in re.finditer(r"\n\t\t *\d+\s*:\s*\{", block):
        end = block.find("\n\t\t},", found.end())
        whole = block[found.end(): end if end > 0 else len(block)]
        stock = whole.find("stock:")
        head = whole[: stock if stock >= 0 else len(whole)]
        symbol, name = field(head, "fdname"), field(head, "name")

        if not symbol or symbol.lower() in hulls:
            continue

        ships.append({"id": field(head, "fdid"), "symbol": symbol, "name": name, "entitlement": ""})
        armoury = re.search(r"module:\{(.*?)\n\t\t\t\},", whole, re.S)

        for key, cell in entries(armoury.group(1) if armoury else ""):
            part(cell, field(generic.get(key, ""), "name"), name)

    for _, cell in entries(section(database, "module")):
        if field(cell, "fdname").lower().startswith(("hpt_", "int_")):
            part(cell, re.sub(r" \(Cap: \d+\)$", "", field(cell, "name")), "")

    print(f"From EDSY ahead of FDevIDs: {len(ships)} hulls, {len(parts)} modules"
          + ("" if ships or parts else "; FDevIDs has caught up, so edsy_identities can go"))

    for row in ships + parts:
        print(f"  {row['symbol']} {row['name']}")

    if idless:
        print("Named by EDSY with no fdid, so not written: " + ", ".join(sorted(idless)))

    return ships, parts


def mark_removed(modules: list[list[str]]) -> None:
    column = MODULE_COLUMNS.index("entitlement")

    for prefix in REMOVED_AHEAD_OF_FDEVIDS:
        matched = [row for row in modules if row[0].startswith(prefix)]

        if not matched:
            raise SystemExit(f"removed prefix {prefix!r} matches no module")

        if all(row[column] == "removed" for row in matched):
            print(f"FDevIDs already says removed for {prefix!r}; delete it from REMOVED_AHEAD_OF_FDEVIDS")

        for row in matched:
            if not row[column]:
                row[column] = "removed"


def main() -> None:
    sha, ship_paths, module_paths = coriolis_files()

    database = edsy_database()
    shipyard = rows("shipyard.csv")
    identities = rows("outfitting.csv")
    early_ships, early_modules = edsy_identities(database, shipyard, identities)
    shipyard += early_ships
    identities += early_modules
    outfitting = {int(row["id"]): row for row in identities}

    # The same rows keyed the other way, so a module coriolis-data gives no usable id for can
    # still be named by the naming authority. See build_modules.
    by_symbol = {row["symbol"].lower(): row for row in identities}

    documents = ship_documents(ship_paths)

    hulls = edsy_ships(database)

    ships, unkeyed = build_ships(documents, shipyard, hulls)
    generic, mismatched, unnamed, duplicated = build_modules(
        module_paths, outfitting, by_symbol)
    unnamed = inherit_family_names(generic, unnamed)
    bulkheads, unmeasured, unkeyed_bulkheads = build_bulkheads(
        documents, outfitting, edsy_bulkheads(database))

    # One symbol can appear in more than one coriolis file. Last wins would be arbitrary;
    # sorting and de-duplicating on the key keeps the output stable between runs.
    unique = {row[0]: row for row in sorted(generic + bulkheads)}

    kinds = edsy_groups(database)
    slots = build_slots(hulls)

    # The join, and its miss is reported rather than hidden: a module with no type is one no
    # slot will offer, which is a quiet hole in a picker rather than a wrong figure anywhere.
    types = edsy_modules(database, {ship["id"]: hull for hull, ship in hulls.items()})
    limits = edsy_limits(database)

    # Figures for a cargo hatch or fighter hangar neither id source measures, ahead of
    # `disambiguate` so a newly-added row takes part in it rather than dodging it — see
    # `eddb_only_modules`.
    unique.update(eddb_only_modules(database, types, unique))

    modules = disambiguate(sorted(unique.values()))
    mark_removed(modules)

    # Everything EDSY has a type for that never became a row: no `outfitting.csv` name and no
    # coriolis-data figures, so `build_modules` never saw it, and `eddb_only_modules` above
    # found no full row for it either.
    named = {row[0] for row in modules}

    unstocked = sorted(
        f"{hull} names {symbol}"
        for hull, edsy in hulls.items()
        for symbol in edsy["stock"]
        if symbol not in named)

    if unstocked:
        raise SystemExit("stock modules with no row in the module table: " + ", ".join(unstocked))

    unnamed_modules = sorted(
        [symbol, edsy[0]] for symbol, edsy in types.items() if symbol not in named and edsy[0])
    untyped = []

    for row in modules:
        if row[0] in types:
            row[18], row[19], row[20], row[23] = types[row[0]]
        else:
            untyped.append(row[0])

    # Every mount agrees with the symbol it sits beside. True by construction — `build_modules`
    # takes the mount from `mount_of` and not from the row — so this is here to stop a future
    # edit silently handing the column back to `outfitting.csv`, which is wrong on four rows.
    # The same assertion runs in CI against the shipped table, in SpecificationTests, because
    # this script is not part of the build and nothing would otherwise notice.
    disagreeing = [(row[0], row[4]) for row in modules if row[4] != mount_of(row[0])]

    if disagreeing:
        raise SystemExit(
            "modules whose mount contradicts their own symbol: "
            + ", ".join(f"{symbol} says {mount!r}" for symbol, mount in disagreeing)
        )

    lines = [
        "# Generated by tools/gen-elite-specs.py. Do not edit by hand — rerun the tool.",
        "# Derived from EDCD/FDevIDs (shipyard.csv, outfitting.csv) for names and the symbols",
        "# the journal writes, joined on Frontier's own ids with EDCD/coriolis-data for the",
        "# figures. See that script for why this table is derived rather than written.",
        "# The slot layout is EDSY's, which is the only one of the three that carries what",
        "# the journal calls an empty slot — see edsy_database() for why neither other source",
        "# can supply it. Cosmetic slots are deliberately absent: this table is what can be",
        "# outfitted, so a paint job is not in it.",
        "# Bulkheads are per-hull and live in coriolis-data's ship files rather than its",
        "# modules/, and their names carry the hull because every hull has a",
        "# Lightweight Alloy. Class and rating are placeholders for armour and are dropped.",
        "# Game data is Frontier's, used under their media usage rules — see NOTICE.",
        f"# Ships: {len(ships)}. Modules: {len(modules)}, of which bulkheads {len(bulkheads)}. "
        f"Known but unmeasured: {len(unkeyed)}.",
        f"# Slots: {len(slots)} across {len(hulls)} hulls. Modules with no type: {len(untyped)}.",
        f"# coriolis-data tree {sha[:12]}. EDSY eddb.js as of the same day.",
        f"# Built: {datetime.date.today().isoformat()}.",
        "[ships]",
        "\t".join(SHIP_COLUMNS),
    ]

    lines += ["\t".join(row) for row in ships]
    lines += ["[modules]", "\t".join(MODULE_COLUMNS)]
    lines += ["\t".join(row) for row in modules]

    # What each kind of slot accepts, then every hull's slots in outfitting-screen order.
    lines += ["[module-limits]", "\t".join(LIMIT_COLUMNS)]
    lines += ["\t".join(row) for row in limits]
    lines += ["[slot-kinds]", "\t".join(SLOT_KIND_COLUMNS)]
    lines += ["\t".join(row) for row in kinds]
    lines += ["[slots]", "\t".join(SLOT_COLUMNS)]
    lines += ["\t".join(row) for row in slots]

    # Named and nothing else. A ship in this section exists and d47 has no figures for it,
    # which is a different answer from never having heard of it.
    lines += ["[known-but-unmeasured]", *unkeyed]

    # The module equivalent, and it is not the same gap. A ship here has a *name* and no figures;
    # a module here has neither, because `outfitting.csv` and coriolis-data both lack it entirely
    # and only EDSY's slot database knows the symbol exists at all. Frontier ships modules ahead of
    # the id sources — the Mk II fighter bay and the Mk II passenger cabins on 2026-08-20 — and
    # until now they were dropped, so a fitted one reached the Commander as
    # `int fighterbaymk2 size5 class1 free`: the symbol with its underscores taken out, which is
    # what `ModuleNames.ReadableOrNull` does to anything it does not know.
    #
    # **The type is what makes this worth writing down.** EDSY says the Mk II bay is `ifh`, which
    # is the type the three original Fighter Hangars carry, so d47 can name it by its group — a
    # fact derived from its own table rather than a name invented for it.
    lines += ["[known-but-unnamed]", "\t".join(UNNAMED_COLUMNS)]
    lines += ["\t".join(row) for row in unnamed_modules]

    OUTPUT.write_text("\n".join(lines) + "\n", encoding="utf-8", newline="\n")

    print(f"Wrote {len(ships)} ships and {len(modules)} modules "
          f"({len(bulkheads)} of them bulkheads) to {OUTPUT}")

    if unkeyed:
        print(f"No shipyard.csv row, recorded as known but unmeasured: {', '.join(unkeyed)}")

    # Named by symbol rather than counted. A count says how much was lost and a list says
    # what, and only the second can be checked against the outfitting screen by hand.
    if unnamed:
        print(f"{len(unnamed)} modules are in neither outfitting.csv index and were named "
              f"from their file:")
        for symbol, name, source in sorted(unnamed):
            print(f"    {symbol} -> {name!r} (from {source})")

    # The ids coriolis-data got wrong. Reported every run rather than pinned to a known list:
    # this is upstream data that can be fixed upstream, and a run that stops mentioning a
    # symbol is the signal that it was.
    if mismatched:
        print(f"{len(mismatched)} coriolis-data edIDs resolve to a different module and were "
              f"discarded in favour of the symbol:")
        for symbol, landed in sorted(mismatched):
            print(f"    {symbol} -> {landed}")

    # Counted rather than listed: this one is upstream housekeeping rather than a fault in
    # anything d47 ships, and the rule that resolves it is stated in build_modules.
    if duplicated:
        print(f"{len(duplicated)} symbols are declared more than once by coriolis-data; the "
              f"entry it keyed to Frontier's id was kept")

    print(f"Wrote {len(slots)} slots across {len(hulls)} hulls")

    if untyped:
        print(f"{len(untyped)} modules have no EDSY type, so no slot will offer them: "
              f"{', '.join(untyped[:12])}{' …' if len(untyped) > 12 else ''}")

    if unmeasured:
        print(f"{len(unmeasured)} bulkheads had no coriolis-data figures and carry a name "
              f"only: {', '.join(unmeasured)}")

    # The one direction that is not survivable. A bulkhead nothing can key is a bulkhead the
    # journal can name and this table cannot, which is the failure that started all this.
    if unkeyed_bulkheads:
        raise SystemExit(
            "coriolis-data bulkheads with no outfitting.csv row, so nothing to key them by: "
            + ", ".join(unkeyed_bulkheads)
        )


if __name__ == "__main__":
    main()
