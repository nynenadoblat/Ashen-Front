"""Original Ashen Front city buildings. Run this script with Blender 4.3 in background.
blender -b --factory-startup --python-exit-code 2 -P ForgeCity.py
Pass -- --preview at the very end to render the contact sheet.
The static colour, geometry and export helpers follow ArtSource/forge.py.
Blender +Y points to Unity +Z. Each object origin is on its ground plane.
"""
from pathlib import Path
from math import pi, cos, sin, radians, sqrt
import struct, math, sys
import bpy
from mathutils import Vector, Matrix

HERE = Path(__file__).resolve().parent
OUT = HERE
if not bpy.app.background: raise RuntimeError('Run this generator in background Blender.')
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
source = bpy.data.collections.new('ASHEN FRONT | city library')
scene.collection.children.link(source)
paint = bpy.data.materials.new('Kiln | sRGB vertex colour')
paint.use_nodes = True
node = paint.node_tree.nodes.new('ShaderNodeVertexColor')
node.layer_name = 'Pigment'
bsdf = paint.node_tree.nodes.get('Principled BSDF')
bsdf.inputs['Roughness'].default_value = .69
paint.node_tree.links.new(node.outputs[0],bsdf.inputs['Base Color'])
node.location = (-400,100)
paint.diffuse_color=(.67,.64,.58,1)
V=Vector
TURN = 2*pi
white='f6eed8'; pearl='d9d6cb'; steel='8999a9'; stone='525b70'
gold='efab44'; gilt='ffdd7d'; bronze='975020'; sun='ffed97'
wine='731337'; ruby='bf2145'; rose='ea5161'; night='1b192b'; void='0e1522'
heat='ff9c27'; cyan='69effa'; lake='1fa6bc'; skin='eaad88'; lips='a03c44'
rust='8e4125'; red='d83320'; flame='ff6430'; iron='3f4143'; coal='222632'
gray='787b7c'; alloy='b0a48d'; olive='6b9b36'; lime='97c74c'; pine='355f36'
horn='f4dca0'; ember='ffaf24'; darkRed='6c231d'
models={}; stats=[]

def rgb(c):
    return tuple(bytes.fromhex(c))

def face(points, colour, tag=255):
    # The first triangle determines the outward flat normal. End rings are planar.
    ids=[]
    for p in points:
        v=tuple(p)
        if v not in mesh_index:
            mesh_index[v]=len(coords)
            coords.append(v)
        ids.append(mesh_index[v])
    if len(set(ids))<3:
        return
    faces.append(tuple(ids))
    tones.append((*rgb(colour),tag))

def join(rows, shades, tag=255, lids=True):
    n=len(rows[0])
    colours=shades if isinstance(shades,(tuple,list)) else [shades]*(len(rows)-1)
    assert len(colours)==len(rows)-1
    if lids: face(rows[0][::-1],colours[0],tag)
    for lower, upper, c in zip(rows,rows[1:],colours):
        for i in range(n):
            j=(i+1)%n
            # When the top and bottom sections have different corner insets,
            # Blender triangulates quads consistently for display and export.
            face([lower[i],lower[j],upper[j],upper[i]],c,tag)
    if lids: face(rows[-1],colours[-1],tag)

def ring(w,d,n,cut=0,phase=0):
    if n==4:
        a,b=w*.5,d*.5
        if cut:
            c=min(a,b)*cut
            return [(-a+c,-b),(a-c,-b),(a,-b+c),(a,b-c),(a-c,b),(-a+c,b),(-a,b-c),(-a,-b+c)]
        return [(-a,-b),(a,-b),(a,b),(-a,b)]
    return [(w*.5*cos(TURN*(i+.5)/n+phase),d*.5*sin(TURN*(i+.5)/n+phase)) for i in range(n)]

def body(p,w,d,h,c,top=1,n=4,cut=0,drift=(0,0),rot=0,tag=255):
    tw,td=(top,top) if isinstance(top,(int,float)) else top
    mat=Matrix.Rotation(rot,3,'Z') if rot else None
    rows=[]
    for t in (0,1):
        off=V((drift[0]*t,drift[1]*t,h*t))+V(p)
        xy=ring(w*(tw if t else 1),d*(td if t else 1),n,cut)
        rows.append([off + (mat@V((x,y,0)) if rot else V((x,y,0))) for x,y in xy])
    join(rows,c,tag)

def profile(x,y,spec,tones,n=8,cut=0,tag=255):
    rows=[]
    for z,w,d,*delta in spec:
        ox,oy = delta or (0,0)
        rows.append([(x+ox+u,y+oy+v,z) for u,v in ring(w,d,n,cut)])
    join(rows,tones,tag)

def bar(a,b,r,c,r2=None,n=6,tag=255):
    a,b=V(a),V(b)
    vec=(b-a).normalized()
    side=vec.cross(V((0,0,1)) if abs(vec.z)<.97 else V((1,0,0))).normalized()
    up=vec.cross(side)
    rows=[[v+side*x+up*y for x,y in ring(radius*2,radius*2,n)] for v,radius in [(a,r),(b,r2 if r2 is not None else r)]]
    join(rows,c,tag)

def disc(p,r,depth,c,n=10,tag=255):
    x,y,z=p
    bar((x,y,z),(x,y+depth,z),r,c,n=n,tag=tag)

def hoop(p,r,b,c,n=12,axis='Y',tag=255):
    x,y,z=p
    def point(a):
        u,v=r*cos(a),r*sin(a)
        return (x+u, y+(v if axis=='Z' else 0), z+(v if axis=='Y' else 0))
    for i in range(n):
        bar(point(i*TURN/n),point((i+1)*TURN/n),b,c,n=4,tag=tag)

def crest(p,k,tag=255):
    # The order's emblem: sunrise between twin split blades of light.
    x,y,z=p
    disc(p,.18*k,.035*k,gilt,8,tag)
    for s in (-1,1):
        for i in (0,1):
            bar((x+s*.08*k,y,z-(.19+.13*i)*k),(x+s*(.60-.18*i)*k,y,z+(.27-.27*i)*k),.095*k,gold,.028*k,4,tag)

def stackpipe(x,y,z,h,r,sacred=False):
    collar=gold if sacred else rust
    profile(x,y,[(z,2.55*r,2.55*r),(z+.15*h,2.55*r,2.55*r),(z+.19*h,2*r,2*r),
                  (z+.78*h,2*r,2*r),(z+.86*h,2.33*r,2.33*r),(z+h,2.33*r,2.33*r)],
            [collar,alloy,white if sacred else iron,red if not sacred else gilt,collar],8)
    body((x,y,z+h),1.64*r,1.64*r,.017,sun if sacred else void,n=8)

def shrine(x,y,z,w,h,colour=ruby):
    # Buttressed octagonal spire, with illuminated recesses.
    profile(x,y,[(z,1.16*w,1.16*w),(z+.13*h,w,w),(z+.45*h,w,w),(z+.49*h,.813*w,.813*w),
                 (z+.693*h,.862*w,.862*w),(z+.726*h,1.027*w,1.027*w),(z+.953*h,.149*w,.149*w),
                 (z+h,.044*w,.044*w)],[stone,pearl,gold,white,gilt,colour,gold])
    for a in range(4):
        t=a*pi/2
        body((x+.393*w*cos(t),y+.393*w*sin(t),z+.488*h),w*.083,w*.221,.189*h,heat,(1,.451),rot=t)

def furnace(x,y,z,w,h):
    profile(x,y,[(z,1.22*w,1.22*w),(z+.26*h,w,w),(z+.33*h,1.17*w,1.17*w),(z+.618*h,w,w),
                 (z+.66*h,w,w),(z+.89*h,.783*w,.783*w),(z+.94*h,.922*w,.922*w),(z+h,.91*w,.91*w)],
            [iron,rust,red,alloy,coal,rust,red])
    body((x,y,z+h),w*.66,w*.66,.02,void,n=8)
    body((x,y,z+h+.02),w*.455,w*.455,.016,heat,n=8)
    for a in range(6):
        t=a*pi/3
        body((x+.42*w*cos(t),y+.42*w*sin(t),z+.713*h),w*.109,w*.129,.126*h,ember,(1,.857),rot=t)

def arched_door(x,y,z,w,h,orc):
    # Front framing with panel insets, crown and recessed ribbed shutters
    b=iron if orc else stone
    d=rust if orc else gold
    body((x,y,z),w,.377,h*.744,b,cut=.11)
    body((x,y,z+h*.739),w,.346,h*.261,d,(.617 if orc else .083,1))
    body((x,y+.175,z),w*.751,.125,h*.699,void)
    body((x,y+.175,z+h*.697),w*.751,.13,h*.193,void,(.609 if orc else .097,1))
    for i in range(4):
        body((x,y+.236,z+h*(.164+.135*i)),w*.685,.05,h*.066,iron)
    for s in (-1,1):
        body((x+s*w*.43,y+.13,z),w*.102,.246,h*.71,red if orc else pearl,(1.142,1))
        body((x+s*w*.43,y+.249,z+h*.35),w*.067,.041,h*.328,ember if orc else sun)
    if orc:
        for j in (-2,-1,0,1,2):
            body((x+j*w*.14,y+.236,z+h*(.644+.019*abs(j))),.047*w,.112,h*.133,horn,(2.063,.905))
    else: crest((x,y+.273,z+h*.88),w*.25)

def export(name, factor=1):
    mesh=bpy.data.meshes.new(name)
    baseline=min(p[2] for p in coords)
    mesh.from_pydata([(x*factor,y*factor,(z-baseline)*factor) for x,y,z in coords], [], faces)
    if mesh.validate(verbose=True):
        raise ValueError('Bad mesh: '+name)
    mesh.update()
    mesh.calc_loop_triangles()
    mesh.materials.append(paint)
    col=mesh.color_attributes.new(name='Pigment',type='BYTE_COLOR',domain='CORNER')
    tags=mesh.attributes.new(name='Motion',type='INT',domain='FACE')
    col=mesh.color_attributes['Pigment']
    for f in mesh.polygons:
        t=tones[f.index]
        tags.data[f.index].value=t[-1]
        colour=(t[0]/255,t[1]/255,t[2]/255,1.)
        for corner in f.loop_indices: col.data[corner].color_srgb=colour
    obj=bpy.data.objects.new(name,mesh)
    source.objects.link(obj)
    models[name]=obj
    index={}; indices=[]
    for tri in mesh.loop_triangles:
        # Blender (x, y, z) to Unity (x, z, y) reverses orientation.
        a,b,c=tri.vertices
        pa,pb,pc=[mesh.vertices[i].co for i in (a,b,c)]
        n=(pb-pa).cross(pc-pa)
        if n.length<1e-8:
            raise ValueError('Degenerate polygon: '+str((name,tri.polygon_index)))
        n.normalize()
        normal=tuple(round(t,5) for t in (n.x,n.z,n.y))
        for vi in (a,c,b):
            p=mesh.vertices[vi].co
            key=(p.x,p.z,p.y,*normal,*tones[tri.polygon_index])
            indices.append(index.setdefault(key,len(index)))
    with (OUT/(name+'.bytes')).open('wb') as dst:
        dst.write(struct.pack('<ii',len(index),len(indices)))
        for key in index: dst.write(struct.pack('<6f4B',*key))
        dst.write(struct.pack('<%di'%len(indices),*indices))
    xyz=[v.co for v in mesh.vertices]
    lo=tuple(min(co[i] for co in xyz) for i in range(3))
    hi=tuple(max(co[i] for co in xyz) for i in range(3))
    assert abs(lo[2])<1e-5, (name,lo)
    stats.append('%-5s %5d verts %5d tris   %.2f × %.2f × %.2f m  [width × depth × height]'%(name,len(index),len(indices)//3,*(b-a for a,b in zip(lo,hi))))
    mesh_index.clear(); coords.clear(); faces.clear(); tones.clear()

mesh_index={}; coords=[]; faces=[]; tones=[]

SS=(-1,1)
slate='414956'
charcoal='252d37'
glass='174155'
blue='1e9bb1'
metal='687380'
chalk='efe4ca'
orange='ff7921'


def pad():
    # Chamfered foundation, mortised anchoring slots and warm approach lights.
    profile(0,0,[(0,8,8),(.13,8,8),(.23,7.85,7.85),(.28,7.74,7.74),(.31,7.63,7.63)],
            [charcoal,metal,void,slate],4,.19)
    for side in SS:
        for x in (-2.2,0,2.2):
            body((x,side*3.58,.304),1.78,.15,.032,charcoal,cut=.47)
            body((side*3.58,x,.304),.15,1.78,.032,charcoal,cut=.47)
            for offset in SS:
                body((x+offset*.58,side*3.58,.33),.396,.081,.02,heat)
                body((side*3.58,x+offset*.58,.33),.081,.396,.02,heat)
        for other in SS:
            body((side*3.36,other*3.36,.302),.24,1.03,.035,void,cut=.25,rot=other*side*pi/4)
            body((side*3.36,other*3.36,.324),.12,.60,.026,cyan,rot=other*side*pi/4)
            body((1.8*side,1.8*other,.308),3.15,3.15,.008,'454e5b',cut=.06)


def base(green,w=6.72,d=6.7):
    profile(0,0,[(0,w,d),(.18,w,d),(.34,w-.28,d-.28),(.40,w-.32,d-.32)],
            [coal,rust if green else bronze,iron if green else stone],4,.18)
    for s in SS:
        for t in SS:
            body((s*2.94,t*2.57,.25),.33,.58,.22,alloy if green else gold,cut=.4)


def stairs(green):
    for i in range(4):
        y=3.18-i*.22
        body((0,y,0),2.38-i*.1,.25,.17+i*.115,metal if green else pearl)
        body((0,y+.106,.12+i*.115),2.34-i*.1,.035,.035,heat if green else bronze)


def high_temple():
    base(False)
    # The stepped hall creates an ivory cross from above.
    profile(0,-.23,[(.33,5.54,4.91),(.80,5.27,4.69),(2.52,4.95,4.52),(2.68,5.25,4.8),
                     (2.83,5.25,4.8),(3.93,2.52,2.78),(4.04,2.36,2.69)],
            [stone,pearl,gold,white,wine,gilt],4,.22)
    profile(0,1.52,[(.39,3.45,2.14),(2.67,3.23,2.08),(2.85,3.38,2.16),(4.1,.27,1.92)],
            [white,gold,ruby],4,.11)
    arched_door(0,2.602,.43,2.02,2.74,False)
    stairs(False)
    for s in SS:
        # Flying white buttresses divide the side galleries.
        for y in (-2.08,-.57,.89,2.03):
            body((s*2.704,y,.34),.61,.485,2.22,white,(.59,.94),cut=.215,drift=(-.36*s,0))
            body((s*2.525,y,1.53),.63,.53,.159,gold,cut=.2)
            bar((s*2.66,y,1.73),(s*1.27,y,3.52),.20,gilt,.134,4)
        for y in (-1.33,.19,1.46):
            body((2.592*s,y,.91),.157,.56,1.33,night,(1,.39),drift=(-.086*s,0))
            body((2.663*s,y,1),.082,.259,1.13,sun,(1,.15),drift=(-.08*s,0))
        shrine(s*2.114,-2.01,.36,1.54,5.72,wine)
        shrine(s*2.17,1.90,.36,1.40,4.66,ruby)
        body((s*1.419,2.603,.46),.48,.58,2.811,pearl,(.577,.76),cut=.33)
        body((s*1.419,2.916,1.15),.312,.06,1.694,wine)
        body((s*1.419,2.92,2.78),.385,.116,.113,gilt)
    # Red drum, glazed ribbed lantern, Dawn crest.
    profile(0,-.46,[(3.46,3.32,3.32),(3.98,3.18,3.18),(4.18,3.38,3.38),
                    (4.37,3.11,3.11),(5.44,3.1,3.1),(5.58,3.49,3.49),
                    (5.95,3.29,3.29),(6.61,2.25,2.25),(6.96,1.12,1.12),(7.08,.98,.98)],
            [pearl,gold,gilt,white,gold,ruby,wine,ruby,gilt],12)
    for i in range(12):
        a=i*TURN/12
        u,v=cos(a),sin(a)
        body((1.514*u,-.46+1.514*v,4.37),.105,.478,1.02,night,(1,.282),rot=a)
        body((1.567*u,-.46+1.567*v,4.49),.067,.238,.818,sun,(1,.25),rot=a)
        b=a+pi/12
        u,v=cos(b),sin(b)
        bar((1.75*u,-.46+1.75*v,5.59),(1.16*u,-.46+1.16*v,6.61),.056,gold,n=4)
        bar((1.16*u,-.46+1.16*v,6.61),(.55*u,-.46+.55*v,6.96),.056,gold,n=4)
    body((0,-.46,7.045),.47,.47,.79,gold,.18,n=8)
    hoop((0,-.46,7.43),.457,.065,gilt,12)
    disc((0,2.468,3.422),.657,.17,gold,12)
    disc((0,2.62,3.422),.545,.09,wine,12)
    crest((0,2.754,3.422),.786)


def iron_hall():
    base(True)
    stairs(True)
    profile(0,-.23,[(.27,5.74,5.23),(.8,5.53,4.99),(2.55,5.37,4.78),(2.89,5.74,5.25),
                     (3.42,5.78,5.26),(3.62,5.49,4.99)],
            [rust,iron,coal,red,alloy],4,.18)
    for s in SS:
        for j,y in enumerate((-1.79,-.38,1.03,2.01)):
            body((s*2.748,y,.345),.627,1.018,2.34,red if j!=1 else rust,(.661,.852),drift=(-.186*s,0),cut=.18)
            body((s*2.861,y,.79),.424,.85,.43,iron,cut=.15)
            body((s*2.827,y,1.78),.37,.491,.268,ember,cut=.2)
        furnace(s*2.04,-1.972,2.12,1.62,4.13 if s<0 else 3.52)
        stackpipe(s*2.26,-.445,3.56,1.76,.392)
        for p in (-1,1):
            x=s*(2.112+p*.357)
            bar((x,1.83,3.1),(x*1.081,2.18,4.73-.21*p),.31,horn,.022,5)
        body((s*1.944,2.061,.36),1.06,.924,2.81,iron,(.751,.91),cut=.21)
        body((s*1.944,2.121,2.67),1.143,.893,.38,flame,cut=.25)
        bar((s*1.722,2.49,1.05),(s*1.53,2.93,2.36),.283,horn,.069,5)
    arched_door(0,2.356,.45,2.718,2.55,True)
    # Wide operations deck and striped survey mast.
    profile(0,.1,[(3.48,4.25,3.49),(4.14,3.92,3.29),(4.66,3.84,3.21),(4.86,4.19,3.54),
                  (5.26,4.06,3.43),(5.48,3.68,3.03)],
            [darkRed,void,iron,red,rust],4,.20)
    for i in range(-2,3):
        body((i*.574,1.761,4.292),.44,.124,.261,ember,cut=.13)
    for s in SS:
        for y in (-.66,.07,.80):
            body((s*1.944,y,4.292),.158,.427,.261,heat,cut=.18)
        body((s*1.09,.2,5.44),.71,2.125,.12,iron,cut=.15)
        for i in range(7):
            body((s*1.09,-.57+i*.265,5.551),.619,.105,.08,alloy)
    disc((0,2.02,3.268),.931,.44,coal,10)
    disc((0,2.436,3.268),.768,.164,red,10)
    for s in SS:bar((s*.092,2.647,3.019),(s*.599,2.647,3.656),.139,horn,.254,4)
    body((0,.18,5.438),1.36,1.39,.51,iron,.68,n=8)
    bar((0,.18,5.87),(0,.18,7.743),.146,metal,.096,8)
    body((0,.18,7.673),.367,.367,.221,heat,.828,n=8)
    body((-.947,.19,6.343),1.882,.114,1.123,red,(1.18,1),drift=(-.15,0))
    for s in SS:bar((-1.052+s*.43,.283,6.535),(-1.052-s*.43,.283,7.256),.092,horn,n=4)


def starport(green):
    base(green)
    trim=alloy if green else gold
    hull=red if green else white
    accent=iron if green else ruby
    light=heat if green else cyan
    body((0,0,.39),6.60,6.60,.29,trim,.99,n=12)
    body((0,0,.67),6.34,6.34,.128,charcoal,n=12)
    hoop((0,0,.812),2.621,.072,chalk,20,'Z')
    for i in range(12):
        angle=i*TURN/12
        u,v=cos(angle),sin(angle)
        body((2.829*u,2.829*v,.793),.21,.439,.068,light,rot=angle,cut=.34)
    for s in SS:
        body((s*.973,0,.797),.289,3.98,.025,chalk)
        x=s*2.613
        if green:
            furnace(x,-2.348,.43,.925,2.34+(s>0)*.61)
        else:
            shrine(x,-2.348,.43,.993,3.391 if s>0 else 2.678,wine)
        body((s*2.68,2.497,.385),.583,.55,.841,trim,.78,cut=.189)
        body((s*2.68,2.497,1.2),.421,.41,.255,light,n=8)
    body((0,0,.798),1.881,.315,.023,chalk)
    # Lift shuttle. Wide engine pods and tail fins bracket a glass cockpit.
    profile(0,0,[(1.18,1.37,3.948),(1.54,1.851,4.233),(1.971,1.94,4.126),
                  (2.486,1.534,3.082,0,-.261),(2.569,1.305,2.817,0,-.376)],
            [iron,trim,hull,accent],4,.58)
    body((0,1.048,2.034),1.48,1.81,.731,glass,(.716,.512),drift=(0,-.31),cut=.48)
    body((0,.717,2.759),1.12,.93,.125,accent,.984,cut=.479)
    body((0,1.718,2.257),1.154,.067,.249,light,(.79,1),drift=(0,-.262))
    for s in SS:
        body((s*1.344,-.261,1.546),2.054,1.846,.323,accent,(.953,.728),cut=.41)
        body((s*1.523,-.31,1.857),1.769,.985,.076,trim,(.83,.736),cut=.38)
        x=s*2.018
        bar((x,-1.803,1.819),(x,.662,1.819),.531,hull,.627,10)
        for y,r in ((.529,.684),(-1.407,.615)):
            bar((x,y,1.819),(x,y+.281,1.819),r,trim,n=10)
            bar((x,y+.278,1.819),(x,y+.302,1.819),r*.846,void,n=10)
        disc((x,.807,1.819),.409,.074,iron,10)
        disc((x,.865,1.819),.224,.1,light,10)
        body((x,-1.198,2.153),.224,1.045,.849,hull,(.81,.492),drift=(s*.101,-.38),cut=.1)
        body((x+s*.101,-1.578,2.994),.197,.524,.201,trim,(.747,.654),drift=(0,-.056))
        for y in (-.936,.673):
            bar((s*.773,y,1.582),(s*1.113,y,.957),.114,steel,n=6)
            body((s*1.122,y,.813),.513,.715,.167,coal,cut=.3)
    if green:
        for s in SS:
            for y in (-1.38,-.85,-.32):
                body((s*.354,y,2.563),.374,.202,.153,iron,cut=.28)
    else:
        body((0,-.796,2.548),.271,2.103,.743,white,(.486,.42),drift=(0,-.711),cut=.28)
        body((0,-1.488,3.286),.164,.888,.148,gilt,(.822,.824),drift=(0,-.101))


def freight_box(x,y,z,colour,trim):
    body((x,y,z),1.39,.966,.752,colour,cut=.124)
    body((x,y,z+.715),1.354,.935,.089,trim,cut=.12)
    for s in SS:
        body((x+s*.469,y,z+.04),.108,1.016,.797,iron)
    body((x,y+.49,z+.287),.391,.054,.182,chalk)


def depot(green):
    base(green)
    trim=alloy if green else gold
    walls=iron if green else pearl
    roof=red if green else wine
    light=ember if green else cyan
    # Long warehouse, freight lift and stacked bays with colour-coded straps.
    profile(0,-1.254,[(.388,5.915,3.326),(.717,5.743,3.171),(2.094,5.714,3.091),
                       (2.269,6.12,3.451),(2.709,5.937,2.537),(2.919,5.81,1.201)],
            [coal,walls,trim,roof,roof],4,.095)
    for i in (-2,-1,0,1,2):
        x=i*1.182
        body((x,-1.256,2.913),.158,1.241,.103,trim)
        for s in SS:
            bar((x,-1.256+.565*s,2.943),(x,-1.256+1.291*s,2.708),.079,trim,n=4)
            bar((x,-1.256+1.269*s,2.706),(x,-1.256+1.739*s,2.276),.078,trim,n=4)
    for x in (-1.831,0,1.831):
        body((x,.308,.427),1.527,.106,1.629,void,cut=.249)
        for i in range(4):
            body((x,.378,.614+i*.28),1.205,.078,.171,metal)
        body((x,.395,1.871),1.084,.084,.082,light)
    for s in SS:
        for y in (-2.209,-1.249,-.289):
            body((s*2.875,y,.454),.268,.308,1.716,trim,(.419,.885),cut=.211)
        for i in range(2):
            body((s*1.414,1.137+i*1.226,.395),2.693,1.105,.104,coal,cut=.18)
    colours=[rust,red,alloy,iron,red,orange] if green else [white,gold,steel,wine,white,gold]
    for i,x in enumerate((-2.13,-.702,.702,2.13)):
        for j in range((2,1,1,2)[i]):
            freight_box(x,1.143,.499+j*.846,colours[i+j],trim)
        if i!=1:freight_box(x,2.37,.499,colours[i+2],trim)
    # Cantilever loading gantry, cab, hook and beacons.
    x=-2.857
    for y in (.709,2.584):
        body((x,y,.386),.376,.354,2.681,trim,(.76,.68),cut=.122)
        body((x,y,.407),.441,.437,.42,iron)
    body((x,1.642,2.87),.457,2.381,.381,orange if green else gold,cut=.171)
    body((-1.169,2.136,3.148),3.985,.431,.365,orange if green else gold,cut=.091)
    body((-2.711,2.136,3.387),.688,.589,.243,iron,cut=.163)
    body((-1.399,2.361,3.283),2.781,.035,.061,void)
    body((-.766,2.121,3.088),.498,.473,.553,metal,cut=.123)
    for s in SS:
        bar((-.762+s*.154,2.121,3.104),(-.762+s*.154,2.121,1.965),.026,iron,n=4)
    body((-.762,2.121,1.827),.562,.446,.175,trim)
    body((-.762,2.121,1.789),.371,.404,.109,light)


names=[]
for p,green in [('s',False),('o',True)]:
    for slot in (0,6,7):
        if slot==0:(iron_hall if green else high_temple)()
        elif slot==6:starport(green)
        else:depot(green)
        name=f'city_{p}{slot}'
        export(name)
        names.append(name)
pad()
export('city_pad')
for i,name in enumerate(names+['city_pad']):
    ob=models[name]
    ob.location=((i%3-1)*10,(1-i//3)*10,0)
    ob['Library ID']=name
    ob['Scale (metres)']=1.
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':
            area.spaces.active.region_3d.view_distance=34
            area.spaces.active.shading.color_type='VERTEX'
print('\n'.join(stats),flush=True)
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(HERE/'Ashen Front - City.blend'),compress=True)

if '--preview' in sys.argv:
    source.hide_render=True
    scene.render.engine='CYCLES'
    scene.cycles.device='CPU'
    scene.cycles.samples=5
    scene.cycles.max_bounces=1
    scene.cycles.use_denoising=False
    scene.render.threads_mode='FIXED'
    scene.render.threads=4
    scene.render.resolution_percentage=100
    scene.render.resolution_x=1260
    scene.render.resolution_y=900
    scene.render.image_settings.file_format='PNG'
    scene.render.filepath=str(HERE/'City.png')
    scene.view_settings.view_transform='Standard'
    scene.world=bpy.data.worlds.new('Overcast')
    scene.world.use_nodes=True
    world=scene.world.node_tree.nodes.get('Background')
    world.inputs[0].default_value=(.51,.63,.87,1)
    world.inputs[1].default_value=.862
    for idx,(direction,power,colour) in enumerate([
        ((-4,-3,7),2.78,(1,.916,.802)),((4,2,3),2.23,(.778,.835,1))]):
        light=bpy.data.lights.new('Sun'+str(idx),'SUN')
        light.energy=power
        light.color=colour
        light.angle=.18
        emitter=bpy.data.objects.new(light.name,light)
        scene.collection.objects.link(emitter)
        emitter.rotation_euler=(-V(direction)).to_track_quat('-Z','Y').to_euler()
    cam=bpy.data.cameras.new('Catalogue')
    cam.type='ORTHO'
    cam.ortho_scale=36
    scene.camera=bpy.data.objects.new('Camera',cam)
    scene.collection.objects.link(scene.camera)
    scene.camera.location=(0,0,36)
    orientation=Matrix.Rotation(radians(-42),3,'X') @ Matrix.Rotation(radians(145),3,'Z')
    for i,name in enumerate(names):
        for m,z in [(name,.35),('city_pad',0)]:
            obj=models[m].copy()
            scene.collection.objects.link(obj)
            obj.location=V(((i%3-1)*11.78,(.5-i//3)*12.57-1.09,7))+orientation@V((0,0,z))
            obj.rotation_euler=orientation.to_euler()
    bg=bpy.data.materials.new('Charcoal')
    bg.use_nodes=True
    bg.node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value=(.021,.026,.042,1)
    bpy.ops.mesh.primitive_plane_add(size=60,location=(0,0,0))
    bpy.context.object.data.materials.append(bg)
    bpy.ops.render.render(write_still=True)
