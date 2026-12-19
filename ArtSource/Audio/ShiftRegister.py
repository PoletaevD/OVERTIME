"""OVERTIME • Shift Register — procedural score & instrument bank.

Render from the project root using Python 3.10+, NumPy and SciPy:
    python ArtSource/Audio/ShiftRegister.py

No samples, plug-ins or external audio files.  All pitch, rhythm and
instrument data are here.  The 64 s bed and drive and the 16 s EX-01 overlay
start together at 120 BPM. Use the same sample rate for all three loops.
Keep their clocks running together; change intensity by changing gain.
"""
from pathlib import Path
import wave

import numpy as np
from scipy import signal


OUT = Path(__file__).resolve().parents[2] / "Assets" / "Resources" / "Meridian Score"
SR = 32000
TAU = np.pi * 2.0
BEAT = 0.5
BAR = 4 * BEAT
LENGTH = 32 * BAR
FRAMES = round(LENGTH * SR)
SEED = 20261215
RNG = np.random.default_rng(SEED)


def tline(seconds):
    return np.arange(round(seconds * SR), dtype=np.float64) / SR


def hz(note):
    return 440 * 2 ** ((note - 69) / 12)


def sine(cycles):
    return np.sin(TAU * cycles)


def ramp(x):
    return 0.5 - 0.5 * np.cos(np.pi * np.clip(x, 0, 1))


def window(t, attack=.005, release=.01):
    return ramp(t / attack) * ramp((t[-1] - t) / release)


def decay(t, speed, attack=.005, release=.015):
    return np.exp(-speed * t) * window(t, attack, release)


def normalized(a):
    return a / max(1e-10, np.mean(a * a) ** .5)


def filter_signal(x, freq, kind, order=2, cyclic=False):
    sections = signal.butter(order, freq, kind, fs=SR, output="sos")
    if cyclic:  # prime the IIR from the previous period, never from silence
        return signal.sosfilt(sections, np.concatenate((x[-SR:], x)), axis=0)[SR:]
    return signal.sosfilt(sections, x, axis=0)


def noise(t, low, high, order=2):
    return normalized(filter_signal(RNG.normal(size=len(t)), (low, high), "bandpass", order))


def glide(t, start, end, rate):
    """Phase in cycles: exponential pitch drop, no phase reset."""
    return end * t + (start - end) / rate * (1 - np.exp(-rate * t))


def partials(t, f, modes):
    return sum(gain * sine(t * f * ratio) * np.exp(-rate * t)
               for ratio, gain, rate in modes)


def put(track, start, sound, gain=1.0, pan=0.0):
    """Equal-power placement with circular tails for loops, clipped for one-shots."""
    ix = round(start * SR)
    if track.ndim == 1:
        lo, hi = max(0, -ix), min(len(track) - ix, len(sound))
        if hi > lo:
            track[ix+lo:ix+hi] += sound[lo:hi] * gain
        return
    ix %= len(track)
    pan_angle = (pan + 1) * np.pi / 4
    pair = sound[:, None] * (gain * np.array([np.cos(pan_angle), np.sin(pan_angle)]))
    size = min(len(pair), len(track) - ix)
    track[ix:ix+size] += pair[:size]
    if size < len(pair):
        track[:len(pair)-size] += pair[size:]


def room(x, rt, direct=.0):
    """Invented atrium: asymmetric slap/diffused field, darker at the far wall."""
    t = tline(rt * 1.27)
    # Approximate -60 dB decay, with progressively shorter high-frequency tails.
    diffuse = noise(t, 175, 3200) * np.exp(-6.9 * t / rt)
    diffuse += .48 * noise(t, 2100, 7500) * np.exp(-13.8 * t / rt)
    diffuse *= ramp((t - .028) / .088)
    ir = diffuse / np.linalg.norm(diffuse)
    for lag, g in ((.018, .23), (.047, -.21), (.065, .13), (.094, .14)):
        ir[int((lag + RNG.uniform(-.003, .003)) * SR)] += g
    ir[0] = direct
    y = signal.fftconvolve(x, ir)
    if len(x) >= 16 * SR:  # fold the end of the reverb back across bar zero
        y[:len(ir)-1] += y[len(x):]
    return y[:len(x)]


def chamber(dry, decay_sec, wet, echo):
    diffuse = np.column_stack([room(dry[:, c] + .22 * dry[:, 1-c], decay_sec) for c in (0, 1)])
    answer = np.zeros_like(dry)
    rolled = filter_signal(dry, (300, 3900), "bandpass", cyclic=True)
    for n in (1, 2, 3):
        rolled = np.roll(rolled[:, ::-1], round(.375 * SR), axis=0)
        answer += rolled * (.46 ** (n - 1))
    return dry + echo * answer + wet * diffuse


def save(name, samples, rms_db, max_peak, loop=False):
    # DC removal and gentle master saturation. A natural loop must never be
    # zero-padded or faded at the splice: the reverb is already periodic.
    x = filter_signal(samples, 28 if loop else 41, "highpass", cyclic=loop)
    x = filter_signal(x, 12200, "lowpass", cyclic=loop)
    gain = 10 ** (rms_db / 20) / np.mean(x*x) ** .5
    x = max_peak * np.tanh(x * gain / max_peak)
    if not loop:
        x *= window(tline(len(x) / SR), .005, .006)
    # TPDF dither before reducing a floating-point master to 16-bit PCM.
    dither = RNG.random(x.shape) - RNG.random(x.shape)
    pcm = np.rint(32768 * x + dither).astype("<i2")
    if not loop:
        pcm[0] = pcm[-1] = 0
    if not np.all(np.isfinite(x)) or np.max(np.abs(x)) >= 1:
        raise ValueError(f"{name}: invalid samples")
    if loop:
        if len(x) not in (FRAMES, FRAMES // 4):
            raise ValueError(f"{name}: non-integral loop")
        # No outlying click at the seam compared with the playing signal.
        if np.max(abs(x[-1] - x[0])) > 3. * np.std(np.diff(x, axis=0)):
            raise ValueError(f"{name}: non-periodic splice")
    with wave.open(str(OUT / (name + ".wav")), "wb") as w:
        w.setparams((x.ndim, 2, SR, 0, "NONE", "not compressed"))
        w.writeframes(pcm.tobytes())
    print(f"{name:12} {len(x)/SR:7.3f}s  peak {20*np.log10(abs(x).max()):6.2f}  "
          f"RMS {10*np.log10(np.mean(x*x)):6.2f} dBFS", flush=True)


# --- Ivory mallets, foil, bearing and latch resonators ---------------------

def tine(note, duration, tint=.60, damp=1., soft=False):
    """A struck glass reed. A bent partial and a transient excite a quiet tine."""
    t = tline(duration)
    f = hz(note)
    p = f * t + .024 * sine(4.17*t) * np.minimum(1, t)
    # Low FM index after the first few ms keeps the key's sustain intelligible.
    p += (.15 * tint * np.exp(-11*t) + .018 * np.exp(-2*t)) * sine(f*2.005*t)
    a = sine(p) + .26 * sine(2*p + .19) * np.exp(-2.2*t)
    a += tint * partials(t, f, ((2.76, .27, 4.2), (4.11, .26, 6.8),
                                 (5.38, .11, 12.), (7.55, .07, 16.)))
    a += .024 * tint * noise(t, 1000, 5400) * np.exp(-87*t)
    return a * decay(t, 1.63 * damp, .012 if soft else .0026, min(.11, duration*.29))


def stamp(power=1.0, hardness=1.0):
    t = tline(.115)
    blade = partials(t, 521 * hardness, ((1., .38, 76), (1.55, .49, 104),
                                           (3.15, .34, 128), (5.07, .19, 170)))
    body = sine(glide(t, 355*hardness, 135*hardness, 100)) * np.exp(-63*t)
    dust = noise(t, 1100, 7900) * .49 * np.exp(-151*t)
    return (blade + power * body + dust) * window(t, .00095, .015)


def piston(note, duration=.41):
    t = tline(duration)
    f = hz(note)
    p = glide(t, 3.8*f, f, 43)
    v = sine(p) + .32 * sine(2.02*p) + .10 * sine(p*4) * np.exp(-23*t)
    return np.tanh(1.3*v) * decay(t, 12, .002)


def iris(duration, reverse=False):
    t = tline(duration)
    x = .68 * noise(t, 740, 3300) + .39 * noise(t, 3800, 8900)
    x = x * np.exp(-7 * t / duration) * window(t, .009, .01)
    return x[::-1] if reverse else x



def glass_halo(note, duration):
    """Breath off resonating power rails, following the top voice."""
    t = tline(duration)
    f = hz(note+12)
    ph = t*f + .061*sine(3.43*t)
    a = sine(ph) + .66*sine(2.013*ph) + .41*sine(3.034*ph)
    a += .62*noise(t, f*.86, f*1.1) + .41*noise(t, 2300, 6700)
    return a * window(t, 1.15, 1.64) * (.78+.22*sine(t*.64))


def spark(f):
    """Dry steel tap, muted block at the return stop."""
    t = tline(.108)
    p = partials(t, f, ((1, .61, 53), (1.636, .42, 69), (2.409, .24, 97),
                         (3.034, .16, 104), (4.173, .13, 135)))
    tex = .33*noise(t, 650, 5400)*np.exp(-61*t)
    return (p + tex) * window(t, .0011, .018)


def presence(x, strength, side):
    high = filter_signal(x, 850, "highpass", cyclic=True)
    broad = filter_signal(x, 300, "highpass", cyclic=True)
    return x + strength * high + side * (broad - broad[:, ::-1]) * .5


def one_shots():
    x = np.zeros(round(.105*SR))
    put(x, .000, stamp(.64, 1.38), .71)
    put(x, .013, stamp(.38, 1.07), .33)
    put(x, .003, tine(76, .096, .29, 19), .25)
    save("Select", x, -18.3, .67)

    x = np.zeros(round(.48*SR))
    put(x, .000, stamp(.84, .89), .82)
    put(x, .022, stamp(.61, 1.32), .38)
    put(x, .004, piston(42, .24), .6)
    put(x, .026, tine(64, .27, .33, 5), .33)
    put(x, .091, tine(69, .37, .4, 3.1), .36)
    put(x, .093, tine(50, .32, .6, 4), .31)
    save("Commit", x + .21 * room(x, .47), -17.3, .78)

    x = np.zeros(round(1.65*SR))
    put(x, .000, stamp(1., .62), .55)
    put(x, .056, piston(36), .7)
    put(x, .013, iris(.48), .135)
    for offset, note, vel in ((.002, 69, .39), (.191, 64, .32), (.280, 65, .31),
                              (.474, 62, .39), (.477, 50, .29), (.483, 57, .17)):
        put(x, offset, tine(note, 1.14, .7, 1.45), vel)
    put(x, .486, stamp(.59, .93), .32)
    save("Arrival", x + .28 * room(x, .94), -19.3, .77)

    # A two-part call, then a short ratchet. The onset alone is identifying:
    # timing and threat perception don't depend on hearing the second call.
    x = np.zeros(round(.64*SR))
    for j, base in enumerate((.000, .224)):
        t = tline(.212)
        p = glide(t, 563+j*119, 617+j*132, 31)
        ring = np.tanh(1.73*sine(p+.12*sine(p*2.01)) + .59*sine(1.414*p) + .33*sine(2.03*p))
        env = window(t, .004, .062) * (.82 + .18*sine(t*28)) * np.exp(-2.7*t)
        put(x, base, ring * env, .58)
        put(x, base, spark(815+139*j), .58)
        put(x, base+.012, piston(46+j*3, .16), .33)
    for j in range(3):
        put(x, .437+j*.042, spark(1200+125*j), .29-j*.06)
    save("Tripwire", x + .15 * room(x, .55), -18.7, .8)

    x = np.zeros(round(.52 * SR))
    t = tline(.51)
    p = glide(t, 2290, 264, 31)
    thwip = sine(p+.20*sine(p*.81)) * decay(t, 16, .00075)
    put(x, 0, thwip, .35)
    put(x, .003, piston(39), .91)
    put(x, 0, stamp(1.04, .56), .79)
    put(x, 0, iris(.35), .52)
    put(x, .006, noise(t, 95, 550) * decay(t, 10.1), .33)
    for j in range(12):
        put(x, .023+j*.028+RNG.uniform(0, .017), iris(.078), .16*np.exp(-j*.17))
    save("Arc", x + .17 * room(x, .51), -16.8, .83)

    x = np.zeros(round(1.95 * SR))
    put(x, .0, piston(33, .71), 1.1)
    put(x, .0, stamp(1.29, .75), .79)
    put(x, .04, iris(.55, True), .28)
    for j in range(4):
        put(x, .095 + .12*j, stamp(.76, 1.15-.08*j), .65-.065*j)
    for offset, pitch, amp in ((.016, 45, .54), (.026, 52, .31), (.557, 38, .79),
                               (.564, 45, .39), (.569, 50, .34), (.584, 51, .12)):
        t = tline(.54 if offset < .55 else 1.30)
        p = glide(t, hz(pitch+.67), hz(pitch), 7.5)
        fm = .3*np.exp(-2.7*t) * sine(p*2.0)
        choir = np.tanh(1.3*sine(p+fm) + .56*sine(2.005*p) + .13*sine(3.018*p))
        put(x, offset, choir * decay(t, 1.6, .059, .21), amp)
    put(x, .565, iris(.9), .23)
    alarm = tline(1.37)
    phase = glide(alarm, 282., 294., 2.4)
    chorus = sine(phase+.125*sine(2.013*phase)) + .62*sine(1.503*phase) + .29*sine(2.014*phase)
    put(x, .57, chorus * decay(alarm, 1.85, .12, .29), .47)
    put(x, .565, piston(38, .8), .94)
    put(x, .565, stamp(.55, .67), .63)
    save("Escalation", x + .26 * room(x, 1.98), -17.1, .84)

    x = np.zeros(round(1.45*SR))
    put(x, .00, stamp(.8, 1.26), .52)
    put(x, .02, iris(.24, True), .089)
    put(x, .249, piston(45), .52)
    for i, (start, note, g) in enumerate(((.000, 62, .32), (.095, 65, .33),
                                          (.170, 64, .24), (.258, 69, .39),
                                          (.263, 57, .22), (.272, 50, .32),
                                          (.428, 81, .087))):
        put(x, start, tine(note, 1.01, .84, 1.44), g)
    save("Certified", x + .33 * room(x, 1.16), -19.6, .81)


# --- Form ----------------------------------------------------------------
# A catalogue of 2-bar panels. Each is a bass and a hand-voiced, rootless
# five-note registration for the porcelain choir. A pedal D dissolves into
# the first inversion; the last suspended A resolves only at the loop point.
PANELS = (
    (38, (45, 50, 53, 57, 64)),   # 01 Dm(add9)
    (34, (41, 50, 53, 57, 64)),   # 03 Bbmaj7(#11)
    (36, (43, 48, 52, 57, 62)),   # 05 C6/9
    (33, (45, 50, 52, 55, 60)),   # 07 A7sus4, no third
    (38, (45, 48, 53, 57, 64)),   # 09 Dm9
    (41, (48, 50, 53, 57, 67)),   # 11 F6/9
    (31, (43, 50, 53, 58, 65)),   # 13 Gm7
    (33, (40, 50, 55, 58, 64)),   # 15 A7sus(b9)
    (34, (41, 50, 53, 57, 64)),   # 17 Bbmaj7(#11)
    (36, (43, 48, 52, 55, 62)),   # 19 Cadd9
    (38, (45, 48, 53, 57, 65)),   # 21 Dm7
    (40, (43, 50, 55, 58, 62)),   # 23 Em7(b5)
    (41, (45, 48, 53, 57, 64)),   # 25 Fmaj7
    (36, (43, 48, 52, 57, 62)),   # 27 C6/9
    (34, (41, 50, 53, 57, 62)),   # 29 Bbmaj7
    (33, (40, 50, 52, 55, 62)),   # 31 A7sus4
)

# A E F D = the clearance stamp. Its exact retrograde D F E A (the reward)
# occupies the second half of the 32-bar phrase. Beat offsets permit rests.
CHIMES = (
    [(0.,69,1), (1.5,64,.69), (2.,65,.82), (3.5,62,.94), (6.75,57,.45)],
    [(.0,62,.70), (2.5,69,.67), (3.5,64,.57), (5.,65,.65)],
    [(.5,67,.87), (1.5,64,.68), (2.,62,.72), (4.5,60,.61), (6.,55,.58)],
    [(.0,57,.82), (1.5,60,.63), (4.,62,.71), (5.5,64,.69)],
    [(.0,69,1), (1.5,64,.7), (2.,65,.85), (3.5,62,.84), (5.5,60,.61), (6.5,57,.52)],
    [(.0,65,.77), (1.,69,.58), (2.5,72,.72), (5.,69,.66), (6.5,67,.51)],
    [(.0,62,.77), (1.5,58,.65), (2.5,57,.68), (3.,55,.71), (5.,62,.57)],
    [(.0,64,.71), (3.,62,.7), (4.5,58,.60), (5.,57,.69)],
    [(.0,62,1), (1.5,65,.74), (2.,64,.68), (3.5,69,.82)],
    [(.0,67,.68), (2.5,62,.57), (3.,60,.68), (5.5,64,.7), (6.25,67,.58)],
    [(.0,69,.82), (1.5,72,.54), (2.5,69,.71), (4.5,65,.67), (6.,62,.62)],
    [(.0,67,.66), (3.5,62,.79), (5.5,64,.64)],
    [(.0,69,.92), (1.5,64,.74), (2.,65,.82), (3.5,60,.79), (6.0,57,.45)],
    [(.0,67,.79), (1.5,62,.67), (2.,64,.7), (3.5,60,.71), (6.5,55,.54)],
    [(.0,65,.84), (1.5,62,.77), (2.5,58,.67), (4.5,57,.69)],
    [(.0,52,.70), (2.,55,.58), (3.,62,.65), (5.,61,.61)],
)


def voice(note, duration, pos, beat_shift):
    """Slowly beating asymmetric brass/strings, a bit of foil in the breath."""
    t = tline(duration)
    f = hz(note)
    p = t*f + .063*sine(t*.36+beat_shift) + .029*sine(t*4.12+pos*.31)
    q = t*f*(1+.0024*pos) + .073*sine(t*.52+pos*.6)
    brass = sine(p) + .66*sine(q + .34)
    # The upper overtone enters later than the fundamental, as if opening blinds.
    open_tone = .61-.39*np.cos(TAU*(t/duration + beat_shift*.1))
    brass += .46*sine(q*2.002+.16) * open_tone + .19*sine(p*3-.08)
    brass += (.16*sine(q*4.007) + .08*sine(p*5.017)) * open_tone**2
    airy = noise(t, f*.86, 2.73*f, 2) * .045
    return (brass + airy) * window(t, .84, 1.26) * (.93 + .07*sine(.39*t+pos*.1))


def weight(note):
    t = tline(4.565)
    f = hz(note)
    p = f*t + .018*sine(t*3.2)
    warm = sine(p) + .26*sine(2*p) + .24*sine(3*p) * np.exp(-.6*t)
    return np.tanh(warm) * window(t, .164, .66) * (.88 + .12 * sine(t*.47))


def relay(note, duration, tilt):
    t = tline(duration)
    p = hz(note)*t
    x = sine(p + .17*sine(p*3.01) * np.exp(-18*t))
    x += .41*sine(2*p+.08) + .18*sine(4*p) * np.exp(-15*t)
    x += .09 * noise(t, 600, 3200) * np.exp(-89*t)
    return x * decay(t, tilt, .005, .051)


def sigh(duration, base):
    t = tline(duration)
    c = sine(glide(t, base*1.14, base, 1.7))
    c += .5*sine(glide(t, base*2.23, base*2.003, 1.34))
    c += .25*noise(t, 360, 1850)
    return (c * window(t, .081, duration*.49) * np.exp(-1.3*t))[::-1]


def shift():
    chord = np.zeros((FRAMES, 2))
    leads = np.zeros_like(chord)
    pulse = np.zeros_like(chord)
    lows = np.zeros_like(chord)
    for i, (root, voicing) in enumerate(PANELS):
        bar = 4.*i
        intensity = (.86, .98, 1.07, .96)[i//4]
        put(lows, bar-.052, weight(root), .345 * intensity)
        for k, note in enumerate(voicing):
            pan = (.12, -.46, .52, -.65, .71)[k] * (-1 if i%2 else 1)
            g = (.16, .15, .137, .118, .080)[k] * intensity
            put(chord, bar-.39+.041*k, voice(note, 5.26, pan*1.37, i*.12), g, pan)
        put(chord, bar-.22, glass_halo(voicing[-1], 4.94), .020, .62*(-1)**i)
        put(chord, bar+.71, glass_halo(voicing[-2], 3.49), .013, -.76*(-1)**i)
        # Longer-than-bar tails and offset rises make doors open before the beat.
        if i in (0, 4, 8, 12):
            put(chord, bar-1.42, sigh(1.47, hz(voicing[1])), .195, -.54)
            put(chord, bar-.876, sigh(.992, hz(voicing[-1])), .095, .52)
        if i % 2:
            put(leads, bar-1.1, tine(CHIMES[i][0][1], 1.13, .59, 1.9, True)[::-1], .126, -.51)
        for k, (on, n, v) in enumerate(CHIMES[i]):
            when = bar + on*BEAT + (.004 if not k else RNG.uniform(-.009, .008))
            pos = (.055, -.12, .14, -.04, .23, -.28)[k] * (-1 if i%3==0 else 1)
            put(leads, when, tine(n, 2.17, 1.03, 1.29), .285*v, pos)
            put(leads, when+.012, tine(n-12, 1.67, .27, 1.48, True), .15*v, -.34*pos)
            if i in (4, 5, 8, 10, 12, 14) and k in (0, 3):
                put(leads, when+.021, tine(n+12, 1.20, .58, 1.1), .056*v, .53)
        # Quiet cam-wheel ostinato follows the chord in a 3+3+2 grouping.
        sequence = (0, 3, 6, 8, 11, 14) if i % 2 == 0 else (0, 3, 6, 9, 12, 14)
        if i in (7, 15):
            sequence = sequence[:3]
        for j, slot in enumerate(sequence):
            n = voicing[(0, 2, 1, 0, 3, 1)[j]]
            amount = (.103, .077, .081, .11, .073, .082)[j] * intensity
            put(pulse, bar+.25*slot+.006, relay(n, .44, 8.5), amount, (-1)**j*.28)
            if i in (5, 6, 9, 10, 12, 13):
                put(pulse, bar+.25*slot+.126, relay(n+12, .26, 13), .04, (-1)**(j+1)*.52)
        # Tiny relay dust and the click of two different sides of the escapement.
        for j in (0, 1, 2, 3):
            when = bar + j + .015
            put(pulse, when, stamp(.23, .95 if j%2 else 1.17), .069, .33*(-1)**j)
            put(pulse, when+.033, stamp(.21, 1.39), .026, .62*(-1)**j)
            put(pulse, when+.23, iris(.135), .022, -.67*(-1)**j)
        if i % 4 == 3:
            put(pulse, bar+2.25, iris(1.75, True), .065, -.45)
    # Leave space for the combat layer with a very shallow beat-synchronous dip.
    t = np.arange(FRAMES)/SR
    duck = .94 - .06*np.cos(TAU*t/BEAT)
    hall = chamber(chord, 3.6, .32, .03)
    base = lows + hall + chamber(leads, 2.75, .39, .24) + chamber(pulse, .97, .16, .13)
    return presence(base * duck[:, None], .46, .10)


# --- Overtime stem --------------------------------------------------------
# Four banks of 16th-note gate patterns. The downbeat and the clock never move
# but bars 7, 15, 23 and 31 pull the last half back by a sixteenth, then reset.
KICKS = (
    (0, 6, 8, 11), (0, 3, 7, 10, 14), (0, 6, 10, 13), (0, 3, 8, 11, 14),
    (0, 3, 6, 8, 11), (0, 5, 8, 10, 14), (0, 3, 7, 10), (0, 6, 8, 11, 15),
)
# (step, octave above bass, duration in sixteenths, velocity)
GATES = (
    ((0,0,2,.97),(3,1,1,.71),(5,0,1,.78),(6,0,2,.94),(9,1,1,.74),(11,0,2,.96),(14,0,1,.72)),
    ((0,0,3,1.),(4,1,1,.62),(6,0,1,.71),(7,0,2,.92),(10,0,2,.88),(13,1,1,.61),(14,0,2,.83)),
    ((0,0,3,1.),(3,0,1,.69),(5,1,1,.76),(6,0,3,.94),(10,0,2,.89),(13,0,1,.79),(15,1,1,.72)),
    ((0,0,2,1.),(3,0,3,.93),(6,1,1,.62),(8,0,2,.99),(11,0,2,.84),(14,1,2,.79)),
)


def rotor(note, duration, bite, offset):
    """Folded bass with a plucked filter contour; fundamental stays centered."""
    t = tline(duration)
    p = hz(note)*t
    phase = p + .063*(1-np.exp(-39*t))
    q = phase * (1.004 + offset * .002)
    env = (.24 + .76*np.exp(-14*t))*bite
    v = .81*sine(phase) + .29*sine(q*1.001)
    for k in range(2, 14):
        harmonic = phase if k % 2 else q
        gain = (.87 if k%2 else .67) / k**.84
        v += gain * sine(harmonic * k) * (.21+env)**(k*.23)
    v = np.tanh(v * 1.46) + .096*sine(phase*3)
    return v * (.61 + .39*np.exp(-5.3*t)) * window(t, .003, min(.037, duration*.34))


def strike():
    t = tline(.372)
    p = glide(t, 171, 49.2, 52)
    pulse = sine(p+.12*(1-np.exp(-280*t))) + .24*sine(2*p) * np.exp(-13*t)
    head = .37*sine(glide(t, 943, 150, 88)) * np.exp(-114*t)
    grain = .19 * noise(t, 1350, 7800) * np.exp(-183*t)
    return np.tanh(pulse * 1.79 + head + grain) * decay(t, 9.1, .0011, .035)


def platen(ghost):
    t = tline(.285)
    # A paper cutter's spring and three staggered sheets, not a broadband shot.
    p = glide(t, 306, 179 if not ghost else 225, 75)
    v = sine(p) + .4*sine(p*1.57) + .35*sine(p*2.35)
    body = v * decay(t, 23.8, .0017)
    layers = np.zeros_like(t)
    for lag in (.001, .009, .021):
        ix = int(lag * SR)
        g = .22 if lag < .02 else .39
        shape = decay(t[ix:]-lag, 71 if lag < .02 else 20, .0012)
        layers[ix:] += g * noise(t[ix:], 820, 6600) * shape
    grit = noise(t, 290, 1450) * decay(t, 19.3, .003)
    return np.tanh(.94 * body + layers + .32 * grit)


def hat(opened=False):
    t = tline(.235 if opened else .095)
    grit = noise(t, 5800, 11900, 3)
    ticks = partials(t, RNG.uniform(3920, 4070), ((1,.19,26),(1.377,.19,44),(2.106,.12,59)))
    return (grit*.56 + ticks) * decay(t, 21 if opened else 58, .0011)


def vane(note):
    t = tline(.41)
    p = hz(note)*t
    buzz = sine(p+.11*sine(2*p)*np.exp(-14*t)) + .65*sine(2.011*p)
    buzz += .38*sine(3.018*p) + .24*sine(4.005*p)
    return np.tanh(.88*buzz) * decay(t, 8.3, .011, .046)


def overrun():
    rhythm = np.zeros((FRAMES, 2))
    kick = np.zeros_like(rhythm)
    bass = np.zeros_like(rhythm)
    synth = np.zeros_like(rhythm)
    duck = np.zeros(FRAMES)
    pressure = .83*decay(tline(.24), 12, .002)
    beat = strike()
    for b in range(32):
        root, voicing = PANELS[b//2]
        t0 = b*BAR
        line = b%8
        level = (.91, 1.0, .94, 1.03)[b//8]
        order = (line + (b//8)*2) % 8
        kicks = KICKS[order] if line != 7 else (0, 3, 6, 11)
        for k, step in enumerate(kicks):
            velocity = 1 if k==0 else (.84 if step%2 else .93)
            at = t0+.125*step
            put(kick, at, beat, .92 * velocity)
            j = round(at*SR)
            end = min(j+len(pressure), FRAMES)
            duck[j:end] = np.maximum(duck[j:end], pressure[:end-j])
            if j+len(pressure) > FRAMES:
                duck[:j+len(pressure)-FRAMES] = np.maximum(duck[:j+len(pressure)-FRAMES], pressure[FRAMES-j:])
        for step in (4, 12):
            when = t0 + .125*step + .002
            put(rhythm, when, platen(False), .54 if step==4 else .56, .036)
            put(rhythm, when+.012, stamp(.47, .71), .20, -.23)
        if b%2:
            for step in ((10, 13, 14.5, 15) if line==7 else (3, 11, 15)):
                put(rhythm, t0+.125*step, platen(True), .095 if line!=7 else .11+(step-10)*.027, -.24)
        for step in range(16):
            if step%2 and (line in (0, 2) or step in (1, 5, 9, 13)):
                continue
            if line==7 and step>=13:
                continue
            when = t0 + .125*step + (.006 if step%2 else .001) + RNG.uniform(-.001, .001)
            opened = step in (6, 14) and b%2==0
            gain = .151 if step%4==2 else (.097 if not step%2 else .074)
            put(rhythm, when, hat(opened), gain*RNG.uniform(.89, 1.06), (-1)**(step//2)*.34)
            if step in (2, 6, 10, 14):
                put(rhythm, when+.019, stamp(.37, 1.45), .107, .37*(-1)**(step//4))
        for step, octave, units, velocity in GATES[order%4]:
            if step>11 and line==7:
                continue
            note = root + 12*octave
            when = t0+.125*step
            sound = rotor(note, .125*units+.009, (.8, .98, .87, 1.05)[b//8], RNG.random())
            put(bass, when, sound, .48*level*velocity)
        # One brass gate pushes up against the bass, the next is already a reflection.
        offsets = ((3, 10, 14), (2, 8), (3, 9, 12), (5, 11))[order%4]
        for j, step in enumerate(offsets):
            if line==7 and step>=12:
                continue
            when = t0+.125*step
            n = voicing[(1, 2, 0)[j]]
            pan = .27*(-1)**(j+b)
            put(synth, when+.001, vane(n), .235*level, pan*1.27)
            put(synth, when+.013, vane(voicing[3]), .16*level, -pan*1.63)
        # Segmented arpeggio with an occasional skipped tooth.
        seq = (1, 0, 1, 3, 2, 1, 0, 3) if b//8 in (0, 3) else (1, 2, 3, 1, 0, 1, 2, 3)
        for j, degree in enumerate(seq):
            if j in (0, 4) and line in (0, 1, 4, 5):
                continue
            if line==7 and j>4:
                continue
            note = voicing[degree]+12
            when = t0+.25*j+.121
            put(synth, when, relay(note, .183, 15), .143*level, (-1)**j*.55)
            if b//8 in (1, 3) and j in (1, 2, 5):
                put(synth, when+.069, relay(note+12, .12, 22), .076*level, -.45*(-1)**j)
        if line == 7:
            # Preparatory intake and three letterpress hits; no silence across a crossfade.
            put(synth, t0+.88, iris(1.115, True), .185, -.34)
            put(synth, t0+1.15, sigh(.85, hz(voicing[2])), .132, .48)
            for k, (step, note) in enumerate(((13, 45), (14, 43), (15, 38))):
                put(rhythm, t0+step*.125, piston(note, .18), .36+k*.09, -.31+k*.28)
        if not line:
            put(rhythm, t0, iris(.90), .14, .21)
    # No transport/volume interpolation is baked across the bar seam.
    bussed = chamber(synth, 1.27, .21, .19)
    drums = chamber(rhythm, .67, .14, .04)
    return presence(.91*kick + drums + (1.-duck[:, None]) * (bass+bussed), .12, .59)



def clutch(note, duration, tilt):
    """High drive, hollow register: edge harmonics without another bass line."""
    t = tline(duration)
    p = hz(note) * t
    growl = .078 * sine(3.008*p) + .038 * sine(1.47*p+.1)
    fm = (growl + .12 * sine(5.019*p)) * np.exp(-tilt*t)
    cell = sine(p+fm) + .71*sine(2.004*p+fm) + .43*sine(3*p+fm)
    cell += .21*sine(4.012*p)*np.exp(-12*t) + .09*noise(t, 780, 3700)
    return filter_signal(np.tanh(cell * 1.4) * decay(t, 6.7, .003, .035), 125., "highpass")


def lockdown():
    """EX-01: an 8-bar rotor. No chord changes; D/A suspended across all 4 panels."""
    n = 8*round(BAR*SR)
    gearbox = np.zeros((n, 2))
    brass = np.zeros_like(gearbox)
    stampede = np.zeros_like(gearbox)
    teeth = (0, 3, 6, 8, 11, 14)
    for bar in range(8):
        start = bar*BAR
        power = (.84, .89, .93, .93, 1., 1., 1., .9)[bar]
        # Frame clamps: answered by the other cheek of the press 1/32 later.
        for j, k in enumerate(teeth):
            if bar == 7 and k>9:
                continue
            at = start + .125*k
            pan = (.24 if j%2 else -.24)*(-1)**bar
            put(gearbox, at, spark(510+j*41), .33, pan)
            put(gearbox, at+.031, spark(814+j*57), .21, -pan*1.6)
            put(gearbox, at+.010, platen(True), .13, -pan)
            if j in (0, 2, 3):
                put(stampede, at, piston(46 if j==2 else 43, .22), .19)
        # Interleaved mechanical ghost steps and ceramic ratchet. The backbeat
        # of Overrun acts as the second hit of each pair.
        for step in (2, 10, 13.5, 15.5):
            if step>11 and (bar in (0, 4, 7)):
                continue
            at = start + step*.125
            put(gearbox, at, platen(True), .29 if step<11 else .195, .13*(-1)**bar)
            put(gearbox, at+.011, hat(), .18, -.56*(-1)**bar)
        for k in range(16):
            if k%4==0 or (bar==7 and k>10) or (bar%2 and k%4==3):
                continue
            when = start + k*.125 + (.063 if k%4==3 else .003)
            put(gearbox, when, hat(), .118 if k%2 else .183, .39*(-1)**k)
        # Damped, bowed drive teeth in a suspended fifth above the sub.
        sequence = (38, 45, 50, 45, 38, 50, 45, 38)
        for j, step in enumerate(((0, 2, 5, 7, 8, 10, 13, 15),
                                  (0, 2, 3, 6, 7, 10, 12, 14))[bar%2]):
            if bar==7 and step>=9:
                continue
            note = sequence[(j+bar)%len(sequence)]
            paired = j%3==0
            put(brass, start+.125*step, clutch(note, .213 if paired else .124, 9.5),
                (.34 if paired else .241)*power, -.14 if paired else .15)
            if bar in (2, 3, 5, 6):
                put(brass, start+.125*step+.019, clutch(note+12, .153, 16), .13, (-1)**j*.47)
        if bar in (0, 4):
            t = tline(1.72)
            p = glide(t, 137., hz(50), 6.2)
            v = np.tanh(.98*sine(p+.22*sine(2.009*p)) + .65*sine(1.503*p))
            put(brass, start+.009, v*decay(t, 2.45, .087, .4), .31)
            put(gearbox, start, iris(1.15), .22, -.23)
        if bar in (3, 7):
            for j in range(6):
                put(gearbox, start+1.5+j*.0625, spark(601+j*52), .14+j*.039, -.46+j*.14)
            put(brass, start+1.01, sigh(.97, hz(50)), .24, .26)
    # Downbeat belongs to the lower stem; make room in its own register.
    tick = np.arange(n) % round(.5*SR) / SR
    rotor_pump = (1-.48*np.exp(-tick*12)*window(tick, .002, .02))
    y = chamber(brass, 1.15, .175, .063) * rotor_pump[:, None]
    y += chamber(gearbox, .72, .15, .028) + stampede
    return filter_signal(y, 88, "highpass", cyclic=True)


def main():
    RNG.bit_generator.state = np.random.default_rng(SEED).bit_generator.state
    OUT.mkdir(exist_ok=True, parents=True)
    one_shots()
    save("Shift", shift(), -17.85, .78, True)
    save("Overrun", overrun(), -16.8, .84, True)
    save("Lockdown", lockdown(), -20.25, .77, True)


if __name__ == "__main__":
    main()
