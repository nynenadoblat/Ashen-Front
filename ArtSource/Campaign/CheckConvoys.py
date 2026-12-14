"""Independent checks for the binary files loaded by FieldView.Batch."""
from math import isfinite, sqrt
from pathlib import Path
from struct import iter_unpack, unpack_from

for index, color in enumerate(('ffaa20', 'ec4925', '19acac')):
    name = 'convoy' + str(index)
    data = Path(__file__).with_name(name + '.bytes').read_bytes()
    n, m = unpack_from('<ii', data)
    assert 0 < n <= 12000 and m > 0 and m % 3 == 0 and len(data) == 8 + n*28 + m*4
    verts = list(iter_unpack('<6f4B', data[8:8+n*28]))
    assert all(all(map(isfinite, v[:6])) and abs(sum(t*t for t in v[3:6])-1)<1e-4
               and v[-1] == 255 for v in verts)
    colors = {bytes(v[6:9]).hex() for v in verts}
    assert color in colors and len(colors)>10
    x, y, z = [(min(v[k] for v in verts), max(v[k] for v in verts)) for k in range(3)]
    for (lo, hi), span in ((x, 2.7), (z, 5.2)):
        assert abs(lo + hi) < 1e-5 and abs(hi - lo - span) < 1e-5
    assert y[0] == 0 and 1.5 < y[1] < 3
    lamps = [v for v in verts if bytes(v[6:9]).hex() == 'f6eed8' and v[2] > 2.3 and v[1] < 1.5]
    assert any(v[0]>0 for v in lamps) and any(v[0]<0 for v in lamps)
    for a,b,c in iter_unpack('<3i', data[8+n*28:]):
        assert 0<=min(a,b,c)<max(a,b,c)<n
        p,q,r = verts[a],verts[b],verts[c]
        assert p[3:] == q[3:] == r[3:]
        u,v,w = (q[i]-p[i] for i in range(3))
        l,s,t = (r[i]-p[i] for i in range(3))
        cross = (v*t-w*s, w*l-u*t, u*s-v*l)
        area = sqrt(sum(i*i for i in cross))
        assert area>1e-8 and sum(i*j for i,j in zip(cross,p[3:6]))/area > .9999
    print(f'PASS {name}, {n} vertices, {m//3} triangles, Y={y[1]:.3f}, {len(colors)} colors, front +Z')
