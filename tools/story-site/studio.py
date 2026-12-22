"""Makes voice samples and records lines with book-nar, and makes pictures with FLUX 3 klein. A sample comes from a
description, a sound file or a recording of what Windows plays. Any sample can be heard reading a line before it is made the
voice.

A speaker is named by its home folder, so a shared voice has one state whichever story's page asks. A story is named by its
folder, and a picture by the folder of its candidates (see `candidates.py`). Samples from a description are made by
`voice_worker.py`, lines are recorded by `line_worker.py` and pictures are made by `picture_worker.py`, one worker at a time,
through `booknar.supervisor`, which waits while Elite Dangerous is running and refuses when the GPU has too little free memory.
"""

import hashlib
import io
import json
import os
import shutil
import threading
import time
import uuid

import candidates
import flux
import picture_worker
import takes
import voices

SAMPLES = 3
PICTURES = 3
MOST_PORTRAITS = 2
MOST_REFERENCES = 3  # Portraits and base images together. `flux.FREE_MB` is measured with this many.
MOST_TEXT = 2000
POLL = 5

HERE = os.path.dirname(os.path.abspath(__file__))
WORKER = os.path.join(HERE, "voice_worker.py")
LINE_WORKER = os.path.join(HERE, "line_worker.py")
PICTURE_WORKER = os.path.join(HERE, "picture_worker.py")
ELITE = "Elite Dangerous"


class Busy(voices.Refused):
    """Something already running has to end first."""


class _Job:
    """Work for the GPU that is not finished. `home` is the folder it is for."""

    def __init__(self, home):
        self.home = home
        self.guarded = []
        self.process = None
        self.canceled = threading.Event()


class _Samples(_Job):
    def __init__(self, home, description, text, seeds):
        super().__init__(home)
        self.description, self.text, self.seeds = description, text, seeds
        self.made = 0

    def end(self):
        self.process.stop()


class _Reading(_Job):
    """Lines read in cloned voices. `lines` is the plan `line_worker.py` takes, by each line's folder."""

    def __init__(self, home):
        super().__init__(home)
        self.lines = {}
        self.started = False
        self.working = []
        self.made = set()


class _Lines(_Reading):
    """A story's lines. `whole` is whether the whole story was asked for."""

    def __init__(self, home, title):
        super().__init__(home)
        self.title = title
        self.whole = False

    def end(self):
        self.process.pause()


class _Heard(_Reading):
    """One line read in the voice of a speaker's sample, for the author to hear."""

    def end(self):
        self.process.stop()


class _Pictures(_Job):
    """Pictures for one place in the story `title`. `portraits` and `bases` are what `make_pictures` takes."""

    def __init__(self, home, title, prompt, size, portraits, bases, seeds):
        super().__init__(home)
        self.title, self.prompt, self.size, self.seeds = title, prompt, size, seeds
        self.portraits, self.bases = portraits, bases
        self.encoded = False
        self.made = 0

    def end(self):
        self.process.stop()


OF_A_SPEAKER = (_Samples, _Heard)


class Studio:
    """`booknar` is what `nar.load` returned, or None with `problem` saying why there is none. `work` is the site's own
    folder for uploads, plans, lines read to hear a sample and the caches of the model's packages. `flux_folder` is where FLUX 3
    klein is installed. `took(story folder)` is called after each take of a story's line."""

    def __init__(self, booknar, work, problem=None, flux_folder=flux.DEFAULT):
        self.nar = booknar
        self.problem = problem
        self.flux = flux_folder
        self.work = work
        self.took = lambda story: None
        self._changed = threading.Condition()
        self._jobs = []
        self._failed = {}  # home to why its last job was not finished
        self._closing = False
        self._thread = None
        self._recorder = booknar and booknar.record.Recorder(booknar.loopback.open_default, self._convert, self._keep)

    def extensions(self):
        return list(self.nar.recording.EXTENSIONS) if self.nar else []

    def most_bytes(self):
        """The longest sound file taken, in bytes."""
        return self.nar.recording.MAX_BYTES if self.nar else 0

    def ffmpeg(self):
        return self._settings().ffmpeg if self.nar else "ffmpeg"

    def state(self, home):
        """What is being made for the speaker, for the page."""
        # Asked for outside the lock: the recorder holds its own lock while it calls `_keep`.
        heard = self._recorder.status() if self.nar else {}
        mine = heard.get("book") == home
        running = self.nar is not None and heard["state"] == self.nar.record.RECORDING
        with self._changed:
            job = next((job for job in self._jobs if job.home == home and isinstance(job, OF_A_SPEAKER)), None)
            samples = job if isinstance(job, _Samples) else None
            return {
                "making": job and self._making(job),
                "made": samples.made if samples else None,
                "asked": len(samples.seeds) if samples else None,
                "counting": samples is not None and self._counting(samples),
                "failed": self._failed.get(home),
                "recording": running and mine,
                "recordingElsewhere": running and not mine,
                "recorded": self._recorded(heard) if mine else None,
                "recordingFailed": self.nar is not None and mine and heard["state"] == self.nar.record.FAILED,
            }

    def _making(self, job):
        """How a speaker's samples or the line read in one of them are going."""
        if job.canceled.is_set():
            return "Stopping."
        if job is not self._jobs[0]:
            return self._ahead("Waiting for another speaker's samples.")
        if job.guarded:
            return f"{self._guarded(job)} The {'line waits' if isinstance(job, _Heard) else 'samples wait'} until it closes."
        if isinstance(job, _Heard):
            return ("Reading the line in the cloned voice." if job.working
                    else "Getting ready to read the line. Loading the model takes a while.")
        if job.made == 0:
            return "Making the first sample. Loading the model takes a while."
        return f"{job.made} of {len(job.seeds)} samples made."

    def _ahead(self, samples):
        """What a job that is not first waits for. `samples` says it when that is a speaker's samples."""
        first = self._jobs[0]
        if isinstance(first, _Samples):
            return samples
        if isinstance(first, _Heard):
            return "Waiting for a line to be read in another voice."
        if isinstance(first, _Pictures):
            return f"Waiting for pictures of “{first.title}” to be made."
        return f"Waiting for the recording of “{first.title}” to finish or be paused."

    def _guarded(self, job):
        elite = self.nar.guard.ELITE.casefold()
        names = [ELITE if name.casefold() == elite else name for name in job.guarded]
        return f"{' and '.join(names)} {'is' if len(names) == 1 else 'are'} running."

    def picture_problem(self):
        """Why no picture can be made, for the author, or None."""
        return flux.problem(self.flux) if self.nar else self.problem

    def picture_state(self, home):
        """What is being made for the picture whose candidates are in `home`, for the page."""
        with self._changed:
            job = next((job for job in self._jobs if job.home == home), None)
            return {"making": job and self._drawing(job), "made": job.made if job else None,
                    "asked": len(job.seeds) if job else None, "counting": bool(job) and self._counting(job),
                    "failed": self._failed.get(home)}

    def _counting(self, job):
        """Whether `_drawing` or `_making` says how many of the job's pictures or samples are made."""
        return not (job.canceled.is_set() or job is not self._jobs[0] or job.guarded or job.made == 0)

    def _drawing(self, job):
        if job.canceled.is_set():
            return "Stopping."
        if job is not self._jobs[0]:
            return self._ahead("Waiting for a speaker's samples to be made.")
        if job.guarded:
            return f"{self._guarded(job)} The pictures wait until it closes."
        if not job.encoded:
            return "Reading the prompt. Loading the model takes a while."
        if job.made == 0:
            return "Making the first picture. Loading the model takes a while."
        return f"{job.made} of {len(job.seeds)} pictures made."

    def recording(self, story):
        """How the recording of the story's lines is going, for the page. `working` is the lines in progress, and `asked` those
        to be recorded again."""
        with self._changed:
            jobs = [job for job in self._jobs if job.home == story and isinstance(job, _Lines)]
            first = jobs[0] if jobs else None
            return {
                "running": any(job.whole for job in jobs),
                "status": self._status(first) if first else None,
                "pausing": first is not None and first.canceled.is_set(),
                "failed": self._failed.get(story),
                "working": [os.path.basename(line) for line in first.working] if first and not first.guarded else [],
                "asked": [os.path.basename(folder) for job in jobs for folder, line in job.lines.items()
                          if line["again"] and folder not in job.made],
            }

    def _status(self, job):
        if job.canceled.is_set():
            return "Pausing once the batch in progress is finished."
        if job is not self._jobs[0]:
            return self._ahead("Waiting for a speaker's samples to be made.")
        if job.guarded:
            return f"{self._guarded(job)} The recording waits until it closes."
        return "Recording." if job.working else "Getting ready to record. Loading the model takes a while."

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
            self._need_free(home)
            first = self._free_seed(home)
            self._failed.pop(home, None)
            self._add(_Samples(home, description.strip(), " ".join(text.split()), list(range(first, first + SAMPLES))))

    def make_pictures(self, home, title, prompt, size, portraits, bases):
        """Asks for `PICTURES` pictures of `size`, kept as candidates in `home`. `portraits` is the reference pictures in order,
        each a dict of its `cast` id, the `sha256` of its file and its `png`, and `bases` the base images shown after them, each
        a dict of its `id` and its `png`."""
        problem = self.picture_problem()
        if problem:
            raise voices.Refused(problem)
        if not isinstance(prompt, str) or not prompt.strip():
            raise voices.Refused("Write a prompt for the picture.")
        if len(prompt) > MOST_TEXT:
            raise voices.Refused(f"The prompt is at most {MOST_TEXT:,} characters.")
        with self._changed:
            if any(job.home == home for job in self._jobs):
                raise Busy("Pictures for this place are already being made.")
            first = candidates.next_number(home)
            self._failed.pop(home, None)
            self._add(_Pictures(home, title, prompt, size, portraits, bases, list(range(first, first + PICTURES))))

    def cancel_pictures(self, home):
        """Stops making the pictures kept in `home`. Those already made stay."""
        self._cancel_all(home, _Pictures)

    def add_words(self, home, seed, text):
        """Makes a sample of the sound in the sample `seed`, with `text` as the words spoken in it."""
        self._need_booknar()
        words = self._one_line(text, "Write down the words spoken in the sample.")
        with self._changed:
            old = voices.sample(home, seed)
            if old is None or not voices.copied(old):
                raise voices.Refused("Only a sample made from a sound file or a recording has words to write down.")
            if any((other["wav_sha256"], other["ref_text"]) == (old["wav_sha256"], words) for other in voices.samples(home)):
                raise voices.Refused("There is already a sample of this sound with these words.")
            with open(voices.wav_path(home, seed), "rb") as f:
                wav = f.read()
            more = {name: old[name] for name in ("file", "start_s") if name in old}
            voices.add(self.nar.atomic, home, self._free_seed(home), wav, description=old["description"], ref_text=words, **more)

    def hear(self, home, seed, text):
        """Asks for `text` to be read in the voice of the sample `seed`."""
        self._need_booknar()
        words = self._one_line(text, "Give a line for the voice to read.")
        with self._changed:
            self._need_free(home)
            folder = self.heard_folder(home, seed)
            voices.use(self.nar.atomic, self.nar.narrator, home, seed, into=folder)
            job = _Heard(home)
            job.lines[folder] = {"folder": folder, "home": folder, "voice": voices.voice(folder)["narrator_hash"],
                                 "words": words, "again": True, "after": takes.last_number(folder)}
            self._failed.pop(home, None)
            self._add(job)

    def heard_folder(self, home, seed):
        """Where the lines read in the voice of the sample `seed` are kept, as takes, beside a copy of that voice."""
        speaker = hashlib.sha256(os.path.normcase(home).encode("utf-8")).hexdigest()[:16]
        return os.path.join(self.work, "heard", speaker, str(seed))

    def heard(self, home, record):
        """The newest take read in the voice of the sample `record`, or None."""
        folder = self.heard_folder(home, record["seed"])
        voice = voices.voice(folder)
        if not voices.is_voice(record, voice):
            return None
        return next(reversed(takes.line(folder, voice["narrator_hash"]).takes), None)

    @staticmethod
    def _one_line(text, missing):
        if not isinstance(text, str) or not takes.speakable(text):
            raise voices.Refused(missing)
        if len(text) > MOST_TEXT:
            raise voices.Refused(f"The words are at most {MOST_TEXT:,} characters.")
        return " ".join(text.split())

    def _need_free(self, home):
        if any(job.home == home and isinstance(job, OF_A_SPEAKER) for job in self._jobs):
            raise Busy("Samples for this speaker are already being made or heard.")

    def _add(self, job):
        self._jobs.append(job)
        if self._thread is None:
            self._thread = threading.Thread(target=self._loop, name="gpu", daemon=True)
            self._thread.start()
        self._changed.notify_all()

    def cancel(self, home):
        """Stops making the speaker's samples, or reading a line in one. Samples already made stay."""
        self._cancel_all(home, OF_A_SPEAKER)

    def record_lines(self, story, title, lines, again=False):
        """Asks for the story's `lines` to be recorded, each a dict of its `folder`, `home`, `voice` and `words`. With
        `again`, also those that have a recording."""
        self._need_booknar()
        with self._changed:
            mine = [job for job in self._jobs if job.home == story and isinstance(job, _Lines)]
            if any(job.canceled.is_set() for job in mine):
                raise Busy("The recording is being paused. Try again in a moment.")
            if not again and any(job.whole for job in mine):
                raise Busy("The story is already being recorded.")
            job = next((job for job in mine if not job.started), None) or _Lines(story, title)
            for line in lines:
                if again or line["folder"] not in job.lines:
                    job.lines[line["folder"]] = dict(line, again=again, after=takes.last_number(line["folder"]))
            job.whole = job.whole or not again
            self._failed.pop(story, None)
            if job not in self._jobs:
                self._add(job)

    def pause(self, story):
        """Stops the recording of the story's lines once the batch in progress is finished."""
        self._cancel_all(story, _Lines)

    def is_recording_in(self, home):
        """Whether lines are being recorded in the voice kept in `home`, or wait to be."""
        with self._changed:
            return any(line["home"] == home for job in self._jobs if isinstance(job, _Lines) for line in job.lines.values())

    def _cancel_all(self, home, kind):
        with self._changed:
            for job in [job for job in self._jobs if job.home == home and isinstance(job, kind)][::-1]:
                self._cancel(job)

    def _cancel(self, job):
        job.canceled.set()
        if job is not self._jobs[0]:
            self._jobs.remove(job)
        elif job.process is not None:
            job.end()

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
            if self._jobs and self._jobs[0].process is not None:
                self._jobs[0].process.stop()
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
        asked = [seed for job in self._jobs if job.home == home and isinstance(job, _Samples) for seed in job.seeds]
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
                run = (self._make_samples if isinstance(job, _Samples) else self._make_pictures if isinstance(job, _Pictures)
                       else self._record_lines)
                failed = None if job.canceled.is_set() else run(job)
            except Exception as e:
                failed = str(e) or type(e).__name__
            with self._changed:
                self._jobs.remove(job)
                if failed and not job.canceled.is_set():
                    self._failed[job.home] = failed

    def _make_samples(self, job):
        """Makes the job's samples. Returns why they were not all made, or None."""
        config = self._settings()
        command = [config.python, "-B", WORKER, "--home", job.home, f"--description={job.description}", f"--text={job.text}",
                   "--seeds", json.dumps(job.seeds), "--model", config.design_model]

        def message(said):
            if said[self.nar.worker.MARK] == "candidate":
                job.made += 1

        return self._supervise(job, config, command, message, batch=1, min_free_mb=self.nar.gpu.DESIGN_FREE_MB,
                               need_for="making samples", unit="samples", verb="made")

    def _make_pictures(self, job):
        """Makes the job's pictures, with one worker for the prompt and then one for the pictures. Returns why they were not all
        made, or None."""
        folder = os.path.join(self.work, "pictures", uuid.uuid4().hex)
        plan = os.path.join(folder, "plan.json")

        def message(said):
            if said[self.nar.worker.MARK] == "candidate":
                job.made += 1

        try:
            portraits = []
            for n, portrait in enumerate(job.portraits, 1):
                self.nar.atomic.write_bytes(os.path.join(folder, f"{n}.png"), portrait["png"])
                portraits.append({"cast": portrait["cast"], "sha256": portrait["sha256"], "file": f"{n}.png"})
            bases = []
            for n, base in enumerate(job.bases, len(portraits) + 1):
                self.nar.atomic.write_bytes(os.path.join(folder, f"{n}.png"), base["png"])
                bases.append({"id": base["id"], "file": f"{n}.png"})
            self.nar.atomic.write_json(plan, {"home": job.home, "prompt": job.prompt, "size": job.size, "seeds": job.seeds,
                                              "portraits": portraits, "bases": bases})
            for stage in (picture_worker.ENCODE, picture_worker.DRAW):
                command = [flux.python(self.flux), "-B", PICTURE_WORKER, "--stage", stage, "--plan", plan, "--flux", self.flux]
                failed = self._supervise(job, self._settings(), command, message, batch=1, min_free_mb=flux.FREE_MB,
                                         need_for="making pictures", unit="pictures", verb="made")
                if failed or job.canceled.is_set():
                    return failed
                job.encoded = True
            return None
        finally:
            shutil.rmtree(folder, ignore_errors=True)

    def _record_lines(self, job):
        """Records the job's lines, as many sentences at once as the GPU's free memory takes. Returns why they were not all
        recorded, or None."""
        config = self._settings()
        plan = os.path.join(self.work, "plans", uuid.uuid4().hex + ".json")

        def command(batch):
            with self._changed:
                job.started = True
                job.working = []
                self.nar.atomic.write_json(plan, {"lines": list(job.lines.values())})
            return [config.python, "-B", LINE_WORKER, "--plan", plan, "--model", config.base_model, "--batch", str(batch)]

        def message(said):
            kind = said[self.nar.worker.MARK]
            if kind == "lines":
                job.working = said["folders"]
            elif kind == "take":
                job.made.add(said["folder"])
                if isinstance(job, _Lines):
                    self.took(job.home)

        try:
            return self._supervise(job, config, command, message, batch=None, unit="batches", verb="recorded")
        finally:
            if os.path.exists(plan):
                os.remove(plan)

    def _supervise(self, job, config, command, message, **more):
        """Runs a worker until the job is done. `command` is its command, or a function of the batch size that gives it, to
        which the guarded programs are added. Returns why it was not done, or None."""
        nar = self.nar
        programs = config.guarded_programs
        if nar.guard.ELITE.casefold() not in [program.casefold() for program in programs]:
            programs = [nar.guard.ELITE, *programs]
        environment = nar.supervisor.worker_env(hf_home=os.path.join(self.work, "hf-home"))
        environment["NUMBA_CACHE_DIR"] = os.path.join(self.work, "numba")

        def guarded():
            job.guarded = nar.guard.running(programs)
            return job.guarded

        def start(worker):
            with self._changed:
                job.process = nar.supervisor.Process([*worker, "--guarded", json.dumps(programs)], environment)
                if job.canceled.is_set():
                    job.end()
                if self._closing:
                    job.process.stop()
                return job.process

        errors = io.StringIO()
        code = nar.supervisor.supervise(
            command, elite_running=guarded, gpu_memory=nar.gpu.memory, start=start, sleep=job.canceled.wait, poll_s=POLL,
            out=io.StringIO(), err=errors, halt=job.canceled.is_set, on_message=message, **more)
        if code == 0:
            return None
        return errors.getvalue().replace("booknar: ", "").strip() or f"The worker ended with code {code}."
