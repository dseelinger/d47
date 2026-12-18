#!/usr/bin/env python3
"""Regenerate d47's shipped audio cues and thinking beds.

This is *not* part of the build. Its output is committed under `assets/`, and the app
never runs it — it exists so the shipped set is reproducible rather than a pile of
binaries nobody can account for. Run it only when the cue design changes:

    python tools/gen-cues.py

Requires numpy. The recipe is inherited from the generated defaults of two earlier
attempts at this app (directive-47 and COVAS++): 48 kHz mono 16-bit, sine plus a
little harmonic, exponential decay, two-note intervals carrying the meaning. Rising
intervals read as progress, falling ones as trouble, and the beds sit ~16 dB below the
cues so they never compete with speech.

Loop-state cue names are the state ids themselves. That is deliberate: `CueLibrary`
discovers them from disk and asserts one per state, so a state added in code without a
cue fails loudly at startup instead of going wrong as silence nobody notices
(Phase 5, #20). Alert cues are named for the `AlertCue` members under the same
rule (Phase 15).
"""

import os
import wave

import numpy as np

SAMPLE_RATE = 48_000
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "assets")

# Equal temperament, A4 = 440. Named rather than numeric so the intervals below read as
# intervals instead of as arithmetic.
NOTES = {
    "A2": 110.00, "D3": 146.83, "E4": 329.63, "F#4": 369.99, "G4": 392.00,
    "A4": 440.00, "C5": 523.25, "D4": 293.66, "G5": 783.99, "E5": 659.26,
    "D5": 587.33, "A5": 880.00, "C6": 1046.50,
}


def _tone(freq, duration, harmonics=(1.0, 0.18, 0.06), decay=0.14, attack=0.004):
    """One struck note: harmonic stack under an exponential decay.

    The attack ramp is what keeps a cue from clicking. Four milliseconds is inaudible as
    an attack but is ~200 samples of ramp, which is plenty to avoid the discontinuity.
    """
    t = np.linspace(0, duration, int(SAMPLE_RATE * duration), endpoint=False)
    wave_out = np.zeros_like(t)
    for i, amp in enumerate(harmonics, start=1):
        wave_out += amp * np.sin(2 * np.pi * freq * i * t)

    envelope = np.exp(-t / decay)
    ramp = int(SAMPLE_RATE * attack)
    envelope[:ramp] *= np.linspace(0, 1, ramp)
    return wave_out * envelope


def _sequence(notes, total, peak=0.5):
    """Notes struck in order, each allowed to ring into the next.

    Overlapping the tails rather than butting the notes together is the difference
    between a chime and a doorbell.
    """
    out = np.zeros(int(SAMPLE_RATE * total))
    step = total / (len(notes) + 1)
    for i, (name, decay) in enumerate(notes):
        start = int(SAMPLE_RATE * step * i)
        tone = _tone(NOTES[name], total - step * i, decay=decay)
        out[start:start + len(tone)] += tone[:len(out) - start]
    return _normalise(out, peak)


def _normalise(signal, peak):
    highest = np.abs(signal).max()
    return signal * (peak / highest) if highest > 0 else signal


def _whoop(f_start, f_end, duration=0.42, attack=0.005, release=0.030, gap=0.060):
    """One rising whoop: band-limited sawtooth plus half a band-limited square an octave below.

    Frequency rises exponentially from f_start to f_end. Harmonics stop at 18 kHz so the
    oscillators do not alias. Followed by `gap` seconds of silence.
    """
    n = int(SAMPLE_RATE * duration)
    t = np.arange(n) / SAMPLE_RATE
    ratio = f_end / f_start
    freq = f_start * ratio ** (t / duration)
    phase = 2 * np.pi * f_start * duration / np.log(ratio) * (ratio ** (t / duration) - 1)

    saw = np.zeros(n)
    for k in range(1, int(18_000 / f_start) + 1):
        saw += np.where(k * freq < 18_000, np.sin(k * phase) / k, 0.0)
    saw *= 2 / np.pi

    square = np.zeros(n)
    for k in range(1, int(18_000 / (f_start / 2)) + 1, 2):
        square += np.where(k * freq / 2 < 18_000, np.sin(k * phase / 2) / k, 0.0)
    square *= 4 / np.pi

    out = saw + 0.5 * square
    attack_n = int(SAMPLE_RATE * attack)
    release_n = int(SAMPLE_RATE * release)
    out[:attack_n] *= np.linspace(0, 1, attack_n)
    out[-release_n:] *= np.linspace(1, 0, release_n)
    return np.concatenate([out, np.zeros(int(SAMPLE_RATE * gap))])


def _feedback_comb(signal, delay, feedback):
    """y[n] = x[n] + feedback * y[n - delay], in blocks of `delay` samples."""
    out = signal.copy()
    for start in range(delay, len(out), delay):
        stop = min(start + delay, len(out))
        out[start:stop] += feedback * out[start - delay:stop - delay]
    return out


def _allpass(signal, delay, gain):
    """y[n] = -gain * x[n] + x[n - delay] + gain * y[n - delay], in blocks of `delay` samples."""
    out = -gain * signal
    for start in range(0, len(out), delay):
        stop = min(start + delay, len(out))
        if start >= delay:
            out[start:stop] += signal[start - delay:stop - delay] + gain * out[start - delay:stop - delay]
    return out


def _room(signal):
    """CovasVoice's reverb: four combs averaged, two allpasses, dry 1.0 and wet 0.6."""
    combs = ((29.7, 0.774), (37.1, 0.726), (41.1, 0.701), (43.7, 0.686))
    wet = sum(
        _feedback_comb(signal, max(1, round(ms / 1000 * SAMPLE_RATE)), fb) for ms, fb in combs
    ) / len(combs)
    for ms in (5, 1.7):
        wet = _allpass(wet, max(1, round(ms / 1000 * SAMPLE_RATE)), 0.7)
    return signal + 0.6 * wet


def _whoops(count, f_start, f_end, tail=0.35, fade=0.25, peak_dbfs=-1.0):
    """`count` whoops, soft-clipped, through the room, ended `tail` seconds after the last one."""
    run = np.concatenate([_whoop(f_start, f_end) for _ in range(count)])
    run = np.tanh(2 * _normalise(run, 1.0)) / np.tanh(2)
    padded = np.concatenate([run, np.zeros(int(SAMPLE_RATE * 1.5))])
    wet = _room(padded)

    whoop_end = len(run) - int(SAMPLE_RATE * 0.060)
    wet = wet[:whoop_end + int(SAMPLE_RATE * tail)]
    fade_n = int(SAMPLE_RATE * fade)
    wet[-fade_n:] *= (np.linspace(1, 0, fade_n)) ** 2
    return _normalise(wet, 10 ** (peak_dbfs / 20))


def _bed(freq, duration, cycles_am, peak=0.08, depth=0.35):
    """A seamless loop.

    Both the carrier and the amplitude modulation complete a whole number of cycles over
    the buffer, so the last sample joins the first with no discontinuity. Get this wrong
    and the bed ticks once per loop — which sounds like a bug in the audio device rather
    than like a bug in a table of frequencies.
    """
    n = int(SAMPLE_RATE * duration)
    t = np.linspace(0, duration, n, endpoint=False)
    carrier = np.sin(2 * np.pi * freq * t) + 0.30 * np.sin(2 * np.pi * freq * 2 * t)
    am = 1.0 - depth + depth * np.sin(2 * np.pi * (cycles_am / duration) * t)
    return _normalise(carrier * am, peak)


def _ticks(freq, count, duration, gap, peak=0.5):
    out = np.zeros(int(SAMPLE_RATE * duration))
    for i in range(count):
        start = int(SAMPLE_RATE * gap * i)
        tone = _tone(freq, duration - gap * i, harmonics=(1.0, 0.25), decay=0.020)
        out[start:start + len(tone)] += tone[:len(out) - start]
    return _normalise(out, peak)


def _write(relative_path, signal, fade_tail=True):
    path = os.path.normpath(os.path.join(ROOT, relative_path))
    os.makedirs(os.path.dirname(path), exist_ok=True)

    # A hard fade over the last 3 ms on top of whatever envelope produced the signal.
    # Every cue here already decays to near zero, but "near zero" is still a step, and a
    # step at the end of a buffer is a click on some devices and not on others — which is
    # the worst kind of audio bug to be told about second-hand.
    #
    # Beds opt out: they are looped, so their last sample joining their first *is* the
    # design, and fading it to zero would put a dip in the loop once per cycle — the
    # exact artifact _bed's integer-cycle arithmetic exists to prevent.
    signal = signal.copy()
    if fade_tail:
        tail = min(int(SAMPLE_RATE * 0.003), len(signal))
        signal[-tail:] *= np.linspace(1, 0, tail)

    with wave.open(path, "wb") as handle:
        handle.setnchannels(1)
        handle.setsampwidth(2)
        handle.setframerate(SAMPLE_RATE)
        handle.writeframes(np.clip(signal, -1, 1).astype(np.float32).__mul__(32767).astype("<i2").tobytes())

    print(f"{relative_path:44s} {len(signal) / SAMPLE_RATE:5.2f}s")


def main():
    # One cue per loop state. The filename is the state id, and CueLibrary asserts the
    # set matches the LoopState enum exactly.
    _write("cues/idle.wav", _sequence([("A4", 0.13), ("E4", 0.20)], 0.35, peak=0.30))
    _write("cues/listening.wav", _sequence([("E4", 0.11), ("A4", 0.18)], 0.39))
    _write("cues/transcribing.wav", _ticks(NOTES["G4"], 2, 0.15, 0.055))
    _write("cues/thinking.wav", _ticks(NOTES["D4"], 1, 0.12, 0.0, peak=0.38))
    _write("cues/speaking.wav", _ticks(NOTES["E5"], 1, 0.09, 0.0, peak=0.28))
    _write("cues/answered.wav", _sequence([("C5", 0.12), ("G5", 0.19)], 0.40))
    _write("cues/unsure.wav", _sequence([("A4", 0.13), ("F#4", 0.22)], 0.44, peak=0.35))
    _write("cues/failed.wav", _sequence([("E4", 0.14), ("D4", 0.26)], 0.51))

    # One cue per alert. Same rule as the loop states — the filename is the AlertCue member
    # and CueLibrary asserts the set matches the enum — but a different job, so a different
    # sound. These play over the top of whatever was being said, ahead of a warning that has
    # a median of six to eight seconds to be useful in, so they are louder than the loop cues
    # and shorter than the states they interrupt.
    #
    # Every one of them falls. The loop cues use rising intervals for progress and falling for
    # trouble, and all four of these are trouble; what separates them is *which* trouble,
    # carried by the interval rather than by the volume. A Commander should be able to tell a
    # bounty hunter from a pirate without waiting for the sentence.
    _write("alerts/interdiction.wav", _whoops(3, 380, 950))
    _write("alerts/piracy.wav", _whoops(2, 285, 712))
    _write("alerts/bountyhunter.wav", _sequence([("C5", 0.07), ("C5", 0.07), ("F#4", 0.26)], 0.52, peak=0.55))
    _write("alerts/rivalterritory.wav", _sequence([("D4", 0.16), ("A2", 0.40)], 0.70, peak=0.34))

    # The two the danger callouts got in #136, where every urgent line had been arriving as prose
    # with no marker at all. Both are trouble and both fall -- except the second, which is the
    # exception explained below.
    #
    # `underfire` is the loudest thing here and it starts at the top of the table, because it is the
    # only cue that fires when the shooting has already started rather than while there is still
    # time to avoid it. Three notes tumbling from A5 to A4 rather than the two-note falls of the
    # announced warnings, so it is unmistakable against them in the same second.
    _write("alerts/underfire.wav", _sequence([("A5", 0.07), ("E5", 0.07), ("A4", 0.28)], 0.50, peak=0.66))

    # And `overheating` is the one alert that does not fall, because it is the one that is not
    # somebody else. Three pulses on one note read as a warning lamp rather than as a threat, which
    # is the distinction the split exists to carry: nothing is shooting, and the answer is the
    # throttle rather than the trigger.
    _write("alerts/overheating.wav", _ticks(NOTES["F#4"], 3, 0.40, 0.085, peak=0.50))

    # The one alert that is not trouble, and the one the Commander asked for: a timer or an alarm
    # finishing (Phase 24). So it rises where the other four fall, and it is quieter than
    # them - nothing is about to shoot, and a chime that startles is a chime somebody turns off.
    #
    # It says "something finished" and nothing more. d47 speaks the name straight after, which is
    # why there is one clip here rather than a synthesised tone per timer.
    _write("alerts/timerelapsed.wav", _sequence([("A4", 0.10), ("D5", 0.10), ("A5", 0.26)], 0.52, peak=0.38))

    # A possible region first. Rising like the timer chime, but four notes (C5, E5, G5, C6) ending
    # on a ringing octave, louder and longer, at 0.90 s.
    _write("alerts/regionfirst.wav", _sequence([("C5", 0.12), ("E5", 0.12), ("G5", 0.14), ("C6", 0.30)], 0.90, peak=0.55))

    # A jump target with no record on Spansh. Two rising notes (E5, A5), shorter and quieter than
    # the region-first fanfare, at 0.40 s.
    _write("alerts/norecord.wav", _sequence([("E5", 0.10), ("A5", 0.20)], 0.40, peak=0.40))

    # Beds loop for as long as the state lasts, so they are quiet, low, and seamless.
    # 440 carrier cycles and 3 AM cycles over 3.00 s.
    _write("beds/thinking-hum.wav", _bed(440 / 3, 3.00, cycles_am=3), fade_tail=False)

    # The loop while a page waits on a search. It must not be heard as the thinking hum: an
    # octave and a half higher, and a slow pulse rather than a steady hum. 880 carrier cycles
    # and 2 AM cycles over 4.00 s.
    _write("waits/waiting-pulse.wav", _bed(220, 4.00, cycles_am=2, peak=0.07, depth=0.45), fade_tail=False)


if __name__ == "__main__":
    main()
