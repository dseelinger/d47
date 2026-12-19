"""Makes voice samples with book-nar: from a description, a sound file or a recording of what Windows plays.

A speaker is named by its home folder, so a shared voice has one state whichever story's page asks. Samples from a
description are made by `voice_worker.py`, for one speaker at a time, through `booknar.supervisor`, which waits while
Elite Dangerous is running and refuses when the GPU has too little free memory.
"""

import io
import json
import os
import threading
import time
import uuid

import voices

SAMPLES = 3
MOST_TEXT = 2000
POLL = 5

WORKER = os.path.join(os.path.dirname(os.path.abspath(__file__)), "voice_worker.py")
ELITE = "Elite Dangerous"


class Busy(voices.Refused):
    """Something already running has to end first."""


class _Job:
    """Samples asked for and not all made."""

    def __init__(self, home, description, text, seeds):
        self.home, self.description, self.text, self.seeds = home, description, text, seeds
        self.guarded = []
        self.made = 0
        self.process = None
        self.canceled = threading.Event()


class Studio:
    """`booknar` is what `nar.load` returned, or None with `problem` saying why there is none. `work` is the site's own
    folder for uploads and for the caches of the model's packages."""

    def __init__(self, booknar, work, problem=None):
        self.nar = booknar
        self.problem = problem
        self.work = work
        self._changed = threading.Condition()
        self._jobs = []
        self._failed = {}  # home to why its last samples were not made
        self._closing = False
        self._thread = None
        self._recorder = booknar and booknar.record.Recorder(booknar.loopback.open_default, self._convert, self._keep)

    def extensions(self):
        return list(self.nar.recording.EXTENSIONS) if self.nar else []

    def most_bytes(self):
        """The longest sound file taken, in bytes."""
        return self.nar.recording.MAX_BYTES if self.nar else 0

    def state(self, home):
        """What is being made for the speaker, for the page."""
        # Asked for outside the lock: the recorder holds its own lock while it calls `_keep`.
        heard = self._recorder.status() if self.nar else {}
        mine = heard.get("book") == home
        running = self.nar is not None and heard["state"] == self.nar.record.RECORDING
        with self._changed:
            return {
                "making": self._making(home),
                "failed": self._failed.get(home),
                "recording": running and mine,
                "recordingElsewhere": running and not mine,
                "recorded": self._recorded(heard) if mine else None,
            }

    def _making(self, home):
        """What the speaker's samples wait for or how many are made, or None when none are asked for."""
        job = next((job for job in self._jobs if job.home == home), None)
        if job is None:
            return None
        if job.canceled.is_set():
            return "Stopping."
        if job is not self._jobs[0]:
            return "Waiting for another speaker's samples."
        if job.guarded:
            elite = self.nar.guard.ELITE.casefold()
            names = [ELITE if name.casefold() == elite else name for name in job.guarded]
            return f"{' and '.join(names)} {'is' if len(names) == 1 else 'are'} running. The samples wait until it closes."
        if job.made == 0:
            return "Making the first sample. Loading the model takes a while."
        return f"{job.made} of {len(job.seeds)} samples made."

    def _recorded(self, heard):
        """How the recording is going or how it ended."""
        record = self.nar.record
        if heard["state"] == record.RECORDING:
            return f"Recording {heard['device'] or 'the output device'}: {heard['speech_s']:.1f} s of speech heard."
        if heard["state"] == record.FAILED:
            return f"The recording made no sample: {heard['message']}."
        if heard["state"] == record.CANCELLED:
            return "Recording canceled. No sample was made."
        return "The recording made a sample."

    def make(self, home, description, text):
        """Asks for `SAMPLES` samples of the described voice reading `text`."""
        self._need_booknar()
        for value, what in ((description, "a description of the voice"), (text, "a line for the voice to read")):
            if not isinstance(value, str) or not value.strip():
                raise voices.Refused(f"Give {what}.")
            if len(value) > MOST_TEXT:
                raise voices.Refused(f"The description and the line are at most {MOST_TEXT:,} characters each.")
        with self._changed:
            if any(job.home == home for job in self._jobs):
                raise Busy("Samples for this speaker are already being made.")
            first = self._free_seed(home)
            self._failed.pop(home, None)
            self._jobs.append(_Job(home, description.strip(), " ".join(text.split()), list(range(first, first + SAMPLES))))
            if self._thread is None:
                self._thread = threading.Thread(target=self._loop, name="samples", daemon=True)
                self._thread.start()
            self._changed.notify_all()

    def cancel(self, home):
        """Stops making the speaker's samples. Those already made stay."""
        with self._changed:
            for job in [job for job in self._jobs if job.home == home]:
                self._cancel(job)

    def _cancel(self, job):
        job.canceled.set()
        if job is not self._jobs[0]:
            self._jobs.remove(job)
        elif job.process is not None:
            job.process.stop()

    def add_sound(self, home, name, start, data):
        """Makes a sample from the speech in the sound file `name`, whose bytes are `data`, from `start` seconds."""
        self._need_booknar()
        recording = self.nar.recording
        name = os.path.basename(name.replace("\\", "/"))
        extension = os.path.splitext(name)[1].lower()
        if extension not in recording.EXTENSIONS:
            raise voices.Refused(f"A sound file is one of {', '.join(recording.EXTENSIONS)}.")
        folder = os.path.join(self.work, "uploads")
        path = os.path.join(folder, uuid.uuid4().hex + extension)
        try:
            start = recording.check_start(start)
            os.makedirs(folder, exist_ok=True)
            with open(path, "wb") as f:
                f.write(data)
            pcm = recording.sample(recording.decode(path, start, name=name, ffmpeg=self._settings().ffmpeg), start)
        except recording.RecordingError as e:
            raise voices.Refused(str(e)) from None
        finally:
            if os.path.exists(path):
                os.remove(path)
        self._add_wordless(home, pcm, f"{name} at {recording.clock(start)}", file=name, start_s=start)

    def record(self, home):
        """Starts recording what Windows plays. It ends by itself once it has heard enough speech."""
        self._need_booknar()
        try:
            self._recorder.start(home, None)
        except self.nar.record.Busy:
            raise Busy("A recording is already running.") from None

    def cancel_recording(self, home):
        self._need_booknar()
        status = self._recorder.status()
        if status["state"] == self.nar.record.RECORDING and status["book"] == home:
            self._recorder.cancel()

    def use(self, home, seed):
        self._need_booknar()
        voices.use(self.nar.atomic, self.nar.narrator, home, seed)

    def close(self):
        """Ends the recording and the worker."""
        with self._changed:
            self._closing = True
            for job in self._jobs[::-1]:
                self._cancel(job)
            self._changed.notify_all()
        if self._thread is not None:
            self._thread.join()
        if self._recorder is not None:
            self._recorder.stop()

    def _need_booknar(self):
        if self.nar is None:
            raise voices.Refused(self.problem)

    def _settings(self):
        return self.nar.settings.Settings()

    def _convert(self, heard, rate):
        return self.nar.recording.resample(heard, rate, ffmpeg=self._settings().ffmpeg)

    def _keep(self, home, _, pcm):
        """Makes the sample of a recording."""
        now = time.localtime()
        day = f"{time.strftime('%B', now)} {now.tm_mday}, {now.tm_year}"
        return self._add_wordless(home, pcm, f"Recorded from Windows, {day}, {time.strftime('%I:%M %p', now).lstrip('0')}")

    def _add_wordless(self, home, pcm, description, **more):
        wav = voices.wav_bytes(pcm, self.nar.recording.SAMPLE_RATE)
        with self._changed:
            return voices.add(self.nar.atomic, home, self._free_seed(home), wav, description=description, **more)

    def _free_seed(self, home):
        """The seed after every one the speaker's samples have or are being made with."""
        asked = [seed for job in self._jobs if job.home == home for seed in job.seeds]
        return max([0, *voices.used_seeds(home), *asked]) + 1

    def _loop(self):
        while True:
            with self._changed:
                while not self._jobs and not self._closing:
                    self._changed.wait()
                if not self._jobs:
                    return
                job = self._jobs[0]
            try:
                failed = None if job.canceled.is_set() else self._run(job)
            except Exception as e:
                failed = str(e) or type(e).__name__
            with self._changed:
                self._jobs.remove(job)
                if failed and not job.canceled.is_set():
                    self._failed[job.home] = failed

    def _run(self, job):
        """Makes the job's samples. Returns why they were not all made, or None."""
        nar, config = self.nar, self._settings()
        programs = config.guarded_programs
        if nar.guard.ELITE.casefold() not in [program.casefold() for program in programs]:
            programs = [nar.guard.ELITE, *programs]
        command = [config.python, "-B", WORKER, "--home", job.home, f"--description={job.description}", f"--text={job.text}",
                   "--seeds", json.dumps(job.seeds), "--model", config.design_model, "--guarded", json.dumps(programs)]
        environment = nar.supervisor.worker_env(hf_home=os.path.join(self.work, "hf-home"))
        environment["NUMBA_CACHE_DIR"] = os.path.join(self.work, "numba")

        def guarded():
            job.guarded = nar.guard.running(programs)
            return job.guarded

        def start(worker):
            with self._changed:
                job.process = nar.supervisor.Process(worker, environment)
                if job.canceled.is_set():
                    job.process.stop()
                return job.process

        def message(said):
            if said[nar.worker.MARK] == "candidate":
                job.made += 1

        errors = io.StringIO()
        code = nar.supervisor.supervise(
            command, batch=1, min_free_mb=nar.gpu.DESIGN_FREE_MB, need_for="making samples", elite_running=guarded,
            gpu_memory=nar.gpu.memory, start=start, sleep=job.canceled.wait, poll_s=POLL, out=io.StringIO(), err=errors,
            halt=job.canceled.is_set, on_message=message, unit="samples", verb="made")
        if code == 0:
            return None
        return errors.getvalue().replace("booknar: ", "").strip() or f"The samples were not made (code {code})."
