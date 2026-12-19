"""MERIDIAN / Hours of Authority. OVERTIME v2 adaptive music & stingers.

Four circular 120 BPM parts share the downbeat and 16-panel harmony of Shift
Register (64 seconds; exactly 2,048,000 frames). The original score is read
only for musical context, never sampled. No external material.

Render from project root with Python 3.10+ and NumPy:
    python ArtSource/Audio/HoursOfAuthority.py

Use --clips Refracted Pursuit ... to render a subset. Default output relative
to this file is Assets/Resources/Meridian Score; --output may override it.

One float32 stereo memory map at a time. Short synth voices, mix and
analysis blocks, block output, no scipy/native FFTs or full-track copies.
"""
import os

# The renderer performs no useful multithreaded work.
for key in ("OMP_NUM_THREADS", "OPENBLAS_NUM_THREADS", "MKL_NUM_THREADS", "NUMEXPR_NUM_THREADS"):
    os.environ[key] = "1"

from pathlib import Path
import argparse
import math
import tempfile
import uuid
import wave

import numpy as np


SR = 32000
SIXTEENTH = .125
BEAT = .5
BAR = 2.
LENGTH = 64.
FRAMES = int(SR * LENGTH)
F32 = np.float32
TAU = F32(2. * math.pi)
BLOCK = 32768
OUT = Path(__file__).resolve().parents[2] / "Assets" / "Resources" / "Meridian Score"
# The original Shift Register registration.
PANELS = (
    (38, (45, 50, 53, 57, 64)), (34, (41, 50, 53, 57, 64)),
    (36, (43, 48, 52, 57, 62)), (33, (45, 50, 52, 55, 60)),
    (38, (45, 48, 53, 57, 64)), (41, (48, 50, 53, 57, 67)),
    (31, (43, 50, 53, 58, 65)), (33, (40, 50, 55, 58, 64)),
    (34, (41, 50, 53, 57, 64)), (36, (43, 48, 52, 55, 62)),
    (38, (45, 48, 53, 57, 65)), (40, (43, 50, 55, 58, 62)),
    (41, (45, 48, 53, 57, 64)), (36, (43, 48, 52, 57, 62)),
    (34, (41, 50, 53, 57, 62)), (33, (40, 50, 52, 55, 62)),
)


def time(length):
    return np.arange(int(round(length * SR)), dtype=F32) / F32(SR)


def f(note):
    return F32(440 * 2 ** ((note - 69) / 12))


def osc(cycles):
    return np.sin(TAU * cycles)


def rise(t):
    return (1. - np.cos(F32(math.pi) * np.clip(t, 0., 1.))) * .5


def envelope(t, attack, release):
    return rise(t / attack) * rise((t[-1] - t) / release)


def pitch(t, start, end, friction):
    return end*t + (start - end) / friction * (1. - np.exp(-friction*t))


def decaying(t, strike_rate, attack=.003, release=.016):
    return np.exp(-strike_rate*t) * envelope(t, attack, release)


def splatter(rng, t, span=4):
    """Original bounded noise, local blur with no scipy/filter startup."""
    z = rng.standard_normal(len(t) + span-1, dtype=F32)
    blur = np.zeros_like(t)
    for j in range(span):
        blur += z[j:j+len(t)]
    return z[span-1:] * .31 + blur * (.69 / math.sqrt(span))


def smear(samples, delay, weight=.20, polarity=1.0):
    """Feed-forward scatter on one short note, not a loop-sized FX buffer."""
    lag = max(1, round(SR * delay))
    if lag >= len(samples):
        return samples
    soft = samples.copy()
    soft[lag:] += samples[:-lag] * F32(weight * polarity)
    return soft


class Room:
    def __init__(self, dest, name, length, stereo=True):
        self.path = dest / (name + ".wav")
        self.name = name
        self.loop = stereo
        self.n = round(length * SR)
        self.channels = 2 if stereo else 1
        scratch = tempfile.TemporaryFile(dir=dest)
        self.scratch = scratch
        scratch.truncate(self.n * self.channels * 4)
        self.frames = np.memmap(scratch, dtype=F32, mode="r+",
                                shape=(self.n, self.channels))
        seed = 0x4D455249 + sum((i+1)*ord(c) for i, c in enumerate(name))
        self.rng = np.random.default_rng(seed)

    def close(self):
        self.frames.flush()
        self.frames._mmap.close()
        self.scratch.close()

    def _mix(self, at, x, gain, pan):
        lo = round(at * SR)
        pos = (pan + 1.) * math.pi * .25
        amp = (gain,) if self.channels == 1 else (gain * math.cos(pos), gain * math.sin(pos))
        if self.loop:
            if len(x)>self.n:
                raise ValueError("voice exceeds the loop period")
            lo %= self.n
            k = min(len(x), self.n-lo)
            for c, a in enumerate(amp):
                self.frames[lo:lo+k, c] += x[:k] * F32(a)
                if k != len(x):
                    self.frames[:len(x)-k, c] += x[k:] * F32(a)
        else:
            start, end = max(0, lo), min(self.n, lo+len(x))
            if end > start:
                self.frames[start:end, 0] += x[start-lo:end-lo] * F32(gain)

    def note(self, at, voice, gain, pan=0.0, air=0.0, rewind=False):
        self._mix(at, voice, gain, pan)
        if air <= 0:
            return
        # Early taps per stereo surface then a longer asymmetric decaying field.
        # Keep tempo-critical transients dry; backwards glass uses lead-in taps.
        for j, (lag, g) in enumerate(((.021,.24),(.054,.20),(.074,.17),(.103,.13),
                                      (.169,.14),(.238,.105),(.373,.104),(.564,.078),
                                      (.759,.052),(1.129,.03),(1.500,.021))):
            offset = lag + .007 * self.rng.uniform(-1., 1.)
            if rewind and j in (1, 2, 4, 6, 8, 10):
                offset *= -1.
            # Slight HF loss for each reflection; any corner repeats phase safely.
            self._mix(at+offset, voice, air*gain*g, (-1)**(j+1) * min(.83, .22+abs(pan)*.62+j*.042))

    def export(self, rms_db, ceiling):
        power = 0.
        for lo in range(0, self.n, BLOCK):
            x = self.frames[lo:lo+BLOCK]
            if not np.all(np.isfinite(x)):
                raise ValueError(f"{self.name}: broken sample")
            power += np.sum(x*x, dtype=np.float64)
        if power <= 0:
            raise ValueError(f"{self.name}: empty mix")
        gain = 10. ** (rms_db/20.) * math.sqrt(self.n*self.channels / power)
        n = 0
        peak = 0.
        energy = 0.
        seam_step = 0.
        derivative_power = 0.
        first = None
        previous = None
        part = self.path.with_suffix(".wav.part")
        try:
            with wave.open(str(part), "wb") as w:
                w.setparams((self.channels, 2, SR, 0, "NONE", "Uncompressed"))
                for lo in range(0, self.n, BLOCK):
                    dry = self.frames[lo:lo+BLOCK]
                    q = F32(ceiling) * np.tanh(dry*F32(gain/ceiling))
                    if not self.loop:
                        t = np.arange(lo, lo+len(q), dtype=F32) / F32(SR)
                        q *= (rise(t/.004) * rise(((self.n-1)/SR-t)/.010))[:, None]
                    dither = self.rng.random(q.shape, dtype=F32) - self.rng.random(q.shape, dtype=F32)
                    pcm = np.rint(q*F32(32768.) + dither).astype("<i2")
                    if not self.loop and lo == 0:
                        pcm[0] = 0
                    if not self.loop and lo + len(q) == self.n:
                        pcm[-1] = 0
                    if first is None:
                        first = q[0].copy()
                    if previous is not None:
                        derivative_power += np.sum((q[0]-previous)**2, dtype=np.float64)
                    delta = np.diff(q, axis=0)
                    derivative_power += np.sum(delta*delta, dtype=np.float64)
                    previous = q[-1].copy()
                    peak = max(peak, float(np.max(np.abs(q))))
                    energy += float(np.sum(q*q, dtype=np.float64))
                    n += len(q)
                    w.writeframesraw(pcm.tobytes())
            if self.loop:
                seam_step = float(np.max(abs(first-previous))) / math.sqrt(derivative_power/(n*self.channels))
                if seam_step > 4.0:
                    raise ValueError(f"{self.name}: suspect seam ({seam_step:.3f} x frame-step RMS)")
            part.replace(self.path)
        finally:
            if part.exists():
                part.unlink()
        print(f"{self.name:19} {n:8} frames  {self.channels}ch  "
              f"peak {20*math.log10(peak):5.1f}  rms {10*math.log10(energy/(n*self.channels)):5.1f} dBFS  "
              f"seam {seam_step:.3f}x", flush=True)


# Glass bank. The opposite motion of the detuned bowed notes is intentional:
# when time is folded, the tail has the bright attack and then opens empty.
def opaline(r, note, length, hardness=.58, backwards=False):
    t = time(length)
    h = f(note)
    p = h*t + .021*osc(4.16*t) + .015*osc(8.46*t)*np.exp(-3*t)
    excite = .31*hardness*np.exp(-13.4*t) + .018
    c = osc(p + excite*osc(2.741*p)) + .47*osc(1.997*p+.116)*np.exp(-4.7*t)
    c += .33*osc(2.765*p+.191)*np.exp(-7.6*t)
    c += .27*osc(4.081*p-.24)*np.exp(-6.4*t)
    c += .26*hardness*osc(6.773*p)*np.exp(-9.6*t)
    c += .124*hardness*osc(8.711*p+.171)*np.exp(-12.*t)
    c += .058*hardness*splatter(r.rng,t,2)*np.exp(-33.*t)
    y = c*decaying(t, 1.54, .0073, min(.24, length*.26))
    return y[::-1] if backwards else y


def choir(r, note, length, alto, vowel=.47):
    t = time(length)
    p = f(note) * t + .022*osc(t*(4.8+alto*.618)+alto*.12)
    q = f(note) * t * (1+.00139*alto) + .033*osc(t*.41-alto*.29)+alto*.12
    move = .5 + .5*osc(.22*t-.3)
    a = osc(p) + .53*osc(q) + (.20 + .08*move)*osc(2.001*q+.18)
    a += (.22+vowel*.12)*osc(3.003*p-.1) + (.07+vowel*.11)*move*osc(4.98*q)
    a += vowel*(.099*osc(7.017*p)+.073*osc(8.99*q))*move
    a += (.051+.054*vowel)*splatter(r.rng,t,18)*(.47+.53*move)
    return np.tanh(a*.76)*envelope(t,min(1.2,length*.25),min(1.62,length*.34))


# Refracted: hold-tension harmonies and a retrograde left in the body of the
# hall. Use stable leading pitches (same pitch class bank as Shift) so when
# original drums disappear, this floats rather than falls through the floor.
REFRACTED = (
    (62,65,64,69), (62,65,64,69), (60,62,64,67), (60,62,55,57),
    (62,65,64,69), (65,69,67,72), (62,65,58,67), (62,64,58,57),
    (62,65,64,69), (62,64,60,67), (62,65,60,69), (62,67,58,64),
    (60,64,65,69), (62,64,57,67), (62,65,58,69), (62,64,55,57),
)


def refraction(r):
    for i, (root, voicing) in enumerate(PANELS):
        start = 4.*i
        registration = (voicing[0]-12, voicing[1], voicing[3], voicing[-1])
        for j, note in enumerate(registration):
            woman = (j-1.45)*.721
            pan = (.0,-.51,.52,-.71)[j]*(-1 if i%4>1 else 1)
            long = 5.62 + j*.11
            breath = choir(r,note,long,woman,(.41,.46,.63,.67)[j])
            when = start-.64+.082*j
            r.note(when,breath,(.083,.115,.079,.058)[j],pan,.63)
        if i in (2,5,9,12):
            wing = choir(r,voicing[2]+12,3.34,-.764,.77)[::-1]
            r.note(start+1.31,wing,.046,.8*(-1)**i,.58,rewind=True)
        # The D–F–E–A inversion activates first rather than duplicating the bed.
        # Bowed notes bloom into their strike at off-beat fractions.
        motif = REFRACTED[i]
        starts = ((.12,.71,1.48,2.66),(.35,1.07,1.77,2.82),
                  (.18,1.23,1.78,3.17),(.19,1.21,1.82,2.83))[i%4]
        for j, (on, note) in enumerate(zip(starts, motif)):
            pan = (-.39,.42,-.25,.11)[j] * (-1 if i%4>1 else 1)
            wavelet = opaline(r,note,.83 if j!=3 else 1.46,.64,backwards=(j%2==0 or j==3))
            delay = -.397 if j in (0, 2) else .0
            peak = (.217,.16,.170,.192)[j]
            r.note(start+on+delay,wavelet,peak,pan,1.24,rewind=j!=1)
            answer = opaline(r,note+12,.31+.12*(j&1),.41,j%2==1)
            r.note(start+on+.137,answer,.054 if i in (0,4,8) else .037,-1.3*pan,.76,rewind=True)
        # A low asymmetric tone feels like held tension without subordinate kick.
        t = time(4.39)
        base = pitch(t, f(root+12)*.992, f(root+12), 2.7)
        contour = .68 + .22*osc(.333*t+.215) + .1*osc(1.11*t)
        pedal = np.tanh(.94*osc(base)+.29*osc(2.006*base+.3))*envelope(t,.71,1.04)*contour
        r.note(start-.211,pedal,.168,0.,.14)


def latch(r, freq, length=.165, hardness=.55):
    t = time(length)
    p = pitch(t, freq*1.067, freq, 64.)
    ring = .72*osc(p)*np.exp(-21*t) + .49*osc(1.481*p)*np.exp(-31*t)
    ring += .36*osc(2.627*p+.108)*np.exp(-51*t) + .32*osc(4.123*p)*np.exp(-71*t)
    ring += .19*osc(6.621*p)*np.exp(-88*t) + hardness*.49*splatter(r.rng,t,4)*np.exp(-93*t)
    return np.tanh(1.2*ring)*envelope(t,.002,.023)


def cog(r, note, length, k=.53):
    t = time(length)
    w = pitch(t, f(note)*1.04, f(note), 52.)
    d = .39*np.exp(-18*t)*osc(2.023*w+.18)
    motor = osc(w + d) + .59*osc(2*w + .72*d)
    motor += .31*osc(w*2.997 + .121*d) + k*.24*osc(3.99*w)*np.exp(-6.9*t)
    motor += .061*splatter(r.rng,t,3)*np.exp(-31*t)
    return np.tanh(1.14*motor) * decaying(t, 8.4, .004, min(.051,length*.24))


def foil(r, length, tight):
    t = time(length)
    beat = osc(2590*t)*np.exp(-61*t) + .59*osc(3849*t)*np.exp(-74*t)
    blade = splatter(r.rng,t,2) - .52*splatter(r.rng,t,7)
    return (.28*beat+.29*blade*np.exp(-tight*t))*envelope(t,.0016,.014)


def intake(r, length, material, backwards=False):
    t = time(length)
    grit = splatter(r.rng,t,12)
    texture = (.18*osc(318*t) + .08*osc(107.1*t) + .34*grit) * osc((.8+3.7*t)*t)**2
    y = texture*envelope(t,min(.17,length*.31),min(.13,length*.26))*np.exp(-material*t)
    return y[::-1] if backwards else y


def pursuit(r):
    # This surface never adds a second 50Hz kick. Relay drums form 5+5+6 cells
    # against the quarter-note transport. Four irregular stress grammars.
    grid = (
        (0,3,5,8,10,13,15), (1,4,7,9,11,14), (0,2,5,7,10,12,15), (0,3,6,8,11,14),
        (0,4,5,9,10,12,15), (2,5,7,8,11,14,15), (0,3,5,8,11,14), (1,3,6,10,13),
    )
    tones = (
        ((0,0,3),(5,2,2),(8,1,3),(12,2,2)),
        ((0,0,4),(6,1,2),(9,2,3),(13,0,2)),
        ((0,0,3),(4,2,2),(6,1,3),(11,2,1),(13,0,2)),
        ((1,0,3),(6,1,2),(8,2,2),(12,2,3)),
    )
    for b in range(32):
        root, chord = PANELS[b//2]
        start = b * BAR
        groove = (b+(b//8)*2)%8
        lift = (.95, 1., .85, 1.06)[b//8]
        cut = b%8==7
        notes = (root+12, chord[0]+12, chord[2]+12)
        for j, (step, n, tiles) in enumerate(tones[groove%4]):
            if cut and j == 3:
                continue
            t = start+step*SIXTEENTH+.009
            r.note(t, cog(r,notes[n],.14+tiles*.073), (.222,.147,.178,.155,.133)[j]*lift,
                   (.025,.37,-.27,.14,-.16)[j], .25)
            if b%4 in (1,2) and j in (1,2):
                r.note(t+.031,cog(r,notes[n]+12,.19,.71),.067*lift,-.33*(-1)**j,.25)
        for j, step in enumerate(grid[groove]):
            if cut and step>12:
                continue
            at = start+step*SIXTEENTH+.003
            peak = .29 if j in (0,3) else .186
            r.note(at,latch(r,221.+j*12.7,.11 if j&1 else .17,.57),peak*lift,
                   (.41 if j%2 else -.23)*(-1)**(b&1),.31)
            if step%4 != 0:
                r.note(at+.016,foil(r,.092,71),.078,.53*(-1)**j,.34)
        for j, step in enumerate((2.,6.5,9.5,14.5)):
            if step>12 and cut:
                continue
            r.note(start+step*SIXTEENTH,foil(r,.14,49),.105 if j%2 else .064,
                   .71*(-1)**j,.45)
        if b in (3, 7, 11, 15, 19, 23, 27, 31):
            r.note(start+1.11,intake(r,.872,2.1,True),.156,-.57,.44,rewind=True)
            r.note(start+1.39,intake(r,.621,3.4,True),.116,.7,.44,rewind=True)
            for j, (step, n) in enumerate(zip((13,14.5,15.5),(2,1,0))):
                r.note(start+step*SIXTEENTH,cog(r,notes[n],.126,.39),
                       .13+j*.048,(-1)**j*.51,.22)


# EX-01 identity: augmented fourth as a short bent pickup; the dead-straight
# perfect fifth and unison land heavily afterwards. First oath on D goes
# D-G#-(A)-D. It transposes with the room's underlying registration.
# An expressive nasal dispatch organ sounds ceremonial, not generic siren.
def herald(r, note, length, strain=.0, bend=.0):
    t = time(length)
    fund = f(note)
    p = pitch(t,f(note+bend),fund,9.6) + (.026+.050*strain)*osc(5.9*t)*rise(t/.24)
    q = (1.0019+.0041*strain)*p + .019*osc(7.31*t+.17)
    high = .47+.44*rise(t/.16)
    reed = osc(p) + .58*osc(q*2.007+.11) + .49*osc(p*3.+.19)
    reed += (.33*osc(4.008*q) + .26*osc(5.016*p) + .193*osc(7.021*q) + .097*osc(9.027*p)) * high
    rad = .17+.21*strain
    reed = np.tanh(reed*.71 + rad*osc(8.97*p)*np.exp(-8.*t))
    breath = splatter(r.rng,t,9) * (.051+.074*strain)
    reed += breath*(.39+.61*osc(2.19*t+.04)**2)
    return smear(reed * decaying(t,.62+.9*strain,min(.092,length*.24),min(.23,length*.33)),
                 .014,.10,-1.0)


def brake(r, length, heavy=.5):
    t = time(length)
    p = pitch(t, 241.+157.*heavy, 91.+29.*heavy, 24.)
    cone = osc(p)+.413*osc(p*2.039)*np.exp(-9.3*t)+.232*osc(p*3.981)*np.exp(-13*t)
    waste = splatter(r.rng,t,5)*(.39+.22*heavy)*np.exp(-11.3*t)
    c = np.tanh((.77*cone+waste)*1.15)
    return c*decaying(t,7.,.0021,.053)


def gong(r, freq, length, force=.44):
    t = time(length)
    p = freq*t
    rings = (.443*osc(1.0*p)+.423*osc(1.508*p+.15))*np.exp(-2.1*t)
    rings += .375*osc(2.408*p+.23)*np.exp(-4.04*t)
    rings += (.342*osc(4.08*p-.183)+.216*osc(5.807*p+.091))*np.exp(-8.0*t)
    rings += (.177*osc(8.33*p)+.181*splatter(r.rng,t,4))*force*np.exp(-15.0*t)
    return rings*envelope(t,.007,min(.26,length*.21))


def oath(r):
    for i, (root, chord) in enumerate(PANELS):
        start = i*4.
        tonic = root+12
        var = (i%4 + i//8)%4
        # Four-phrase call/answer. Give the mechanised boss its own motif in
        # room-scale timing; don't bring phase 3 density in too early.
        if var in (0,2):
            events = ((.007,tonic,1.029,.43,-.34,0.),
                      (1.059,tonic+6,.37,.291,.10,-1.0),
                      (1.428,tonic+7,1.164,.416,.07,-.18),
                      (2.968,tonic,.827,.37,.32,.31))
        else:
            events = ((.026,tonic,.758,.339,.3,-.26),
                      (.799,tonic+6,.27,.237,-.04,-.59),
                      (1.004,tonic+7,.92,.33,-.12,-.33),
                      (2.121,tonic,.882,.368,-.34,.07))
        for j, (at, note, dur, intensity, pan, bend) in enumerate(events):
            syl = herald(r,note,dur,.18+(i//8)*.11,bend)
            r.note(start+at,syl,intensity,pan,.5 if j in (0,3) else .71)
            if j==1:
                key = opaline(r,note+12,.34,.74)
                r.note(start+at-.027,key,.075,-.61*(-1)**var,.63)
            # An organ stop replaces the melodic line's lower octave under bar 2.
            if j in (0,2) and var in (1,3):
                high = herald(r,note+12,dur*.82,.12,-.3)
                r.note(start+at+.055,high,.097,-.8*pan,.84)
        r.note(start+.02,gong(r,float(f(tonic)),1.17,.69),.21,.07*(-1)**i,.38)
        if var in (1,3):
            r.note(start+2.128,gong(r,float(f(tonic+7)),1.56,.83),.158,-.18*(-1)**i,.68)
            r.note(start+3.018,brake(r,.37,.35),.069,.32,.4)
        # Modal countervoice kept behind the reed.
        for j, note in enumerate((chord[1],chord[3])):
            shade = choir(r,note,4.637+(.04+j*.022),(.78-j*1.43),.27)
            r.note(start-.401+j*.032,shade,.082+.022*j,(j*2-1)*.76,.6)


def shutter(r, note, length, bright=.66):
    t = time(length)
    p = pitch(t,f(note)*.975,f(note),39.5)
    theta = (.19+.25*bright)*osc(3.031*p)*np.exp(-14*t) + .05*osc(5.117*p+.121)
    clang = osc(p+theta) + .58*osc(1.994*p-.14*theta)
    clang += .37*osc(3.01*p+theta) + .26*osc(4.014*p)*np.exp(-13*t)
    clang += (.20*osc(6.023*p+theta)+.11*splatter(r.rng,t,7))*bright*np.exp(-10*t)
    return np.tanh(clang*1.06)*decaying(t,4.64,.008,min(.078,length*.27))


def fracture(r):
    rhythm = ((0,3,6,7,9,14),(0,2,5,8,10,13),(0,2,6,7,9,11,15),(1,3,5,8,10,14))
    for b in range(32):
        start = BAR*b
        root, chord = PANELS[b//2]
        tonic = root + 12
        if b%4 in (0,2):
            sequence = ((0,0,5,1.0),(5,6,1,.78),(6,7,4,.998),(13,0,2,.84))
        elif b % 8 != 7:
            sequence = ((1,0,4,.9),(5,6,.82,.67),(6,7,3,.846),(10,0,3,.78))
        else:
            sequence = ((.0,0,3,1.),(4,6,1.25,.77),(5.25,7,2.6,.977),(12,0,3.9,.89))
        for j, (on,n,steps,vel) in enumerate(sequence):
            at = start + on*SIXTEENTH
            # Main voice is recognisably the ceramic reed, driven into a short
            # distorted reply. The mirrored part is quieter and articulated.
            l = max(.151, steps*SIXTEENTH+.031)
            p = (.25,-.27,.07,.29)[j]*(-1)**(b//4)
            reed = herald(r,tonic+n,l,.78+.11*(b//16),-.46 if j==1 else .20)
            r.note(at,reed,.267*vel,p,.502)
            broken = shutter(r,tonic+n+12,.247+.054*(j%2),.69+.22*(j%2))
            r.note(at+.061,broken,.144*vel,-1.34*p,.51)
            if b%8 in (2,4,6) and n in (0,7):
                answer = shutter(r,tonic+n+12,.36,.75)[::-1]
                r.note(at+.289,answer,.064,-.47*(-1)**j,.26,rewind=True)
        for j, step in enumerate(rhythm[b%4]):
            when = start+step*SIXTEENTH + .001
            pn = (.31 if j%2 else -.29)*(-1 if b%2 else 1)
            r.note(when,latch(r,168.+13*j,.155,.57),.195 if j in (0,3) else .119,pn,.25)
            if step%4:
                r.note(when+.046,foil(r,.131,46),.088,-pn*1.8,.67)
        if b%4 in (0,2):
            r.note(start,brake(r,.43,.72),.31,.107*(-1)**b,.23)
            # First half of each phrase sticks; a sharp shifted accent unlocks.
            r.note(start+1.127,brake(r,.49,.46),.193,-.28,.38)
        if b%4==3:
            r.note(start+.697,gong(r,float(f(tonic+12)),1.141,.83),.18,-.38,.75)
            r.note(start+.922,intake(r,1.09,2.25,True),.19,.54,.84,rewind=True)
        if b%8 in (2,6):
            halo = choir(r,chord[-1]+12,2.35,.8,.84)
            r.note(start-.461,halo,.099,.77*(-1)**(b//4),.44)


def fold_time(r):
    # Self-similar split in the middle; short even at repeated inputs.
    for j, (at, n, length) in enumerate(((.011,62,.247),(.087,65,.281),
                                        (.176,64,.352),(.231,69,.429))):
        glyph = opaline(r,n,length,.72,backwards=True)
        r.note(at,glyph,.305-.024*j,air=.47,rewind=True)
        r.note(at+.070,opaline(r,n-12,length*.731,.47),.108,air=.35)
    r.note(.135,intake(r,.431,2.69,True),.202,air=.55,rewind=True)
    r.note(.234,latch(r,531.,.095,.55),.099,air=.12)


def afterimage(r):
    # Amber field: airy doubling, an imprint instead of mechanical latching.
    ghost = .59*choir(r,57,.44,.63,.4) + .36*choir(r,69,.44,-.53,.47)
    r.note(.008,ghost[::-1],.49,air=.55,rewind=True)
    for j, (when,n) in enumerate(((.035,62),(.176,57),(.239,69))):
        lily = opaline(r,n,.29,.29,j%2==1)
        r.note(when,lily,.234-.043*j,air=.76)
    r.note(.011,intake(r,.41,1.74,True),.15,air=.68,rewind=True)


def dilation(r):
    # Open and stretch the existing tune's upper fifth. No detuned playback.
    for j, (at,n,dur) in enumerate(((.0,57,.73),(.071,64,.581),(.18,69,.51))):
        r.note(at,choir(r,n,dur,.66-j*.47,.59),.39-.049*j,air=.69)
        r.note(at+.002,opaline(r,n+12,dur*.51,.43),.111-.017*j,air=.94)
    r.note(.002,brake(r,.31,.11),.119,air=.23)
    r.note(.128,intake(r,.535,2.76),.265,air=.22)


def time_returns(r):
    r.note(.009,latch(r,481.,.088,.43),.209,air=.25)
    for j, (at,n,dur) in enumerate(((.011,57,.26),(.052,64,.36),(.14,62,.35))):
        r.note(at,opaline(r,n,dur,.48),.31-.04*j,air=.71)
    r.note(.14,cog(r,50,.25,.49),.157,air=.2)


def pursuit_phase(r):
    r.note(0,brake(r,.575,.79),.73,air=.31)
    r.note(.043,gong(r,192.,1.219,.94),.51,air=.84)
    # compressed dispatch: D / G# resolving to A / D.
    for j, (at,n,length) in enumerate(((.021,50,.27),(.276,56,.14),
                                       (.392,57,.48),(.838,50,.456))):
        r.note(at,herald(r,n,length,.33,-.41 if j==1 else .112),.568+.05*j,air=.55)
    r.note(.842,latch(r,293.,.211,.66),.41,air=.35)


def overdrive_phase(r):
    r.note(.001,brake(r,.49,.94),.71,air=.23)
    r.note(.129,intake(r,.439,2.1,True),.40,air=.66,rewind=True)
    for j, (at,n,wide) in enumerate(((.002,50,.381),(.411,56,.176),
                                     (.548,57,.672),(.97,50,.706))):
        r.note(at,herald(r,n,wide,.87,-.719 if j==1 else .113),.56-.029*j,air=.51)
        r.note(at+.048,shutter(r,n+12,.269,.79),.212,air=.77)
    r.note(.546,gong(r,177.,1.11,.97),.499,air=.68)
    r.note(.969,brake(r,.55,.65),.469,air=.26)
    for j in range(4):
        r.note(.728+.078*j,latch(r,284.+38*j,.14,.59),.118+j*.025,air=.63)


def reconciled(r):
    # Replace EX-01's dissonant short G# with the bronze F of the title:
    # F/A/E/D open over Dm(add9). No VFX punctuation delaying the final win.
    for j,(at,n,dur) in enumerate(((.000,69,.81),(.244,64,.84),(.422,65,1.02),
                                   (.723,62,1.59),(.844,74,1.37), (1.218,81,1.25))):
        r.note(at,opaline(r,n,dur,.66-.034*j),(.41,.289,.361,.406,.128,.092)[j],air=1.08)
    for j,n in enumerate((38,50,57,53,64)):
        dur = 2.13 - .051*j
        r.note(.533+j*.027,choir(r,n,dur,-1.36+j*.61,.54),
               (.27,.224,.189,.189,.086)[j],air=.84)
    r.note(.725,gong(r,147.,1.64,.43),.214,air=.8)
    r.note(.00,intake(r,.525,2.8,True),.115,air=.38,rewind=True)

STEMS = {
    "Refracted": (64., refraction, -17.65, .72),
    "Pursuit": (64., pursuit, -18.03, .74),
    "ExecutorOath": (64., oath, -18.3, .71),
    "ExecutorFracture": (64., fracture, -18.05, .76),
}
CUES = {
    "FoldTime": (.68, fold_time, -20.8, .63),
    "Afterimage": (.54, afterimage, -21.3, .58),
    "TimeDilation": (.76, dilation, -20.1, .61),
    "TimeReturns": (.52, time_returns, -21.1, .58),
    "PursuitPhase": (1.32, pursuit_phase, -18.8, .73),
    "OverdrivePhase": (1.73, overdrive_phase, -17.95, .78),
    "Reconciled": (2.75, reconciled, -18.7, .73),
}

META = """fileFormatVersion: 2
guid: {guid}
AudioImporter:
  externalObjects: {{}}
  serializedVersion: 8
  defaultSettings:
    serializedVersion: 2
    loadType: {load}
    sampleRateSetting: 0
    sampleRateOverride: 32000
    compressionFormat: {codec}
    quality: {quality}
    conversionMode: 0
    preloadAudioData: 1
  platformSettingOverrides: {{}}
  forceToMono: 0
  normalize: 0
  loadInBackground: 0
  ambisonic: 0
  3D: 0
  userData:
  assetBundleName:
  assetBundleVariant:
"""


def importer(path, loop):
    meta = Path(str(path) + ".meta")
    if not meta.exists():
        guid = uuid.uuid5(uuid.NAMESPACE_URL, "urn:overtime:hours-of-authority:"+path.stem)
        # Keep the 32k frame clock. Vorbis Compressed In Memory for 64s
        # stereo layers, short uncompressed PCM for attack-critical SFX.
        y = META.format(guid=guid.hex,load=int(loop),codec=int(loop),quality=".67" if loop else "1")
        meta.write_text(y, encoding="ascii", newline="\n")


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--output", type=Path, default=OUT)
    ap.add_argument("--clips", nargs="+", choices=list(STEMS)+list(CUES))
    args = ap.parse_args()
    args.output.mkdir(parents=True,exist_ok=True)
    for name in (args.clips or list(STEMS) + list(CUES)):
        loop = name in STEMS
        length, compose, rms, ceiling = (STEMS if loop else CUES)[name]
        r = Room(args.output, name, length, loop)
        try:
            compose(r)
            r.export(rms, ceiling)
            importer(r.path, loop)
        finally:
            r.close()


if __name__ == "__main__":
    main()
