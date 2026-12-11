#!/usr/bin/env python3
"""Regenerate d47's Guardian log tables.

Not part of the build. Its output is committed as `src/D47.Core/Knowledge/GuardianLogs.tsv` and
`GuardianLogSites.tsv` and shipped as embedded resources; the app never runs this and never reaches
the network for it. Run it after gen-guardian-sites.py, when Canonn lists new sites:

    python tools/gen-guardian-logs.py

Reads Canonn's data files at ruins.canonn.tech/data, from canonn-science/GR-RuinsComboMap (GPL-3.0),
and takes facts only: no code, log text or artwork. Ruins come from getRuinList.json, one
siteids/<siteID>.json for each site and grcodexdata.json; structures from gssites.json,
gsobelisks.json and gscodexdata.json. A site is joined to GuardianSites.tsv by system address and body
name, without case; a site whose body is not there is printed and left out. A file served with a
stray closing brace before its JSON is read without it, and its name is printed.
"""

from __future__ import annotations

import json
import sys
import time
import urllib.error
import urllib.request
from pathlib import Path

from body_conditions import PAUSE

AGENT = "d47-gen-guardian-logs"

DATA = "https://ruins.canonn.tech/data/"

KNOWLEDGE = Path(__file__).resolve().parent.parent / "src" / "D47.Core" / "Knowledge"
SITES = KNOWLEDGE / "GuardianSites.tsv"
MATERIALS = KNOWLEDGE / "Materials.tsv"
LOGS_OUTPUT = KNOWLEDGE / "GuardianLogs.tsv"
LOG_SITES_OUTPUT = KNOWLEDGE / "GuardianLogSites.tsv"

ITEMS = {
    "Urn": "ancienturn",
    "Totem": "ancienttotem",
    "Casket": "ancientcasket",
    "Tablet": "ancienttablet",
    "Orb": "ancientorb",
    "Relic": "ancientrelic",
    "Thargoid Sensor": "unknownartifact",
    "Thargoid Probe": "unknownartifact2",
    "Thargoid Link": "unknownartifact3",
    "Cyclops Tissue": "thargoidtissuesampletype1",
    "Basilisk Tissue": "thargoidtissuesampletype2",
    "Medusa Tissue": "thargoidtissuesampletype3",
}


def download(name: str) -> str:
    request = urllib.request.Request(DATA + name, headers={"User-Agent": AGENT})

    for attempt in range(3):
        try:
            with urllib.request.urlopen(request, timeout=30) as response:
                return response.read().decode("utf-8-sig")
        except (urllib.error.URLError, TimeoutError):
            if attempt == 2:
                raise
            time.sleep(2 * (attempt + 1))

    raise AssertionError("unreachable")


def read(name: str) -> object:
    text = download(name)

    if text.startswith("}"):
        print(f"  {name} starts with a stray closing brace, read without it", file=sys.stderr)
        text = text.lstrip("}")

    try:
        return json.loads(text)
    except json.JSONDecodeError as error:
        raise SystemExit(f"{name} is not JSON: {error}") from error


def table_rows(path: Path, first: str) -> list[list[str]]:
    lines = path.read_text(encoding="utf-8").split("\n")

    return [line.split("\t") for line in lines if line and not line.startswith("#") and not line.startswith(first + "\t")]


def number(value: object) -> str:
    return f"{float(str(value)):.5f}".rstrip("0").rstrip(".")


def symbol(artifact: dict[str, object], materials: set[str]) -> str:
    name = str(artifact["artifactName"])

    if name not in ITEMS or ITEMS[name] not in materials:
        raise SystemExit(f"no Materials.tsv symbol for the item {name}")

    return ITEMS[name]


def log_rows(kind: str, prefix: str, entries: list[dict[str, object]], materials: set[str]) -> dict[tuple[str, str, int], list[str]]:
    rows: dict[tuple[str, str, int], list[str]] = {}

    for entry in entries:
        category = str(entry[f"{prefix}CodexCategory"]["categoryName"])
        count = int(entry["codexNumber"])
        second = entry[f"{prefix}SecondaryArtifact"]
        key = (kind, category, count)

        if key in rows:
            raise SystemExit(f"two {kind} logs are {category} {count}")

        rows[key] = [
            kind,
            category,
            str(count),
            symbol(entry[f"{prefix}PrimaryArtifact"], materials),
            symbol(second, materials) if second else "",
        ]

    return rows


def site_logs(kind: str, site: str, keys: list[tuple[str, int]], logs: dict[tuple[str, str, int], list[str]]) -> str:
    for category, count in keys:
        if (kind, category, count) not in logs:
            raise SystemExit(f"{kind} site {site} gives {category} {count}, which is not a log")

    return ";".join(f"{category} {count}" for category, count in sorted(set(keys)))


def main() -> int:
    materials = {cells[0] for cells in table_rows(MATERIALS, "symbol")}
    bodies = {(cells[1], cells[5].lower()): cells for cells in table_rows(SITES, "system")}

    logs = log_rows("ruin", "gr", read("grcodexdata.json"), materials)
    structure_codex = read("gscodexdata.json")
    logs |= log_rows("structure", "gs", structure_codex, materials)

    rows: list[tuple[tuple[str, int, str, float, float], list[str]]] = []

    def add(kind: str, site: object, address: str, body: str, latitude: object, longitude: object, layout: str, keys: list[tuple[str, int]]) -> None:
        listed = site_logs(kind, str(site), keys, logs)
        match = bodies.get((address, body.lower()))

        if match is None:
            print(f"  left out {kind} site {site} on {body} ({address}): GuardianSites.tsv has no such body", file=sys.stderr)
            return

        order = (kind, int(address), match[5], float(str(latitude)), float(str(longitude)))
        rows.append((order, [kind, match[1], match[5], number(latitude), number(longitude), layout, listed]))

    ruins = read("getRuinList.json")["data"]["grsites"]

    for index, ruin in enumerate(ruins, start=1):
        site = ruin["siteID"]
        detail = read(f"siteids/{site}.json")["data"]["grsite"]
        time.sleep(PAUSE)
        keys = []

        for obelisk in detail["activeObelisks"]:
            codex = obelisk["activeObelisk"]["grCodexData"]

            if codex:
                keys.append((str(codex["grCodexCategory"]["categoryName"]), int(codex["codexNumber"])))

        add("ruin", site, str(ruin["system"]["id"]), str(ruin["body"]["bodyName"]), ruin["latitude"], ruin["longitude"], str(ruin["type"]["type"]), keys)

        if index % 50 == 0:
            print(f"  {index}/{len(ruins)} ruin sites", file=sys.stderr, flush=True)

    obelisks = {obelisk["id"]: obelisk for obelisk in read("gsobelisks.json")}
    codex_keys = {
        entry["id"]: (str(entry["gsCodexCategory"]["categoryName"]), int(entry["codexNumber"]))
        for entry in structure_codex
    }

    for structure in read("gssites.json"):
        site = structure["siteID"]
        keys = []

        for active in structure["activeObelisks"]:
            codex = obelisks[active["activeObelisk"]]["gsCodexData"]

            if codex:
                if codex["id"] not in codex_keys:
                    raise SystemExit(f"structure site {site} gives log id {codex['id']}, which gscodexdata.json lacks")

                keys.append(codex_keys[codex["id"]])

        add("structure", site, str(structure["system"]["id64"]), str(structure["body"]["bodyName"]), structure["latitude"], structure["longitude"], str(structure["type"]["type"]), keys)

    if not logs or not rows:
        raise SystemExit("Canonn lists no Guardian log or site")

    stamp = time.strftime("%Y-%m-%d", time.gmtime())
    source = f"# Source: Canonn's data files at ruins.canonn.tech/data (canonn-science/GR-RuinsComboMap, GPL-3.0), {stamp}."
    terms = "# Facts only. Game data is Frontier's, used under their media usage rules; see NOTICE."
    banner = "# Generated by tools/gen-guardian-logs.py. Do not edit by hand — rerun the tool."

    write(LOGS_OUTPUT, [
        banner,
        source,
        "# One row per Guardian log: the Materials.tsv symbols of the items it needs; second is empty for one item.",
        terms,
        "kind\tcategory\tnumber\tfirst\tsecond",
    ], [logs[key] for key in sorted(logs)])

    write(LOG_SITES_OUTPUT, [
        banner,
        source,
        "# One row per Guardian site, joined to GuardianSites.tsv by address and body. logs lists the",
        "# category and number of each log an active obelisk at the site gives.",
        terms,
        "kind\taddress\tbody\tlatitude\tlongitude\ttype\tlogs",
    ], [cells for _, cells in sorted(rows, key=lambda row: row[0])])

    return 0


def write(path: Path, header: list[str], rows: list[list[str]]) -> None:
    path.write_text(
        "\n".join(header + ["\t".join(cells) for cells in rows]) + "\n",
        encoding="utf-8",
        newline="\n")

    print(f"Wrote {len(rows)} rows to {path}", file=sys.stderr)


if __name__ == "__main__":
    sys.exit(main())
