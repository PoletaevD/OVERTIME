"""OVERTIME: Pulse Foundry, original stylized discharges and movement foley.
Generate into a staging tree, never directly onto the project:
  python ArtSource/Audio/PulseFoundry.py --source-project <existing checkout> --out <staging>
Requires Python 3.10 and NumPy. No external samples or impulse responses.
The source project is only read to match the duration of a synced player charge
and assemble a comparison reel. Existing .meta files are deliberately not written.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import wave
from pathlib import Path

import numpy as np


RATE = 48000
BANK = Path("Assets/Resources/Meridian Audio")
LEGACY = Path("Assets/Art/Weapons")
EXECUTOR = Path("Assets/Art/Security Route/Executor/Audio")
FAMILIES = (
    "Directive", "Compliance", "Termination", "Deadline", "Micromanagement",
    "Restructuring", "ChainOfCommand", "Severance", "Overtime",
)
SURFACES = ("Ceramic", "Metal", "Glass", "Magnet")
GAITS = ("Walk", "Sprint", "Land", "Jump")

def time(seconds):
    return np.arange(round(seconds * RATE), dtype=np.float64) / RATE

def seed(label):
    return int.from_bytes(hashlib.blake2s(label.encode("utf-8"), digest_size=8).digest(), "little")

def rng_for(label):
    return np.random.default_rng(seed(label))

def filter_band(y, low, high):
    size = 1 << (len(y)*2).bit_length()
    f = np.fft.rfftfreq(size,1/RATE)
    f2 = f*f
    eq = f2/(f2+low*low)
    if high is not None:
        eq *= high*high/(f2+high*high)
    return np.fft.irfft(np.fft.rfft(y,n=size) * eq**1.5,n=size)[:len(y)]

def noise(rng, t, low, high):
    wave_data = filter_band(rng.standard_normal(len(t)),low,high)
    return wave_data / max(0.1, np.std(wave_data))

def env(t, rise, decay):
    return np.clip(t / rise, 0, 1)**1.4 * np.exp(-t / decay)

def sweep(t, start, end, speed, phase=0):
    # Analytic frequency glide, not an instantaneous frequency plugged into sin().
    return np.sin(2 * np.pi * (end * t + (start - end) * speed * (1 - np.exp(-t / speed))) + phase)

def burst(rng, t, lo, hi, rise, decay, amt=1):
    return amt * np.tanh(.75 * noise(rng, t, lo, hi)) * env(t, rise, decay)

def ring(t, rng, freqs, decay, amt=1, attack=.0014):
    phases = rng.uniform(-np.pi, np.pi, len(freqs))
    out = sum(np.sin(2 * np.pi * hz * t + phase) * (.59**i) * np.exp(-(.35 * i) * t / decay)
              for i, (hz, phase) in enumerate(zip(freqs, phases)))
    # Inharmonic chassis/tile modes cannot sound like equal-tempered notes.
    return out * amt * env(t, attack, decay)

def at(out, layer, delay, gain=1):
    base = round(delay * RATE)
    n = min(len(out) - base, len(layer))
    if n > 0:
        out[base:base+n] += gain * layer[:n]

def bounce_room(y, rng, tail, width=1.):
    """Sparse early reflections, then decorrelated short flutter. Keep the shot dry near the ear."""
    used = min(len(y), round(.054 * RATE))
    dry = y[:used].copy()
    low = filter_band(dry,180,4450)
    for i, (d, g) in enumerate(((.017, .118), (.029, -.071), (.043, .057), (.067, .038), (.097, -.026), (.126, .018))):
        at(y, low, (d + rng.uniform(-.003, .003)) * width, g * tail)
    return y

def chassis(y, rng, moment, size=1., color=1.):
    t = time(.065)
    bolt = burst(rng, t, 520 * color, 3400 * color, .0006, .004, .75)
    bolt += ring(t, rng, [510*color, 1093*color, 2427*color], .013, .42)
    at(y, bolt, moment, size)

def pulse(name, variant):
    rng = rng_for("Pulse/" + name + str(variant))
    specs = {
        # length, crack band, valve body frequency and damping, joint tick, room
        "Directive":        (.407, 1800, 7300, 184, .024, .031, .85),
        "Compliance":       (.483, 1170, 5400, 146, .032, .046, .82),
        "Termination":      (.648,  650, 4000, 107, .058, .068, 1.15),
        "Deadline":         (.729, 1000, 6480,  90, .061, .104, 1.17),
        "Micromanagement":  (.216, 2050, 7900, 228, .015, .014, .53),
        "Restructuring":    (.622,  700, 5120, 124, .045, .050, 1.04),
        "ChainOfCommand":   (.625, 1350, 7200, 155, .039, .035, .92),
        "Severance":        (.603, 1840, 7830, 178, .027, .027, .92),
        "Overtime":         (.794, 1260, 6300,  98, .048, .042, 1.22),
    }
    length, lo, hi, body, decay, joint, reflections = specs[name]
    t = time(length)
    drift = rng.uniform(.94, 1.06)
    body *= drift
    j = rng.uniform(.92, 1.08)
    x = burst(rng, t, lo * drift, hi * drift, .00065, .006, .50)
    x += burst(rng, t, 230, 1600, .0022, .024 + decay*.19, .43)
    x += sweep(t, body * 1.79, body * .73, decay*.53) * env(t, .0032, decay) * .47
    x += ring(t, rng, (body*2.08, body*4.77, body*7.31), decay*.67, .21)
    chassis(x, rng, joint*j, .42, body/150)
    if name == "Directive":
        # Palm-sized ceramic slap followed by a bright return-latch.
        at(x, burst(rng, t, 1900, 5800, .001, .007, .26), .009 * j)
        chassis(x, rng, .075*j, .16, 1.38)
    elif name == "Compliance":
        # Smooth standardized pulse: recoil brake gas and a flat shroud tick.
        at(x, burst(rng, t, 800, 4800, .006, .023, .28), .019*j)
        at(x, burst(rng, t, 920, 1800, .0027, .016, .33), .009*j)
    elif name == "Termination":
        # Several pressure fronts, not several full-volume transients.
        for delay, gain in ((.006, .25), (.012, .21), (.021, .19), (.028, .17)):
            at(x, burst(rng, t, 350, 3600, .0018, .019, gain), delay*j)
        at(x, sweep(t, 123*drift, 65*drift, .046)*env(t,.011,.078), .013,.46)
        at(x, burst(rng, t, 640, 3100, .012, .063, .26), .047*j)
    elif name == "Deadline":
        # A low chamber slam with a plasma reed tearing down in two registers.
        slip = sweep(t, 1550*drift, 278*drift, .032)
        cross = sweep(t, 2148*drift, 493*drift, .047)
        arc = np.tanh(3.2*(.49*slip+.51*cross))*env(t,.0018,.055)
        at(x, arc * (.62 + .38 * noise(rng,t,145,680)), .005, .42)
        at(x, burst(rng,t, 560, 3400, .017, .089, .25), .008)
        at(x, sweep(t, 93*drift, 56, .059)*env(t,.005,.075), .016, .35)
    elif name == "Micromanagement":
        # Compact electric pulse with clipped pawl return. No auto-fire bass stack.
        x *= .87
        at(x, burst(rng, t, 1780, 6500, .0011, .0037, .37), .006*j)
        ripple = np.maximum(0, sweep(t, 145*drift, 69*drift, .015))**2
        at(x, burst(rng,t, 650, 4590, .002, .025,.57)*ripple, .012)
    elif name == "Restructuring":
        # Pressurized orb rotation: squelchy mid-band, one interrupted flutter.
        chirp = .65 * sweep(t, 499*drift, 186*drift, .033) + .42*sweep(t, 880*drift, 389*drift, .049)
        air = burst(rng,t, 390, 3200, .007, .07, .42)
        at(x,np.tanh(1.7*chirp)*(.55+np.abs(air))*env(t,.004,.066), .01*j, .41)
        at(x, burst(rng,t, 790, 3930,.004,.026,.26),.068*j)
    elif name == "ChainOfCommand":
        # A busbar kick with three correlated, sand-edged off-axis replies.
        for d, hz, gain in ((.009, 1150, .38), (.026, 1568, .29), (.054, 891, .22)):
            metallic = ring(t, rng, (hz*drift, hz*1.713*drift, hz*2.913*drift), .020, .45)
            grain = burst(rng, t, 550, 5250,.0009,.019,.78)
            at(x, metallic* (.55+.45*np.abs(grain)) + grain * .29, d*j, gain)
    elif name == "Severance":
        # Knife-like profile: stressed edge chirp, not a held sci-fi laser note.
        mud = noise(rng,t, 510, 6100)
        slit = sweep(t, 2030*drift, 581*drift, .016) * .34 + .52 * mud
        side = sweep(t, 1277*drift, 420*drift, .019) * .36 + .42 * noise(rng,t,670,5300)
        at(x, np.tanh(slit)*env(t,.0017,.041), .003,.59)
        at(x, np.tanh(side)*env(t,.004,.033), .021*j,.51)
    elif name == "Overtime":
        # One report, then a short reversed memory of it folding down behind it.
        q = time(.093)
        grit = burst(rng,q, 440, 3730, .006, .033, .57)
        chamber = sweep(q, 232*drift, 106*drift, .028) * env(q,.003,.032)
        ghost = (grit + chamber*.54)[::-1] * np.sin(np.pi * q / .093)**.6
        at(x, ghost, .039*j,.44)
        at(x, burst(rng,t, 240, 1910,.002,.055,.34), .103*j)
    x = weapon_weight(x, name, rng, drift, j)
    return weapon_space(bounce_room(x, rng, reflections),name,rng,drift)

def rail(rng, length, center, travel, rough):
    """Traveling contact band: a flexing rail rubs over discrete ridges."""
    t=time(length)
    p=t/max(length,1/RATE)
    ribbon=np.sin(np.pi * np.minimum(p,.999))**.81
    driven = (
        sweep(t,center*travel,center*.73,.027) +
        .73*sweep(t,center*.43,center*.72,.041) +
        .49*sweep(t,center*1.72,center*1.33,.012)
    )
    grain=noise(rng,t,max(140,center*.31),min(8300,center*3.1))
    wool=noise(rng,t,170,2100)
    # Partly excite a moving formant, rather than a clean, buzzy pitch bend.
    y=np.tanh(.51*driven + .84*grain)*ribbon*(.54+.34*np.tanh(wool))
    y += .22 * burst(rng,t,240,2400,.019,.066)
    for i in range(6):
        d=(.058+.14*i + rng.uniform(-.027,.028))*length
        tap = burst(rng,t,center*.63,min(7900,center*4.3),.0014,.004,.15*rough)
        tap += ring(t,rng,(center*1.08,center*2.15,center*3.44),.0075,.11*rough)
        at(y,tap,d,1-.085*i)
    return y

def weapon_weight(y, name, rng, drift, j):
    t = np.arange(len(y))/RATE
    # Firing pressure and mechanism are separate. A player can hear the type of
    # charge leave the barrel before the mechanism completes its return.
    # (weight, rasp center, slew, starting offset, duration, rail scale, early-air)
    colors = {
        "Directive":       (.41, 1540,1.63,.028,.107,.52,.19),
        "Compliance":      (.49, 1030,1.86,.023,.146,.59,.22),
        "Termination":     (.68,  493,1.39,.040,.203,.63,.39),
        "Deadline":        (.53, 1170,2.50,.047,.259,.55,.49),
        "Micromanagement": (.31, 1750,1.54,.013,.047,.56,.11),
        "Restructuring":   (.58,  554,1.56,.022,.184,.59,.44),
        "ChainOfCommand":  (.46, 1430,1.62,.038,.187,.67,.34),
        "Severance":       (.40, 2110,2.24,.037,.196,.63,.32),
        "Overtime":        (.61,  726,1.31,.062,.259,.66,.49),
    }
    mass, center, slew, delay, span, mix, pressure=colors[name]
    # Rich body stays on small speakers: two noisy partials with mild intermodulation.
    fundamental=74 if name in {"Deadline","Termination","Overtime"} else 137 if name=="Micromanagement" else 104
    f=fundamental*drift
    brass=(.53*sweep(t, f*1.5, f*.81,.017) +
           .29*sweep(t, f*3.21, f*1.63,.029) +
           .23*sweep(t, f*5.73, f*2.99,.022))
    chamber=np.tanh(1.42*brass + .38 * noise(rng,t,101,1420))*env(t,.005,.033 if span<.095 else .065)
    hiss=burst(rng,t,center*.31,min(center*4.1,6250),.005 if span<.095 else .015,
               .020 if span<.095 else .069,pressure)
    air=burst(rng,t,max(155,center*.21),min(4890,center*2),.024,.083,pressure*.55)
    tonal=rail(rng,span,center*drift,slew,1.0)
    y *= .86
    at(y,chamber, .005 if name=="Directive" else .003,mass)
    at(y,hiss,.006)
    at(y,air,.030 if span>.09 else .012)
    at(y,tonal,delay*j,mix)
    if name=="Compliance":
        chassis(y,rng,.105*j,.38,.84)
    elif name=="Termination":
        at(y,rail(rng,.082,317*drift,1.26,.71),.14*j,.38)
        chassis(y,rng,.16*j,.31,.52)
    elif name=="Deadline":
        at(y,rail(rng,.162,1830*drift,2.88,.75),.101*j,.40)
        packet=sweep(t,511,164,.096) * noise(rng,t,650,3630) * env(t,.031,.083)
        at(y,packet,.046*j,.37)
    elif name=="Micromanagement":
        chassis(y,rng,.045*j,.24,1.34)
    elif name=="Restructuring":
        for d,c,g in ((.075,480,.46),(.125,650,.31),(.173,410,.25)):
            at(y,rail(rng,.081,c*drift,1.21,.66),d*j,g)
    elif name=="ChainOfCommand":
        for d,c,g in ((.058,1045,.51),(.104,1397,.50),(.147,1059,.32)):
            at(y,rail(rng,.064,c*drift,1.84,.77),d*j,g)
    elif name=="Severance":
        at(y, rail(rng,.089,2778*drift,2.37,1.1), .086*j,.46)
        chassis(y,rng,.129*j,.26,1.17)
    elif name=="Overtime":
        at(y,rail(rng,.099,1040*drift,1.85,.78)[::-1],.093*j,.48)
        at(y,rail(rng,.123,484*drift,2.34,.73),.179*j,.49)
    # Short shop-floor decay. Several differently filtered, lower-frequency
    # early returns spread the body without stealing room/boss clarity.
    early = filter_band(y[:min(len(y),round(.050*RATE))],160,3250)
    for k,(d,g) in enumerate(((.048,.13),(.074,-.105),(.109,.079),(.149,-.049),(.206,.035),(.269,-.021))):
        at(y,early,(d+rng.uniform(-.006,.006))*(.64 if span<.095 else 1.12),g*(.8+pressure))
    return y

def fft_route(source, taps):
    want=len(source)+len(taps)-1
    n=1<<want.bit_length()
    return np.fft.irfft(np.fft.rfft(source,n=n)*np.fft.rfft(taps,n=n),n=n)[:want]

def weapon_space(y,name,rng,drift):
    """The ion character is in the first few hundred ms; room tails are low and diffuse."""
    t=np.arange(len(y))/RATE
    duration = len(y)/RATE
    raw_t = t.copy()
    hook = np.zeros_like(y)
    if name=="Deadline":
        # Long continuous descending ion blade; the second lane keys in 30ms
        # behind it and floats above a low audible cylinder.
        for delay,a,b,sp,g in ((.025,1280,317,.068,.51),(.065,1703,469,.071,.32),(.063,319,139,.113,.42)):
            osc=sweep(t,a*drift,b*drift,sp)
            layer=np.tanh(1.40*osc + .37*sweep(t,a*2.013*drift,b*2.013*drift,sp))
            at(hook,layer*env(t,.022,.104),delay,g)
        at(hook, burst(rng,t,280,3180,.027,.077,.21),.056)
    elif name=="Restructuring":
        # Rounded orb turn: dark, disconnected ovals in successive bands, with
        # body after each bend. No high-end beeps.
        for delay,a,b,g in ((.036,237,522,.65),(.101,397,704,.55),(.177,461,223,.52)):
            rotor=.65*sweep(t,a*drift,b*drift,.035) + .32*sweep(t,a*1.527*drift,b*1.598*drift,.047)
            layer=np.tanh(rotor + .23*noise(rng,t,209,2210))*env(t,.028,.049)
            at(hook,layer,delay,g)
    elif name=="ChainOfCommand":
        # Cascading field sync: three distinct mid-register links briefly overlap
        # and share the same noisy body. Top note falls instead of piercing.
        for delay,a,b,g in ((.023,478,418,.51),(.072,652,519,.50),(.119,853,409,.48)):
            chord = .66*sweep(t,a*drift,b*drift,.079)+.37*sweep(t,a*1.453*drift,b*1.634*drift,.050)
            layer=np.tanh(chord*(.71+.28*noise(rng,t,48,136)))*env(t,.015,.082)
            at(hook,layer,delay,g)
    elif name=="Severance":
        # Cold shearing blade and low cable/cutting geometry. Keep upper formant
        # soft and quick; this profile should not sound like Chain of Command.
        bend=.74*sweep(t,1951*drift,431*drift,.041)+.36*sweep(t,2497*drift,730*drift,.036)
        at(hook,np.tanh(bend + .14*noise(rng,t,355,2630))*env(t,.013,.067),.027,.69)
        at(hook, sweep(t,392*drift,163*drift,.067)*env(t,.025,.075),.079,.40)
    elif name=="Overtime":
        # Reversed pre-echo rises after the shot; two wobbling time layers
        # converge and disappear, unlike the chirped Deadline.
        q=time(.181)
        body=(sweep(q,327*drift,190*drift,.076) +
              .53*sweep(q,551*drift,269*drift,.129) +
              .35*sweep(q,825*drift,487*drift,.069))*env(q,.008,.085)
        at(hook,body[::-1]*np.clip(q/.017,0,1),.060,.66)
        for delay,s,g in ((.237,267,.36),(.278,459,.38)):
            at(hook,sweep(t,s*drift,s*.62*drift,.078)*env(t,.018,.092),delay,g)
    elif name=="Directive":
        needle=.58*sweep(t,1167*drift,710*drift,.028)+.36*sweep(t,1901*drift,1001*drift,.036)
        at(hook,np.tanh(needle+.16*noise(rng,t,559,2181))*env(t,.011,.041),.026,.46)
    elif name=="Compliance":
        coil=.62*sweep(t,592*drift,336*drift,.045)+.40*sweep(t,853*drift,483*drift,.074)
        at(hook,np.tanh(coil+.14*noise(rng,t,337,1968))*env(t,.017,.067),.034,.49)
        at(hook,sweep(t,537*drift,326*drift,.089)*env(t,.015,.061),.079,.23)
    else:
        f,start,decay,g = {
            "Directive": (454,.022,.034,.22), "Compliance": (310,.021,.065,.30),
            "Termination": (139,.032,.105,.48), "Micromanagement": (463,.012,.024,.20),
        }[name]
        wall=.67*sweep(t,f*1.57*drift,f*.64*drift,.035)+.33*sweep(t,f*3.23*drift,f*2.61*drift,.029)
        at(hook,np.tanh(wall)*env(t,.012,decay),start,g)
    hook = filter_band(hook,107,3100)
    y *= .73 + .27*np.exp(-raw_t/.029)
    y += hook
    wet_len = {
        "Directive":.219,"Compliance":.259,"Termination":.401,
        "Deadline":.432,"Micromanagement":.171,"Restructuring":.378,
        "ChainOfCommand":.368,"Severance":.349,"Overtime":.462,
    }[name]
    shot_end=min(len(y),round((.086 if name=="Micromanagement" else .237)*RATE))
    source=y[:shot_end].copy()
    # Transition sparse early reflections into two bands of diffuse response.
    # Banded feedback is represented as a synthesized finite impulse instead of
    # a shared stock room tone. The low tail decays more slowly than the top.
    for band_lo,band_hi,decay,tail_amp in ((138,2210,.162,.126),(2137,5730,.088,.050)):
        q=time(wet_len)
        taps=np.zeros_like(q)
        early=(.020,.033,.049,.067,.088,.113)
        for k,d in enumerate(early):
            tick = d*(.7 if wet_len<.24 else .99)*rng.uniform(.91,1.10)
            ix = min(len(taps)-1,round(tick*RATE))
            taps[ix] = (-1)**k*(1-.12*k)*rng.uniform(.65,1.11)
        # Diffuse arrival rate grows with elapsed time and bounces decohere.
        for phase in np.linspace(.037,wet_len*.91,115):
            tick = phase*rng.uniform(.91,1.08)
            ix = min(len(taps)-1,round(tick*RATE))
            taps[ix] += rng.uniform(-1,1)*.84*np.exp(-tick/decay)
        wet=fft_route(filter_band(source,band_lo,band_hi),taps)
        if len(y)<len(wet):
            wet=wet[:len(y)]
        energy=np.sqrt(np.mean(wet**2))
        if energy>1e-6:
            # At max shot cadence a dense bed of overlapping tails must stay low.
            room=tail_amp if name!="Micromanagement" else tail_amp*.46
            peak=max(.01,max(abs(wet)))
            wet *= min(.84, room/peak)
            at(y,wet,0)
    return y

def compare_feet(src,dst):
    refs=(("CeramicWalk1","Footstep",.29),("CeramicWalk2","Footstep",.29),
          ("MetalWalk3","Footstep",.29),("GlassWalk3","Footstep",.29),
          ("MagnetSprint1","Footstep",.34),("MagnetSprint2","Footstep",.34),
          ("MetalSprint3","Footstep",.34),("GlassJump1","Jump",.27),
          ("GlassLand1","Landing",.42))
    cue_times=(.12,.59,1.07,1.54,2.13,2.44,2.75,3.30,3.78)
    for branch in ("before","after"):
        line=time(4.32)*0.
        for (now,old,g),d in zip(refs,cue_times):
            cue=read((dst/BANK/"Pulse"/"Feet"/f"{now}.wav") if branch=="after" else (src/BANK/f"{old}.wav"))
            at(line,cue,d,g)
        write(dst/f"Pulse-feet-{branch}.wav",line)



def foot(surface, gait, variant):
    rng = rng_for("Tread/" + surface + gait + str(variant))
    length, weight, front = {
        "Walk": (.252,.79,.058),
        "Sprint": (.251,1.08,.049),
        "Land": (.333,1.26,.072),
        "Jump": (.193,.50,.032),
    }[gait]
    t = time(length)
    step = rng.uniform(.87,1.16)
    root = {"Ceramic": 121, "Metal": 103, "Glass": 137, "Magnet": 82}[surface]*rng.uniform(.90,1.10)
    lo,hi = {"Ceramic": (418,2104), "Metal": (604,2691), "Glass": (771,2373), "Magnet": (243,1410)}[surface]
    # The first contact is a compressed heel, not a crisp transient; the
    # rubber releases on a separate scuff in another register and time slot.
    sole = .62*sweep(t,root*1.14,root*.81,.017) + .27*sweep(t,root*2.39,root*1.44,.034)
    heel=np.tanh(sole + .60*noise(rng,t,94,474)) * env(t,.012,.029)
    x=burst(rng,t,lo,hi,.014,.032,.18)
    at(x,heel,.009*step,.59*weight)
    at(x,burst(rng,t,194,740,.009,.031,.33),.017*step)
    toe = .46 * sweep(t,root*1.35,root*.90,.022) + .24 * sweep(t,root*2.75,root*1.93,.038)
    toe = np.tanh(toe+.63*noise(rng,t,128,686))*env(t,.013,.028)
    shoe_noise=noise(rng,t,lo,hi)
    cloth=noise(rng,t,max(280,lo*.60),min(2100,hi*.81))
    fine=noise(rng,t,hi*.8,hi*1.66)
    ribs=.70+.30*np.clip(noise(rng,t,49,211),-1,1)
    push=np.tanh(shoe_noise*.78 + cloth*.48)*env(t,.014,.028)*ribs
    release=np.tanh(cloth*.63 + fine*.24)*env(t,.017,.041)
    at(x,toe,front*step,.50*weight)
    at(x,push,front*step+.006,.52 if gait=="Sprint" else .45)
    at(x,release,front*step+.027,.33)
    if gait=="Land":
        # Two rubbing soles settle at different times after a soft chassis
        # thump. Never use a second kick at full amplitude.
        squash=np.tanh(.37*sweep(t,root*1.19,root*.68,.024)+.70*noise(rng,t,107,817))*env(t,.017,.048)
        at(x,squash,.035*step,.61)
        at(x,push,.089*step,.27)
        at(x,release,.116*step,.25)
    elif gait=="Jump":
        x *= .65
        at(x,push,.019*step,.52)
        at(x,release,.036*step,.40)
    if surface=="Metal":
        humm=ring(t,rng,(276*step,733*step,1509*step,2471*step),.043,.30,attack=.011)
        ring_off=ring(t,rng,(399*step,856*step,1871*step),.039,.23,attack=.012)
        at(x,humm,.019)
        at(x,ring_off,front*step+.019)
    elif surface=="Glass":
        # A tiny intermittent glazed squeak; rich enough to distinguish slate
        # and glazing, low enough to stay under the rubber contact.
        slip=(.63*sweep(t,1397*step,782*step,.042) +
              .37*sweep(t,1679*step,1214*step,.031))
        glaze=np.tanh(.77*slip+.33*noise(rng,t,693,2410))*env(t,.010,.030)*ribs
        at(x,glaze,front*step+.012,.29 if gait=="Jump" else .22)
        at(x,ring(t,rng,(562*step,1589*step,2901*step),.032,.13,attack=.012),.021)
    elif surface=="Magnet":
        at(x,sweep(t,193*step,86*step,.022)*env(t,.009,.028),.018,.26*weight)
        # One velvety uptake after pressing rubber armor onto a wall brace.
        at(x,rail(rng,.061,478*step,1.13,.37),front*step+.006,.22)
    else:
        grit=np.tanh(noise(rng,t,962,3119)*.81)*env(t,.010,.032)*ribs
        at(x,grit,front*step+.017,.23)
    return bounce_room(x,rng,.26,.75)



def charge(seconds):
    rng = rng_for("Deadline capacitance")
    t = time(seconds)
    p = t / seconds
    # Deliberately noisy progressive electromagnetic creak, distinguishable from
    # the Auditor warning. Quarter bends give a charge-progress read under fire.
    hertz = 88+149*p**1.7 + 37*np.floor(np.minimum(3,p*4))
    bend = np.cumsum(hertz)/RATE
    buzz = np.tanh(.65*np.sin(2*np.pi*bend)+.47*np.sin(2*np.pi*bend*2.83))
    bed = noise(rng,t,680,3550)
    x = (buzz*(.45+.22*np.abs(bed)) + .29*bed) * (.034+.17*p**.73)
    for pos,g in ((.035,.13),(.31,.14),(.61,.20),(.88,.24)):
        chassis(x,rng,seconds*pos,g,.71+pos)
    return x * np.clip(p/.018,0,1)

def overtime_charge():
    rng=rng_for("Overtime prewind")
    t=time(.532)
    p=t/.532
    # Memory winding: a dense uneven backwards pull, with three scored ratchet
    # marks and no note shared with the attack warning or Deadline.
    cross=(.64*sweep(t,134,212,.191)+.27*sweep(t,471,614,.277)+.20*sweep(t,668,348,.231))
    x=np.tanh(.94*cross+.66*noise(rng,t,280,2850)) * (.11+.29*p)**1.37
    for d,c,g in ((.035,651,.41),(.162,1039,.38),(.291,894,.49)):
        at(x,rail(rng,.129,c,1.44,.72)[::-1],d,g)
    inlet=burst(rng,t,105,1430,.019,.067,.51)
    at(x,inlet,.054,.47)
    at(x,inlet[::-1],.083,.36)
    x*=np.clip(p/.046,0,1)
    return x



def threat(name):
    rng = rng_for("Threat/" + name)
    # Opponents have a more spatial, spectrally sparse discharge. Explicit
    # telegraphs (Alert, Charge, Signal, Protocol) are not regenerated.
    length, freq, lo, hi, edge, weight = {
        "GuardFire": (.197,181,1250,4730,.022,.49),
        "DroneFire": (.195,421,1960,7300,.028,.25),
        "AuditorFire": (.255,307,1120,5110,.048,.29),
        "EnforcerFire": (.287,112,770,4000,.049,.65),
        "Release": (.226,183,1200,4800,.039,.41),
        "Laser": (.288,316,1520,6750,.059,.37),
        "Volley": (.274,145,780,4270,.032,.58),
        "Bomb": (.304,101,695,3700,.062,.64),
    }[name]
    t = time(length)
    x = burst(rng,t,lo,hi,.0018,.012,.51)
    x += burst(rng,t,360,2350,.004,.031,weight)
    x += sweep(t, freq*1.93, freq*.8,.024)*env(t,.0032,edge)*weight
    if name in {"DroneFire","AuditorFire","Laser"}:
        # Broad distorted coil winding; the beam loop still owns the sustain.
        cut = sweep(t,1120,299,.036) + .61*sweep(t,2320,1488,.025)
        at(x,np.tanh(cut*noise(rng,t,370,7100))*env(t,.006,edge),.005,.38)
    else:
        chassis(x,rng,edge,.24,freq/180)
    if name == "Volley":
        at(x,burst(rng,t,lo,hi,.0016,.016,.40),.016)
        at(x,burst(rng,t,lo/2,hi,.0019,.023,.34),.029)
    if name == "Bomb":
        at(x,sweep(t,164,58,.04)*env(t,.004,.068),.012,.35)
    return bounce_room(x,rng,.92)

def enemy_sole(surface, gait, variant):
    rng = rng_for("Scuff/" + surface + gait + str(variant))
    length, weight, settle = {
        "Walk": (.221,.70,.051),
        "Sprint": (.251,1.08,.055),
        "Land": (.333,1.26,.073),
        "Jump": (.193,.50,.034),
    }[gait]
    t = time(length)
    step = rng.uniform(.86,1.17)
    root = {"Ceramic": 124, "Metal": 96, "Glass": 157, "Magnet": 83}[surface]*rng.uniform(.91,1.09)
    lo,hi = {"Ceramic": (430,2400), "Metal": (630,2660), "Glass": (735,2780), "Magnet": (270,1640)}[surface]
    # Slightly offset footfall contacts from the brush lead-in. Give cloth and
    # sole-bending time to develop before hard conduction. No crisp clap.
    heel=env(t,.009 if gait=="Walk" else .0062,.028)
    heel_res=(.49*sweep(t,root*1.32,root*.71,.023) +
              .29*sweep(t,root*2.68,root*1.49,.018))
    x=burst(rng,t,lo,hi,.014,.028,.19)
    x+=burst(rng,t,630,1720,.018,.046,.16)
    at(x,heel*np.tanh(heel_res + .66*noise(rng,t,118,620)) * weight, .011*step)
    at(x,burst(rng,t,190,1260,.007,.034,.32)*weight,.014*step)
    # Rolling compression plus shear; roughness exits over a different band
    # from the leading contact and moves in pulses as the tread releases.
    toe=burst(rng,t,166,947,.010,.030,.49)
    toe+=sweep(t,root*1.17,root*.68,.017)*env(t,.007,.038)*.31
    at(x,toe,settle*step,.66*weight)
    scuff=np.tanh(.76*noise(rng,t,lo,hi)+.43*noise(rng,t,lo*.48,hi*.70))
    lumps=(.61+.39*np.clip(noise(rng,t,38,235),-1,1))
    at(x,scuff*lumps*env(t,.017,.041),settle*step+.013,.43 if gait=="Sprint" else .38)
    cloth=burst(rng,t,540,2360,.019,.047,.23)
    at(x,cloth,settle*step+.028)
    if gait=="Land":
        at(x,burst(rng,t,115,1110,.014,.043,.66),.039*step)
        at(x,sweep(t,root*1.19,root*.61,.022)*env(t,.008,.044),.046*step,.43)
        at(x,scuff*env(t,.016,.047), .085*step, .34)
    elif gait=="Jump":
        x *= .70
        at(x,scuff*env(t,.017,.031),.029*step,.50)
    if surface=="Metal":
        at(x,ring(t,rng,(318*step,591*step,1267*step,2288*step),.032,.21,attack=.006),.016)
        at(x,ring(t,rng,(208*step,738*step,1519*step),.028,.13,attack=.012),settle*step)
    elif surface=="Glass":
        at(x,ring(t,rng,(689*step,1531*step,2991*step),.037,.15,attack=.007),.021)
        slip=sweep(t,1540*step,2700*step,.042) * noise(rng,t,900,3070) * env(t,.010,.025)
        at(x,slip, .029*step,.11)
    elif surface=="Magnet":
        at(x, sweep(t,211*step,92*step,.018)*env(t,.007,.025),.018,.31*weight)
        at(x,rail(rng,.053,631*step,1.09,.47),.049,.21)
    else:
        at(x,ring(t,rng,(477*step,1291*step,1921*step),.019,.15,attack=.006),.016)
    return bounce_room(x,rng,.31,.76)



def enemy_move(name):
    rng = rng_for("Motion/" + name)
    t = time(.231 if name == "ExecutorStep" else .18)
    if name in {"DroneMove", "AuditorMove"}:
        rise = .013 if name == "AuditorMove" else .019
        x = burst(rng,t, 710, 2800,rise,.031,.43)
        x += sweep(t,344,143,.034)*env(t,rise,.037)*.25
        if name == "AuditorMove":
            at(x,burst(rng,t,510,2900,.004,.012,.27),.027)
        return x
    big = name in {"EnforcerMove", "ExecutorStep"}
    x = enemy_sole("Metal", "Land" if big else "Walk", 2)[:len(t)].copy()
    f = 118 if big else 175
    x += ring(t,rng,(f,3.55*f,7.19*f),.034,.22)
    chassis(x,rng,.053,.27,.54 if big else 1.13)
    return bounce_room(x,rng,.48)

def moving_contact(name, x, t, rng):
    """Energy scrapes differ from the actual firing mechanism; preserve weak/shield feeds."""
    if name in {"OvertimeEcho","PayloadRelease","PayloadEcho"}:
        # A dent in the already-heard report, left in the room. Make it flutter
        # rather than duplicate the primary recording or compete with the transient.
        ghost = rail(rng,.131,969 if name=="OvertimeEcho" else 749,1.43,.68)[::-1]
        at(x,ghost,.047,.45)
        at(x,rail(rng,.083,546,1.19,.47),.151,.33)
    elif name in {"Ricochet","SeveranceBounce","RestructuringBounce"}:
        hi,mid,lower = {
            "Ricochet": (3127,1718,773),
            "SeveranceBounce": (3491,2175,1143),
            "RestructuringBounce": (2066,1219,614),
        }[name]
        whip = sweep(t,hi,mid,.015)*.47 + sweep(t,mid*.71,lower,.023)*.30
        edges = np.tanh(.94*noise(rng,t,lower,6190)+whip)*env(t,.005,.032)
        at(x,edges,.006,.56)
        at(x,rail(rng,.097,mid,1.81,.69),.022,.42)
        at(x,ring(t,rng,(lower,mid,hi),.031,.16,attack=.006),.022)
    elif name in {"Blast","RestructuringBurst"}:
        impulse = sweep(t,182,71,.041)*env(t,.008,.047)
        at(x,impulse,.008,.40)
        rumble = burst(rng,t,142,2017,.013,.072,.46)
        at(x,rumble,.027)
        flap = burst(rng,t,650,2728,.012,.045,.36)
        at(x,flap,.078)
    elif name in {"Metal","Wall","Pierce"}:
        ceramic=name=="Wall"
        crumb=burst(rng,t,330 if ceramic else 650,3441,.004,.014,.28)
        at(x,crumb,.015)
        modes=(472,993,1722) if ceramic else (466,1263,2699)
        at(x,ring(t,rng,modes,.027,.17,attack=.005),.006)
        at(x,rail(rng,.071,659 if ceramic else 1124,1.56,.63),.028,.24)
    elif name=="CommandLink":
        for d,c,g in ((.013,1243,.33),(.057,1541,.24),(.088,929,.18)):
            at(x,rail(rng,.051,c,1.49,.61),d,g)
    texture={"PayloadArc":(1710,1.66), "PayloadCryo":(2218,1.23),
             "PayloadPhase":(1587,2.4), "PayloadStasis":(523,1.21),
             "PayloadThermic":(774,1.53)}
    if name in texture:
        c,slide=texture[name]
        at(x,rail(rng,.097,c,slide,.53),.025,.27)
    return x



def contact(name):
    rng = rng_for("Contact/" + name)
    t = time(.30 if name in {"RestructuringBurst","OvertimeEcho","Blast","PayloadRelease"} else .213)
    if name in {"OvertimeEcho","PayloadRelease","PayloadEcho"}:
        sep = time(.073)
        return_drop = (burst(rng,sep,490,4700,.004,.034,.64)+.52*sweep(sep,310,179,.043)*env(sep,.004,.038))
        x = burst(rng,t,300,2820,.0013,.036,.57)
        at(x,return_drop[::-1]*np.sin(np.pi * sep / .073)**.52,.012,.62)
        at(x,burst(rng,t,910,4500,.0018,.017,.41),.084)
        return bounce_room(moving_contact(name,x,t,rng),rng,.9)
    lo, hi, lo_body, decay, metal = {
        "Wall": (490, 3950, 224, .018, .12),
        "Metal": (730, 5700, 256, .022, .36),
        "Blast": (320, 4190, 86, .048, .11),
        "Ricochet": (1010, 5900, 349, .023,.41),
        "Pierce": (1180, 5080, 287, .023,.18),
        "RestructuringBurst": (477, 4350, 97,.057,.16),
        "RestructuringBounce": (684, 3960, 254, .034, .16),
        "SeveranceBounce": (1200, 5700, 431,.023,.35),
        "CommandLink": (1390, 5100, 411,.028,.23),
        "PayloadArc": (1300, 6020, 430,.022,.31),
        "PayloadCryo": (1510, 5700, 504,.037,.39),
        "PayloadPhase": (990, 4900, 297,.035,.23),
        "PayloadStasis": (820, 3800, 163,.037,.11),
        "PayloadThermic": (860, 5230, 177,.042,.13),
    }[name]
    x = burst(rng,t,lo,hi,.0018,.012,.62)
    x += sweep(t,lo_body*1.3,lo_body*.71,.022)*env(t,.004,decay)*(.23+.04*decay/.025)
    x += ring(t,rng,(lo_body*2.88,lo_body*5.93,lo_body*7.58),decay,metal)
    if name in {"Blast","RestructuringBurst"}:
        at(x,burst(rng,t, 143, 2310,.009,.054,.49),.007)
    for i in range(3):
        at(x,burst(rng,t,lo*1.25,hi,.0015,.008,.22),(.011+i*.013) * rng.uniform(.87,1.14))
    return bounce_room(moving_contact(name,x,t,rng),rng,.69)

def master(y, peak):
    y = filter_band(y,45,None)
    y = np.tanh(y*.91)
    y *= peak / max(1e-6,np.max(np.abs(y)))
    # Sub-ms makeup at the transient (no click); soft, long final bleed.
    y[:48] *= np.sin(np.linspace(0,np.pi/2,48))**2
    tail = min(round(.027*RATE), len(y)//5)
    y[-tail:] *= np.cos(np.linspace(0,np.pi/2,tail))**2
    return y

def write(path, y):
    path.parent.mkdir(parents=True,exist_ok=True)
    with wave.open(str(path),"wb") as w:
        w.setparams((1,2,RATE,0,"NONE","not compressed"))
        w.writeframes((np.clip(y,-1,1)*32767.0).round().astype("<i2").tobytes())

def read(path):
    with wave.open(str(path),"rb") as w:
        y = np.frombuffer(w.readframes(w.getnframes()),dtype="<i2").reshape(-1,w.getnchannels()).mean(axis=1)/32768.
        rate = w.getframerate()
    return np.interp(np.arange(round(len(y)*RATE/rate))*rate/RATE,np.arange(len(y)),y) if RATE != rate else y

def compare(src, dst):
    meter_names = list(FAMILIES) + ["Footstep", "Landing", "GuardFire", "DroneFire", "Volley", "Deadline Charge"]
    old, new = {}, {}
    for family in meter_names:
        rel = BANK/(family+" 1.wav" if family in FAMILIES else family+".wav")
        if family == "Volley":
            rel = EXECUTOR/"Volley.wav"
        elif family == "Deadline Charge":
            rel = LEGACY/"Deadline Charge.wav"
        old[family], new[family] = read(src/rel), read(dst/rel)
    # Source gains mirror the existing default near-ear mix for like-for-like comparison.
    # Footsteps compare two walk steps with a slightly faster second plant.
    gains = [.248,.248,.472,.416,.16,.376,.288,.344,.368,.22,.35,.29,.29,.51,.38]
    for prefix, samples in (("before",old),("after",new)):
        out = []
        for j,key in enumerate(meter_names):
            part = time(1.38 if key in {"Footstep","Deadline Charge"} else .82)*0.
            at(part,samples[key],.05,gains[j])
            if key == "Footstep":
                at(part,read(dst/BANK/"Pulse/Feet/CeramicWalk2.wav") if prefix == "after" else old[key], .41,.21)
                at(part,read(dst/BANK/"Pulse/Feet/MetalWalk3.wav") if prefix == "after" else old[key], .77,.215)
            out.append(part)
        write(dst/f"Pulse-{prefix}.wav",np.concatenate(out))
    # Representative dense shot cadence with the same gains + timed spatial cue.
    for prefix,samples in (("before",old),("after",new)):
        bed = time(3.2)*0.
        for i in range(25):
            k = 1 + i % 3
            asset = BANK/f"Micromanagement {k}.wav"
            at(bed,read((dst if prefix=="after" else src)/asset), .12+i*.104,.16)
            if i%4==0:
                at(bed,samples["Footstep"],.14+i*.104,.22)
            if i % 7 == 0:
                at(bed, old["GuardFire"] if prefix=="before" else new["GuardFire"], .203+i*.104,.17)
        write(dst/f"Pulse-cadence-{prefix}.wav",bed)

def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source-project", type=Path, required=True)
    parser.add_argument("--out",type=Path,required=True)
    args = parser.parse_args()
    src=args.source_project.resolve()
    dst=args.out.resolve()
    if dst == src or src/"Assets" in (dst,*dst.parents):
        parser.error("Use a separate staging folder (not the checkout root or its Assets directory).")
    result=[]
    def render(rel,y,peak):
        z=master(y,peak)
        write(dst/rel,z)
        result.append(dict(asset=rel.as_posix(),seconds=len(z)/RATE,
                           rms_dbfs=round(20*np.log10(np.sqrt(np.mean(z**2))),2),
                           peak_dbfs=round(20*np.log10(max(abs(z))),2),
                           sha256=hashlib.sha256((dst/rel).read_bytes()).hexdigest()))
    for name in FAMILIES:
        for i in range(1,4):
            render(BANK/f"{name} {i}.wav",pulse(name,i),.81 if name!="Micromanagement" else .84)
        if (src/LEGACY/f"{name} Discharge.wav").exists():
            render(LEGACY/f"{name} Discharge.wav",pulse(name,4),.81)
    with wave.open(str(src/LEGACY/"Deadline Charge.wav"),"rb") as w:
        seconds=w.getnframes()/w.getframerate()
    render(LEGACY/"Deadline Charge.wav",charge(seconds),.62)
    render(BANK/"OvertimeCharge.wav",overtime_charge(),.63)
    for kind in SURFACES:
        for gait in GAITS:
            for i in range(1,5):
                render(BANK/"Pulse"/"Feet"/f"{kind}{gait}{i}.wav",
                       foot(kind,gait,i),{"Walk":.49,"Sprint":.60,"Land":.69,"Jump":.45}[gait])
    for name,gait,peak in (("Footstep","Walk",.49),("Landing","Land",.69),("Jump","Jump",.45)):
        render(BANK/f"{name}.wav",foot("Ceramic",gait,1),peak)
    for name in ("GuardFire","DroneFire","AuditorFire","EnforcerFire"):
        render(BANK/f"{name}.wav",threat(name),.70)
    for name in ("Release","Laser","Volley","Bomb"):
        render(EXECUTOR/f"{name}.wav",threat(name),.72)
    for name in ("GuardMove","DroneMove","AuditorMove","EnforcerMove"):
        render(BANK/f"{name}.wav",enemy_move(name),.54)
    render(EXECUTOR/"Step.wav",enemy_move("ExecutorStep"),.62)
    for name in ("Wall","Metal","Blast","Ricochet","Pierce","RestructuringBurst","RestructuringBounce",
                 "SeveranceBounce","CommandLink","PayloadArc","PayloadCryo","PayloadPhase","PayloadStasis",
                 "PayloadThermic","OvertimeEcho","PayloadRelease","PayloadEcho"):
        render(BANK/f"{name}.wav",contact(name),.66)
    (dst/"PulseFoundry-assets.json").write_text(json.dumps(result,indent=2)+"\n",encoding="utf-8")
    compare(src,dst)
    compare_feet(src,dst)
    print(f"{len(result)} original mono WAVs; footprints, authored/legacy ARC, hostile attacks, and contacts.")

if __name__ == "__main__":
    main()
