#!/usr/bin/env python3
"""Regenerate d47's two star density grids on the codex region grid.

Not part of the build. Its output is committed as `src/D47.Core/Knowledge/StarsEstimated.bin` and
`SystemsReported.bin` and shipped as embedded resources; the app never runs this and never reaches Spansh.

    python tools/gen-star-density.py                      # read the local mirror, write both grids
    python tools/gen-star-density.py --db <file>          # read the mirror at another path
    python tools/gen-star-density.py --counts <file>      # also save the boxel counts
    python tools/gen-star-density.py --from-counts <file> # write the grids from saved counts
    python tools/gen-star-density.py --limit 20000000     # a trial on the first rows of the mirror

Source: `select id64 from systems` over the local Spansh mirror (see gen-codex-bodies.py), in one pass.
No record is decompressed. An id64 holds, lowest bits first: 3 bits of mass code mc (0 is a), 7-mc bits
of z boxel, 7 bits of z sector, 7-mc bits of y boxel, 6 bits of y sector, 7-mc bits of x boxel, 7 bits of
x sector, then 11+3*mc bits of sequence number. A boxel is 10*2^mc ly on a side, a sector is 1280 ly,
and sector 0,0,0 starts at (-49985, -40985, -24105).

Estimated stars: for each mass-code-d boxel in y sectors 30 to 33, the highest sequence number plus one,
summed over the boxels of a column (the same x and z, any y), the column's sum shared among the cells it
overlaps by area.
Reported systems: the systems of mass code a to d, each boxel's systems shared among the cells it
overlaps by area. Mass codes e to h are left out: their boxels are wider than a cell and the id does not
place the system within them.

Each grid has the region grid's origin, cell size and dimensions, one level per cell. Level 0 is a cell
outside every region; in Reported systems a cell whose share is under half a system; in Estimated stars a
cell whose centre is in a column with no estimate. Levels 1 to 15 divide the logarithm of the value evenly
from the lowest value among the other cells to their 99.5th percentile.

File layout: the dump's date as ten ASCII characters (yyyy-MM-dd), the width and the height in cells as
two little-endian uint16, then the width * height levels, row by row along z, as one zlib stream.
"""

import argparse
import itertools
import sqlite3
import struct
import sys
import time
import zlib
from pathlib import Path

import numpy as np

MIRROR = Path(r"C:\d47-data\spansh\galaxy.db")

ROOT = Path(__file__).resolve().parent.parent
KNOWLEDGE = ROOT / "src" / "D47.Core" / "Knowledge"
REGIONS = KNOWLEDGE / "Regions.tsv"
ESTIMATED = KNOWLEDGE / "StarsEstimated.bin"
REPORTED = KNOWLEDGE / "SystemsReported.bin"

SCALE = 83
GRIDS_PER_LY = 4096
CELL_LY = GRIDS_PER_LY / SCALE
CELLS = 2048
EXTENT_LY = CELLS * CELL_LY

SECTOR_LY = 1280
LEVELS = 15
PERCENTILE = 99.5
MIN_REPORTED = 0.5

ESTIMATE_MASS_CODE = 3
ESTIMATE_Y_SECTORS = range(30, 34)
Y_BOXELS_PER_SECTOR = 1 << (7 - ESTIMATE_MASS_CODE)
Y_LAYERS = len(ESTIMATE_Y_SECTORS) * Y_BOXELS_PER_SECTOR
REPORTED_MASS_CODES = range(0, 4)

CHUNK = 4_000_000


def boxel_ly(mc: int) -> int:
    return 10 << mc


def boxels_across(mc: int) -> int:
    return int(np.ceil(EXTENT_LY / boxel_ly(mc)))


def decode(ids: np.ndarray, mc: int):
    """The global x and z boxel indexes, the y sector and boxel, and the sequence number of ids of mass code mc."""
    b = 7 - mc
    mask = (1 << b) - 1
    zb = (ids >> 3) & mask
    zs = (ids >> (3 + b)) & 127
    yb = (ids >> (10 + b)) & mask
    ys = (ids >> (10 + 2 * b)) & 63
    xb = (ids >> (16 + 2 * b)) & mask
    xs = (ids >> (16 + 3 * b)) & 127
    seq = ids >> (23 + 3 * b)
    return xs * (1 << b) + xb, zs * (1 << b) + zb, ys, yb, seq


class Counts:
    def __init__(self):
        n3 = boxels_across(ESTIMATE_MASS_CODE)
        self.highest = np.zeros((Y_LAYERS, n3, n3), dtype=np.uint32)
        self.reported = {mc: np.zeros((boxels_across(mc), boxels_across(mc)), dtype=np.uint32) for mc in REPORTED_MASS_CODES}
        self.rows = 0

    def add(self, ids: np.ndarray):
        self.rows += len(ids)
        mcs = ids & 7

        for mc in REPORTED_MASS_CODES:
            part = ids[mcs == mc]

            if part.size == 0:
                continue

            gx, gz, ys, yb, seq = decode(part, mc)
            n = boxels_across(mc)
            inside = (gx < n) & (gz < n)
            keys = gz[inside] * n + gx[inside]

            if keys.size:
                unique, counts = np.unique(keys, return_counts=True)
                flat = self.reported[mc].reshape(-1)
                flat[unique] += counts.astype(np.uint32)

            if mc == ESTIMATE_MASS_CODE:
                n3 = n
                layer_ok = inside & (ys >= ESTIMATE_Y_SECTORS.start) & (ys < ESTIMATE_Y_SECTORS.stop)
                layer = (ys[layer_ok] - ESTIMATE_Y_SECTORS.start) * Y_BOXELS_PER_SECTOR + yb[layer_ok]
                key = (layer * n3 + gz[layer_ok]) * n3 + gx[layer_ok]

                if key.size:
                    np.maximum.at(self.highest.reshape(-1), key, (seq[layer_ok] + 1).astype(np.uint32))

    def save(self, path: Path):
        arrays = {f"reported{mc}": grid for mc, grid in self.reported.items()}
        np.savez_compressed(path, highest=self.highest, rows=np.array(self.rows), **arrays)

    @classmethod
    def load(cls, path: Path):
        data = np.load(path)
        counts = cls()
        counts.highest = data["highest"]
        counts.reported = {mc: data[f"reported{mc}"] for mc in REPORTED_MASS_CODES}
        counts.rows = int(data["rows"])
        return counts


def read_ids(db: Path, limit: int | None):
    connection = sqlite3.connect(f"file:{db.as_posix()}?mode=ro", uri=True)
    cursor = connection.execute("select id64 from systems" + (f" limit {limit}" if limit else ""))

    while True:
        rows = cursor.fetchmany(CHUNK)

        if not rows:
            break

        yield np.fromiter(itertools.chain.from_iterable(rows), dtype=np.int64, count=len(rows))

    connection.close()


def dump_date(db: Path) -> str:
    connection = sqlite3.connect(f"file:{db.as_posix()}?mode=ro", uri=True)
    row = connection.execute("select value from meta where key = 'completeAsOf'").fetchone()
    connection.close()

    if row is None:
        raise SystemExit("the mirror has no completeAsOf row")

    return row[0][:10]


def region_mask() -> np.ndarray:
    """True for each cell of the region grid that is in a region."""
    mask = np.zeros((CELLS, CELLS), dtype=bool)

    for line in REGIONS.read_text(encoding="utf-8-sig").splitlines():
        if not line.startswith("M\t"):
            continue

        cells = line.split("\t")
        pz = int(cells[1])
        x = 0

        for run in cells[2].split(","):
            span, region = run.split(":")
            span = int(span)

            if int(region) != 0:
                mask[pz, x:min(x + span, CELLS)] = True

            x += span

    return mask


def share_matrix(mc: int) -> np.ndarray:
    """Rows are boxels along one axis, columns are cells; each entry is the part of the boxel inside the cell."""
    s = boxel_ly(mc)
    n = boxels_across(mc)
    weights = np.zeros((n, CELLS), dtype=np.float32)

    for g in range(n):
        lo, hi = g * s, (g + 1) * s

        for j in range(int(lo // CELL_LY), min(CELLS, int(hi // CELL_LY) + 1)):
            overlap = min(hi, (j + 1) * CELL_LY) - max(lo, j * CELL_LY)

            if overlap > 0:
                weights[g, j] = overlap / s

    return weights


def share(grid: np.ndarray, mc: int) -> np.ndarray:
    """The boxel grid (z by x) shared among the cells it overlaps, by area."""
    weights = share_matrix(mc)
    across = grid.astype(np.float32) @ weights
    return (weights.T @ across).astype(np.float64)


def levels(values: np.ndarray, zero: np.ndarray) -> np.ndarray:
    others = values[~zero]
    low = others.min()
    high = np.percentile(others, PERCENTILE)
    t = (np.log(np.maximum(values, low)) - np.log(low)) / (np.log(high) - np.log(low))
    out = 1 + np.clip(np.floor(t * LEVELS), 0, LEVELS - 1)
    out[zero] = 0
    return out.astype(np.uint8)


def write(path: Path, date: str, grid: np.ndarray):
    height, width = grid.shape
    path.write_bytes(date.encode("ascii") + struct.pack("<HH", width, height) + zlib.compress(grid.tobytes(), 9))


def level_at(grid: np.ndarray, x: float, z: float) -> int:
    px = int((x + 49985) * SCALE / GRIDS_PER_LY)
    pz = int((z + 24105) * SCALE / GRIDS_PER_LY)
    return int(grid[pz, px])


def build(counts: Counts, date: str):
    inside = region_mask()

    centres = (np.arange(CELLS) + 0.5) * CELL_LY
    column = np.minimum((centres // boxel_ly(ESTIMATE_MASS_CODE)).astype(int), boxels_across(ESTIMATE_MASS_CODE) - 1)

    column_sum = counts.highest.sum(axis=0, dtype=np.float64)
    estimated = share(column_sum, ESTIMATE_MASS_CODE)
    no_estimate = column_sum[np.ix_(column, column)] == 0
    estimated_levels = levels(estimated, ~inside | no_estimate)

    reported = sum(share(counts.reported[mc], mc) for mc in REPORTED_MASS_CODES)
    reported_levels = levels(reported, ~inside | (reported < MIN_REPORTED))

    write(ESTIMATED, date, estimated_levels)
    write(REPORTED, date, reported_levels)

    places = {
        "Sagittarius A*": (25.21875, 25899.96875),
        "Colonia": (-9530.5, 19808.125),
        "Sol": (0.0, 0.0),
        "Beagle Point": (-1111.5625, 65269.75),
    }

    for name, (x, z) in places.items():
        print(f"{name}: estimated {level_at(estimated_levels, x, z)}, reported {level_at(reported_levels, x, z)}")

    print(f"estimated: {ESTIMATED.stat().st_size} bytes; reported: {REPORTED.stat().st_size} bytes")


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--db", type=Path, default=MIRROR)
    parser.add_argument("--counts", type=Path)
    parser.add_argument("--from-counts", type=Path)
    parser.add_argument("--limit", type=int)
    args = parser.parse_args()

    date = dump_date(args.db)

    if args.from_counts:
        counts = Counts.load(args.from_counts)
    else:
        counts = Counts()
        started = time.time()

        for ids in read_ids(args.db, args.limit):
            counts.add(ids)
            print(f"\r{counts.rows:,} ids, {time.time() - started:.0f} s", end="", file=sys.stderr, flush=True)

        print(file=sys.stderr)

        if args.counts:
            counts.save(args.counts)

    build(counts, date)


if __name__ == "__main__":
    main()
