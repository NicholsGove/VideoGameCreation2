"""Farrowgate's soundtrack, composed and rendered from code.

Every track is written out here as chords, motifs and drum patterns and then
synthesised (additive, subtractive and FM voices, drums from noise and swept
sines, a convolution reverb). No samples or outside recordings are used, so
every note belongs to the project.

    python compose.py            render every track
    python compose.py boss_a     render the tracks whose name contains the text

Loops are rendered a whole number of bars long, and the reverb tail and any
ringing notes are folded back onto the start, so they loop without a seam.
Stings are short one-shots. Tracks named *_layer are an extra intensity
stem: the game plays one in step with its main track and fades it in (a
boss's later phases).

The output goes to Assets/Resources/Music as 16-bit stereo WAV. Unity
compresses it on import (Vorbis), so the build stays small."""
import os, sys, math
import numpy as np
from scipy import signal
import wave

SR = 32000
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.normpath(os.path.join(HERE, '..', '..', 'Assets', 'Resources', 'Music'))

NOTE = {'C': 0, 'D': 2, 'E': 4, 'F': 5, 'G': 7, 'A': 9, 'B': 11}
MODES = {
    'major': [0, 2, 4, 5, 7, 9, 11], 'minor': [0, 2, 3, 5, 7, 8, 10], 'dorian': [0, 2, 3, 5, 7, 9, 10],
    'phrygian': [0, 1, 3, 5, 7, 8, 10], 'lydian': [0, 2, 4, 6, 7, 9, 11], 'harmonic': [0, 2, 3, 5, 7, 8, 11],
    'mixolydian': [0, 2, 4, 5, 7, 9, 10],
}
QUAL = {'': [0, 4, 7], 'm': [0, 3, 7], '7': [0, 4, 7, 10], 'm7': [0, 3, 7, 10], 'maj7': [0, 4, 7, 11],
        'sus2': [0, 2, 7], 'sus4': [0, 5, 7], 'dim': [0, 3, 6], '5': [0, 7], 'add9': [0, 4, 7, 14], 'm9': [0, 3, 7, 10, 14]}


def pc(name):
    n = NOTE[name[0]]
    rest = name[1:]
    while rest[:1] in ('#', 'b'):
        n += 1 if rest[0] == '#' else -1
        rest = rest[1:]
    return n % 12, rest


def chord(name):
    """'Dm7' -> (root pitch class, [intervals])"""
    root, q = pc(name)
    return root, QUAL[q]


def mtof(m):
    return 440.0 * 2 ** ((m - 69) / 12.0)


# ------------------------------------------------------------------ voices

def env(n, a, d, s, r, hold):
    """Attack a, decay d to level s, held for `hold` samples in all, release r (seconds)."""
    a, d, r = int(a * SR) + 1, int(d * SR) + 1, int(r * SR) + 1
    e = np.zeros(n)
    t = np.arange(n)
    e = np.where(t < a, t / a, s + (1 - s) * np.exp(-(t - a) / d * 3.0))
    if hold < n:
        rel = np.exp(-np.maximum(0, t - hold) / r * 5.0)
        e = np.where(t >= hold, e[min(hold, n - 1)] * rel, e)
    return e


def saw(f, t, phase=0.0):
    return 2.0 * ((f * t + phase) % 1.0) - 1.0


def pulse(f, t, duty=0.3):
    return np.where(((f * t) % 1.0) < duty, 1.0, -1.0)


_filters = {}


def lp(x, cutoff, order=2):
    cutoff = min(cutoff, SR * 0.45)
    key = ('lp', int(cutoff), order)
    if key not in _filters:
        _filters[key] = signal.butter(order, cutoff / (SR / 2), 'low', output='sos')
    return signal.sosfilt(_filters[key], x)


def hp(x, cutoff, order=2):
    key = ('hp', int(cutoff), order)
    if key not in _filters:
        _filters[key] = signal.butter(order, cutoff / (SR / 2), 'high', output='sos')
    return signal.sosfilt(_filters[key], x)


def bp(x, lo, hi, order=2):
    key = ('bp', int(lo), int(hi), order)
    if key not in _filters:
        _filters[key] = signal.butter(order, [lo / (SR / 2), min(hi, SR * 0.45) / (SR / 2)], 'band', output='sos')
    return signal.sosfilt(_filters[key], x)


def vib(t, rate=5.0, depth=0.004, delay=0.25):
    ramp = np.clip((t - delay) / 0.3, 0, 1)
    return 1.0 + depth * ramp * np.sin(2 * np.pi * rate * t)


def phase_of(f, t, mod=None):
    if mod is None:
        return f * t
    return np.cumsum(f * mod) / SR


def voice(inst, f, dur, vel, rng):
    """One note: returns a mono buffer (it may ring past `dur`)."""
    tail = {'harp': 1.8, 'pluck': 0.9, 'bell': 2.2, 'kalimba': 1.0, 'pad': 1.6, 'strings': 0.7, 'choir': 1.0,
            'stacc': 0.25, 'brass': 0.25, 'lead': 0.18, 'flute': 0.2, 'bass': 0.12, 'sub': 0.2, 'organ': 0.15,
            'drone': 2.0, 'keys': 1.2}[inst]
    n = int((dur + tail) * SR)
    hold = int(dur * SR)
    t = np.arange(n) / SR
    if inst in ('harp', 'pluck', 'keys'):
        out = np.zeros(n)
        bright = {'harp': 1.3, 'pluck': 1.0, 'keys': 1.6}[inst]
        decay = {'harp': 1.6, 'pluck': 3.2, 'keys': 2.2}[inst]
        for k in range(1, 9):
            fk = f * k * (1 + 0.0004 * k * k)
            if fk > SR * 0.45:
                break
            out += np.sin(2 * np.pi * fk * t + rng.random()) * (1.0 / k ** bright) * np.exp(-t * (decay + 0.9 * k))
        att = np.clip(t / 0.003, 0, 1)
        out *= att * np.where(t > dur + 0.05, np.exp(-(t - dur - 0.05) * 6), 1.0)
        if inst == 'pluck':
            out += 0.15 * lp(rng.standard_normal(n), 3000) * np.exp(-t * 60)
        return out * vel
    if inst == 'bell':
        mod = np.sin(2 * np.pi * f * 3.5 * t) * 2.2 * np.exp(-t * 4)
        out = np.sin(2 * np.pi * f * t + mod) * np.exp(-t * 1.8)
        out += 0.25 * np.sin(2 * np.pi * f * 4.0 * t) * np.exp(-t * 4.5)
        return out * np.clip(t / 0.002, 0, 1) * vel * 0.8
    if inst == 'kalimba':
        out = np.sin(2 * np.pi * f * t) * np.exp(-t * 3.5) + 0.22 * np.sin(2 * np.pi * f * 5.4 * t) * np.exp(-t * 14)
        return out * np.clip(t / 0.002, 0, 1) * vel
    if inst in ('pad', 'strings', 'stacc', 'drone'):
        voices = {'pad': 3, 'strings': 4, 'stacc': 3, 'drone': 3}[inst]
        det = {'pad': 0.006, 'strings': 0.004, 'stacc': 0.003, 'drone': 0.008}[inst]
        m = vib(t, 5.2, 0.003, 0.2) if inst == 'strings' else None
        out = np.zeros(n)
        for i in range(voices):
            d = 1 + det * (i - (voices - 1) / 2)
            ph = phase_of(f * d, t, m)
            out += 2.0 * ((ph + rng.random()) % 1.0) - 1.0
        out /= voices
        cut = {'pad': 1500, 'strings': 3200, 'stacc': 2600, 'drone': 700}[inst]
        out = lp(out, cut)
        if inst == 'pad':
            e = env(n, 0.7, 1.0, 0.85, 1.4, hold)
        elif inst == 'drone':
            e = env(n, 1.5, 1.0, 0.9, 1.8, hold)
        elif inst == 'strings':
            e = env(n, 0.12, 0.4, 0.8, 0.5, hold)
        else:
            e = env(n, 0.004, 0.08, 0.25, 0.08, hold)
        return out * e * vel
    if inst == 'choir':
        m = vib(t, 4.8, 0.006, 0.3)
        out = np.zeros(n)
        for i in range(3):
            ph = phase_of(f * (1 + 0.005 * (i - 1)), t, m)
            out += 2.0 * ((ph + rng.random()) % 1.0) - 1.0
        out = 0.9 * bp(out, 550, 900) + 0.6 * bp(out, 1000, 1400) + 0.25 * bp(out, 2300, 2900)
        return out * env(n, 0.35, 0.6, 0.85, 0.9, hold) * vel * 1.6
    if inst == 'brass':
        out = (saw(f * 1.003, t) + saw(f * 0.997, t, 0.3)) * 0.5
        dark, bright = lp(out, 600), lp(out, 3200)
        fe = np.clip(t / 0.06, 0, 1) * np.exp(-t * 2.5) * 0.7 + 0.3
        out = dark * (1 - fe) + bright * fe
        return out * env(n, 0.03, 0.3, 0.75, 0.2, hold) * vel
    if inst == 'lead':
        m = vib(t, 5.5, 0.006, 0.18)
        ph = phase_of(f, t, m)
        out = np.where((ph % 1.0) < 0.3, 1.0, -1.0) * 0.6 + (2.0 * (ph % 1.0) - 1.0) * 0.4
        return lp(out, 3500) * env(n, 0.008, 0.2, 0.7, 0.12, hold) * vel * 0.8
    if inst == 'flute':
        m = vib(t, 5.0, 0.005, 0.25)
        ph = phase_of(f, t, m)
        out = np.sin(2 * np.pi * ph) + 0.18 * np.sin(4 * np.pi * ph) + 0.06 * np.sin(6 * np.pi * ph)
        breath = bp(rng.standard_normal(n), f * 1.5, min(f * 4, 12000)) * 0.12
        return (out + breath) * env(n, 0.06, 0.3, 0.85, 0.15, hold) * vel
    if inst == 'bass':
        out = np.sin(2 * np.pi * f * t) + 0.35 * lp(saw(f, t), 700)
        return np.tanh(out * 1.3) * env(n, 0.004, 0.25, 0.7, 0.06, hold) * vel
    if inst == 'sub':
        out = np.sin(2 * np.pi * f * t) + 0.5 * lp(saw(f, t), 420)
        return np.tanh(out * 2.0) * env(n, 0.004, 0.15, 0.8, 0.08, hold) * vel
    if inst == 'organ':
        out = np.zeros(n)
        for mult, amp in ((0.5, 0.6), (1, 1.0), (2, 0.55), (3, 0.3), (4, 0.25), (6, 0.12), (8, 0.1)):
            out += amp * np.sin(2 * np.pi * f * mult * t)
        out *= 1 + 0.08 * np.sin(2 * np.pi * 6.2 * t)
        return out * env(n, 0.01, 0.1, 0.95, 0.1, hold) * vel * 0.4
    raise ValueError(inst)


# ------------------------------------------------------------------ drums

def drum(kind, rng, vel=1.0):
    def T(sec):
        return np.arange(int(sec * SR)) / SR
    if kind == 'kick':
        t = T(0.45)
        f = 45 + 95 * np.exp(-t * 30)
        out = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t * 9)
        out += 0.3 * lp(rng.standard_normal(len(t)), 3000) * np.exp(-t * 150)
        return np.tanh(out * 1.8) * vel
    if kind == 'snare':
        t = T(0.3)
        out = 0.7 * bp(rng.standard_normal(len(t)), 1500, 8000) * np.exp(-t * 18)
        out += 0.6 * np.sin(2 * np.pi * 190 * t) * np.exp(-t * 30)
        return out * vel
    if kind == 'clap':
        t = T(0.25)
        e = np.exp(-t * 25) + 0.6 * np.exp(-np.abs(t - 0.012) * 400) + 0.5 * np.exp(-np.abs(t - 0.024) * 400)
        return bp(rng.standard_normal(len(t)), 900, 4000) * e * vel * 0.8
    if kind == 'hat':
        t = T(0.06)
        return hp(rng.standard_normal(len(t)), 7000) * np.exp(-t * 80) * vel * 0.5
    if kind == 'ohat':
        t = T(0.35)
        return hp(rng.standard_normal(len(t)), 6500) * np.exp(-t * 10) * vel * 0.35
    if kind == 'shaker':
        t = T(0.09)
        e = np.clip(t / 0.02, 0, 1) * np.exp(-t * 45)
        return bp(rng.standard_normal(len(t)), 4000, 11000) * e * vel * 0.45
    if kind == 'rim':
        t = T(0.08)
        return (np.sin(2 * np.pi * 1700 * t) * 0.6 + bp(rng.standard_normal(len(t)), 2000, 6000) * 0.4) * np.exp(-t * 70) * vel * 0.5
    if kind in ('taiko', 'tom_hi', 'tom_lo', 'timpani'):
        f0, f1, dec, sec = {'taiko': (110, 62, 6, 0.9), 'tom_hi': (220, 150, 12, 0.4), 'tom_lo': (140, 92, 9, 0.5),
                            'timpani': (98, 87, 3, 1.6)}[kind]
        t = T(sec)
        f = f1 + (f0 - f1) * np.exp(-t * 25)
        out = np.sin(2 * np.pi * np.cumsum(f) / SR) * np.exp(-t * dec)
        out += 0.25 * lp(rng.standard_normal(len(t)), 1200) * np.exp(-t * 40)
        return np.tanh(out * 1.4) * vel
    if kind == 'crash':
        t = T(2.0)
        return hp(rng.standard_normal(len(t)), 4500) * np.exp(-t * 2.2) * vel * 0.35
    raise ValueError(kind)


# ------------------------------------------------------------------ the score

class Track:
    def __init__(self, name, key, mode, bpm, bars, prog, seed=1, beats=4, rt60=2.0, loop=True, loudness=-17.0):
        self.name, self.bpm, self.bars, self.beats = name, bpm, bars, beats
        self.root = pc(key)[0]
        self.scale = MODES[mode]
        self.prog = prog            # one chord name a bar (or a list of chords splitting the bar)
        self.rng = np.random.default_rng(seed)
        self.notes = []             # (start beats, length beats, midi, vel, inst, pan, send)
        self.hits = []              # (start beats, kind, vel, pan, send)
        self.rt60, self.loop, self.loudness = rt60, loop, loudness
        self.layer_parts = set()    # instrument tags that go to the intensity layer only
        self.extra_beats = 0

    @property
    def spb(self):
        return 60.0 / self.bpm

    @property
    def length_beats(self):
        return self.bars * self.beats + self.extra_beats

    def chord_at(self, beat):
        bar = int(beat // self.beats) % self.bars
        c = self.prog[bar % len(self.prog)]
        if isinstance(c, (list, tuple)):
            within = (beat % self.beats) / self.beats
            c = c[min(int(within * len(c)), len(c) - 1)]
        return chord(c)

    def chord_tones(self, beat, lo, hi):
        root, iv = self.chord_at(beat)
        pcs = {(root + i) % 12 for i in iv}
        return [m for m in range(lo, hi + 1) if m % 12 in pcs]

    def scale_notes(self, lo, hi):
        pcs = {(self.root + i) % 12 for i in self.scale}
        return [m for m in range(lo, hi + 1) if m % 12 in pcs]

    def add(self, start, length, midi, vel, inst, pan=0.0, send=0.3, tag=None):
        self.notes.append((start, length, midi, vel, inst, pan, send, tag or inst))

    def hit(self, start, kind, vel=1.0, pan=0.0, send=0.15, tag=None):
        self.hits.append((start, kind, vel, pan, send, tag or 'drums'))

    # ---- parts

    def pad(self, inst='pad', octave=4, vel=0.32, bars=None, pan=0.0, send=0.5, tag=None, voicing=3):
        for b in range(self.bars) if bars is None else bars:
            c = self.prog[b % len(self.prog)]
            parts = c if isinstance(c, (list, tuple)) else [c]
            step = self.beats / len(parts)
            for i, name in enumerate(parts):
                root, iv = chord(name)
                base = 12 * (octave + 1) + root
                tones = [base + x for x in iv[:voicing]]
                for k, m in enumerate(tones):
                    self.add(b * self.beats + i * step, step, m, vel, inst, pan + (k - 1) * 0.25, send, tag)

    def arp(self, inst, pattern, sub=2, octave=4, vel=0.25, bars=None, pan=0.0, send=0.35, tag=None, length=None, accent=True):
        for b in range(self.bars) if bars is None else bars:
            steps = self.beats * sub
            for s in range(steps):
                beat = b * self.beats + s / sub
                idx = pattern[s % len(pattern)]
                if idx is None:
                    continue
                root, iv = self.chord_at(beat)
                base = 12 * (octave + 1) + root
                m = base + iv[idx % len(iv)] + 12 * (idx // len(iv))
                v = vel * (1.15 if accent and s % sub == 0 else 0.85) * (0.9 + 0.2 * self.rng.random())
                self.add(beat, length or (1.0 / sub) * 0.95, m, v, inst, pan, send, tag)

    def bass(self, style, octave=2, vel=0.55, bars=None, inst='bass', tag=None):
        pats = {
            'pastoral': [(0, 2, 0), (2, 2, 7)],
            'long': [(0, 4, 0)],
            'walk': [(0, 1, 0), (1, 1, 7), (2, 1, 12), (3, 1, 7)],
            'drive': [(i * 0.5, 0.45, 12 if i in (3, 7) else 0) for i in range(8)],
            'ostinato': [(i * 0.25, 0.22, [0, 0, 12, 0, 0, 7, 0, 12, 0, 0, 12, 0, 3, 0, 7, 0][i]) for i in range(16)],
            'gallop': [(0, 0.5, 0), (0.75, 0.25, 0), (1, 0.5, 0), (1.5, 0.5, 12), (2, 0.5, 0), (2.75, 0.25, 0), (3, 0.5, 7), (3.5, 0.5, 12)],
            'heart': [(0, 0.5, 0), (0.6, 0.6, 0)],
        }[style]
        for b in range(self.bars) if bars is None else bars:
            for (o, l, iv) in pats:
                beat = b * self.beats + o
                root, _ = self.chord_at(beat)
                m = 12 * (octave + 1) + root + iv
                self.add(beat, l, m, vel, inst, 0.0, 0.08, tag)

    def drums(self, pattern, bars=None, vel=1.0, fill_every=8, fill=None, tag=None, send=0.12):
        """pattern: {kind: 16-step string, 'x' loud, 'o' soft, '.' rest} for one bar of 4 beats"""
        for b in range(self.bars) if bars is None else bars:
            use = fill if (fill and fill_every and (b + 1) % fill_every == 0) else pattern
            for kind, steps in use.items():
                n = len(steps)
                for s, ch in enumerate(steps):
                    if ch == '.':
                        continue
                    v = vel * (1.0 if ch == 'x' else 0.55) * (0.92 + 0.16 * self.rng.random())
                    pan = {'hat': 0.3, 'ohat': 0.3, 'shaker': -0.3, 'tom_hi': 0.35, 'tom_lo': -0.3, 'rim': 0.2}.get(kind, 0.0)
                    self.hit(b * self.beats + s * self.beats / n, kind, v, pan, send, tag)

    def melody(self, inst, lo, hi, density='mid', vel=0.4, bars=None, pan=0.0, send=0.45, tag=None, seed=None, octave_up_last=False):
        """Phrases of 8 bars: a two-bar motif, the motif again over new chords,
        a contrasting two bars, and a cadence that comes home."""
        rng = np.random.default_rng(seed if seed is not None else int(self.rng.integers(1 << 30)))
        cells = {
            'slow': [[2.0], [1.0, 1.0], [1.5, 0.5], [3.0, 1.0], [4.0], [1.0, -1.0], [2.0, -2.0]],
            'mid': [[1.0], [0.5, 0.5], [1.5, 0.5], [0.75, 0.25], [1.0, 1.0], [2.0], [-1.0], [0.5, 0.5, 1.0]],
            'fast': [[0.5, 0.5], [0.25, 0.25, 0.5], [0.5, 0.25, 0.25], [1.0], [0.75, 0.25], [-0.5, 0.5]],
        }[density]
        scale = self.scale_notes(lo, hi)
        mid = len(scale) // 2

        def rhythm(beats):
            out, total = [], 0.0
            while total < beats - 1e-6:
                c = cells[rng.integers(len(cells))]
                for d in c:
                    if total + abs(d) > beats + 1e-6:
                        d = (beats - total) * (1 if d > 0 else -1)
                    if abs(d) < 1e-6:
                        continue
                    out.append(d)
                    total += abs(d)
                    if total >= beats - 1e-6:
                        break
            return out

        def contour(n):
            idx, out = mid + int(rng.integers(-2, 3)), []
            for _ in range(n):
                idx += int(rng.choice([-2, -1, -1, 0, 1, 1, 2, 3, -3]))
                if idx < 2:
                    idx += 3
                if idx > len(scale) - 3:
                    idx -= 3
                idx += int(np.sign(mid - idx)) if rng.random() < 0.25 else 0
                out.append(idx)
            return out

        def place(start, rhy, cont, cadence=False):
            t = start
            for i, d in enumerate(rhy):
                if d < 0:
                    t += -d
                    continue
                m = scale[max(0, min(len(scale) - 1, cont[i % len(cont)]))]
                strong = abs((t % 2.0)) < 1e-6
                if strong or (cadence and i == len(rhy) - 1):
                    tones = self.chord_tones(t, lo, hi)
                    if cadence and i == len(rhy) - 1:
                        root, _ = self.chord_at(t)
                        tones = [x for x in tones if x % 12 == root] or tones
                    m = min(tones, key=lambda x: abs(x - m))
                v = vel * (1.1 if strong else 0.9) * (0.92 + 0.16 * rng.random())
                self.add(t, d * 0.92, m, v, inst, pan, send, tag)
                t += d

        bars = list(range(self.bars)) if bars is None else list(bars)
        bl = self.beats
        for p0 in range(0, len(bars), 8):
            phrase = bars[p0:p0 + 8]
            if not phrase:
                break
            start = phrase[0] * bl
            ra, rb = rhythm(2 * bl), rhythm(2 * bl)
            ca, cb = contour(len(ra)), contour(len(rb))
            place(start, ra, ca)
            if len(phrase) > 2:
                ca2 = list(ca)
                ca2[-1] += int(rng.choice([-2, -1, 1, 2]))
                place(start + 2 * bl, ra, ca2)
            if len(phrase) > 4:
                place(start + 4 * bl, rb, cb)
            if len(phrase) > 6:
                rc = rhythm(bl) + [bl]
                place(start + 6 * bl, rc, contour(len(rc)), cadence=True)

    # ---- rendering

    def render(self, only_tags=None, skip_tags=None):
        spb = self.spb
        total = self.length_beats * spb
        tail = self.rt60 + 2.5
        n = int((total + tail) * SR)
        dry = np.zeros((2, n))
        wet_in = np.zeros(n * 2).reshape(2, n)
        rng = np.random.default_rng(7)

        def put(buf, start, pan, send):
            i = int(start * SR)
            j = min(n, i + len(buf))
            if j <= i:
                return
            b = buf[:j - i]
            l, r = math.cos((pan + 1) * math.pi / 4), math.sin((pan + 1) * math.pi / 4)
            dry[0, i:j] += b * l
            dry[1, i:j] += b * r
            wet_in[0, i:j] += b * l * send
            wet_in[1, i:j] += b * r * send

        for (st, ln, m, v, inst, pan, send, tag) in self.notes:
            if only_tags is not None and tag not in only_tags:
                continue
            if skip_tags is not None and tag in skip_tags:
                continue
            put(voice(inst, mtof(m), ln * spb, v, rng), st * spb, pan, send)
        cache = {}
        for (st, kind, v, pan, send, tag) in self.hits:
            if only_tags is not None and tag not in only_tags:
                continue
            if skip_tags is not None and tag in skip_tags:
                continue
            k = (kind, int(rng.integers(4)))
            if k not in cache:
                cache[k] = drum(kind, np.random.default_rng(hash(k) & 0xffff))
            put(cache[k] * v, st * spb, pan, send)

        # reverb: decaying noise, a little darker as it fades, different on each side
        ir_n = int(self.rt60 * SR)
        t = np.arange(ir_n) / SR
        irs = []
        for ch in range(2):
            noise = np.random.default_rng(100 + ch).standard_normal(ir_n)
            ir = lp(noise, 6000) * np.exp(-t * 6.9 / self.rt60)
            ir[:int(0.012 * SR)] = 0
            ir /= np.sqrt(np.sum(ir ** 2))
            irs.append(ir * 0.55)
        wet = np.stack([signal.fftconvolve(wet_in[c], irs[c])[:n] for c in range(2)])
        mix = dry + wet
        mix = hp(mix, 30)
        if self.loop:
            L = int(total * SR)
            out = mix[:, :L].copy()
            over = mix[:, L:]
            for k in range(0, over.shape[1], L):
                seg = over[:, k:k + L]
                out[:, :seg.shape[1]] += seg
            mix = out
        else:
            # trim the silence after the last sound
            env_ = np.max(np.abs(mix), axis=0)
            last = np.nonzero(env_ > 1e-4)[0]
            end = (last[-1] + int(0.05 * SR)) if len(last) else mix.shape[1]
            mix = mix[:, :end]
            fade = min(int(0.3 * SR), mix.shape[1])
            mix[:, -fade:] *= np.linspace(1, 0, fade)
        return mix

    def master(self, mix, ref_rms=None):
        rms = np.sqrt(np.mean(mix ** 2)) + 1e-9
        target = 10 ** (self.loudness / 20.0) if ref_rms is None else ref_rms
        g = target / rms
        mix = mix * g
        mix = np.tanh(mix * 1.1) / np.tanh(1.1)          # a gentle limiter
        peak = np.max(np.abs(mix))
        if peak > 0.95:
            mix *= 0.95 / peak
        return mix, g


def write(name, mix):
    os.makedirs(OUT, exist_ok=True)
    data = (np.clip(mix.T, -1, 1) * 32767).astype('<i2')
    with wave.open(os.path.join(OUT, name + '.wav'), 'wb') as w:
        w.setnchannels(2)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(data.tobytes())
    rms = 20 * np.log10(np.sqrt(np.mean(mix ** 2)) + 1e-9)
    print('%-18s %6.1f s  rms %5.1f dB  peak %4.2f' % (name, mix.shape[1] / SR, rms, np.max(np.abs(mix))))


# ------------------------------------------------------------------ the pieces

def title():
    t = Track('title', 'D', 'dorian', 78, 16, ['Dm', 'C', 'Bb', 'F', 'Dm', 'C', 'G', 'A', 'Dm', 'C', 'Bb', 'F', 'Gm', 'Bb', ['A', 'A7'], 'Dm'], seed=11, rt60=2.6, loudness=-19)
    t.pad('strings', 3, 0.2)
    t.pad('pad', 4, 0.14, send=0.6)
    t.arp('harp', [0, 1, 2, 3, 2, 1, 2, 1], sub=2, octave=4, vel=0.22, pan=-0.2)
    t.bass('pastoral', 2, 0.42)
    t.melody('flute', 69, 86, 'slow', 0.36, bars=range(4, 16), pan=0.15, seed=3)
    for b in (0, 4, 8, 12):
        t.hit(b * 4, 'timpani', 0.35, 0, 0.4)
    for b in range(0, 16, 2):
        t.add(b * 4 + 3.5, 0.5, 86 if b % 4 == 0 else 81, 0.16, 'bell', 0.4, 0.6)
    return [t]


def farm_day():
    prog = ['G', 'C', 'G', 'D', 'Em', 'C', 'G', 'D', 'C', 'D', 'Bm', 'Em', 'C', 'D', 'G', ['G', 'D']]
    t = Track('farm_day', 'G', 'major', 104, 32, prog, seed=21, rt60=1.6, loudness=-18)
    t.arp('pluck', [0, None, 1, 2, 0, 2, 1, 2], sub=2, octave=3, vel=0.32, pan=-0.25)
    t.arp('kalimba', [2, 1, 0, 1, 2, 3, 2, 1], sub=2, octave=5, vel=0.16, pan=0.3, bars=range(8, 32))
    t.bass('pastoral', 2, 0.45)
    t.pad('strings', 4, 0.12, bars=range(16, 32))
    t.melody('flute', 71, 88, 'mid', 0.34, bars=range(0, 16), pan=0.1, seed=5)
    t.melody('flute', 74, 91, 'mid', 0.32, bars=range(16, 32), pan=0.1, seed=6)
    t.drums({'shaker': 'x.o.x.o.x.o.x.o.', 'kick': 'x.......x.......', 'rim': '....o.......o...'}, vel=0.7, send=0.1)
    return [t]


def farm_night():
    prog = ['Em', 'Cmaj7', 'Am7', 'B7', 'Em', 'G', 'C', 'D', 'Em', 'Cmaj7', 'Am7', 'B7', 'C', 'D', ['Em', 'Esus4'], 'Em']
    t = Track('farm_night', 'E', 'minor', 66, 16, prog, seed=31, rt60=3.0, loudness=-21)
    t.pad('pad', 3, 0.22, send=0.7, voicing=4)
    t.arp('harp', [0, 2, 1, 3], sub=1, octave=4, vel=0.14, pan=-0.3)
    t.bass('long', 2, 0.3)
    t.melody('bell', 76, 91, 'slow', 0.3, pan=0.25, send=0.7, seed=8)
    # crickets: soft, high, uneven
    for b in range(16):
        for k in range(3):
            st = b * 4 + t.rng.random() * 4
            for j in range(3):
                t.add(st + j * 0.06, 0.03, 100 + int(t.rng.integers(0, 3)), 0.03, 'kalimba', 0.8 * (t.rng.random() * 2 - 1), 0.5)
    return [t]


def explore_shallow():
    prog = ['Am', 'G', 'F', 'G', 'Am', 'Em', 'F', 'G', 'Dm', 'Am', 'F', 'E', 'Am', 'G', 'F', 'G', 'Am', 'Em', 'F', 'C', 'Dm', 'F', ['E', 'Esus4'], 'Am']
    t = Track('explore_shallow', 'A', 'dorian', 84, 24, prog, seed=41, rt60=2.6, loudness=-20)
    t.pad('pad', 3, 0.22, send=0.6)
    t.arp('harp', [0, None, 2, None, 1, None, 3, None], sub=2, octave=4, vel=0.18, pan=-0.2)
    t.bass('long', 2, 0.32)
    t.melody('bell', 72, 88, 'slow', 0.24, bars=range(8, 24), pan=0.3, send=0.7, seed=12)
    t.drums({'rim': '....o.......o...', 'shaker': '..o...o...o...o.'}, vel=0.45, bars=range(8, 24))
    return [t]


def explore_deep():
    prog = ['Cm', 'Db', 'Cm', 'Bbm', 'Cm', 'Ab', 'Db', 'Csus4', 'Fm', 'Db', 'Cm', 'Bbm', 'Ab', 'Db', 'Csus4', 'Cm']
    t = Track('explore_deep', 'C', 'phrygian', 72, 16, prog, seed=51, rt60=3.2, loudness=-20)
    t.pad('drone', 2, 0.25, send=0.6)
    t.pad('choir', 4, 0.12, send=0.7, bars=range(8, 16))
    t.bass('long', 1, 0.35, inst='sub')
    t.melody('bell', 67, 84, 'slow', 0.22, pan=-0.3, send=0.8, seed=14)
    for b in range(0, 16, 2):
        t.hit(b * 4, 'taiko', 0.32, 0, 0.5)
        t.hit(b * 4 + 2.5, 'tom_lo', 0.18, -0.3, 0.5)
    return [t]


def explore_abyss():
    prog = ['Bm', 'C', 'Bm', 'A', 'Bm', 'G', 'C', 'F#', 'Bm', 'C', 'Em', 'F#', 'G', 'C', 'F#', 'Bm']
    t = Track('explore_abyss', 'B', 'phrygian', 64, 16, prog, seed=61, rt60=3.6, loudness=-21)
    t.pad('drone', 2, 0.3, send=0.7)
    t.pad('pad', 4, 0.1, send=0.8, voicing=2)
    t.bass('heart', 1, 0.3, inst='sub')
    t.melody('bell', 71, 86, 'slow', 0.18, pan=0.4, send=0.9, seed=15)
    # wind
    for b in range(0, 16, 4):
        t.add(b * 4, 16, 47, 0.12, 'choir', -0.5, 0.9)
    return [t]


def combat(name, key, prog, bpm, seed, lead='brass'):
    mode = 'minor'
    t = Track(name, key, mode, bpm, 32, prog, seed=seed, rt60=1.5, loudness=-16)
    t.arp('stacc', [0, 0, 1, 0, 2, 0, 1, 0], sub=2, octave=4, vel=0.3, pan=-0.3)
    t.arp('stacc', [2, 1, 2, 3, 2, 1, 2, 4], sub=2, octave=5, vel=0.16, pan=0.35, bars=range(16, 32))
    t.bass('drive', 2, 0.5)
    t.pad('strings', 3, 0.14, send=0.4)
    rock = {'kick': 'x.......x.x.....', 'snare': '....x.......x...', 'hat': 'x.o.x.o.x.o.x.o.'}
    fill = {'kick': 'x.......x.......', 'snare': '....x.......xxxx', 'hat': 'x.o.x.o.x.......', 'tom_hi': '........x.x.....', 'tom_lo': '............x.x.'}
    t.drums(rock, vel=0.85, fill=fill)
    for b in (0, 16):
        t.hit(b * 4, 'crash', 0.6)
    t.melody(lead, 62, 81, 'mid', 0.36, bars=range(8, 32), pan=0.1, send=0.35, seed=seed + 1)
    return t


def combat_a():
    return [combat('combat_a', 'D', ['Dm', 'Bb', 'C', 'A', 'Dm', 'F', 'Gm', 'A', 'Bb', 'C', 'Dm', 'Dm', 'Gm', 'Bb', 'A', 'A7'], 136, 71)]


def combat_b():
    return [combat('combat_b', 'E', ['Em', 'C', 'D', 'B', 'Em', 'G', 'Am', 'B', 'C', 'D', 'Em', 'Em', 'Am', 'C', 'B', 'B7'], 142, 81, lead='lead')]


def elite():
    prog = ['Fm', 'Db', 'Eb', 'C', 'Fm', 'Ab', 'Bbm', 'C', 'Db', 'Eb', 'Fm', 'Fm', 'Bbm', 'Db', 'C', 'C7']
    t = Track('elite', 'F', 'harmonic', 150, 32, prog, seed=91, rt60=1.6, loudness=-15.5)
    t.arp('stacc', [0, 1, 2, 1, 0, 1, 2, 3, 0, 1, 2, 1, 3, 2, 1, 0], sub=4, octave=4, vel=0.24, pan=-0.3)
    t.bass('gallop', 2, 0.55)
    t.pad('choir', 4, 0.14, send=0.5)
    pat = {'kick': 'x..x..x.x..x..x.', 'snare': '....x.......x...', 'hat': 'xoxoxoxoxoxoxoxo', 'taiko': 'x.......x.......'}
    fill = {'kick': 'x..x..x.x.......', 'snare': '....x...x.x.xxxx', 'taiko': 'x...x...x.x.x...', 'tom_lo': '..........x.x.x.'}
    t.drums(pat, vel=0.85, fill=fill)
    for b in (0, 8, 16, 24):
        t.hit(b * 4, 'crash', 0.6)
    t.melody('brass', 60, 79, 'mid', 0.4, bars=range(4, 32), send=0.35, seed=92)
    return [t]


def boss(name, key, prog, bpm, seed, organ=False):
    t = Track(name, key, 'harmonic', bpm, 32, prog, seed=seed, rt60=1.8, loudness=-15)
    t.arp('stacc', [0, 0, 1, 0, 2, 0, 1, 0, 3, 0, 2, 0, 1, 0, 2, 1], sub=4, octave=3, vel=0.28, pan=-0.25)
    t.bass('ostinato', 1, 0.5, inst='sub')
    if organ:
        t.pad('organ', 3, 0.3, send=0.5, voicing=4)
    else:
        t.pad('strings', 3, 0.18, send=0.4)
    pat = {'kick': 'x...x...x...x.x.', 'snare': '....x.......x...', 'hat': 'x.x.x.x.x.x.x.x.', 'taiko': 'x.....x...x.....'}
    fill = {'kick': 'x...x...x.......', 'snare': '....x...xxxxxxxx', 'taiko': 'x...x...x...x...', 'tom_hi': '........x.x.....', 'tom_lo': '..........x.x.x.'}
    t.drums(pat, vel=0.9, fill=fill)
    t.melody('brass', 60, 79, 'mid', 0.42, bars=range(0, 32), send=0.35, seed=seed + 1)
    # the intensity layer: a choir, the melody an octave up, and more drums
    t.pad('choir', 4, 0.2, send=0.6, tag='layer', voicing=3)
    t.melody('lead', 72, 91, 'fast', 0.26, bars=range(0, 32), send=0.4, seed=seed + 2, tag='layer', pan=0.25)
    layer_drums = {'tom_hi': '..x...x...x...x.', 'tom_lo': 'x...x...x...x...', 'ohat': '..x...x...x...x.'}
    t.drums(layer_drums, vel=0.6, tag='layer', fill_every=0)
    for b in range(0, 32, 4):
        t.hit(b * 4, 'crash', 0.55, tag='layer')
        t.hit(b * 4, 'timpani', 0.5, tag='layer', send=0.4)
    return t


def bosses():
    a = boss('boss_a', 'C', ['Cm', 'Ab', 'Bb', 'G', 'Cm', 'Eb', 'Fm', 'G', 'Ab', 'Bb', 'Cm', 'Cm', 'Fm', 'Ab', 'G', 'G7'], 158, 101)
    b = boss('boss_b', 'A', ['Am', 'F', 'G', 'E', 'Am', 'C', 'Dm', 'E', 'F', 'G', 'Am', 'Am', 'Dm', 'F', 'E', 'E7'], 150, 111)
    f = boss('boss_final', 'D', ['Dm', 'Bb', 'Gm', 'A', 'Dm', 'Bb', 'C', 'A', 'Gm', 'Bb', 'Dm', 'Dm', 'Bb', 'Gm', 'A', 'A7'], 166, 121, organ=True)
    return [a, b, f]


def sanctum():
    prog = ['E', 'F#', 'E', 'D#m', 'C#m', 'F#', 'B', 'E', 'E', 'F#', 'G#m', 'C#m', 'A', 'F#', 'Bsus4', 'E']
    t = Track('sanctum', 'E', 'lydian', 88, 16, prog, seed=131, rt60=3.4, loudness=-19)
    t.pad('choir', 4, 0.18, send=0.8)
    t.arp('bell', [0, 1, 2, 3, 2, 1, 0, 2], sub=2, octave=5, vel=0.14, pan=0.3, send=0.8)
    t.arp('harp', [0, 2, 1, 3], sub=1, octave=3, vel=0.18, pan=-0.3)
    t.bass('long', 2, 0.3)
    t.melody('flute', 71, 88, 'slow', 0.28, bars=range(4, 16), seed=17)
    return [t]


# ---- stings

def sting(name, key, mode, bpm, beats, rt60=2.0, loudness=-16):
    t = Track(name, key, mode, bpm, 1, ['C'], rt60=rt60, loop=False, loudness=loudness)
    t.bars = 0
    t.extra_beats = beats
    return t


def st_achievement():
    t = sting('st_achievement', 'C', 'major', 120, 6, rt60=1.8, loudness=-17)
    for i, m in enumerate([72, 76, 79, 84]):
        t.add(i * 0.25, 0.3, m, 0.4, 'bell', 0.2, 0.5)
        t.add(i * 0.25, 0.25, m - 12, 0.3, 'brass', -0.1, 0.3)
    for m in (60, 64, 67, 72, 76):
        t.add(1.0, 2.5, m, 0.22, 'strings', 0, 0.5)
        t.add(1.0, 1.5, m + 12, 0.12, 'bell', 0.3, 0.7)
    t.add(1.0, 2.0, 36, 0.45, 'bass')
    t.hit(1.0, 'crash', 0.45)
    t.hit(1.0, 'timpani', 0.5)
    return [t]


def st_victory():
    t = sting('st_victory', 'Bb', 'major', 112, 12, rt60=2.2, loudness=-15.5)
    line = [(0, 0.5, 70), (0.5, 0.5, 70), (1, 0.5, 70), (1.5, 1.5, 75), (3, 0.5, 74), (3.5, 0.5, 72), (4, 0.5, 74), (4.5, 3.0, 77)]
    for (s, l, m) in line:
        t.add(s, l, m, 0.45, 'brass', 0.0, 0.35)
        t.add(s, l, m + 12, 0.18, 'lead', 0.3, 0.4)
    for (s, ch) in ((0, 'Bb'), (1.5, 'Eb'), (3, 'F'), (4.5, 'Bb')):
        root, iv = chord(ch)
        for k in iv:
            t.add(s, 1.5 if s < 4.5 else 5, 12 * 5 + root + k, 0.2, 'strings', 0, 0.5)
        t.add(s, 1.5 if s < 4.5 else 4, 12 * 3 + root, 0.45, 'bass')
        t.hit(s, 'timpani', 0.6)
    t.hit(4.5, 'crash', 0.6)
    for i in range(8):
        t.hit(i * 0.5, 'snare', 0.35 + 0.05 * i)
    return [t]


def st_secret():
    t = sting('st_secret', 'C', 'lydian', 96, 7, rt60=3.0, loudness=-18)
    for i, m in enumerate([60, 62, 64, 66, 68, 70, 72, 74, 76, 78, 80, 84]):
        t.add(i * 0.125, 0.5, m, 0.3, 'harp', -0.4 + i * 0.07, 0.6)
    for m in (66, 72, 76, 83):
        t.add(1.5, 3.0, m, 0.18, 'choir', 0, 0.8)
        t.add(1.5, 2.0, m + 12, 0.16, 'bell', 0.3, 0.8)
    return [t]


def st_awaken():
    t = sting('st_awaken', 'D', 'minor', 90, 10, rt60=2.8, loudness=-15)
    for i, ch in enumerate(['Dm', 'Bb', 'C', 'D']):
        root, iv = chord(ch)
        for k in iv:
            t.add(i * 1.5, 1.6 if i < 3 else 5.0, 12 * (4 + (i // 2)) + root + k, 0.16 + 0.05 * i, 'choir', 0, 0.7)
    for i in range(24):
        t.hit(i * 0.25, 'timpani', 0.15 + i * 0.025)
    for m in (50, 57, 62, 66, 69):
        t.add(4.5, 4.0, m, 0.4, 'brass', 0, 0.4)
    t.add(4.5, 4.0, 26, 0.6, 'sub')
    t.hit(4.5, 'crash', 0.7)
    t.hit(4.5, 'taiko', 0.9)
    return [t]


def st_defeat():
    t = sting('st_defeat', 'D', 'minor', 60, 6, rt60=3.0, loudness=-19)
    for (s, ch) in ((0, 'Dm'), (1.5, 'Bb'), (3, 'Gm'), (4.5, 'Asus4')):
        root, iv = chord(ch)
        for k in iv:
            t.add(s, 1.6 if s < 4.5 else 3.0, 12 * 4 + root + k, 0.2, 'strings', 0, 0.6)
        t.add(s, 1.5, 12 * 2 + root, 0.35, 'bass')
    for (s, l, m) in ((0, 1, 74), (1, 0.5, 72), (1.5, 1.5, 70), (3, 1, 69), (4, 0.5, 67), (4.5, 2.5, 69)):
        t.add(s, l, m, 0.3, 'flute', 0.2, 0.6)
    t.hit(0, 'timpani', 0.4)
    return [t]



# ------------------------------------------------------------------ the world beyond the farm (city plan, Phase 8)

def town_day():
    """Farrowgate by day: a market tune, plucked and bright, with a busy shaker."""
    prog = ['D', 'G', 'D', 'A', 'Bm', 'G', ['A', 'A7'], 'D', 'G', 'D', 'Em', 'A', 'D', 'G', ['A', 'A7'], 'D']
    t = Track('town_day', 'D', 'mixolydian', 112, 32, prog, seed=71, rt60=1.4, loudness=-18)
    t.arp('pluck', [0, 2, 1, 2, 0, 2, 1, 3], sub=2, octave=3, vel=0.3, pan=-0.3)
    t.arp('harp', [2, None, 1, None, 0, None, 1, None], sub=2, octave=4, vel=0.14, pan=0.35, bars=range(8, 32))
    t.bass('pastoral', 2, 0.42)
    t.melody('flute', 74, 90, 'mid', 0.32, bars=range(0, 16), pan=0.1, seed=72)
    t.melody('kalimba', 79, 93, 'mid', 0.22, bars=range(16, 32), pan=-0.1, seed=73)
    t.drums({'shaker': 'x.o.x.o.x.o.x.o.', 'kick': 'x.......x...x...', 'rim': '....o.......o.o.'}, vel=0.66, send=0.1)
    return [t]


def town_night():
    """Farrowgate (and the capital) after dark: lamplight and a tavern's warmth, slow keys."""
    prog = ['Am7', 'Dm7', 'G7', 'Cmaj7', 'Fmaj7', 'Dm7', 'E7', 'Am7', 'Am7', 'Dm7', 'G7', 'Cmaj7', 'Fmaj7', 'Bm', 'E7', 'Am']
    t = Track('town_night', 'A', 'minor', 70, 16, prog, seed=81, rt60=2.6, loudness=-21)
    t.pad('pad', 3, 0.18, send=0.6, voicing=4)
    t.arp('keys', [0, 2, 1, 2], sub=1, octave=4, vel=0.2, pan=-0.2)
    t.bass('long', 2, 0.3)
    t.melody('flute', 69, 84, 'slow', 0.24, bars=range(4, 16), pan=0.2, send=0.6, seed=82)
    t.drums({'rim': '........o.......'}, vel=0.35, bars=range(8, 16))
    return [t]


def forest_day():
    """The Northern Forest: harp and flute under the canopy, birdsong high in the branches."""
    prog = ['Em', 'D', 'C', 'D', 'Em', 'Bm', 'C', 'D', 'G', 'D', 'C', 'Em', 'Am', 'C', ['D', 'Dsus4'], 'Em']
    t = Track('forest_day', 'E', 'dorian', 80, 16, prog, seed=91, rt60=2.8, loudness=-20)
    t.pad('strings', 3, 0.14, send=0.6)
    t.arp('harp', [0, 1, 2, 3, 2, 1, None, None], sub=2, octave=4, vel=0.18, pan=-0.25)
    t.bass('long', 2, 0.28)
    t.melody('flute', 71, 88, 'slow', 0.28, bars=range(4, 16), pan=0.15, send=0.6, seed=92)
    # birds: short high trills here and there
    for b in range(16):
        for k in range(2):
            st = b * 4 + t.rng.random() * 4
            base = 96 + int(t.rng.integers(0, 5))
            for j in range(int(t.rng.integers(2, 5))):
                t.add(st + j * 0.09, 0.05, base + (j % 2) * 2, 0.05, 'kalimba', 0.9 * (t.rng.random() * 2 - 1), 0.55)
    return [t]


def capital_day():
    """The Grand Capital: brass and strings over a stately pulse, a fanfare at each turn."""
    prog = ['C', 'F', 'C', 'G', 'Am', 'F', 'D', 'G', 'C', 'F', 'Am', 'Em', 'F', 'D', ['G', 'G7'], 'C']
    t = Track('capital_day', 'C', 'lydian', 92, 32, prog, seed=101, rt60=2.4, loudness=-18)
    t.pad('strings', 3, 0.2, send=0.5)
    t.arp('harp', [0, 1, 2, 1], sub=2, octave=4, vel=0.16, pan=-0.3)
    t.bass('pastoral', 2, 0.4)
    t.melody('brass', 67, 84, 'mid', 0.3, bars=range(0, 16), pan=0.15, seed=102)
    t.melody('flute', 76, 91, 'mid', 0.28, bars=range(16, 32), pan=0.1, seed=103)
    for b in range(0, 32, 4):
        t.hit(b * 4, 'timpani', 0.38, 0, 0.35)
        t.add(b * 4 + 3, 0.5, 84, 0.12, 'bell', 0.35, 0.6)
    t.drums({'snare': '....o.......o...', 'kick': 'x.......x.......'}, vel=0.5, bars=range(8, 32))
    return [t]

PIECES = [title, farm_day, farm_night, explore_shallow, explore_deep, explore_abyss, combat_a, combat_b, elite, bosses, sanctum,
          st_achievement, st_victory, st_secret, st_awaken, st_defeat, town_day, town_night, forest_day, capital_day]


def main():
    want = sys.argv[1] if len(sys.argv) > 1 else ''
    for piece in PIECES:
        for t in piece():
            if want and want not in t.name:
                continue
            if t.layer_parts or any(n[7] == 'layer' for n in t.notes) or any(h[5] == 'layer' for h in t.hits):
                base = t.render(skip_tags={'layer'})
                layer = t.render(only_tags={'layer'})
                base_m, g = t.master(base)
                # the layer gets the same gain, so main + layer is the same balance as written
                layer_m = np.tanh(layer * g * 1.1) / np.tanh(1.1)
                write(t.name, base_m)
                write(t.name + '_layer', layer_m)
            else:
                mix, _ = t.master(t.render())
                write(t.name, mix)


if __name__ == '__main__':
    main()
