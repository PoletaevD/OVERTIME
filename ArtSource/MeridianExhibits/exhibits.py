"""Editable build source for MERIDIAN's three off-floor installations.
Pure Python. Local metres: X right, Y up, +Z away from the visitor.
Save the neutral sculpture and role pivots; Unity owns motion, framing and occlusion.
"""
from collections import OrderedDict
from math import atan2, cos, pi, radians, sin, sqrt
from pathlib import Path
from random import Random
import struct
import sys

Q = 8192
PALETTE = (
    ("Insulating graphite", 0x161C23),
    ("Slate", 0x29343A),
    ("Iron", 0x4F5B60),
    ("Etched iron", 0x707C7D),
    ("Smoked bronze", 0x695644),
    ("Machined brass", 0xAF895C),
    ("Patinated brass", 0x867057),
    ("Brass edge", 0xC7A77A),
    ("Ash stone", 0xAFAE9E),
    ("Ivory ceramic", 0xE1DED2),
    ("Ceramic edge", 0xECE7D8),
    ("Mineral seam", 0x88877C),
    ("Type", 0xCED3CD),
    ("Receipt", 0xD7DECE),
    ("Stock", 0xC9B694),
    ("Cool paper", 0xB5CBCB),
    ("Lichen stamp", 0x718983),
    ("Dried cinnabar", 0x9E6247),
    ("Watch light", 0x70C8C4),
    ("Ink", 0x444C4D),
)
(I,G,M,E,T,B,V,L,A,C,H,F,N,P,X,Qp,Y,R,S,I2)=range(len(PALETTE))
STATIC, TURN, WITNESS, INDEX, LEAF = range(5)

def add(a,b): return tuple(i+j for i,j in zip(a,b))
def sub(a,b): return tuple(i-j for i,j in zip(a,b))
def scale(a,s): return tuple(i*s for i in a)
def cross(a,b): return (a[1]*b[2]-a[2]*b[1], a[2]*b[0]-a[0]*b[2], a[0]*b[1]-a[1]*b[0])
def dot(a,b): return sum(i*j for i,j in zip(a,b))
def unit(a):
    d=sqrt(dot(a,a))
    if d < 1e-9: raise ValueError("Collapsed vector")
    return scale(a,1/d)
def lerp(a,b,s): return add(a,scale(sub(b,a),s))
def turn(a,b,c): return (b[0]-a[0])*(c[1]-a[1])-(b[1]-a[1])*(c[0]-a[0])
def area(path): return sum(a[0]*b[1]-b[0]*a[1] for a,b in zip(path,path[1:]+path[:1]))

def euler(rotation):
    ax,ay,az=map(radians,rotation)
    c,d,e=cos(ax),cos(ay),cos(az)
    n,o,p=sin(ax),sin(ay),sin(az)
    def f(a):
        x,y,z=a
        y,z=c*y-n*z,n*y+c*z
        x,z=d*x+o*z,-o*x+d*z
        return e*x-p*y,p*x+e*y,z
    return f

def cut(w,h,k):
    x,y=w*.5,h*.5
    return [(-x+k,-y),(x-k,-y),(x,-y+k),(x,y-k),(x-k,y),(-x+k,y),(-x,y-k),(-x,-y+k)]

def slab(w,h,top,bottom):
    x,y=w*.5,h*.5
    return [(-x+bottom,-y),(x-bottom,-y),(x,-y+bottom),(x,y-top),
            (x-top,y),(-x+top,y),(-x,y-top),(-x,-y+bottom)]

def inset(path,r):
    result=[]
    for i,b in enumerate(path):
        u=unit(sub(b,path[i-1]))
        v=unit(sub(path[(i+1)%len(path)],b))
        d=r/max(.35,1+dot(u,v))
        result.append(add(b,(-(u[1]+v[1])*d,(u[0]+v[0])*d)))
    return result

def triangles(path):
    remaining=list(range(len(path)))
    while len(remaining)>3:
        for i,b in enumerate(remaining):
            a,c=remaining[i-1],remaining[(i+1)%len(remaining)]
            if turn(path[a],path[b],path[c])<=1e-7: continue
            if any(min(turn(path[a],path[b],path[k]),turn(path[b],path[c],path[k]),
                       turn(path[c],path[a],path[k]))>=-1e-8 for k in remaining if k not in (a,b,c)):
                continue
            yield a,b,c
            remaining.pop(i)
            break
        else:
            raise ValueError(f"Non-simple polygon {path}")
    yield tuple(remaining)

class Part:
    def __init__(self,role,pivot):
        self.role=role
        self.pivot=pivot
        self.vertices=OrderedDict()
        self.index=[]
    def face(self,points,material,norm=None):
        n=unit(cross(sub(points[1],points[0]),sub(points[2],points[0])))
        if norm is not None and dot(n,norm)<0:
            points=tuple(reversed(points))
            n=scale(n,-1)
        normals=tuple(round(c*127.) for c in n)
        ids=[]
        for p in points:
            key=tuple(round(c*Q) for c in sub(p,self.pivot))+normals+(material,)
            ids.append(self.vertices.setdefault(key,len(self.vertices)))
        for j in range(2,len(ids)):
            self.index.extend((ids[0],ids[j-1],ids[j]))
    def profile(self,path,cent,depth,base,bevel=.026,edge=None,back=None,rotation=(0,0,0)):
        """Chamfered designer outline; keep off-centre fragments as real separate shapes."""
        if area(path)<0: path=path[::-1]
        edge=base if edge is None else edge
        back=base if back is None else back
        r=euler(rotation)
        tab=depth*.5
        bevel=max(0,min(bevel,tab*.74))
        inner=inset(path,bevel) if bevel else path
        # Short manufactured mitres can disappear at an aggressive chamfer. Preserve the silhouette.
        while bevel>1e-5 and any(turn(path[i-1],path[i],path[(i+1)%len(path)]) *
                                  turn(inner[i-1],inner[i],inner[(i+1)%len(path)]) <= 0 for i in range(len(path))):
            bevel*=.60
            inner=inset(path,bevel)
        rev=tuple(scale(r((0.,0.,1.)),k) for k in (-1,1))
        def xyz(p,z): return add(cent,r((p[0],p[1],z)))
        rings=[[xyz(p,z) for p in poly] for poly,z in (
            (inner,-tab), (path,-tab+bevel), (path,tab-bevel), (inner,tab))]
        for a,b,c in triangles(inner):
            self.face([rings[0][i] for i in (a,b,c)],base,rev[0])
            self.face([rings[3][i] for i in (a,b,c)],back,rev[1])
        for i in range(len(path)):
            j=(i+1)%len(path)
            if bevel:
                self.face([rings[0][i],rings[0][j],rings[1][j],rings[1][i]],edge)
                self.face([rings[2][i],rings[2][j],rings[3][j],rings[3][i]],edge)
            self.face([rings[1][i],rings[1][j],rings[2][j],rings[2][i]],back)
    def box(self,pos,size,base,bevel=.02,edge=None,back=None,rotation=(0,0,0)):
        w,h,z=size
        self.profile(cut(w,h,min(w,h)*.14),pos,z,base,min(bevel,min(w,h)*.24),edge,back,rotation)
    def tube(self,path,radius,material,side_count=7,vertical=(0,0,1),ribbon=None,caps=True):
        """Triangulated sweep; path may turn through several planes."""
        rings=[]
        for i,pos in enumerate(path):
            forward=unit(sub(path[min(i+1,len(path)-1)],path[max(0,i-1)]))
            north=unit(cross(forward,vertical if abs(dot(forward,vertical))<.97 else (0,1,0) if abs(forward[1])<.97 else (1,0,0)))
            east=unit(cross(north,forward))
            rings.append([add(pos,add(scale(east,radius*cos(2*pi*k/side_count)),
                                       scale(north,radius*sin(2*pi*k/side_count)))) for k in range(side_count)])
        for i in range(len(rings)-1):
            for j in range(side_count):
                k=(j+1)%side_count
                a,b,c,d=rings[i][j],rings[i+1][j],rings[i+1][k],rings[i][k]
                sd=sub(lerp(a,c,.5),lerp(path[i],path[i+1],.5))
                ink=material if ribbon is None or j%side_count not in (0,1) else ribbon
                self.face((a,b,c),ink,sd)
                self.face((a,c,d),ink,sd)
        if caps:
            self.face(rings[0],material,sub(path[0],path[1]))
            self.face(rings[-1],material,sub(path[-1],path[-2]))
    def bar(self,a,b,w,ink,edge=None):
        self.tube([a,b],w,ink,6,ribbon=edge)
    def ring(self,center,rad,wide,deep,start,stop,material,edge,rotation=(0,0,0),flatten=1.,n=None):
        """Flat hard-faced raceway; open ends are actually capped, no crossed flat torus."""
        n=n or max(7,round(abs(stop-start)/9))
        r=euler(rotation)
        w,d=wide*.5,deep*.5
        chamfer=min(w,d)*.45
        section=[(-w+chamfer,-d),(w-chamfer,-d),(w,-d+chamfer),(w,d-chamfer),
                 (w-chamfer,d),(-w+chamfer,d),(-w,d-chamfer),(-w,-d+chamfer)]
        strips=[]
        for i in range(n+1):
            a=radians(start+(stop-start)*i/n)
            strips.append([add(center,r(((rad+x)*cos(a),(rad+x)*sin(a)*flatten,z))) for x,z in section])
        for i in range(n):
            for j in range(8):
                k=(j+1)%8
                a,b,c,d=strips[i][j],strips[i+1][j],strips[i+1][k],strips[i][k]
                if stop < start: a,b,c,d=b,a,d,c
                face=edge if j in (1,3,5,7) else material
                self.face((a,b,c,d),face)
        if abs(stop-start)<359.1:
            self.face(strips[0][::-1],edge)
            self.face(strips[-1],edge)
    def line(self,a,b,w,ink):
        d=unit((-b[1]+a[1],b[0]-a[0]))
        q=(d[0]*w/2,d[1]*w/2,0)
        self.face((add(a,q),add(b,q),sub(b,q),sub(a,q)),ink,(0,0,-1))
    def save(self,f):
        n,m=len(self.vertices),len(self.index)
        if not(3<=n<=65535 and m>=3 and m%3==0):
            raise ValueError(f"Malformed role {self.role}: {n}, {m}")
        f.write(struct.pack('<BhhhII',self.role,*(round(c*Q) for c in self.pivot),n,m))
        for v in self.vertices:
            f.write(struct.pack('<hhhbbbB',*v))
        f.write(struct.pack(f'<{m}H',*self.index))

# Compact geometric smallcaps are engraved as actual game mesh, not raster stickers.
FONT={
    "A":("0014234440","1434"),"C":("454504010040","440514010040"),"D":("00053544413000",),
    "E":("45050040","0232"),"F":("000545","0232"),"G":("4505010040414222",),
    "H":("0005","4045","0242"),"I":("0040","0545","2025"),
    "K":("0005","0245","1340"),"L":("050040",),"M":("0005234540",),
    "N":("00054045",),"O":("010415354441301001",),"P":("00053544433202",),
    "R":("00053544433202","2240"),"S":("450504033241403000",),
    "T":("0545","2520"),"U":("050110304145",),"V":("052045",),"W":("0510233045",),
    "X":("0540","0045"),"Y":("052345","2320"),"Z":("05450040",),
    "0":("010415354441301001",),"1":("152520","0040"),
    "2":("0445354543311040",),"3":("054543242243414000",),
    "4":("050242","4540"),"5":("4505033241403000",),
    "6":("451504011040413202",),"7":("054530",),
    "8":("044535444332031010304142320304",),"9":("0204153544413000","0242"),
}

def stencil(part,txt,pos,height,ink,center=False,weight=.43,rotation=(0,0,0)):
    s=height/5
    r=euler(rotation)
    for i,ch in enumerate(txt):
        x0=(i-(len(txt)-1)*.5 if center else i)*s*5.75
        for poly in FONT.get(ch,()):
            points=[add(pos,r((x0+(int(poly[j])-2)*s,(int(poly[j+1])-2.5)*s,0)))
                    for j in range(0,len(poly),2)]
            for a,b in zip(points,points[1:]):
                if a==b: continue
                d=unit(cross(sub(b,a),r((0,0,1))))
                d=scale(d,s*weight*.5)
                part.face((add(a,d),add(b,d),sub(b,d),sub(a,d)),ink,r((0,0,-1)))

def bore(part,pos,r,axis=(0,0,1),dark=I,rim=B):
    x,y,z=pos
    r0=tuple(c*.024 for c in axis)
    part.tube([sub(pos,r0),add(pos,r0)],r,rim,9)
    part.tube([pos,add(pos,scale(axis,.030))],r*.58,dark,9)


def epoch_anchor():
    body, outer, index = Part(STATIC,(0,0,0)),Part(TURN,(0,-.10,.35)),Part(WITNESS,(0,-.10,-.23))
    # Fixed bearing pedestal and the asymmetric yoke that never follows the chronal phase.
    body.profile(slab(2.66,.40,.12,.15),(0,-1.90,.39),.65,G,.07,M,I,(0,0,-2))
    body.profile(slab(2.35,.21,.07,.10),(0,-1.69,.38),.59,A,.035,C,G,(0,0,-2))
    body.profile(cut(2.24,.223,.048),(0,-1.986,-.20),.16,T,.024,B,I,(0,0,-2))
    stencil(body,"EPOCH ANCHOR",(0,-1.986,-.286),.139,N,True,.49,(0,0,-2))
    for a,b in (((-.94,-1.76,.42),(-1.14,-.22,.53)),((1.07,-1.76,.39),(1.18,.46,.70)),((.92,.29,.63),(.47,1.88,.71))):
        body.bar(a,b,.095,G,M)
        body.bar(add(a,(0,-.01,-.068)),add(b,(0,-.01,-.068)),.018,V,L)
    for x,y,z in ((-1.13,-.21,.42),(1.17,.44,.56),(.49,1.91,.65)):
        body.profile(cut(.37,.30,.065),(x,y,z),.26,G,.04,E,T,(0,0,21))
        bore(body,(x,y,z-.145),.12,(0,0,-1),I,V)
    # Mixed bronze races; nonconcentric curves leave a negative-space break across the stone.
    for j,(r,a,b,tilt,asp) in enumerate(((1.19,-146,172,(11,-17,-18),1.53),
                                          (1.32,32,307,(-14,21,22),1.28),
                                          (1.13,-41,179,(32,17,-15),1.31))):
        target=outer if j<2 else index
        zp=.15+j*.09 if j<2 else -.08
        target.ring((0,-.10,zp),r,.132 if j!=2 else .100,.115,a,b,B,V,tilt,asp)
        target.ring((0,-.10,zp-.05),r-.023,.029,.037,a+2,b-2,T,L,tilt,asp)
        rf=euler(tilt)
        for k in range(9):
            t=(a+5+(b-a-10)*k/8)*pi/180
            p=add((0,-.10,zp),rf((r*cos(t),asp*r*sin(t),-.077)))
            target.box(p,(.07,.053,.047),R if k in (2,7) and j==0 else E,.008,L,T,(tilt[0],tilt[1],tilt[2]+t*180/pi))
    # Delaminated ceramic cross section: the void is the silhouette, not a texture seam.
    pieces=[
        ([(-.42,-.48),(-.14,-.61),(.34,-.35),(.52,-.10),(.35,.31),(.62,.55),(.37,.79),(-.48,.61),(-.63,.21)],(-.27,.72,-.37),(14,-15,-9),.29,C),
        ([(-.59,-.36),(-.31,-.47),(.49,-.17),(.64,.18),(.16,.11),(-.02,.28),(-.43,.11),(-.68,.33)],(.12,-.02,-.42),(-11,12,11),.30,A),
        ([(-.35,-.36),(.27,-.29),(.62,.08),(.37,.31),(.11,.21),(-.19,.33),(-.50,.07)],(-.30,-.73,-.27),(11,19,-14),.39,C),
        ([(-.33,-.44),(.16,-.31),(.39,.07),(.22,.36),(-.22,.21),(-.40,.02)],(-.62,.25,-.78),(12,8,33),.21,H),
        ([(-.15,-.23),(.22,-.25),(.35,.02),(.14,.21),(-.18,.24),(-.28,-.02)],(.45,.89,-.61),(-7,21,-34),.16,A),
    ]
    for k,(poly,pos,rot,depth,tone) in enumerate(pieces):
        # Three different cut depths behind the pale cap expose graphite and warm ceramic laminations.
        for j in range(3):
            drift=euler(rot)((.022*j,-.023*j,j*.075))
            outer.profile([scale(p,1-.046*j) for p in poly],add(pos,drift),depth-.038*j,
                          tone if j==0 else F if j==1 else G,.037 if j==0 else .017,H if j==0 else A,F if j<2 else T,rot)
        if k<3:
            r=euler(rot)
            points=[add(pos,r((x,y,-depth*.5-.004))) for x,y in ((-.33,.01),(-.14,.13),(.02,.07),(.14,.16),(.23,.17))]
            outer.tube(points,.0096,I2,5)
            for j in range(3):
                p=add(pos,r((-.24+j*.12,-.10+j*.12,-depth*.5-.004)))
                outer.box(p,(.047,.024,.009),T,.003,L,M,rot)
    for j,(x,z) in enumerate(((-.65,-.42),(.57,-.33),(.13,.23))):
        for k in range(2):
            index.bar((x,-1.38+k*.11,z),(x+.13,-1.16+k*.11,z+.12),.021,V,L)
    return [body,outer,index]

def paper(part,center,width,height,twist,stock,seed,fold=.125):
    rng=Random(seed)
    r=euler(twist)
    def sample(u,v):
        x=(u-.5)*width + (v-.5)*.087
        y=(v-.5)*height
        z=fold*(sin(u*6.5+v*2.9)*.49 + (v-.40)**2*.8)
        return add(center,r((x,y,z)))
    # Engraving/typing follows the folded surface, avoids a planar decal hovering above it.
    for i in range(5):
        for j in range(8):
            a,b,c,d=(sample(i/5,j/8),sample((i+1)/5,j/8),sample((i+1)/5,(j+1)/8),sample(i/5,(j+1)/8))
            ink=stock if (i*7+j+seed)%11 else H
            n=unit(cross(sub(c,b),sub(a,b)))
            part.face((a,c,b),ink,scale(n,-1))
            part.face((a,d,c),ink,scale(n,-1))
            lift=scale(n,.007)
            part.face(tuple(add(p,lift) for p in (a,b,c)),X,n)
            part.face(tuple(add(p,lift) for p in (a,c,d)),X,n)
    def stroke(u,v,w,amount,ink):
        extended=[u+j*(w-u)/5 for j in range(6)]
        off=r((0,0,-.006))
        for a,b in zip(extended[:-1],extended[1:]):
            part.face((add(sample(a,v),off),add(sample(b,v),off),add(sample(b,v+amount),off),
                       add(sample(a,v+amount),off)),ink,r((0,0,-1)))
    for row in range(6 if width>.39 else 3):
        v=.14+row*.1
        stroke(.13,v,rng.uniform(.65,.90),.012,I2)
    stroke(.13,.82,.69,.038,Y)
    stroke(.13,.76,.45,.018,R if seed%3==0 else G)
    if seed%3==1:
        stroke(.62,.18,.85,.041,Y)
    edge=sample(.07,.95)
    part.tube([edge,sample(.12,.95),sample(.12,.89),sample(.07,.89)],.007,L,5)

def record_stack():
    back=Part(STATIC,(0,0,0))
    trays=Part(INDEX,(0,.05,.36))
    lifted=Part(LEAF,(.56,1.01,-.31))
    back.profile(cut(2.61,.24,.074),(0,2.14,.40),.78,I,.045,M,G,(0,0,-4))
    back.profile(cut(2.35,.36,.10),(0,1.91,.33),.56,G,.042,E,T,(0,0,-4))
    back.profile(cut(2.09,.255,.045),(-.067,2.10,.001),.077,A,.014,L,M,(0,0,-4))
    stencil(back,"RECORD STACK",(-.067,2.10,-.044),.135,I,True,.49,(0,0,-4))
    for x in (-1.07,1.03):
        back.bar((x,1.92,.45),(.81*x,.97,.47),.041,V,B)
        back.bar((x,1.92,.54),(.57*x,.18,.66),.035,M,V)
        back.bar((.81*x,.96,.47),(.77*x,-1.43,.45),.031,T,B)
        for j in range(5):
            y=1.12-j*.64
            back.box((x*.78,y,.44),(.15,.12,.18),M,.02,B,T,(0,0,12*x))
    back.profile(cut(.71,.38,.102),(0,-1.86,.44),.69,G,.044,M,I)
    back.ring((0,-1.94,.41),.357,.102,.116,0,360,T,V,(85,0,0))
    back.ring((0,1.67,.42),.46,.117,.116,0,360,B,L,(90,0,0))
    back.tube([(0,-1.79,.42),(0,1.89,.42)],.169,M,10,ribbon=V)
    for j in range(12):
        y=-1.75+j*.29
        back.ring((0,y,.42),.178,.071,.101,0,360,T,B,(90,0,0),n=12)
    def cord(t,dist=.81,shift=0):
        return (dist*cos(t+shift),-1.58+t/(pi*3.0)*3.12,.36+dist*.68*sin(t+shift))
    # A real helix of fork-like shelf carriers around alternating bronze and dark guide rails.
    for shift in (0,pi):
        points=[cord(j*pi*3.0/75,.794,shift) for j in range(76)]
        trays.tube(points,.041,V,7,ribbon=L)
        trays.tube([add(p,(0,.118,.015)) for p in points],.027,M,6,ribbon=B)
    for j in range(12):
        t=j*pi*2.87/11
        side=0 if j%2==0 else pi
        pos=cord(t,.94,side)
        yaw=-72*cos(t+side)
        roll=9*sin(t+side)-2
        tilt=72+6*cos(t+side)
        rot=(tilt,yaw,roll)
        box=trays
        for k in range(2):
            box.profile([(-.31,-.18),(.25,-.18),(.34,-.06),(.38,.17),(.08,.223),(-.102,.175),(-.26,.26),(-.41,.09)],
                       add(pos,(0,k*.088,0)),.072,I if k==0 else A,.023,B if k==0 else H,T,rot)
        front=add(pos,(.056*cos(t+side),.128,-.19))
        box.box(front,(.36,.15,.10),I,.025,M,T,(8,yaw,roll))
        box.box(add(front,(0,.00,-.061)),(.295,.094,.021),P if j%3 else X,.006,A,G,(8,yaw,roll))
        # Sliders carved into the racks and areas of bare dark track left between cases.
        near=add(pos,(-.16,-.11,-.142))
        box.bar(near,add(near,(.37,.01,.17)),.019,V,L)
        box.bar(add(pos,(.05,-.08,.25)),(0,pos[1]-.11,.42),.022,G,B)
        if j in (0,2,3,5,7,8,10,11):
            p=add(pos,(.05*sin(t),.33,-.16))
            paper(box,p,.42+j%3*.085,.52,(8,-25*sin(t),13*cos(t)),(P,X,Qp)[j%3],j,.1)
    # Loose sheets frozen at different points of the same escape path, above the cases.
    clouds=(
        ((.23,1.23,-.59),.54,.66,(11,31,-14),P),
        ((.85,1.04,-.71),.47,.62,(-28,-11,24),X),
        ((1.13,.69,-.38),.45,.61,(37,28,40),Qp),
        ((1.29,.36,-.03),.36,.45,(-21,-43,34),P),
        ((.89,.45,-.88),.32,.50,(20,14,-8),H),
        ((-.12,1.41,-.59),.31,.36,(7,-14,-11),X),
        ((.62,1.50,-.30),.42,.57,(29,32,22),Qp),
        ((1.04,1.23,-.14),.52,.45,(39,12,70),P),
        ((.42,1.73,.00),.37,.45,(48,37,14),H),
    )
    for j,(xy,w,h,tilt,stock) in enumerate(clouds):
        paper(lifted,xy,w,h,tilt,stock,51+j,.092)
    # Central runner is visible through the negative space, including side access to the open shelves.
    back.box((-.84,-1.90,.35),(.42,.24,.57),T,.036,B,I,(0,0,-12))
    back.box((.88,-1.77,.36),(.37,.18,.43),G,.031,E,I,(0,0,16))
    return [back,trays,lifted]

def pause_register():
    main=Part(STATIC,(0,0,0))
    carrier=Part(WITNESS,(.07,.23,.5))
    slips=Part(LEAF,(-.31,.85,-.26))
    # Factory ashlar removed along an irregular diagonal. The finish remains on the remaining ribs.
    p=[(-1.51,.08),(-1.27,-.32),(-.93,-.38),(-.69,-.10),(-.29,-.36),(.29,-.11),(.57,-.40),
       (1.26,-.20),(1.53,.20),(1.46,1.45),(1.21,1.73),(-1.22,1.88),(-1.57,1.55)]
    main.profile(p,(0,-.37,.52),.36,G,.07,E,T)
    main.profile(cut(2.85,.395,.112),(0,1.53,.50),.73,I,.051,M,T,(0,0,-7))
    main.profile(cut(2.62,.215,.049),(-.07,1.54,.113),.072,B,.012,L,M,(0,0,-7))
    main.profile(cut(2.36,.35,.046),(.015,1.55,.04),.084,I,.017,V,T,(0,0,-7))
    stencil(main,"PAUSE REGISTER",(.015,1.55,-.010),.128,N,True,.49,(0,0,-7))
    # Blank cassettes; the room provides the actual two-digit split-flap mesh in front.
    for x in (-.57,.57):
        main.profile(cut(.99,1.18,.117),(x,.34,.23),.62,T,.06,B,I)
        main.profile(cut(.815,1.07,.068),(x,.34,-.13),.233,G,.026,E,I)
        for y in (.084,.608):
            main.profile(cut(.735,.479,.035),(x,y,-.29),.089,I,.013,M,G)
            main.box((x,y-.238,-.319),(.648,.023,.040),M,.006,L,T)
        for j in (-1,1):
            x0=x+j*.431
            bore(main,(x0,.34,-.255),.083,(0,0,-1),I,B)
        main.box((x,-.325,-.024),(.81,.13,.21),G,.023,M,T)
        main.box((x,-.329,-.143),(.48,.065,.067),R,.013,V,I)
        stencil(main,"FL" if x<0 else "R", (x,-.33,-.178),.054,N,True)
    # Peripheral ledger trays, hand bent, with loose vanes attached to their hinge shafts.
    chips=([
        (-.33,-1.10),(.20,-1.16),(.26,-.91),(.002,-.83),(.26,-.47),(.19,-.31),(-.31,-.26),(-.45,-.64),(-.42,-.99)
    ],[
        (-.33,.18),(.39,-.08),(.41,.22),(.18,.51),(.34,.59),(.09,1.14),(-.40,1.13),(-.53,.72)
    ],[
        (-.27,-1.13),(.22,-1.14),(.33,-.81),(.19,-.57),(.33,-.41),(-.06,-.35),(-.20,-.40),(-.37,-.82)
    ],[
        (-.5,-.53),(.04,-.83),(.24,-.75),(.79,-.81),(.84,-.53),(.54,-.25),(.20,-.34),(-.27,-.194),(-.50,-.27)
    ])
    for j,(path,pos,tilt,depth) in enumerate(zip(chips,((-.99,.53,-.066),(-.98,.36,.21),(1.11,.51,.073),(.48,-.62,.18)),
                                                ((8,-24,16),(15,13,-7),(-19,17,-14),(24,11,10)),(.22,.19,.25,.17))):
        main.profile(path,pos,depth,C if j in (0,3) else A,.040,H,F,tilt)
        local=euler(tilt)
        for k in range(3):
            a=add(pos,local((-.11+k*.05,-.65+j*.12,-depth*.5-.009)))
            b=add(pos,local((.02+k*.05,-.74+j*.12,-depth*.5-.009)))
            main.tube([a,b],.009,I2,5)
    # Fine teeth have two distinct layers; dressed wiring, never a bright effect.
    for j in range(4):
        x=-1.02+j*.33
        y=-1.48+abs(j-1.7)*.10
        main.tube([(x,y,.22),(x+.03,y-.138,.51),(x+.19,y-.108,.70),(x+.51,y+.26,.73)],.029,T,7,ribbon=L)
        main.tube([(x+.01,y,.17),(x+.08,y-.105,.40),(x+.25,y-.043,.52),(x+.63,y+.14,.57)],.016,M,6,ribbon=V)
    for k,(x,y,z) in enumerate(((-1.02,-1.29,-.063),(-.68,-1.39,-.16),(-.36,-1.27,-.35),
                                (.06,-1.19,-.49),(.39,-1.17,-.37),(.73,-1.01,-.44),(1.07,-1.21,-.26))):
        yaw=(-11+k*6)%24-12
        pitch=8-k*7
        main.bar((x-.15,y,z+.09),(x+.14,y,z+.09),.031,T,V)
        carrier.profile(slab(.28,.304,.06,.015),(x,y,z),.09,I,.013,E,T,(pitch,yaw,10-k*4))
        carrier.profile(slab(.23,.197,.032,.018),(x,y+.012,z-.054),.029,A if k%3 else X,.007,L,M,(pitch,yaw,10-k*4))
    for k,pts in enumerate((
        ((-1.05,-1.52,.64),(-.62,-1.83,.67),(-.01,-1.90,.71),(.41,-1.63,.51)),
        ((.1,-1.64,.51),(.45,-1.90,.39),(.76,-1.78,.44),(.93,-1.59,.58)),
        ((-.93,.64,.33),(-1.24,.49,.59),(-1.24,-.99,.58),(-.91,-1.54,.38)),
        ((1.04,.48,.51),(1.29,.27,.66),(1.32,-.91,.66),(1.07,-1.54,.33)),
    )):
        main.tube(list(pts),.029,T,7,ribbon=L if k in (1,3) else E)
    for j,(x,y,z,rot) in enumerate((
        (-1.27,.68,-.37,(-11,21,-14)),(-.83,1.08,-.31,(-36,13,12)),
        (-.45,1.14,-.59,(40,33,-18)),(.38,.98,-.61,(-24,-21,28)),(.91,.93,-.27,(19,-24,-21))
    )):
        # Half-flaps are dry graphite and stamped papers, tumbling out of volume in still time.
        slips.profile(slab(.294,.224,.024,.015),(x,y,z),.046,G,.009,M,V,rot)
        slips.profile(slab(.221,.073,.016,.011),(x+.01,y,z-.029),.018,X if j%2 else A,.003,L,M,rot)
    main.box((-.29,-1.64,.37),(.89,.26,.31),G,.039,V,I,(0,0,-5))
    stencil(main,"INDEX",(-.29,-1.64,.205),.099,N,True,.43,(0,0,-5))
    return [main,carrier,slips]

BUILD = {"Epoch Anchor": epoch_anchor, "Record Stack": record_stack, "Pause Register": pause_register}
MAX_EXTENT=(1.85,2.42,1.34)

def write(path,parts):
    with open(path,'xb') as f:
        f.write(struct.pack('<4sB',b'MXE2',len(parts)))
        for mesh in parts:
            mesh.save(f)
    print(f"{path.stem:16} {sum(len(p.index)//3 for p in parts):7} triangles | {len(parts)} layers | {path.stat().st_size:,} B")

def build(out):
    if out.exists() and any(out.iterdir()):
        raise FileExistsError(f"Won't overwrite files in {out}; use an empty output folder.")
    out.mkdir(parents=True,exist_ok=True)
    for name,design in BUILD.items():
        write(out/(name+'.bytes'),design())

if __name__=="__main__":
    if len(sys.argv)!=2:
        raise SystemExit("Specify an empty export directory, separate from the running Unity project.")
    build(Path(sys.argv[1]))
