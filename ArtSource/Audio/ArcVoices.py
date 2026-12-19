"""Print the five fictional ARC voices. Offline synthesis, no samples.
Run from the root of OVERTIME with Python, NumPy and SciPy installed.
Output: Assets/Resources/Meridian Audio, 48 kHz mono, signed PCM.
"""
from pathlib import Path
import numpy as np
from scipy import signal
from scipy.io.wavfile import write

ROOT = Path(__file__).resolve().parents[2] / "Assets" / "Resources" / "Meridian Audio"
ROOT.mkdir(parents=True, exist_ok=True)
SR = 48000


def voice(name, length, gesture, key, seed, take=1):
    rng = np.random.default_rng(seed)
    t = np.arange(round(length * SR)) / SR
    key *= [0.9847, 1, 1.019][take]
    def env(release, attack=.001):
        return np.minimum(1, t / attack) * np.exp(-t / release)
    def osc(hz, weight=0, ratio=3, drop=.025, phase=0):
        s = 2*np.pi*np.cumsum(np.broadcast_to(hz,t.shape))/SR + phase
        return np.sin(s + weight*np.exp(-t/drop)*np.sin(ratio*s))
    def dust(low,high):
        b = signal.butter(2,[low,high],btype="bandpass",fs=SR,output="sos")
        x = signal.sosfilt(b,rng.normal(size=len(t)))
        return x/np.std(x)
    def delay(x, sec):
        n = max(1,round(sec*SR))
        y = np.zeros_like(x)
        y[n:] = x[:-n]
        return y
    def sweep(a,b,life):
        return b+(a-b)*np.exp(-t/life)
    def bell(f,life,attack=.001):
        return sum(amp*osc(f*ratio)*env(life/ratio**.45,attack) for ratio,amp in [(1,.7),(2.01,.31),(2.67,.17),(3.8,.08)])
    # Shared 5 ms ceramic tick. The sustaining voices, not this attack, carry identity.
    ink = .11*dust(1600, 7500)*env(.005) + .21*bell(1960,.006)
    y = ink.copy()
    if gesture=="pin":
        y += .72*osc(sweep(785,182,.009),1.28)*env(.026)
        y += .45*osc(sweep(254,70,.012))*env(.04)
        y += .23*bell(key*2.7,.035)+.20*dust(550,3400)*env(.017)
    elif gesture=="well":
        y += 1.2*osc(sweep(key*3,key*.65,.024),1.63,2.38)*env(.112)
        y += .37*osc(sweep(123,770,.055),.75)*env(.09)
        y += .30*dust(90,980)*env(.085)+.15*dust(935,4100)*env(.021)
        y += .28*delay(bell(key*3,.091),.096)
    elif gesture=="ion":
        gate = (.65+.35*np.sin(2*np.pi*98*t))**2
        y += .67*gate*osc(sweep(key*3,key,.019),2.6,2.13)*env(.068)
        y += .19*dust(840,6000)*gate*env(.071)+.38*osc(sweep(key,key*.23,.013))*env(.041)
        y += .4*delay(osc(key*1.5,.75)*env(.045),.039)
    elif gesture=="rotor":
        y += .58*osc(sweep(key*.35,key*2.48,.105),1.7,1.98,.058)*env(.121)
        y += .54*osc(sweep(323,81,.013))*env(.065)+.3*bell(key,.16)
        y += .22*dust(520,5050)*env(.065)*(.5+.5*osc(sweep(84,26,.084)))
    elif gesture=="hours":
        y += .84*bell(key,.21)+.36*bell(1.498*key,.21)
        y += .83*osc(sweep(key*2,69,.019),1.5,2.19)*env(.095)
        y += .17*dust(400,2800)*env(.061)
        y += .26*delay(bell(2*key,.151),.113)
    elif gesture=="return":
        y -= .7*ink
        y += .39*osc(sweep(1500,key,.043),.88)*env(.19,.035)
        y += .48*bell(key,.203,.031)+.26*bell(key*1.5,.26,.039)
        y += .27*delay(bell(key*.5,.13),.082)+.26*delay(osc(sweep(key,61,.042))*env(.12),.056)
    elif gesture=="ice":
        y += .47*bell(key,.082)
        y += .23*delay(bell(key*1.485,.093),.013)
        y += .21*delay(bell(key*2,.087),.038)
        y += .15*dust(3150,7500)*env(.038)
    elif gesture=="ash":
        y += .46*dust(410,2900)*env(.078)
        y += .67*osc(sweep(key,82,.08),1.67)*env(.054)
        y += .25*dust(1800,6800)*env(.049)
    elif gesture=="focus":
        y *= .19
        y += .35*bell(key,.034)+.27*delay(bell(key*1.5,.045),.043)
        y += .23*osc(sweep(key*.5,key,.018))*env(.067)
    elif gesture=="load":
        y *= .41
        y += .44*osc(sweep(key*.29,key,.55),.71)*env(.58,.12)
        y += .23*dust(1000,3100)*env(.39,.14)
        y += .33*delay(bell(key*.95,.091),.62)+.48*delay(bell(key*1.5,.077),.94)
        y += .25*delay(ink,.978)+.21*delay(ink,1.054)
    elif gesture=="latch":
        y += .36*bell(key,.036)+.32*delay(bell(key*1.5,.044),.053)
        y += .17*dust(650,5200)*env(.016)
    elif gesture=="empty":
        y += .25*osc(sweep(key,key*.45,.023))*env(.022)
        y += .21*delay(ink,.045)
    elif gesture=="echo":
        y += .39*bell(key,.072)
        y += .29*delay(bell(key*1.5,.086),.071)
        y += .31*delay(bell(key*2,.11),.154)
    else:
        raise ValueError(gesture)
    y += delay(y,.031+rng.random()*.006)*.095 + delay(y,.063)*.056
    y = signal.sosfilt(signal.butter(2,[39,10200],btype='bandpass',fs=SR,output='sos'),y)
    y = np.tanh(y*1.26)
    y *= np.clip(t/.0009,0,1)*np.clip((length-1/SR-t)/min(.059,length*.21),0,1)
    y *= min(.78/np.max(abs(y)),.151/max(.035,np.std(y)))
    assert np.isfinite(y).all() and np.max(np.abs(y)) < .80
    write(ROOT/(name+".wav"), SR, np.rint(y*32767).astype('<i2'))
    print(name, int(length*1000), round(np.std(y),3), round(np.max(abs(y)),3))


for i,(family,tone,seconds,root) in enumerate((
        ("Micromanagement","pin",.176,246.94),
        ("Restructuring","well",.635,98),
        ("ChainOfCommand","ion",.387,369.99),
        ("Severance","rotor",.573,293.66),
        ("Overtime","hours",.736,196))):
    for j in range(3):
        voice(family+" "+str(j+1),seconds,tone,root,70*i+j,j)
    k=root if root>=280 else root*(4 if root<124 else 2)
    voice(family+"Latch",.264,"latch",k,140+i)
    voice(family+"Dry",.154,"empty",k,340+i)
    voice(family+"Load",1.33,"load",k,210+i)

for i,(event,tone,seconds,root) in enumerate((
        ("SeveranceBounce","rotor",.195,493.88),
        ("RestructuringBounce","latch",.23,185),
        ("RestructuringBurst","well",.81,74),
        ("CommandLink","ion",.213,493.88),
        ("OvertimeArmed","echo",.36,277.18),
        ("OvertimeEcho","return",.71,329.63),
        ("PayloadCryo","ice",.325,1270),
        ("PayloadThermic","ash",.51,210),
        ("PayloadStasis","ice",.44,740),
        ("PayloadArc","ion",.201,556),
        ("PayloadPhase","rotor",.277,196),
        ("PayloadEcho","echo",.38,586),
        ("PayloadRelease","return",.39,244),
        ("OpticReflex","focus",.16,622.25),
        ("OpticPrism","focus",.18,698.46),
        ("OpticScope","focus",.225,830.61))):
    voice(event,seconds,tone,root,951+i)

