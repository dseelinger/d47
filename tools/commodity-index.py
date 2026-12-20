#!/usr/bin/env python3
"""Build the index of commodity prices across the galaxy from Spansh's station dump.

Not part of the build. Run by .github/workflows/commodity-index.yml; writes only the --out file.

    python tools/commodity-index.py --out <commodities.tsv> [--dump <url or file>] [--materials <Materials.tsv>]
    python tools/commodity-index.py --last-modified [--dump <url or file>]
    python tools/commodity-index.py --check <fixture folder>

The dump is read as a gzip stream, one system per line, and is never written to disk or loaded whole. A
truncated or unreadable dump fails the run before --out is written.

Covers the symbols in Materials.tsv whose ledger is cargo, matched ignoring case, except category NonMarketable.
Reads the markets in a system's stations and in each body's stations. Leaves out fleet carriers, construction
depots, and markets whose updateTime is more than 30 days before the dump's Last-Modified. A station counts
towards the sell figures when sellPrice and demand are both above 0, and towards the buy figures when buyPrice
and supply are both above 0. An average is the mean over the counted stations, rounded half up to a whole credit.

--check runs each subfolder of the fixture folder: dump.json (the dump, uncompressed), materials.tsv,
modified.txt (the dump's Last-Modified) and expected.tsv, compared without the "# built" line.

File: UTF-8 TSV. Lines `# built <UTC>` and `# dump <Last-Modified, UTC>`, the header, then one row per
commodity ordered by symbol. A price with no station behind it is blank.
"""
import argparse
import datetime
import email.utils
import gzip
import json
import os
import sys
import urllib.request

DUMP_URL = "https://downloads.spansh.co.uk/galaxy_stations.json.gz"
USER_AGENT = "d47-commodity-index (+https://github.com/dseelinger/d47)"
HEADER = "symbol\tavg_sell\tmax_sell\tsell_stations\tavg_buy\tmin_buy\tbuy_stations"
MAX_AGE = datetime.timedelta(days=30)
EXCLUDED_TYPES = {"Drake-Class Carrier", "Space Construction Depot", "Planetary Construction Depot"}
REPO_ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DEFAULT_MATERIALS = os.path.join(REPO_ROOT, "src", "D47.Core", "Knowledge", "Materials.tsv")


class BadDump(Exception):
    pass


def read_symbols(path):
    """The cargo symbols, keyed by lower-case symbol."""
    symbols, header = {}, None
    with open(path, encoding="utf-8", newline="") as f:
        for line in f:
            line = line.rstrip("\r\n")
            if not line or line.startswith("#"):
                continue
            cells = line.split("\t")
            if header is None:
                header = cells
                continue
            row = dict(zip(header, cells))
            if row.get("ledger") == "cargo" and row.get("category") != "NonMarketable":
                symbols[row["symbol"].lower()] = row["symbol"]
    return symbols


def parse_time(text):
    moment = datetime.datetime.fromisoformat(text.strip().replace("Z", "+00:00"))
    return moment if moment.tzinfo else moment.replace(tzinfo=datetime.timezone.utc)


def stamp_text(moment):
    return moment.astimezone(datetime.timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ")


def modified_of(header, source):
    if not header:
        raise BadDump(f"{source}: no Last-Modified header")
    return email.utils.parsedate_to_datetime(header)


def open_dump(source):
    """Returns (binary stream of the gzip data, Last-Modified)."""
    if os.path.exists(source):
        modified = datetime.datetime.fromtimestamp(os.path.getmtime(source), datetime.timezone.utc)
        return open(source, "rb"), modified
    response = urllib.request.urlopen(urllib.request.Request(source, headers={"User-Agent": USER_AGENT}), timeout=60)
    return response, modified_of(response.headers.get("Last-Modified"), source)


def last_modified(source):
    if os.path.exists(source):
        return datetime.datetime.fromtimestamp(os.path.getmtime(source), datetime.timezone.utc)
    request = urllib.request.Request(source, method="HEAD", headers={"User-Agent": USER_AGENT})
    with urllib.request.urlopen(request, timeout=60) as response:
        return modified_of(response.headers.get("Last-Modified"), source)


def systems(lines):
    """Yields each system of a dump written as a JSON array with one system per line."""
    opened = closed = False
    for raw in lines:
        line = raw.decode("utf-8").strip()
        if not line:
            continue
        if not opened:
            if line != "[":
                raise BadDump("dump does not start with '['")
            opened = True
        elif closed:
            raise BadDump("text after the closing ']'")
        elif line == "]":
            closed = True
        else:
            yield json.loads(line[:-1] if line.endswith(",") else line)
    if not closed:
        raise BadDump("dump ends before its closing ']'")


def stations_of(system):
    yield from system.get("stations") or []
    for body in system.get("bodies") or []:
        yield from body.get("stations") or []


def tally(lines, symbols, modified):
    sells = {s: [] for s in symbols.values()}
    buys = {s: [] for s in symbols.values()}
    cutoff = modified - MAX_AGE
    try:
        for system in systems(lines):
            for station in stations_of(system):
                market = station.get("market")
                if not market or station.get("type") in EXCLUDED_TYPES:
                    continue
                try:
                    if parse_time(market["updateTime"]) < cutoff:
                        continue
                except (KeyError, TypeError, ValueError):
                    continue
                seen = set()
                for item in market.get("commodities") or []:
                    symbol = symbols.get(str(item.get("symbol", "")).lower())
                    if symbol is None or symbol in seen:
                        continue
                    seen.add(symbol)
                    if (item.get("sellPrice") or 0) > 0 and (item.get("demand") or 0) > 0:
                        sells[symbol].append(item["sellPrice"])
                    if (item.get("buyPrice") or 0) > 0 and (item.get("supply") or 0) > 0:
                        buys[symbol].append(item["buyPrice"])
    except (EOFError, OSError, ValueError) as e:
        raise BadDump(f"dump unreadable: {e}")
    return sells, buys


def mean(values):
    return (2 * sum(values) + len(values)) // (2 * len(values))


def render(built, modified, symbols, sells, buys):
    lines = [f"# built {stamp_text(built)}", f"# dump {stamp_text(modified)}", HEADER]
    for symbol in sorted(symbols.values()):
        s, b = sells[symbol], buys[symbol]
        lines.append("\t".join([
            symbol,
            str(mean(s)) if s else "", str(max(s)) if s else "", str(len(s)),
            str(mean(b)) if b else "", str(min(b)) if b else "", str(len(b)),
        ]))
    return "\n".join(lines) + "\n"


def without_built(text):
    return [line for line in text.splitlines() if not line.startswith("# built ")]


def check(folder):
    failures, cases = 0, sorted(n for n in os.listdir(folder) if os.path.isdir(os.path.join(folder, n)))
    for name in cases:
        case = os.path.join(folder, name)
        with open(os.path.join(case, "modified.txt"), encoding="utf-8") as f:
            modified = parse_time(f.read())
        symbols = read_symbols(os.path.join(case, "materials.tsv"))
        with open(os.path.join(case, "dump.json"), "rb") as f:
            sells, buys = tally(f, symbols, modified)
        actual = without_built(render(modified, modified, symbols, sells, buys))
        with open(os.path.join(case, "expected.tsv"), encoding="utf-8", newline="") as f:
            expected = without_built(f.read())
        if actual != expected:
            failures += 1
            print(f"commodity-index check failed: {name}", file=sys.stderr)
            for line in actual:
                print("  got      " + line, file=sys.stderr)
            for line in expected:
                print("  expected " + line, file=sys.stderr)
    if failures:
        return 1
    print(f"commodity-index check passed: {len(cases)} cases")
    return 0


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--out")
    p.add_argument("--dump", default=DUMP_URL)
    p.add_argument("--materials", default=DEFAULT_MATERIALS)
    p.add_argument("--check")
    p.add_argument("--last-modified", action="store_true")
    a = p.parse_args()
    try:
        if a.check:
            return check(a.check)
        if a.last_modified:
            print(stamp_text(last_modified(a.dump)))
            return 0
        if not a.out:
            p.error("--out is required")
        symbols = read_symbols(a.materials)
        raw, modified = open_dump(a.dump)
        with raw, gzip.GzipFile(fileobj=raw) as lines:
            sells, buys = tally(lines, symbols, modified)
    except (BadDump, OSError) as e:
        print(f"commodity-index failed: {e}", file=sys.stderr)
        return 1
    text = render(datetime.datetime.now(datetime.timezone.utc), modified, symbols, sells, buys)
    with open(a.out, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)
    print(f"rows {len(symbols)}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
