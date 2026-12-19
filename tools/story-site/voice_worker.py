"""Makes voice samples from a description. `studio.py` starts it under book-nar's Python, which has the model's packages.

A sample that exists is not made again, so a run that a guarded program stopped carries on. It prints one of book-nar's
JSON lines, `"candidate"`, for each sample made. Exit codes: 0 done, 1 failed, 3 a guarded program is running.
"""

import argparse
import io
import json
import os
import sys

import nar
import voices

LANGUAGE = "English"
GUARDED = 3


def parser():
    p = argparse.ArgumentParser(prog="voice_worker")
    p.add_argument("--home", required=True, help="the speaker's folder")
    p.add_argument("--description", required=True)
    p.add_argument("--text", required=True, help="the line to read")
    p.add_argument("--seeds", required=True, type=json.loads, help="a JSON list, one sample for each")
    p.add_argument("--model", required=True, help="the VoiceDesign model's folder")
    p.add_argument("--guarded", required=True, type=json.loads, help="a JSON list of the programs to wait for")
    p.add_argument("--pause-file", help="given by book-nar's Process and not read; a canceled run is stopped instead")
    return p


def model_name(path):
    """`X` for a Hugging Face snapshot in `models--Qwen--X`, else the folder's own name."""
    parts = os.path.normpath(path).split(os.sep)
    return next((part.split("--")[-1] for part in reversed(parts) if part.startswith("models--")), parts[-1])


def load_designer(booknar, model):
    """Loads the model on the GPU with PyTorch capped at the memory free now, so a model that does not fit fails instead of
    using the PC's own memory."""
    import torch
    free, total = (round(size / (1 << 20)) for size in torch.cuda.mem_get_info(0))
    _, fraction = booknar.gpu.memory_cap(free, total)
    torch.cuda.set_per_process_memory_fraction(fraction, 0)
    return booknar.engine.QwenDesigner.load(model)


def make(booknar, args, load=load_designer):
    """Makes each sample that does not exist and returns the exit code."""
    wanted = [seed for seed in args.seeds if voices.sample(args.home, seed) is None]
    designer = None
    for seed in wanted:
        if booknar.guard.running(args.guarded):
            return GUARDED
        if designer is None:
            designer = load(booknar, args.model)
            if booknar.guard.running(args.guarded):
                return GUARDED
        clip, sample_rate = designer.design(args.text, args.description, LANGUAGE, seed)
        wav = io.BytesIO()
        booknar.clips.WavWriter().write(wav, clip, sample_rate)
        record = voices.add(booknar.atomic, args.home, seed, wav.getvalue(), description=args.description,
                            ref_text=args.text, model=model_name(args.model), language=LANGUAGE)
        booknar.worker.emit("candidate", text=f"sample {seed}: {record['seconds']} s", record=record)
    return 0


def main():
    args = parser().parse_args()
    try:
        return make(nar.load(os.environ), args)
    except (nar.Missing, OSError, RuntimeError, ValueError) as e:  # PyTorch's out-of-memory error is a RuntimeError
        print(e, file=sys.stderr, flush=True)
        return 1


if __name__ == "__main__":
    sys.exit(main())
