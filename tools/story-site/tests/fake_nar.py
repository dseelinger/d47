"""A stand-in for what `nar.load` returns. It runs no program, loads no model and records nothing."""

import array
import hashlib
import json
import os
import threading
from types import SimpleNamespace

ELITE = "EliteDangerous64.exe"
RATE = 24000


class RecordingError(ValueError):
    pass


class RecorderBusy(RuntimeError):
    pass


class Recorder:
    """Records until the test calls `hear`, which makes the sample."""

    def __init__(self, open_source, convert, make):
        self.convert, self.make = convert, make
        self.said = {"state": "idle"}

    def status(self):
        return dict(self.said)

    def start(self, book, character):
        if self.said["state"] == "recording":
            raise RecorderBusy("a recording is already running")
        self.said = {"state": "recording", "book": book, "character": character, "device": "Sample Speakers", "speech_s": 0.0}

    def cancel(self):
        self.said["state"] = "cancelled"

    def stop(self):
        if self.said["state"] == "recording":
            self.cancel()

    def hear(self):
        record = self.make(self.said["book"], self.said["character"], self.convert(array.array("f", [0.5] * 48), 48000))
        self.said.update(state="done", seed=record["seed"])


class Designer:
    """A clip that differs by seed."""

    def __init__(self):
        self.calls = []

    def design(self, line, description, language, seed):
        self.calls.append((line, description, language, seed))
        return array.array("h", [seed] * RATE), RATE


class WavWriter:
    def write(self, f, clip, sample_rate):
        import voices
        f.write(voices.wav_bytes(clip, sample_rate))


class Nar:
    """`running` is the guarded programs running now, and `free` the GPU's free memory in MB. The worker made by `Process`
    runs `voice_worker.make` on the calling thread, one step at a time when the test sets `step` to a semaphore."""

    def __init__(self):
        self.running = []
        self.free = 12000
        self.designer = Designer()
        self.loads = 0
        self.commands = []
        self.environments = []
        self.emitted = []
        self.looked = threading.Event()
        self.fail = None
        self.step = None
        self.decoded = []

        self.atomic = SimpleNamespace(write_bytes=self.write_bytes, write_json=self.write_json)
        self.clips = SimpleNamespace(WavWriter=WavWriter)
        self.engine = SimpleNamespace(QwenDesigner=SimpleNamespace(load=None, design=None))
        self.gpu = SimpleNamespace(DESIGN_FREE_MB=6500, memory=lambda: (16000, 16000 - self.free), memory_cap=None)
        self.guard = SimpleNamespace(ELITE=ELITE, running=self.guarded)
        self.loopback = SimpleNamespace(open_default=None)
        self.narrator = SimpleNamespace(record=self.voice_record)
        self.record = SimpleNamespace(Busy=RecorderBusy, CANCELLED="cancelled", FAILED="failed", RECORDING="recording",
                                      Recorder=Recorder)
        self.recording = SimpleNamespace(
            EXTENSIONS=(".wav", ".mp3"), MAX_BYTES=40 * 1024 * 1024, RecordingError=RecordingError, SAMPLE_RATE=RATE,
            check_start=self.check_start, clock=lambda s: f"0:{int(s):02d}", decode=self.decode,
            resample=lambda heard, rate, ffmpeg: array.array("h", [5] * RATE), sample=lambda pcm, start: pcm)
        self.settings = SimpleNamespace(Settings=lambda: SimpleNamespace(
            python="python", design_model=r"X:\models--Qwen--Design\snapshots\1", ffmpeg="ffmpeg", guarded_programs=["Other.exe"]))
        self.supervisor = SimpleNamespace(Process=self.process, supervise=self.supervise,
                                          worker_env=lambda hf_home: {"HF_HOME": hf_home})
        self.worker = SimpleNamespace(MARK="booknar", emit=lambda kind, **more: self.emitted.append((kind, more)))

    @staticmethod
    def write_bytes(path, data):
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, "wb") as f:
            f.write(data)

    def write_json(self, path, obj):
        self.write_bytes(path, json.dumps(obj).encode("utf-8"))

    @staticmethod
    def voice_record(wav, wav_sha256, *, ref_text, description, seed, model):
        return {"wav": wav, "wav_sha256": wav_sha256, "ref_text": ref_text, "description": description, "seed": seed,
                "model": model, "narrator_hash": hashlib.sha256(f"{wav_sha256}\n{ref_text}".encode()).hexdigest()}

    @staticmethod
    def check_start(start):
        if not isinstance(start, float) or not 0 <= start <= 360000:
            raise RecordingError("the start time must be from 0:00 to 100 hours")
        return start

    def decode(self, path, start, *, name, ffmpeg):
        with open(path, "rb") as f:
            data = f.read()
        self.decoded.append((path, data, start))
        if data == b"bad":
            raise RecordingError(f"{name}: ffmpeg could not read the file")
        return array.array("h", [data[0]] * RATE)

    def guarded(self, programs):
        return [name for name in programs if name in self.running]

    def process(self, command, environment):
        self.commands.append(command)
        self.environments.append(environment)
        return SimpleNamespace(stopped=threading.Event(), stop=lambda: self.step and self.step.release())

    def load(self, booknar, model):
        self.loads += 1
        return self.designer

    def supervise(self, command, *, batch, min_free_mb, need_for, elite_running, gpu_memory, start, sleep, poll_s, out, err,
                  halt, on_message, unit, verb):
        import voice_worker
        while True:
            while elite_running():
                self.looked.set()
                if halt():
                    return 4
                sleep(0.005)
            total, used = gpu_memory()
            if total - used < min_free_mb:
                print(f"booknar: {total - used:,} MB free on the GPU; {need_for} needs {min_free_mb:,} MB", file=err)
                return 1
            start(command)
            if self.fail:
                print(f"booknar: {self.fail}", file=err)
                return 1
            args = voice_worker.parser().parse_args(command[3:])
            code = 0
            for seed in args.seeds:
                if self.step:
                    self.step.acquire()
                if halt():
                    return 4
                made = len(self.emitted)
                args.seeds = [seed]
                code = voice_worker.make(self, args, self.load)
                for kind, more in self.emitted[made:]:
                    on_message({"booknar": kind, **more})
                if code:
                    break
            if code == 0:
                return 0
