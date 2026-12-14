"""Standalone verification using only Python standard library."""
from pathlib import Path
from struct import unpack_from,iter_unpack
from math import isfinite,sqrt

root=Path(__file__).resolve().parent/'Models'
expected={p+str(i) for p in ('s','o','sb','ob') for i in range(7)}|{'ore','rock','stack','ruin'}
assert {p.stem for p in root.glob('*.bytes')}==expected
total=0
for name in sorted(expected):
    raw=(root/(name+'.bytes')).read_bytes()
    n,m=unpack_from('<ii',raw,0)
    assert n>0 and m>0 and m%3==0 and len(raw)==8+n*28+m*4
    vi=list(iter_unpack('<6f4B',raw[8:8+n*28]))
    assert all(all(map(isfinite,v[:6])) and abs(sum(t*t for t in v[3:6])-1)<1e-4 for v in vi)
    assert min(v[1] for v in vi)==0
    roles={v[-1] for v in vi}
    assert roles.issubset({10,50,100,150,200,255})
    if name in ('s0','s1','s2','s5','o0','o1','o2','o5'):
        assert {50,100,150,200}.issubset(roles)
    for a,b,c in iter_unpack('<3i',raw[8+n*28:]):
        assert 0<=min(a,b,c)<max(a,b,c)<n
        p,q,r=vi[a],vi[b],vi[c]
        assert p[3:]==q[3:]==r[3:]
        u,v,w=(q[i]-p[i] for i in range(3))
        x,y,z=(r[i]-p[i] for i in range(3))
        cross=(v*z-w*y,w*x-u*z,u*y-v*x)
        area=sqrt(sum(t*t for t in cross))
        assert area>1e-8
        assert sum(a*b for a,b in zip(cross,p[3:6]))/area>.9999
        total += 1
print('OK:',len(expected),'meshes,',total,'triangles. Checked normals, winding, colour tags, counts, bounds and index ranges.')
