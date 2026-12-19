"""Authored MERIDIAN silhouettes. Emits the same compact display meshes as the runtime reads.
Run with standard Python 3 (no dependencies). All geometry is purely decorative game art.
Art space: X right, Y up, Z forward; the nominal 1000 unit frame becomes 1 in the scene.
"""
from collections import defaultdict
from math import cos, sin, sqrt, pi
from pathlib import Path
import struct
import sys

(VOID, INK, SLATE, STEEL, SATIN, BONE, WHITE, PAINT, BRASS, AMBER, AQUA,
 BLUE, HOT, LIVE, GLASS, HAZE, STATIC, ECHO, SHADE, RIM) = range(20)
(BODY, FLIP, CELL, SPIN, VEIL) = range(5)

# The LOD is authored, never decimated: only visible profiles carry secondary bevels.
def diff(a,b):
    return tuple(i-j for i,j in zip(a,b))

def cross(a,b):
    return (a[1]*b[2]-a[2]*b[1], a[2]*b[0]-a[0]*b[2], a[0]*b[1]-a[1]*b[0])

def dot(a,b):
    return sum(i*j for i,j in zip(a,b))

def unit(a):
    s = sqrt(dot(a,a))
    if s < .00001:
        raise ValueError(f'Collapsed edge {a}')
    return tuple(i/s for i in a)

def ccw(a,b,c):
    return (b[0]-a[0])*(c[1]-a[1])-(b[1]-a[1])*(c[0]-a[0])

def inset(path, dist):
    out=[]
    for i,b in enumerate(path):
        ax,ay=unit(diff(b,path[i-1]))
        bx,by=unit(diff(path[(i+1)%len(path)],b))
        scale=dist/max(.35,1+ax*bx+ay*by)
        out.append((b[0]-(ay+by)*scale,b[1]+(ax+bx)*scale))
    return out

def triangulate(path):
    ids=list(range(len(path)))
    while len(ids)>3:
        for i,b in enumerate(ids):
            a,c=ids[i-1],ids[(i+1)%len(ids)]
            if ccw(path[a],path[b],path[c])<=.0001:
                continue
            if any(min(ccw(path[a],path[b],path[k]),ccw(path[b],path[c],path[k]),
                       ccw(path[c],path[a],path[k]))>=-.0001 for k in ids if k not in (a,b,c)):
                continue
            yield a,b,c
            ids.pop(i)
            break
        else:
            raise ValueError(f'Invalid bevel {path}')
    yield tuple(ids)

class Part:
    def __init__(self):
        self.verts={}
        self.tri=[]

    def face(self,points,material,normal):
        normal0=unit(cross(diff(points[1],points[0]),diff(points[2],points[0])))
        if dot(normal0,normal)<0:
            points=points[::-1]
            normal0=tuple(-v for v in normal0)
        n=tuple(round(v*127) for v in normal0)
        ids=[]
        for p in points:
            key=tuple(round(c*32) for c in p)+n+(material,)
            ids.append(self.verts.setdefault(key,len(self.verts)))
        for i in range(2,len(ids)):
            self.tri.extend((ids[0],ids[i-1],ids[i]))

    def save(self,f):
        if len(self.verts)>65535 or not self.tri:
            raise ValueError('Mesh outside bounds')
        f.write(struct.pack('<II',len(self.verts),len(self.tri)))
        for v in self.verts:
            f.write(struct.pack('<hhhbbbB',*v))
        f.write(struct.pack(f'<{len(self.tri)}H',*self.tri))

def start():
    global sections,layer
    sections=defaultdict(Part)
    layer=BODY

def batch(k):
    global layer
    layer=k

def save(path):
    path.parent.mkdir(exist_ok=True,parents=True)
    with path.open('wb') as f:
        f.write(b'MRD2'+bytes([len(sections)]))
        for key,part in sorted(sections.items()):
            f.write(bytes([key]))
            part.save(f)
    print(f'{path.stem:16} {sum(len(p.tri)//3 for p in sections.values()):5} tris | '
          f'{len(sections)} groups | {path.stat().st_size/1024:.1f} KiB')

# Profiles occupy the Y/Z plane unless otherwise noted. Shape detail is independent
# on the two outer faces; major body silhouettes are continuous across them.
def profile(path,lo,hi,mat,bevel=0,axis=0):
    lo,hi=sorted((lo,hi))
    def pt(p,d):
        u,v=p
        return (d,v,u) if axis==0 else (u,d,v) if axis==1 else (u,v,d)
    if sum(ccw((0,0),path[i-1],p) for i,p in enumerate(path))<0:
        path=path[::-1]
    b=min(bevel,(hi-lo)*.43)
    while b>.15:
        cap=inset(path,b)
        if all(dot(diff(p,cap[i-1]),diff(path[i],path[i-1]))>.02 for i,p in enumerate(cap)):
            break
        b*=.5
    else:
        cap=path
        b=0
    body=sections[layer]
    for tri in triangulate(cap):
        for d,s in ((lo,-1),(hi,1)):
            body.face([pt(cap[k],d) for k in tri],mat,pt((0,0),s))
    for j,p in enumerate(path):
        i=j-1
        e=diff(p,path[i])
        side=(e[1],-e[0])
        body.face([pt(path[i],lo+b),pt(p,lo+b),pt(p,hi-b),pt(path[i],hi-b)],mat,pt(side,0))
        if b:
            for d,s in ((lo,-1),(hi,1)):
                body.face([pt(path[i],d-s*b),pt(p,d-s*b),pt(cap[j],d),pt(cap[i],d)],mat,pt(side,s))

def sides(path,a,b,mat=BONE,bevel=3):
    for sign in (-1,1):
        profile(path,sign*a,sign*b,mat,bevel)

def core(path,w,mat=INK,b=5):
    profile(path,-w,w,mat,b)

def boxpath(u0,u1,v0,v1,c):
    u0,u1=sorted((u0,u1))
    v0,v1=sorted((v0,v1))
    c=min(c,.45*(u1-u0),.45*(v1-v0))
    if c<=0:
        return [(u0,v0),(u1,v0),(u1,v1),(u0,v1)]
    return [(u0+c,v0),(u1-c,v0),(u1,v0+c),(u1,v1-c),(u1-c,v1),(u0+c,v1),(u0,v1-c),(u0,v0+c)]

def trim(z0,z1,y0,y1,x0,x1,m,c=3,b=1):
    sides(boxpath(z0,z1,y0,y1,c),x0,x1,m,b)

def slab(z0,z1,y0,y1,w,m=INK,c=5,b=3):
    core(boxpath(z0,z1,y0,y1,c),w,m,b)

def cap(z0,z1,w,h,m=INK,y=0,c=6,b=2):
    profile(boxpath(-w,w,y-h,y+h,c),z0,z1,m,b,2)

def ring(z0,z1,r,q,m,y=0,x=0,n=24,b=1.5,a=0,span=360):
    # Lathed bands and partial arcs. Endcaps close the arcs, not the aperture.
    z0,z1=sorted((z0,z1))
    b=min(.35*(z1-z0),.35*(r-q),b)
    closed=span==360
    def p(i,rad,z):
        t=(a+span*i/n)*pi/180
        return (x+cos(t)*rad,y+sin(t)*rad,z)
    bands=[(q,z0+b),(q+b,z0),(r-b,z0),(r,z0+b),(r,z1-b),(r-b,z1),(q+b,z1),(q,z1-b)] if b else [(q,z0),(r,z0),(r,z1),(q,z1)]
    part=sections[layer]
    for j,(r1,d1) in enumerate(bands):
        r0,d0=bands[j-1]
        for i in range(n):
            angle=(a+span*(i+.5)/n)*pi/180
            out=((d1-d0)*cos(angle),(d1-d0)*sin(angle),r0-r1)
            part.face([p(i,r0,d0),p(i+1,r0,d0),p(i+1,r1,d1),p(i,r1,d1)],m,out)
    if not closed:
        for i,sig in ((0,-1),(n,1)):
            t=(a+span*i/n)*pi/180
            part.face([p(i,rad,z) for rad,z in bands],m,(-sig*sin(t),sig*cos(t),0))

def belt(z0,z1,r,m,x=0,y=0,n=16,b=1.5):
    path=[(x+r*cos(2*pi*(i+.5)/n),y+r*sin(2*pi*(i+.5)/n)) for i in range(n)]
    profile(path,z0,z1,m,b,2)

def pins(x,*coords,r=3):
    for z,y in coords:
        p=[(z+r*cos(i*pi/3),y+r*sin(i*pi/3)) for i in range(6)]
        sides(p,x-.2,x+.65,STEEL,0)
        p=[(z+.61*r*cos(i*pi/3),y+.61*r*sin(i*pi/3)) for i in range(6)]
        sides(p,x+.65,x+1,VOID,0)

def ribbon(path,w,mat):
    # Four-sided filament, or the cold spine of an electrical effect.
    part=sections[layer]
    last=None
    for i,p in enumerate(path):
        along=unit(diff(path[min(len(path)-1,i+1)],path[max(0,i-1)]))
        up=unit(cross(along,(1,0,0)))
        right=unit(cross(up,along))
        rim=[tuple(p[k]+(a*up[k]+b*right[k])*w for k in range(3)) for a,b in ((1,0),(0,1),(-1,0),(0,-1))]
        if last:
            for j in range(4):
                outward=tuple(rim[j][k]+rim[j-1][k]-2*p[k] for k in range(3))
                part.face([last[j-1],last[j],rim[j],rim[j-1]],mat,outward)
        last=rim

def bars(z,y,x,h=24,m=INK):
    for s in (-1,1):
        for i in range(3):
            c=z+(i-1)*h*.55*s
            band=[(c+s*h*u,y+h*v) for u,v in ((-.46,-.5),(-.035,-.5),(.46,.5),(.035,.5))]
            profile(band,s*(x+.1),s*(x+.7),m)

def chevron(z,y,x,h=11):
    for i in range(3):
        zi=z+i*h*.62
        p=[(zi,y),(zi+h*.35,y),(zi+h*.11,y+h),(zi-h*.24,y+h)]
        sides(p,x-.3,x+.24,VOID,0)

# Deliberately made from faces (not a borrowed font) so the serial never blurs with the UV atlas.
letters={
    'M':[[(-.38,0),(-.38,1),(0,.48),(.38,1),(.38,0)]],
    'E':[[(-.35,.5),(.24,.5)],[(.35,1),(-.35,1),(-.35,0),(.35,0)]],
    'I':[[(-.1,1),(.1,1)],[(0,1),(0,0)],[(-.1,0),(.1,0)]],
    'D':[[(-.35,0),(-.35,1),(.16,1),(.35,.8),(.35,.2),(.16,0),(-.35,0)]],
    'N':[[(-.35,0),(-.35,1),(.35,0),(.35,1)]],
    'A':[[(-.4,0),(-.34,.83),(-.22,1),(.26,1),(.4,.83),(.4,0)], [(-.32,.42),(.32,.42)]],
    'R':[[(-.38,0),(-.38,1),(.24,1),(.36,.86),(.36,.65),(.25,.5),(-.34,.5)],[(.04,.5),(.38,0)]],
    'C':[[(.35,.76),(.35,.91),(.25,1),(-.26,1),(-.36,.87),(-.36,.13),(-.26,0),(.25,0),(.35,.1),(.35,.22)]],
    '-':[[(-.29,.5),(.29,.5)]],
    '0':[[(-.24,0),(.24,0),(.35,.12),(.35,.88),(.22,1),(-.22,1),(-.35,.88),(-.35,.12),(-.24,0)]],
    '1':[[(-.22,.84),(.02,1),(.02,0)]],
    '3':[[(-.32,.95),(-.21,1),(.24,1),(.34,.88),(.34,.62),(.22,.5),(-.1,.5)],[(.22,.5),(.34,.4),(.34,.12),(.24,0),(-.25,0),(-.33,.08)]],
    '4':[[(-.33,1),(-.33,.39),(.35,.39)],[(.21,.82),(.21,0)]],
    '6':[[(.28,.96),(.22,1),(-.22,1),(-.34,.88),(-.34,.12),(-.22,0),(.22,0),(.34,.12),(.34,.44),(.22,.56),(-.28,.56)]],
    '7':[[(-.32,.82),(-.32,1),(.35,1),(.35,.83),(-.06,0)]],
    '9':[[(.32,.48),(-.22,.48),(-.34,.6),(-.34,.88),(-.22,1),(.22,1),(.34,.88),(.34,.12),(.22,0),(-.22,0),(-.31,.1)]],
}
def serial(code,z,y,x,h=13,m=INK):
    for s in (-1,1):
        for i,char in enumerate(code):
            for path in letters[char]:
                for a,b in zip(path,path[1:]):
                    u,v=unit(diff(b,a))
                    p=[]
                    for point,c,d in ((a,-1,1),(a,-1,-1),(b,1,-1),(b,1,1)):
                        px,py=point
                        py+=.075*(v*c+u*d)
                        px+=.075*(u*c-v*d)+.1*py+i-(len(code)-1)*.5
                        p.append((s*(x+.45),y+h*(py-.5),z+s*h*px))
                    sections[layer].face(p,m,(s,0,0))

def braces(start,end,height,style):
    slim=style==4
    # Rear flying buttress. A dark inner seam sits behind the tangerine heel.
    z=start
    e=end
    w=27 if slim else 34
    core([(z,40),(e+14,40),(e+37,16),(e+23,-8),(z+34,-8),(z+20,10)],w,SLATE,4)
    core([(z,40),(z+34,39),(z+24,-6),(z+46,height+26),(z+27,height),(z+8,height+18),(z-11,19)],w,INK,4)
    sides([(z-11,23),(z,41),(z+28,40),(z+18,-3),(z+38,height+24),(z+19,height+10),(z+7,height+19)],
           w-6,w+5,PAINT,3)
    sides([(z+26,37),(e+22,37),(e+44,17),(e+23,-14),(e-15,-14),(e-32,3),(z+31,3),(z+20,18)],
           w-3,w+4,BONE,3)
    core([(e-12,9),(e+58,9),(e+58,-25),(e+22,-50),(e-33,height+26),(e-23,height+9),(e-67,height+8),(e-76,height+36),(e-20,-41)],
         w-2,INK,5)
    sides([(e-15,-22),(e+21,-35),(e-37,height+41),(e-57,height+40)],w-3,w+1,SLATE,1.3)
    core([(z+34,height+48),(e-53,height+18),(e-47,height),(e-60,height-5),(z+21,height+19)],w-8,STEEL,3)
    sides([(z+36,height+51),(e-48,height+23),(e-36,height+4),(e-52,height-5),(z+22,height+21)],
          w-10,w+1,WHITE,2)
    bars(e-13,22,w+4,15)
    pins(w+4,(e+20,22),(z+40,26),r=2)
    pins(w+1,(z+41,height+32),(e-63,height+12),r=2.2)
    for k in range(4):
        trim(e-19-k*4,e+3-k*4,-59-14*k,-61-14*k,w+.6,w+1.5,VOID,0,0)
    # Each tail has its own architecture; model-specific recessed stripes face the camera.
    if style==4:
        core([(z+8,40),(z+32,48),(e-39,48),(e-16,40)],20,BONE,2)
        trim(z+39,e-50,19,32,w+3,w+5,WHITE,4)
        trim(z+80,e-61,20,24,w+5,w+6,SLATE,1,0)
        trim(z+45,z+76,21,24,w+5,w+6,LIVE,1,0)
        bars(z+88,29,w+6,7)
        cap(z+29,z+61,20,3,SLATE,47,3,1)
        slab(z+63,z+108,43,51,14,SATIN,3,1)
        slab(z+70,z+101,49,52,9,SLATE,3,1)
    elif style==6:
        core([(z+12,26),(z+26,51),(e-97,51),(e-42,31),(e-42,14),(e-71,-9),(z+31,-9)],w+5,BONE,4)
        trim(z+53,e-105,5,26,w+3,w+8,WHITE,4,2)
        serial('MERIDIAN',z+100,15,w+8,7.5)
        bars(e-89,20,w+5,19)
        slab(z+60,e-98,50,53,18,STEEL,4,1)
        for k in range(5): cap(z+67+k*15,z+74+k*15,18,2,SLATE,52,1,.6)
        pins(w+5,(z+42,30),(z+46,3),r=2)
    elif style==7:
        trim(z+11,z+49,-116,-4,30,38,PAINT,5)
        slab(z-7,z+20,-56,42,37,STEEL,5,4)
        for k in range(4):
            cap(z-8,z-3,21,3,BLUE,-43+k*13,1,.3)
        slab(z+44,z+115,32,69,32,BONE,6,3)
        trim(z+65,z+95,38,57,30,38,PAINT,4)
        slab(z+58,z+89,69,73,11,STEEL,2,1)
        cap(z+66,z+82,7,2,BLUE,73,1,.4)
    elif style==9:
        core([(z+10,24),(z+46,52),(z+108,51),(z+112,-2),(z+45,-18)],35,INK,4)
        sides([(z+14,21),(z+35,47),(z+104,47),(z+117,34),(z+84,-7),(z+31,-5)],33,41,BONE,3)
        bars(z+64,20,41,20)
        profile(boxpath(-25,25,z+24,z+103,8),48,54,SLATE,1,1)
        for i,k in enumerate((-11,0,11)):
            profile(boxpath(k-3,k+3,z+44,z+96,2),53,56,PAINT if i==1 else STEEL,1,1)
        pins(41,(z+34,22),(z+88,8),r=2)
    else:
        slab(z+22,e-12,7,47,41,SLATE,9)
        sides([(z+3,19),(z+38,51),(z+54,51),(z+58,16),(z+46,-25),(z+50,height+40),
               (z+32,height+29),(z+23,height+53)],35,44,PAINT,3)
        sides([(z+45,10),(e-46,19),(e-24,-3),(z+52,-14)],38,44,BONE,3)
        bars(z+135,4,44,12)
        slab(z+60,z+158,38,54,27,INK,4)
        for k in range(3):
            cap(z+70+k*21,z+77+k*21,25,2,AMBER,54,1,.7)
        pins(44,(z+67,0),(e-47,5),r=2)
    core([(e+46,-16),(e+66,-14),(e+51,-49),(e+28,-50),(e+37,-44)],14,PAINT,1.4)

def arch(z0,z1,height,base=51,ivory=False):
    a=height
    core([(z0,base),(z0+12,base+20),(z0+38,a),(z1-24,a),(z1,a-27),
          (z1,base),(z1-22,base),(z1-22,a-30),(z1-34,a-20),(z0+47,a-20),(z0+26,base)],24,INK,4)
    sides([(z0+12,base+21),(z0+42,a-1),(z1-26,a-1),(z1-6,a-25),(z1-8,a-36),
           (z1-33,a-13),(z0+46,a-13),(z0+20,base+15)],22,26,BONE if ivory else SLATE,1.6)
    trim(z0+43,z1-38,a-20,a-15,23,26,AMBER,1,0)
    pins(24,(z0+18,base+8),(z1-12,base+9),r=2.7)

def stack(end,radius=58,y=0):
    ring(end-39,end-13,radius,radius*.54,SLATE,y,n=16,b=4)
    ring(end-24,end-4,radius*.88,radius*.64,INK,y,n=16,b=2)
    ring(end-15,end-2,radius*.69,radius*.55,LIVE,y,n=24,b=1)
    ring(end-32,end-5,radius*.56,radius*.44,VOID,y,n=24,b=2)
    belt(end-39,end-30,radius*.66,VOID,y=y)
    ring(end-30,end-26,radius*.32,radius*.26,HOT,y,n=20,b=.7)
    for j in range(4):
        ring(end-29,end-10,radius+4,radius*.94,STEEL,y,n=4,a=12+j*90,span=44)
        ring(end-9,end-5,radius*.91,radius*.89,AMBER,y,n=6,a=15+j*90,span=47,b=0)


def micro():
    start()
    braces(-155,52,-156,4)
    # Long negative space on the compact silhouette, short vertical crest.
    slab(28,469,-19,42,37,INK,16,5)
    slab(50,342,36,51,31,SLATE,4,3)
    trim(119,255,37,48,29,39,PAINT,3)
    trim(135,226,39,44,39,40,AMBER,2,0)
    core([(97,-23),(186,-23),(210,-50),(265,-46),(303,-12),(355,-10),(367,-28),
          (329,-61),(275,-74),(195,-68),(178,-50),(100,-49)],32,SLATE,3)
    profile(boxpath(-25,25,48,95,9),58,83,INK,3,2)
    trim(54,85,62,70,21,26,STEEL,2)
    slab(65,120,49,61,23,SATIN,4)
    slab(77,131,56,70,19,STEEL,5,2)
    # Flaring lower crescent and illuminated square.
    core([(411,7),(491,6),(509,-6),(504,-29),(485,-36),(400,-33)],39,SLATE,4)
    core([(377,-24),(453,-24),(481,-45),(472,-64),(401,-59),(372,-46)],32,INK,4)
    cap(426,514,43,35,INK,14,10,5)
    cap(487,518,33,28,STEEL,14,7)
    cap(507,522,26,24,LIVE,14,7)
    cap(512,524,18,16,VOID,14,4)
    cap(520,525,13,12,HOT,14,3,1)
    cap(476,505,21,6,SATIN,-15,3)
    cap(499,507,14,3,AMBER,-15,1,1)
    cap(457,477,14,4,STEEL,-51,2,1)
    # A chalk-white stepped shield and the trademark.
    sides([(199,48),(237,70),(448,70),(469,50),(465,6),(441,-3),(280,-3),(264,17),(213,17)],34,51,BONE,5)
    sides([(261,-4),(442,-4),(469,-15),(476,-33),(455,-54),(422,-54),(406,-35),(287,-35)],32,50,WHITE,4)
    sides([(411,-37),(422,-51),(448,-52),(456,-45),(433,-60),(415,-57)],34,49,PAINT,2)
    trim(69,151,-27,-14,31,43,BONE,4,1)
    serial("MERIDIAN",110,-20.5,43,6.9)
    bars(363,33,51,35)
    serial("ARC-04",358,-19,50,16)
    pins(51,(446,52),(247,53),(295,9),r=2.8)
    pins(50,(454,-28),(291,-20),r=2.7)
    chevron(450,-34,51,7)
    core([(303,50),(318,75),(423,75),(441,52)],32,SLATE,3)
    trim(131,246,-17,9,36,40,VOID,6,1)
    trim(183,239,-12,6,39,43,PAINT,5)
    pins(43,(196,-3),(227,-3),r=2.4)
    for i in range(5):
        trim(315+i*18,325+i*18,60,74,20,25,VOID,1,0)
    # Offset lantern; the warm channel is tinted by the payload.
    batch(CELL)
    core([(170,-55),(255,-48),(307,-176),(291,-192),(224,-186),(200,-127)],28,SLATE,6)
    core([(219,-161),(302,-173),(311,-204),(219,-197),(213,-188)],34,INK,4)
    sides([(202,-67),(249,-65),(284,-159),(240,-157)],25,30,INK,2)
    for z,col in ((204,BRASS),(226,LIVE)):
        sides([(z,-74),(z+6,-74),(z+37,-148),(z+31,-148)],28,31,col,1)
    trim(237,287,-183,-178,33,35,STEEL,2)
    batch(FLIP)
    slab(295,425,65,84,24,INK,6,2)
    trim(313,398,77,82,21,26,STEEL,1)
    trim(406,416,71,79,23,26,LIVE,2)
    batch(SPIN)
    cap(511,521,26,3,AMBER,-3,3,1)
    # Flipping top shutter: unseen rear edge remains dark during travel.
    batch(BODY)
    cap(271,435,25,7,STEEL,62,4)
    trim(61,74,73,86,24,27,LIVE,2)
    pins(27,(64,79),r=1.5)

def restructure():
    start()
    braces(-239,39,-171,6)
    slab(8,655,-20,45,46,INK,20,6)
    slab(58,639,16,63,38,SLATE,21,7)
    core([(51,37),(83,71),(209,71),(220,52),(209,23),(104,21)],43,PAINT,6)
    trim(98,184,53,64,41,44,BRASS)
    # Inverted arch; warm underside and separate runner.
    arch(91,381,107,55)
    trim(170,227,90,94,23,27,LIVE,2)
    sides([(51,25),(76,51),(215,51),(245,22),(415,22),(434,-18),(245,-18),(236,-7),(84,-7)],
           41,56,BONE,4)
    pins(56,(83,23),(190,34),(271,8),(384,8),r=3)
    trim(90,185,-22,-12,41,47,VOID,3)
    core([(390,-10),(580,-5),(613,-57),(574,-122),(530,-130),(523,-104),(478,-83),(472,-48)],44,SLATE,7)
    core([(492,-95),(562,-107),(575,-129),(554,-144),(488,-131),(482,-117)],49,BONE,5)
    pins(49,(510,-117),(550,-128),r=3.1)
    for k in range(3):
        sides([(511+k*16,-48),(521+k*16,-47),(545+k*16,-84),(535+k*16,-89)],42,47,INK,1)
    cap(487,681,58,70,INK,0,24,6)
    sides([(366,26),(407,69),(618,69),(659,24),(659,-32),(618,-45),(538,-45),(504,-66),(419,-66),(368,-22)],
           49,72,BONE,6)
    sides([(367,8),(643,8),(657,-7),(658,-31),(614,-43),(537,-43),(507,-62),(423,-62),(376,-19)],
           69,73,SHADE,1.3)
    sides([(511,-62),(539,-45),(641,-43),(631,-62)],43,61,PAINT,2)
    bars(522,37,72,37)
    serial('ARC-06',533,-22,73,19)
    pins(72,(428,53),(615,47),(402,18),r=3.4)
    pins(73,(425,-37),(633,-24),r=3.4)
    stack(715,70)
    for s in (-1,1):
        cap(572,652,28,5,PAINT,s*69,2)
        cap(625,669,19,3,LIVE,s*71,2)
    # The hovering induction spool is distinct from the chassis and moves on refill.
    batch(CELL)
    belt(171,398,102,INK,y=-110,n=24,b=6)
    for z in (175,368):
        ring(z,z+22,111,92,STEEL,y=-110,n=24,b=4)
        ring(z+7,z+11,112,107,SATIN,y=-110,b=.5)
    for z in (201,351):
        ring(z,z+17,111,90,LIVE,y=-110,b=2)
        for k in range(8):
            ring(z-1,z+18,113,107,SLATE,y=-110,n=2,b=1,a=45*k,span=10)
    for k in range(10):
        ring(224,346,107,97,SLATE,y=-110,n=3,b=3,a=36*k+2,span=32)
    for z in (164,393):
        ring(z,z+11,86,70,SLATE,y=-110,b=3)
        ring(z-2,z+13,52,43,STEEL,y=-110,b=3)
    trim(240,333,-128,-92,96,109,INK,6,3)
    bars(285,-110,109,19,BRASS)
    pins(109,(251,-110),(320,-110),r=3)
    batch(FLIP)
    slab(238,391,37,73,34,SLATE,11,4)
    for i in range(6):
        trim(260+i*17,270+i*17,59,68,31,36,STEEL,1,.6)
    trim(253,352,45,50,32,35,LIVE,1)
    batch(SPIN)
    for i in range(4):
        ring(666,696,73,69,PAINT,n=3,b=1,a=17+90*i,span=34)

def command():
    start()
    braces(-228,70,-193,7)
    core([(-32,13),(50,58),(388,58),(431,16),(417,-54),(264,-67),(86,-52),(-30,-18)],47,INK,6)
    core([(148,-41),(232,-52),(163,-181),(67,-185),(-10,-189),(-18,-171),(139,-166),(183,-68)],24,SLATE,5)
    sides([(161,-52),(217,-57),(156,-184),(118,-181),(178,-74)],22,31,BONE,3)
    sides([(121,-180),(152,-176),(146,-158),(107,-164)],23,30,SATIN,2)
    pins(31,(192,-68),(143,-168),r=2.9)
    # Rear capacitor, curled pair of luminous threads, ivory thumbguard.
    belt(-234,28,59,SLATE,n=20,b=5)
    cap(-240,-215,37,32,INK,0,7,3)
    for z in (-69,-26):ring(z,z+7,68,61,STEEL,n=20,b=1)
    for z in (-231,-85,8):
        ring(z,z+22,72,54,PAINT,b=3)
        ring(z+13,z+20,73,69,AMBER,b=.5)
    cap(-217,-191,65,68,INK,0,22,6)
    trim(-209,-87,-50,-32,45,62,BONE,6,3)
    sides([(-218,48),(-194,66),(-158,66),(-167,45),(-173,-45),(-208,-45)],48,66,WHITE,4)
    pins(66,(-194,44),(-196,-30),r=3)
    for s in (-1,1):
        for i in range(2):
            ribbon([(s*29,-42,-23-i*15),(s*58,-72,-66-i*16),(s*54,-81-i*9,-119),
                    (s*42,-72-i*7,-164),(s*26,-42,-182)],4,AMBER)
    arch(-120,169,106,65)
    trim(-79,141,95,102,24,27,PAINT,2)
    trim(62,157,7,41,40,53,BONE,8,2)
    trim(194,266,-21,-9,45,50,AMBER,3)
    # Lozenge cheeks and slender bullnose.
    sides([(158,15),(183,56),(349,56),(376,77),(454,77),(446,37),(406,-2),(275,-2),(250,15)],
           40,68,BONE,4)
    sides([(245,-39),(271,-5),(403,-5),(421,-28),(463,-28),(488,-57),(468,-69),(269,-69)],
           40,68,WHITE,4)
    trim(185,251,30,43,66,69,WHITE,2,1)
    serial("MERIDIAN",217,36,69,6.2)
    bars(342,28,68,31)
    serial('ARC-07',359,-41,68,17)
    pins(68,(190,35),(420,66),(272,-42),(456,-49),r=3)
    belt(363,463,69,SLATE,n=20,b=4)
    ring(424,449,72,63,PAINT)
    ring(435,448,73,68,LIVE)
    ring(449,473,63,47,INK,b=3)
    ring(468,475,48,42,BLUE,b=1)
    ring(621,663,64,49,INK,b=4)
    ring(627,638,67,61,PAINT,b=2)
    ring(635,642,68,63,LIVE)
    ring(645,657,53,48,AQUA,b=1)
    # Open, bright, highly legible silhouette through the paired jaws.
    for sign in (-1,1):
        core([(z,sign*h) for z,h in ((340,52),(537,52),(609,59),(624,66),(621,85),
                    (462,80),(419,69),(384,67),(349,70))],27,STEEL,3)
        core([(z,sign*h) for z,h in ((545,66),(592,66),(622,73),(693,48),(715,31),(728,34),
                    (728,62),(643,96),(591,97),(563,86))],29,INK,4)
        sides([(z,sign*h) for z,h in ((558,72),(615,75),(648,68),(640,85),(584,91))],
               27,33,SLATE,3)
        cap(714,732,26,13,LIVE,sign*47,4,2)
        cap(728,734,19,8,HOT,sign*47,3,1)
        for z in (517,549,581):
            cap(z,z+11,27,2,SATIN,sign*80,1,1)
    # Floating loop, heavily stepped shroud and ring-phase gates.
    ring(607,625,61,52,STEEL,n=16,b=2)
    for k in range(4):
        ring(624,662,69,60,SLATE,n=4,a=k*90-7,span=14,b=1)
        ring(655,657,68,63,AMBER,n=3,a=k*90+8,span=42,b=.35)
    # Rotating coil wells and an animated filament.
    batch(CELL)
    for k in range(12):
        t=2*pi*k/12
        x,y=64*cos(t),64*sin(t)
        belt(-177,-81,10,BLUE,x,y,8,1)
        for z in (-167,-141,-115,-93):
            ring(z,z+6,11,8,AQUA,y,x,8,0)
    batch(SPIN)
    for i in range(3):
        ring(657,666,67,52,STEEL,n=4,b=1,a=i*120,span=27)
    for i in (-1,1):
        ribbon([(0,2,455),(i*24,i*17,489),(i*13,i*15,523),(i*28,i*28,557),
                (i*18,i*32,599),(i*11,i*23,608),(i*21,i*29,642)],2.1,STATIC)
    ribbon([(0,0,451),(1,3,494),(1,-4,518),(2,4,575),(-1,-2,610),(0,1,673),(0,0,708)],3.7,STATIC)
    batch(FLIP)
    slab(171,334,49,71,27,STEEL,10,3)
    trim(179,271,61,69,24,29,BLUE,3)
    for z in (281,295,309):
        cap(z,z+5,23,3,SLATE,71,1,.7)


def severance():
    start()
    braces(-187,60,-192,9)
    slab(-6,577,-41,14,46,INK,18,6)
    slab(-4,262,-58,7,51,SLATE,16,5)
    core([(159,-40),(218,-43),(268,-74),(184,-190),(151,-199),(20,-198),(18,-179),(148,-177),(217,-73)],25,STEEL,4)
    core([(210,-27),(343,-26),(359,-69),(322,-96),(235,-103),(206,-84)],49,SLATE,4)
    sides([(215,-34),(317,-36),(331,-72),(304,-92),(237,-92),(211,-67)],47,57,BONE,4)
    pins(57,(235,-50),(300,-74),r=3.1)
    sides([(b,h) for b,h in ((-17,2),(172,2),(213,-19),(203,-39),(88,-40),(37,-25),(-12,-19))],
           50,80,BONE,3)
    sides([(1,2),(27,2),(38,-26),(14,-25)],73,81,PAINT,1)
    serial("MERIDIAN",125,-21,80,7.5)
    pins(80,(187,-23),(56,-12),r=3)
    # Signature disjoint upper shield sheltering a chorus of floating rings.
    core([(-3,19),(11,69),(43,98),(202,98),(244,62),(244,17),(228,24),
          (207,58),(187,75),(50,75),(34,58),(21,24)],35,INK,4)
    sides([(0,50),(39,101),(203,101),(242,72),(252,42),(230,32),(188,80),(52,80),(18,43)],
           26,47,BONE,4)
    trim(70,170,90,100,41,48,WHITE,4)
    trim(81,104,96,101,47,49,SLATE,1)
    pins(47,(37,76),(214,77),r=2)
    for z in (14,210):
        ring(z,z+16,69,32,INK,y=13,b=2)
    belt(18,226,25,LIVE,y=13,n=16)
    cap(248,594,52,47,INK,1,16,5)
    slab(248,577,17,58,43,STEEL,11,4)
    sides([(230,13),(275,36),(440,36),(437,9),(399,-7),(231,-8)],40,60,BONE,3)
    trim(262,392,9,16,58,61,VOID,1,0)
    trim(267,321,10,14,60,62,AMBER,1,0)
    sides([(305,-5),(402,-5),(420,13),(606,13),(630,-24),(620,-41),(450,-41),
           (430,-65),(398,-65),(381,-40),(298,-40)],41,66,BONE,5)
    sides([(348,33),(387,33),(431,73),(570,73),(610,56),(619,18),(609,15),(415,15),(401,4),(351,4)],
           38,68,WHITE,5)
    sides([(437,-44),(589,-44),(604,-55),(590,-63),(452,-63)],43,59,PAINT,3)
    bars(508,42,68,32)
    serial("ARC-09",518,-15,66,16)
    pins(68,(449,58),(584,47),r=3)
    pins(66,(409,-44),(600,-21),r=3)
    stack(658,68)
    for s in (-1,1):
        cap(555,620,29,6,PAINT,s*58,3)
        cap(571,628,13,3,LIVE,s*60,2,1)
    batch(CELL)
    belt(321,414,32,SLATE,y=-36,b=3)
    trim(315,393,-71,-48,32,41,INK,5,2)
    trim(339,376,-69,-63,41,43,LIVE,2)
    batch(SPIN)
    for j in range(3):
        z=37+j*56
        ring(z,z+34,69,27,SLATE,y=13,b=4)
        ring(z+6,z+27,72,61,STEEL,y=13,b=3)
        ring(z+12,z+21,74,63,LIVE,y=13,b=1.5)
        for side in (-4,34):
            ring(z+side,z+side+4,58,39,AMBER,y=13,b=1)
        for i in range(4):
            ring(z+7,z+25,75,71,INK,y=13,n=3,b=1,a=i*90+j*14,span=22)
    batch(FLIP)
    slab(266,465,43,63,29,INK,8,2)
    slab(279,332,58,68,32,PAINT,5)
    trim(306,376,53,61,25,32,LIVE,2)
    for z in (360,386,412):
        cap(z,z+8,29,3,STEEL,63,1,1)

def overtime():
    start()
    braces(-238,31,-185,13)
    belt(-16,198,62,SLATE,n=24,b=5)
    cap(-18,77,44,55,INK,0,9,4)
    slab(82,125,-61,62,51,STEEL,9)
    core([(98,-36),(131,-58),(224,-57),(180,-171),(48,-188),(-22,-175),(-14,-164),
          (151,-154),(176,-73),(112,-68)],24,INK,5)
    core([(207,-48),(306,-48),(325,-82),(233,-85),(189,-127),(178,-111)],27,PAINT,4)
    sides([(101,-170),(167,-162),(181,-173),(143,-187),(48,-192),(35,-185),(46,-173)],22,33,BONE,3)
    pins(33,(70,-183),(156,-175),r=2)
    # Porcelain bridge over three incandescent time boundaries.
    for z in (11,61,126):
        ring(z,z+22,73,55,INK,n=24,b=4)
        ring(z+4,z+18,75,65,STEEL,b=2)
    for z in (39,149):
        ring(z,z+17,74,58,LIVE,n=24,b=2)
        ring(z+5,z+10,75,70,HOT,n=24,b=.5)
    arch(-8,172,99,68,True)
    slab(149,563,47,64,28,SLATE,5,3)
    trim(197,462,52,57,27,31,AMBER,1)
    slab(145,586,-61,-45,34,INK,5,3)
    sides([(163,-22),(234,-41),(466,-41),(507,-14),(485,-61),(197,-61),(155,-42)],30,46,BONE,3)
    cap(454,704,46,53,SLATE,0,16,4)
    cap(511,721,50,45,INK,0,14,4)
    cap(663,750,39,33,SLATE,0,8,3)
    cap(706,758,35,29,INK,0,5,3)
    cap(708,762,34,27,LIVE,0,5,2)
    cap(750,764,24,17,VOID,0,5,2)
    cap(750,766,19,11,AMBER,0,4)
    cap(757,767,15,7,HOT,0,2)
    sides([(383,52),(423,70),(695,70),(710,40),(672,11),(506,11),(481,38),(398,38)],28,64,BONE,5)
    sides([(366,-63),(417,-39),(490,-39),(516,-10),(673,-10),(707,-38),(672,-70),(371,-70)],
           28,64,BONE,3)
    trim(541,693,-6,6,48,54,VOID,3)
    trim(515,547,-4,4,50,56,LIVE,1)
    trim(659,688,-4,4,50,56,AMBER,1)
    bars(599,39,64,40)
    serial("ARC-13",582,-39,64,19)
    serial("MERIDIAN",449,55,64,7.2)
    pins(64,(425,57),(671,54),(672,-53),(485,-53),r=3)
    # Nested warm outlines. The centre remains open, with faint tinted sheets between the edges.
    belt(147,466,5,LIVE,n=10,b=1)
    for j in range(5):
        z=212+46*j
        for sign in (-1,1):
            t=sign*(29+2*j)
            cap(z,z+3,33,1.8,AMBER,t,1,.6)
            profile(boxpath(sign*33-1.6,sign*33+1.6,-abs(t),abs(t),1),z,z+3,LIVE,.4,2)
        batch(VEIL)
        cap(z+.1,z+2,33,t if t>0 else -t,HAZE,0,8,0)
        batch(BODY)
    for z in (174,433):
        ring(z,z+15,45,29,STEEL,b=2.2)
        ring(z+6,z+12,40,25,AMBER,b=.7)
    # Each frame gets a recessed tach mark along its spine.
    for i in range(4):
        cap(338+i*18,346+i*18,25,1.8,STEEL,64,1,.5)
    # Wide lobe below the pane; deliberately legible as a timepiece during reload.
    batch(CELL)
    belt(322,421,31,INK,y=-60,b=4)
    slab(315,431,-98,-56,31,SLATE,8)
    trim(332,414,-91,-80,28,32,PAINT,3)
    trim(341,383,-88,-83,31,33,LIVE,2)
    batch(SPIN)
    for j in range(12):
        ring(89,123,72,57,STEEL,n=2,b=1.5,a=30*j,span=22)
        ring(95,102,75,70,LIVE,n=2,b=.4,a=30*j+4,span=14)
    batch(FLIP)
    slab(232,328,60,69,29,STEEL,4,1)
    trim(249,312,63,67,27,30,ECHO,2)
    cap(268,271,33,19,LIVE,88,5,1)
    cap(266,273,31,17,INK,88,4,.5)
    for k in (-1,0,1):
        profile([(k*10-8,79),(k*10-2,79),(k*10+8,97),(k*10+2,97)],265,266,AMBER,0,2)


# Independent optics with unoccluded centres. The in-game mark is projected onto the HUD,
# never painted at infinity or baked into the reticle mask.
def shoe(end=66,w=26):
    slab(-15,end,-95,-47,w,INK,9,3)
    sides([(-19,-77),(4,-37),(end-16,-37),(end+3,-53),(end-4,-75)],w-3,w+5,SLATE,3)
    trim(-13,end,-87,-81,w-1,w+7,STEEL,2)
    trim(-2,17,-73,-69,w,w+7,PAINT,1,1)
    pins(w+5,(9,-60),(end-16,-60),r=2)
    slab(-21,end,-111,-89,w-4,STEEL,6,2)
    cap(-17,-13,w-8,3,LIVE,-69,2,.7)

def standard():
    start()
    shoe(45,21)
    slab(-13,51,-51,-34,36,INK,7,3)
    for s in (-1,1):
        p=[(s*x,y) for x,y in ((17,-38),(27,-29),(31,-9),(38,-3),(44,-7),(44,-38),(32,-49),(17,-49))]
        profile(p,-6,37,STEEL,2,2)
        profile(boxpath(s*31,s*38,-30,-12,1),-10,-5,LIVE,1,2)
    cap(-12,-7,7,2,AMBER,-36,1,.5)

def reflex():
    start()
    shoe(61)
    body=[(-49,-35),(-55,-20),(-48,24),(-36,38),(36,38),(48,24),(55,-20),(49,-35),
          (41,-35),(47,-17),(40,22),(32,30),(-32,30),(-40,22),(-47,-17),(-41,-35)]
    profile(body,-2,31,SLATE,1.8,2)
    cap(2,32,49,10,INK,-37,6,2)
    profile(boxpath(-42,42,33,40,2),1,27,BONE,1.2,2)
    for s in (-1,1):
        p=[(s*x,y) for x,y in ((43,-30),(50,-27),(55,-15),(59,-15),(58,-35),(49,-44),(43,-44))]
        profile(p,-6,41,BONE,1.2,2)
        profile(boxpath(s*47,s*52,-25,-14,1),-8,2,AQUA,.5,2)
    cap(-3,4,8,2,AQUA,-38,1,.4)
    bars(18,-29,58,8,INK)
    batch(VEIL)
    profile([(-45,-26),(-46,-16),(-40,23),(-32,31),(32,31),(40,23),(46,-16),(45,-26)],18,19,GLASS,0,2)

def prism():
    start()
    shoe(106)
    ring(-8,86,54,38,SLATE,n=8,b=3,a=22.5)
    ring(15,77,57,51,BONE,n=8,b=1.5,a=22.5)
    ring(-11,6,51,39,INK,n=8,b=1.8,a=22.5)
    ring(-12,-9,45,43,SATIN,n=8,b=.3,a=22.5)
    for k in range(4):
        ring(-13,-10,46,43,AMBER,n=1,b=0,a=k*90-12,span=24)
    ring(68,95,52,40,INK,n=8,b=2,a=22.5)
    trim(14,79,-16,16,50,59,SLATE,6,2)
    bars(47,1,59,13,BRASS)
    trim(4,11,-29,33,48,54,PAINT,3)
    slab(21,51,51,59,14,STEEL,3)
    slab(24,49,58,63,12,INK,2,1)
    for k in (18,29,40):
        cap(k,k+5,14,1,SATIN,62,1,.5)
    batch(VEIL)
    belt(78,79,39,HAZE,n=8,b=0)

def scope():
    start()
    shoe(136)
    ring(-48,146,47,35,STEEL,b=2)
    ring(-53,2,57,40,INK,b=3)
    ring(6,47,50,40,BONE,b=2)
    ring(-18,-11,58,49,PAINT,b=1)
    ring(-51,-40,60,55,SLATE,n=20,b=1)
    ring(-54,-51,49,45,AQUA,b=.6)
    ring(108,158,56,41,BONE,n=12,b=2.5,a=15)
    ring(137,168,53,43,INK,n=20,b=1)
    for k in range(16):
        ring(-37,-24,59,54,STEEL,n=2,b=.5,a=22.5*k,span=12)
    for i in range(3):
        ring(51+i*8,56+i*8,48,45,SLATE,n=20,b=.7)
    trim(51,108,-21,18,40,56,INK,12)
    trim(56,102,-17,14,54,61,STEEL,8)
    trim(61,97,-11,9,59,62,SLATE,4)
    trim(68,90,-3,2,61,63,LIVE,1,.4)
    slab(56,99,44,55,20,SLATE,5)
    slab(54,101,54,68,22,INK,5)
    for z in range(57,96,7):
        trim(z,z+4,56,66,21,24,STEEL,1,.5)
    batch(VEIL)
    belt(-35,-34,41,GLASS,n=20,b=0)

def vane():
    # Open crown, ice-blue wing tips, short deck. No bridge over the sight line.
    start()
    shoe(49,25)
    cap(-9,57,51,10,INK,-37,6,2)
    for s in (-1,1):
        wing=[(s*x,y) for x,y in ((27,-38),(56,12),(64,19),(68,12),(48,-37),(38,-45))]
        profile(wing,-9,25,BONE,2,2)
        wing=[(s*x,y) for x,y in ((39,-32),(60,10),(64,11),(47,-32))]
        profile(wing,-11,-7,AQUA,.5,2)
        profile(boxpath(31*s,45*s,-40,-33,1),-13,-8,STEEL,1,2)
    cap(-12,-7,11,2,AQUA,-38,1,.4)
    batch(VEIL)
    profile([(-34,-30),(-58,13),(-46,23),(46,23),(58,13),(34,-30)],11,12,GLASS,0,2)

def orbit():
    # Two crescents and a stationary inner iris.
    start()
    shoe(82)
    ring(-8,47,50,42,INK,n=32,b=2)
    ring(34,66,47,41,STEEL,n=24,b=1)
    for a in (21,201):
        ring(-11,37,58,48,BONE,n=16,b=2,a=a,span=138)
        ring(-13,-10,54,51,LIVE,n=12,b=.5,a=a+13,span=71)
        ring(-17,-8,48,44,AMBER,n=4,b=1,a=a+95,span=38)
    for k in range(12):
        ring(-12,-6,49,45,STEEL,n=2,b=.5,a=k*30,span=5)
    cap(-6,55,14,5,SLATE,-48,3,1)
    batch(VEIL)
    belt(42,43,43,HAZE,n=32,b=0)

def index():
    # Archive registration frame with offset corner serials and twin side louvers.
    start()
    shoe(101,24)
    for s in (-1,1):
        profile(boxpath(36*s,49*s,-41,42,4),-6,75,SLATE,2,2)
        profile(boxpath(41*s,54*s,-31,29,3),-10,46,BONE,2,2)
        profile(boxpath(43*s,51*s,-8,9,1),-12,-9,INK,1,2)
        for k in range(3):
            y=(20+k*6)*s
            profile(boxpath(40*s,49*s,y,y+s*3,1),-14,-10,BLUE,0,2)
    for y in (-40,40):
        cap(-6,75,46,6,INK,y,3,2)
        cap(7,54,47,3,STEEL,y*1.1,2,1)
        cap(-9,-5,9,1,BLUE,y,1,.3)
    trim(23,78,-16,16,49,54,STEEL,4,1)
    bars(48,0,54,13,BRASS)
    batch(VEIL)
    profile(boxpath(-37,37,-35,35,3),26,27,GLASS,0,2)

def module(kind):
    start()
    # Badge-sized material carrier on the side of the seal. Space local to one inlay.
    trim(-343,341,-701,-280,85,148,INK,45,14)
    # This relief is mounted to the visible side: only use the negative-X bank.
    profile(boxpath(-332,333,-810,-405,60),-222,98,SLATE,28)
    profile(boxpath(-388,386,-734,-524,36),-251,-204,INK,18)
    profile(boxpath(-318,319,-796,-721,21),-236,-181,SATIN,9)
    if kind=='Thermic':
        for k in (-212,-71,70,211):
            profile([(k-50,-787),(k+29,-745),(k+55,-457),(k-10,-508)],-292,-224,PAINT,10)
            profile([(k-33,-751),(k-8,-735),(k+17,-526),(k-4,-580)],-298,-281,LIVE,3)
    elif kind=='Stasis':
        for k,h in ((-236,151),(-111,237),(11,172),(142,202),(260,112)):
            profile([(k-52,-545),(k+57,-512),(k+52,-592),(k,-615-h),(k-52,-657)],-280,-228,LIVE,11)
            profile([(k-30,-529),(k+20,-535),(k,-558-h),(k-25,-600)],-290,-273,WHITE,4)
    elif kind=='Arc':
        for i,k in enumerate((-248,-96,63,216)):
            h=-671+28*(-1)**i
            profile(boxpath(k-45,k+43,h-86,h+116,22),-295,-217,STEEL,12)
            profile(boxpath(k-36,k+34,h-37,h+65,8),-302,-284,LIVE,6)
        ribbon([(-314,-671,-238),(-312,-626,-100),(-312,-682,-19),(-317,-599,61),(-312,-665,231)],11,AQUA)
    elif kind=='Phase':
        for k in (-235,-75,85,245):
            profile([(k-63,-584),(k-39,-524),(k+72,-621),(k+21,-805),(k-12,-855),(k-43,-687)],-293,-218,LIVE,12)
            profile([(k-38,-543),(k+58,-634),(k+20,-766),(k+7,-654)],-302,-281,SLATE,4)
    else:
        for i in range(3):
            s=i*42
            profile(boxpath(-294+s*2,294-s*2,-862+s,-473-s,62-s*.3),-275-i*12,-223,LIVE,5)
            profile(boxpath(-253+s*2,253-s*2,-842+s,-501-s,55-s*.3),-282-i*12,-268-i*12,INK,2)


models = {4: micro, 6: restructure, 7: command, 9: severance, 13: overtime}

if __name__ == '__main__':
    if len(sys.argv)!=2:
        raise ValueError("Provide one empty output directory, not a live project path.")
    out = Path(sys.argv[1])
    if out.exists() and any(out.iterdir()):
        raise FileExistsError("Not overwriting any existing contents: %s" % out)
    for k,builder in models.items():
        builder()
        save(out/('Arc%02d.bytes'%k))
    for fn in (standard,reflex,prism,scope,vane,orbit,index):
        fn()
        save(out/(fn.__name__.title()+'.bytes'))
    for item in ('Thermic','Stasis','Arc','Phase','Echo'):
        module(item)
        save(out/(item+'.bytes'))
