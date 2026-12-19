"""book-nar, a separate checkout that this site imports its speech engine from and writes nothing in.

The folder is `D47_BOOKNAR`, else `C:\\dev\\book-nar`. `load` imports the modules of `NAMES`, none of which needs a
third-party package or a `book.json`, and refuses when one of the names is not there.
"""

import importlib
import os
import sys
import types

DEFAULT = r"C:\dev\book-nar"
FOLDER = "D47_BOOKNAR"

# Every name the site uses, by module.
NAMES = {
    "atomic": ("write_bytes", "write_json"),
    "clips": ("FlacWriter.write", "WavWriter.write"),
    "engine": ("QwenDesigner.design", "QwenDesigner.load", "QwenEngine.generate", "QwenEngine.load", "Voice", "at_limit"),
    "gpu": ("DESIGN_FREE_MB", "memory", "memory_cap"),
    "guard": ("ELITE", "running"),
    "loopback": ("open_default",),
    "narrator": ("record",),
    "record": ("Busy", "CANCELLED", "FAILED", "RECORDING", "Recorder.cancel", "Recorder.start", "Recorder.status",
               "Recorder.stop"),
    "recording": ("EXTENSIONS", "MAX_BYTES", "RecordingError", "SAMPLE_RATE", "check_start", "clock", "decode", "resample",
                  "sample"),
    "sentences": ("split",),
    "settings": ("Settings.base_model", "Settings.design_model", "Settings.ffmpeg", "Settings.guarded_programs",
                 "Settings.python"),
    "supervisor": ("Process.pause", "Process.stop", "supervise", "worker_env"),
    "worker": ("MARK", "PAUSED", "emit"),
}


class Missing(Exception):
    """book-nar cannot be used. The message is for the author."""


def load(environment):
    """The modules of `NAMES` as attributes of one object. Raises `Missing`."""
    where = os.path.abspath(environment.get(FOLDER) or DEFAULT)
    if not os.path.isdir(os.path.join(where, "booknar")):
        raise Missing(f"book-nar is not at {where}. Put it there, or set {FOLDER} to its folder, and start the site again.")
    sys.dont_write_bytecode = True
    if where not in sys.path:
        sys.path.append(where)
    return collect(where, lambda module: importlib.import_module("booknar." + module))


def collect(where, find):
    """`load` with `find(module name)` giving each module."""
    found, missing = types.SimpleNamespace(), []
    for module, names in NAMES.items():
        try:
            loaded = find(module)
        except Exception as e:
            missing.append(f"booknar.{module} ({type(e).__name__}: {e})")
            continue
        missing += [f"booknar.{module}.{name}" for name in names if not _has(loaded, name)]
        setattr(found, module, loaded)
    if missing:
        raise Missing(f"The book-nar at {where} lacks names this site uses: {', '.join(missing)}.")
    return found


def _has(thing, name):
    for part in name.split("."):
        if not hasattr(thing, part):
            return False
        thing = getattr(thing, part)
    return True
