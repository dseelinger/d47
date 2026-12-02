#!/usr/bin/env python3
"""Regenerate d47's Guardian sites table.

Not part of the build. Its output is committed as `src/D47.Core/Knowledge/GuardianSites.tsv` and
shipped as an embedded resource; the app never runs this and never reaches the network for it.
Run it when the galaxy search host lists new Guardian sites:

    python tools/gen-guardian-sites.py

Pages spansh.co.uk's body search by every Guardian landmark type and subtype, joins the rows by
body, and writes one row per body that holds a ruin or a structure. A body is a structure when it
has a "Guardian Structure" landmark, a "Guardian Data Terminal" or a "Guardian Pylon", or when
Canonn's guardian_structures.json lists it; any other body with a "Guardian Ruin" landmark, a
"Guardian Codex", a "Guardian Relic Tower" or a "Guardian Sentinel" is a ruin. A body with a
"Guardian Beacon" and none of those is left out.

A structure's layouts come from spansh's subtypes and, where spansh names none, from Canonn's
`Site Type`. Where both name a layout and they differ, the body is printed and spansh's is kept.
A body Canonn lists under two layouts and spansh names none keeps an empty layouts cell.
"""

from __future__ import annotations

import json
import sys
import time
import urllib.request
from pathlib import Path

from body_conditions import PAGE_SIZE, PAUSE, search

AGENT = "d47-gen-guardian-sites"

OUTPUT = Path(__file__).resolve().parent.parent / "src" / "D47.Core" / "Knowledge" / "GuardianSites.tsv"

STRUCTURE_TYPES = {"Guardian Structure"}
STRUCTURE_SUBTYPES = {"Guardian Data Terminal", "Guardian Pylon"}
RUIN_TYPES = {"Guardian Ruin"}
RUIN_SUBTYPES = {"Guardian Codex", "Guardian Relic Tower", "Guardian Sentinel"}
LAYOUTS = ["Bear", "Bowl", "Crossroads", "Fistbump", "Hammerbot", "Lacrosse", "Robolobster", "Squid", "Stickyhand", "Turtle"]

SPANSH_LAYOUTS = [layout for layout in LAYOUTS if layout != "Stickyhand"]

CANONN_STRUCTURES = "https://storage.googleapis.com/canonn-downloads/guardian_structures.json"

FILTERS = [
    *(("landmark_type", value) for value in sorted(STRUCTURE_TYPES | RUIN_TYPES)),
    *(("landmark_subtype", value) for value in sorted(STRUCTURE_SUBTYPES | RUIN_SUBTYPES)),
    *(("landmark_subtype", value) for value in SPANSH_LAYOUTS),
]


def every_page(field: str, value: str) -> list[dict[str, object]]:
    bodies: list[dict[str, object]] = []
    page = 0

    while True:
        found = search(value, page, AGENT, field)
        bodies += found
        time.sleep(PAUSE)

        if len(found) < PAGE_SIZE:
            return bodies

        page += 1


def canonn_layouts() -> dict[str, set[str]]:
    """Canonn's structure layouts by lower-cased full body name."""
    request = urllib.request.Request(CANONN_STRUCTURES, headers={"User-Agent": AGENT})

    with urllib.request.urlopen(request, timeout=60) as response:
        records = json.loads(response.read().decode("utf-8"))

    found: dict[str, set[str]] = {}

    for record in records:
        name = f"{record['System Name']} {record['Body Name']}".strip().lower()
        layout = str(record["Site Type"])

        if layout not in LAYOUTS:
            print(f"  canonn names an unknown layout {layout} at {name}", file=sys.stderr)
            continue

        found.setdefault(name, set()).add(layout)

    return found


def kind(landmarks: list[dict[str, object]]) -> str | None:
    types = {str(landmark.get("type", "")) for landmark in landmarks}
    subtypes = {str(landmark.get("subtype", "")) for landmark in landmarks}

    if types & STRUCTURE_TYPES or subtypes & STRUCTURE_SUBTYPES:
        return "structure"

    if types & RUIN_TYPES or subtypes & RUIN_SUBTYPES:
        return "ruin"

    return None


def number(value: object) -> str:
    return f"{float(str(value)):.5f}".rstrip("0").rstrip(".")


def main() -> int:
    bodies: dict[int, dict[str, object]] = {}

    for index, (field, value) in enumerate(FILTERS, start=1):
        found = every_page(field, value)

        for body in found:
            bodies[int(str(body["id64"]))] = body

        print(f"  [{index}/{len(FILTERS)}] {field} {value} — {len(found)} bodies", file=sys.stderr)

    canonn = canonn_layouts()
    print(f"  canonn — {len(canonn)} structure bodies", file=sys.stderr)
    seen: set[str] = set()
    rows: list[list[str]] = []

    for body in bodies.values():
        landmarks = body.get("landmarks") or []
        assert isinstance(landmarks, list)
        site = kind(landmarks)
        key = str(body["name"]).lower()
        listed = canonn.get(key, set())

        if listed:
            seen.add(key)
            site = "structure"

        if site is None:
            continue

        subtypes = {str(landmark.get("subtype", "")) for landmark in landmarks}
        layouts = [layout for layout in LAYOUTS if layout in subtypes] if site == "structure" else []

        if site == "structure" and not layouts and len(listed) == 1:
            layouts = list(listed)
        elif layouts and listed and not listed <= set(layouts):
            print(f"  layouts differ at {body['name']}: spansh {';'.join(layouts)}, canonn {';'.join(sorted(listed))}", file=sys.stderr)

        rows.append([
            str(body["system_name"]),
            str(body["system_id64"]),
            number(body["system_x"]),
            number(body["system_y"]),
            number(body["system_z"]),
            str(body["name"]),
            site,
            ";".join(layouts),
        ])

    for name in sorted(set(canonn) - seen):
        print(f"  canonn lists {name}, which the spansh search did not return", file=sys.stderr)

    if not rows:
        raise SystemExit("spansh lists no Guardian ruin or structure")

    rows.sort(key=lambda cells: (cells[0], cells[5]))
    systems = len({cells[1] for cells in rows})

    header = [
        "# Generated by tools/gen-guardian-sites.py. Do not edit by hand — rerun the tool.",
        f"# Sources: spansh.co.uk api/bodies/search and Canonn's guardian_structures.json, {time.strftime('%Y-%m-%d', time.gmtime())}. Every body",
        "# with a Guardian ruin or structure landmark, joined by body. A body with a Guardian Structure, Data",
        "# Terminal or Pylon, or that Canonn lists, is a structure; any other with a Guardian Ruin, Codex,",
        "# Relic Tower or Sentinel is a ruin. layouts lists the structure layouts spansh names, or Canonn's",
        "# where spansh names none. Game data is Frontier's, used under their media usage rules; see NOTICE.",
        "system\taddress\tx\ty\tz\tbody\tkind\tlayouts",
    ]

    OUTPUT.write_text(
        "\n".join(header + ["\t".join(cells) for cells in rows]) + "\n",
        encoding="utf-8",
        newline="\n")

    print(f"\nWrote {len(rows)} bodies in {systems} systems to {OUTPUT}", file=sys.stderr)
    return 0


if __name__ == "__main__":
    sys.exit(main())
