"""Verify the display kit, optionally comparing game positions/paint with a Blender export.

python verify_field.py <baked folder> [<comparison folder>]
"""
from collections import Counter
import math
from pathlib import Path
import struct
import sys


def check(path):
    names=('Arc04','Arc06','Arc07','Arc09','Arc13','Standard','Reflex','Prism','Scope',
           'Thermic','Stasis','Arc','Phase','Echo')
    for j,key in enumerate(names):
        source=path/(key+'.bytes')
        triangles=Counter()
        with source.open('rb') as f:
            if f.read(4)!=b'MRD2':
                raise ValueError(f'Bad artwork header: {source}')
            roles=set()
            for _ in range(f.read(1)[0]):
                role,nv,ni=struct.unpack('<BII',f.read(9))
                if role>4 or role in roles or nv>65535 or nv<3 or ni%3 or ni<3:
                    raise ValueError(f'Section outside limits: {key} {role}')
                roles.add(role)
                raw=tuple(struct.iter_unpack('<hhhbbbB',f.read(nv*10)))
                tri=struct.unpack(f'<{ni}H',f.read(ni*2))
                for i in range(0,ni,3):
                    a,b,c=(raw[t] for t in tri[i:i+3])
                    x,y,z=tuple(b[k]-a[k] for k in range(3))
                    u,v,w=tuple(c[k]-a[k] for k in range(3))
                    n=(y*w-z*v,z*u-x*w,x*v-y*u)
                    length=math.sqrt(sum(r*r for r in n))
                    if not length or not a[6]==b[6]==c[6] or a[6]>=20:
                        raise ValueError(f'Bad triangle: {key} {role} {i//3}')
                    if any(sum(n[k]*p[k+3] for k in range(3)) < 60*length for p in (a,b,c)):
                        raise ValueError(f'Bad normal: {key} {role} {i//3}')
                    p,q,r=a[:3],b[:3],c[:3]
                    triangles[(role,a[6],min((p,q,r),(q,r,p),(r,p,q)))]+=1
            if f.read(1) or 0 not in roles or (j<5 and not {1,2,3}.issubset(roles)):
                raise ValueError(f'Incorrect role manifest or trailing bytes: {key}')
        yield key,triangles

if __name__=='__main__':
    total=0
    comparison=check(Path(sys.argv[2])) if len(sys.argv)>2 else None
    for name,triangles in check(Path(sys.argv[1])):
        count=sum(triangles.values())
        total+=count
        if comparison:
            key,other=next(comparison)
            if key!=name or other!=triangles:
                raise ValueError(f'Diff at {name}: {sum((triangles-other).values())} triangles changed')
        print(f'{name:9} {count:5} triangles')
    print(f'{total} total; geometry, palette, winding and section headers OK.')
    if comparison:
        print('All triangle positions, layer assignments and paint slots match.')
