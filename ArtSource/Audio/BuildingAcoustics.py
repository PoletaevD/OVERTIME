"""Meridian building acoustics (procedural, no external recordings).

Render with Python/NumPy. All loop beds are circular incl. reflections.
Runtime assets are mono; transients are PCM, loops are Vorbis on disk and decompressed on load for reverse playback.
"""
import os

for key in ("OPENBLAS_NUM_THREADS", "OMP_NUM_THREADS", "MKL_NUM_THREADS", "NUMEXPR_NUM_THREADS"):
    os.environ[key] = "1"

import argparse
from pathlib import Path
import math
import uuid
import wave
import numpy as np


RATE = 32000
TWO_PI = np.float32(math.tau)
OUT = Path(__file__).resolve().parents[2] / "Assets" / "Resources" / "Meridian Spatial"
F32 = np.float32


def clock(length):
    return np.arange(round(length * RATE), dtype=F32) / RATE


def sine(cycles):
    return np.sin(TWO_PI * cycles)


def fade(x):
    return .5 - .5*np.cos(np.float32(math.pi)*np.clip(x,0.,1.))


def env(t, rise, tail):
    return fade(t/rise)*fade((t[-1]-t)/tail)


def db(n):
    return 10**(n/20)


def put(a, x, at, level=1., loop=False):
    first = round(at * RATE)
    if loop:
        first %= len(a)
        size = min(len(x), len(a)-first)
        a[first:first+size] += x[:size]*level
        if size!=len(x):
            a[:len(x)-size] += x[size:]*level
    else:
        lo, hi = max(0, first), min(len(a), first+len(x))
        if hi>lo:
            a[lo:hi] += x[lo-first:hi-first]*level


def bands(rng, n, low, high, slope=3):
    """Periodised textured air with gently rolled shoulders, no filter startup."""
    f = np.fft.rfftfreq(n, 1/RATE)
    h = (1/(1+(low/np.maximum(f,.001))**(2*slope)) *
         1/(1+(f/high)**(2*slope)))**.5
    k = (rng.standard_normal(len(f)) + 1j*rng.standard_normal(len(f))) * h
    k[0] = 0.
    k[-1] = k[-1].real
    x = np.fft.irfft(k, n).astype(F32)
    return x / max(float(np.std(x)),1e-10)


def freq(t, hz):
    """Nearest integer-cycle phase for a loop clock."""
    n = round(hz * (len(t)/RATE))
    return t*(n*RATE/len(t))


def sweep(t, first, last, rate):
    return last*t + (first-last)/rate * (1.-np.exp(-rate*t))


def diffuse(rng, x, length, low, high, early, circular):
    """Room response: discrete first returns, then tinted receding scatter."""
    t = clock(length)
    noise = bands(rng,len(t),low,high)
    h = noise * np.exp(-6.19*t/length) * fade((t-.012)/.072)
    h /= max(float(np.linalg.norm(h)),1e-9)
    for lag, g in early:
        h[round(lag*RATE)] += g
    target = len(x) if circular else 1 << (len(x)+len(h)-2).bit_length()
    if circular and len(h)>target:
        raise ValueError("room response exceeds loop")
    return np.fft.irfft(np.fft.rfft(x,n=target)*np.fft.rfft(h,n=target),n=target)[:len(x)].astype(F32)


def sound_chip(rng, hz, length, glass, hard):
    t = clock(length)
    p = sweep(t,hz*(1.025+.10*hard),hz,59.)
    if glass:
        modes = ((1.,1.,13),(1.603,.64,23),(2.093,.61,33),(3.112,.41,58),(4.713,.21,83))
        hiss = bands(rng,len(t),1900,11400)*np.exp(-80*t)*.20
    else:
        modes = ((1.,.94,15),(1.38,.57,25),(2.117,.52,39),(3.006,.32,66),(5.23,.26,83))
        hiss = bands(rng,len(t),220,5200)*np.exp(-55*t)*.30
    ring = sum(sine(p*f)*g*np.exp(-r*t) for f,g,r in modes) + hiss
    return np.tanh(ring*(.84+.51*hard))*env(t,.00113,min(.035,length*.2))


def crack(rng, glass):
    t = clock(.49 if glass else .56)
    x = np.zeros_like(t)
    # First impulse plus irregularly spaced concentric cracks.
    for i, at in enumerate((0,.012,.027,.059,.095,.134,.211) if glass else (0,.021,.036,.073,.128,.202,.274)):
        base = rng.uniform(830,1770) if glass else rng.uniform(145,441)
        g = (.99,.69,.74,.62,.48,.41,.26)[i]
        chip = sound_chip(rng,base,.121+i*.013,glass,g)
        put(x,chip,at,g)
        if i<4 and glass:
            put(x,sound_chip(rng,base*1.72,.071,True,.54),at+.008,.36*g)
    if not glass:
        concussion = sine(sweep(t,133,56,36))*np.exp(-15.9*t) + .57*sine(2*sweep(t,156,62,47))*np.exp(-26*t)
        powder = bands(rng,len(t),210,2700) * np.exp(-8.8*t)*.51
        x += (.63*concussion + powder) * env(t,.002,.06)
    else:
        paper = bands(rng,len(t),1650,10800) * (np.exp(-24.4*t)+.18*np.exp(-5.2*t))
        x += .43*paper*env(t,.0012,.04)
    return x+.20*diffuse(rng,x,.40,200 if not glass else 380, 4180,((.016,.26),(.057,.2),(.111,.16)),False)


def skitter(rng, glass):
    t = clock(.68 if glass else .87)
    x = np.zeros_like(t)
    for i, at in enumerate((.000,.041,.086,.139,.184,.236,.319,.394,.477,.527) if glass else (.000,.073,.118,.165,.22,.295,.408,.530,.644,.716)):
        base = rng.uniform(978,2380) if glass else rng.uniform(156,388)
        put(x,sound_chip(rng,base,.117 if glass else .153,glass,.72),at,(1-.062*i)**2)
    if not glass:
        x += .23*bands(rng,len(t),180,3950)*(np.exp(-11*t)+.12*np.exp(-2.31*t))*env(t,.0022,.074)
    return x+.33*diffuse(rng,x,.53,240,2900,((.022,.24),(.078,.19),(.107,.13)),False)


def gather(rng, glass):
    t = clock(.57 if glass else .62)
    shape = fade(t/.36)*fade((t[-1]-t)/.084)
    opening = (760 if glass else 161) + 52.*t
    drive = sine(t*opening + .039*sine(t*11.7))
    drive += .38*sine(t*opening*2.013) + .22*sine(t*opening*3.071)
    x = .33*drive*shape + .28*bands(rng,len(t),780 if glass else 130,4200 if glass else 1750)*shape
    grains = (0,.069,.14,.23,.33,.41)
    for j, at in enumerate(grains):
        row = sound_chip(rng,(1080 if glass else 205)*(1+.13*j),.125,glass,.49)[::-1]
        put(x,row,at,.13+.06*j)
    return x+.24*diffuse(rng,x,.49,260,2950,((.027,.2),(.066,.17),(.134,.13)),False)


def close(rng, glass):
    t = clock(.31 if glass else .38)
    p = sweep(t, 487 if glass else 173, 362 if glass else 129, 22)
    y = (sine(p) + .44*sine(p*2.005))*np.exp(-18.5*t)
    y += .49 * sine(p*1.498)*np.exp(-23*t)
    if glass:
        y += .25*sine(p*3.133)*np.exp(-33*t)
    else:
        y += .31*sine(sweep(t,147,87,28))*np.exp(-27*t)
    x = .37*y*env(t,.002,.064)
    put(x,sound_chip(rng,441.6 if glass else 197,.105,glass,.82),.009,.61)
    return x+.26*diffuse(rng,x,.32,210,3100,((.024,.2),(.062,.16),(.103,.13)),False)


def plenum(rng):
    t = clock(8.)
    cycle = t/8.
    bias = .65+.19*sine(cycle+.11)+.09*sine(3*cycle+.31)+.03*sine(7*cycle+.06)
    air = .30*bands(rng,len(t),145,630) + .11*bands(rng,len(t),430,1720)
    # Fan vane motor only intermittently pokes through the draft.
    blade = (.54+.46*sine(2*cycle+.18)**2)*sine(freq(t,103.0)+.057*sine(cycle))
    return bias*(air+.24*blade + .10*sine(freq(t,206.13)+.03*sine(3*cycle)))


def shaft(rng):
    t = clock(10.)
    c = t/10.
    mantle = .50+.30*sine(c+ .11) +.12*sine(3*c+.614)
    air = .272*bands(rng,len(t),82,421)+.11*bands(rng,len(t),324,1040)
    ring = sine(freq(t,69.3)+.09*sine(c))* (.14+.10*sine(c+.38)**2)
    ring += .080*sine(freq(t,141.9)+.083*sine(2*c+.23))
    x = mantle*(air+ring)
    g = sound_chip(rng,126,.66,False,.21)
    put(x,g,2.1,.10,True)
    put(x,g,7.36,.063,True)
    return x+.29*diffuse(rng,x,1.9,120,680,((.075,.26),(.181,.17),(.27,.12)),True)


def relay(rng):
    t = clock(8.)
    c = t/8.
    spring = .19*sine(freq(t,133.8)+.072*sine(3*c)) + .07*sine(freq(t,309.92)+.14*sine(c))
    air = bands(rng,len(t),172,1170)*.087
    x = (spring+air)*(.58+.33*sine(c+.13)+.06*sine(4*c+.09))
    for j, (at, k) in enumerate(((.30,1.),(.52,.72),(3.84,.87),(4.13,.37),(6.09,.57))):
        put(x,sound_chip(rng,227+j*17,.22,False,.29),at,k*.256,True)
    return x+.24*diffuse(rng,x,.87,210,1500,((.037,.25),(.097,.15),(.18,.16)),True)


def tram_motor(rng):
    t = clock(9.6)
    c = t/9.6
    surge = .74+.16*sine(2*c+.13)+.084*sine(5*c+.3)
    p = freq(t,87.7) + .093*sine(3*c) + .038*sine(7*c)
    lows = .46*sine(p) + .20*sine(p*2+.17) + .078*sine(p*3-.19)
    ceramic = .064*sine(freq(t,489.3)+.073*sine(2*c-.11))*(.56+.44*sine(4*c)**2)
    hiss = (.28*bands(rng,len(t),96,419) + .087*bands(rng,len(t),646,1900)) * surge
    x = lows*surge + hiss + ceramic
    for j in range(12):
        at = j*.8+.007+(.016 if j%3==1 else 0)
        t2 = clock(.175)
        p2 = sweep(t2,198+j*.7,86+j*.6,26.)
        hit = (sine(p2) + .34*sine(2.07*p2+.12))*np.exp(-23*t2)
        hit += bands(rng,len(t2),230,2400)*.49*np.exp(-31*t2)
        hit *= env(t2,.0038,.024)
        put(x,hit,at,.40 if j%3 else .53,True)
        put(x,hit,at+.136,.25 if j%2 else .32,True)
    return x


def tram_hall(rng, x):
    # The window is a low-pass portal; geometry carries distant early slap and a
    # diffuse tail even when the rolling stock itself falls out of view.
    returns = diffuse(rng,x,2.53,79,1030,((.079,.36),(.157,.22),(.271,.16),(.358,.13)),True)
    h = np.fft.rfftfreq(len(returns),1/RATE)
    return np.fft.irfft(np.fft.rfft(returns)/(1.+(h/848.)**2), n=len(returns)).astype(F32)



SOUNDS = (
    ("Optical Rupture",   lambda r: crack(r,True),       -17.9,.85,False),
    ("Enamel Rupture",    lambda r: crack(r,False),      -17.8,.85,False),
    ("Optical Skitter",   lambda r: skitter(r,True),     -21.2,.72,False),
    ("Enamel Skitter",    lambda r: skitter(r,False),    -20.3,.73,False),
    ("Optical Gather",    lambda r: gather(r,True),      -23.8,.67,False),
    ("Enamel Gather",     lambda r: gather(r,False),     -23.4,.61,False),
    ("Optical Seal",      lambda r: close(r,True),       -20.5,.67,False),
    ("Enamel Seal",       lambda r: close(r,False),      -20.0,.73,False),
    ("Plenum Drift",     plenum,                       -19.0,.72,True),
    ("Shaft Pressure",   shaft,                        -18.3,.74,True),
    ("Servo Rhythm",     relay,                        -19.1,.71,True),
    ("Tram Motor",       tram_motor,                   -16.8,.81,True),
    ("Tram Gallery",     lambda r: tram_hall(r,tram_motor(np.random.default_rng(make_seed("Tram Motor")))),
                                                        -19.1,.76,True),
)


def make_seed(label):
    return sum((i+209)*ord(c) for i,c in enumerate(label))+0x4d4552


def emit(data, file, rms, ceiling, loop, rng):
    n = len(data)
    # Remove DC and low rumble, then reduce outliers without squashing the tail.
    spec = np.fft.rfft(data)
    freq = np.fft.rfftfreq(len(data),1/RATE)
    hp = 1./np.sqrt(1.+(30./np.maximum(freq,.001))**4)
    lp = 1./np.sqrt(1.+(12100./np.maximum(freq,.001))**-8)
    data = np.fft.irfft(spec*hp*lp,n=n).astype(F32)
    gain = db(rms)/np.sqrt(np.mean(data*data,dtype=np.float64))
    shaped = ceiling*np.tanh(data*(gain/ceiling))
    if not loop:
        shaped *= env(np.arange(n,dtype=F32)/RATE,.002,.023)
    q = np.rint(shaped*32768. + rng.random(n,dtype=F32)-rng.random(n,dtype=F32)).astype("<i2")
    step = float(abs(shaped[0]-shaped[-1])/np.sqrt(np.mean(np.diff(shaped)**2)))
    if loop and step>=3:
        raise ValueError(f"{file.stem} exceeded loop seam confidence: {step:.3f}")
    if not loop:
        q[0]=q[-1]=0
    with wave.open(str(file),"wb") as w:
        w.setparams((1,2,RATE,0,"NONE","Uncompressed"))
        w.writeframes(q.tobytes())
    meta = file.with_suffix(".wav.meta")
    if not meta.exists():
        guid = uuid.uuid5(uuid.NAMESPACE_URL, "urn:overtime:meridian-spatial:"+file.stem)
        meta.write_text(f"""fileFormatVersion: 2
guid: {guid.hex}
AudioImporter:
  externalObjects: {{}}
  serializedVersion: 8
  defaultSettings:
    serializedVersion: 2
    loadType: 0
    sampleRateSetting: 0
    sampleRateOverride: 32000
    compressionFormat: {int(loop)}
    quality: .66
    conversionMode: 0
    preloadAudioData: 1
  platformSettingOverrides: {{}}
  forceToMono: 0
  normalize: 0
  loadInBackground: 0
  ambisonic: 0
  3D: 1
  userData:
  assetBundleName:
  assetBundleVariant:
""",encoding="ascii",newline="\n")
    print(f"{file.stem:19} {n:6}  peak {20*math.log10(np.max(abs(shaped))):5.1f} "
          f"RMS {10*math.log10(np.mean(shaped**2)):5.1f} seam {step:.3f}x",flush=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--out",type=Path,default=OUT)
    args = parser.parse_args()
    args.out.mkdir(parents=True,exist_ok=True)
    for name, make, rms, ceiling, loop in SOUNDS:
        rng = np.random.default_rng(make_seed(name))
        emit(make(rng),args.out/(name+".wav"),rms,ceiling,loop,rng)


if __name__=="__main__":
    main()
