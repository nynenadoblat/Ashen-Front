"""Verify exported city meshes with Python 3, independently of Blender."""
from pathlib import Path
from struct import unpack_from,iter_unpack
from math import isfinite,sqrt

root=Path(__file__).resolve().parent
expected={f'city_{p}{slot}' for p in ('s','o') for slot in (0,6,7)}|{'city_pad'}
assert {p.stem for p in root.glob('city_*.bytes')}==expected
total=0
for name in sorted(expected):
    raw=(root/(name+'.bytes')).read_bytes()
    n,m=unpack_from('<ii',raw,0)
    assert 0<n<20000 and m>0 and m%3==0 and len(raw)==8+n*28+m*4
    vi=list(iter_unpack('<6f4B',raw[8:8+n*28]))
    assert all(all(map(isfinite,v[:6])) and abs(sum(t*t for t in v[3:6])-1)<1e-4 for v in vi)
    assert min(v[1] for v in vi)==0
    assert {v[-1] for v in vi}=={255}
    colors=len({v[6:9] for v in vi})
    assert colors>=7
    dimensions=[max(v[i] for v in vi)-min(v[i] for v in vi) for i in range(3)]
    width,height,depth=dimensions
    if name=='city_pad':
        assert abs(width-8)<1e-4 and abs(depth-8)<1e-4 and abs(height-.35)<1e-4
    else:
        assert 6.2<width<7 and 6.2<depth<7
        assert (7<height<8.1 if name[-1]=='0' else 3<height<4)
    for axis in (0,2):
        assert abs(max(v[axis] for v in vi)+min(v[axis] for v in vi))<1e-4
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
        total+=1
    print(f'{name} {colors} colors, {width:.2f} x {height:.2f} x {depth:.2f}, {n} vertices')
print('PASS',len(expected),'meshes,',total,'triangles')
