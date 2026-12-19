"""Verify the exhibit files and analytically bound every runtime motion pose."""
import itertools
import math
import struct
import sys
from pathlib import Path

MODE = {
    0: (0,0,0),
    1: (3.2,8.2,5.3),
    2: (2.8,4.7,8.9),
    3: (0,7.4,1.9),
    4: (3.1,4.2,5.2),
}
FILES = ("Epoch Anchor","Record Stack","Pause Register")
ENVELOPE = (1.90,2.52,1.59)
BASIS_LIMIT = (1.62,2.40,1.31)

def read(raw):
    assert raw[:4] == b'MXE2'
    n = raw[4]
    assert 1 <= n <= 5
    groups = []
    offset = 5
    for _ in range(n):
        role, x,y,z, nv,ni = struct.unpack_from('<BhhhII',raw,offset)
        offset += 15
        assert role in MODE and 3 <= nv <= 65535 and 3 <= ni <= 60000 and ni % 3 == 0
        assert all(role != g[0] for g in groups)
        points = [struct.unpack_from('<hhhbbbB',raw,offset+j*10) for j in range(nv)]
        assert all(90**2 <= a*a+b*b+c*c <= 140**2 and 0 <= ink < 20 for _,_,_,a,b,c,ink in points)
        offset += nv*10
        indices = struct.unpack_from(f'<{ni}H',raw,offset)
        assert all(0 <= i < nv for i in indices)
        offset += ni*2
        groups.append((role,(x,y,z),points,indices))
    assert offset == len(raw) and sum(len(g[3])//3 for g in groups) <= 20000 and any(g[0]==0 for g in groups)
    return groups

def room_guard(groups):
    max_delta = [0.,0.,0.]
    for role, pivot, packed, indices in groups:
        angles=tuple(math.radians(a) for a in MODE[role])
        sin=tuple(math.sin(a) for a in angles)
        tilt=tuple(1-math.cos(a) for a in angles)
        for v in packed:
            assert all(abs((v[i]+pivot[i])/8192) <= BASIS_LIMIT[i] for i in range(3))
            rest=[abs(v[i]+pivot[i])/8192 for i in range(3)]
            base=[abs(v[i])/8192 for i in range(3)]
            # Ignore dependencies between axes and test all compositions conservatively.
            for order in itertools.permutations(range(3)):
                err=[0.,0.,0.]
                for r in order:
                    i,j=(r+1)%3,(r+2)%3
                    first=err[i]+(base[i]+err[i])*tilt[r]+(base[j]+err[j])*sin[r]
                    second=err[j]+(base[j]+err[j])*tilt[r]+(base[i]+err[i])*sin[r]
                    err[i],err[j]=first,second
                for i in range(3):
                    extent=rest[i]+err[i]+((.015,.031,.019)[i] if role==4 else 0.)
                    max_delta[i]=max(extent,max_delta[i])
                    if extent>ENVELOPE[i]:
                        raise ValueError(f"Animation {role} exceeds axis {i}: {extent:.3f}/{ENVELOPE[i]}")
        for offset in range(0,len(indices),3):
            a,b,c=(packed[k][:3] for k in indices[offset:offset+3])
            v=tuple(y-x for x,y in zip(a,b))
            w=tuple(y-x for x,y in zip(a,c))
            n=tuple(v[(k+1)%3]*w[(k+2)%3]-v[(k+2)%3]*w[(k+1)%3] for k in range(3))
            assert n!=(0,0,0),"Collapsed polygon after quantisation"
    return max_delta

def canonical(groups):
    # Blender may deduplicate or reorder vertices. Preserve each triangle's winding, palette and pivot.
    result={}
    for role,pivot,vertices,indices in groups:
        shapes=[]
        face_points=[p[:3]+p[-1:] for p in vertices]
        for i in range(0,len(indices),3):
            a,b,c=(face_points[j] for j in indices[i:i+3])
            shapes.append(min((a,b,c),(c,a,b),(b,c,a)))
        result[role]=(pivot,sorted(shapes))
    return result

def run(source,pair=None):
    for name in FILES:
        file=name+'.bytes'
        groups=read((source/file).read_bytes())
        envelope=room_guard(groups)
        if pair:
            assert canonical(groups)==canonical(read((pair/file).read_bytes())),name
        print(f'{name:16} {sum(len(g[3])//3 for g in groups):6} tr, neutral indices and material slots valid; '+
              'full animated bounds '+(' / '.join('%0.3fm'%v for v in envelope)))

if __name__ == "__main__":
    run(Path(sys.argv[1]),Path(sys.argv[2]) if len(sys.argv)>2 else None)
