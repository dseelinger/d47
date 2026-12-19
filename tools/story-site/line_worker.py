"""Records a story's lines in their speakers' voices. `studio.py` starts it under book-nar's Python, which has the model's
packages.

The plan is a JSON file, `{"lines": [{"folder", "home", "voice", "words", "again", "after"}]}`: a line's folder under `takes/`,
its speaker's home, the hash of the voice to use, the words to say, and what `takes.wanted` takes. Each sentence is kept as
soon as it is made, so a run that was stopped carries on where it was.

It prints book-nar's JSON lines: `"lines"` with the folders of the lines that a batch has sentences of, and `"take"` for each
take made. Exit codes: 0 done, 1 failed, 3 a guarded program is running, 4 paused.
"""

import argparse
import json
import os
import sys

import nar
import takes
import voices
from voice_worker import GUARDED, model_name


def parser():
    p = argparse.ArgumentParser(prog="line_worker")
    p.add_argument("--plan", required=True)
    p.add_argument("--model", required=True, help="the Base model's folder")
    p.add_argument("--batch", required=True, type=int, help="the most sentences to make at once")
    p.add_argument("--guarded", required=True, type=json.loads, help="a JSON list of the programs to wait for")
    p.add_argument("--pause-file", required=True, help="the run ends before its next batch once this file exists")
    return p


def make(booknar, args, load=None):
    """Records each line of the plan that is still wanted and returns the exit code."""
    with open(args.plan, encoding="utf-8") as f:
        plan = json.load(f)["lines"]
    lines = [line for line in plan if takes.wanted(line["folder"], line["voice"], line["again"], line["after"])]
    homes = {line["voice"]: line["home"] for line in lines}
    spoken = {wanted: _voice(booknar, home, wanted) for wanted, home in homes.items()}
    unfinished = []
    for line in lines:
        parts = takes.Parts(line["folder"], line["voice"], booknar.sentences.split(line["words"]))
        unfinished.append((parts, parts.missing()))

    def finish():
        for item in [item for item in unfinished if not item[1]]:
            limit = item[0].finish(booknar, silent_rate=booknar.recording.SAMPLE_RATE, model=model_name(args.model))
            unfinished.remove(item)
            booknar.worker.emit("take", folder=item[0].folder, limit=limit)

    engine = None
    finish()
    while unfinished:
        if booknar.guard.running(args.guarded):
            return GUARDED
        if os.path.exists(args.pause_file):
            return booknar.worker.PAUSED
        if engine is None:
            engine = (load or booknar.engine.QwenEngine.load)(args.model)
            continue
        batch = [(parts, left, i) for parts, left in unfinished for i in left][:args.batch]
        booknar.worker.emit("lines", folders=list(dict.fromkeys(parts.folder for parts, _, _ in batch)))
        seed = max(takes.next_seed(parts.folder) for parts, _, _ in batch)
        made = engine.generate([parts.texts[i] for parts, _, i in batch], seed, [spoken[parts.voice] for parts, _, _ in batch])
        for (parts, left, i), clip, frames in zip(batch, made.clips, made.frames, strict=True):
            parts.add(booknar, i, clip, made.sample_rate, seed, booknar.engine.at_limit(len(clip), frames, made.sample_rate))
            left.remove(i)
        finish()
    return 0


def _voice(booknar, home, wanted):
    record = voices.voice(home)
    if record is None or record["narrator_hash"] != wanted:
        raise RuntimeError(f"The voice in {home} changed while its lines waited to be recorded.")
    return booknar.engine.Voice(wanted, os.path.join(home, voices.WAV), record["ref_text"])


def main():
    args = parser().parse_args()
    try:
        return make(nar.load(os.environ), args)
    except (nar.Missing, OSError, RuntimeError, ValueError) as e:  # PyTorch's out-of-memory error is a RuntimeError
        print(e, file=sys.stderr, flush=True)
        return 1


if __name__ == "__main__":
    sys.exit(main())
