"""Foley edit pass for OVERTIME. Inputs are CC0; see PulseFoleySources/SOURCES.md.
Regenerates only 67 player-foot WAVs; pass a frozen V4 Assets tree (never live
project). Python 3.10, NumPy & ffmpeg. Keep the existing Unity .meta files.
"""
from pathlib import Path
import argparse
import hashlib
import json
import shutil
import subprocess
import wave
import numpy as np

RATE=48000
BANK=Path("Assets/Resources/Meridian Audio")
FEET=BANK/"Pulse/Feet"
KINDS=("Ceramic","Metal","Glass","Magnet")
GAITS=("Walk","Sprint","Land","Jump")

def filter_band(y,low,high):
    n=1 << (len(y)*2).bit_length()
    f=np.fft.rfftfreq(n,1/RATE)
    eq=(f*f/(f*f+low*low))**2 * (high*high/(f*f+high*high))**1.25
    return np.fft.irfft(np.fft.rfft(y,n=n)*eq,n=n)[:len(y)]

def wav(path):
    with wave.open(str(path),"rb") as f:
        assert (f.getnchannels(),f.getsampwidth(),f.getframerate()) == (1,2,RATE)
        return np.frombuffer(f.readframes(f.getnframes()),dtype="<i2").astype(np.float64)/32768.

def pcm(path):
    raw=subprocess.run(("ffmpeg","-v","error","-threads","1","-i",str(path),"-ar",str(RATE),
                        "-ac","1","-f","f32le","-"),check=True,stdout=subprocess.PIPE).stdout
    return np.frombuffer(raw,dtype="<f4").astype(np.float64)

def n(sec):
    return int(round(sec*RATE))

def rms(x):
    return np.sqrt(np.mean(x*x))

def pad(x,size):
    return np.pad(x[:size],(0,max(0,size-len(x))))

def texture(x,span=.170,pace=1.,lo=80,hi=5800,back=.016):
    q=filter_band(x,lo,hi)
    step=n(.005)
    chunks=np.pad(q,(0,(-len(q)) % step)).reshape(-1,step)
    power=np.sqrt(np.mean(chunks**2,axis=1))
    strong=int(np.argmax(power))
    thresh=power[strong]*.21
    start=strong
    while start>max(0,strong-12) and (power[start]>thresh or power[start-1]>thresh):
        start-=1
    cut=q[max(0,start*step-n(back)):]
    if pace!=1:
        cut=np.interp(np.arange(round(len(cut)/pace))*pace,np.arange(len(cut)),cut)
    length=n(span)
    cut=pad(cut,length)
    initial=n(.009)
    tail=n(.026)
    cut[:initial]*=np.sin(np.linspace(0,np.pi/2,initial))**2
    cut[-tail:]*=np.cos(np.linspace(0,np.pi/2,tail))**2
    return cut / max(.002,np.max(np.abs(cut)))

def put(y,z,sec=0,g=1):
    a=n(sec)
    size=min(len(y)-a,len(z))
    if size>0:
        y[a:a+size]+=z[:size]*g

def write(path,y):
    path.parent.mkdir(parents=True,exist_ok=True)
    with wave.open(str(path),"wb") as w:
        w.setparams((1,2,RATE,0,"NONE","not compressed"))
        w.writeframes((np.clip(y,-1,1)*32767.).round().astype("<i2").tobytes())

def plants(sole,surface,gait,i,reference):
    old=wav(reference)
    span={"Walk":.230,"Sprint":.192,"Land":.270,"Jump":.169}[gait]
    y=np.zeros(n(span))
    # Cut a complete real heel/forefoot contact first. Keep pressure changes
    # inside the original recording; additional fabric is not a second click.
    factor={"Walk":1.,"Sprint":1.19,"Land":.91,"Jump":1.13}[gait]*(.96+.029*i)
    hard0=sole["hard"][(i+({"Walk":0,"Sprint":2,"Land":3,"Jump":4}[gait]))%6]
    hard1=sole["subway"][(i+2)%6]
    spring=sole["metal"][(i*3+({"Walk":0,"Sprint":7,"Land":14,"Jump":16}[gait]))%12]
    cloth=sole["cloth"][(i+1)%4]
    leather=sole["leather"][i%4]
    pspan={"Walk":.192,"Sprint":.148,"Land":.188,"Jump":.110}[gait]
    if surface=="Ceramic":
        put(y,texture(hard0,pspan,factor,91,4600),.005,.83)
        put(y,texture(hard1,pspan*.78,factor*.96,142,2840),.018,.23)
    elif surface=="Metal":
        # Metal *sole* was recorded on concrete. Rein it in and layer the
        # quieter cloth/stone tread so contact sounds like a braced floor, not weapon clanks.
        put(y,texture(hard0,pspan,factor,76,2750),.001,.51)
        put(y,texture(spring,pspan*.88,factor*.98,180,4400),.011,.75)
    elif surface=="Glass":
        put(y,texture(hard1,pspan*.84,factor,182,5060),.004,.49)
        put(y,texture(hard0,pspan*.90,factor*1.04,151,3720),.012,.44)
        # Sparse support tone is an older synthetic layer under the actual shoes.
        put(y,texture(old,min(span,.17),1.04,640,4480),.036,.15)
    else:
        put(y,texture(leather,pspan,factor*.97,75,2430),.001,.67)
        put(y,texture(hard0,pspan*.91,factor,115,2760),.009,.35)
        put(y,texture(old,min(span,.16),1.0,170,1740),.041,.19)
    z=texture(cloth,.117 if gait=="Walk" else .100,factor*1.08,320,3500,back=.024)
    p=.040 if gait=="Walk" else .033
    if gait=="Jump":
        # A takeoff has noticeably less hard contact and a larger cuff rub.
        y*=.63
        put(y,z,.023,.47)
        put(y,texture(leather,.120,1.30,200,4390),.025,.21)
    elif gait=="Land":
        # Softer opposite boot after first contact; moderate doubled pressure
        # but quieter heel taps than either original dry sample.
        heel=texture(sole["hard"][(i+3)%6],.133,.93,75,1930)
        put(y,heel,.043,.31)
        put(y,z,.063,.20)
    else:
        put(y,z,p,.21 if gait=="Walk" else .28)
    # Copy neither the old peak nor its unused trailing silence. Match its
    # approximate per-step energy with an independent soft crest guard.
    y=filter_band(y,58,6200)
    y*=min(2.,rms(old)*np.sqrt(len(old)/len(y))/max(.001,rms(y)))
    cap={"Walk":.49,"Sprint":.60,"Land":.69,"Jump":.45}[gait]
    peak=max(abs(y))
    if peak>cap:
        y=cap*np.tanh(y/cap)/np.tanh(peak/cap)
    else:
        # Keep identical in-asset conventions for zero crossing and audio import.
        # Do not boost quiet variants to exactly the same peak.
        y=y*.995
    q=n(.005)
    tail=n(.021)
    y[:q]*=np.sin(np.linspace(0,np.pi/2,q))**2
    y[-tail:]*=np.cos(np.linspace(0,np.pi/2,tail))**2
    return y

def comparison(before,after):
    cuts = [
        ("CeramicWalk1",.12,.29),("CeramicWalk2",.61,.29),
        ("CeramicWalk3",1.10,.29),("MetalWalk1",1.83,.29),("MetalWalk2",2.32,.29),
        ("MetalWalk3",2.81,.29),("GlassWalk3",3.44,.29),("GlassWalk1",3.91,.29),
        ("MagnetSprint1",4.56,.34),("MagnetSprint2",4.87,.34),("MetalSprint3",5.18,.34),
        ("GlassJump1",5.81,.27),("GlassLand1",6.13,.42),
    ]
    for branch,project in (("before",before),("after",after)):
        y=np.zeros(n(6.7))
        for name,offset,g in cuts:
            put(y,wav(project/FEET/(name+".wav")),offset,g)
        write(after/f"Pulse-feet-{branch}.wav",y)
    print("A/B: ceramic walk x3 / metal walk x3 / glass walk x2 / magnet sprint x2 "
          "/ metal sprint / glass takeoff & landing; same gains and timings.")

def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("--v4",required=True,type=Path)
    p.add_argument("--out",required=True,type=Path)
    args=p.parse_args()
    v4=args.v4.resolve()
    out=args.out.resolve()
    if v4==out or not (v4/"PulseFoundry-assets.json").is_file() or out.name not in {"V5","V5-check"}:
        p.error("Use a frozen V4 source and a new stage folder named V5 or V5-check.")
    material=Path(__file__).resolve().with_name("PulseFoleySources")
    sources={name:[pcm(f) for f in sorted((material/name).glob("*"))]
             for name in ("hard","subway","metal","cloth","leather")}
    assert [len(v) for v in sources.values()]==[6,6,12,4,4]
    for kind in KINDS:
        for gait in GAITS:
            for i in range(4):
                rel=FEET/f"{kind}{gait}{i+1}.wav"
                write(out/rel,plants(sources,kind,gait,i,v4/rel))
    for clip,key in (("Footstep","CeramicWalk1"),("Jump","CeramicJump1"),("Landing","CeramicLand1")):
        shutil.copyfile(out/FEET/f"{key}.wav",out/BANK/f"{clip}.wav")
    records=[]
    for row in json.loads((v4/"PulseFoundry-assets.json").read_text(encoding="utf-8")):
        path=out/row["asset"]
        if "/Pulse/Feet/" not in row["asset"] and path.name not in {"Footstep.wav","Jump.wav","Landing.wav"}:
            path.parent.mkdir(parents=True,exist_ok=True)
            shutil.copyfile(v4/row["asset"],path)
        q=wav(path)
        records.append(dict(asset=row["asset"],seconds=len(q)/RATE,
                            rms_dbfs=round(20*np.log10(rms(q)),2),
                            peak_dbfs=round(20*np.log10(max(abs(q))),2),
                            sha256=hashlib.sha256(path.read_bytes()).hexdigest()))
    (out/"PulseFoundry-assets.json").write_text(json.dumps(records,indent=2)+"\n",encoding="utf-8")
    comparison(v4,out)

if __name__=="__main__":
    main()
