"""The EDDiscovery/EliteDangerousCore files kept in `tools/sources/EliteDangerousCore/`.

Shared by `gen-engineers.py`, `gen-materials.py` and `gen-onfoot.py`, which parse the C# as text.
"""

from pathlib import Path

# The commit the files were copied from. Replace the files and this together, and check what the
# generators' regexes read: a restructure changes what they match rather than stopping the run.
COMMIT = "459d01dc2bccf688019c2f8e45c3909277a4e316"

FOLDER = Path(__file__).resolve().parent / "sources" / "EliteDangerousCore"


def read(file: str) -> str:
    """One of the copied files, by name, as text."""
    return (FOLDER / file).read_text(encoding="utf-8-sig")
